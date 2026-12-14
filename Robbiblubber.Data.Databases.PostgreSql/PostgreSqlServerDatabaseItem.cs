namespace Robbiblubber.Data.Databases.PostgreSql;

using Robbiblubber.Localization;



/// <summary>This class represents a database of the PostgreSQL server in the catalog, in the folder "Databases" next to the
///          database of the connection.</summary>
/// <remarks><para>The folder lists all databases of the server, the database of the connection as well
///          (<see cref="IsCurrent"/>). Their objects are not shown, because a connection only reaches its own database; to work
///          with another database, the connection switches to it (<see cref="PostgreSqlProvider.ChangeDatabaseAsync"/>).</para>
///          <para><c>template0</c> and <c>template1</c> are system items. Databases are dropped (with <c>FORCE</c> since PostgreSQL
///          13, which ends their sessions first) and renamed; this is not possible for the database of the connection and for
///          the system items.</para></remarks>
public sealed class PostgreSqlServerDatabaseItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Properties.</summary>
	private readonly IReadOnlyList<CatalogProperty> _Properties;

	/// <summary>Version of the server, for example 160004.</summary>
	private readonly int _ServerVersion;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="oid">Object identifier.</param>
	/// <param name="name">Name.</param>
	/// <param name="isCurrent">Determines if the database is the database of the connection.</param>
	/// <param name="allowConnections">Determines if connections to the database are allowed.</param>
	/// <param name="serverVersion">Version of the server.</param>
	/// <param name="properties">Properties.</param>
	internal PostgreSqlServerDatabaseItem(PostgreSqlCatalog catalog, ICatalogItem parent, long oid, string name, bool isCurrent, bool allowConnections, int serverVersion,
										  IReadOnlyList<CatalogProperty> properties): base(catalog, parent, name, PostgreSqlKinds.Database, false,
																						   (((name is "template0" or "template1") ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE) |
																						    (isCurrent ? CatalogItemFlag.CURRENT : CatalogItemFlag.NONE)))
	{
		Oid = oid;
		IsCurrent = isCurrent;
		AllowConnections = allowConnections;
		_ServerVersion = serverVersion;
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the databases of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the databases, sorted by name.</returns>
	/// <remarks>The size is only read for databases the user may connect to; PostgreSQL refuses it for the others.</remarks>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT d.oid::bigint, d.datname::text, d.datname = current_database(), d.datallowconn, pg_get_userbyid(d.datdba)::text, " +
														 "pg_encoding_to_char(d.encoding)::text, COALESCE(to_jsonb(d) ->> 'datlocale', to_jsonb(d) ->> 'daticulocale', d.datcollate::text), " +
														 "d.datctype::text, t.spcname::text, " +
														 "CASE WHEN has_database_privilege(d.oid, 'CONNECT') THEN pg_database_size(d.oid) END, d.datconnlimit, d.datistemplate, " +
														 "(SELECT count(*) FROM pg_stat_activity a WHERE a.datid = d.oid), shobj_description(d.oid, 'pg_database'), " +
														 "current_setting('server_version_num')::int " +
														 "FROM pg_database d JOIN pg_tablespace t ON t.oid = d.dattablespace ORDER BY d.datname", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			long limit = PostgreSqlCatalog._Long(i[10]);
			rval.Add(new PostgreSqlServerDatabaseItem(catalog, folder, PostgreSqlCatalog._Long(i[0]), PostgreSqlCatalog._String(i[1])!, PostgreSqlCatalog._Bool(i[2]),
													  PostgreSqlCatalog._Bool(i[3]), (int) PostgreSqlCatalog._Long(i[14]),
													  [_PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(i[4])),
													   _PostgreSqlObjects._Property("encoding", "Encoding", PostgreSqlCatalog._String(i[5])),
													   _PostgreSqlObjects._Property("locale", "Locale", PostgreSqlCatalog._String(i[6])),
													   _PostgreSqlObjects._Property("ctype", "Character classification", PostgreSqlCatalog._String(i[7])),
													   _PostgreSqlObjects._Property("tablespace", "Tablespace", PostgreSqlCatalog._String(i[8])),
													   _PostgreSqlObjects._CommonProperty("size", "Size (bytes)", ((i[9] is null) ? null : PostgreSqlCatalog._Long(i[9]))),
													   _PostgreSqlObjects._Property("connectionlimit", "Connection limit", ((limit < 0) ? null : limit)),
													   _PostgreSqlObjects._Property("istemplate", "Template", PostgreSqlCatalog._Bool(i[11])),
													   _PostgreSqlObjects._Property("allowconnections", "Allows connections", PostgreSqlCatalog._Bool(i[3])),
													   _PostgreSqlObjects._Property("sessions", "Sessions", PostgreSqlCatalog._Long(i[12])),
													   _PostgreSqlObjects._Property("currentdatabase", "Database of the connection", PostgreSqlCatalog._Bool(i[2])),
													   _PostgreSqlObjects._Property("comment", "Comment", PostgreSqlCatalog._String(i[13]))]));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the notice before the database is dropped: the number of sessions connected to it.</summary>
	/// <param name="force">Determines if the database is dropped with <c>FORCE</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if no session is connected to the database.</returns>
	private async Task<string?> _GetDropNoticeAsync(bool force, CancellationToken cancellationToken)
	{
		long n = PostgreSqlCatalog._Long(await ((PostgreSqlCatalog) Catalog)._ScalarAsync("SELECT count(*) FROM pg_stat_activity WHERE datid = @o::oid", cancellationToken,
																						   ("o", Oid)).ConfigureAwait(false));
		if(n == 0) { return null; }

		return (force ? "postgresql:notice.database.force".LookUp("Sessions connected to the database: $n. They are ended first.", ("n", n.ToString()))
					  : "postgresql:notice.database".LookUp("Sessions connected to the database: $n. DROP DATABASE fails while there are any; Drop (Force) ends them first.",
															("n", n.ToString())));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier.</summary>
	public long Oid
	{
		get;
	}


	/// <summary>Gets if the database is the database of the connection.</summary>
	public bool IsCurrent
	{
		get;
	}


	/// <summary>Gets if connections to the database are allowed.</summary>
	public bool AllowConnections
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of the database for the database editor.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the database no longer exists.</returns>
	public Task<PostgreSqlDatabaseDefinition?> GetDatabaseDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return PostgreSqlDatabaseDefinition.LoadAsync(Catalog, Name, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return PostgreSqlCatalog._Quote(Name); }
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return (await GetDatabaseDefinitionAsync(cancellationToken).ConfigureAwait(false))?.GetScript();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}


	/// <inheritdoc/>
	/// <remarks>The database of the connection and the system items have no actions. Drop (Force) needs PostgreSQL 13.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(IsCurrent || Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		const CatalogActionOption OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);
		List<ICatalogAction> rval = [new CatalogSqlAction("drop", "databases:action.drop", "Drop", OPTIONS, m => "DROP DATABASE " + m.QualifiedName,
														  (m, n) => _GetDropNoticeAsync(false, n))];
		if(_ServerVersion >= 130000)
		{
			rval.Add(new CatalogSqlAction("dropforce", "postgresql:action.dropforce", "Drop (Force)", OPTIONS, m => "DROP DATABASE " + m.QualifiedName + " WITH (FORCE)",
										  (m, n) => _GetDropNoticeAsync(true, n)));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The database of the connection and the system items cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return !(IsCurrent || Flags.HasFlag(CatalogItemFlag.SYSTEM)); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_PostgreSqlActions._GetRenameStatements(this, name, m => "ALTER DATABASE " + QualifiedName + " RENAME TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _PostgreSqlActions._RenameAsync(this, name, cancellationToken);
	}
}
