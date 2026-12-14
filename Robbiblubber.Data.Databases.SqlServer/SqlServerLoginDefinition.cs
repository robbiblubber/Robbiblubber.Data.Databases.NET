namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes a SQL Server login, for the login editor: the authentication, the password options, the
///          defaults, the server roles and the users of the login in the databases.</summary>
/// <remarks><para>A new login is created with <c>CREATE LOGIN</c>; changes are written with <c>ALTER LOGIN</c>, <c>ALTER SERVER
///          ROLE</c> and, for the users, with <c>CREATE USER</c>, <c>ALTER USER</c> and <c>DROP USER</c> in the databases
///          (<c>EXEC [db].sys.sp_executesql</c>).</para>
///          <para>The password cannot be read. It is sent as text in the statement, so SQL Server can check it against the
///          password policy; NULL keeps the password of an existing login.</para>
///          <para>Logins of SQL Server (<c>##…##</c>, <c>NT SERVICE\…</c>, <c>NT AUTHORITY\…</c>) and logins from certificates,
///          asymmetric keys or external providers can only be viewed.</para></remarks>
public sealed class SqlServerLoginDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Type of logins with a password of SQL Server.</summary>
	public const string SQL = "SQL";

	/// <summary>Type of Windows users and groups.</summary>
	public const string WINDOWS = "WINDOWS";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	/// <param name="type">Type: <see cref="SQL"/> or <see cref="WINDOWS"/>.</param>
	public SqlServerLoginDefinition(string name, string type = SQL)
	{
		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name; Windows logins are named <c>DOMAIN\name</c>.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the type: <see cref="SQL"/>, <see cref="WINDOWS"/>, or the type of SQL Server for logins that can
	///          only be viewed, for example <c>CERTIFICATE_MAPPED_LOGIN</c>.</summary>
	public string Type
	{
		get; set;
	}


	/// <summary>Gets or sets the new password, NULL to keep the password of an existing login.</summary>
	public string? Password
	{
		get; set;
	}


	/// <summary>Gets or sets if the password policy of Windows applies (<c>CHECK_POLICY</c>).</summary>
	public bool CheckPolicy
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the password expires (<c>CHECK_EXPIRATION</c>); needs <see cref="CheckPolicy"/>.</summary>
	public bool CheckExpiration
	{
		get; set;
	}


	/// <summary>Gets or sets if the password has to be changed at the next login (<c>MUST_CHANGE</c>); needs
	///          <see cref="CheckPolicy"/>, <see cref="CheckExpiration"/> and a new password.</summary>
	public bool MustChange
	{
		get; set;
	}


	/// <summary>Gets or sets the default database; NULL for <c>master</c>, or to keep it.</summary>
	public string? DefaultDatabase
	{
		get; set;
	}


	/// <summary>Gets or sets the default language, for example <c>Deutsch</c>; NULL for the language of the server, or to keep
	///          it.</summary>
	public string? DefaultLanguage
	{
		get; set;
	}


	/// <summary>Gets or sets if the login is enabled.</summary>
	public bool IsEnabled
	{
		get; set;
	} = true;


	/// <summary>Gets if the login is locked out after too many failed logins; a new password unlocks it.</summary>
	public bool IsLocked
	{
		get; private set;
	}


	/// <summary>Gets if the login is the login of the connection.</summary>
	public bool IsCurrentLogin
	{
		get; private set;
	}


	/// <summary>Gets or sets the server roles that the login is a member of, without <c>public</c>.</summary>
	public List<string> ServerRoles
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the users of the login in the databases.</summary>
	public List<SqlServerUserMapping> Mappings
	{
		get; set;
	} = [];


	/// <summary>Gets the server roles that a login can be a member of, sorted by name.</summary>
	public IReadOnlyList<string> AvailableServerRoles
	{
		get; private set;
	} = [];


	/// <summary>Gets the databases that can be accessed, sorted by name; the users of the login are read from them.</summary>
	public IReadOnlyList<string> Databases
	{
		get; private set;
	} = [];


	/// <summary>Gets the languages of the server, sorted by name.</summary>
	public IReadOnlyList<string> Languages
	{
		get; private set;
	} = [];


	/// <summary>Gets why the login cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that runs a statement in a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement.</returns>
	private static string _In(string database, string sql)
	{
		return ("EXEC " + SqlServerCatalog._Quote(database) + ".sys.sp_executesql " + SqlServerCatalog._Literal(sql));
	}


	/// <summary>Gets the statement that creates the user of the login in a database.</summary>
	/// <param name="mapping">User.</param>
	/// <returns>Returns the statement.</returns>
	private string _CreateUser(SqlServerUserMapping mapping)
	{
		return _In(mapping.Database, "CREATE USER " + SqlServerCatalog._Quote(mapping.User) + " FOR LOGIN " + SqlServerCatalog._Quote(Name) +
									 ((mapping.DefaultSchema is null) ? string.Empty : (" WITH DEFAULT_SCHEMA = " + SqlServerCatalog._Quote(mapping.DefaultSchema))));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a login, or only the lists for a new login.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="name">Name; NULL reads only the server roles, databases and languages for a new login.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such login.</returns>
	/// <remarks>The users are read from the databases that can be accessed; a database that fails is left out.</remarks>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerLoginDefinition?> LoadAsync(ICatalog catalog, string? name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		List<string> list(List<object?[]> rows) => rows.Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).ToList();

		List<string> roles = list(await c._QueryAsync(null, "SELECT name FROM sys.server_principals WHERE type = 'R' AND name <> 'public' ORDER BY name", cancellationToken).ConfigureAwait(false));
		List<string> databases = list(await c._QueryAsync(null, "SELECT name FROM sys.databases WHERE state = 0 AND HAS_DBACCESS(name) = 1 AND name <> 'tempdb' ORDER BY name",
														  cancellationToken).ConfigureAwait(false));
		List<string> languages = list(await c._QueryAsync(null, "SELECT name FROM sys.syslanguages ORDER BY name", cancellationToken).ConfigureAwait(false));
		if(name is null) { return new SqlServerLoginDefinition(string.Empty) { AvailableServerRoles = roles, Databases = databases, Languages = languages }; }

		string literal = SqlServerCatalog._Literal(name);
		object?[]? row = (await c._QueryAsync(null, "SELECT p.type, p.type_desc, p.is_disabled, p.default_database_name, p.default_language_name, l.is_policy_checked, " +
													"l.is_expiration_checked, CAST(LOGINPROPERTY(p.name, 'IsMustChange') AS int), CAST(LOGINPROPERTY(p.name, 'IsLocked') AS int), " +
													"p.principal_id FROM sys.server_principals p LEFT JOIN sys.sql_logins l ON l.principal_id = p.principal_id " +
													"WHERE p.type IN ('S', 'U', 'G', 'E', 'X', 'C', 'K') AND p.name = " + literal, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		string type = (SqlServerCatalog._String(row[0])?.Trim() ?? "S");
		_SqlServerSession session = await c._GetSessionAsync(cancellationToken).ConfigureAwait(false);
		SqlServerLoginDefinition rval = new(name, type switch { "S" => SQL, "U" or "G" => WINDOWS, _ => (SqlServerCatalog._String(row[1]) ?? type) })
		{
			IsEnabled = !SqlServerCatalog._Bool(row[2]),
			DefaultDatabase = SqlServerCatalog._String(row[3]),
			DefaultLanguage = SqlServerCatalog._String(row[4]),
			CheckPolicy = SqlServerCatalog._Bool(row[5]),
			CheckExpiration = SqlServerCatalog._Bool(row[6]),
			MustChange = (SqlServerCatalog._Long(row[7]) == 1),
			IsLocked = (SqlServerCatalog._Long(row[8]) == 1),
			IsCurrentLogin = string.Equals(name, session.Login, StringComparison.OrdinalIgnoreCase),
			AvailableServerRoles = roles,
			Databases = databases,
			Languages = languages
		};
		long id = (SqlServerCatalog._Long(row[9]) ?? 0);
		rval.ServerRoles = list(await c._QueryAsync(null, "SELECT r.name FROM sys.server_role_members x JOIN sys.server_principals r ON r.principal_id = x.role_principal_id " +
														  "WHERE x.member_principal_id = " + id + " ORDER BY r.name", cancellationToken).ConfigureAwait(false));
		foreach(string i in databases)
		{
			try
			{
				foreach(object?[] j in await c._QueryAsync(i, "SELECT u.name, u.default_schema_name FROM sys.database_principals u WHERE u.type IN ('S', 'U', 'G', 'E', 'X', 'C', 'K') " +
															  "AND u.sid = SUSER_SID(" + literal + ")", cancellationToken).ConfigureAwait(false))
				{
					rval.Mappings.Add(new SqlServerUserMapping(i, SqlServerCatalog._String(j[0])!, SqlServerCatalog._String(j[1])));
				}
			}
			catch(OperationCanceledException) { throw; }
			catch(Exception) {}
		}

		if(name.StartsWith("##", StringComparison.Ordinal) || name.StartsWith("NT SERVICE\\", StringComparison.OrdinalIgnoreCase) ||
		   name.StartsWith("NT AUTHORITY\\", StringComparison.OrdinalIgnoreCase))
		{
			rval.ReadOnlyReason = "sqlserver:login.readonly.system".LookUp("The login $name belongs to SQL Server.", ("name", name));
		}
		else if(rval.Type is not (SQL or WINDOWS))
		{
			rval.ReadOnlyReason = "sqlserver:login.readonly.type".LookUp("Logins of the type $type can only be viewed.", ("type", rval.Type));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerLoginDefinition Clone()
	{
		SqlServerLoginDefinition rval = (SqlServerLoginDefinition) MemberwiseClone();
		rval.ServerRoles = [.. ServerRoles];
		rval.Mappings = [.. Mappings];
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new login.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerLoginDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return SqlServerDefinitions._Error("login", "name", "The login needs a name of at most 128 characters."); }
		if(Type is not (SQL or WINDOWS)) { return SqlServerDefinitions._Error("login", "type", "The login needs the type SQL Server or Windows."); }
		if((original is not null) && (Type != original.Type)) { return SqlServerDefinitions._Error("login", "changetype", "The type of a login cannot be changed."); }

		if(Type == WINDOWS)
		{
			int n = Name.IndexOf('\\');
			if((n <= 0) || (n == (Name.Length - 1))) { return SqlServerDefinitions._Error("login", "windowsname", "Windows logins are named DOMAIN\\name."); }
		}
		else
		{
			if((original is null) && string.IsNullOrEmpty(Password)) { return SqlServerDefinitions._Error("login", "password", "The login needs a password."); }
			if(CheckExpiration && !CheckPolicy) { return SqlServerDefinitions._Error("login", "expiration", "The password can only expire if the password policy applies."); }
			if(MustChange && !(CheckPolicy && CheckExpiration))
			{
				return SqlServerDefinitions._Error("login", "mustchange", "A password that has to be changed needs the password policy and expiration.");
			}
			if((MustChange != (original?.MustChange ?? false)) && (Password is null))
			{
				return SqlServerDefinitions._Error("login", "mustchangepassword", "To change if the password has to be changed, enter a new password.");
			}
		}

		if((original?.IsCurrentLogin == true) && !IsEnabled) { return SqlServerDefinitions._Error("login", "disableself", "The login of the connection cannot be disabled."); }
		if(ServerRoles.FirstOrDefault(m => !AvailableServerRoles.Contains(m, StringComparer.OrdinalIgnoreCase)) is string role)
		{
			return SqlServerDefinitions._Error("login", "role", "There is no server role $name.", ("name", role));
		}

		HashSet<string> databases = new(StringComparer.OrdinalIgnoreCase);
		foreach(SqlServerUserMapping i in Mappings)
		{
			if(!databases.Add(i.Database)) { return SqlServerDefinitions._Error("login", "mapping.twice", "The login has more than one user in $name.", ("name", i.Database)); }
			if(!SqlServerDefinitions._IsValidName(i.User))
			{
				return SqlServerDefinitions._Error("login", "mapping.name", "The user in $name needs a name of at most 128 characters.", ("name", i.Database));
			}
		}
		foreach(SqlServerUserMapping i in (original?.Mappings ?? []).Where(m => m.User == "dbo"))
		{
			if(Mappings.FirstOrDefault(m => string.Equals(m.Database, i.Database, StringComparison.OrdinalIgnoreCase)) is not { User: "dbo" })
			{
				return SqlServerDefinitions._Error("login", "mapping.dbo", "The login owns $name: its user dbo cannot be changed.", ("name", i.Database));
			}
		}
		return null;
	}


	/// <summary>Gets the statements that create the login or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new login.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>A new password is part of the statement as text.</remarks>
	public IReadOnlyList<string> GetStatements(SqlServerLoginDefinition? original)
	{
		List<string> rval = [];
		string name = SqlServerCatalog._Quote(Name), password = ((Password is null) ? string.Empty : ("PASSWORD = " + SqlServerCatalog._Literal(Password) + (MustChange ? " MUST_CHANGE" : string.Empty)));
		string policy = ("CHECK_EXPIRATION = " + (CheckExpiration ? "ON" : "OFF") + ", CHECK_POLICY = " + (CheckPolicy ? "ON" : "OFF"));
		List<string> defaults = [];

		if(original is null)
		{
			if(DefaultDatabase is not null) { defaults.Add("DEFAULT_DATABASE = " + SqlServerCatalog._Quote(DefaultDatabase)); }
			if(DefaultLanguage is not null) { defaults.Add("DEFAULT_LANGUAGE = " + SqlServerCatalog._Quote(DefaultLanguage)); }
			if(Type == WINDOWS) { rval.Add("CREATE LOGIN " + name + " FROM WINDOWS" + ((defaults.Count == 0) ? string.Empty : (" WITH " + string.Join(", ", defaults)))); }
			else { rval.Add("CREATE LOGIN " + name + " WITH " + string.Join(", ", [password, .. defaults, policy])); }
			if(!IsEnabled) { rval.Add("ALTER LOGIN " + name + " DISABLE"); }
		}
		else
		{
			if(Name != original.Name) { rval.Add("ALTER LOGIN " + SqlServerCatalog._Quote(original.Name) + " WITH NAME = " + name); }
			if((Type == SQL) && ((CheckPolicy != original.CheckPolicy) || (CheckExpiration != original.CheckExpiration))) { rval.Add("ALTER LOGIN " + name + " WITH " + policy); }
			if((Type == SQL) && (Password is not null)) { rval.Add("ALTER LOGIN " + name + " WITH " + password + (original.IsLocked ? " UNLOCK" : string.Empty)); }
			if((DefaultDatabase is not null) && !string.Equals(DefaultDatabase, original.DefaultDatabase, StringComparison.OrdinalIgnoreCase))
			{
				defaults.Add("DEFAULT_DATABASE = " + SqlServerCatalog._Quote(DefaultDatabase));
			}
			if((DefaultLanguage is not null) && !string.Equals(DefaultLanguage, original.DefaultLanguage, StringComparison.OrdinalIgnoreCase))
			{
				defaults.Add("DEFAULT_LANGUAGE = " + SqlServerCatalog._Quote(DefaultLanguage));
			}
			if(defaults.Count > 0) { rval.Add("ALTER LOGIN " + name + " WITH " + string.Join(", ", defaults)); }
			if(IsEnabled != original.IsEnabled) { rval.Add("ALTER LOGIN " + name + (IsEnabled ? " ENABLE" : " DISABLE")); }
		}

		IReadOnlyList<string> roles = (original?.ServerRoles ?? []);
		foreach(string i in roles.Where(m => !ServerRoles.Contains(m, StringComparer.OrdinalIgnoreCase)))
		{
			rval.Add("ALTER SERVER ROLE " + SqlServerCatalog._Quote(i) + " DROP MEMBER " + name);
		}
		foreach(string i in ServerRoles.Where(m => !roles.Contains(m, StringComparer.OrdinalIgnoreCase)))
		{
			rval.Add("ALTER SERVER ROLE " + SqlServerCatalog._Quote(i) + " ADD MEMBER " + name);
		}

		IReadOnlyList<SqlServerUserMapping> mappings = (original?.Mappings ?? []);
		foreach(SqlServerUserMapping i in mappings)
		{
			SqlServerUserMapping? now = Mappings.FirstOrDefault(m => string.Equals(m.Database, i.Database, StringComparison.OrdinalIgnoreCase));
			if(now is null) { rval.Add(_In(i.Database, "DROP USER " + SqlServerCatalog._Quote(i.User))); continue; }

			List<string> changes = [];
			if(now.User != i.User) { changes.Add("NAME = " + SqlServerCatalog._Quote(now.User)); }
			if((now.DefaultSchema is not null) && !string.Equals(now.DefaultSchema, i.DefaultSchema, StringComparison.OrdinalIgnoreCase))
			{
				changes.Add("DEFAULT_SCHEMA = " + SqlServerCatalog._Quote(now.DefaultSchema));
			}
			if(changes.Count > 0) { rval.Add(_In(i.Database, "ALTER USER " + SqlServerCatalog._Quote(i.User) + " WITH " + string.Join(", ", changes))); }
		}
		foreach(SqlServerUserMapping i in Mappings.Where(m => !mappings.Any(n => string.Equals(n.Database, m.Database, StringComparison.OrdinalIgnoreCase))))
		{
			rval.Add(_CreateUser(i));
		}
		return rval;
	}
}
