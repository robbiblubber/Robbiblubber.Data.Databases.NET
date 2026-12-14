namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes the permissions on one securable, for the permissions editor (Permissions…): an object such as
///          a table, a schema, a database or the server.</summary>
/// <remarks><para>The permissions are read from <c>sys.database_permissions</c> (objects, schemas and the database) or
///          <c>sys.server_permissions</c> (the server). <see cref="GetStatements"/> revokes removed permissions and grants or denies
///          new and changed ones.</para>
///          <para>Permissions on the server can only be granted in <c>master</c>, so the statements of the server run there.</para></remarks>
public sealed class SqlServerPermissionSet
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Securable class of objects of a schema, such as tables, views, procedures, functions, sequences and synonyms.</summary>
	public const string OBJECT = "OBJECT";

	/// <summary>Securable class of schemas.</summary>
	public const string SCHEMA = "SCHEMA";

	/// <summary>Securable class of databases.</summary>
	public const string DATABASE = "DATABASE";

	/// <summary>Securable class of the server.</summary>
	public const string SERVER = "SERVER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Permissions on tables and views.</summary>
	private static readonly string[] _TABLE = ["SELECT", "INSERT", "UPDATE", "DELETE", "REFERENCES", "ALTER", "CONTROL", "VIEW DEFINITION", "TAKE OWNERSHIP", "VIEW CHANGE TRACKING"];

	/// <summary>Permissions on procedures and scalar functions.</summary>
	private static readonly string[] _ROUTINE = ["EXECUTE", "ALTER", "CONTROL", "VIEW DEFINITION", "TAKE OWNERSHIP"];

	/// <summary>Permissions on table-valued functions.</summary>
	private static readonly string[] _TABLE_FUNCTION = ["SELECT", "INSERT", "UPDATE", "DELETE", "REFERENCES", "ALTER", "CONTROL", "VIEW DEFINITION", "TAKE OWNERSHIP"];

	/// <summary>Permissions on sequences.</summary>
	private static readonly string[] _SEQUENCE = ["UPDATE", "REFERENCES", "ALTER", "CONTROL", "VIEW DEFINITION", "TAKE OWNERSHIP"];

	/// <summary>Permissions on synonyms.</summary>
	private static readonly string[] _SYNONYM = ["SELECT", "INSERT", "UPDATE", "DELETE", "EXECUTE", "CONTROL", "VIEW DEFINITION", "TAKE OWNERSHIP"];

	/// <summary>Permissions on schemas.</summary>
	private static readonly string[] _SCHEMA = ["SELECT", "INSERT", "UPDATE", "DELETE", "EXECUTE", "REFERENCES", "ALTER", "CONTROL", "VIEW DEFINITION", "TAKE OWNERSHIP",
												"VIEW CHANGE TRACKING", "CREATE SEQUENCE"];

	/// <summary>Permissions on databases.</summary>
	private static readonly string[] _DATABASE = ["CONNECT", "SELECT", "INSERT", "UPDATE", "DELETE", "EXECUTE", "REFERENCES", "CREATE TABLE", "CREATE VIEW", "CREATE PROCEDURE",
												  "CREATE FUNCTION", "CREATE SCHEMA", "CREATE SYNONYM", "CREATE TYPE", "CREATE ROLE", "ALTER", "ALTER ANY SCHEMA", "ALTER ANY USER",
												  "ALTER ANY ROLE", "BACKUP DATABASE", "BACKUP LOG", "SHOWPLAN", "VIEW DEFINITION", "VIEW DATABASE STATE", "CONTROL"];

	/// <summary>Permissions on the server.</summary>
	private static readonly string[] _SERVER = ["CONNECT SQL", "CONNECT ANY DATABASE", "VIEW ANY DATABASE", "VIEW ANY DEFINITION", "VIEW SERVER STATE", "ALTER SERVER STATE",
												"ALTER TRACE", "ALTER ANY LOGIN", "ALTER ANY DATABASE", "CREATE ANY DATABASE", "SELECT ALL USER SECURABLES",
												"IMPERSONATE ANY LOGIN", "SHUTDOWN", "CONTROL SERVER"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection; <c>master</c> for the server.</param>
	/// <param name="securableClass">Securable class: <see cref="OBJECT"/>, <see cref="SCHEMA"/>, <see cref="DATABASE"/> or
	///                              <see cref="SERVER"/>.</param>
	/// <param name="schema">Schema of an object, or the schema itself; NULL for the database and the server.</param>
	/// <param name="name">Name of an object; NULL for other securables.</param>
	/// <param name="kind">Kind of the securable, for example <see cref="CatalogKind.Table"/>.</param>
	/// <param name="objectType">Type of an object (<c>sys.objects.type</c>), for example <c>IF</c>, so the permissions of
	///                          functions fit; NULL if unknown.</param>
	/// <exception cref="ArgumentException">Thrown when the securable class is unknown or a name is missing.</exception>
	public SqlServerPermissionSet(string? database, string securableClass, string? schema, string? name, CatalogKind kind, string? objectType = null)
	{
		if(securableClass is not (OBJECT or SCHEMA or DATABASE or SERVER)) { throw new ArgumentException("Unknown securable class.", nameof(securableClass)); }
		if((securableClass is OBJECT or SCHEMA) && string.IsNullOrEmpty(schema)) { throw new ArgumentException("The securable needs a schema.", nameof(schema)); }
		if((securableClass == OBJECT) && string.IsNullOrEmpty(name)) { throw new ArgumentException("The object needs a name.", nameof(name)); }

		Database = ((securableClass == SERVER) ? "master" : database);
		SecurableClass = securableClass;
		Schema = ((securableClass is OBJECT or SCHEMA) ? schema : null);
		Name = ((securableClass == OBJECT) ? name : null);
		Kind = kind;
		AvailablePermissions = _GetAvailable(securableClass, kind, objectType);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection; <c>master</c> for the server.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the securable class: <see cref="OBJECT"/>, <see cref="SCHEMA"/>, <see cref="DATABASE"/> or
	///          <see cref="SERVER"/>.</summary>
	public string SecurableClass
	{
		get;
	}


	/// <summary>Gets the schema of an object or the schema itself, NULL for the database and the server.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets the name of an object, NULL for other securables.</summary>
	public string? Name
	{
		get;
	}


	/// <summary>Gets the kind of the securable.</summary>
	public CatalogKind Kind
	{
		get;
	}


	/// <summary>Gets the securable as the statements name it after <c>ON</c>, for example <c>OBJECT::dbo.Kunden</c>; NULL for the
	///          database and the server.</summary>
	public string? Securable
	{
		get
		{
			return SecurableClass switch
			{
				OBJECT => ("OBJECT::" + SqlServerCatalog._Qualify(Schema!, Name!)),
				SCHEMA => ("SCHEMA::" + SqlServerCatalog._Quote(Schema!)),
				_ => null
			};
		}
	}


	/// <summary>Gets the name to show, for example <c>dbo.Kunden</c>.</summary>
	public string DisplayName
	{
		get
		{
			return SecurableClass switch
			{
				OBJECT => SqlServerCatalog._Qualify(Schema!, Name!),
				SCHEMA => SqlServerCatalog._Quote(Schema!),
				DATABASE => (Database ?? "sqlserver:permissions.thisdatabase".LookUp("Database")),
				_ => "sqlserver:permissions.server".LookUp("Server")
			};
		}
	}


	/// <summary>Gets the permissions that can be granted on the securable; permissions in the database that are not in the list
	///          are added when the set is read.</summary>
	public IReadOnlyList<string> AvailablePermissions
	{
		get; private set;
	}


	/// <summary>Gets the principals that permissions can be granted to, sorted by name: users and roles of the database, or logins
	///          and server roles for the server.</summary>
	public IReadOnlyList<string> Principals
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the permissions.</summary>
	public List<SqlServerPermission> Permissions
	{
		get; set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the permissions of a securable.</summary>
	/// <param name="securableClass">Securable class.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="objectType">Object type, NULL if unknown.</param>
	/// <returns>Returns the permissions.</returns>
	private static IReadOnlyList<string> _GetAvailable(string securableClass, CatalogKind kind, string? objectType)
	{
		switch(securableClass)
		{
			case SCHEMA: return _SCHEMA;
			case DATABASE: return _DATABASE;
			case SERVER: return _SERVER;
		}
		if(kind == CatalogKind.Procedure) { return _ROUTINE; }
		if(kind == CatalogKind.Function)
		{
			return (objectType?.Trim()) switch
			{
				"FN" or "FS" => _ROUTINE,
				"IF" or "TF" or "FT" => _TABLE_FUNCTION,
				_ => _ROUTINE.Concat(_TABLE_FUNCTION).Distinct().ToArray()
			};
		}
		if(kind == CatalogKind.Sequence) { return _SEQUENCE; }
		if(kind == CatalogKind.Synonym) { return _SYNONYM; }
		return _TABLE;
	}


	/// <summary>Gets the key of a permission.</summary>
	/// <param name="permission">Permission.</param>
	/// <returns>Returns the key.</returns>
	private static string _Key(SqlServerPermission permission)
	{
		return (permission.Principal.ToUpperInvariant() + "\u0001" + permission.Permission.Trim().ToUpperInvariant());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the permissions on a securable.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="securable">Securable with its class and names; its permissions are not used.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the permissions, NULL if the object or schema does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerPermissionSet?> LoadAsync(ICatalog catalog, SqlServerPermissionSet securable, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(securable);
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		SqlServerPermissionSet rval = (SqlServerPermissionSet) securable.MemberwiseClone();
		string sql;

		if(securable.SecurableClass == SERVER)
		{
			rval.Principals = (await c._QueryAsync(null, "SELECT p.name FROM sys.server_principals p WHERE p.type IN ('S', 'U', 'G', 'R', 'E', 'X') AND p.is_fixed_role = 0 " +
														 "AND p.principal_id <> 1 AND p.name NOT LIKE '##%' ORDER BY p.name", cancellationToken).ConfigureAwait(false))
							  .Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).ToList();
			sql = "SELECT SUSER_NAME(p.grantee_principal_id), p.permission_name, p.state FROM sys.server_permissions p WHERE p.class = 100 ORDER BY 1, 2";
		}
		else
		{
			string filter;
			if(securable.SecurableClass == OBJECT)
			{
				string id = ("OBJECT_ID(" + SqlServerCatalog._Literal(SqlServerCatalog._Qualify(securable.Schema!, securable.Name!)) + ")");
				if((await c._QueryAsync(securable.Database, "SELECT " + id, cancellationToken).ConfigureAwait(false)).FirstOrDefault()?[0] is null or DBNull) { return null; }
				filter = ("p.class = 1 AND p.minor_id = 0 AND p.major_id = " + id);
			}
			else if(securable.SecurableClass == SCHEMA)
			{
				string id = ("SCHEMA_ID(" + SqlServerCatalog._Literal(securable.Schema!) + ")");
				if((await c._QueryAsync(securable.Database, "SELECT " + id, cancellationToken).ConfigureAwait(false)).FirstOrDefault()?[0] is null or DBNull) { return null; }
				filter = ("p.class = 3 AND p.major_id = " + id);
			}
			else { filter = "p.class = 0"; }

			rval.Principals = (await c._QueryAsync(securable.Database, "SELECT p.name FROM sys.database_principals p WHERE p.type IN ('S', 'U', 'G', 'R', 'A', 'E', 'X', 'C', 'K') " +
																	   "AND p.is_fixed_role = 0 AND p.name NOT IN ('sys', 'INFORMATION_SCHEMA', 'dbo') ORDER BY p.name",
															  cancellationToken).ConfigureAwait(false))
							  .Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).ToList();
			sql = ("SELECT USER_NAME(p.grantee_principal_id), p.permission_name, p.state FROM sys.database_permissions p WHERE " + filter + " ORDER BY 1, 2");
		}

		rval.Permissions = (await c._QueryAsync(rval.Database, sql, cancellationToken).ConfigureAwait(false))
						   .Select(m => new SqlServerPermission(SqlServerCatalog._String(m[0]) ?? string.Empty, SqlServerCatalog._String(m[1]) ?? string.Empty,
																(SqlServerCatalog._String(m[2])?.Trim()) switch { "W" => SqlServerPermission.GRANT_WITH_GRANT_OPTION,
																												  "D" => SqlServerPermission.DENY,
																												  _ => SqlServerPermission.GRANT }))
						   .Where(m => (m.Principal.Length > 0) && (m.Permission.Length > 0)).ToList();
		rval.AvailablePermissions = securable.AvailablePermissions.Concat(rval.Permissions.Select(m => m.Permission).Where(m => !securable.AvailablePermissions.Contains(m))
																						  .Distinct().Order(StringComparer.Ordinal)).ToList();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the permissions.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerPermissionSet Clone()
	{
		SqlServerPermissionSet rval = (SqlServerPermissionSet) MemberwiseClone();
		rval.Permissions = [.. Permissions];
		return rval;
	}


	/// <summary>Gets why the permissions cannot be applied.</summary>
	/// <returns>Returns the error text, NULL if the permissions are valid.</returns>
	public string? GetError()
	{
		HashSet<string> keys = [];
		foreach(SqlServerPermission i in Permissions)
		{
			if(string.IsNullOrWhiteSpace(i.Principal)) { return SqlServerDefinitions._Error("permissions", "principal", "Each permission needs a user or role."); }
			if(!AvailablePermissions.Contains(i.Permission.Trim().ToUpperInvariant()))
			{
				return SqlServerDefinitions._Error("permissions", "permission", "The permission $name cannot be granted here.", ("name", i.Permission));
			}
			if(!SqlServerPermission.States.Contains(i.State)) { return SqlServerDefinitions._Error("permissions", "state", "The state $name is unknown.", ("name", i.State)); }
			if(!keys.Add(_Key(i)))
			{
				return SqlServerDefinitions._Error("permissions", "duplicate", "$principal has the permission $name more than once.", ("principal", i.Principal), ("name", i.Permission));
			}
		}
		return null;
	}


	/// <summary>Gets the statements that change the permissions.</summary>
	/// <param name="original">Permissions in the database.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, and for the server, the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(SqlServerPermissionSet original)
	{
		ArgumentNullException.ThrowIfNull(original);
		return SqlServerDefinitions._InDatabase(Database, SqlServerPermission._GetStatementsOn(Securable, original.Permissions, Permissions));
	}
}
