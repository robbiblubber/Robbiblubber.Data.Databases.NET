namespace Robbiblubber.Data.Databases.PostgreSql;




/// <summary>This class represents the database of a PostgreSQL connection in the catalog.</summary>
/// <remarks><para>The database has folders for its schemas, extensions, casts, procedural languages, event triggers, publications,
///          subscriptions and foreign data (wrappers, servers and user mappings); the databases, roles and tablespaces of the server are folders next to it,
///          at the root of the catalog. It is not part of qualified names, because a connection only reaches its own
///          database.</para>
///          <para>The schemas are sorted by name, the system schemas <c>pg_catalog</c> and <c>information_schema</c> last. TOAST
///          schemas and the temporary schemas of other sessions are not shown.</para></remarks>
public sealed class PostgreSqlDatabaseItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the schemas.</summary>
	private readonly CatalogFolder _Schemas;

	/// <summary>Folder of the extensions.</summary>
	private readonly CatalogFolder _Extensions;

	/// <summary>Folder of the casts.</summary>
	private readonly CatalogFolder _Casts;

	/// <summary>Folder of the procedural languages.</summary>
	private readonly CatalogFolder _Languages;

	/// <summary>Folder of the event triggers.</summary>
	private readonly CatalogFolder _EventTriggers;

	/// <summary>Folder of the publications.</summary>
	private readonly CatalogFolder _Publications;

	/// <summary>Folder of the subscriptions.</summary>
	private readonly CatalogFolder _Subscriptions;

	/// <summary>Folder of the foreign data, with the folders of the wrappers, servers and user mappings.</summary>
	private readonly CatalogFolder _ForeignData;

	/// <summary>Folders of the foreign data wrappers, servers and user mappings.</summary>
	private readonly CatalogFolder[] _ForeignFolders;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="name">Name of the database.</param>
	internal PostgreSqlDatabaseItem(PostgreSqlCatalog catalog, string name): base(catalog, null, name, CatalogKind.Database, true)
	{
		_Schemas = new(catalog, this, "databases:folder.schemas", "Schemas", _LoadSchemasAsync, contentKind: CatalogKind.Schema);
		_Extensions = new(catalog, this, "postgresql:folder.extensions", "Extensions", (m, n) => _PostgreSqlObjects._LoadExtensionsAsync(catalog, m, n),
						  contentKind: PostgreSqlKinds.Extension);
		_Casts = new(catalog, this, "postgresql:folder.casts", "Casts", (m, n) => _PostgreSqlServerObjects._LoadCastsAsync(catalog, m, n), contentKind: PostgreSqlKinds.Cast);
		_Languages = new(catalog, this, "postgresql:folder.languages", "Languages", (m, n) => _PostgreSqlServerObjects._LoadLanguagesAsync(catalog, m, n),
						 contentKind: PostgreSqlKinds.Language);
		_EventTriggers = new(catalog, this, "postgresql:folder.eventtriggers", "Event Triggers", (m, n) => _PostgreSqlServerObjects._LoadEventTriggersAsync(catalog, m, n),
							 contentKind: PostgreSqlKinds.EventTrigger);
		_Publications = new(catalog, this, "postgresql:folder.publications", "Publications", (m, n) => _PostgreSqlServerObjects._LoadPublicationsAsync(catalog, m, n),
							contentKind: PostgreSqlKinds.Publication);
		_Subscriptions = new(catalog, this, "postgresql:folder.subscriptions", "Subscriptions", (m, n) => _PostgreSqlServerObjects._LoadSubscriptionsAsync(catalog, m, n),
							 contentKind: PostgreSqlKinds.Subscription);
		_ForeignData = new(catalog, this, "postgresql:folder.foreigndata", "Foreign Data", (m, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>(_ForeignFolders!));
		_ForeignFolders = [new(catalog, _ForeignData, "postgresql:folder.fdws", "Foreign Data Wrappers", (m, n) => _PostgreSqlServerObjects._LoadForeignDataWrappersAsync(catalog, m, n),
							   contentKind: PostgreSqlKinds.ForeignDataWrapper),
						   new(catalog, _ForeignData, "postgresql:folder.foreignservers", "Foreign Servers", (m, n) => _PostgreSqlServerObjects._LoadForeignServersAsync(catalog, m, n),
							   contentKind: PostgreSqlKinds.ForeignServer),
						   new(catalog, _ForeignData, "postgresql:folder.usermappings", "User Mappings", (m, n) => _PostgreSqlServerObjects._LoadUserMappingsAsync(catalog, m, n),
							   contentKind: PostgreSqlKinds.UserMapping)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the schemas.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schemas; the current schema of the catalog connection has the flag
	///          <see cref="CatalogItemFlag.CURRENT"/>.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadSchemasAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT n.oid::bigint, n.nspname::text, n.nspname IN ('pg_catalog', 'information_schema') FROM pg_namespace n " +
														 "WHERE n.nspname !~ '^pg_toast' AND (n.nspname !~ '^pg_temp_' OR n.oid = pg_my_temp_schema()) " +
														 "ORDER BY 3, 2", cancellationToken).ConfigureAwait(false);
		string? current = await catalog.GetCurrentSchemaAsync(cancellationToken).ConfigureAwait(false);

		return rows.Select(m =>
		{
			string name = PostgreSqlCatalog._String(m[1])!;
			CatalogItemFlag flags = ((PostgreSqlCatalog._Bool(m[2]) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE) |
									 ((name == current) ? CatalogItemFlag.CURRENT : CatalogItemFlag.NONE));
			return (ICatalogItem) new PostgreSqlSchemaItem(catalog, folder, PostgreSqlCatalog._Long(m[0]), name, flags);
		}).ToList();
	}


	/// <summary>Reads the attributes of the database.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the row: owner, encoding, collation, character classification, tablespace, connection limit, comment,
	///          size, version, current user, search path, locale provider and locale; NULL if the database has not been found.</returns>
	private async Task<object?[]?> _ReadAsync(CancellationToken cancellationToken)
	{
		return (await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT pg_get_userbyid(d.datdba)::text, pg_encoding_to_char(d.encoding)::text, d.datcollate::text, d.datctype::text, " +
																"t.spcname::text, d.datconnlimit, shobj_description(d.oid, 'pg_database'), pg_database_size(d.oid), " +
																"current_setting('server_version'), current_user::text, current_setting('search_path'), " +
																"to_jsonb(d) ->> 'datlocprovider', COALESCE(to_jsonb(d) ->> 'datlocale', to_jsonb(d) ->> 'daticulocale') " +
																"FROM pg_database d JOIN pg_tablespace t ON t.oid = d.dattablespace WHERE d.datname = current_database()",
																cancellationToken).ConfigureAwait(false)).FirstOrDefault();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of the database for the database editor.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the database has not been found.</returns>
	public Task<PostgreSqlDatabaseDefinition?> GetDatabaseDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return PostgreSqlDatabaseDefinition.LoadAsync(Catalog, Name, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The database is not part of qualified names.</remarks>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	/// <remarks>The folders are invalidated as well, so their objects are loaded again.</remarks>
	public override void Invalidate()
	{
		base.Invalidate();

		_Schemas.Invalidate();
		_Extensions.Invalidate();
		_Casts.Invalidate();
		_Languages.Invalidate();
		_EventTriggers.Invalidate();
		_Publications.Invalidate();
		_Subscriptions.Invalidate();
		_ForeignData.Invalidate();
		foreach(CatalogFolder i in _ForeignFolders) { i.Invalidate(); }
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>([_Schemas, _Extensions, _Casts, _Languages, _EventTriggers, _Publications, _Subscriptions, _ForeignData]);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return (await GetDatabaseDefinitionAsync(cancellationToken).ConfigureAwait(false))?.GetScript();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		object?[]? row = await _ReadAsync(cancellationToken).ConfigureAwait(false);
		if(row is null) { return []; }

		long limit = PostgreSqlCatalog._Long(row[5]);
		return [_PostgreSqlObjects._Property("serverversion", "Server version", PostgreSqlCatalog._String(row[8])),
				_PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(row[0])),
				_PostgreSqlObjects._Property("encoding", "Encoding", PostgreSqlCatalog._String(row[1])),
				_PostgreSqlObjects._Property("locale", "Locale", (PostgreSqlCatalog._String(row[12]) ?? PostgreSqlCatalog._String(row[2]))),
				_PostgreSqlObjects._Property("ctype", "Character classification", PostgreSqlCatalog._String(row[3])),
				_PostgreSqlObjects._Property("tablespace", "Tablespace", PostgreSqlCatalog._String(row[4])),
				_PostgreSqlObjects._CommonProperty("size", "Size (bytes)", PostgreSqlCatalog._Long(row[7])),
				_PostgreSqlObjects._Property("connectionlimit", "Connection limit", ((limit < 0) ? null : limit)),
				_PostgreSqlObjects._Property("currentuser", "Current user", PostgreSqlCatalog._String(row[9])),
				_PostgreSqlObjects._Property("searchpath", "Search path", PostgreSqlCatalog._String(row[10])),
				_PostgreSqlObjects._Property("comment", "Comment", PostgreSqlCatalog._String(row[6]))];
	}
}
