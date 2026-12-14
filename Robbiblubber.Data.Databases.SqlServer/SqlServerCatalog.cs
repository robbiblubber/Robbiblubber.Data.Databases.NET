namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;
using System.Globalization;
using System.Text;

using Microsoft.Data.SqlClient;



/// <summary>This class implements the catalog of a SQL Server connection.</summary>
/// <remarks><para>The root item is the server (<see cref="SqlServerServerItem"/>). It has a folder with the databases
///          (<see cref="SqlServerDatabaseItem"/>) and folders for the logins, server roles, credentials, linked servers, server
///          triggers and the jobs of the SQL Server Agent. A database has its schemas (<see cref="SqlServerSchemaItem"/>) and folders
///          for database triggers, security and storage. Azure SQL Database only shows the database of the connection.</para>
///          <para>The database of the catalog connection is the home database: it is listed first, its objects are named with
///          schema and name (<c>dbo.Kunden</c>), and the auto completion reads its schemas at once. The objects of other databases
///          are named with three parts (<c>Lager.dbo.Artikel</c>); these databases have the flag
///          <see cref="CatalogItemFlag.ON_DEMAND"/>, so the auto completion reads them once they have been opened or a name
///          qualified with them has been typed. <c>master</c>, <c>model</c>, <c>msdb</c> and <c>tempdb</c> as well as the schemas
///          <c>sys</c> and <c>INFORMATION_SCHEMA</c> have the flag <see cref="CatalogItemFlag.SYSTEM"/>.</para>
///          <para>The catalog reads the catalog views (<c>sys.*</c>) of each database in its context: queries for other databases
///          are sent through <c>[database].sys.sp_executesql</c>, and so are the statements of actions. Names are compared
///          ignoring the case. Values are written into the queries as literals, so the catalog works with any driver.</para></remarks>
public sealed class SqlServerCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kinds of the objects that belong to a schema.</summary>
	private static readonly CatalogKind[] _SchemaKinds = [CatalogKind.Table, CatalogKind.View, CatalogKind.Synonym, CatalogKind.Sequence, CatalogKind.Function,
														  CatalogKind.Procedure, CatalogKind.UserDefinedType, SqlServerKinds.Object];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the session information.</summary>
	private readonly object _Lock = new();

	/// <summary>Load of the session information, NULL if it has not been requested.</summary>
	private Task<_SqlServerSession>? _Session = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	internal SqlServerCatalog(SqlServerProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a query and reads all rows.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows of the first result that has columns; NULL values are NULL.</returns>
	internal static async Task<List<object?[]>> _ReadAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.CommandTimeout = 0;

		List<object?[]> rval = [];
		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while((re.FieldCount == 0) && await re.NextResultAsync(cancellationToken).ConfigureAwait(false)) {}
		if(re.FieldCount == 0) { return rval; }

		while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			object?[] row = new object?[re.FieldCount];
			for(int i = 0; i < row.Length; i++) { row[i] = (re.IsDBNull(i) ? null : re.GetValue(i)); }
			rval.Add(row);
		}
		return rval;
	}


	/// <summary>Executes a statement without result.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	internal static async Task _ExecuteAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.CommandTimeout = 0;
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Determines if the errors of an exception of another driver have a native error number, for example the
	///          errors of an <c>OdbcException</c>; this assembly does not reference these drivers.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="number">Error number.</param>
	/// <returns>Returns TRUE if an item of the property <c>Errors</c> has the number in its property <c>NativeError</c>.</returns>
	private static bool _HasNativeError(Exception exception, int number)
	{
		if(exception.GetType().GetProperty("Errors")?.GetValue(exception) is not System.Collections.IEnumerable errors) { return false; }
		foreach(object? i in errors)
		{
			if((i?.GetType().GetProperty("NativeError")?.GetValue(i) is int n) && (n == number)) { return true; }
		}
		return false;
	}


	/// <summary>Determines if an exception is a SQL Server error.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="number">Error number.</param>
	/// <returns>Returns TRUE if the exception or one of its inner exceptions is a <see cref="SqlException"/> with the number;
	///          for other drivers, if one of their errors has the number as native error (ODBC), or if the message contains the
	///          number in brackets (<c>[334]</c>) or after <c>Msg</c>.</returns>
	internal static bool _IsError(Exception exception, int number)
	{
		string code = number.ToString(CultureInfo.InvariantCulture);
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(i is SqlException s)
			{
				foreach(Microsoft.Data.SqlClient.SqlError j in s.Errors)
				{
					if(j.Number == number) { return true; }
				}
				continue;
			}
			if(_HasNativeError(i, number)) { return true; }
			if(i.Message.Contains("[" + code + "]", StringComparison.Ordinal) || i.Message.Contains("Msg " + code, StringComparison.Ordinal)) { return true; }
		}
		return false;
	}


	/// <summary>Gets a value as text.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text, NULL for NULL.</returns>
	internal static string? _String(object? value)
	{
		if(value is null) { return null; }
		return Convert.ToString(value, CultureInfo.InvariantCulture);
	}


	/// <summary>Gets a value as number.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, NULL for NULL or a number that does not fit.</returns>
	internal static long? _Long(object? value)
	{
		if(value is null) { return null; }
		try
		{
			return Convert.ToInt64(value, CultureInfo.InvariantCulture);
		}
		catch(Exception ex) when (ex is OverflowException or FormatException or InvalidCastException) { return null; }
	}


	/// <summary>Gets a value as Boolean.</summary>
	/// <param name="value">Value: a Boolean, a number or a text.</param>
	/// <returns>Returns TRUE for TRUE, numbers other than 0 and the texts <c>1</c> and <c>TRUE</c>; FALSE otherwise.</returns>
	internal static bool _Bool(object? value)
	{
		if(value is null) { return false; }
		if(value is bool b) { return b; }
		if(value is string s) { return ((s.Trim() == "1") || s.Trim().Equals("TRUE", StringComparison.OrdinalIgnoreCase)); }
		return ((_Long(value) ?? 0) != 0);
	}


	/// <summary>Gets NULL for an empty text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the trimmed text, NULL if it is NULL or empty.</returns>
	internal static string? _NullIfEmpty(string? text)
	{
		text = text?.Trim();
		return (string.IsNullOrEmpty(text) ? null : text);
	}


	/// <summary>Gets a text as Unicode string literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal, for example <c>N'O''Brien'</c>.</returns>
	internal static string _Literal(string text)
	{
		return ("N'" + text.Replace("'", "''", StringComparison.Ordinal) + "'");
	}


	/// <summary>Quotes a name where necessary.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name, in brackets if necessary.</returns>
	internal static string _Quote(string name)
	{
		return SqlServerLanguage.Instance.QuoteIdentifier(name);
	}


	/// <summary>Qualifies a name with its schema.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the qualified name, for example <c>dbo.Kunden</c>.</returns>
	internal static string _Qualify(string schema, string name)
	{
		return (_Quote(schema) + "." + _Quote(name));
	}


	/// <summary>Splits a qualified name into its parts.</summary>
	/// <param name="qualifiedName">Qualified name, for example <c>[Lager].dbo."Artikel"</c>.</param>
	/// <returns>Returns the unquoted parts; an empty part between two dots (<c>Lager..Artikel</c>) is an empty text.</returns>
	internal static List<string> _Split(string qualifiedName)
	{
		List<string> rval = [];
		StringBuilder part = new();
		char close = '\0';

		for(int i = 0; i < qualifiedName.Length; i++)
		{
			char c = qualifiedName[i];
			if(close != '\0')
			{
				if(c == close)
				{
					if(((i + 1) < qualifiedName.Length) && (qualifiedName[i + 1] == close)) { part.Append(c); i++; continue; }
					close = '\0';
					continue;
				}
				part.Append(c);
			}
			else if(c == '[') { close = ']'; }
			else if(c == '"') { close = '"'; }
			else if(c == '.')
			{
				rval.Add(part.ToString().Trim());
				part.Clear();
			}
			else { part.Append(c); }
		}
		rval.Add(part.ToString().Trim());
		return rval;
	}


	/// <summary>Gets the statement that executes a statement in a database.</summary>
	/// <param name="database">Database, NULL for the home database.</param>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement for the home database, otherwise <c>EXEC [database].sys.sp_executesql N'…'</c>.</returns>
	internal static string _InDatabase(string? database, string sql)
	{
		if(database is null) { return sql; }
		return ("EXEC " + _Quote(database) + ".sys.sp_executesql " + _Literal(sql));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the session information.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the information.</returns>
	private async Task<_SqlServerSession> _LoadSessionAsync(CancellationToken cancellationToken)
	{
		object?[] row = (await _QueryAsync(null, "SELECT DB_NAME(), SCHEMA_NAME(), CAST(SERVERPROPERTY('EngineEdition') AS int), " +
												 "CAST(SERVERPROPERTY('ProductMajorVersion') AS int), SUSER_SNAME()", cancellationToken).ConfigureAwait(false))[0];
		return new _SqlServerSession((_String(row[0]) ?? string.Empty), (_String(row[1]) ?? "dbo"), (int) (_Long(row[2]) ?? 0), (int) (_Long(row[3]) ?? 0),
									 (_String(row[4]) ?? string.Empty));
	}


	/// <summary>Finds a trigger of a table or view; triggers have the schema of their table, so they are not found below the
	///          table by their qualified name.</summary>
	/// <param name="database">Database, NULL for the home database.</param>
	/// <param name="schema">Schema, NULL for the default schema of the user, then <c>dbo</c>.</param>
	/// <param name="name">Name of the trigger.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the trigger, NULL if it has not been found.</returns>
	private async ValueTask<ICatalogItem?> _FindTriggerAsync(string? database, string? schema, string name, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync(database, "SELECT OBJECT_SCHEMA_NAME(t.parent_id), OBJECT_NAME(t.parent_id), OBJECT_SCHEMA_NAME(t.object_id) FROM sys.triggers t " +
															 "WHERE t.parent_class = 1 AND t.name = " + _Literal(name), cancellationToken).ConfigureAwait(false);
		foreach(object?[] i in rows.OrderBy(m => ((schema is null) ? (string.Equals(_String(m[2]), "dbo", StringComparison.OrdinalIgnoreCase) ? 1 : 0) : 0)))
		{
			if((schema is not null) && (!string.Equals(_String(i[2]), schema, StringComparison.OrdinalIgnoreCase))) { continue; }
			if(await _FindInSchemaAsync(database, _String(i[0]), _String(i[1])!, cancellationToken, CatalogKind.Table, CatalogKind.View).ConfigureAwait(false) is not ICatalogItem table) { continue; }

			foreach(CatalogFolder j in (await table.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<CatalogFolder>().Where(m => m.ContentKind == CatalogKind.Trigger))
			{
				ICatalogItem? rval = (await j.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(m => _NameComparer.Equals(m.Name, name));
				if(rval is not null) { return rval; }
			}
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the home database, NULL if the session information has not been loaded yet.</summary>
	internal string? _HomeDatabase
	{
		get
		{
			lock(_Lock)
			{
				return ((_Session?.IsCompletedSuccessfully == true) ? _Session.Result.Database : null);
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the session information of the catalog connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the information.</returns>
	internal Task<_SqlServerSession> _GetSessionAsync(CancellationToken cancellationToken)
	{
		Task<_SqlServerSession> rval;
		lock(_Lock)
		{
			if((_Session is null) || _Session.IsFaulted || _Session.IsCanceled) { _Session = _LoadSessionAsync(CancellationToken.None); }
			rval = _Session;
		}
		return rval.WaitAsync(cancellationToken);
	}


	/// <summary>Executes a query in a database.</summary>
	/// <param name="database">Database, NULL for the home database or queries on the server.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _QueryAsync(string? database, string sql, CancellationToken cancellationToken)
	{
		return UseConnectionAsync((m, n) => _ReadAsync(m, _InDatabase(database, sql), n), cancellationToken);
	}


	/// <summary>Executes statements in a database.</summary>
	/// <param name="database">Database, NULL for the home database or statements on the server.</param>
	/// <param name="statements">Statements.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statements have been executed.</returns>
	internal Task _ExecuteInAsync(string? database, IEnumerable<string> statements, CancellationToken cancellationToken)
	{
		List<string> list = statements.ToList();
		return UseConnectionAsync(async (m, n) =>
		{
			foreach(string i in list) { await _ExecuteAsync(m, _InDatabase(database, i), n).ConfigureAwait(false); }
		}, cancellationToken);
	}


	/// <summary>Executes statements in a database in one transaction: if a statement fails, the transaction is rolled back.</summary>
	/// <param name="database">Database, NULL for the home database or statements on the server.</param>
	/// <param name="statements">Statements.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statements have been executed and committed.</returns>
	internal Task _ExecuteInTransactionAsync(string? database, IEnumerable<string> statements, CancellationToken cancellationToken)
	{
		List<string> list = statements.ToList();
		if(list.Count == 0) { return Task.CompletedTask; }
		return UseConnectionAsync(async (m, n) =>
		{
			await _ExecuteAsync(m, "BEGIN TRANSACTION", n).ConfigureAwait(false);
			try
			{
				foreach(string i in list) { await _ExecuteAsync(m, _InDatabase(database, i), n).ConfigureAwait(false); }
				await _ExecuteAsync(m, "COMMIT TRANSACTION", n).ConfigureAwait(false);
			}
			catch(Exception)
			{
				try { await _ExecuteAsync(m, "IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION", CancellationToken.None).ConfigureAwait(false); }
				catch(Exception) {}
				throw;
			}
		}, cancellationToken);
	}


	/// <summary>Gets a database.</summary>
	/// <param name="name">Name, NULL for the home database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the database, NULL if there is none.</returns>
	internal async ValueTask<SqlServerDatabaseItem?> _GetDatabaseAsync(string? name, CancellationToken cancellationToken)
	{
		foreach(SqlServerServerItem i in Items.OfType<SqlServerServerItem>())
		{
			foreach(SqlServerDatabaseItem j in await i._GetDatabasesAsync(cancellationToken).ConfigureAwait(false))
			{
				if((name is null) ? j.IsHome : string.Equals(j.Name, name, StringComparison.OrdinalIgnoreCase)) { return j; }
			}
		}
		return null;
	}


	/// <summary>Gets a schema.</summary>
	/// <param name="database">Database, NULL for the home database.</param>
	/// <param name="name">Name of the schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schema, NULL if there is none or the database cannot be accessed.</returns>
	internal async ValueTask<SqlServerSchemaItem?> _GetSchemaAsync(string? database, string name, CancellationToken cancellationToken)
	{
		if((await _GetDatabaseAsync(database, cancellationToken).ConfigureAwait(false) is not SqlServerDatabaseItem db) || (!db.IsAccessible)) { return null; }
		try
		{
			return (await db.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerSchemaItem>()
				   .FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
		}
		catch(DbException) { return null; }
	}


	/// <summary>Finds an object of a schema.</summary>
	/// <param name="database">Database, NULL for the home database.</param>
	/// <param name="schema">Schema, NULL for the default schema and then <c>dbo</c>.</param>
	/// <param name="name">Name of the object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="kinds">Kinds to look for, in this order.</param>
	/// <returns>Returns the object, NULL if there is none.</returns>
	internal async ValueTask<ICatalogItem?> _FindInSchemaAsync(string? database, string? schema, string name, CancellationToken cancellationToken, params CatalogKind[] kinds)
	{
		List<string> schemas = [];
		if(schema is not null) { schemas.Add(schema); }
		else
		{
			if(await _GetDatabaseAsync(database, cancellationToken).ConfigureAwait(false) is SqlServerDatabaseItem db)
			{
				schemas.Add(await db._GetDefaultSchemaAsync(cancellationToken).ConfigureAwait(false));
			}
			if(!schemas.Contains("dbo", StringComparer.OrdinalIgnoreCase)) { schemas.Add("dbo"); }
		}

		foreach(string i in schemas)
		{
			if(await _GetSchemaAsync(database, i, cancellationToken).ConfigureAwait(false) is not SqlServerSchemaItem s) { continue; }
			foreach(CatalogKind j in kinds)
			{
				if(await s._FindAsync(name, j, cancellationToken).ConfigureAwait(false) is ICatalogItem rval) { return rval; }
			}
		}
		return null;
	}


	/// <summary>Resolves a name of a table or view as a statement would: with the default schema and then <c>dbo</c>, through
	///          synonyms.</summary>
	/// <param name="database">Database, NULL for the home database.</param>
	/// <param name="schema">Schema, NULL if the name is not qualified.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the table or view, NULL if there is none.</returns>
	internal async ValueTask<SqlServerTableItem?> _ResolveRelationAsync(string? database, string? schema, string name, CancellationToken cancellationToken)
	{
		ICatalogItem? item = await _FindInSchemaAsync(database, schema, name, cancellationToken, CatalogKind.Table, CatalogKind.View, CatalogKind.Synonym).ConfigureAwait(false);
		for(int i = 0; (i < 8) && (item is SqlServerSynonymItem synonym); i++)
		{
			item = await synonym.GetTargetAsync(cancellationToken).ConfigureAwait(false);
		}
		return (item as SqlServerTableItem);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider.</summary>
	public new SqlServerProvider Provider
	{
		get { return (SqlServerProvider) base.Provider; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the catalog connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name of the database.</returns>
	public async Task<string> GetHomeDatabaseAsync(CancellationToken cancellationToken = default)
	{
		return (await _GetSessionAsync(cancellationToken).ConfigureAwait(false)).Database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Names are compared ignoring the case, as with the usual collations.</remarks>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.OrdinalIgnoreCase; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return [new SqlServerServerItem(this)];
	}


	/// <inheritdoc/>
	/// <remarks>Folders that load on demand (security, storage, the folders of the server) are only searched once they have
	///          been loaded.</remarks>
	protected override bool _IsOnPath(ICatalogItem item, string qualifiedName)
	{
		if((item.Kind == CatalogKind.Folder) && item.Flags.HasFlag(CatalogItemFlag.ON_DEMAND) && (!item.ChildrenLoaded)) { return false; }
		return base._IsOnPath(item, qualifiedName);
	}


	/// <inheritdoc/>
	/// <remarks><para>Databases are found by their name. Schemas are found with one part in the home database, with two parts
	///          (<c>database.schema</c>) in the database. Objects of schemas are found as SQL Server resolves their names: one part
	///          in the default schema and then <c>dbo</c> of the home database, two parts as <c>schema.object</c> in the home
	///          database, three parts as <c>database.schema.object</c> (an empty schema stands for the default schema).</para>
	///          <para>Other items are found by their qualified name; the name of the home database may lead it.</para></remarks>
	public override async ValueTask<ICatalogItem?> FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(qualifiedName);

		List<string> parts = _Split(qualifiedName);
		string home = await GetHomeDatabaseAsync(cancellationToken).ConfigureAwait(false);
		string? database(string name) { return (string.Equals(name, home, StringComparison.OrdinalIgnoreCase) ? null : name); }

		if(kind == CatalogKind.Database)
		{
			return ((parts.Count == 1) ? await _GetDatabaseAsync(parts[0], cancellationToken).ConfigureAwait(false) : null);
		}
		if(kind == CatalogKind.Schema)
		{
			if(parts.Count == 1) { return await _GetSchemaAsync(null, parts[0], cancellationToken).ConfigureAwait(false); }
			return ((parts.Count == 2) ? await _GetSchemaAsync(database(parts[0]), parts[1], cancellationToken).ConfigureAwait(false) : null);
		}
		if(_SchemaKinds.Contains(kind))
		{
			if(parts[^1].Length == 0) { return null; }
			return parts.Count switch
			{
				1 => await _FindInSchemaAsync(null, null, parts[0], cancellationToken, kind).ConfigureAwait(false),
				2 => ((parts[0].Length == 0) ? null : await _FindInSchemaAsync(null, parts[0], parts[1], cancellationToken, kind).ConfigureAwait(false)),
				3 => await _FindInSchemaAsync(database(parts[0]), _NullIfEmpty(parts[1]), parts[2], cancellationToken, kind).ConfigureAwait(false),
				_ => null
			};
		}

		if((kind == CatalogKind.Trigger) && (parts.Count <= 3) && parts.All(m => m.Length > 0))
		{
			if(await _FindTriggerAsync(((parts.Count == 3) ? database(parts[0]) : null), ((parts.Count >= 2) ? parts[^2] : null), parts[^1], cancellationToken).ConfigureAwait(false) is ICatalogItem trigger)
			{
				return trigger;
			}
		}
		if(parts.Any(m => m.Length == 0)) { return null; }
		if((parts.Count >= 4) && string.Equals(parts[0], home, StringComparison.OrdinalIgnoreCase)) { parts.RemoveAt(0); }
		return await base.FindAsync(string.Join(".", parts.Select(_Quote)), kind, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		lock(_Lock)
		{
			_Session = null;
		}
		_ResetItems();
		base.Invalidate();
	}
}



/// <summary>This class holds the information about the session of the catalog connection.</summary>
/// <param name="Database">Home database: the database of the connection.</param>
/// <param name="Schema">Default schema of the user in the home database.</param>
/// <param name="Edition">Engine edition (<c>SERVERPROPERTY('EngineEdition')</c>); 5 is Azure SQL Database, 8 Azure SQL Managed
///                       Instance.</param>
/// <param name="Major">Major version, for example 16 for SQL Server 2022.</param>
/// <param name="Login">Login of the session.</param>
internal sealed record class _SqlServerSession(string Database, string Schema, int Edition, int Major, string Login)
{
	/// <summary>Gets if the server is Azure SQL Database.</summary>
	public bool IsAzureDatabase
	{
		get { return (Edition == 5); }
	}


	/// <summary>Gets if the catalog views have the columns of SQL Server 2022 (ledger tables, for example).</summary>
	public bool Has2022
	{
		get { return ((Major >= 16) || (Edition is 5 or 8)); }
	}
}
