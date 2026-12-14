namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes a user of a SQL Server database, for the user editor: its login, its default schema and the
///          roles it is a member of.</summary>
/// <remarks><para>A new user is created with <c>CREATE USER … FOR LOGIN</c> or <c>WITHOUT LOGIN</c>; changes are written with
///          <c>ALTER USER</c> (name, default schema, login) and <c>ALTER ROLE … ADD / DROP MEMBER</c>.</para>
///          <para>The users of SQL Server (<c>dbo</c>, <c>guest</c>, <c>sys</c>, <c>INFORMATION_SCHEMA</c>), users with a password
///          of a contained database, and users from certificates, asymmetric keys or external providers can only be
///          viewed.</para></remarks>
public sealed class SqlServerUserDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Type of users of a login.</summary>
	public const string LOGIN = "LOGIN";

	/// <summary>Type of users without login.</summary>
	public const string WITHOUT_LOGIN = "WITHOUT LOGIN";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="name">Name.</param>
	/// <param name="type">Type: <see cref="LOGIN"/> or <see cref="WITHOUT_LOGIN"/>.</param>
	public SqlServerUserDefinition(string? database, string name, string type = LOGIN)
	{
		Database = database;
		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the type: <see cref="LOGIN"/>, <see cref="WITHOUT_LOGIN"/>, or the authentication of SQL Server for
	///          users that can only be viewed, for example <c>DATABASE</c>.</summary>
	public string Type
	{
		get; set;
	}


	/// <summary>Gets or sets the login of a user of the type <see cref="LOGIN"/>; NULL for a user whose login no longer
	///          exists.</summary>
	public string? Login
	{
		get; set;
	}


	/// <summary>Gets or sets the default schema; NULL for <c>dbo</c>, or to keep it.</summary>
	public string? DefaultSchema
	{
		get; set;
	}


	/// <summary>Gets or sets the database roles that the user is a member of, without <c>public</c>.</summary>
	public List<string> Roles
	{
		get; set;
	} = [];


	/// <summary>Gets the roles of the database that a user can be a member of, sorted by name.</summary>
	public IReadOnlyList<string> AvailableRoles
	{
		get; private set;
	} = [];


	/// <summary>Gets the logins of the server, sorted by name.</summary>
	public IReadOnlyList<string> Logins
	{
		get; private set;
	} = [];


	/// <summary>Gets the schemas of the database, sorted by name.</summary>
	public IReadOnlyList<string> Schemas
	{
		get; private set;
	} = [];


	/// <summary>Gets why the user cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a user, or only the lists for a new user.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="name">Name; NULL reads only the roles, logins and schemas for a new user.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such user.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerUserDefinition?> LoadAsync(ICatalog catalog, string? database, string? name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		List<string> list(List<object?[]> rows) => rows.Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).ToList();

		List<string> roles = list(await c._QueryAsync(database, "SELECT name FROM sys.database_principals WHERE type = 'R' AND name <> 'public' ORDER BY name", cancellationToken).ConfigureAwait(false));
		List<string> logins = list(await c._QueryAsync(null, "SELECT name FROM sys.server_principals WHERE type IN ('S', 'U', 'G') AND name NOT LIKE '##%' ORDER BY name",
													   cancellationToken).ConfigureAwait(false));
		List<string> schemas = list(await c._QueryAsync(database, "SELECT name FROM sys.schemas ORDER BY name", cancellationToken).ConfigureAwait(false));
		if(name is null) { return new SqlServerUserDefinition(database, string.Empty) { AvailableRoles = roles, Logins = logins, Schemas = schemas }; }

		object?[]? row = (await c._QueryAsync(database, "SELECT p.principal_id, p.type, p.authentication_type_desc, SUSER_SNAME(p.sid), p.default_schema_name FROM sys.database_principals p " +
														"WHERE p.type IN ('S', 'U', 'G', 'E', 'X', 'C', 'K') AND p.name = " + SqlServerCatalog._Literal(name),
											  cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		long id = (SqlServerCatalog._Long(row[0]) ?? 0);
		string type = (SqlServerCatalog._String(row[1])?.Trim() ?? "S"), authentication = (SqlServerCatalog._String(row[2]) ?? "INSTANCE");
		SqlServerUserDefinition rval = new(database, name, (type is "S" or "U" or "G") ? (authentication switch { "INSTANCE" or "WINDOWS" => LOGIN, "NONE" => WITHOUT_LOGIN, _ => authentication })
																					 : authentication)
		{
			Login = SqlServerCatalog._String(row[3]),
			DefaultSchema = SqlServerCatalog._String(row[4]),
			AvailableRoles = roles,
			Logins = logins,
			Schemas = schemas
		};
		rval.Roles = list(await c._QueryAsync(database, "SELECT r.name FROM sys.database_role_members x JOIN sys.database_principals r ON r.principal_id = x.role_principal_id " +
														"WHERE x.member_principal_id = " + id + " ORDER BY r.name", cancellationToken).ConfigureAwait(false));
		if((id < 5) || (name is "dbo" or "guest" or "sys" or "INFORMATION_SCHEMA"))
		{
			rval.ReadOnlyReason = "sqlserver:user.readonly.system".LookUp("The user $name belongs to SQL Server.", ("name", name));
		}
		else if(rval.Type is not (LOGIN or WITHOUT_LOGIN))
		{
			rval.ReadOnlyReason = "sqlserver:user.readonly.type".LookUp("Users of the type $type can only be viewed.", ("type", rval.Type));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerUserDefinition Clone()
	{
		SqlServerUserDefinition rval = (SqlServerUserDefinition) MemberwiseClone();
		rval.Roles = [.. Roles];
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new user.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerUserDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return SqlServerDefinitions._Error("user", "name", "The user needs a name of at most 128 characters."); }
		if(Type is not (LOGIN or WITHOUT_LOGIN)) { return SqlServerDefinitions._Error("user", "type", "The user needs a login or the type without login."); }
		if((original is not null) && (Type != original.Type)) { return SqlServerDefinitions._Error("user", "changetype", "The type of a user cannot be changed."); }
		if(Type == LOGIN)
		{
			if((Login is null) && ((original is null) || (original.Login is not null))) { return SqlServerDefinitions._Error("user", "login", "The user needs a login."); }
			if((Login is not null) && !string.Equals(Login, original?.Login, StringComparison.OrdinalIgnoreCase) && !Logins.Contains(Login, StringComparer.OrdinalIgnoreCase))
			{
				return SqlServerDefinitions._Error("user", "nologin", "There is no login $name.", ("name", Login));
			}
		}
		if((DefaultSchema is not null) && !string.Equals(DefaultSchema, original?.DefaultSchema, StringComparison.OrdinalIgnoreCase) &&
		   !Schemas.Contains(DefaultSchema, StringComparer.OrdinalIgnoreCase))
		{
			return SqlServerDefinitions._Error("user", "schema", "There is no schema $name.", ("name", DefaultSchema));
		}
		if(Roles.FirstOrDefault(m => !AvailableRoles.Contains(m, StringComparer.OrdinalIgnoreCase)) is string role)
		{
			return SqlServerDefinitions._Error("user", "role", "There is no role $name.", ("name", role));
		}
		return null;
	}


	/// <summary>Gets the statements that create the user or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new user.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(SqlServerUserDefinition? original)
	{
		List<string> rval = [];
		string name = SqlServerCatalog._Quote(Name);
		if(original is null)
		{
			rval.Add("CREATE USER " + name + ((Type == LOGIN) ? (" FOR LOGIN " + SqlServerCatalog._Quote(Login ?? string.Empty)) : " WITHOUT LOGIN") +
					 ((DefaultSchema is null) ? string.Empty : (" WITH DEFAULT_SCHEMA = " + SqlServerCatalog._Quote(DefaultSchema))));
		}
		else
		{
			List<string> changes = [];
			if(Name != original.Name) { changes.Add("NAME = " + name); }
			if((DefaultSchema is not null) && !string.Equals(DefaultSchema, original.DefaultSchema, StringComparison.OrdinalIgnoreCase))
			{
				changes.Add("DEFAULT_SCHEMA = " + SqlServerCatalog._Quote(DefaultSchema));
			}
			if((Type == LOGIN) && (Login is not null) && !string.Equals(Login, original.Login, StringComparison.OrdinalIgnoreCase))
			{
				changes.Add("LOGIN = " + SqlServerCatalog._Quote(Login));
			}
			if(changes.Count > 0) { rval.Add("ALTER USER " + SqlServerCatalog._Quote(original.Name) + " WITH " + string.Join(", ", changes)); }
		}

		IReadOnlyList<string> roles = (original?.Roles ?? []);
		foreach(string i in roles.Where(m => !Roles.Contains(m, StringComparer.OrdinalIgnoreCase))) { rval.Add("ALTER ROLE " + SqlServerCatalog._Quote(i) + " DROP MEMBER " + name); }
		foreach(string i in Roles.Where(m => !roles.Contains(m, StringComparer.OrdinalIgnoreCase))) { rval.Add("ALTER ROLE " + SqlServerCatalog._Quote(i) + " ADD MEMBER " + name); }
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
