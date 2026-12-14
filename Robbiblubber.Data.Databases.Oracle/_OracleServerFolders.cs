namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class provides the folders of the server: users, roles, profiles, tablespaces, directories and contexts.</summary>
/// <remarks><para>The folders read the <c>DBA_</c> views if the user may read them (<c>SELECT_CATALOG_ROLE</c>), otherwise the
///          views of the user: all users from <c>ALL_USERS</c>, the roles granted to the user from <c>USER_ROLE_PRIVS</c> and the
///          tablespaces the user may use from <c>USER_TABLESPACES</c>. Profiles and contexts have no such view; without the
///          right, their folders fail with a message that names the missing role, so they are never silently empty.</para>
///          <para>The definitions come from <c>DBMS_METADATA</c>; roles, profiles, directories and contexts are written from
///          the dictionary if the user may not read them.</para></remarks>
internal static class _OracleServerFolders
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the folders.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the root folders of the server; the auto completion reads them only once they have been loaded
	///          (<see cref="CatalogItemFlag.ON_DEMAND"/>).</returns>
	internal static IReadOnlyList<ICatalogItem> _Create(OracleCatalog catalog)
	{
		return [new CatalogFolder(catalog, null, "databases:folder.users", "Users", (m, n) => _LoadUsersAsync(catalog, m, n), CatalogItemFlag.ON_DEMAND, contentKind: CatalogKind.User),
				new CatalogFolder(catalog, null, "databases:folder.roles", "Roles", (m, n) => _LoadRolesAsync(catalog, m, n), CatalogItemFlag.ON_DEMAND, contentKind: CatalogKind.Role),
				new CatalogFolder(catalog, null, "oracle:folder.profiles", "Profiles", (m, n) => _LoadProfilesAsync(catalog, m, n), CatalogItemFlag.ON_DEMAND, contentKind: OracleKinds.Profile),
				new CatalogFolder(catalog, null, "oracle:folder.tablespaces", "Tablespaces", (m, n) => _LoadTablespacesAsync(catalog, m, n), CatalogItemFlag.ON_DEMAND, contentKind: OracleKinds.Tablespace),
				new CatalogFolder(catalog, null, "oracle:folder.directories", "Directories", (m, n) => _LoadDirectoriesAsync(catalog, m, n), CatalogItemFlag.ON_DEMAND, contentKind: OracleKinds.Directory),
				new CatalogFolder(catalog, null, "oracle:folder.contexts", "Contexts", (m, n) => _LoadContextsAsync(catalog, m, n), CatalogItemFlag.ON_DEMAND, contentKind: OracleKinds.Context)];
	}


	/// <summary>Executes a query on a view that needs a right, for example a <c>DBA_</c> view.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows, NULL if the user may not read the view (ORA-00942, ORA-01031).</returns>
	internal static async Task<List<object?[]>?> _TryQueryAsync(OracleCatalog catalog, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		try
		{
			return await catalog._QueryAsync(sql, cancellationToken, parameters).ConfigureAwait(false);
		}
		catch(DbException ex) when (ex.Message.Contains("ORA-00942", StringComparison.Ordinal) || ex.Message.Contains("ORA-01031", StringComparison.Ordinal)) { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the function that reads a definition with <c>DBMS_METADATA.GET_DDL</c>.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="objectType">Object type of <c>DBMS_METADATA</c>, for example <c>USER</c>.</param>
	/// <param name="name">Name.</param>
	/// <param name="fallback">Definition if the user may not read it, NULL for none.</param>
	/// <returns>Returns the function.</returns>
	private static Func<CancellationToken, Task<string?>> _Ddl(OracleCatalog catalog, string objectType, string name, string? fallback = null)
	{
		return async m => (await catalog._UseMetadataAsync((n, o) => OracleCatalog._GetDdlAsync(n, objectType, null, name, o), m).ConfigureAwait(false) ?? fallback);
	}


	/// <summary>Creates a property.</summary>
	/// <param name="key">Key; the text is looked up with <c>oracle:property.&lt;key&gt;</c>.</param>
	/// <param name="text">Default text.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the property.</returns>
	private static CatalogProperty _Property(string key, string text, object? value)
	{
		return new CatalogProperty(key, ("oracle:property." + key).LookUp(text), value);
	}


	/// <summary>Gets the error of a folder whose view the user may not read.</summary>
	/// <param name="view">View.</param>
	/// <returns>Returns the exception.</returns>
	private static InvalidOperationException _NoRight(string view)
	{
		return new InvalidOperationException("oracle:catalog.noright".LookUp("Reading $view requires the role SELECT_CATALOG_ROLE.", ("view", view)));
	}


	/// <summary>Loads the users.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the users; users that Oracle maintains are system objects.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadUsersAsync(OracleCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]>? rows = await _TryQueryAsync(catalog, "SELECT username, created, oracle_maintained, account_status, default_tablespace, temporary_tablespace, profile, " +
															  "authentication_type, last_login FROM dba_users ORDER BY username", cancellationToken).ConfigureAwait(false);
		bool dba = (rows is not null);
		rows ??= await catalog._QueryAsync("SELECT username, created, oracle_maintained FROM all_users ORDER BY username", cancellationToken).ConfigureAwait(false);

		return rows.Select(m =>
		{
			string name = OracleCatalog._String(m[0])!;
			List<CatalogProperty> properties = [_Property("created", "Created", m[1]), _Property("maintained", "Maintained by Oracle", OracleCatalog._Bool(m[2]))];
			if(dba)
			{
				properties.AddRange([_Property("accountstatus", "Account status", m[3]), _Property("defaulttablespace", "Default tablespace", m[4]),
									 _Property("temporarytablespace", "Temporary tablespace", m[5]), _Property("profile", "Profile", m[6]),
									 _Property("authentication", "Authentication", m[7]), _Property("lastlogin", "Last login", m[8])]);
			}
			bool maintained = OracleCatalog._Bool(m[2]);
			return (ICatalogItem) new OracleDictionaryItem(catalog, folder, CatalogKind.User, name, (maintained ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE),
														   properties, _Ddl(catalog, "USER", name),
														   actions: ((dba && (!maintained)) ? _OracleActions._ForServerObject(catalog, CatalogKind.User, name,
																															  (OracleCatalog._String(m[3]) ?? string.Empty).Contains("LOCKED", StringComparison.Ordinal))
																							   : null));
		}).ToList();
	}


	/// <summary>Loads the roles.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns all roles, or the roles granted to the user if the user may not read <c>DBA_ROLES</c>.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadRolesAsync(OracleCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]>? rows = await _TryQueryAsync(catalog, "SELECT role, oracle_maintained, authentication_type FROM dba_roles ORDER BY role", cancellationToken).ConfigureAwait(false);
		if(rows is not null)
		{
			return rows.Select(m => (ICatalogItem) new OracleDictionaryItem(catalog, folder, CatalogKind.Role, OracleCatalog._String(m[0])!,
																			(OracleCatalog._Bool(m[1]) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE),
																			[_Property("maintained", "Maintained by Oracle", OracleCatalog._Bool(m[1])),
																			 _Property("authentication", "Authentication", m[2])],
																			_Ddl(catalog, "ROLE", OracleCatalog._String(m[0])!, "CREATE ROLE " + catalog._Quote(OracleCatalog._String(m[0])!) + ";"),
																			actions: (OracleCatalog._Bool(m[1]) ? null : _OracleActions._ForServerObject(catalog, CatalogKind.Role, OracleCatalog._String(m[0])!))))
					   .ToList();
		}

		rows = await catalog._QueryAsync("SELECT granted_role, admin_option, default_role FROM user_role_privs ORDER BY granted_role", cancellationToken).ConfigureAwait(false);
		return rows.Select(m => (ICatalogItem) new OracleDictionaryItem(catalog, folder, CatalogKind.Role, OracleCatalog._String(m[0])!, CatalogItemFlag.NONE,
																		[_Property("granted", "Granted to the user", true), _Property("adminoption", "With admin option", OracleCatalog._Bool(m[1])),
																		 _Property("defaultrole", "Default role", OracleCatalog._Bool(m[2]))],
																		_Ddl(catalog, "ROLE", OracleCatalog._String(m[0])!, "CREATE ROLE " + catalog._Quote(OracleCatalog._String(m[0])!) + ";")))
				   .ToList();
	}


	/// <summary>Loads the profiles.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the profiles with their limits as properties.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_PROFILES</c>.</exception>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadProfilesAsync(OracleCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = (await _TryQueryAsync(catalog, "SELECT profile, resource_name, limit FROM dba_profiles ORDER BY profile, resource_type, resource_name", cancellationToken)
									 .ConfigureAwait(false)) ?? throw _NoRight("DBA_PROFILES");

		return rows.GroupBy(m => OracleCatalog._String(m[0])!).Select(m =>
		{
			StringBuilder ddl = new("CREATE PROFILE " + catalog._Quote(m.Key) + " LIMIT");
			foreach(object?[] i in m) { ddl.Append("\n    ").Append(OracleCatalog._String(i[1])).Append(' ').Append(OracleCatalog._String(i[2])); }
			ddl.Append(';');
			List<CatalogProperty> properties = m.Select(n => new CatalogProperty("limit." + OracleCatalog._String(n[1]), OracleCatalog._String(n[1])!, OracleCatalog._String(n[2]),
																				 "oracle:group.limits".LookUp("Limits"))).ToList();
			return (ICatalogItem) new OracleDictionaryItem(catalog, folder, OracleKinds.Profile, m.Key, CatalogItemFlag.NONE, properties, _Ddl(catalog, "PROFILE", m.Key, ddl.ToString()),
														   actions: _OracleActions._ForServerObject(catalog, OracleKinds.Profile, m.Key));
		}).ToList();
	}


	/// <summary>Loads the tablespaces.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns all tablespaces, or those the user may use if the user may not read <c>DBA_TABLESPACES</c>; tablespaces
	///          that are not online are invalid.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadTablespacesAsync(OracleCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		const string COLUMNS = "tablespace_name, status, contents, block_size, logging, extent_management, segment_space_management, bigfile, encrypted";
		List<object?[]>? dbaRows = await _TryQueryAsync(catalog, "SELECT " + COLUMNS + " FROM dba_tablespaces ORDER BY tablespace_name", cancellationToken).ConfigureAwait(false);
		bool dba = (dbaRows is not null);
		List<object?[]> rows = (dbaRows ?? await catalog._QueryAsync("SELECT " + COLUMNS + " FROM user_tablespaces ORDER BY tablespace_name", cancellationToken).ConfigureAwait(false));

		return rows.Select(m => (ICatalogItem) new OracleDictionaryItem(catalog, folder, OracleKinds.Tablespace, OracleCatalog._String(m[0])!,
																		((OracleCatalog._String(m[1]) == "ONLINE") ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID),
																		[_Property("status", "Status", m[1]), _Property("contents", "Contents", m[2]), _Property("blocksize", "Block size", m[3]),
																		 _Property("logging", "Logging", m[4]), _Property("extents", "Extent management", m[5]),
																		 _Property("segmentspace", "Segment space management", m[6]), _Property("bigfile", "Bigfile", OracleCatalog._Bool(m[7])),
																		 _Property("encrypted", "Encrypted", OracleCatalog._Bool(m[8]))],
																		_Ddl(catalog, "TABLESPACE", OracleCatalog._String(m[0])!),
																		actions: (dba ? _OracleActions._ForServerObject(catalog, OracleKinds.Tablespace, OracleCatalog._String(m[0])!) : null))).ToList();
	}


	/// <summary>Loads the directories the user may use.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the directories.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadDirectoriesAsync(OracleCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT directory_name, directory_path, owner FROM all_directories ORDER BY directory_name", cancellationToken).ConfigureAwait(false);

		return rows.Select(m =>
		{
			string name = OracleCatalog._String(m[0])!, path = (OracleCatalog._String(m[1]) ?? string.Empty);
			return (ICatalogItem) new OracleDictionaryItem(catalog, folder, OracleKinds.Directory, name, CatalogItemFlag.NONE,
														   [_Property("path", "Path", path), _Property("owner", "Owner", m[2])],
														   _Ddl(catalog, "DIRECTORY", name, "CREATE OR REPLACE DIRECTORY " + catalog._Quote(name) + " AS " + OracleCatalog._Literal(path) + ";"));
		}).ToList();
	}


	/// <summary>Loads the application contexts.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the contexts; contexts of the schemas that Oracle maintains are system objects.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_CONTEXT</c>.</exception>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadContextsAsync(OracleCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = (await _TryQueryAsync(catalog, "SELECT c.namespace, c.schema, c.package, c.type, u.oracle_maintained FROM dba_context c " +
															  "LEFT JOIN all_users u ON u.username = c.schema ORDER BY c.namespace", cancellationToken).ConfigureAwait(false)) ??
							   throw _NoRight("DBA_CONTEXT");

		return rows.Select(m =>
		{
			string name = OracleCatalog._String(m[0])!, type = (OracleCatalog._String(m[3]) ?? string.Empty);
			string package = ((OracleCatalog._String(m[1]) is string s) ? catalog._Qualify(s, OracleCatalog._String(m[2]) ?? string.Empty) : catalog._Quote(OracleCatalog._String(m[2]) ?? string.Empty));
			string ddl = ("CREATE OR REPLACE CONTEXT " + catalog._Quote(name) + " USING " + package + (((type.Length == 0) || (type == "ACCESSED LOCALLY")) ? string.Empty : (" " + type)) + ";");
			return (ICatalogItem) new OracleDictionaryItem(catalog, folder, OracleKinds.Context, name, (OracleCatalog._Bool(m[4]) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE),
														   [_Property("package", "Package", package), _Property("contexttype", "Type", type)], _Ddl(catalog, "CONTEXT", name, ddl));
		}).ToList();
	}
}
