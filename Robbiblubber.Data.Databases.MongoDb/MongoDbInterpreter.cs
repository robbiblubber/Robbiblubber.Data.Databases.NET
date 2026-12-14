namespace Robbiblubber.Data.Databases.MongoDb;

using System.Collections.Concurrent;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Data.MongoDb.Sql;
using Robbiblubber.Localization;



/// <summary>This class implements the interpreter for MongoDB.</summary>
/// <remarks><para>Statements are executed one by one with <see cref="MongoDbCommand"/>, in the shell syntax and, if the provider
///          allows it, in JavaScript: a statement that uses names the shell syntax does not know (variables, <c>print</c>,
///          <c>Math</c> …) or keywords of JavaScript runs as JavaScript; all others run in the shell syntax first and as JavaScript
///          if the shell syntax does not understand them. Variables of JavaScript stay defined for the connection.</para>
///          <para><b>SQL.</b> With <see cref="MongoDbProvider.Sql"/>, an SQL statement (SELECT, INSERT, UPDATE, DELETE) is translated
///          into the shell syntax (<see cref="MongoDbSqlTranslator"/>) before it runs; the translation is returned as a message
///          before the results, is what <c>explain()</c> explains, and makes the result of <c>find()</c> editable as usual. Errors
///          of the translation are marked in the SQL text.</para>
///          <para>Messages (<c>print</c>, <c>use</c> …) are returned as <see cref="SqlMessage"/> in the order they occur; errors
///          are marked at the line and column the provider reports.</para>
///          <para><b>Transactions.</b> <c>BEGIN</c>, <c>COMMIT</c> and <c>ROLLBACK</c> of rqoon and the statements
///          <c>startTransaction()</c>, <c>commitTransaction()</c> and <c>abortTransaction()</c> work on the session of the
///          connection. In manual mode, a transaction begins before the first statement that writes documents. The server refuses
///          most other commands in a transaction and would abort it, so while a transaction is open, statements that are
///          neither queries nor writes (DDL, users, <c>show</c>, administration) run in a second session outside the
///          transaction; their changes stay when the transaction is rolled back. After an error of the server in a transaction,
///          the server has aborted the transaction; the interpreter rolls it back and says so. If a script ends a transaction
///          with methods of its session, the interpreter takes that over.</para>
///          <para><b>Catalog.</b> Writes that create a database or a collection implicitly, for example
///          <c>db.getSiblingDB("b").t.insertOne({ x: 1 })</c> or an update with <c>upsert</c>, change the catalog like DDL
///          (<see cref="SqlExecutedEventArgs.ChangesCatalog"/>): before such a write, the interpreter checks if its collections
///          exist. Collections found or created are remembered until the next script; a write into a collection that cannot be
///          determined from the text (for example on a variable) always counts as a change.</para></remarks>
public sealed class MongoDbInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the JavaScript language of the provider.</summary>
	private const string _JAVASCRIPT = "javascript";

	/// <summary>Name of the column for the fields that are no columns.</summary>
	private const string _MORE_COLUMN = "$more";

	/// <summary>Number of documents that queries for the columns of a collection read (<see cref="_MongoDbProbe"/>).</summary>
	private const int _PROBE_SAMPLE_SIZE = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Methods of collections that <c>explain()</c> explains.</summary>
	private static readonly HashSet<string> _ExplainedMethods = new(["find", "aggregate", "count", "countDocuments", "distinct", "remove", "deleteOne", "deleteMany",
																	  "update", "updateOne", "updateMany", "replaceOne", "findOneAndDelete", "findOneAndUpdate",
																	  "findOneAndReplace"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collections that are known to exist in the current script, as database and collection.</summary>
	private readonly HashSet<(string Database, string Collection)> _KnownCollections = [];

	/// <summary>1 if the last statement has created a database or a collection implicitly, otherwise 0.</summary>
	private int _CatalogChanged = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public MongoDbInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position of a line and a column in a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="line">Line, starting with 1.</param>
	/// <param name="column">Column, starting with 1.</param>
	/// <returns>Returns the position; NULL if the text has no such line.</returns>
	internal static int? _GetPosition(string text, int line, int column)
	{
		if(line < 1) { return null; }

		int rval = 0;
		for(int i = 1; i < line; i++)
		{
			int n = text.IndexOf('\n', rval);
			if(n < 0) { return null; }
			rval = n + 1;
		}

		int eol = text.IndexOf('\n', rval);
		if(eol < 0) { eol = text.Length; }
		rval = Math.Min(rval + Math.Max(column - 1, 0), eol);

		return ((rval < text.Length) ? rval : Math.Max(text.Length - 1, 0));
	}


	/// <summary>Gets the error of the provider in an exception or its inner exceptions.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the error, NULL if there is none.</returns>
	internal static MongoDbException? _GetError(Exception exception)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(i is MongoDbException rval) { return rval; }
		}
		return null;
	}


	/// <summary>Gets if an error has been reported by the server, which aborts an open transaction.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE if the server has reported the error.</returns>
	internal static bool _IsServerError(Exception exception)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if((i is MongoDbException m) && (m.ServerCode != 0)) { return true; }
			if(i is MongoServerException) { return true; }
		}
		return false;
	}



	/// <summary>Gets the sort document of an order.</summary>
	/// <param name="order">Sort document, or fields separated by commas, each optionally followed by <c>ASC</c> or <c>DESC</c>.</param>
	/// <returns>Returns the sort document, for example <c>{ name: 1, age: -1 }</c>.</returns>
	internal static string _GetSortDocument(string order)
	{
		if(order.StartsWith('{')) { return order; }

		List<string> parts = [];
		foreach(string i in order.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			string name = i;
			int direction = 1;
			int space = i.LastIndexOfAny([' ', '\t']);
			if(space > 0)
			{
				string word = i[(space + 1)..];
				if(word.Equals("DESC", StringComparison.OrdinalIgnoreCase)) { direction = -1; name = i[..space].TrimEnd(); }
				else if(word.Equals("ASC", StringComparison.OrdinalIgnoreCase)) { name = i[..space].TrimEnd(); }
			}
			if((name.Length > 1) && (name[0] is '"' or '\'') && (name[^1] == name[0])) { name = name[1..^1]; }

			bool plain = ((name.Length > 0) && MongoDbLanguage._IsNameStart(name[0]) && name.All(MongoDbLanguage._IsNamePart));
			parts.Add((plain ? name : MongoDbLanguage._Quote(name)) + ": " + direction.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
		return ((parts.Count == 0) ? "{}" : ("{ " + string.Join(", ", parts) + " }"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the language.</summary>
	private static MongoDbLanguage _Language
	{
		get { return MongoDbLanguage.Instance; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns of a query for the columns of a collection (<see cref="_MongoDbProbe"/>).</summary>
	/// <param name="sample">Columns of the sample.</param>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="columns">Columns of the query, NULL for all fields of the sample.</param>
	/// <returns>Returns the columns.</returns>
	private static IReadOnlyList<SqlColumn> _GetProbeColumns(IReadOnlyList<SqlColumn> sample, string database, string collection, IReadOnlyList<string>? columns)
	{
		string display = (database + "." + collection);
		List<SqlColumn> fields = sample.Where(m => !(m.Name.StartsWith(_MORE_COLUMN, StringComparison.Ordinal) && (m.Type == typeof(BsonDocument)))).ToList();
		IEnumerable<(string Name, SqlColumn? Sample)> list = ((columns is null) ? fields.Select(m => (m.Name, (SqlColumn?) m))
																				: columns.Select(m => (m, fields.FirstOrDefault(x => x.Name == m))));

		return list.Select((m, n) => new SqlColumn(n, m.Name, (m.Sample?.DataTypeName ?? string.Empty), (m.Sample?.Type ?? typeof(object)), display, m.Name, database,
												   collection, false, (m.Name == "_id"), (m.Name != "_id"))).ToArray();
	}


	/// <summary>Translates an SQL statement into the shell syntax.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the translation, NULL if the statement is no SQL statement.</returns>
	/// <exception cref="InvalidOperationException">SQL is turned off for the connection.</exception>
	/// <exception cref="MongoDbSyntaxException">The statement cannot be translated.</exception>
	private string? _Translate(SqlStatement statement)
	{
		if(!_Language._IsSql(statement.Text)) { return null; }
		if(Provider is not MongoDbProvider { Sql: true })
		{
			throw new InvalidOperationException("mongodb:sql.disabled".LookUp("SQL queries are turned off for this connection. Turn on \"SQL queries\" in the advanced settings of the connection."));
		}
		return MongoDbSqlTranslator.ToShell(statement.Text);
	}


	/// <summary>Gets the text that explains a statement.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the text with <c>explain("executionStats")</c> before the first method of a collection that can be
	///          explained, the text itself if it already explains, NULL if there is nothing to explain.</returns>
	private static string? _GetExplainText(string text)
	{
		List<SqlToken> tokens = _Language._GetSignificantTokens(text);

		for(int i = 1; (i + 1) < tokens.Count; i++)
		{
			if((tokens[i].Kind != SqlTokenKind.IDENTIFIER) || (tokens[i - 1].GetText(text) != ".") || (tokens[i + 1].GetText(text) != "(")) { continue; }

			string name = tokens[i].GetText(text);
			if(name == "explain") { return text; }
			if(_ExplainedMethods.Contains(name)) { return (text[..tokens[i].Start] + "explain(\"executionStats\")." + text[tokens[i].Start..]); }
		}
		return null;
	}


	/// <summary>Explains a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the plans.</returns>
	private async IAsyncEnumerable<SqlResult> _ExplainCoreAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		string? text = _GetExplainText(_Translate(statement) ?? statement.Text);
		if(text is null)
		{
			yield return new SqlPlan(statement, []);
			yield break;
		}

		List<BsonDocument> explained = [];
		await using(DbCommand cmd = _CreateCommand(statement))
		{
			cmd.CommandText = text;
			_BindVariables(cmd);
			if(cmd is MongoDbCommand c)
			{
				c.ResultShape = MongoDbResultShape.DOCUMENT;
				c.NoTransaction = true;
			}
			using CancellationTokenRegistration reg = cancellationToken.Register(() =>
			{
				try { _CancelCommand(cmd); } catch(Exception) {}
			});
			await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
			do
			{
				while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
				{
					if((reader.FieldCount > 0) && (reader.GetValue(0) is BsonDocument d)) { explained.Add(d); }
				}
			}
			while(await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));
		}

		if(explained.Count == 0) { yield return new SqlPlan(statement, []); }
		foreach(BsonDocument i in explained) { yield return _MongoDbPlan.Create(statement, i); }
	}


	/// <summary>Finds a collection or view in the catalog.</summary>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="database">Name of the database.</param>
	/// <param name="collection">Name of the collection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if there is no collection of that name; names are compared with the case.</returns>
	private static async ValueTask<ICatalogItem?> _FindCollectionAsync(SqlCatalogCache catalog, string database, string collection, CancellationToken cancellationToken)
	{
		ICatalogItem? rval = await catalog.FindObjectAsync([database, collection], SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false);
		return (((rval is not null) && string.Equals(rval.Name, collection, StringComparison.Ordinal)) ? rval : null);
	}


	/// <summary>Gets if a collection exists.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="database">Name of the database.</param>
	/// <param name="collection">Name of the collection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the collection or a view of that name exists, FALSE if it does not exist or the server cannot tell,
	///          for example because the name is invalid or the user may not list the collections.</returns>
	/// <remarks>The collections are listed outside the session of the connection, so that an open transaction is not touched.</remarks>
	private static async Task<bool> _ExistsAsync(MongoDbConnection connection, string database, string collection, CancellationToken cancellationToken)
	{
		try
		{
			ListCollectionNamesOptions options = new() { Filter = new BsonDocument("name", collection) };
			using IAsyncCursor<string> cursor = await connection.Client.GetDatabase(database).ListCollectionNamesAsync(options, cancellationToken).ConfigureAwait(false);
			return ((await cursor.ToListAsync(cancellationToken).ConfigureAwait(false)).Count > 0);
		}
		catch(Exception) when (!cancellationToken.IsCancellationRequested) { return false; }
	}


	/// <summary>Gets the collections that a write is going to create (<see cref="_MongoDbWriteTargets"/>).</summary>
	/// <param name="text">Text of the statement in the shell syntax or JavaScript.</param>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the collections that do not exist yet; NULL if the statement creates no collection. The list is empty if
	///          the statement writes into collections that cannot be determined.</returns>
	/// <remarks>Collections that exist are added to <see cref="_KnownCollections"/>, so that they are checked only once per script.</remarks>
	private async Task<List<(string Database, string Collection)>?> _GetCreatedCollectionsAsync(string text, MongoDbConnection connection, CancellationToken cancellationToken)
	{
		(IReadOnlyList<(string Database, string Collection)> targets, bool unknown) = _MongoDbWriteTargets.Get(text, connection.Database);
		List<(string Database, string Collection)> rval = [];

		foreach((string Database, string Collection) i in targets)
		{
			if(_KnownCollections.Contains(i)) { continue; }

			if(await _ExistsAsync(connection, i.Database, i.Collection, cancellationToken).ConfigureAwait(false))
			{
				_KnownCollections.Add(i);
			}
			else { rval.Add(i); }
		}
		return ((unknown || (rval.Count > 0)) ? rval : null);
	}


	/// <summary>Gets if a statement runs outside an open transaction.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns TRUE for statements that are neither queries nor writes and do not manage a transaction.</returns>
	private static bool _RunsOutsideTransaction(SqlStatement statement)
	{
		return ((statement.Kind is not (SqlStatementKind.QUERY or SqlStatementKind.DML or SqlStatementKind.TRANSACTION)) && (!_Language._ManagesTransaction(statement)));
	}


	/// <summary>Executes a statement and returns the messages of the provider.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteCoreAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if((statement.Kind == SqlStatementKind.DDL) && (Provider.Transaction is not null) && (!_Language._ManagesTransaction(statement)))
		{
			throw new InvalidOperationException("mongodb:transaction.ddl".LookUp("Changes to the structure cannot run while a transaction is open, because they would wait for it. Commit the transaction or roll it back first."));
		}

		Volatile.Write(ref _CatalogChanged, 0);

		string? mql = _Translate(statement);
		if(mql is not null)
		{
			yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "mongodb:sql.translation".LookUp("MQL: $mql", ("mql", mql)));
		}

		MongoDbConnection? connection = (Provider.Connection as MongoDbConnection);
		List<(string Database, string Collection)>? created = null;
		if((statement.Kind == SqlStatementKind.DML) && (connection is not null))
		{
			created = await _GetCreatedCollectionsAsync((mql ?? statement.Text), connection, cancellationToken).ConfigureAwait(false);
		}
		ConcurrentQueue<SqlMessage> messages = new();
		bool inTransaction = ((Provider.Transaction is not null) && (!_RunsOutsideTransaction(statement)));

		void received(object? sender, MongoDbInfoMessageEventArgs e)
		{
			messages.Enqueue(new SqlMessage(statement, SqlMessageSeverity.INFO, e.Message));
		}

		if(connection is not null) { connection.InfoMessage += received; }

		ExceptionDispatchInfo? thrown = null;
		Exception? error = null;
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
					thrown = ExceptionDispatchInfo.Capture(ex);
					error = ex;
					break;
				}

				while(messages.TryDequeue(out SqlMessage? m)) { yield return m; }
				if(e.Current is SqlError se) { error ??= se.Exception; }
				yield return e.Current;
			}
		}
		finally
		{
			if(connection is not null) { connection.InfoMessage -= received; }
		}

		while(messages.TryDequeue(out SqlMessage? m)) { yield return m; }

		if((error is null) && (created is not null))
		{
			_KnownCollections.UnionWith(created);
			Volatile.Write(ref _CatalogChanged, 1);
		}

		if((connection is not null) && (!cancellationToken.IsCancellationRequested))
		{
			foreach(SqlMessage i in await _CheckTransactionAsync(statement, connection, inTransaction, error).ConfigureAwait(false)) { yield return i; }
		}

		thrown?.Throw();
	}


	/// <summary>Compares the transaction of the provider with the transaction of the connection after a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="connection">Connection.</param>
	/// <param name="inTransaction">Determines if the statement has run in the open transaction.</param>
	/// <param name="error">Error of the statement, NULL if it has succeeded.</param>
	/// <returns>Returns the warnings.</returns>
	private async Task<IReadOnlyList<SqlMessage>> _CheckTransactionAsync(SqlStatement statement, MongoDbConnection connection, bool inTransaction, Exception? error)
	{
		List<SqlMessage> rval = [];
		MongoDbProvider? provider = (Provider as MongoDbProvider);

		if(Provider.Transaction is not null)
		{
			if(connection.Transaction is null)
			{
				if((provider is not null) && await provider._ScriptEndedTransactionAsync(error is null).ConfigureAwait(false))
				{
					rval.Add(new SqlMessage(statement, SqlMessageSeverity.WARNING,
											(error is null) ? "mongodb:transaction.scriptcommitted".LookUp("The transaction has been ended by the script.")
															: "mongodb:transaction.scriptrolledback".LookUp("The transaction has been rolled back by the script.")));
				}
			}
			else if(inTransaction && (error is not null) && _IsServerError(error))
			{
				try
				{
					await Provider.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
				}
				catch(Exception)
				{
					if(provider is not null) { await provider._ScriptEndedTransactionAsync(false).ConfigureAwait(false); }
				}
				rval.Add(new SqlMessage(statement, SqlMessageSeverity.WARNING,
										"mongodb:transaction.aborted".LookUp("The server has aborted the transaction because of the error. The transaction has been rolled back.")));
			}
		}
		else if(connection.Transaction is not null)
		{
			rval.Add(new SqlMessage(statement, SqlMessageSeverity.WARNING,
									"mongodb:transaction.foreign".LookUp("The script has begun a transaction of its own. End it in the script with commitTransaction() or abortTransaction(); rqoon shows no uncommitted changes for it.")));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns TRUE: statements on collections are explained with <c>explain("executionStats")</c>.</remarks>
	public override bool CanExplain
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no SQL, but the query for the columns of a table that bulk inserts and plug-ins use,
	///          <c>SELECT &lt;columns&gt; FROM &lt;collection&gt; WHERE 1 = 0</c>, is understood for collections
	///          (<c>db.people</c>, <c>db.getSiblingDB("shop").orders</c> …): the interpreter reads a sample of 100 documents, and
	///          the reader returns no rows. Its columns are the fields of the top level of the sample with <c>_id</c> first, or
	///          for named columns exactly these columns; fields that the sample does not have are of the type
	///          <see cref="object"/>.</remarks>
	public override async Task<ISqlRowReader> OpenReaderAsync(string query, CancellationToken cancellationToken = default)
	{
		ISqlRowReader rval = await base.OpenReaderAsync(query, cancellationToken).ConfigureAwait(false);

		if(_MongoDbProbe.Parse(query, Provider.Connection.Database) is null) { return rval; }
		return new _MongoDbEmptyReader(rval);
	}


	/// <inheritdoc/>
	/// <remarks><para>The table is the expression of a collection, for example <c>db.people</c>
	///          (<see cref="MongoDbCollectionItem.QualifiedName"/>); the columns are fields, with dots for fields of nested
	///          documents. The collection does not need to exist: it is created by the first insert.</para>
	///          <para>Returns a <see cref="MongoDbBulkInsert"/>, which inserts the rows as documents with <c>insertMany</c>.</para></remarks>
	public override Task<ISqlBulkInsert> BeginBulkInsertAsync(string table, IReadOnlyList<string> columns, SqlBulkOptions? options = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(table);
		if(_MongoDbProbe.GetTarget(table, Provider.Connection.Database) is null)
		{
			throw new ArgumentException("mongodb:bulk.error.table".LookUp("$TABLE is no collection.", ("TABLE", table)), nameof(table));
		}
		return base.BeginBulkInsertAsync(table, columns, options, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks><para>Results of <c>find()</c> on a collection can be edited (see <see cref="MongoDbLanguage"/>): the fields of
	///          the top level, if the result has <c>_id</c>. Results of other statements, of views and of system collections are
	///          read-only, as is the column <c>$more</c>.</para>
	///          <para>Every field of the result can be edited, also fields that the catalog does not know from its sample. If the
	///          catalog does not know the collection, for example because it has just been created, the database is read again.</para></remarks>
	public override async Task<SqlEditTarget> GetEditTargetAsync(SqlTable table, SqlCatalogCache catalog, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(catalog);

		SqlColumn? first = table.Columns.FirstOrDefault(m => (!m.IsExpression) && (m.BaseTableName is not null));
		if(first is null) { return SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.EXPRESSION); }

		ICatalogItem? item = await _FindCollectionAsync(catalog, (first.BaseSchemaName ?? string.Empty), first.BaseTableName!, cancellationToken).ConfigureAwait(false);
		if((item is null) && (await catalog.FindContainerAsync([(first.BaseSchemaName ?? string.Empty)], cancellationToken).ConfigureAwait(false) is ICatalogItem database))
		{
			database.Invalidate();
			item = await _FindCollectionAsync(catalog, (first.BaseSchemaName ?? string.Empty), first.BaseTableName!, cancellationToken).ConfigureAwait(false);
		}
		if(item is not ITableItem t) { return SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.UNKNOWN_TABLE); }
		if(SqlCatalogCache.IsView(item)) { return SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.VIEW); }

		List<SqlColumn> columns = table.Columns.Where(m => (!m.IsExpression) && (m.BaseTableName is not null)).ToList();
		SqlColumn? id = columns.FirstOrDefault(m => m.BaseColumn == "_id");
		SqlEditTable target = new(t, columns.Select(m => m.Ordinal).ToList(), ["_id"], (id is null) ? [] : [id.Ordinal],
								  (t.IsUpdatable ? SqlEditRestriction.NONE : SqlEditRestriction.READ_ONLY));

		return new SqlEditTarget(table, table.Columns.Select(m => columns.Contains(m) ? new SqlEditColumn(m, target, target.Restriction)
																						: new SqlEditColumn(m, null, SqlEditRestriction.EXPRESSION)).ToList());
	}


	/// <inheritdoc/>
	/// <remarks><para>Returns <c>find(filter).sort(order)</c> on the collection, for example
	///          <c>db.people.find({ age: { $gt: 30 } }).sort({ name: 1 })</c>.</para>
	///          <para>The filter is a query document; braces may be left out (<c>age: { $gt: 30 }</c>). The order is a sort document
	///          or, as in SQL, a list of fields with <c>ASC</c> or <c>DESC</c> (<c>name, age DESC</c>), which is what the table
	///          editor creates when a header is clicked.</para></remarks>
	public override Task<string> GetTableQueryAsync(ITableItem table, string? filter = null, string? order = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);

		string rval = (string.IsNullOrEmpty(table.QualifiedName) ? ("db.getCollection(" + MongoDbLanguage._Quote(table.Name) + ")") : table.QualifiedName) + ".find(";
		if(!string.IsNullOrWhiteSpace(filter))
		{
			string f = filter.Trim();
			rval += (f.StartsWith('{') ? f : ("{ " + f + " }"));
		}
		rval += ")";
		if(!string.IsNullOrWhiteSpace(order)) { rval += ".sort(" + _GetSortDocument(order.Trim()) + ")"; }

		if(Language.Split(rval).Count != 1) { throw new ArgumentException("databases:edit.error.tablequery".LookUp("The filter and the order must not contain more than one statement.")); }
		return Task.FromResult(rval);
	}


	/// <inheritdoc/>
	/// <remarks>Forgets the collections that the previous script has found, because they may have been dropped since.</remarks>
	public override IAsyncEnumerable<SqlResult> ExecuteAsync(string script, SqlExecutionOptions? options = null, CancellationToken cancellationToken = default)
	{
		IAsyncEnumerable<SqlResult> rval = base.ExecuteAsync(script, options, cancellationToken);

		_KnownCollections.Clear();
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Returns a <see cref="MongoDbBulkInsert"/>.</remarks>
	protected override SqlBulkInsert _CreateBulkInsert(string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		(string database, string collection) = (_MongoDbProbe.GetTarget(table, Provider.Connection.Database)
												?? throw new ArgumentException("The table is no collection.", nameof(table)));
		return new MongoDbBulkInsert(this, table, database, collection, columns, options, ownsTransaction);
	}


	/// <inheritdoc/>
	/// <remarks>Also returns TRUE for writes that have created a database or a collection implicitly, for example the first
	///          <c>insertOne</c> into a collection or an update with <c>upsert</c>.</remarks>
	protected override bool _ChangesCatalog(SqlStatement statement)
	{
		bool rval = (Interlocked.Exchange(ref _CatalogChanged, 0) != 0);
		return (rval || base._ChangesCatalog(statement));
	}


	/// <inheritdoc/>
	/// <remarks>Only writes begin a transaction, unless they manage a transaction of their own (<c>withTransaction</c>).</remarks>
	protected override bool _BeginsTransaction(SqlStatement statement)
	{
		return ((statement.Kind == SqlStatementKind.DML) && (!_Language._ManagesTransaction(statement)));
	}


	/// <inheritdoc/>
	/// <remarks>Translates SQL statements into the shell syntax, sets the language of the command to JavaScript if the statement
	///          needs it, and runs statements that are neither queries nor writes outside the transaction.</remarks>
	protected override DbCommand _CreateCommand(SqlStatement statement)
	{
		string? mql = _Translate(statement);
		DbCommand rval = base._CreateCommand(statement);

		if(rval is MongoDbCommand cmd)
		{
			if(mql is not null) { cmd.CommandText = mql; }
			else if(cmd.Connection!.Languages.Any(m => string.Equals(m.Name, _JAVASCRIPT, StringComparison.OrdinalIgnoreCase)) && _Language._NeedsJavaScript(statement.Text))
			{
				cmd.Language = _JAVASCRIPT;
			}
			cmd.NoTransaction = _RunsOutsideTransaction(statement);
		}
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Reads the results of the statements of edits with columns, whatever shape the connection is set to. A query for
	///          the columns of a collection (<c>SELECT … FROM db.people WHERE 1 = 0</c>, see <see cref="OpenReaderAsync"/>) reads
	///          a sample of the collection instead.</remarks>
	protected override DbCommand _CreateCommand(string sql, IReadOnlyList<KeyValuePair<string, object?>> parameters)
	{
		if(_MongoDbProbe.Parse(sql, Provider.Connection.Database) is { } probe)
		{
			sql = _MongoDbProbe.GetQuery(probe.Table, _PROBE_SAMPLE_SIZE);
		}
		DbCommand rval = base._CreateCommand(sql, parameters);

		if(rval is MongoDbCommand cmd) { cmd.ResultShape = MongoDbResultShape.COLUMNS; }
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>The columns of the result of <c>find()</c> on a collection are the fields of its documents
	///          (<see cref="SqlColumn.BaseColumn"/>) with the database and the collection as base table, so that the result can be
	///          edited (<see cref="GetEditTargetAsync"/>); <c>_id</c> is the key. The column <c>$more</c> is an expression.</remarks>
	protected override IReadOnlyList<SqlColumn> _GetColumns(DbDataReader reader, string commandText)
	{
		if(_MongoDbProbe.Parse(commandText, Provider.Connection.Database) is { } probe)
		{
			return _GetProbeColumns(base._GetColumns(reader, commandText), probe.Database, probe.Collection, probe.Columns);
		}

		IReadOnlyList<SqlColumn> rval = base._GetColumns(reader, commandText);

		if((reader is not MongoDbDataReader r) || (r.ResultShape != MongoDbResultShape.COLUMNS) || (rval.Count == 0)) { return rval; }
		if(_MongoDbEditing.GetFindTarget(_Language, commandText, Provider.Connection.Database) is not (string Database, string Collection) target) { return rval; }

		string display = (target.Database + "." + target.Collection);
		return rval.Select(m => ((m.Ordinal == (rval.Count - 1)) && m.Name.StartsWith(_MORE_COLUMN, StringComparison.Ordinal) && (m.Type == typeof(BsonDocument)))
								? new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, null, null, null, null, true, null, true)
								: new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, display, m.Name, target.Database, target.Collection, false, (m.Name == "_id"),
												(m.Name != "_id"))).ToArray();
	}


	/// <inheritdoc/>
	/// <remarks>Inserts <c>explain("executionStats")</c> before the first method of a collection (<c>find</c>,
	///          <c>aggregate</c>, <c>updateOne</c> …); writes are not carried out. The plan shows the stages of the winning plan
	///          with their statistics; the whole result of <c>explain()</c> is its document. A statement that already calls
	///          <c>explain()</c> is run as it is. Statements without such a method have no plan.</remarks>
	protected override IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		return _ExplainCoreAsync(statement, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the messages of the provider and compares the transactions of the provider and the connection.</remarks>
	protected override IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options, CancellationToken cancellationToken)
	{
		return _ExecuteCoreAsync(statement, options, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>Uses the line and the column of the error. In SQL statements, only errors of the translation have a position,
	///          because the positions of other errors refer to the translation.</remarks>
	protected override int? _GetErrorPosition(Exception exception, SqlStatement statement)
	{
		MongoDbException? e = _GetError(exception);
		if((e is null) || (e.Line < 1)) { return null; }
		if((e is not MongoDbSyntaxException) && _Language._IsSql(statement.Text)) { return null; }

		return _GetPosition(statement.Text, e.Line, e.Column);
	}
}
