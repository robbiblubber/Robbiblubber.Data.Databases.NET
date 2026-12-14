namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class implements the root item of a SQL Server catalog: the server of the connection.</summary>
/// <remarks><para>It is named after the server setting or the connection. Its properties are read from <c>SERVERPROPERTY</c> and the
///          functions of the session, which every login can read.</para>
///          <para>Its children are the folder of the databases (the home database first, then the other databases and the system
///          databases) and, except on Azure SQL Database, the folders for logins, server roles, credentials, linked servers,
///          server triggers and the jobs of the SQL Server Agent. These folders load on demand.</para></remarks>
public sealed class SqlServerServerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of the system databases.</summary>
	private static readonly HashSet<string> _SystemDatabases = new(["master", "model", "msdb", "tempdb"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the databases.</summary>
	private readonly CatalogFolder _Databases;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	internal SqlServerServerItem(SqlServerCatalog catalog): base(catalog, null, _GetName(catalog.Provider), CatalogKind.Server, true)
	{
		_Databases = new(catalog, this, "databases:folder.databases", "Databases", _LoadDatabasesAsync, contentKind: CatalogKind.Database);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the server.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the server setting, if the provider works on its own and has no enhanced connection string; otherwise the
	///          name of the connection.</returns>
	private static string _GetName(SqlServerProvider provider)
	{
		if((provider.HostProvider is null) && string.IsNullOrWhiteSpace(provider.EnhancedConnectionString) && (provider.Server.Trim().Length > 0)) { return provider.Server.Trim(); }
		return provider.Name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the databases.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the home database, the other databases and the system databases. On Azure SQL Database, only the home
	///          database is returned.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadDatabasesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		_SqlServerSession session = await Catalog._GetSessionAsync(cancellationToken).ConfigureAwait(false);
		List<object?[]> rows = await Catalog._QueryAsync(null, "SELECT d.name, d.state_desc, HAS_DBACCESS(d.name), d.database_id FROM sys.databases d ORDER BY d.name",
														 cancellationToken).ConfigureAwait(false);

		List<(int Order, ICatalogItem Item)> rval = [];
		foreach(object?[] i in rows)
		{
			string name = SqlServerCatalog._String(i[0])!, state = (SqlServerCatalog._String(i[1]) ?? "ONLINE");
			bool home = string.Equals(name, session.Database, StringComparison.OrdinalIgnoreCase);
			if(session.IsAzureDatabase && (!home)) { continue; }

			bool system = _SystemDatabases.Contains(name), access = ((state == "ONLINE") && (SqlServerCatalog._Long(i[2]) == 1));
			CatalogItemFlag flags = ((system ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE) | (home ? CatalogItemFlag.CURRENT : CatalogItemFlag.ON_DEMAND) |
									 (access ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID));
			rval.Add((home ? 0 : (system ? 2 : 1), new SqlServerDatabaseItem(Catalog, folder, name, flags, home, access, state)));
		}
		return rval.OrderBy(m => m.Order).Select(m => m.Item).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the databases.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the databases.</returns>
	internal async ValueTask<IReadOnlyList<SqlServerDatabaseItem>> _GetDatabasesAsync(CancellationToken cancellationToken)
	{
		return (await _Databases.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerDatabaseItem>().ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new SqlServerCatalog Catalog
	{
		get { return (SqlServerCatalog) base.Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The server is not part of qualified names.</remarks>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		_Databases.Invalidate();
	}


	/// <inheritdoc/>
	/// <remarks>The children are the folder of the databases and the folders of the server.</remarks>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		_SqlServerSession session = await Catalog._GetSessionAsync(cancellationToken).ConfigureAwait(false);
		if(session.IsAzureDatabase) { return [_Databases]; }

		return [_Databases, .. _SqlServerServerFolders._Create(Catalog, this, session)];
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return await Catalog.UseConnectionAsync(async (m, n) =>
		{
			List<CatalogProperty> rval = [];

			await using DbCommand cmd = m.CreateCommand();
			cmd.CommandText = "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)), CAST(SERVERPROPERTY('EngineEdition') AS int), " +
							  "CAST(SERVERPROPERTY('Edition') AS nvarchar(128)), @@SERVERNAME, CAST(SERVERPROPERTY('InstanceName') AS nvarchar(128)), " +
							  "CAST(SERVERPROPERTY('Collation') AS nvarchar(128)), DB_NAME(), SUSER_SNAME(), USER_NAME(), SCHEMA_NAME()";
			await using DbDataReader re = await cmd.ExecuteReaderAsync(n).ConfigureAwait(false);
			if(!await re.ReadAsync(n).ConfigureAwait(false)) { return rval; }

			string? text(int i) { return (re.IsDBNull(i) ? null : Convert.ToString(re.GetValue(i))); }
			void add(string key, string symbol, string label, string? value)
			{
				if(!string.IsNullOrEmpty(value)) { rval.Add(new(key, symbol.LookUp(label), value)); }
			}

			int? edition = (re.IsDBNull(1) ? null : Convert.ToInt32(re.GetValue(1)));
			add("version", "sqlserver:property.version", "Version", (SqlServerRecognizer.GetProduct(text(0), edition) ?? text(0)));
			add("edition", "sqlserver:property.edition", "Edition", text(2));
			add("server", "sqlserver:property.server", "Server", text(3));
			add("instance", "sqlserver:property.instance", "Instance", text(4));
			add("collation", "sqlserver:property.collation", "Collation", text(5));
			add("database", "sqlserver:property.database", "Database", text(6));
			add("login", "sqlserver:property.login", "Login", text(7));
			add("user", "sqlserver:property.user", "User", text(8));
			add("schema", "sqlserver:property.schema", "Default schema", text(9));
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}
}
