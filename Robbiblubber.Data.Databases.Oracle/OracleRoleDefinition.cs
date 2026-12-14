namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class describes an Oracle role, for the role editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new role. It holds the
///          authentication and the roles and system privileges granted to the role. Reading needs <c>SELECT_CATALOG_ROLE</c>;
///          creating needs <c>CREATE ROLE</c>, changing the admin option of the role or <c>ALTER ANY ROLE</c>.</para>
///          <para>Oracle grants a new role to its creator with the admin option. Roles cannot be renamed. Roles that Oracle
///          maintains and common roles of a pluggable database are read-only (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class OracleRoleDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	public OracleRoleDefinition(string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name as the data dictionary stores it; it can only be set for a new role.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets how the role is enabled: without password (<see cref="OracleAuthentication.NONE"/>), with a password,
	///          by a package, externally or globally.</summary>
	public OracleAuthentication Authentication
	{
		get; set;
	} = OracleAuthentication.NONE;


	/// <summary>Gets or sets a new password, NULL to keep the password.</summary>
	public string? Password
	{
		get; set;
	}


	/// <summary>Gets or sets the schema of the package that enables the role (<c>IDENTIFIED USING</c>), NULL for the schema of
	///          the session user.</summary>
	public string? PackageSchema
	{
		get; set;
	}


	/// <summary>Gets or sets the package that enables the role (<c>IDENTIFIED USING</c>), NULL for none.</summary>
	public string? Package
	{
		get; set;
	}


	/// <summary>Gets the granted roles; <see cref="OracleRoleGrant.IsDefault"/> does not apply.</summary>
	public List<OracleRoleGrant> Roles
	{
		get; private set;
	} = [];


	/// <summary>Gets the granted system privileges.</summary>
	public List<OraclePrivilegeGrant> Privileges
	{
		get; private set;
	} = [];


	/// <summary>Gets why the role cannot be changed with the editor, NULL if it can.</summary>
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

	/// <summary>Reads the definition of a role from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such role.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_ROLES</c>.</exception>
	public static async Task<OracleRoleDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = OracleSecurity._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(name);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? row = (await OracleSecurity._ReadDbaAsync(m, "DBA_ROLES", "SELECT r.authentication_type, r.oracle_maintained, r.common, a.schema, a.package FROM dba_roles r " +
																				 "LEFT JOIN dba_application_roles a ON a.role = r.role WHERE r.role = :n", n, ("n", name))
								  .ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return null; }

			OracleRoleDefinition rval = new(name)
			{
				Authentication = OracleCatalog._String(row[0]) switch { "PASSWORD" => OracleAuthentication.PASSWORD, "EXTERNAL" => OracleAuthentication.EXTERNAL,
																	   "GLOBAL" => OracleAuthentication.GLOBAL, "APPLICATION" => OracleAuthentication.PACKAGE,
																	   _ => OracleAuthentication.NONE },
				PackageSchema = OracleCatalog._String(row[3]),
				Package = OracleCatalog._String(row[4])
			};
			if(OracleCatalog._Bool(row[1])) { rval.ReadOnlyReason = "oracle:role.readonly.maintained".LookUp("Oracle maintains this role."); }
			else if(OracleCatalog._Bool(row[2])) { rval.ReadOnlyReason = "oracle:role.readonly.common".LookUp("This is a common role; change it in the root container."); }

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
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return _OracleDefinitions._Error("role", key, text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the authentication clause.</summary>
	/// <returns>Returns the clause, for example <c>NOT IDENTIFIED</c>.</returns>
	private string _Identified()
	{
		return Authentication switch
		{
			OracleAuthentication.PASSWORD => "IDENTIFIED BY \"" + Password + "\"",
			OracleAuthentication.PACKAGE => "IDENTIFIED USING " + (string.IsNullOrWhiteSpace(PackageSchema) ? _OracleDefinitions._Quote(Package!.Trim())
																											: _OracleDefinitions._Qualify(PackageSchema.Trim(), Package!.Trim())),
			OracleAuthentication.EXTERNAL => "IDENTIFIED EXTERNALLY",
			OracleAuthentication.GLOBAL => "IDENTIFIED GLOBALLY",
			_ => "NOT IDENTIFIED"
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleRoleDefinition Clone()
	{
		OracleRoleDefinition rval = (OracleRoleDefinition) MemberwiseClone();
		rval.Roles = Roles.Select(m => m.Clone()).ToList();
		rval.Privileges = Privileges.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new role.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleRoleDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _Error("name", "The role needs a name of at most 128 bytes, without double quotes."); }
		if((original is not null) && (Name != original.Name)) { return _Error("rename", "Oracle cannot rename roles."); }
		if((Authentication == OracleAuthentication.PASSWORD) && (Password is null) && ((original is null) || (original.Authentication != OracleAuthentication.PASSWORD)))
		{
			return _Error("password", "Enter a password.");
		}
		if((Password is not null) && ((Password.Length == 0) || Password.Contains('"'))) { return _Error("passwordchars", "The password cannot be empty or contain double quotes."); }
		if((Authentication == OracleAuthentication.PACKAGE) && (!_OracleDefinitions._IsValidName(Package?.Trim()))) { return _Error("package", "Enter the package that enables the role."); }
		if(Roles.Any(m => m.Role == Name)) { return _Error("self", "A role cannot be granted to itself."); }
		if(Roles.GroupBy(m => m.Role).Any(m => m.Count() > 1)) { return _Error("roles", "Each role can only be granted once."); }
		if(Privileges.GroupBy(m => m.Privilege.Trim().ToUpperInvariant()).Any(m => m.Count() > 1)) { return _Error("privileges", "Each privilege can only be granted once."); }
		return null;
	}


	/// <summary>Gets the statements that create the role or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new role.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(OracleRoleDefinition? original)
	{
		List<string> rval = [];

		if(original is null)
		{
			rval.Add("CREATE ROLE " + QuotedName + ((Authentication == OracleAuthentication.NONE) ? string.Empty : (" " + _Identified())));
			rval.AddRange(OracleSecurity._GetGrantStatements(QuotedName, Roles, Privileges, [], []));
			return rval;
		}

		bool package = ((Authentication == OracleAuthentication.PACKAGE) &&
						(((PackageSchema ?? string.Empty).Trim() != (original.PackageSchema ?? string.Empty)) || ((Package ?? string.Empty).Trim() != (original.Package ?? string.Empty))));
		if((Authentication != original.Authentication) || (Password is not null) || package)
		{
			if((Authentication != OracleAuthentication.PASSWORD) || (Password is not null)) { rval.Add("ALTER ROLE " + QuotedName + " " + _Identified()); }
		}
		rval.AddRange(OracleSecurity._GetGrantStatements(QuotedName, Roles, Privileges, original.Roles, original.Privileges));
		return rval;
	}
}
