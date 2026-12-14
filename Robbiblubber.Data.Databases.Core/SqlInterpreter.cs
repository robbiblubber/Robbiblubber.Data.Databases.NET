namespace Robbiblubber.Data.Databases;

using System.Collections.ObjectModel;
using System.Data.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;

using Robbiblubber.Localization;



/// <summary>This class implements an interpreter for SQL scripts and client commands.</summary>
/// <remarks><para>The interpreter works with any provider: it splits the script with the language of the provider, executes client
///          commands itself, sends <c>BEGIN</c>, <c>COMMIT</c> and <c>ROLLBACK</c> through the provider and executes all other
///          statements with <see cref="DbCommand.ExecuteReaderAsync(CancellationToken)"/>. A statement whose reader has columns
///          produces a <see cref="SqlResultSet"/>, otherwise a <see cref="SqlRowsAffected"/>.</para>
///          <para>Options of <c>BEGIN</c> (for example <c>BEGIN IMMEDIATE</c> in SQLite) are not passed on; the transaction is
///          begun by the provider with its default isolation level. <c>ROLLBACK TO</c>, <c>SAVEPOINT</c> and <c>RELEASE</c> are
///          executed by the database in the current transaction.</para>
///          <para>Bind variables (<see cref="BindVariables"/>) are bound as parameters with the name they are used with, for
///          example <c>:id</c>. DBMS implementations whose drivers name parameters differently override
///          <see cref="_BindVariables"/>.</para>
///          <para>Changes executed in transactions, savepoints and the ends of transactions are recorded in
///          <see cref="TransactionLog"/>. <c>SAVEPOINT</c> requires an open transaction: in SQLite it would otherwise begin a
///          transaction that the provider does not know.</para>
///          <para>Besides scripts, the interpreter inserts rows in bulk (<see cref="BeginBulkInsertAsync"/>, see
///          <see cref="SqlBulkInsert"/>) and reads the rows of a query (<see cref="OpenReaderAsync"/>) for clients such as plug-ins;
///          meanwhile it is busy.</para>
///          <para>The interpreter provides the client commands <c>/set</c>, <c>/unset</c>, <c>/transactions [on|off]</c> and
///          <c>/help</c>. DBMS
///          implementations derive from this class to add client commands, server messages (for example PostgreSQL notices) or
///          error positions.</para></remarks>
public class SqlInterpreter: ISqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the savepoint of an apply in an open transaction.</summary>
	private const string _APPLY_SAVEPOINT = "databases_apply";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a script is running, 1 if it is.</summary>
	private int _Busy = 0;

	/// <summary>Transaction mode.</summary>
	private volatile SqlTransactionMode _TransactionMode = SqlTransactionMode.AUTO_COMMIT;

	/// <summary>Client commands, NULL if they have not been created yet.</summary>
	private IReadOnlyList<ISqlClientCommand>? _ClientCommands = null;

	/// <summary>Bind variables.</summary>
	private volatile SqlBindVariables _Variables = new();

	/// <summary>Transaction log.</summary>
	private volatile SqlTransactionLog _Log = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>The initial transaction mode is <see cref="SqlTransactionMode.AUTO_COMMIT"/>; the client sets the mode from its
	///          settings.</remarks>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public SqlInterpreter(IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);

		Provider = provider;
		Language = provider.Language;
		provider.TransactionChanged += _Provider_TransactionChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the rows of the current result of a reader.</summary>
	/// <param name="reader">Reader.</param>
	/// <param name="state">State that receives a read error.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	private static async IAsyncEnumerable<object?[]> _ReadRowsAsync(DbDataReader reader, _ReadState state, [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		while(true)
		{
			object?[] row;

			try
			{
				if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { break; }

				row = new object?[reader.FieldCount];
				reader.GetValues(row!);
				for(int i = 0; i < row.Length; i++)
				{
					if(row[i] is DBNull) { row[i] = null; }
				}
			}
			catch(Exception ex) when (!cancellationToken.IsCancellationRequested)
			{
				state.Error = ex;
				break;
			}

			yield return row;
		}
	}



	/// <summary>Creates the exception for undefined bind variables.</summary>
	/// <param name="names">Names.</param>
	/// <returns>Returns the exception.</returns>
	private static InvalidOperationException _UndefinedError(IEnumerable<string> names)
	{
		return new InvalidOperationException("databases:error.bind.undefined".LookUp("Undefined bind variables: $names", ("names", string.Join(", ", names))));
	}


	/// <summary>Creates the exception for transactions on a DBMS that does not support them.</summary>
	/// <returns>Returns the exception.</returns>
	private static NotSupportedException _NoTransactionsError()
	{
		return new NotSupportedException("databases:error.notransactions".LookUp("This database does not support transactions; every statement takes effect immediately."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected static methods                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the source of a simple query on one table.</summary>
	/// <remarks>Used by <see cref="_GetColumns"/> when the driver reports no base tables.</remarks>
	/// <param name="language">Language.</param>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the unquoted parts of the table name and the base columns, NULL for <c>*</c>; a column that is an
	///          expression is NULL. Returns NULL if the statement is no such query, for example with a join, a group, a union or an
	///          aggregate (<c>COUNT</c>, <c>SUM</c>, <c>MIN</c>, <c>MAX</c>, <c>AVG</c>) in the select list.</returns>
	protected static (IReadOnlyList<string> Table, IReadOnlyList<string?>? Columns)? _GetSource(ISqlLanguage language, string text)
	{
		return _GetSource(language, text, null);
	}


	/// <summary>Gets the source of a simple query on one table whose result has the given column names.</summary>
	/// <remarks>With the names of the result, <c>*</c> can also stand among other items of the select list, for example
	///          <c>SELECT *, 'x' FROM t</c>: its columns are the columns of the result in its place, named as in the result.</remarks>
	/// <param name="language">Language.</param>
	/// <param name="text">Text of the statement.</param>
	/// <param name="names">Names of the columns of the result, NULL if they are not known; then <c>*</c> must be the only item.</param>
	/// <returns>Returns the unquoted parts of the table name and the base columns, NULL for <c>*</c> alone; a column that is an
	///          expression is NULL. Returns NULL if the statement is no such query (see <see cref="_GetSource(ISqlLanguage, string)"/>).</returns>
	protected static (IReadOnlyList<string> Table, IReadOnlyList<string?>? Columns)? _GetSource(ISqlLanguage language, string text, IReadOnlyList<string>? names)
	{
		List<SqlToken> tokens = language.Tokenize(text).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToList();
		while((tokens.Count > 0) && (tokens[^1].GetText(text) == ";")) { tokens.RemoveAt(tokens.Count - 1); }
		int i = 0;

		string word(int n) => ((n < tokens.Count) ? tokens[n].GetText(text).ToUpperInvariant() : string.Empty);
		bool isName(int n) => ((n < tokens.Count) && (tokens[n].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER));
		List<string>? chain()
		{
			if(!isName(i)) { return null; }
			List<string> rval = [SqlCompletionAnalyzer.Unquote(tokens[i++].GetText(text))];
			while((word(i) == ".") && isName(i + 1))
			{
				rval.Add(SqlCompletionAnalyzer.Unquote(tokens[i + 1].GetText(text)));
				i += 2;
			}
			return ((rval.Count <= 4) ? rval : null);
		}
		void alias()
		{
			if((word(i) == "AS") && isName(i + 1)) { i += 2; }
			else if(isName(i)) { i++; }
		}

		if(word(i++) != "SELECT") { return null; }
		if(word(i) == "ALL") { i++; }

		List<string?>? columns = null;
		int star = -1;
		if((word(i) == "*") && (word(i + 1) == "FROM")) { i++; }
		else
		{
			columns = [];
			while(true)
			{
				int start = i;
				if((word(i) == "*") && (word(i + 1) is "," or "FROM"))
				{
					if((names is null) || (star >= 0)) { return null; }
					star = columns.Count;
					i++;
					if(word(i) != ",") { break; }
					i++;
					continue;
				}
				List<string>? c = chain();
				if(c is not null) { alias(); }

				if((c is not null) && (word(i) is "," or "FROM")) { columns.Add(c[^1]); }
				else
				{
					// an expression: skip to the next item, an aggregate makes the query no simple query
					int level = 0;
					for(i = start; i < tokens.Count; i++)
					{
						string w = word(i);
						if((level == 0) && (w is "," or "FROM")) { break; }
						if(w == "(") { level++; }
						else if(w == ")") { level--; }
						else if((w is "COUNT" or "SUM" or "MIN" or "MAX" or "AVG") && (word(i + 1) == "(")) { return null; }
					}
					if(i == start) { return null; }
					columns.Add(null);
				}

				if(word(i) != ",") { break; }
				i++;
			}
			if(star >= 0)
			{
				int count = (names!.Count - columns.Count);
				if(count < 1) { return null; }
				columns.InsertRange(star, names.Skip(star).Take(count));
			}
			if(columns.All(m => m is null)) { return null; }
		}

		if(word(i++) != "FROM") { return null; }
		List<string>? table = chain();
		if(table is null) { return null; }
		alias();
		if((i < tokens.Count) && (word(i) is not ("WHERE" or "ORDER" or "LIMIT" or "OFFSET" or "FETCH" or "FOR"))) { return null; }

		int depth = 0;
		for(; i < tokens.Count; i++)
		{
			switch(word(i))
			{
				case "(": depth++; break;
				case ")": depth--; break;
				case "UNION" or "INTERSECT" or "EXCEPT" or "MINUS" or "GROUP" or "HAVING" or "JOIN" or ";": if(depth == 0) { return null; } break;
			}
		}
		return (table, columns);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the upper case words of a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the keywords and identifiers in upper case.</returns>
	private string[] _GetWords(SqlStatement statement)
	{
		return Language.Tokenize(statement.Text).Where(m => (m.Kind == SqlTokenKind.KEYWORD) || (m.Kind == SqlTokenKind.IDENTIFIER))
												.Select(m => m.GetText(statement.Text).ToUpperInvariant())
												.ToArray();
	}


	/// <summary>Gets the bind variables a text refers to.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the variables that are defined, each once, in the order of their first use.</returns>
	private IReadOnlyList<SqlBindVariable> _GetBindValues(string text)
	{
		SqlBindVariables variables = _Variables;
		List<SqlBindVariable> rval = [];

		foreach(SqlBindReference i in Language.GetBindReferences(text, variables.GetPrefixes(Language)))
		{
			if(rval.Any(m => string.Equals(m.Name, i.Name, StringComparison.OrdinalIgnoreCase))) { continue; }
			if(variables[i.Name] is SqlBindVariable v) { rval.Add(v); }
		}
		return rval;
	}


	/// <summary>Gets the bind variables a script refers to, following <c>/set</c> and <c>/unset</c> in the script.</summary>
	/// <param name="script">Script.</param>
	/// <param name="undefined">Determines if only the variables that are not defined are returned.</param>
	/// <returns>Returns the names, without prefix, in the order of their first use.</returns>
	private IReadOnlyList<string> _ScanBindVariables(string script, bool undefined)
	{
		ArgumentNullException.ThrowIfNull(script);

		SqlBindVariables variables = _Variables;
		string prefixes = variables.GetPrefixes(Language);
		HashSet<string> defined = new(variables.ToList().Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
		HashSet<string> assigned = new(StringComparer.OrdinalIgnoreCase);
		List<string> rval = [];

		void check(string text)
		{
			foreach(SqlBindReference i in Language.GetBindReferences(text, prefixes))
			{
				if(undefined ? defined.Contains(i.Name) : assigned.Contains(i.Name)) { continue; }
				if(!rval.Contains(i.Name, StringComparer.OrdinalIgnoreCase)) { rval.Add(i.Name); }
			}
		}

		foreach(SqlStatement i in Language.Split(script))
		{
			if(i.Kind != SqlStatementKind.CLIENT_COMMAND)
			{
				check(i.Text);
				continue;
			}

			switch(i.Verb)
			{
				case "set":
					if(_SetCommand._TryParse(Language, i.Text, out IReadOnlyList<string> names, out _, out string expression) && (names.Count > 0))
					{
						check(expression);
						defined.UnionWith(names);
						assigned.UnionWith(names);
					}
					break;
				case "unset":
					if(_UnsetCommand._TryParse(Language, i.Text, out IReadOnlyList<string>? removed))
					{
						if(removed is null)
						{
							defined.Clear();
							assigned.Clear();
						}
						else
						{
							defined.ExceptWith(removed);
							assigned.ExceptWith(removed);
						}
					}
					break;
			}
		}
		return rval;
	}


	/// <summary>Records a successful statement in the transaction log, if a transaction is open.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="time">Time the statement has been executed.</param>
	/// <param name="count">Number of rows affected or returned, NULL if unknown.</param>
	/// <param name="bindValues">Bind variables the statement has been executed with.</param>
	/// <param name="resultSet">Determines if the statement has returned rows.</param>
	/// <remarks>Queries, client commands and other statements that only return rows are not recorded. A DDL statement ends the
	///          transaction if the language commits on DDL (<see cref="ISqlLanguage.DdlCommitsTransaction"/>).</remarks>
	private void _Record(SqlStatement statement, DateTimeOffset time, long? count, IReadOnlyList<SqlBindVariable>? bindValues, bool resultSet)
	{
		if(Provider.Transaction is null) return;

		SqlTransactionLog log = _Log;
		switch(statement.Kind)
		{
			case SqlStatementKind.QUERY:
			case SqlStatementKind.CLIENT_COMMAND:
				return;
			case SqlStatementKind.TRANSACTION:
				if(_GetSavepointName(statement) is not string name) return;
				switch(statement.Verb.ToUpperInvariant())
				{
					case "SAVEPOINT":
						log._AddSavepoint(statement, time, name);
						break;
					case "RELEASE":
						log._Release(name);
						break;
					case "ROLLBACK":
						log._RollbackTo(name);
						break;
				}
				return;
		}
		if(resultSet && (statement.Kind != SqlStatementKind.DML)) return;

		log._AddChange(statement, time, ((statement.Kind == SqlStatementKind.DDL) ? null : count), bindValues);
		if((statement.Kind == SqlStatementKind.DDL) && Language.DdlCommitsTransaction) { log._End(SqlTransactionEnd.DDL_COMMITTED, time, statement); }
	}


	/// <summary>Gets the name of the savepoint of <c>SAVEPOINT</c>, <c>RELEASE</c> or <c>ROLLBACK TO</c>.</summary>
	/// <remarks>The transaction log uses the name to record savepoints. DBMS implementations whose savepoint statements have
	///          another syntax override it, for example <c>ROLLBACK TRANSACTION name</c> in SQL Server.</remarks>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the name, without quotes; NULL if the statement has no savepoint name.</returns>
	protected virtual string? _GetSavepointName(SqlStatement statement)
	{
		SqlToken[] tokens = Language.Tokenize(statement.Text).Where(m => m.Kind is SqlTokenKind.KEYWORD or SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER).ToArray();
		if(tokens.Length < 2) { return null; }

		string verb = tokens[0].GetText(statement.Text).ToUpperInvariant();
		if((verb == "ROLLBACK") && (!tokens.Any(m => string.Equals(m.GetText(statement.Text), "TO", StringComparison.OrdinalIgnoreCase)))) { return null; }

		SqlToken last = tokens[^1];
		string rval = last.GetText(statement.Text);
		if((last.Kind == SqlTokenKind.KEYWORD) && (rval.ToUpperInvariant() is "SAVEPOINT" or "TO" or "RELEASE")) { return null; }

		return ((last.Kind == SqlTokenKind.QUOTED_IDENTIFIER) ? SqlCompletionAnalyzer.Unquote(rval) : rval);
	}


	/// <summary>Gets if a statement begins a transaction in <see cref="SqlTransactionMode.MANUAL"/> mode when none is open.</summary>
	/// <remarks>The default implementation returns TRUE: every statement except client commands begins the transaction. DBMS
	///          implementations override it if only some statements can or should run in a transaction, for example MongoDB,
	///          where most commands other than reads and writes of documents are refused in a transaction.</remarks>
	/// <param name="statement">Statement, not a client command.</param>
	/// <returns>Returns TRUE if the statement begins a transaction, otherwise returns FALSE.</returns>
	protected virtual bool _BeginsTransaction(SqlStatement statement)
	{
		return true;
	}


	/// <summary>Gets if a statement is a transaction control statement that is executed through the provider.</summary>
	/// <remarks>DBMS implementations override it if some of their transaction statements must go to the database, for example
	///          <c>ROLLBACK TRANSACTION name</c> in SQL Server.</remarks>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns TRUE if the statement begins, commits or rolls back a transaction, otherwise returns FALSE.</returns>
	protected virtual bool _IsTransactionControl(SqlStatement statement)
	{
		if(statement.Kind != SqlStatementKind.TRANSACTION) { return false; }

		string[] words = _GetWords(statement);
		switch(statement.Verb.ToUpperInvariant())
		{
			case "BEGIN":
			case "COMMIT":
			case "END":
				return true;
			case "START":
				return words.Contains("TRANSACTION");
			case "ROLLBACK":
				return !words.Contains("TO");
		}
		return false;
	}


	/// <summary>Executes a transaction control statement through the provider.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteTransactionControlAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		switch(statement.Verb.ToUpperInvariant())
		{
			case "BEGIN":
			case "START":
				await Provider.BeginTransactionAsync(null, cancellationToken).ConfigureAwait(false);
				break;
			case "ROLLBACK":
				if(Provider.Transaction is null) { throw new InvalidOperationException("databases:error.notransaction".LookUp("No transaction is open.")); }
				await Provider.RollbackAsync(cancellationToken).ConfigureAwait(false);
				break;
			default:
				if(Provider.Transaction is null) { throw new InvalidOperationException("databases:error.notransaction".LookUp("No transaction is open.")); }
				await Provider.CommitAsync(cancellationToken).ConfigureAwait(false);
				break;
		}

		yield return new SqlRowsAffected(statement, -1);
	}


	/// <summary>Executes a client command.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private IAsyncEnumerable<SqlResult> _ExecuteClientCommandAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		string[] words = statement.Text[Language.ClientCommandPrefix.Length..].Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
		string name = ((words.Length > 0) ? words[0] : string.Empty);
		ISqlClientCommand? cmd = ClientCommands.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

		if(cmd is null) { throw new InvalidOperationException("databases:error.unknowncommand".LookUp("Unknown client command: $name", ("name", name))); }

		return cmd.ExecuteAsync(this, statement, words[1..], cancellationToken);
	}


	/// <summary>Executes a statement, beginning a transaction first in manual mode.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _RunAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		IAsyncEnumerable<SqlResult> results;

		if(options.Explain)
		{
			if((statement.Kind == SqlStatementKind.CLIENT_COMMAND) || _IsTransactionControl(statement))
			{
				yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "databases:explain.skipped".LookUp("Not explained: client commands and transaction control have no plan."));
				yield break;
			}
			if(!CanExplain) { throw new NotSupportedException("databases:explain.notsupported".LookUp("This database cannot explain statements.")); }

			results = _ExplainStatementAsync(statement, cancellationToken);
		}
		else if(statement.Kind == SqlStatementKind.CLIENT_COMMAND)
		{
			results = _ExecuteClientCommandAsync(statement, cancellationToken);
		}
		else
		{
			if((statement.Kind == SqlStatementKind.TRANSACTION) && (!Language.SupportsTransactions)) { throw _NoTransactionsError(); }

			if((_TransactionMode == SqlTransactionMode.MANUAL) && (Provider.Transaction is null) && _BeginsTransaction(statement))
			{
				await Provider.BeginTransactionAsync(null, cancellationToken).ConfigureAwait(false);
			}

			if((statement.Kind == SqlStatementKind.TRANSACTION) && (Provider.Transaction is null) &&
			   string.Equals(statement.Verb, "SAVEPOINT", StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidOperationException("databases:error.savepointnotransaction".LookUp("Begin a transaction first: a savepoint needs an open transaction."));
			}

			results = (_IsTransactionControl(statement) ? _ExecuteTransactionControlAsync(statement, cancellationToken)
														: _ExecuteStatementAsync(statement, options, cancellationToken));
		}

		await foreach(SqlResult i in results.WithCancellation(cancellationToken).ConfigureAwait(false)) { yield return i; }
	}


	/// <summary>Executes a script.</summary>
	/// <param name="script">Script.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteScriptAsync(string script, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if(Interlocked.Exchange(ref _Busy, 1) != 0) { throw new InvalidOperationException("A script is already running."); }

		try
		{
			foreach(SqlStatement i in Language.Split(script))
			{
				cancellationToken.ThrowIfCancellationRequested();

				DateTimeOffset time = DateTimeOffset.Now;
				Stopwatch watch = Stopwatch.StartNew();
				Exception? error = null;
				Exception? thrown = null;
				long? count = null;
				bool resultSet = false;
				IReadOnlyList<SqlBindVariable>? bindValues = ((i.Kind == SqlStatementKind.CLIENT_COMMAND) ? null : _GetBindValues(i.Text));

				yield return new SqlStatementStarted(i, time, bindValues);

				await using(IAsyncEnumerator<SqlResult> e = _RunAsync(i, options, cancellationToken).GetAsyncEnumerator(cancellationToken))
				{
					while(true)
					{
						try
						{
							if(!await e.MoveNextAsync().ConfigureAwait(false)) { break; }
						}
						catch(Exception ex) when (!cancellationToken.IsCancellationRequested)
						{
							thrown = ex;
							break;
						}

						SqlResult r = e.Current;
						yield return r;

						switch(r)
						{
							case SqlResultSet rs:
								count = ((count ?? 0) + rs.RowCount);
								resultSet = true;
								break;
							case SqlRowsAffected ra when (ra.Count >= 0):
								count = ((count ?? 0) + ra.Count);
								break;
							case SqlError se:
								error ??= se.Exception;
								break;
						}
					}
				}

				if(thrown is not null)
				{
					error ??= thrown;
					yield return new SqlError(i, thrown, _GetErrorPosition(thrown, i));
				}
				cancellationToken.ThrowIfCancellationRequested();

				watch.Stop();
				bool catalog = ((!options.Explain) && _ChangesCatalog(i) && (error is null));
				if(!options.Explain)
				{
					if(error is null) { _Record(i, time, count, bindValues, resultSet); }
					_OnExecuted(new(i, time, watch.Elapsed, count, error) { ChangesCatalog = catalog });
				}
				yield return new SqlStatementFinished(i, watch.Elapsed, (error is null)) { ChangesCatalog = catalog };

				if((error is not null) && options.StopOnError) { yield break; }
			}
		}
		finally { Volatile.Write(ref _Busy, 0); }
	}


	/// <summary>Executes a query on the thread pool in the current transaction and opens its reader.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the command and the reader.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the token has been cancelled, also if the driver has reported the
	///                                               cancellation with an error.</exception>
	private async Task<(DbCommand Command, DbDataReader Reader)> _OpenAsync(string sql, CancellationToken cancellationToken)
	{
		DbCommand cmd = _CreateCommand(sql, []);
		try
		{
			using CancellationTokenRegistration reg = cancellationToken.Register(() =>
			{
				try { _CancelCommand(cmd); } catch(Exception) {}
			});
			return (cmd, await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false));
		}
		catch(Exception ex)
		{
			await cmd.DisposeAsync().ConfigureAwait(false);
			if((ex is not OperationCanceledException) && cancellationToken.IsCancellationRequested) { throw new OperationCanceledException(ex.Message, ex, cancellationToken); }
			throw;
		}
	}


	/// <summary>Makes the interpreter busy.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the provider is not open or a script is running.</exception>
	private void _Acquire()
	{
		if(Provider.State != DbProviderState.OPEN) { throw new InvalidOperationException("The provider is not open."); }
		if(Interlocked.Exchange(ref _Busy, 1) != 0) { throw new InvalidOperationException("A script is already running."); }
	}


	/// <summary>Applies changes.</summary>
	/// <param name="changes">Changes.</param>
	/// <param name="statements">Statements.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ApplyAsync(SqlTableChanges changes, IReadOnlyList<SqlEditStatement> statements, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if(statements.Count == 0) { yield break; }

		_Acquire();
		bool begun = false, savepoint = false, done = false, failed = false;
		List<(SqlEditStatement Statement, object?[]? Values)> applied = [];
		List<(SqlEditStatement Statement, DateTimeOffset Time, long Count)> records = [];
		try
		{
			bool errors = false;
			foreach(SqlEditRow i in changes.Rows.Where(m => m.Error is not null))
			{
				i.Error = null;
				errors = true;
			}
			if(errors) { changes._ErrorsChanged(); }

			if(!Language.SupportsTransactions) {}
			else if(Provider.Transaction is null)
			{
				await Provider.BeginTransactionAsync(null, cancellationToken).ConfigureAwait(false);
				begun = true;
			}
			else if(Language.GetSavepointStatement(_APPLY_SAVEPOINT) is string sp)
			{
				await _ExecuteNonQueryAsync(sp, cancellationToken).ConfigureAwait(false);
				savepoint = true;
			}

			foreach(SqlEditStatement i in statements)
			{
				cancellationToken.ThrowIfCancellationRequested();

				SqlStatement statement = i._Statement;
				DateTimeOffset time = DateTimeOffset.Now;
				Stopwatch watch = Stopwatch.StartNew();
				yield return new SqlStatementStarted(statement, time, i.Parameters.Select(m => SqlBindVariable.FromValue(m.Key[1..], m.Value)).ToList());

				(long count, object?[]? values, Exception? error) = await _ExecuteEditAsync(i, cancellationToken).ConfigureAwait(false);
				bool conflict = false;
				if((error is null) && (count == 0) && i.ChecksOriginalValues)
				{
					error = new InvalidOperationException("databases:edit.error.conflict".LookUp("The row has been changed or deleted since it has been read. Read the data again."));
					conflict = true;
				}
				else if((error is null) && (count != 1))
				{
					error = new InvalidOperationException("databases:edit.error.rowcount".LookUp("The statement affected $n rows instead of one.", ("n", count)));
				}
				watch.Stop();

				if((error is null) && (values is null) && i._QueryAtOnce) { values = await _ReadBackAsync(i, cancellationToken).ConfigureAwait(false); }
				if(error is null)
				{
					applied.Add((i, values));
					records.Add((i, time, count));
					yield return new SqlRowsAffected(statement, (int) count);
				}
				else
				{
					i.Row.Error = error.Message;
					i.Row.IsConflict = conflict;
					yield return new SqlError(statement, error, _GetErrorPosition(error, statement));
				}
				_OnExecuted(new(statement, time, watch.Elapsed, ((error is null) ? count : null), error));
				yield return new SqlStatementFinished(statement, watch.Elapsed, (error is null));

				if(error is not null)
				{
					failed = true;
					break;
				}
			}

			if(failed && (begun || savepoint))
			{
				await _UndoApplyAsync(begun, savepoint).ConfigureAwait(false);
				done = true;
				changes._ErrorsChanged();
				yield break;
			}

			if(savepoint && (Language.GetReleaseSavepointStatement(_APPLY_SAVEPOINT) is string release))
			{
				await _ExecuteNonQueryAsync(release, cancellationToken).ConfigureAwait(false);
			}
			if((!begun) || (_TransactionMode == SqlTransactionMode.MANUAL))
			{
				foreach((SqlEditStatement s, DateTimeOffset t, long c) in records)
				{
					_Record(s._Statement, t, c, s.Parameters.Select(m => SqlBindVariable.FromValue(m.Key[1..], m.Value)).ToList(), false);
				}
			}
			if(begun && (_TransactionMode == SqlTransactionMode.AUTO_COMMIT)) { await Provider.CommitAsync(cancellationToken).ConfigureAwait(false); }
			done = true;

			for(int i = 0; i < applied.Count; i++)
			{
				if((applied[i].Values is not null) || (applied[i].Statement.Query is null)) { continue; }
				applied[i] = (applied[i].Statement, await _ReadBackAsync(applied[i].Statement, cancellationToken).ConfigureAwait(false));
			}
			changes._Complete(applied, statements);
			if(failed) { changes._ErrorsChanged(); }
		}
		finally
		{
			if(!done)
			{
				try
				{
					await _UndoApplyAsync(begun, savepoint).ConfigureAwait(false);
				}
				catch(Exception) {}
			}
			_Release();
		}
	}


	/// <summary>Undoes an apply that has failed or been cancelled.</summary>
	/// <param name="begun">Determines if the apply has begun the transaction.</param>
	/// <param name="savepoint">Determines if the apply has created a savepoint.</param>
	/// <returns>Returns a task that completes when the apply has been undone.</returns>
	private async Task _UndoApplyAsync(bool begun, bool savepoint)
	{
		if(Provider.Transaction is null) return;

		if(begun) { await Provider.RollbackAsync(CancellationToken.None).ConfigureAwait(false); }
		else if(savepoint)
		{
			if(Language.GetRollbackToSavepointStatement(_APPLY_SAVEPOINT) is string rollback) { await _ExecuteNonQueryAsync(rollback, CancellationToken.None).ConfigureAwait(false); }
			if(Language.GetReleaseSavepointStatement(_APPLY_SAVEPOINT) is string release) { await _ExecuteNonQueryAsync(release, CancellationToken.None).ConfigureAwait(false); }
		}
	}


	/// <summary>Executes a statement without parameters and results in the open transaction.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private async Task _ExecuteNonQueryAsync(string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = Provider.Connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = Provider.Transaction;
		await Task.Run(() => cmd.ExecuteNonQueryAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes a statement of an apply.</summary>
	/// <remarks>The default implementation executes the statement with its parameters in the open transaction; statements with
	///          <c>RETURNING</c> (<see cref="SqlEditStatement.Returning"/>) return the values of the first row. DBMS implementations
	///          override it to return the written row in a way of their own; if they return no values, the row is read again with
	///          <see cref="SqlEditStatement.Query"/>.</remarks>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of affected rows, the values returned for the first row (NULL if the statement returns
	///          none) and the error (NULL if the statement has succeeded).</returns>
	/// <exception cref="OperationCanceledException">Thrown when the operation has been cancelled.</exception>
	protected virtual async Task<(long Count, object?[]? Values, Exception? Error)> _ExecuteEditAsync(SqlEditStatement statement, CancellationToken cancellationToken)
	{
		try
		{
			await using DbCommand cmd = _CreateCommand(statement.Text, statement.Parameters);
			using CancellationTokenRegistration reg = cancellationToken.Register(() =>
			{
				try { _CancelCommand(cmd); } catch(Exception) {}
			});

			if(!statement.Returning) { return (await Task.Run(() => cmd.ExecuteNonQueryAsync(cancellationToken), cancellationToken).ConfigureAwait(false), null, null); }

			await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
			long count = 0;
			object?[]? values = null;
			while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				if(count++ > 0) { continue; }
				values = new object?[reader.FieldCount];
				reader.GetValues(values!);
				for(int i = 0; i < values.Length; i++)
				{
					if(values[i] is DBNull) { values[i] = null; }
				}
			}
			return (count, values, null);
		}
		catch(Exception ex) when (!cancellationToken.IsCancellationRequested) { return (0, null, ex); }
	}


	/// <summary>Reads a written row again with the query of its statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the values, NULL if the row has not been found or the query has failed.</returns>
	private async Task<object?[]?> _ReadBackAsync(SqlEditStatement statement, CancellationToken cancellationToken)
	{
		try
		{
			await using DbCommand cmd = _CreateCommand(statement.Query!, statement.QueryParameters);
			await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
			if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { return null; }

			object?[] rval = new object?[reader.FieldCount];
			reader.GetValues(rval!);
			for(int i = 0; i < rval.Length; i++)
			{
				if(rval[i] is DBNull) { rval[i] = null; }
			}
			return (await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? null : rval);
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Ends the busy state that a bulk insert or a reader has begun.</summary>
	internal void _Release()
	{
		Volatile.Write(ref _Busy, 0);
	}


	/// <summary>Cancels a running command of a bulk insert or a reader.</summary>
	/// <param name="command">Command.</param>
	internal void _Cancel(DbCommand command)
	{
		_CancelCommand(command);
	}


	/// <summary>Records the rows of a bulk insert in the transaction log, if a transaction is open.</summary>
	/// <param name="statement">Statement that describes the bulk insert.</param>
	/// <param name="time">Time the first row has been inserted.</param>
	/// <param name="count">Number of rows.</param>
	internal void _RecordBulkInsert(SqlStatement statement, DateTimeOffset time, long count)
	{
		if(Provider.Transaction is null) return;
		_Log._AddChange(statement, time, count, null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the client commands.</summary>
	/// <remarks>Called once. Overrides add their commands to the result of the base implementation. The commands registered with
	///          <see cref="SqlClientCommands"/> are added afterwards, see <see cref="ClientCommands"/>.</remarks>
	/// <returns>Returns the client commands.</returns>
	protected virtual IReadOnlyList<ISqlClientCommand> _CreateClientCommands()
	{
		return [new _SetCommand(Language.ClientCommandPrefix), new _UnsetCommand(Language.ClientCommandPrefix),
				new _TransactionsCommand(Language.ClientCommandPrefix), new _HelpCommand(Language.ClientCommandPrefix)];
	}


	/// <summary>Gets the columns of the current result of a reader.</summary>
	/// <remarks>The default implementation takes base table, base column, key, expression and NULL information from
	///          <c>GetColumnSchema</c> where the driver provides it. If the driver reports no base table for any column (ODBC
	///          drivers without key information, for example), the base table of a simple query on one table is taken from
	///          the statement (<see cref="_GetSource(ISqlLanguage, string, IReadOnlyList{string})"/>, also with <c>*</c> among
	///          other items); otherwise the columns have no base information (and are not editable). Overrides read the
	///          information in a DBMS-specific way.</remarks>
	/// <param name="reader">Reader.</param>
	/// <param name="commandText">Text of the command that produced the reader.</param>
	/// <returns>Returns the columns.</returns>
	protected virtual IReadOnlyList<SqlColumn> _GetColumns(DbDataReader reader, string commandText)
	{
		ReadOnlyCollection<DbColumn>? schema = null;
		SqlColumn[] rval = new SqlColumn[reader.FieldCount];

		try
		{
			if(reader.CanGetColumnSchema()) { schema = reader.GetColumnSchema(); }
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { schema = null; }

		for(int i = 0; i < rval.Length; i++)
		{
			DbColumn? c = (((schema is not null) && (i < schema.Count)) ? schema[i] : null);
			string? table = null;
			string? schemaName = (string.IsNullOrEmpty(c?.BaseSchemaName) ? null : c.BaseSchemaName);
			string? tableName = (string.IsNullOrEmpty(c?.BaseTableName) ? null : c.BaseTableName);

			if(tableName is not null)
			{
				table = ((schemaName is null) ? Language.QuoteIdentifier(tableName) : Language.QuoteQualifiedName(schemaName, tableName));
			}

			rval[i] = new SqlColumn(i, reader.GetName(i), (reader.GetDataTypeName(i) ?? string.Empty), reader.GetFieldType(i), table,
									(string.IsNullOrEmpty(c?.BaseColumnName) ? null : c.BaseColumnName), schemaName, tableName,
									((c?.IsExpression == true) || ((c is not null) && (tableName is null))), c?.IsKey, c?.AllowDBNull);
		}
		if((rval.Length == 0) || rval.Any(m => m.BaseTableName is not null)) { return rval; }
		if(_GetSource(Language, commandText, rval.Select(m => m.Name).ToList()) is not { } source) { return rval; }

		(IReadOnlyList<string> sourceTable, IReadOnlyList<string?>? columns) = source;
		if((columns is not null) && (columns.Count != rval.Length)) { return rval; }

		string? sourceSchema = ((sourceTable.Count >= 2) ? sourceTable[^2] : null);
		string name = sourceTable[^1];
		string display = ((sourceSchema is null) ? Language.QuoteIdentifier(name) : Language.QuoteQualifiedName(sourceSchema, name));
		return rval.Select(m => ((columns is not null) && (columns[m.Ordinal] is null))
								? new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, null, null, null, null, true, null, m.AllowDbNull)
								: new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, display, (columns?[m.Ordinal] ?? m.Name), sourceSchema, name, false, null,
												m.AllowDbNull)).ToArray();
	}


	/// <summary>Creates the command for a statement.</summary>
	/// <remarks>The default implementation creates a command on <see cref="IDbProvider.Connection"/> in
	///          <see cref="IDbProvider.Transaction"/>.</remarks>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the command.</returns>
	protected virtual DbCommand _CreateCommand(SqlStatement statement)
	{
		DbCommand rval = Provider.Connection.CreateCommand();

		rval.CommandText = statement.Text;
		rval.Transaction = Provider.Transaction;

		return rval;
	}


	/// <summary>Creates a command with parameters in the open transaction.</summary>
	/// <remarks>Used for the statements of edits (<see cref="ApplyChangesAsync"/>, <see cref="ResolveConflictsAsync"/>), readers
	///          (<see cref="OpenReaderAsync"/>, <see cref="BeginBulkInsertAsync"/>) and queries of client commands. The default
	///          implementation creates a command on <see cref="IDbProvider.Connection"/> in <see cref="IDbProvider.Transaction"/>
	///          with a parameter for each value (<see cref="DBNull"/> for NULL); DBMS implementations override it to read values or
	///          send parameters in a way of their own.</remarks>
	/// <param name="sql">Text.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the command.</returns>
	protected virtual DbCommand _CreateCommand(string sql, IReadOnlyList<KeyValuePair<string, object?>> parameters)
	{
		DbCommand rval = Provider.Connection.CreateCommand();
		rval.CommandText = sql;
		rval.Transaction = Provider.Transaction;
		foreach(KeyValuePair<string, object?> i in parameters)
		{
			DbParameter p = rval.CreateParameter();
			p.ParameterName = i.Key;
			p.Value = (i.Value ?? DBNull.Value);
			rval.Parameters.Add(p);
		}
		return rval;
	}


	/// <summary>Executes a statement that is not a client command and not transaction control.</summary>
	/// <remarks>The command is started on the thread pool. Errors while reading rows end the rows and are returned as
	///          <see cref="SqlError"/> after the result set.</remarks>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results of the statement, without <see cref="SqlStatementStarted"/> and
	///          <see cref="SqlStatementFinished"/>.</returns>
	protected virtual async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																			  [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _CreateCommand(statement);
		_BindVariables(cmd);
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(cmd); } catch(Exception) {}
		});
		await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
		bool rows = false;

		do
		{
			if(reader.FieldCount == 0) { continue; }

			_ReadState state = new();
			rows = true;

			yield return new SqlResultSet(statement, _GetColumns(reader, cmd.CommandText), _ReadRowsAsync(reader, state, cancellationToken), options.MaxRows);

			if(state.Error is not null)
			{
				yield return new SqlError(statement, state.Error, _GetErrorPosition(state.Error, statement));
				yield break;
			}
		}
		while(await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));

		if(!rows) { yield return new SqlRowsAffected(statement, reader.RecordsAffected); }
	}


	/// <summary>Explains a statement that is not a client command and not transaction control
	///          (<see cref="SqlExecutionOptions.Explain"/>).</summary>
	/// <remarks>The default implementation throws <see cref="NotSupportedException"/>; DBMS implementations that return TRUE for
	///          <see cref="CanExplain"/> override it. They bind the variables (<see cref="_BindVariables"/>) as for the execution.</remarks>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the plan (<see cref="SqlPlan"/>) and any messages, without <see cref="SqlStatementStarted"/> and
	///          <see cref="SqlStatementFinished"/>.</returns>
	/// <exception cref="NotSupportedException">Thrown when the DBMS cannot explain statements.</exception>
	protected virtual IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		throw new NotSupportedException("databases:explain.notsupported".LookUp("This database cannot explain statements."));
	}


	/// <summary>Binds the bind variables that the text of a command refers to.</summary>
	/// <remarks>The default implementation adds a parameter for every distinct reference in
	///          <see cref="DbCommand.CommandText"/>, named as it is used, for example <c>:id</c> and <c>@id</c>, with the value
	///          of the variable (<see cref="DBNull"/> for NULL). DBMS implementations override it if their driver names
	///          parameters differently; they may change the command text.</remarks>
	/// <param name="command">Command.</param>
	/// <exception cref="InvalidOperationException">Thrown when a variable is not defined.</exception>
	protected virtual void _BindVariables(DbCommand command)
	{
		SqlBindVariables variables = _Variables;
		IReadOnlyList<SqlBindReference> refs = Language.GetBindReferences(command.CommandText, variables.GetPrefixes(Language));
		List<string> missing = [];

		foreach(string i in refs.Select(m => m.Text).Distinct(StringComparer.Ordinal))
		{
			SqlBindVariable? v = variables[i[1..]];
			if(v is null)
			{
				if(!missing.Contains(i[1..], StringComparer.OrdinalIgnoreCase)) { missing.Add(i[1..]); }
				continue;
			}

			DbParameter p = command.CreateParameter();
			p.ParameterName = i;
			p.Value = (v.Value ?? DBNull.Value);
			command.Parameters.Add(p);
		}

		if(missing.Count > 0) { throw _UndefinedError(missing); }
	}


	/// <summary>Executes a query with the bind variables and reads its first rows, for example for <c>/set</c>.</summary>
	/// <remarks>The query is executed on the thread pool in the current transaction.</remarks>
	/// <param name="sql">Query.</param>
	/// <param name="maxRows">Maximum number of rows to read.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of columns and the rows read; <see cref="DBNull"/> is returned as NULL.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a bind variable is not defined.</exception>
	protected internal async Task<(int Columns, IReadOnlyList<object?[]> Rows)> _QueryAsync(string sql, int maxRows, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(sql);

		await using DbCommand cmd = _CreateCommand(sql, []);
		_BindVariables(cmd);

		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(cmd); } catch(Exception) {}
		});
		await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);

		int columns = reader.FieldCount;
		List<object?[]> rows = [];
		while((columns > 0) && (rows.Count < maxRows) && await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			object?[] row = new object?[columns];
			reader.GetValues(row!);
			for(int i = 0; i < row.Length; i++)
			{
				if(row[i] is DBNull) { row[i] = null; }
			}
			rows.Add(row);
		}
		return (columns, rows);
	}


	/// <summary>Creates a bulk insert.</summary>
	/// <remarks>Called by <see cref="BeginBulkInsertAsync"/> after the interpreter has become busy and the transaction has been
	///          begun. The default implementation creates a <see cref="SqlBulkInsert"/>; DBMS implementations return an
	///          implementation of their own.</remarks>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="columns">Columns, with the types of the driver.</param>
	/// <param name="options">Options.</param>
	/// <param name="ownsTransaction">Determines if the bulk insert has begun the transaction itself.</param>
	/// <returns>Returns the bulk insert.</returns>
	protected virtual SqlBulkInsert _CreateBulkInsert(string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		return new SqlBulkInsert(this, table, columns, options, ownsTransaction);
	}


	/// <summary>Cancels a running command.</summary>
	/// <remarks>The method is called on any thread while the command is executing or its rows are read. The default implementation
	///          calls <see cref="DbCommand.Cancel"/>; DBMS implementations override it if their driver does not cancel that way,
	///          for example SQLite.</remarks>
	/// <param name="command">Command.</param>
	protected virtual void _CancelCommand(DbCommand command)
	{
		command.Cancel();
	}


	/// <summary>Gets the position of an error in a statement.</summary>
	/// <remarks>The default implementation returns NULL. DBMS implementations read the position from the exception of the driver,
	///          if it has one.</remarks>
	/// <param name="exception">Exception.</param>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the position in the statement, NULL if it is unknown.</returns>
	protected virtual int? _GetErrorPosition(Exception exception, SqlStatement statement)
	{
		return null;
	}


	/// <summary>Gets if a statement that has just been executed has changed the catalog
	///          (<see cref="SqlExecutedEventArgs.ChangesCatalog"/>, <see cref="SqlStatementFinished.ChangesCatalog"/>).</summary>
	/// <remarks><para>The default implementation returns TRUE for <see cref="SqlStatementKind.DDL"/>. DBMS that create objects
	///          implicitly, for example MongoDB with the first insert into a collection, override it.</para>
	///          <para>The method is called once after each executed statement, also after a failed one, whose result is ignored, but
	///          not for explained statements.</para></remarks>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns TRUE if the statement has changed the catalog.</returns>
	protected virtual bool _ChangesCatalog(SqlStatement statement)
	{
		return (statement.Kind == SqlStatementKind.DDL);
	}


	/// <summary>Raises the <see cref="Executed"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void _OnExecuted(SqlExecutedEventArgs e)
	{
		Executed?.Invoke(this, e);
	}


	/// <summary>Sets the transaction mode without checking if a script is running.</summary>
	/// <remarks>Used by client commands while the script is running.</remarks>
	/// <param name="mode">Transaction mode.</param>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open while switching to
	///                                             <see cref="SqlTransactionMode.AUTO_COMMIT"/>.</exception>
	/// <exception cref="NotSupportedException">Thrown when switching to <see cref="SqlTransactionMode.MANUAL"/> and the DBMS does not
	///                                         support transactions (<see cref="ISqlLanguage.SupportsTransactions"/>).</exception>
	protected internal void _SetTransactionMode(SqlTransactionMode mode)
	{
		if((mode == SqlTransactionMode.MANUAL) && (!Language.SupportsTransactions)) { throw _NoTransactionsError(); }
		if((mode == SqlTransactionMode.AUTO_COMMIT) && (_TransactionMode != mode) && (Provider.Transaction is not null))
		{
			throw new InvalidOperationException("databases:error.transactionopen".LookUp("A transaction is open. Commit or roll it back first."));
		}
		_TransactionMode = mode;
	}


	/// <summary>Finds the catalog item of a base table.</summary>
	/// <remarks>The default implementation looks the name up in the catalog cache, qualified with the schema if one is given.
	///          An unqualified name that several relations share is ambiguous, unless exactly one matches the case.</remarks>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="schema">Unquoted name of the schema (or database), NULL if unknown.</param>
	/// <param name="table">Unquoted name of the table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if the table has not been found or is ambiguous.</returns>
	protected virtual async ValueTask<ITableItem?> _FindTableAsync(SqlCatalogCache catalog, string? schema, string table, CancellationToken cancellationToken)
	{
		if(schema is not null) { return (await catalog.FindObjectAsync([schema, table], SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false) as ITableItem); }

		List<ICatalogItem> candidates = (await catalog.GetObjectsAsync(cancellationToken).ConfigureAwait(false))
										.Where(m => SqlCatalogCache.IsRelation(m) && string.Equals(m.Name, table, StringComparison.OrdinalIgnoreCase)).ToList();
		if(candidates.Count > 1) { candidates = candidates.Where(m => string.Equals(m.Name, table, StringComparison.Ordinal)).ToList(); }
		return ((candidates.Count == 1) ? (candidates[0] as ITableItem) : null);
	}


	/// <summary>Gets the clause that limits <c>UPDATE</c>, <c>DELETE</c> and queries to one row, so that a table without key can
	///          be edited by the values of its rows.</summary>
	/// <param name="table">Table without key.</param>
	/// <returns>Returns the clause, for example <c>LIMIT 1</c>; NULL if tables without key cannot be edited. The base
	///          implementation returns NULL.</returns>
	protected virtual string? _GetRowLimitClause(ITableItem table)
	{
		return null;
	}


	/// <summary>Gets the expression that gives the key of the row the session has inserted last, so that a row inserted without
	///          a key is read again (<see cref="SqlEditTable.InsertedKeyExpression"/>).</summary>
	/// <param name="table">Table.</param>
	/// <param name="keys">Key columns of the table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the expression, for example <c>LAST_INSERT_ID()</c>; NULL if there is none. The base implementation
	///          returns NULL; languages with <c>RETURNING</c> do not need it.</returns>
	protected virtual ValueTask<string?> _GetInsertedKeyExpressionAsync(ITableItem table, IReadOnlyList<string> keys, CancellationToken cancellationToken)
	{
		return ValueTask.FromResult<string?>(null);
	}


	/// <summary>Determines if a statement reads from a view.</summary>
	/// <remarks>The default implementation looks up every (qualified) name in the statement that is not followed by
	///          <c>(</c>; a name that is a view and no table counts.</remarks>
	/// <param name="statement">Statement, NULL if unknown.</param>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the statement reads from a view, otherwise returns FALSE.</returns>
	protected virtual async ValueTask<bool> _ReadsViewAsync(SqlStatement? statement, SqlCatalogCache catalog, CancellationToken cancellationToken)
	{
		if(statement is null) { return false; }

		string text = statement.Text;
		SqlToken[] tokens = Language.Tokenize(text).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToArray();
		HashSet<string> checkedNames = new(StringComparer.OrdinalIgnoreCase);

		for(int i = 0; i < tokens.Length; i++)
		{
			if(tokens[i].Kind is not (SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER)) { continue; }
			if((i > 0) && (tokens[i - 1].GetText(text) == ".")) { continue; }

			List<string> parts = [SqlCompletionAnalyzer.Unquote(tokens[i].GetText(text))];
			int j = i;
			while(((j + 2) < tokens.Length) && (tokens[j + 1].GetText(text) == ".") && (tokens[j + 2].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER))
			{
				j += 2;
				parts.Add(SqlCompletionAnalyzer.Unquote(tokens[j].GetText(text)));
			}
			if(((j + 1) < tokens.Length) && (tokens[j + 1].GetText(text) == "(")) { continue; }

			for(int k = 0; k < parts.Count; k++)
			{
				List<string> name = parts.GetRange(0, k + 1);
				if(!checkedNames.Add(string.Join("\u0001", name))) { continue; }
				if((await catalog.FindObjectAsync(name, SqlCatalogCache.IsView, cancellationToken).ConfigureAwait(false) is not null) &&
				   (await catalog.FindObjectAsync(name, SqlCatalogCache.IsTable, cancellationToken).ConfigureAwait(false) is null))
				{
					return true;
				}
			}
			i = j;
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlInterpreter                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler<SqlExecutedEventArgs>? Executed;


	/// <inheritdoc/>
	public IDbProvider Provider
	{
		get;
	}


	/// <inheritdoc/>
	public ISqlLanguage Language
	{
		get;
	}


	/// <inheritdoc/>
	public SqlTransactionMode TransactionMode
	{
		get { return _TransactionMode; }
		set
		{
			if(IsBusy) { throw new InvalidOperationException("A script is running."); }
			_SetTransactionMode(value);
		}
	}


	/// <inheritdoc/>
	public bool IsBusy
	{
		get { return (Volatile.Read(ref _Busy) != 0); }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns FALSE; DBMS implementations override it together with
	///          <see cref="_ExplainStatementAsync"/>.</remarks>
	public virtual bool CanExplain
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <remarks>The commands of the interpreter (<see cref="_CreateClientCommands"/>), followed by the commands registered with
	///          <see cref="SqlClientCommands"/> when they are accessed first.</remarks>
	public IReadOnlyList<ISqlClientCommand> ClientCommands
	{
		get
		{
			if(_ClientCommands is null)
			{
				IReadOnlyList<ISqlClientCommand> own = _CreateClientCommands();
				_ClientCommands = [.. own, .. SqlClientCommands.Create(Language.ClientCommandPrefix, own)];
			}
			return _ClientCommands;
		}
	}


	/// <inheritdoc/>
	public SqlBindVariables BindVariables
	{
		get { return _Variables; }
		set
		{
			ArgumentNullException.ThrowIfNull(value);
			_Variables = value;
		}
	}


	/// <inheritdoc/>
	public SqlTransactionLog TransactionLog
	{
		get { return _Log; }
		set
		{
			ArgumentNullException.ThrowIfNull(value);
			_Log = value;
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetBindVariableNames(string script)
	{
		return _ScanBindVariables(script, false);
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetUndefinedBindVariables(string script)
	{
		return _ScanBindVariables(script, true);
	}


	/// <inheritdoc/>
	public virtual async Task<ISqlBulkInsert> BeginBulkInsertAsync(string table, IReadOnlyList<string> columns, SqlBulkOptions? options = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(table);
		ArgumentNullException.ThrowIfNull(columns);
		if((columns.Count == 0) || columns.Any(string.IsNullOrEmpty)) { throw new ArgumentException("No column is given.", nameof(columns)); }

		_Acquire();
		bool own = false;
		try
		{
			if((Provider.Transaction is null) && Language.SupportsTransactions)
			{
				await Provider.BeginTransactionAsync(null, cancellationToken).ConfigureAwait(false);
				own = (_TransactionMode == SqlTransactionMode.AUTO_COMMIT);
			}

			IReadOnlyList<SqlColumn> cols;
			string sql = ("SELECT " + string.Join(", ", columns.Select(Language.QuoteIdentifier)) + " FROM " + table + " WHERE 1 = 0");
			(DbCommand cmd, DbDataReader reader) = await _OpenAsync(sql, cancellationToken).ConfigureAwait(false);
			await using(cmd)
			await using(reader)
			{
				cols = _GetColumns(reader, sql);
			}
			return _CreateBulkInsert(table, cols, (options ?? SqlBulkOptions.Default), own);
		}
		catch(Exception)
		{
			if(own && (Provider.Transaction is not null))
			{
				try
				{
					await Provider.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
				}
				catch(Exception) {}
			}
			_Release();
			throw;
		}
	}


	/// <inheritdoc/>
	public virtual async Task<ISqlRowReader> OpenReaderAsync(string query, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(query);

		_Acquire();
		try
		{
			(DbCommand cmd, DbDataReader reader) = await _OpenAsync(query, cancellationToken).ConfigureAwait(false);
			try
			{
				return new _SqlRowReader(this, cmd, reader, ((reader.FieldCount == 0) ? [] : _GetColumns(reader, query)));
			}
			catch(Exception)
			{
				await reader.DisposeAsync().ConfigureAwait(false);
				await cmd.DisposeAsync().ConfigureAwait(false);
				throw;
			}
		}
		catch(Exception)
		{
			_Release();
			throw;
		}
	}


	/// <inheritdoc/>
	/// <remarks>A second script that is started while one is running fails when its results are enumerated.</remarks>
	public virtual IAsyncEnumerable<SqlResult> ExecuteAsync(string script, SqlExecutionOptions? options = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		if(Provider.State != DbProviderState.OPEN) { throw new InvalidOperationException("The provider is not open."); }
		if(IsBusy) { throw new InvalidOperationException("A script is already running."); }

		IReadOnlyList<string> undefined = GetUndefinedBindVariables(script);
		if(undefined.Count > 0) { throw _UndefinedError(undefined); }

		return _ExecuteScriptAsync(script, (options ?? SqlExecutionOptions.Default), cancellationToken);
	}


	/// <summary>Determines if and how a result can be edited.</summary>
	/// <remarks><para>A column can be edited if it comes from a base table that is found in the catalog, can be updated and has
	///          all its key columns (<see cref="ITableItem.GetKeyColumnsAsync"/>) in the result. Results of statements that read
	///          from views cannot be edited, even if the driver reports the tables behind the view. Rows can be inserted and deleted
	///          if all base columns come from one table.</para>
	///          <para>A table without key can be edited if the language limits statements to one row
	///          (<see cref="_GetRowLimitClause"/>) and the result contains all its columns: rows are found by the values of the
	///          columns that can be compared (<see cref="SqlEditTable.LimitClause"/>).</para>
	///          <para>The base tables are taken from the column metadata (<see cref="SqlColumn.BaseSchemaName"/>,
	///          <see cref="SqlColumn.BaseTableName"/>); DBMS adjust the lookup with <see cref="SqlInterpreter._FindTableAsync"/>
	///          and the view check with <see cref="SqlInterpreter._ReadsViewAsync"/>.</para></remarks>
	/// <param name="table">Result.</param>
	/// <param name="catalog">Catalog cache of the connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the target.</returns>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public virtual async Task<SqlEditTarget> GetEditTargetAsync(SqlTable table, SqlCatalogCache catalog, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(catalog);

		List<IGrouping<(string Schema, string Table), SqlColumn>> groups = table.Columns.Where(m => (!m.IsExpression) && (m.BaseTableName is not null) && (m.BaseColumn is not null))
																			   .GroupBy(m => ((m.BaseSchemaName ?? string.Empty), m.BaseTableName!), _NameComparer.Instance)
																			   .ToList();
		if(groups.Count == 0) { return SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.EXPRESSION); }
		if(await _ReadsViewAsync(table.Statement, catalog, cancellationToken).ConfigureAwait(false)) { return SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.VIEW); }

		Dictionary<SqlColumn, (SqlEditTable? Table, SqlEditRestriction Restriction)> map = [];
		foreach(IGrouping<(string Schema, string Table), SqlColumn> i in groups)
		{
			ITableItem? item = await _FindTableAsync(catalog, ((i.Key.Schema.Length == 0) ? null : i.Key.Schema), i.Key.Table, cancellationToken).ConfigureAwait(false);
			if((item is not null) && SqlCatalogCache.IsView(item)) { return SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.VIEW); }
			if(item is null)
			{
				foreach(SqlColumn j in i) { map[j] = (null, SqlEditRestriction.UNKNOWN_TABLE); }
				continue;
			}

			IReadOnlyList<IColumnItem> columns = await item.GetColumnsAsync(cancellationToken).ConfigureAwait(false);
			IReadOnlyList<string> keys = await item.GetKeyColumnsAsync(cancellationToken).ConfigureAwait(false);
			string? limit = null;
			if((keys.Count == 0) && (_GetRowLimitClause(item) is string clause) && (columns.Count > 0) &&
			   columns.All(m => i.Any(n => string.Equals(n.BaseColumn, m.Name, StringComparison.OrdinalIgnoreCase))))
			{
				keys = columns.Where(m => i.First(n => string.Equals(n.BaseColumn, m.Name, StringComparison.OrdinalIgnoreCase)) is SqlColumn c && Language.IsComparable(c) &&
										 (c.Type != typeof(float)) && (c.Type != typeof(double)) && (c.Type != typeof(byte[])))
							  .Select(m => m.Name).ToList();
				if(keys.Count > 0) { limit = clause; }
			}
			List<int> keyOrdinals = [];
			foreach(string j in keys)
			{
				SqlColumn? c = i.FirstOrDefault(m => string.Equals(m.BaseColumn, j, StringComparison.OrdinalIgnoreCase));
				if(c is null)
				{
					keyOrdinals.Clear();
					break;
				}
				keyOrdinals.Add(c.Ordinal);
			}

			SqlEditTable t = new(item, i.Select(m => m.Ordinal).ToList(), keys, keyOrdinals, (item.IsUpdatable ? SqlEditRestriction.NONE : SqlEditRestriction.READ_ONLY), limit,
								 ((limit is null) ? await _GetInsertedKeyExpressionAsync(item, keys, cancellationToken).ConfigureAwait(false) : null));
			HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
			foreach(SqlColumn j in i)
			{
				SqlEditRestriction r = t.Restriction;
				if(r == SqlEditRestriction.NONE)
				{
					if(!seen.Add(j.BaseColumn!)) { r = SqlEditRestriction.DUPLICATE; }
					else if(!columns.Any(m => string.Equals(m.Name, j.BaseColumn, StringComparison.OrdinalIgnoreCase))) { r = SqlEditRestriction.SYSTEM_COLUMN; }
				}
				map[j] = (t, r);
			}
		}

		return new SqlEditTarget(table, table.Columns.Select(m => map.TryGetValue(m, out var v) ? new SqlEditColumn(m, v.Table, v.Restriction)
																									: new SqlEditColumn(m, null, SqlEditRestriction.EXPRESSION)).ToList());
	}


	/// <summary>Gets the query that reads the rows of a table for editing them, for example in the table editor.</summary>
	/// <remarks><para>The query selects all columns of the table (<c>*</c>); key columns that are no columns of the table in the
	///          catalog, like the <c>rowid</c> of SQLite, are selected before them, so that the result can be edited
	///          (<see cref="GetEditTargetAsync"/>). The filter becomes the <c>WHERE</c> clause and the order the <c>ORDER BY</c>
	///          clause; each clause starts on a new line, so a comment at the end of the filter does not hide the order.</para>
	///          <para>The number of rows is limited with <see cref="SqlExecutionOptions.MaxRows"/>, not in the query. DBMS whose
	///          SQL differs override this method.</para></remarks>
	/// <param name="table">Table.</param>
	/// <param name="filter">Condition of the <c>WHERE</c> clause, NULL or empty for all rows.</param>
	/// <param name="order">Expressions of the <c>ORDER BY</c> clause, NULL or empty for no order.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the query.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the table is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the filter or the order would make more than one statement, for example
	///                                      because it contains a semicolon.</exception>
	public virtual async Task<string> GetTableQueryAsync(ITableItem table, string? filter = null, string? order = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);

		IReadOnlyList<IColumnItem> columns = await table.GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		IReadOnlyList<string> keys = await table.GetKeyColumnsAsync(cancellationToken).ConfigureAwait(false);
		string name = (string.IsNullOrEmpty(table.QualifiedName) ? Language.QuoteIdentifier(table.Name) : table.QualifiedName);

		string rval = "SELECT ";
		foreach(string i in keys.Where(m => !columns.Any(n => string.Equals(n.Name, m, StringComparison.OrdinalIgnoreCase)))) { rval += Language.QuoteIdentifier(i) + ", "; }
		rval += "*\nFROM " + name;
		if(!string.IsNullOrWhiteSpace(filter)) { rval += "\nWHERE " + filter.Trim(); }
		if(!string.IsNullOrWhiteSpace(order)) { rval += "\nORDER BY " + order.Trim(); }

		if(Language.Split(rval).Count != 1) { throw new ArgumentException("databases:edit.error.tablequery".LookUp("The filter and the order must not contain more than one statement.")); }
		return rval;
	}


	/// <summary>Applies the changes of an edited result.</summary>
	/// <remarks><para>The statements of <see cref="SqlTableChanges.GetStatements"/> are executed one after the other with
	///          parameters; each must affect exactly one row. Without an open transaction, the changes are applied in a transaction
	///          of their own, committed at the end in <see cref="SqlTransactionMode.AUTO_COMMIT"/> and left open in
	///          <see cref="SqlTransactionMode.MANUAL"/>. With an open transaction, they are applied in it, in a savepoint where the
	///          language has savepoints.</para>
	///          <para>If a statement fails, the changes are rolled back (the own transaction or to the savepoint), the error is
	///          reported and stored in <see cref="SqlEditRow.Error"/>, and the changes stay pending. Without savepoints, statements
	///          that succeeded before stay applied in the open transaction.</para>
	///          <para>If the DBMS does not support transactions (<see cref="ISqlLanguage.SupportsTransactions"/>), every statement
	///          takes effect immediately: the rows whose statements succeeded before a failure are applied, the others stay
	///          pending.</para>
	///          <para>The results report the statements like <see cref="ExecuteAsync"/> (<see cref="SqlStatementStarted"/>,
	///          <see cref="SqlRowsAffected"/> or <see cref="SqlError"/>, <see cref="SqlStatementFinished"/>), so they can be shown
	///          in a run log; <see cref="Executed"/> occurs for each, and the transaction log records them in manual mode or in
	///          an open transaction. After the last result, the result contains the written rows (read back with <c>RETURNING</c>
	///          or a query by the key) and the applied changes are cleared.</para>
	///          <para>Like a script, the apply holds the interpreter busy until the results have been enumerated.</para></remarks>
	/// <param name="changes">Changes.</param>
	/// <param name="cancellationToken">Cancellation token; cancelling rolls the changes back.</param>
	/// <returns>Returns the results.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the changes are NULL.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the provider is not open or a script is running.</exception>
	public virtual IAsyncEnumerable<SqlResult> ApplyChangesAsync(SqlTableChanges changes, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(changes);
		if(Provider.State != DbProviderState.OPEN) { throw new InvalidOperationException("The provider is not open."); }
		if(IsBusy) { throw new InvalidOperationException("A script is already running."); }

		return _ApplyAsync(changes, changes.GetStatements(Language), cancellationToken);
	}


	/// <summary>Resolves the conflicts of an apply.</summary>
	/// <remarks><para>Every row with <see cref="SqlEditRow.IsConflict"/> is read again by its original key, table by table, in the
	///          session (and transaction) of the interpreter; the values become its original values
	///          (<see cref="SqlTableChanges.Rebase"/>). With <paramref name="keepChanges"/>, the changes stay pending and the next
	///          apply overwrites the row; otherwise they are discarded and the row shows the current values. A row that does not exist
	///          anymore is removed.</para>
	///          <para>Statements are not recorded in the transaction log or reported as results.</para></remarks>
	/// <param name="changes">Changes.</param>
	/// <param name="keepChanges">Determines if the changes are kept.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows that have been read again.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the changes are NULL.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the provider is not open or a script is running.</exception>
	public virtual async Task<int> ResolveConflictsAsync(SqlTableChanges changes, bool keepChanges, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(changes);
		if(Provider.State != DbProviderState.OPEN) { throw new InvalidOperationException("The provider is not open."); }
		if(IsBusy) { throw new InvalidOperationException("A script is already running."); }

		_Acquire();
		try
		{
			int rval = 0;
			foreach(SqlEditRow row in changes.Rows.Where(m => m.IsConflict && (m.Original is not null)).ToList())
			{
				foreach(SqlEditTable table in changes.Target.Tables.Where(m => m.IsEditable))
				{
					if(changes._GetRowQuery(Language, row, table) is not (string query, IReadOnlyList<KeyValuePair<string, object?>> parameters)) { continue; }

					object?[]? current = null;
					await using(DbCommand cmd = _CreateCommand(query, parameters))
					{
						await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
						if(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
						{
							current = row.GetValues();
							for(int i = 0; (i < table.Ordinals.Count) && (i < reader.FieldCount); i++)
							{
								object? v = reader.GetValue(i);
								current[table.Ordinals[i]] = ((v is DBNull) ? null : v);
							}
						}
					}
					changes.Rebase(row, table, current, keepChanges);
					if(current is null) { break; }
				}
				rval++;
			}
			return rval;
		}
		finally { _Release(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _ReadState                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class receives the error of a row reader.</summary>
	private sealed class _ReadState
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the error, NULL if the rows have been read without error.</summary>
		public Exception? Error
		{
			get; set;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _NameComparer                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class compares schema and table names ignoring the case.</summary>
	private sealed class _NameComparer: IEqualityComparer<(string Schema, string Table)>
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public static properties                                                                                     //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the instance.</summary>
		public static _NameComparer Instance
		{
			get;
		} = new();



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IEqualityComparer                                                                                //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public bool Equals((string Schema, string Table) x, (string Schema, string Table) y)
		{
			return (string.Equals(x.Schema, y.Schema, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Table, y.Table, StringComparison.OrdinalIgnoreCase));
		}


		/// <inheritdoc/>
		public int GetHashCode((string Schema, string Table) obj)
		{
			return HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Schema), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Table));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Transaction of the provider committed or rolled back: the transaction log records the end.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>A rollback while the provider is not open is recorded as <see cref="SqlTransactionEnd.CONNECTION_CLOSED"/>.</remarks>
	private void _Provider_TransactionChanged(object? sender, DbTransactionEventArgs e)
	{
		switch(e.Change)
		{
			case DbTransactionChange.COMMITTED:
				_Log._End(SqlTransactionEnd.COMMITTED, DateTimeOffset.Now);
				break;
			case DbTransactionChange.ROLLED_BACK:
				_Log._End(((Provider.State == DbProviderState.OPEN) ? SqlTransactionEnd.ROLLED_BACK : SqlTransactionEnd.CONNECTION_CLOSED), DateTimeOffset.Now);
				break;
		}
	}
}
