namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using Npgsql;



/// <summary>This class implements the catalog of a PostgreSQL database.</summary>
/// <remarks><para>The first root item is the database of the connection (<see cref="PostgreSqlDatabaseItem"/>) with its schemas
///          and extensions; each schema (<see cref="PostgreSqlSchemaItem"/>) has folders for its objects. Next to it are the
///          folders of the server: its databases, its users and roles and its tablespaces.</para>
///          <para>Qualified names are written as in SQL, with the schema and quotes where necessary, for example
///          <c>public."Order Items"</c>. PostgreSQL compares quoted names case-sensitively; unquoted names are folded to lower case
///          before. <see cref="FindAsync"/> also finds names without schema in the schemas of the search path.</para>
///          <para>The temporary schemas and TOAST schemas of other sessions are not shown.</para>
///          <para>Catalog queries run with the search path <c>pg_catalog</c>, so definitions name all objects outside of
///          <c>pg_catalog</c> with their schema, like <c>pg_dump</c> does. Scripts (<see cref="CatalogBase.ExecuteScriptAsync"/>)
///          run with the search path of the connection.</para></remarks>
public sealed class PostgreSqlCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Search paths of the catalog connections before they have been set to <c>pg_catalog</c>.</summary>
	private static readonly ConditionalWeakTable<DbConnection, _SearchPath> _SearchPaths = new();

	/// <summary>Statements that cannot run in a transaction: CREATE and DROP of databases and tablespaces, moving a database to
	///          another tablespace, and CREATE, ALTER and DROP of subscriptions (some forms of which connect to the publisher).</summary>
	private static readonly Regex _NonTransactional = new("^\\s*(?:(?:CREATE|DROP)\\s+(?:DATABASE|TABLESPACE)\\b|(?:CREATE|DROP|ALTER)\\s+SUBSCRIPTION\\b|ALTER\\s+DATABASE\\s+(?:\"(?:[^\"]|\"\")*\"|\\S+)\\s+SET\\s+TABLESPACE\\b)",
														   RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	internal PostgreSqlCatalog(PostgreSqlProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a query and reads all rows.</summary>
	/// <param name="connection">Catalog connection.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters; names without prefix, for example <c>s</c> for <c>@s</c>.</param>
	/// <returns>Returns the rows; NULL values are NULL.</returns>
	/// <remarks>The search path of the connection is set to <c>pg_catalog</c> before the first query.</remarks>
	internal static async Task<List<object?[]>> _ReadAsync(DbConnection connection, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		await _GetSearchPathAsync(connection, cancellationToken).ConfigureAwait(false);
		return await _ExecuteReadAsync(connection, sql, cancellationToken, parameters).ConfigureAwait(false);
	}


	/// <summary>Gets the search path that a catalog connection had before it has been set to <c>pg_catalog</c>.</summary>
	/// <param name="connection">Catalog connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the search path.</returns>
	/// <remarks>On the first call for a connection, the search path is read and set to <c>pg_catalog</c>.</remarks>
	internal static async Task<_SearchPath> _GetSearchPathAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(_SearchPaths.TryGetValue(connection, out _SearchPath? rval)) { return rval; }

		object?[] row = (await _ExecuteReadAsync(connection, "SELECT current_setting('search_path'), current_schemas(false)::text[]", cancellationToken).ConfigureAwait(false))[0];
		rval = new(_String(row[0]) ?? string.Empty, _Strings(row[1]));
		await _ExecuteReadAsync(connection, "SELECT set_config('search_path', 'pg_catalog', false)", cancellationToken).ConfigureAwait(false);
		_SearchPaths.AddOrUpdate(connection, rval);
		return rval;
	}


	/// <summary>Gets a value as text.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text, NULL for NULL.</returns>
	internal static string? _String(object? value)
	{
		return ((value is null) ? null : Convert.ToString(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Gets a value as number.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, 0 for NULL.</returns>
	internal static long _Long(object? value)
	{
		return ((value is null) ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Gets a value as Boolean.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the Boolean, FALSE for NULL.</returns>
	/// <remarks>Texts are read as PostgreSQL writes them (<c>t</c>, <c>true</c>, <c>1</c>, …); drivers such as psqlODBC return
	///          Booleans as text.</remarks>
	internal static bool _Bool(object? value)
	{
		if(value is string s)
		{
			return (s.Trim().ToLowerInvariant() is "t" or "true" or "1" or "y" or "yes" or "on");
		}
		return ((value is not null) && Convert.ToBoolean(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Gets a value as list of texts.</summary>
	/// <param name="value">Value: an array, the text of an array (as drivers such as psqlODBC return arrays) or NULL.</param>
	/// <returns>Returns the texts, an empty list for NULL.</returns>
	internal static IReadOnlyList<string> _Strings(object? value)
	{
		if(value is string s) { return (_PostgreSqlValues._ParseArray(s)?.Select(m => m ?? string.Empty).ToList() ?? []); }
		return ((value is System.Collections.IEnumerable e) && (value is not byte[])) ? e.Cast<object?>().Select(m => _String(m) ?? string.Empty).ToList() : [];
	}


	/// <summary>Creates a parameter of a command.</summary>
	/// <param name="command">Command.</param>
	/// <param name="name">Name of the parameter.</param>
	/// <param name="value">Value, NULL for NULL.</param>
	/// <returns>Returns the parameter.</returns>
	/// <remarks>Without Npgsql, arrays are passed as their input text, which the statement casts to the type
	///          (<c>@o::oid[]</c>).</remarks>
	internal static DbParameter _Parameter(DbCommand command, string name, object? value)
	{
		if(command is NpgsqlCommand) { return new NpgsqlParameter(name, (value ?? DBNull.Value)); }

		DbParameter rval = command.CreateParameter();
		rval.ParameterName = name;
		rval.Value = ((value is System.Collections.IEnumerable and not (string or byte[])) ? _PostgreSqlValues._ToText(value) : (value ?? DBNull.Value));
		return rval;
	}


	/// <summary>Quotes a name where necessary.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name as it is written in SQL.</returns>
	internal static string _Quote(string name)
	{
		return PostgreSqlLanguage.Instance.QuoteIdentifier(name);
	}


	/// <summary>Gets a qualified name.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the qualified name as it is written in SQL.</returns>
	internal static string _Qualify(string schema, string name)
	{
		return (_Quote(schema) + "." + _Quote(name));
	}


	/// <summary>Gets a text as SQL string literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal.</returns>
	internal static string _Literal(string text)
	{
		return ("'" + text.Replace("'", "''") + "'");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a query and reads all rows.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows; NULL values are NULL.</returns>
	private static async Task<List<object?[]>> _ExecuteReadAsync(DbConnection connection, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		List<object?[]> rval = new();

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		foreach((string Name, object? Value) i in parameters) { cmd.Parameters.Add(_Parameter(cmd, i.Name, i.Value)); }

		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			object?[] row = new object?[re.FieldCount];
			for(int i = 0; i < row.Length; i++) { row[i] = (re.IsDBNull(i) ? null : re.GetValue(i)); }
			rval.Add(row);
		}
		return rval;
	}



	/// <summary>Gets the length of the schema of a qualified name, that is, the position of the first dot outside of quotes.</summary>
	/// <param name="qualifiedName">Qualified name.</param>
	/// <returns>Returns the length of the schema, 0 if the name has no schema.</returns>
	private static int _GetSchemaLength(string qualifiedName)
	{
		bool quoted = false;
		for(int i = 0; i < qualifiedName.Length; i++)
		{
			if(qualifiedName[i] == '"') { quoted = !quoted; }
			else if((qualifiedName[i] == '.') && (!quoted)) { return i; }
		}
		return 0;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a statement cannot run in a transaction.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns TRUE for CREATE and DROP of databases and tablespaces, for <c>ALTER DATABASE … SET TABLESPACE</c> and for
	///          CREATE, ALTER and DROP of subscriptions, otherwise returns FALSE.</returns>
	/// <remarks>Only some forms of <c>CREATE SUBSCRIPTION</c>, <c>ALTER SUBSCRIPTION</c> and <c>DROP SUBSCRIPTION</c> cannot run in a
	///          transaction; all are executed on their own, because the forms depend on the options.</remarks>
	public static bool IsNonTransactional(string statement)
	{
		ArgumentNullException.ThrowIfNull(statement);
		return _NonTransactional.IsMatch(statement);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds an item.</summary>
	/// <param name="qualifiedName">Qualified name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it has not been found.</returns>
	private async ValueTask<ICatalogItem?> _FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken)
	{
		int n = _GetSchemaLength(qualifiedName);
		if((n == 0) || (!PostgreSqlSchemaItem._IsSchemaKind(kind))) { return await base.FindAsync(qualifiedName, kind, cancellationToken).ConfigureAwait(false); }

		if(await base.FindAsync(qualifiedName[..n], CatalogKind.Schema, cancellationToken).ConfigureAwait(false) is not PostgreSqlSchemaItem schema) { return null; }
		return await schema._FindAsync(qualifiedName, kind, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a query on the catalog connection.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _QueryAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return UseConnectionAsync((m, n) => _ReadAsync(m, sql, n, parameters), cancellationToken);
	}


	/// <summary>Executes a query that returns one value on the catalog connection.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the first value of the first row, NULL if there is none.</returns>
	internal async Task<object?> _ScalarAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return (await _QueryAsync(sql, cancellationToken, parameters).ConfigureAwait(false)).FirstOrDefault()?[0];
	}


	/// <summary>Gets the search path of the catalog connection, as the connection has it for scripts.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the search path.</returns>
	internal Task<_SearchPath> _GetSearchPathAsync(CancellationToken cancellationToken)
	{
		return UseConnectionAsync((m, n) => _GetSearchPathAsync(m, n), cancellationToken);
	}


	/// <summary>Changes the search path of the catalog connection.</summary>
	/// <param name="searchPath">Search path.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the catalog connection has the search path.</returns>
	/// <remarks>The connection keeps working with <c>pg_catalog</c>; the search path is the one that scripts and the lookup of
	///          unqualified names (<see cref="FindAsync"/>) use.</remarks>
	internal Task _ChangeSearchPathAsync(string searchPath, CancellationToken cancellationToken)
	{
		return UseConnectionAsync(async (m, n) =>
		{
			_SearchPaths.Remove(m);
			await _ExecuteReadAsync(m, "SELECT set_config('search_path', @p, false)", n, ("p", searchPath)).ConfigureAwait(false);
			await _GetSearchPathAsync(m, n).ConfigureAwait(false);
		}, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the search path of the connection, as scripts use it.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the search path, for example <c>"$user", public</c>.</returns>
	/// <remarks>Catalog queries run with <c>pg_catalog</c>; this is the search path the connection has apart from that.</remarks>
	public async Task<string> GetSearchPathAsync(CancellationToken cancellationToken = default)
	{
		return (await _GetSearchPathAsync(cancellationToken).ConfigureAwait(false)).Text;
	}


	/// <summary>Gets the current schema of the connection: the first schema of the search path that exists.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schema, NULL if no schema of the search path exists.</returns>
	public async Task<string?> GetCurrentSchemaAsync(CancellationToken cancellationToken = default)
	{
		return (await _GetSearchPathAsync(cancellationToken).ConfigureAwait(false)).Schemas.FirstOrDefault();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>PostgreSQL compares names case-sensitively.</remarks>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.Ordinal; }
	}


	/// <inheritdoc/>
	/// <remarks><para>The first item is the database of the connection string; without a database, PostgreSQL connects to the
	///          database with the name of the user.</para>
	///          <para>Next to it are the folders of the server: "Databases" (<see cref="PostgreSqlServerDatabaseItem"/>), "Users"
	///          and "Roles" (<see cref="PostgreSqlRoleItem"/>: the roles that can log in and the others) and "Tablespaces".</para></remarks>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		string? name = ((PostgreSqlProvider) Provider)._HostDatabase;
		if(name is null)
		{
			NpgsqlConnectionStringBuilder cs = new(Provider.ConnectionString);
			name = ((!string.IsNullOrEmpty(cs.Database)) ? cs.Database : (cs.Username ?? string.Empty));
		}

		return [new PostgreSqlDatabaseItem(this, name),
				new CatalogFolder(this, null, "databases:folder.databases", "Databases", (m, n) => PostgreSqlServerDatabaseItem._LoadAsync(this, m, n),
								  contentKind: PostgreSqlKinds.Database),
				new CatalogFolder(this, null, "databases:folder.users", "Users", (m, n) => PostgreSqlRoleItem._LoadAsync(this, m, true, n), contentKind: CatalogKind.User),
				new CatalogFolder(this, null, "databases:folder.roles", "Roles", (m, n) => PostgreSqlRoleItem._LoadAsync(this, m, false, n), contentKind: CatalogKind.Role),
				new CatalogFolder(this, null, "postgresql:folder.tablespaces", "Tablespaces", (m, n) => PostgreSqlTablespaceItem._LoadAsync(this, m, n),
								  contentKind: PostgreSqlKinds.Tablespace)];
	}


	/// <inheritdoc/>
	/// <remarks><para>The statements run with the search path of the connection.</para>
	///          <para>Statements that cannot run in a transaction (CREATE and DROP of databases and tablespaces,
	///          <c>ALTER DATABASE … SET TABLESPACE</c>, CREATE, ALTER and DROP of subscriptions) are executed on their own; the statements between them run in one
	///          transaction each. If a statement fails, the statements executed before stay executed, except for those of its
	///          transaction.</para></remarks>
	protected override async Task _ExecuteScriptAsync(DbConnection connection, IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		_SearchPath path = await _GetSearchPathAsync(connection, cancellationToken).ConfigureAwait(false);

		await _ExecuteReadAsync(connection, "SELECT set_config('search_path', @p, false)", cancellationToken, ("p", path.Text)).ConfigureAwait(false);
		try
		{
			List<string> block = [];
			foreach(string i in statements)
			{
				if(!IsNonTransactional(i))
				{
					block.Add(i);
					continue;
				}

				if(block.Count > 0) { await base._ExecuteScriptAsync(connection, block, cancellationToken).ConfigureAwait(false); }
				block = [];

				await using DbCommand cmd = connection.CreateCommand();
				cmd.CommandText = i;
				await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
			}
			if(block.Count > 0) { await base._ExecuteScriptAsync(connection, block, cancellationToken).ConfigureAwait(false); }
		}
		finally
		{
			await _ExecuteReadAsync(connection, "SELECT set_config('search_path', 'pg_catalog', false)", CancellationToken.None).ConfigureAwait(false);
		}
	}


	/// <inheritdoc/>
	/// <remarks><para>Objects of schemas are looked up directly in the folder for their kind; partitions in the partitions folders
	///          of their partitioned tables.</para>
	///          <para>Names without schema are looked up in the schemas of the search path of the catalog connection, in their
	///          order.</para></remarks>
	public override async ValueTask<ICatalogItem?> FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(qualifiedName);

		ICatalogItem? rval = await _FindAsync(qualifiedName, kind, cancellationToken).ConfigureAwait(false);
		if((rval is not null) || (kind == CatalogKind.Schema) || (kind == CatalogKind.Database) || (_GetSchemaLength(qualifiedName) > 0)) { return rval; }

		foreach(string i in (await UseConnectionAsync((m, n) => _GetSearchPathAsync(m, n), cancellationToken).ConfigureAwait(false)).Schemas)
		{
			rval = await _FindAsync(_Quote(i) + "." + qualifiedName, kind, cancellationToken).ConfigureAwait(false);
			if(rval is not null) { return rval; }
		}
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>The database item is created again, so all schemas and objects are loaded again.</remarks>
	public override void Invalidate()
	{
		_ResetItems();
		base.Invalidate();
	}
}
