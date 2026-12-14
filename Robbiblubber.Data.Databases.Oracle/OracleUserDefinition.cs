namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class describes an Oracle user, for the user editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new user. It holds the
///          authentication, the account status, the tablespaces, the profile, the quotas, the granted roles and the system
///          privileges. Reading needs <c>SELECT_CATALOG_ROLE</c>; creating and changing users needs <c>CREATE USER</c> and
///          <c>ALTER USER</c>, granting needs the admin option or <c>GRANT ANY ROLE</c> and <c>GRANT ANY PRIVILEGE</c>.</para>
///          <para>The password is never read; <see cref="Password"/> is a new password, NULL to keep it. It is sent as text
///          (<c>IDENTIFIED BY "…"</c>); Oracle does not write passwords to its logs. Oracle cannot rename users.</para>
///          <para>Users that Oracle maintains and common users of a pluggable database (<c>C##…</c>) are read-only
///          (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class OracleUserDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default tablespace of the database, NULL if unknown.</summary>
	private string? _DatabaseTablespace = null;

	/// <summary>Default temporary tablespace of the database, NULL if unknown.</summary>
	private string? _DatabaseTemporary = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	public OracleUserDefinition(string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name as the data dictionary stores it; it can only be set for a new user.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets how the user is authenticated; <see cref="OracleAuthentication.PACKAGE"/> is not valid for users.</summary>
	public OracleAuthentication Authentication
	{
		get; set;
	} = OracleAuthentication.PASSWORD;


	/// <summary>Gets or sets a new password, NULL to keep the password.</summary>
	public string? Password
	{
		get; set;
	}


	/// <summary>Gets or sets the external or global name: the distinguished name of a global user, the name of the operating
	///          system user of an external user (<c>AS '…'</c>); NULL for none.</summary>
	public string? ExternalName
	{
		get; set;
	}


	/// <summary>Gets or sets if the password has expired, so the user must change it at the next sign-in
	///          (<c>PASSWORD EXPIRE</c>); an expired password stays expired until a new one is set.</summary>
	public bool PasswordExpired
	{
		get; set;
	}


	/// <summary>Gets or sets if the account is locked (<c>ACCOUNT LOCK</c>).</summary>
	public bool Locked
	{
		get; set;
	}


	/// <summary>Gets the account status as Oracle reports it, for example <c>OPEN</c> or <c>EXPIRED(GRACE)</c>; NULL for a new user.</summary>
	public string? AccountStatus
	{
		get; private set;
	}


	/// <summary>Gets or sets the default tablespace, NULL for the default of the database.</summary>
	public string? DefaultTablespace
	{
		get; set;
	}


	/// <summary>Gets or sets the temporary tablespace, NULL for the default of the database.</summary>
	public string? TemporaryTablespace
	{
		get; set;
	}


	/// <summary>Gets or sets the profile.</summary>
	public string Profile
	{
		get; set;
	} = "DEFAULT";


	/// <summary>Gets the quotas.</summary>
	public List<OracleQuota> Quotas
	{
		get; private set;
	} = [];


	/// <summary>Gets the granted roles.</summary>
	public List<OracleRoleGrant> Roles
	{
		get; private set;
	} = [];


	/// <summary>Gets the granted system privileges.</summary>
	public List<OraclePrivilegeGrant> Privileges
	{
		get; private set;
	} = [];


	/// <summary>Gets why the user cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the name as it is written in SQL.</summary>
	public string QuotedName
	{
		get { return _OracleDefinitions._Quote(Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a user from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such user.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_USERS</c>.</exception>
	public static async Task<OracleUserDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = OracleSecurity._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(name);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? row = (await OracleSecurity._ReadDbaAsync(m, "DBA_USERS", "SELECT authentication_type, external_name, account_status, default_tablespace, temporary_tablespace, " +
																				 "profile, oracle_maintained, common, (SELECT property_value FROM database_properties " +
																				 "WHERE property_name = 'DEFAULT_PERMANENT_TABLESPACE'), (SELECT property_value FROM " +
																				 "database_properties WHERE property_name = 'DEFAULT_TEMP_TABLESPACE') FROM dba_users WHERE username = :n",
																 n, ("n", name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return null; }

			string status = (OracleCatalog._String(row[2]) ?? "OPEN");
			OracleUserDefinition rval = new(name)
			{
				Authentication = OracleCatalog._String(row[0]) switch { "EXTERNAL" => OracleAuthentication.EXTERNAL, "GLOBAL" => OracleAuthentication.GLOBAL,
																	   "NONE" => OracleAuthentication.NONE, _ => OracleAuthentication.PASSWORD },
				ExternalName = OracleCatalog._String(row[1]),
				AccountStatus = status,
				PasswordExpired = status.Contains("EXPIRED", StringComparison.Ordinal) && (!status.Contains("GRACE", StringComparison.Ordinal)),
				Locked = status.Contains("LOCKED", StringComparison.Ordinal),
				DefaultTablespace = ((OracleCatalog._String(row[3]) is string ts) && (ts != OracleCatalog._String(row[8])) ? ts : null),
				TemporaryTablespace = ((OracleCatalog._String(row[4]) is string tmp) && (tmp != OracleCatalog._String(row[9])) ? tmp : null),
				Profile = (OracleCatalog._String(row[5]) ?? "DEFAULT"),
				_DatabaseTablespace = OracleCatalog._String(row[8]),
				_DatabaseTemporary = OracleCatalog._String(row[9])
			};
			if(OracleCatalog._Bool(row[6])) { rval.ReadOnlyReason = "oracle:user.readonly.maintained".LookUp("Oracle maintains this user."); }
			else if(OracleCatalog._Bool(row[7])) { rval.ReadOnlyReason = "oracle:user.readonly.common".LookUp("This is a common user; change it in the root container."); }

			rval.Quotas = (await OracleSecurity._ReadDbaAsync(m, "DBA_TS_QUOTAS", "SELECT tablespace_name, max_bytes FROM dba_ts_quotas WHERE username = :n AND dropped = 'NO' " +
																				  "ORDER BY tablespace_name", n, ("n", name)).ConfigureAwait(false))
						  .Select(o => new OracleQuota(OracleCatalog._String(o[0])!, ((OracleCatalog._Long(o[1]) is long b) && (b >= 0)) ? b : null)).ToList();
			rval.Roles = await OracleSecurity._LoadRolesAsync(m, name, n).ConfigureAwait(false);
			rval.Privileges = await OracleSecurity._LoadPrivilegesAsync(m, name, n).ConfigureAwait(false);
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="variables">Variables of the text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, params (string Name, object? Value)[] variables)
	{
		return _OracleDefinitions._Error("user", key, text, variables);
	}


	/// <summary>Gets the clause of the default roles.</summary>
	/// <param name="roles">Granted roles.</param>
	/// <returns>Returns <c>ALL</c>, <c>NONE</c>, <c>ALL EXCEPT …</c> or the list of roles.</returns>
	private static string _DefaultRoles(IReadOnlyList<OracleRoleGrant> roles)
	{
		List<string> defaults = roles.Where(m => m.IsDefault).Select(m => _OracleDefinitions._Quote(m.Role)).ToList();
		List<string> others = roles.Where(m => !m.IsDefault).Select(m => _OracleDefinitions._Quote(m.Role)).ToList();
		if(others.Count == 0) { return "ALL"; }
		if(defaults.Count == 0) { return "NONE"; }
		return ((others.Count <= defaults.Count) ? ("ALL EXCEPT " + string.Join(", ", others)) : string.Join(", ", defaults));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the authentication clause.</summary>
	/// <returns>Returns the clause, for example <c>IDENTIFIED BY "…"</c>.</returns>
	private string _Identified()
	{
		string external = (string.IsNullOrWhiteSpace(ExternalName) ? string.Empty : (" AS " + OracleCatalog._Literal(ExternalName.Trim())));
		return Authentication switch
		{
			OracleAuthentication.NONE => "NO AUTHENTICATION",
			OracleAuthentication.EXTERNAL => "IDENTIFIED EXTERNALLY" + external,
			OracleAuthentication.GLOBAL => "IDENTIFIED GLOBALLY" + external,
			_ => "IDENTIFIED BY \"" + Password + "\""
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleUserDefinition Clone()
	{
		OracleUserDefinition rval = (OracleUserDefinition) MemberwiseClone();
		rval.Quotas = Quotas.Select(m => m.Clone()).ToList();
		rval.Roles = Roles.Select(m => m.Clone()).ToList();
		rval.Privileges = Privileges.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new user.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleUserDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _Error("name", "The user needs a name of at most 128 bytes, without double quotes."); }
		if((original is not null) && (Name != original.Name)) { return _Error("rename", "Oracle cannot rename users."); }
		if(Authentication == OracleAuthentication.PACKAGE) { return _Error("package", "Users cannot be authenticated by a package."); }
		if((Authentication == OracleAuthentication.PASSWORD) && (Password is null) && ((original is null) || (original.Authentication != OracleAuthentication.PASSWORD)))
		{
			return _Error("password", "Enter a password.");
		}
		if((Password is not null) && ((Password.Length == 0) || Password.Contains('"') || (System.Text.Encoding.UTF8.GetByteCount(Password) > 1024)))
		{
			return _Error("passwordchars", "The password cannot be empty or contain double quotes.");
		}
		if((Authentication == OracleAuthentication.GLOBAL) && string.IsNullOrWhiteSpace(ExternalName)) { return _Error("global", "A global user needs a distinguished name."); }
		if(string.IsNullOrWhiteSpace(Profile)) { return _Error("profile", "Select a profile."); }
		if(Quotas.GroupBy(m => m.Tablespace).Any(m => m.Count() > 1)) { return _Error("quotas", "Each tablespace can only have one quota."); }
		if(Quotas.Any(m => m.Bytes < 0)) { return _Error("quotasize", "A quota cannot be negative."); }
		if(Roles.GroupBy(m => m.Role).Any(m => m.Count() > 1)) { return _Error("roles", "Each role can only be granted once."); }
		if(Privileges.GroupBy(m => m.Privilege.Trim().ToUpperInvariant()).Any(m => m.Count() > 1)) { return _Error("privileges", "Each privilege can only be granted once."); }
		return null;
	}


	/// <summary>Gets the statements that create the user or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new user.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>Quotas that are removed are set to 0. The default roles are set after the roles have been granted.</remarks>
	public IReadOnlyList<string> GetStatements(OracleUserDefinition? original)
	{
		List<string> rval = [], options = [];

		if(original is null)
		{
			options.Add(_Identified());
			if(DefaultTablespace is string ts) { options.Add("DEFAULT TABLESPACE " + _OracleDefinitions._Quote(ts)); }
			if(TemporaryTablespace is string tmp) { options.Add("TEMPORARY TABLESPACE " + _OracleDefinitions._Quote(tmp)); }
			foreach(OracleQuota i in Quotas) { options.Add("QUOTA " + ((i.Bytes is long b) ? OracleSecurity.FormatSize(b) : "UNLIMITED") + " ON " + _OracleDefinitions._Quote(i.Tablespace)); }
			if(Profile != "DEFAULT") { options.Add("PROFILE " + _OracleDefinitions._Quote(Profile)); }
			if(PasswordExpired && (Authentication == OracleAuthentication.PASSWORD)) { options.Add("PASSWORD EXPIRE"); }
			if(Locked) { options.Add("ACCOUNT LOCK"); }
			rval.Add("CREATE USER " + QuotedName + string.Concat(options.Select(m => "\n    " + m)));
			rval.AddRange(OracleSecurity._GetGrantStatements(QuotedName, Roles, Privileges, [], []));
			if(Roles.Any(m => !m.IsDefault)) { rval.Add("ALTER USER " + QuotedName + " DEFAULT ROLE " + _DefaultRoles(Roles)); }
			return rval;
		}

		if((Authentication != original.Authentication) || (Password is not null) || ((ExternalName ?? string.Empty).Trim() != (original.ExternalName ?? string.Empty).Trim()))
		{
			if((Authentication != OracleAuthentication.PASSWORD) || (Password is not null)) { options.Add(_Identified()); }
		}
		if((DefaultTablespace != original.DefaultTablespace) && ((DefaultTablespace ?? original._DatabaseTablespace) is string permanent))
		{
			options.Add("DEFAULT TABLESPACE " + _OracleDefinitions._Quote(permanent));
		}
		if((TemporaryTablespace != original.TemporaryTablespace) && ((TemporaryTablespace ?? original._DatabaseTemporary) is string temporary))
		{
			options.Add("TEMPORARY TABLESPACE " + _OracleDefinitions._Quote(temporary));
		}
		foreach(OracleQuota i in Quotas)
		{
			if(original.Quotas.FirstOrDefault(m => m.Tablespace == i.Tablespace) is OracleQuota q && (q.Bytes == i.Bytes)) { continue; }
			options.Add("QUOTA " + ((i.Bytes is long b) ? OracleSecurity.FormatSize(b) : "UNLIMITED") + " ON " + _OracleDefinitions._Quote(i.Tablespace));
		}
		foreach(OracleQuota i in original.Quotas.Where(m => !Quotas.Any(n => n.Tablespace == m.Tablespace))) { options.Add("QUOTA 0 ON " + _OracleDefinitions._Quote(i.Tablespace)); }
		if(Profile != original.Profile) { options.Add("PROFILE " + _OracleDefinitions._Quote(Profile)); }
		if(PasswordExpired && (!original.PasswordExpired) && (Authentication == OracleAuthentication.PASSWORD)) { options.Add("PASSWORD EXPIRE"); }
		if(Locked != original.Locked) { options.Add(Locked ? "ACCOUNT LOCK" : "ACCOUNT UNLOCK"); }
		if(options.Count > 0) { rval.Add("ALTER USER " + QuotedName + string.Concat(options.Select(m => "\n    " + m))); }

		rval.AddRange(OracleSecurity._GetGrantStatements(QuotedName, Roles, Privileges, original.Roles, original.Privileges));
		bool rolesChanged = ((Roles.Count != original.Roles.Count) || Roles.Any(m => original.Roles.FirstOrDefault(n => n.Role == m.Role)?.IsDefault != m.IsDefault));
		if((Roles.Count > 0) && rolesChanged && (Roles.Any(m => !m.IsDefault) || original.Roles.Any(m => !m.IsDefault)))
		{
			rval.Add("ALTER USER " + QuotedName + " DEFAULT ROLE " + _DefaultRoles(Roles));
		}
		return rval;
	}
}
