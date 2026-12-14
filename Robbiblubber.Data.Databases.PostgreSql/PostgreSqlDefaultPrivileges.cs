namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds the default privileges of a database or a schema (<c>pg_default_acl</c>): the privileges that new
///          objects of a role get, and creates the <c>ALTER DEFAULT PRIVILEGES</c> statements that change them.</summary>
/// <remarks><para>Default privileges belong to a role and an object type: tables (also views), sequences, functions (also
///          procedures), types (also domains) and, for the database only, schemas.</para>
///          <para>The default privileges of the database replace the built-in privileges of PostgreSQL, which are shown if there are
///          none: all privileges for the role itself, EXECUTE on functions and USAGE on types for <c>PUBLIC</c>. The default
///          privileges of a schema are added to those of the database; they cannot take any of them away.</para></remarks>
public sealed class PostgreSqlDefaultPrivileges
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object types: keyword of ALTER DEFAULT PRIVILEGES, keyword of GRANT and code of <c>defaclobjtype</c>.</summary>
	private static readonly (string Keyword, string ObjectType, string Code)[] _Types =
		[("TABLES", "TABLE", "r"), ("SEQUENCES", "SEQUENCE", "S"), ("FUNCTIONS", "FUNCTION", "f"), ("TYPES", "TYPE", "T"), ("SCHEMAS", "SCHEMA", "n")];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Privileges per role and object type.</summary>
	private readonly Dictionary<(string Role, string ObjectType), PostgreSqlPrivileges> _Privileges = new();

	/// <summary>Determines if the server knows the privilege MAINTAIN.</summary>
	private readonly bool _Maintain;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, NULL for the database.</param>
	/// <param name="currentUser">Current user.</param>
	/// <param name="roles">Roles.</param>
	/// <param name="maintain">Determines if the server knows the privilege MAINTAIN.</param>
	private PostgreSqlDefaultPrivileges(string? schema, string currentUser, IReadOnlyList<string> roles, bool maintain)
	{
		Schema = schema;
		CurrentUser = currentUser;
		Roles = roles;
		_Maintain = maintain;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an object type.</summary>
	/// <param name="keyword">Keyword of ALTER DEFAULT PRIVILEGES, for example <c>TABLES</c>, or code of <c>defaclobjtype</c>.</param>
	/// <returns>Returns the object type.</returns>
	/// <exception cref="ArgumentException">Thrown when the object type is not known.</exception>
	private static (string Keyword, string ObjectType, string Code) _GetType(string keyword)
	{
		foreach((string Keyword, string ObjectType, string Code) i in _Types)
		{
			if((i.Keyword == keyword) || (i.Code == keyword)) { return i; }
		}
		throw new ArgumentException("Objects of the type " + keyword + " have no default privileges.", nameof(keyword));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object types of default privileges.</summary>
	/// <param name="inSchema">Determines if the default privileges belong to a schema, which has no default privileges for
	///                        schemas.</param>
	/// <returns>Returns the keywords of ALTER DEFAULT PRIVILEGES: <c>TABLES</c>, <c>SEQUENCES</c>, <c>FUNCTIONS</c>, <c>TYPES</c>
	///          and, for the database, <c>SCHEMAS</c>.</returns>
	public static IReadOnlyList<string> GetObjectTypes(bool inSchema)
	{
		return _Types.Select(m => m.Keyword).Where(m => (!inSchema) || (m != "SCHEMAS")).ToList();
	}


	/// <summary>Reads the default privileges of the database or a schema.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted; NULL for the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the default privileges, NULL if the schema does not exist.</returns>
	public static async Task<PostgreSqlDefaultPrivileges?> LoadAsync(ICatalog catalog, string? schema, CancellationToken cancellationToken = default)
	{
		PostgreSqlCatalog cat = (PostgreSqlCatalog) catalog;
		object?[] head = (await cat._QueryAsync("SELECT current_user::text, current_setting('server_version_num')::int, " +
												"CASE WHEN @s::text IS NULL THEN 0 ELSE (SELECT oid::bigint FROM pg_namespace WHERE nspname = @s::text) END",
												cancellationToken, ("s", schema)).ConfigureAwait(false))[0];
		if(head[2] is null or DBNull) { return null; }

		long nsp = PostgreSqlCatalog._Long(head[2]);
		List<string> roles = (await PostgreSqlRoleDefinition.GetRoleNamesAsync(catalog, cancellationToken).ConfigureAwait(false)).Where(m => !m.StartsWith("pg_", StringComparison.Ordinal)).ToList();
		PostgreSqlDefaultPrivileges rval = new(schema, PostgreSqlCatalog._String(head[0])!, roles, (PostgreSqlCatalog._Long(head[1]) >= 170000));

		List<(string Role, string ObjectType)> defined = [];
		foreach(object?[] i in await cat._QueryAsync("SELECT pg_get_userbyid(defaclrole)::text, defaclobjtype::text FROM pg_default_acl WHERE defaclnamespace = @n::oid ORDER BY 1, 2",
													 cancellationToken, ("n", nsp)).ConfigureAwait(false))
		{
			defined.Add((PostgreSqlCatalog._String(i[0])!, _GetType(PostgreSqlCatalog._String(i[1])!).Keyword));
		}
		rval.Defined = defined.OrderBy(m => m.Role, StringComparer.Ordinal).ThenBy(m => Array.FindIndex(_Types, n => n.Keyword == m.ObjectType)).ToList();

		string source = ((nsp == 0)
						 ? ("FROM pg_roles r CROSS JOIN unnest('{r,S,f,T,n}'::\"char\"[]) t(c) " +
							"LEFT JOIN pg_default_acl d ON d.defaclrole = r.oid AND d.defaclnamespace = 0 AND d.defaclobjtype = t.c " +
							"CROSS JOIN LATERAL aclexplode(COALESCE(d.defaclacl, acldefault((CASE WHEN t.c = 'S' THEN 's' ELSE t.c::text END)::\"char\", r.oid))) a " +
							"WHERE r.rolname !~ '^pg_'")
						 : "FROM pg_default_acl d JOIN pg_roles r ON r.oid = d.defaclrole CROSS JOIN LATERAL aclexplode(d.defaclacl) a WHERE d.defaclnamespace = @n::oid");
		string code = ((nsp == 0) ? "t.c" : "d.defaclobjtype");
		foreach(object?[] i in await cat._QueryAsync("SELECT r.rolname::text, " + code + "::text, CASE WHEN a.grantee = 0 THEN 'PUBLIC' ELSE pg_get_userbyid(a.grantee)::text END, " +
													 "a.privilege_type::text, bool_or(a.is_grantable) " + source + " GROUP BY 1, 2, 3, 4", cancellationToken, ("n", nsp)).ConfigureAwait(false))
		{
			string role = PostgreSqlCatalog._String(i[0])!, grantee = PostgreSqlCatalog._String(i[2])!, privilege = PostgreSqlCatalog._String(i[3])!;
			PostgreSqlPrivileges privileges = rval._GetOrCreate(role, _GetType(PostgreSqlCatalog._String(i[1])!).Keyword);
			if(!privileges.Available.Contains(privilege)) { continue; }

			PostgreSqlGrant? grant = privileges.Grants.FirstOrDefault(m => m.Role == grantee);
			if(grant is null) { privileges.Grants.Add(grant = new PostgreSqlGrant(grantee)); }
			grant.Privileges.Add(privilege);
			if(PostgreSqlCatalog._Bool(i[4])) { grant.GrantOptions.Add(privilege); }
		}
		foreach(PostgreSqlPrivileges i in rval._Privileges.Values) { i._Sort(); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the privileges of a role and an object type, and creates them if there are none.</summary>
	/// <param name="role">Role.</param>
	/// <param name="objectType">Keyword of ALTER DEFAULT PRIVILEGES, for example <c>TABLES</c>.</param>
	/// <returns>Returns the privileges.</returns>
	private PostgreSqlPrivileges _GetOrCreate(string role, string objectType)
	{
		if(!_Privileges.TryGetValue((role, objectType), out PostgreSqlPrivileges? rval))
		{
			string type = _GetType(objectType).ObjectType;
			rval = new(type);
			if((type == "TABLE") && (!_Maintain)) { rval = new(type, rval.Available.Where(m => m != "MAINTAIN").ToList()); }
			rval.Owner = role;
			_Privileges[(role, objectType)] = rval;
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema, NULL for the default privileges of the database.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets the current user.</summary>
	public string CurrentUser
	{
		get;
	}


	/// <summary>Gets the names of the roles of the server, without the predefined roles.</summary>
	public IReadOnlyList<string> Roles
	{
		get;
	}


	/// <summary>Gets the roles and object types that have default privileges in <c>pg_default_acl</c>.</summary>
	public IReadOnlyList<(string Role, string ObjectType)> Defined
	{
		get; private set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the default privileges of a role and an object type.</summary>
	/// <param name="role">Role whose new objects get the privileges.</param>
	/// <param name="objectType">Keyword of ALTER DEFAULT PRIVILEGES, for example <c>TABLES</c>.</param>
	/// <returns>Returns a copy of the privileges; their owner is the role.</returns>
	public PostgreSqlPrivileges Get(string role, string objectType)
	{
		ArgumentNullException.ThrowIfNull(role);
		if((Schema is not null) && (objectType == "SCHEMAS")) { throw new ArgumentException("Schemas have no default privileges for schemas.", nameof(objectType)); }

		return _GetOrCreate(role, _GetType(objectType).Keyword).Clone();
	}


	/// <summary>Gets the statements that change the default privileges of a role and an object type.</summary>
	/// <param name="role">Role whose new objects get the privileges.</param>
	/// <param name="objectType">Keyword of ALTER DEFAULT PRIVILEGES, for example <c>TABLES</c>.</param>
	/// <param name="privileges">Changed privileges.</param>
	/// <returns>Returns the statements <c>ALTER DEFAULT PRIVILEGES FOR ROLE … [IN SCHEMA …] REVOKE|GRANT …</c>; none if nothing has
	///          changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the privileges are not valid.</exception>
	public IReadOnlyList<string> GetStatements(string role, string objectType, PostgreSqlPrivileges privileges)
	{
		ArgumentNullException.ThrowIfNull(privileges);
		if(privileges.GetError() is string error) { throw new InvalidOperationException(error); }

		string prefix = ("ALTER DEFAULT PRIVILEGES FOR ROLE " + PostgreSqlCatalog._Quote(role) + ((Schema is null) ? string.Empty : (" IN SCHEMA " + PostgreSqlCatalog._Quote(Schema))) + " ");
		return privileges._GetStatements(Get(role, objectType), " ON " + _GetType(objectType).Keyword, prefix);
	}
}
