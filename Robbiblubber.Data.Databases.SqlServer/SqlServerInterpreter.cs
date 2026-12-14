namespace Robbiblubber.Data.Databases.SqlServer;

using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;

using Microsoft.Data.SqlClient;

using Robbiblubber.Localization;

using SqlClientError = Microsoft.Data.SqlClient.SqlError;
using SqlError = Robbiblubber.Data.Databases.SqlError;



/// <summary>This class implements the SQL interpreter for SQL Server.</summary>
/// <remarks><para><b>Batches.</b> The language splits scripts at <c>GO</c> and, where a batch does not need its context, at
///          <c>;</c> (see <see cref="SqlServerLanguage"/>). <c>GO n</c> executes the batch before it again until it has run n
///          times; the repeated batch may not hold client commands, sqlcmd commands or transaction statements.</para>
///          <para><b>Messages.</b> Messages of the server (<c>PRINT</c>, <c>RAISERROR</c> up to severity 10, informational
///          messages such as the change of the database after <c>USE</c>) are returned as <see cref="SqlMessage"/> after the
///          result during which they arrived. With SqlClient, messages of <c>RAISERROR</c> name their number, severity, state,
///          procedure and line (<see cref="SqlServerCapabilities.MESSAGE_DETAILS"/>). As guest of an ODBC connection, the SQL
///          states and the name of the driver are removed from errors and messages.</para>
///          <para><b>Error positions.</b> The line of an error (<see cref="SqlException.LineNumber"/>) is mapped to the start of
///          that line in the statement, unless the error has been raised in another module than the one the statement
///          creates.</para>
///          <para><b>Bind variables</b> (<c>:name</c>) are sent as parameters <c>@name</c> with SqlClient; the text is rewritten
///          with the same length, so positions stay the same. A batch that declares a local variable with the name of a bind
///          variable it uses fails. Other drivers bind as their host provider does.</para>
///          <para><b>sqlcmd.</b> <c>:setvar name value</c> defines a variable that <c>$(name)</c> refers to in the following
///          statements of the script; outside of strings and comments, an undefined variable is an error. The variables
///          <c>SQLCMDSERVER</c> and <c>SQLCMDDBNAME</c> are predefined. <c>:on error exit</c> stops the script at the next error,
///          <c>:on error ignore</c> goes on; without it, <see cref="SqlExecutionOptions.StopOnError"/> applies. <c>:r</c> is not
///          supported and returns a hint; the other commands and <c>!!</c> are skipped with a warning. Variables apply until the
///          interpreter is disposed (like <c>/set</c>), so statements can be executed one by one; the error mode applies to one
///          script.</para>
///          <para><b>Transactions.</b> <c>BEGIN TRAN</c>, <c>COMMIT</c> and <c>ROLLBACK</c> control the transaction of the client;
///          <c>SAVE TRAN name</c> and <c>ROLLBACK TRAN name</c> are savepoints in it. <c>COMMIT</c> and <c>ROLLBACK</c> without a
///          transaction of the client go to the server. After statements that may change the transaction on the server (for
///          example batches with <c>COMMIT</c>, <c>SET XACT_ABORT</c> or procedure calls) and after errors in a transaction, the
///          interpreter compares the transaction of the server with its own: a transaction the server has ended is closed, a
///          transaction the client does not know and a transaction that cannot be committed any more are reported as
///          warnings.</para>
///          <para><b>Explain.</b> Statements are explained with <c>SET SHOWPLAN_XML</c> (estimated) or, with
///          <see cref="SqlServerOptions.ExplainAnalyze"/>, executed with <c>SET STATISTICS XML</c> and rolled back (actual); see
///          <see cref="_ExplainStatementAsync"/>.</para>
///          <para>Commands of statements have no timeout.</para></remarks>
public sealed class SqlServerInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Query of the transaction state of the session.</summary>
	private const string _TRANSACTION_QUERY = "SELECT @@TRANCOUNT, XACT_STATE()";

	/// <summary>Prefix of parameters of SqlClient.</summary>
	private const char _PARAMETER_PREFIX = '@';

	/// <summary>Comment that stands for <c>TOP (1)</c> in statements of edits (see <see cref="_GetRowLimitClause"/>); commands
	///          replace it with <c>TOP (1)</c> after the verb.</summary>
	private const string _ROW_LIMIT = "/* TOP (1) */";

	/// <summary>Name of the parameter with the original value of the <c>rowversion</c> column.</summary>
	private const string _ROWVERSION_PARAMETER = ":rqoon_rv";

	/// <summary>Error number for an <c>OUTPUT</c> clause without <c>INTO</c> on a table with enabled triggers.</summary>
	private const int _OUTPUT_TRIGGER_ERROR = 334;

	/// <summary>Name of the savepoint in which statements are executed for their actual plan in an open transaction.</summary>
	private const string _EXPLAIN_SAVEPOINT = "rqoon_explain";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>State of sqlcmd of the running script, with the variables of all scripts.</summary>
	private _SqlCmdState _SqlCmd = new(true, new(StringComparer.OrdinalIgnoreCase));

	/// <summary><c>rowversion</c> columns of the tables of edit targets: quoted name and ordinal in the result.</summary>
	private readonly ConditionalWeakTable<SqlEditTable, Tuple<string, int>> _RowVersions = new();

	/// <summary>Database of the query whose edit target is determined (three-part name), NULL for the database of the
	///          connection.</summary>
	private string? _EditDatabase = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public SqlServerInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position of the start of a line in a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="line">Line, starting with 1.</param>
	/// <returns>Returns the position of the first character of the line that is no white space; NULL if the text has no such
	///          line.</returns>
	internal static int? _GetLinePosition(string text, int line)
	{
		if(line < 1) { return null; }

		int rval = 0;
		for(int i = 1; i < line; i++)
		{
			int n = text.IndexOf('\n', rval);
			if(n < 0) { return null; }
			rval = n + 1;
		}
		while((rval < text.Length) && (text[rval] is ' ' or '\t' or '\r')) { rval++; }

		return ((rval < text.Length) ? rval : Math.Max(text.Length - 1, 0));
	}


	/// <summary>Gets the text of a message of the server.</summary>
	/// <param name="error">Message.</param>
	/// <param name="details">Determines if the number, severity, state, procedure and line are added to messages of
	///                       <c>RAISERROR</c> (number 50000 and above).</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetMessageText(SqlClientError error, bool details)
	{
		if((!details) || (error.Number < 50000)) { return error.Message; }

		StringBuilder rval = new();
		rval.Append(error.Message).Append(" (Msg ").Append(error.Number.ToString(CultureInfo.InvariantCulture))
			.Append(", Level ").Append(error.Class.ToString(CultureInfo.InvariantCulture))
			.Append(", State ").Append(error.State.ToString(CultureInfo.InvariantCulture));
		if(!string.IsNullOrEmpty(error.Procedure)) { rval.Append(", Procedure ").Append(error.Procedure); }
		if(error.LineNumber > 0) { rval.Append(", Line ").Append(error.LineNumber.ToString(CultureInfo.InvariantCulture)); }

		return rval.Append(')').ToString();
	}


	/// <summary>Gets the severity of a message of the server.</summary>
	/// <param name="error">Message.</param>
	/// <returns>Returns <see cref="SqlMessageSeverity.WARNING"/> for warnings (<c>Warning:</c>), <see cref="SqlMessageSeverity.INFO"/>
	///          for severity 0 and <see cref="SqlMessageSeverity.NOTICE"/> otherwise.</returns>
	internal static SqlMessageSeverity _GetSeverity(SqlClientError error)
	{
		if(error.Message.StartsWith("Warning:", StringComparison.OrdinalIgnoreCase)) { return SqlMessageSeverity.WARNING; }
		return ((error.Class == 0) ? SqlMessageSeverity.INFO : SqlMessageSeverity.NOTICE);
	}


	/// <summary>Parses the arguments of <c>:setvar</c>.</summary>
	/// <param name="arguments">Arguments.</param>
	/// <returns>Returns the name and the value; the value is NULL if the command removes the variable. Returns NULL if the
	///          arguments are invalid.</returns>
	internal static (string Name, string? Value)? _ParseSetVar(string arguments)
	{
		string t = arguments.Trim();
		int n = 0;
		while((n < t.Length) && (!char.IsWhiteSpace(t[n]))) { n++; }

		string name = t[..n];
		if((name.Length == 0) || (!name.All(m => char.IsLetterOrDigit(m) || (m is '_' or '-')))) { return null; }

		string value = t[n..].Trim();
		if(value.Length == 0) { return (name, null); }
		if(value[0] != '"') { return (name, value); }

		StringBuilder rval = new();
		for(int i = 1; i < value.Length; i++)
		{
			if(value[i] != '"')
			{
				rval.Append(value[i]);
				continue;
			}
			if(((i + 1) < value.Length) && (value[i + 1] == '"'))
			{
				rval.Append('"');
				i++;
				continue;
			}
			return ((value[(i + 1)..].Trim().Length == 0) ? (name, rval.ToString()) : null);
		}
		return null;
	}


	/// <summary>Replaces the references to sqlcmd variables (<c>$(name)</c>) in a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="lookup">Function that returns the value of a variable, NULL if it is not defined.</param>
	/// <returns>Returns the text. References in strings to variables that are not defined stay as they are; references in
	///          comments are not replaced.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a reference outside of strings refers to a variable that is not
	///                                             defined.</exception>
	internal static string _Substitute(string text, Func<string, string?> lookup)
	{
		if(!text.Contains("$(", StringComparison.Ordinal)) { return text; }

		StringBuilder rval = new();
		int last = 0;
		foreach(SqlToken i in SqlServerLanguage.Instance.Tokenize(text))
		{
			if(i.Kind == SqlTokenKind.COMMENT) { continue; }

			bool literal = (i.Kind is SqlTokenKind.STRING or SqlTokenKind.QUOTED_IDENTIFIER);
			int end = i.Start + i.Length;
			for(int p = text.IndexOf("$(", i.Start, i.Length, StringComparison.Ordinal); p >= 0;
				p = (((p + 2) < end) ? text.IndexOf("$(", p + 2, end - p - 2, StringComparison.Ordinal) : -1))
			{
				int close = text.IndexOf(')', p + 2, end - p - 2);
				if(close < 0) { break; }

				string name = text[(p + 2)..close];
				if((name.Length == 0) || (!name.All(m => char.IsLetterOrDigit(m) || (m is '_' or '-')))) { continue; }

				string? value = lookup(name);
				if(value is null)
				{
					if(literal) { continue; }
					throw new InvalidOperationException("sqlserver:sqlcmd.undefined".LookUp("The sqlcmd variable $name is not defined. Define it with :setvar first.", ("name", name)));
				}

				rval.Append(text, last, p - last).Append(value);
				last = close + 1;
			}
		}
		if(last == 0) { return text; }

		return rval.Append(text, last, text.Length - last).ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the first error of a SqlClient exception.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the first error with a severity above 10, NULL if the exception is no SqlClient exception.</returns>
	private static SqlClientError? _GetError(Exception exception)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(i is SqlException e) { return (e.Errors.Cast<SqlClientError>().FirstOrDefault(m => m.Class > 10) ?? e.Errors.Cast<SqlClientError>().FirstOrDefault()); }
		}
		return null;
	}


	/// <summary>Rewrites the bind variables of a text to parameters of SqlClient.</summary>
	/// <param name="text">Text.</param>
	/// <param name="references">References to bind variables in the text.</param>
	/// <returns>Returns the text, with each reference as <c>@name</c> in the spelling of its first use, and the names of the
	///          parameters in the order of their first use.</returns>
	private static (string Text, IReadOnlyList<SqlBindReference> Parameters) _Rewrite(string text, IReadOnlyList<SqlBindReference> references)
	{
		char[] rval = text.ToCharArray();
		List<SqlBindReference> parameters = [];

		foreach(SqlBindReference i in references)
		{
			SqlBindReference first = (parameters.FirstOrDefault(m => string.Equals(m.Name, i.Name, StringComparison.OrdinalIgnoreCase)) ?? i);
			if(ReferenceEquals(first, i)) { parameters.Add(i); }

			rval[i.Start] = _PARAMETER_PREFIX;
			first.Name.CopyTo(0, rval, i.Start + 1, first.Name.Length);
		}
		return (new string(rval), parameters);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Replaces the row limit comment (<see cref="_ROW_LIMIT"/>) with <c>TOP (1)</c> after the verb of a statement.</summary>
	/// <param name="sql">Text.</param>
	/// <returns>Returns the text.</returns>
	private static string _ApplyRowLimit(string sql)
	{
		int n = sql.IndexOf(_ROW_LIMIT, StringComparison.Ordinal);
		if(n < 0) { return sql; }

		sql = sql.Remove(n, _ROW_LIMIT.Length);
		if((n > 0) && (sql[n - 1] == ' ')) { sql = sql.Remove(n - 1, 1); }

		int verb = 0;
		while((verb < sql.Length) && char.IsWhiteSpace(sql[verb])) { verb++; }
		while((verb < sql.Length) && char.IsLetter(sql[verb])) { verb++; }
		return sql.Insert(verb, " TOP (1)");
	}


	/// <summary>Finds a keyword in a statement outside of identifiers, strings and comments.</summary>
	/// <param name="text">Text.</param>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns the position of the first occurrence, -1 if the keyword has not been found.</returns>
	private int _FindKeyword(string text, string keyword)
	{
		foreach(SqlToken i in Language.Tokenize(text))
		{
			if((i.Kind is SqlTokenKind.KEYWORD or SqlTokenKind.IDENTIFIER) && string.Equals(i.GetText(text), keyword, StringComparison.OrdinalIgnoreCase)) { return i.Start; }
		}
		return -1;
	}


	/// <summary>Gets the name of the database the connection uses.</summary>
	/// <returns>Returns the name, NULL if the driver does not tell it.</returns>
	private string? _GetConnectionDatabase()
	{
		try
		{
			return (string.IsNullOrEmpty(Provider.Connection.Database) ? null : Provider.Connection.Database);
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return null; }
	}


	/// <summary>Gets the name an edit statement uses for a table.</summary>
	/// <remarks>Tables of the home database have names without database; if the connection uses another database
	///          (<c>USE</c>), the name is qualified with the home database.</remarks>
	/// <param name="table">Table.</param>
	/// <returns>Returns the name to use instead of <see cref="SqlEditTable.Name"/>, NULL if the name is right.</returns>
	private string? _GetTargetName(SqlServerTableItem table)
	{
		if((!table.Database.IsHome) || (_GetConnectionDatabase() is not string current)) { return null; }
		return (string.Equals(current, table.Database.Name, StringComparison.OrdinalIgnoreCase) ? null : table.FullName);
	}


	/// <summary>Executes an edit statement as a batch that returns the number of affected rows and, for an insert into a table
	///          with identity, the inserted row.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <param name="parameters">Parameters.</param>
	/// <param name="query">Query that reads the inserted row in the same batch, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of affected rows and the values of the row (NULL if none have been read).</returns>
	private async Task<(long Count, object?[]? Values)> _ExecuteBatchAsync(string text, IReadOnlyList<KeyValuePair<string, object?>> parameters, string? query, CancellationToken cancellationToken)
	{
		string batch = (text + ";\nSELECT @@ROWCOUNT" + ((query is null) ? string.Empty : (";\n" + query)));
		await using DbCommand cmd = _CreateCommand(batch, parameters);
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(cmd); } catch(Exception) {}
		});

		await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
		long count = 0;
		while(reader.FieldCount == 0)
		{
			if(!await reader.NextResultAsync(cancellationToken).ConfigureAwait(false)) { return (0, null); }
		}
		if(await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { count = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture); }
		if((query is null) || (!await reader.NextResultAsync(cancellationToken).ConfigureAwait(false))) { return (count, null); }

		return (count, await _ReadRowAsync(reader, cancellationToken).ConfigureAwait(false));
	}


	/// <summary>Reads the first row of a result and skips the others.</summary>
	/// <param name="reader">Reader.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the values (NULL for <see cref="DBNull"/>), NULL if the result has no rows.</returns>
	private static async Task<object?[]?> _ReadRowAsync(DbDataReader reader, CancellationToken cancellationToken)
	{
		if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { return null; }

		object?[] rval = new object?[reader.FieldCount];
		reader.GetValues(rval!);
		for(int i = 0; i < rval.Length; i++)
		{
			if(rval[i] is DBNull) { rval[i] = null; }
		}
		return rval;
	}


	/// <summary>Gets the value of a sqlcmd variable.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the value, NULL if the variable is not defined.</returns>
	private string? _GetSqlCmdVariable(string name)
	{
		if(_SqlCmd.Variables.TryGetValue(name, out string? rval)) { return rval; }

		if(name.Equals("SQLCMDSERVER", StringComparison.OrdinalIgnoreCase)) { return (Provider.Connection as SqlConnection)?.DataSource ?? (Provider as SqlServerProvider)?.Server; }
		if(name.Equals("SQLCMDDBNAME", StringComparison.OrdinalIgnoreCase)) { return Provider.Connection.Database; }
		return null;
	}


	/// <summary>Executes a sqlcmd command.</summary>
	/// <remarks>A <c>;</c> at the end of the command is ignored, as if the command were a statement: <c>:setvar schema dbo;</c>
	///          sets <c>dbo</c>. A value that ends with <c>;</c> is written in quotes (<c>:setvar sep ";"</c>).</remarks>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the results.</returns>
	private IEnumerable<SqlResult> _ExecuteSqlCmd(SqlStatement statement)
	{
		(string command, string arguments) = SqlServerLanguage._ParseSqlCmd(statement.Text);
		arguments = arguments.TrimEnd(';', ' ', '\t');

		switch(command)
		{
			case "SETVAR":
				if(_ParseSetVar(arguments) is not { } setvar)
				{
					throw new InvalidOperationException("sqlserver:sqlcmd.setvar.usage".LookUp("Use :setvar name value, for example :setvar Schema dbo."));
				}
				if(setvar.Value is null) { _SqlCmd.Variables.Remove(setvar.Name); }
				else { _SqlCmd.Variables[setvar.Name] = setvar.Value; }
				yield break;
			case "ON":
				string[] words = arguments.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
				if((words.Length == 2) && words[0].Equals("ERROR", StringComparison.OrdinalIgnoreCase))
				{
					if(words[1].Equals("EXIT", StringComparison.OrdinalIgnoreCase)) { _SqlCmd.StopOnError = true; yield break; }
					if(words[1].Equals("IGNORE", StringComparison.OrdinalIgnoreCase)) { _SqlCmd.StopOnError = false; yield break; }
				}
				throw new InvalidOperationException("sqlserver:sqlcmd.onerror.usage".LookUp("Use :on error exit or :on error ignore."));
			case "R":
				yield return new SqlMessage(statement, SqlMessageSeverity.WARNING,
											"sqlserver:sqlcmd.include".LookUp("The sqlcmd command :r is not supported and has been skipped: insert the content of $file into the script instead.",
																			  ("file", arguments)));
				yield break;
		}

		yield return new SqlMessage(statement, SqlMessageSeverity.WARNING,
									"sqlserver:sqlcmd.skipped".LookUp("The sqlcmd command $command is not supported and has been skipped.",
																	  ("command", ((command == "!!") ? "!!" : (":" + command.ToLowerInvariant())))));
	}


	/// <summary>Executes a sqlcmd command.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteSqlCmdAsync(SqlStatement statement)
	{
		await Task.CompletedTask.ConfigureAwait(false);
		foreach(SqlResult i in _ExecuteSqlCmd(statement)) { yield return i; }
	}


	/// <summary>Executes a statement and returns the messages of the server.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteCoreAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		SqlConnection? connection = (Provider.Connection as SqlConnection);
		IDbConnectionMessages? source = ((connection is null) ? (Provider.Connection as IDbConnectionMessages) : null);
		bool details = ((Provider as IDbCapabilities)?.Supports(SqlServerCapabilities.MESSAGE_DETAILS) ?? false);
		ConcurrentQueue<SqlMessage> messages = new();

		void collect(object? sender, SqlInfoMessageEventArgs e)
		{
			foreach(SqlClientError i in e.Errors) { messages.Enqueue(new SqlMessage(statement, _GetSeverity(i), _GetMessageText(i, details))); }
		}
		void received(object? sender, DbConnectionMessageEventArgs e)
		{
			messages.Enqueue(new SqlMessage(statement, SqlMessageSeverity.INFO, _SqlServerOdbcException._GetText(e.Text)));
		}

		if(connection is not null) { connection.InfoMessage += collect; }
		if(source is not null) { source.MessageReceived += received; }

		ExceptionDispatchInfo? thrown = null;
		bool failed = false;
		try
		{
			await using IAsyncEnumerator<SqlResult> e = base._ExecuteStatementAsync(statement, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
			while(true)
			{
				try
				{
					if(!await e.MoveNextAsync().ConfigureAwait(false)) { break; }
				}
				catch(Exception ex)
				{
					thrown = ExceptionDispatchInfo.Capture(_SqlServerOdbcException._Wrap(ex));
					break;
				}

				while(messages.TryDequeue(out SqlMessage? m)) { yield return m; }
				if(e.Current is SqlError error)
				{
					failed = true;
					Exception wrapped = _SqlServerOdbcException._Wrap(error.Exception);
					if(!ReferenceEquals(wrapped, error.Exception))
					{
						yield return new SqlError(error.Statement, wrapped, error.Position);
						continue;
					}
				}
				yield return e.Current;
			}
		}
		finally
		{
			if(connection is not null) { connection.InfoMessage -= collect; }
			if(source is not null) { source.MessageReceived -= received; }
		}

		while(messages.TryDequeue(out SqlMessage? m)) { yield return m; }

		failed |= (thrown is not null);
		if(((failed && (Provider.Transaction is not null)) || (statement.Kind == SqlStatementKind.TRANSACTION) || SqlServerLanguage.Instance._MayChangeTransaction(statement)) &&
		   (!cancellationToken.IsCancellationRequested))
		{
			foreach(SqlMessage i in await _CheckTransactionAsync(statement, failed, cancellationToken).ConfigureAwait(false)) { yield return i; }
		}

		thrown?.Throw();
	}


	/// <summary>Compares the transaction of the server with the transaction of the provider.</summary>
	/// <param name="statement">Statement that has been executed.</param>
	/// <param name="failed">Determines if the statement has failed.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the warnings.</returns>
	private async Task<IReadOnlyList<SqlMessage>> _CheckTransactionAsync(SqlStatement statement, bool failed, CancellationToken cancellationToken)
	{
		List<SqlMessage> rval = [];
		long count;
		long state;

		try
		{
			(int columns, IReadOnlyList<object?[]> rows) = await _QueryAsync(_TRANSACTION_QUERY, 1, cancellationToken).ConfigureAwait(false);
			if((columns < 2) || (rows.Count == 0)) { return rval; }

			count = Convert.ToInt64(rows[0][0], CultureInfo.InvariantCulture);
			state = Convert.ToInt64(rows[0][1], CultureInfo.InvariantCulture);
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return rval; }

		if((count == 0) && (Provider.Transaction is not null))
		{
			if((Provider.Connection is not SqlConnection) || (Provider is not SqlServerProvider provider)) { return rval; }

			bool committed = ((!failed) && (!SqlServerLanguage.Instance.Tokenize(statement.Text).Any(m => (m.Kind is SqlTokenKind.KEYWORD or SqlTokenKind.IDENTIFIER) &&
																										 m.GetText(statement.Text).Equals("ROLLBACK", StringComparison.OrdinalIgnoreCase))));
			if(await provider._ServerEndedTransactionAsync(committed).ConfigureAwait(false))
			{
				rval.Add(new SqlMessage(statement, SqlMessageSeverity.WARNING,
										(committed ? "sqlserver:transaction.committed".LookUp("The server has committed the transaction; it has been closed.")
												   : "sqlserver:transaction.rolledback".LookUp("The server has rolled back the transaction; it has been closed."))));
			}
			return rval;
		}

		if((count > 0) && (Provider.Transaction is null))
		{
			rval.Add(new SqlMessage(statement, SqlMessageSeverity.WARNING,
									"sqlserver:transaction.unmanaged".LookUp("A transaction is open on the server that the client does not manage (@@TRANCOUNT $count). End it with COMMIT or ROLLBACK.",
																			 ("count", count.ToString(CultureInfo.InvariantCulture)))));
		}
		if(state < 0)
		{
			rval.Add(new SqlMessage(statement, SqlMessageSeverity.WARNING,
									"sqlserver:transaction.uncommittable".LookUp("The transaction cannot be committed any more (XACT_STATE() = -1); roll it back.")));
		}
		return rval;
	}


	/// <summary>Executes the batch of a <c>GO</c> line with a count again.</summary>
	/// <param name="statement">Statement of the <c>GO</c> line.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results; the numbers of rows affected are added up to one result.</returns>
	private async IAsyncEnumerable<SqlResult> _RepeatAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		int count = SqlServerLanguage._GetRepeatCount(statement);
		IReadOnlyList<SqlStatement> batch = SqlServerLanguage._GetRepeatedBatch(statement);

		if((count < 2) || (batch.Count == 0)) { yield break; }
		if(batch.Any(m => (m.Kind is SqlStatementKind.CLIENT_COMMAND or SqlStatementKind.TRANSACTION) || (m.Verb == SqlServerLanguage.SQLCMD_VERB)))
		{
			throw new InvalidOperationException("sqlserver:go.notrepeatable".LookUp("GO $count cannot repeat a batch with client commands, sqlcmd commands or transaction statements.",
																					 ("count", count.ToString(CultureInfo.InvariantCulture))));
		}

		long rows = -1;
		for(int run = 2; run <= count; run++)
		{
			foreach(SqlStatement i in batch)
			{
				ExceptionDispatchInfo? thrown = null;
				bool failed = false;

				await using(IAsyncEnumerator<SqlResult> e = _ExecuteCoreAsync(i, options, cancellationToken).GetAsyncEnumerator(cancellationToken))
				{
					while(true)
					{
						try
						{
							if(!await e.MoveNextAsync().ConfigureAwait(false)) { break; }
						}
						catch(Exception ex) when (!cancellationToken.IsCancellationRequested)
						{
							thrown = ExceptionDispatchInfo.Capture(ex);
							break;
						}

						switch(e.Current)
						{
							case SqlRowsAffected r:
								if(r.Count >= 0) { rows = (Math.Max(rows, 0) + r.Count); }
								break;
							case SqlError:
								failed = true;
								yield return e.Current;
								break;
							default:
								yield return e.Current;
								break;
						}
					}
				}

				if(failed || (thrown is not null))
				{
					yield return new SqlMessage(statement, SqlMessageSeverity.WARNING,
												"sqlserver:go.failed".LookUp("Run $run of $count has failed.", ("run", run.ToString(CultureInfo.InvariantCulture)),
																			 ("count", count.ToString(CultureInfo.InvariantCulture))));
					thrown?.Throw();
					yield break;
				}
			}
		}

		yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "sqlserver:go.done".LookUp("The batch has been executed $count times.",
																									("count", count.ToString(CultureInfo.InvariantCulture))));
		yield return new SqlRowsAffected(statement, (int) Math.Min(rows, int.MaxValue));
	}


	/// <summary>Executes a script, stopping at errors as the options or <c>:on error</c> say.</summary>
	/// <param name="results">Results of the script, executed without stopping at errors.</param>
	/// <param name="stopOnError">Determines if the script stops at the first error, unless <c>:on error</c> says otherwise.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteScriptAsync(IAsyncEnumerable<SqlResult> results, bool stopOnError, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		bool started = false;

		await foreach(SqlResult i in results.WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if(!started)
			{
				_SqlCmd = new(stopOnError, _SqlCmd.Variables);
				started = true;
			}

			yield return i;
			if((i is SqlStatementFinished f) && (!f.Succeeded) && _SqlCmd.StopOnError) { yield break; }
		}
	}



	/// <summary>Executes a statement for the plans and the transaction of the provider.</summary>
	/// <param name="sql">Statement without bind variables, for example <c>SET SHOWPLAN_XML ON</c>.</param>
	/// <param name="transaction">Transaction, NULL for the transaction of the provider.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private async Task _RunPlanStatementAsync(string sql, DbTransaction? transaction, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = Provider.Connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.CommandTimeout = 0;
		cmd.Transaction = (transaction ?? Provider.Transaction);
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes a command and reads the XML plans among its results; the rows of the other results are read and
	///          discarded.</summary>
	/// <param name="command">Command.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the plans in the order the server has returned them.</returns>
	private async Task<List<string>> _ReadPlansAsync(DbCommand command, CancellationToken cancellationToken)
	{
		List<string> rval = [];
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(command); } catch(Exception) {}
		});

		await using DbDataReader reader = await Task.Run(() => command.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
		do
		{
			bool plan = _SqlServerPlan._IsPlanResult(reader.FieldCount, ((reader.FieldCount > 0) ? reader.GetName(0) : null));
			while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				if(plan && (!reader.IsDBNull(0)) && (reader.GetValue(0)?.ToString() is string xml) && (xml.Length > 0)) { rval.Add(xml); }
			}
		}
		while(await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));
		return rval;
	}


	/// <summary>Gets the text of a statement as it is explained: with the sqlcmd variables replaced and the bind variables
	///          as literals of their values.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the text.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the statement refers to a variable that is not defined.</exception>
	private string _GetExplainText(SqlStatement statement)
	{
		string text = _Substitute(statement.Text, _GetSqlCmdVariable);
		SqlBindVariables variables = BindVariables;
		IReadOnlyList<SqlBindReference> refs = Language.GetBindReferences(text, variables.GetPrefixes(Language));
		if(refs.Count == 0) { return text; }

		List<string> missing = refs.Where(m => variables[m.Name] is null).Select(m => m.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		if(missing.Count > 0)
		{
			throw new InvalidOperationException("databases:error.bind.undefined".LookUp("Undefined bind variables: $names", ("names", string.Join(", ", missing))));
		}

		StringBuilder rval = new(text);
		foreach(SqlBindReference i in refs.OrderByDescending(m => m.Start))
		{
			rval.Remove(i.Start, i.Length).Insert(i.Start, Language.FormatLiteral(variables[i.Name]!.Value));
		}
		return rval.ToString();
	}


	/// <summary>Creates a plan from XML plans.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="documents">XML plans.</param>
	/// <returns>Returns the plan, with the plans merged into one document (<see cref="SqlPlan.Document"/>).</returns>
	private SqlPlan _CreatePlan(SqlStatement statement, List<string> documents)
	{
		string? merged = _SqlServerPlan._Merge(documents);
		return new SqlPlan(statement, _SqlServerPlan._Build(documents, _GetConnectionDatabase()))
		{
			Document = ((merged is null) ? null : new SqlPlanDocument(merged, _SqlServerPlan.EXTENSION, "sqlserver:plan.file".LookUp("SQL Server execution plan")))
		};
	}


	/// <summary>Gets the estimated plan of a statement (<c>SET SHOWPLAN_XML</c>); the statement is compiled, not executed.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the plan.</returns>
	/// <exception cref="DbException">Thrown when the statement cannot be compiled.</exception>
	private async Task<SqlPlan> _EstimateAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		string text = _GetExplainText(statement);
		List<string> documents;

		await _RunPlanStatementAsync(_SqlServerPlan.SHOWPLAN_ON, null, cancellationToken).ConfigureAwait(false);
		try
		{
			await using DbCommand cmd = Provider.Connection.CreateCommand();
			cmd.CommandText = text;
			cmd.CommandTimeout = 0;
			cmd.Transaction = Provider.Transaction;
			documents = await _ReadPlansAsync(cmd, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			try { await _RunPlanStatementAsync(_SqlServerPlan.SHOWPLAN_OFF, null, CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
		}
		return _CreatePlan(statement, documents);
	}


	/// <summary>Executes a query or DML statement for its actual plan (<c>SET STATISTICS XML</c>) and rolls it back.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the plan.</returns>
	/// <remarks>In an open transaction, the statement is executed in a savepoint, otherwise in a transaction of its own; both are
	///          rolled back afterwards. The rows of queries are read and discarded.</remarks>
	/// <exception cref="DbException">Thrown when the statement fails.</exception>
	private async Task<SqlPlan> _AnalyzeAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		bool savepoint = (Provider.Transaction is not null);
		DbTransaction? own = null;
		List<string> documents;

		await _RunPlanStatementAsync(_SqlServerPlan.STATISTICS_ON, null, cancellationToken).ConfigureAwait(false);
		try
		{
			if(savepoint) { await _RunPlanStatementAsync("SAVE TRANSACTION " + _EXPLAIN_SAVEPOINT, null, cancellationToken).ConfigureAwait(false); }
			else { own = await Provider.Connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false); }
			try
			{
				await using DbCommand cmd = _CreateCommand(statement);
				if(own is not null) { cmd.Transaction = own; }
				_BindVariables(cmd);
				documents = await _ReadPlansAsync(cmd, cancellationToken).ConfigureAwait(false);
			}
			finally
			{
				if(savepoint)
				{
					try { await _RunPlanStatementAsync("IF XACT_STATE() = 1 ROLLBACK TRANSACTION " + _EXPLAIN_SAVEPOINT, null, CancellationToken.None).ConfigureAwait(false); }
					catch(Exception) {}
				}
				if(own is not null)
				{
					try { await own.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
					await own.DisposeAsync().ConfigureAwait(false);
				}
			}
		}
		finally
		{
			try { await _RunPlanStatementAsync(_SqlServerPlan.STATISTICS_OFF, null, CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
		}
		return _CreatePlan(statement, documents);
	}

	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Replaces the sqlcmd variables (<c>$(name)</c>). With SqlClient, the command has no timeout and reads values
	///          without a fitting .NET type as text or bytes (see <see cref="SqlServerCapabilities"/>).</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the statement refers to a sqlcmd variable that is not
	///                                             defined.</exception>
	protected override DbCommand _CreateCommand(SqlStatement statement)
	{
		string text = _Substitute(statement.Text, _GetSqlCmdVariable);
		DbCommand rval = base._CreateCommand(statement);
		rval.CommandText = text;
		rval.CommandTimeout = 0;

		return ((rval is SqlCommand c) ? new _SqlServerCommand(c) : rval);
	}


	/// <inheritdoc/>
	/// <remarks>The row limit of edits (<see cref="_GetRowLimitClause"/>) becomes <c>TOP (1)</c> after the verb. With SqlClient,
	///          parameters named <c>:name</c> are sent as <c>@name</c>, and <see cref="DateTime"/> values with fractions below a
	///          millisecond as <c>datetime2</c> (SqlClient would send <c>datetime</c>, which rounds them); the command has no timeout
	///          and reads values like the commands of statements. As guest of ODBC, <see cref="DateTime"/> values with fractions of
	///          seconds are sent as text, which SQL Server converts to the type of the column: the driver sends them as
	///          <c>datetime2</c>, which does not equal the <c>datetime</c> value that has been read.</remarks>
	protected override DbCommand _CreateCommand(string sql, IReadOnlyList<KeyValuePair<string, object?>> parameters)
	{
		DbCommand rval = base._CreateCommand(_ApplyRowLimit(sql), parameters);
		rval.CommandTimeout = 0;
		if(rval is not SqlCommand c)
		{
			foreach(DbParameter i in rval.Parameters)
			{
				if((i.Value is DateTime value) && (value.Ticks % TimeSpan.TicksPerSecond != 0))
				{
					i.Value = value.ToString(((value.Ticks % TimeSpan.TicksPerMillisecond == 0) ? "yyyy-MM-dd HH:mm:ss.fff" : "yyyy-MM-dd HH:mm:ss.fffffff"), CultureInfo.InvariantCulture);
				}
			}
			return rval;
		}

		IReadOnlyList<SqlBindReference> refs = Language.GetBindReferences(c.CommandText, Language.BindPrefixes);
		if(refs.Count > 0) { c.CommandText = _Rewrite(c.CommandText, refs).Text; }
		foreach(SqlParameter i in c.Parameters)
		{
			if(i.ParameterName.StartsWith(':')) { i.ParameterName = (_PARAMETER_PREFIX + i.ParameterName[1..]); }
			if((i.Value is DateTime value) && (value.Ticks % TimeSpan.TicksPerMillisecond != 0))
			{
				i.SqlDbType = System.Data.SqlDbType.DateTime2;
				i.Scale = 7;
			}
		}
		return new _SqlServerCommand(c);
	}


	/// <inheritdoc/>
	/// <remarks>With SqlClient, the bind variables are sent as parameters <c>@name</c>, and the text is rewritten accordingly (see
	///          <see cref="SqlServerInterpreter"/>).</remarks>
	protected override void _BindVariables(DbCommand command)
	{
		if(command is not _SqlServerCommand)
		{
			base._BindVariables(command);
			return;
		}

		SqlBindVariables variables = BindVariables;
		IReadOnlyList<SqlBindReference> refs = Language.GetBindReferences(command.CommandText, variables.GetPrefixes(Language));
		if(refs.Count == 0) { return; }

		(string text, IReadOnlyList<SqlBindReference> parameters) = _Rewrite(command.CommandText, refs);
		List<string> missing = [];
		foreach(SqlBindReference i in parameters)
		{
			if(variables[i.Name] is not SqlBindVariable v)
			{
				missing.Add(i.Name);
				continue;
			}

			DbParameter p = command.CreateParameter();
			p.ParameterName = (_PARAMETER_PREFIX + i.Name);
			p.Value = (v.Value ?? DBNull.Value);
			command.Parameters.Add(p);
		}
		if(missing.Count > 0)
		{
			throw new InvalidOperationException("databases:error.bind.undefined".LookUp("Undefined bind variables: $names", ("names", string.Join(", ", missing))));
		}

		command.CommandText = text;
	}


	/// <inheritdoc/>
	/// <remarks>Executes sqlcmd commands and <c>GO n</c>, returns the messages of the server and compares the transactions of the
	///          server and the client (see <see cref="SqlServerInterpreter"/>).</remarks>
	protected override IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options, CancellationToken cancellationToken)
	{
		if(statement.Kind == SqlStatementKind.OTHER)
		{
			if(statement.Verb == SqlServerLanguage.SQLCMD_VERB) { return _ExecuteSqlCmdAsync(statement); }
			if(statement.Verb == SqlServerLanguage.GO_VERB) { return _RepeatAsync(statement, options, cancellationToken); }
		}
		return _ExecuteCoreAsync(statement, options, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks><para>Inserts and updates return the written row with <c>OUTPUT INSERTED</c>. On tables with enabled triggers,
	///          where SQL Server does not allow <c>OUTPUT</c> without <c>INTO</c>, and for deletes, the statement is executed in a
	///          batch with <c>SELECT @@ROWCOUNT</c>, so that rows that triggers change are not counted; an inserted row with
	///          identity is read in the same batch with <c>SCOPE_IDENTITY()</c>.</para>
	///          <para>If the original values are checked and the table has a <c>rowversion</c> column, the column is compared
	///          too.</para>
	///          <para>If the connection has changed the database (<c>USE</c>), tables of the home database are qualified with
	///          it.</para></remarks>
	protected override async Task<(long Count, object?[]? Values, Exception? Error)> _ExecuteEditAsync(SqlEditStatement statement, CancellationToken cancellationToken)
	{
		if(statement.Table.Item is not SqlServerTableItem table) { return await base._ExecuteEditAsync(statement, cancellationToken).ConfigureAwait(false); }

		try
		{
			string text = statement.Text;
			string? query = statement.Query;
			List<KeyValuePair<string, object?>> parameters = [.. statement.Parameters];

			if(_GetTargetName(table) is string name)
			{
				string old = (" " + statement.Table.Name + " ");
				text = (text + " ").Replace(old, (" " + name + " "), StringComparison.Ordinal).TrimEnd();
				query = (query is null) ? null : (query + " ").Replace(old, (" " + name + " "), StringComparison.Ordinal).TrimEnd();
			}

			if((statement.Kind != SqlEditRowState.INSERTED) && statement.ChecksOriginalValues && _RowVersions.TryGetValue(statement.Table, out Tuple<string, int>? rv) &&
			   (statement.Row.Original is { } original) && (rv.Item2 < original.Count) && (original[rv.Item2] is byte[] version))
			{
				text += (" AND " + rv.Item1 + " = " + _ROWVERSION_PARAMETER);
				parameters.Add(new(_ROWVERSION_PARAMETER, version));
			}

			bool atOnce = ((statement.Kind == SqlEditRowState.INSERTED) && (query is not null) && (statement.QueryParameters.Count == 0));
			if((statement.Kind == SqlEditRowState.DELETED) || (statement.ReturnColumns.Count == 0) || await table._HasEnabledTriggersAsync(cancellationToken).ConfigureAwait(false))
			{
				(long n, object?[]? v) = await _ExecuteBatchAsync(text, parameters, (atOnce ? query : null), cancellationToken).ConfigureAwait(false);
				return (n, v, null);
			}

			int pos = ((statement.Kind == SqlEditRowState.INSERTED) ? _FindKeyword(text, (text.EndsWith(" DEFAULT VALUES", StringComparison.Ordinal) ? "DEFAULT" : "VALUES"))
																   : _FindKeyword(text, "WHERE"));
			if(pos < 0)
			{
				(long Count, object?[]? Values, Exception? Error) rval = await base._ExecuteEditAsync(statement, cancellationToken).ConfigureAwait(false);
				return (rval.Count, rval.Values, ((rval.Error is null) ? null : _SqlServerOdbcException._Wrap(rval.Error)));
			}

			string output = (text[..pos] + "OUTPUT " + string.Join(", ", statement.ReturnColumns.Select(m => "INSERTED." + m)) + " " + text[pos..]);
			try
			{
				await using DbCommand cmd = _CreateCommand(output, parameters);
				using CancellationTokenRegistration reg = cancellationToken.Register(() =>
				{
					try { _CancelCommand(cmd); } catch(Exception) {}
				});

				await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
				object?[]? values = await _ReadRowAsync(reader, cancellationToken).ConfigureAwait(false);
				long count = ((values is null) ? 0 : 1);
				while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { count++; }

				return (count, values, null);
			}
			catch(Exception ex) when ((!cancellationToken.IsCancellationRequested) && SqlServerCatalog._IsError(ex, _OUTPUT_TRIGGER_ERROR))
			{
				(long n, object?[]? v) = await _ExecuteBatchAsync(text, parameters, (atOnce ? query : null), cancellationToken).ConfigureAwait(false);
				return (n, v, null);
			}
		}
		catch(Exception ex) when (!cancellationToken.IsCancellationRequested) { return (0, null, _SqlServerOdbcException._Wrap(ex)); }
	}


	/// <inheritdoc/>
	/// <remarks>SQL Server limits statements with <c>TOP (1)</c> after the verb; the clause is a comment that commands replace
	///          (see <see cref="_CreateCommand(string, IReadOnlyList{KeyValuePair{string, object}})"/>).</remarks>
	protected override string? _GetRowLimitClause(ITableItem table)
	{
		return ((table is SqlServerTableItem) ? _ROW_LIMIT : null);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>SCOPE_IDENTITY()</c> if the key is the identity column of the table.</remarks>
	protected override async ValueTask<string?> _GetInsertedKeyExpressionAsync(ITableItem table, IReadOnlyList<string> keys, CancellationToken cancellationToken)
	{
		if((table is not SqlServerTableItem t) || (keys.Count != 1)) { return null; }

		string? identity = await t._GetIdentityColumnAsync(cancellationToken).ConfigureAwait(false);
		return (string.Equals(identity, keys[0], StringComparison.OrdinalIgnoreCase) ? "SCOPE_IDENTITY()" : null);
	}


	/// <inheritdoc/>
	/// <remarks>Names are resolved like SQL Server does: in the database the query names (three-part name) or the connection
	///          uses, unqualified names in the default schema of the user, then in <c>dbo</c>; synonyms are followed to the
	///          table.</remarks>
	protected override async ValueTask<ITableItem?> _FindTableAsync(SqlCatalogCache catalog, string? schema, string table, CancellationToken cancellationToken)
	{
		if(catalog.Catalog is not SqlServerCatalog c) { return await base._FindTableAsync(catalog, schema, table, cancellationToken).ConfigureAwait(false); }

		string? database = (_EditDatabase ?? _GetConnectionDatabase());
		if((database is not null) && string.Equals(database, await c.GetHomeDatabaseAsync(cancellationToken).ConfigureAwait(false), StringComparison.OrdinalIgnoreCase)) { database = null; }

		return await c._ResolveRelationAsync(database, schema, table, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	/// <remarks><para>Without key information SQL Server reports the base table only for columns of the types <c>text</c>,
	///          <c>ntext</c> and <c>image</c>. Then the other columns of a simple query on one table get their base table and
	///          column from the statement, as if no column had base information.</para>
	///          <para>Results of queries on tables of linked servers (four-part names) cannot be edited.</para></remarks>
	protected override IReadOnlyList<SqlColumn> _GetColumns(DbDataReader reader, string commandText)
	{
		IReadOnlyList<SqlColumn> rval = base._GetColumns(reader, commandText);
		if(rval.Any(m => m.BaseTableName is not null) && rval.Any(m => m.BaseTableName is null) && (_GetSource(Language, commandText, rval.Select(m => m.Name).ToList()) is { } partial) &&
		   ((partial.Columns is null) || (partial.Columns.Count == rval.Count)))
		{
			string? sourceSchema = ((partial.Table.Count >= 2) ? partial.Table[^2] : null);
			string name = partial.Table[^1];
			string display = ((sourceSchema is null) ? Language.QuoteIdentifier(name) : Language.QuoteQualifiedName(sourceSchema, name));
			rval = rval.Select(m => ((partial.Columns is not null) && (partial.Columns[m.Ordinal] is null))
									? new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, null, null, null, null, true, null, m.AllowDbNull)
									: new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, display, (partial.Columns?[m.Ordinal] ?? m.Name), sourceSchema, name, false,
													null, m.AllowDbNull)).ToArray();
		}
		if((!rval.Any(m => m.BaseTableName is not null)) || (_GetSource(Language, commandText) is not { } source) || (source.Table.Count < 4)) { return rval; }

		return rval.Select(m => new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, null, null, null, null, true, null, m.AllowDbNull)).ToArray();
	}


	/// <inheritdoc/>
	/// <remarks>Identities, computed columns, <c>rowversion</c> and the period columns of temporal tables cannot be edited
	///          (<see cref="SqlEditRestriction.GENERATED"/>); the server sets their values, which are read back with
	///          <c>OUTPUT INSERTED</c>. A <c>rowversion</c> column in the result is compared when original values are
	///          checked. Tables of a query with a three-part name are looked up in the database it names.</remarks>
	public override async Task<SqlEditTarget> GetEditTargetAsync(SqlTable table, SqlCatalogCache catalog, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);

		SqlEditTarget rval;
		_EditDatabase = (((table.Statement is SqlStatement statement) && (_GetSource(Language, statement.Text) is { } source) && (source.Table.Count == 3)) ? source.Table[0] : null);
		try
		{
			rval = await base.GetEditTargetAsync(table, catalog, cancellationToken).ConfigureAwait(false);
		}
		finally { _EditDatabase = null; }
		SqlEditColumn[]? columns = null;

		foreach(SqlEditTable i in rval.Tables)
		{
			List<SqlServerColumnItem> items = (await i.Item.GetColumnsAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerColumnItem>().ToList();
			for(int j = 0; j < rval.Columns.Count; j++)
			{
				SqlEditColumn c = rval.Columns[j];
				if((!ReferenceEquals(c.Table, i)) || (c.BaseColumn is null)) { continue; }
				if(items.FirstOrDefault(m => string.Equals(m.Name, c.BaseColumn, StringComparison.OrdinalIgnoreCase)) is not SqlServerColumnItem item) { continue; }

				if(item.IsRowVersion) { _RowVersions.AddOrUpdate(i, new(Language.QuoteIdentifier(item.Name), j)); }
				if((c.Restriction != SqlEditRestriction.NONE) || (!item.IsGenerated)) { continue; }

				columns ??= [.. rval.Columns];
				columns[j] = new SqlEditColumn(c.Column, i, SqlEditRestriction.GENERATED);
			}
		}
		return ((columns is null) ? rval : new SqlEditTarget(table, columns));
	}


	/// <inheritdoc/>
	/// <remarks>Returns an <see cref="SqlServerBulkInsert"/>.</remarks>
	protected override SqlBulkInsert _CreateBulkInsert(string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		return new SqlServerBulkInsert(this, table, columns, options, ownsTransaction);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the start of the line of the error (<see cref="SqlException.LineNumber"/>); NULL for errors in other modules
	///          than the one the statement creates and for errors of other drivers.</remarks>
	protected override int? _GetErrorPosition(Exception exception, SqlStatement statement)
	{
		if((statement.Verb == SqlServerLanguage.GO_VERB) || (_GetError(exception) is not SqlClientError error) || (error.LineNumber <= 0)) { return null; }

		if(!string.IsNullOrEmpty(error.Procedure))
		{
			string? module = SqlServerLanguage.Instance._GetModuleName(statement.Text);
			if(!string.Equals(module, error.Procedure, StringComparison.OrdinalIgnoreCase)) { return null; }
		}
		return _GetLinePosition(statement.Text, error.LineNumber);
	}


	/// <inheritdoc/>
	/// <remarks><c>ROLLBACK TRAN[SACTION] name</c> rolls back to a savepoint on the server. <c>COMMIT</c> and <c>ROLLBACK</c>
	///          go to the server if the client has no transaction open.</remarks>
	protected override bool _IsTransactionControl(SqlStatement statement)
	{
		if(!base._IsTransactionControl(statement)) { return false; }

		switch(statement.Verb.ToUpperInvariant())
		{
			case "ROLLBACK":
				return ((Provider.Transaction is not null) && (_GetSavepointName(statement) is null));
			case "COMMIT":
				return (Provider.Transaction is not null);
		}
		return true;
	}


	/// <inheritdoc/>
	/// <remarks>Returns the name of <c>SAVE TRAN[SACTION] name</c> and <c>ROLLBACK TRAN[SACTION] name</c>.</remarks>
	protected override string? _GetSavepointName(SqlStatement statement)
	{
		if(!statement.Verb.Equals("ROLLBACK", StringComparison.OrdinalIgnoreCase)) { return base._GetSavepointName(statement); }

		SqlToken[] tokens = Language.Tokenize(statement.Text).Where(m => m.Kind is SqlTokenKind.KEYWORD or SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER).ToArray();
		if((tokens.Length < 3) || (!(tokens[1].GetText(statement.Text).ToUpperInvariant() is "TRAN" or "TRANSACTION"))) { return null; }

		string rval = tokens[2].GetText(statement.Text);
		return ((tokens[2].Kind == SqlTokenKind.QUOTED_IDENTIFIER) ? SqlCompletionAnalyzer.Unquote(rval) : rval);
	}


	/// <inheritdoc/>
	/// <remarks><para>Explains the statement with <c>SET SHOWPLAN_XML ON</c>: it is compiled, not executed. Bind variables are
	///          replaced by literals of their values, because the server returns no plan for statements with parameters; the plan
	///          is the one the server compiles for these values. A batch returns the plans of all its statements that have one;
	///          statements without plan, for example DDL, return a plan without nodes. sqlcmd commands are executed as usual,
	///          <c>GO n</c> is not explained again.</para>
	///          <para>If <see cref="SqlServerOptions.ExplainAnalyze"/> is on, queries and DML are executed with
	///          <c>SET STATISTICS XML ON</c> and return their actual plan: in an open transaction in a savepoint, otherwise in a
	///          transaction of their own, which is rolled back. Other statements are not executed and return their estimated
	///          plan with a notice.</para>
	///          <para>The plan holds the XML of the server (<see cref="SqlPlan.Document"/>), which SQL Server Management Studio
	///          opens as <c>.sqlplan</c> file.</para></remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if(statement.Kind == SqlStatementKind.OTHER)
		{
			if(statement.Verb == SqlServerLanguage.SQLCMD_VERB)
			{
				foreach(SqlResult i in _ExecuteSqlCmd(statement)) { yield return i; }
				yield break;
			}
			if(statement.Verb == SqlServerLanguage.GO_VERB)
			{
				yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "sqlserver:explain.go".LookUp("GO with a count is not explained; the batch has been explained once."));
				yield break;
			}
		}

		if((Provider.Descriptor.Options as SqlServerOptions)?.ExplainAnalyze ?? false)
		{
			if(statement.Kind is SqlStatementKind.QUERY or SqlStatementKind.DML)
			{
				ExceptionDispatchInfo? thrown = null;
				SqlPlan? actual = null;
				try { actual = await _AnalyzeAsync(statement, cancellationToken).ConfigureAwait(false); }
				catch(Exception ex) when (ex is not OperationCanceledException) { thrown = ExceptionDispatchInfo.Capture(ex); }

				if((thrown is not null) && (Provider.Transaction is not null) && (!cancellationToken.IsCancellationRequested))
				{
					foreach(SqlMessage i in await _CheckTransactionAsync(statement, true, cancellationToken).ConfigureAwait(false)) { yield return i; }
				}
				thrown?.Throw();
				yield return actual!;
				yield break;
			}
			yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "sqlserver:explain.analyze.other".LookUp("Only queries and DML are executed for their actual plan. The estimated plan is shown."));
		}

		yield return await _EstimateAsync(statement, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE: SQL Server explains statements with <c>SET SHOWPLAN_XML</c> and <c>SET STATISTICS XML</c>.</remarks>
	public override bool CanExplain
	{
		get { return true; }
	}
	/// <inheritdoc/>
	/// <remarks>The script runs on after errors as far as the base implementation is concerned; it stops at the first error if
	///          <see cref="SqlExecutionOptions.StopOnError"/> is set, unless <c>:on error ignore</c> says otherwise, or after
	///          <c>:on error exit</c>.</remarks>
	public override IAsyncEnumerable<SqlResult> ExecuteAsync(string script, SqlExecutionOptions? options = null, CancellationToken cancellationToken = default)
	{
		SqlExecutionOptions o = (options ?? SqlExecutionOptions.Default);
		IAsyncEnumerable<SqlResult> results = base.ExecuteAsync(script, new SqlExecutionOptions() { StopOnError = false, MaxRows = o.MaxRows, Explain = o.Explain }, cancellationToken);

		return _ExecuteScriptAsync(results, o.StopOnError, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SqlCmdState                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class holds the state of sqlcmd of a script.</summary>
	/// <param name="stopOnError">Determines if the script stops at the first error.</param>
	/// <param name="variables">Variables, kept from the scripts before.</param>
	private sealed class _SqlCmdState(bool stopOnError, Dictionary<string, string> variables)
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the variables, by their names without regard to case.</summary>
		public Dictionary<string, string> Variables
		{
			get;
		} = variables;


		/// <summary>Gets or sets if the script stops at the first error.</summary>
		public bool StopOnError
		{
			get; set;
		} = stopOnError;
	}
}
