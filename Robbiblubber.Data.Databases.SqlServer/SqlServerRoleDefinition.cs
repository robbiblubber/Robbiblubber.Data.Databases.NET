namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes a role of a SQL Server database or a server role, for the role editor: its name, its owner and
///          its members.</summary>
/// <remarks><para>A new role is created with <c>CREATE ROLE</c> or <c>CREATE SERVER ROLE</c>; changes are written with
///          <c>ALTER [SERVER] ROLE … WITH NAME</c>, <c>ALTER AUTHORIZATION</c> and <c>ALTER [SERVER] ROLE … ADD / DROP
///          MEMBER</c>.</para>
///          <para>Of fixed roles, such as <c>db_datareader</c> or <c>sysadmin</c>, only the members can be changed; <c>public</c>
///          can only be viewed, since every principal is a member of it. Fixed roles cannot be members of other roles.</para></remarks>
public sealed class SqlServerRoleDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection or a server role.</param>
	/// <param name="name">Name.</param>
	/// <param name="isServerRole">Determines if the role is a server role.</param>
	public SqlServerRoleDefinition(string? database, string name, bool isServerRole = false)
	{
		Database = (isServerRole ? null : database);
		Name = name;
		IsServerRole = isServerRole;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection or a server role.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets if the role is a server role.</summary>
	public bool IsServerRole
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the owner: a user or role of the database, or a login or server role; NULL for the principal that
	///          creates the role.</summary>
	public string? Owner
	{
		get; set;
	}


	/// <summary>Gets if the role is a fixed role of SQL Server, such as <c>db_owner</c> or <c>sysadmin</c>, or <c>public</c>.</summary>
	public bool IsFixed
	{
		get; private set;
	}


	/// <summary>Gets or sets the members.</summary>
	public List<string> Members
	{
		get; set;
	} = [];


	/// <summary>Gets the principals that can be members, sorted by name: users and roles of the database, or logins and server
	///          roles; without fixed roles and the role itself.</summary>
	public IReadOnlyList<string> AvailableMembers
	{
		get; private set;
	} = [];


	/// <summary>Gets the principals that can own the role, sorted by name.</summary>
	public IReadOnlyList<string> Owners
	{
		get; private set;
	} = [];


	/// <summary>Gets why the role cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the keyword of the statements: <c>ROLE</c> or <c>SERVER ROLE</c>.</summary>
	private string _Keyword
	{
		get { return (IsServerRole ? "SERVER ROLE" : "ROLE"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a role, or only the lists for a new role.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection; not used for server roles.</param>
	/// <param name="name">Name; NULL reads only the principals for a new role.</param>
	/// <param name="isServerRole">Determines if the role is a server role.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such role.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerRoleDefinition?> LoadAsync(ICatalog catalog, string? database, string? name, bool isServerRole, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		if(isServerRole) { database = null; }
		List<string> list(List<object?[]> rows) => rows.Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).ToList();

		List<string> members, owners;
		if(isServerRole)
		{
			members = list(await c._QueryAsync(null, "SELECT name FROM sys.server_principals WHERE ((type IN ('S', 'U', 'G', 'E', 'X', 'C', 'K') AND name NOT LIKE '##%') " +
													 "OR (type = 'R' AND is_fixed_role = 0 AND name <> 'public')) ORDER BY name", cancellationToken).ConfigureAwait(false));
			owners = members;
		}
		else
		{
			members = list(await c._QueryAsync(database, "SELECT name FROM sys.database_principals WHERE type IN ('S', 'U', 'G', 'E', 'X', 'C', 'K', 'R') AND is_fixed_role = 0 " +
														 "AND name NOT IN ('dbo', 'sys', 'INFORMATION_SCHEMA', 'public') ORDER BY name", cancellationToken).ConfigureAwait(false));
			owners = list(await c._QueryAsync(database, "SELECT name FROM sys.database_principals WHERE type IN ('S', 'U', 'G', 'E', 'X', 'C', 'K', 'R', 'A') " +
														"AND name NOT IN ('guest', 'sys', 'INFORMATION_SCHEMA', 'public') ORDER BY name", cancellationToken).ConfigureAwait(false));
		}
		if(name is null) { return new SqlServerRoleDefinition(database, string.Empty, isServerRole) { AvailableMembers = members, Owners = owners }; }

		string principals = (isServerRole ? "sys.server_principals" : "sys.database_principals"), owner = (isServerRole ? "SUSER_NAME" : "USER_NAME");
		object?[]? row = (await c._QueryAsync(database, "SELECT p.principal_id, p.is_fixed_role, " + owner + "(p.owning_principal_id) FROM " + principals + " p " +
														"WHERE p.type = 'R' AND p.name = " + SqlServerCatalog._Literal(name), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		long id = (SqlServerCatalog._Long(row[0]) ?? 0);
		bool isPublic = (name == "public");
		SqlServerRoleDefinition rval = new(database, name, isServerRole)
		{
			Owner = SqlServerCatalog._String(row[2]),
			IsFixed = (SqlServerCatalog._Bool(row[1]) || isPublic),
			AvailableMembers = members.Where(m => !string.Equals(m, name, StringComparison.OrdinalIgnoreCase)).ToList(),
			Owners = owners
		};
		rval.Members = list(await c._QueryAsync(database, "SELECT m.name FROM " + (isServerRole ? "sys.server_role_members" : "sys.database_role_members") + " x JOIN " + principals + " m " +
														  "ON m.principal_id = x.member_principal_id WHERE x.role_principal_id = " + id + " ORDER BY m.name", cancellationToken).ConfigureAwait(false));
		if(isPublic) { rval.ReadOnlyReason = "sqlserver:role.readonly.public".LookUp("Every user and role is a member of public."); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerRoleDefinition Clone()
	{
		SqlServerRoleDefinition rval = (SqlServerRoleDefinition) MemberwiseClone();
		rval.Members = [.. Members];
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new role.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerRoleDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return SqlServerDefinitions._Error("role", "name", "The role needs a name of at most 128 characters."); }
		if(original?.IsFixed == true)
		{
			if(Name != original.Name) { return SqlServerDefinitions._Error("role", "fixedname", "Fixed roles cannot be renamed."); }
			if(!string.Equals(Owner, original.Owner, StringComparison.OrdinalIgnoreCase)) { return SqlServerDefinitions._Error("role", "fixedowner", "The owner of fixed roles cannot be changed."); }
		}
		if((original is not null) && (Owner is null)) { return SqlServerDefinitions._Error("role", "owner", "The role needs an owner."); }
		if((Owner is not null) && !string.Equals(Owner, original?.Owner, StringComparison.OrdinalIgnoreCase) && !Owners.Contains(Owner, StringComparer.OrdinalIgnoreCase))
		{
			return SqlServerDefinitions._Error("role", "noowner", "$name cannot own the role.", ("name", Owner));
		}

		HashSet<string> members = new(StringComparer.OrdinalIgnoreCase);
		foreach(string i in Members)
		{
			if(!members.Add(i)) { return SqlServerDefinitions._Error("role", "twice", "$name is a member more than once.", ("name", i)); }
			if(string.Equals(i, Name, StringComparison.OrdinalIgnoreCase)) { return SqlServerDefinitions._Error("role", "self", "A role cannot be a member of itself."); }
			if(!(original?.Members ?? []).Contains(i, StringComparer.OrdinalIgnoreCase) && !AvailableMembers.Contains(i, StringComparer.OrdinalIgnoreCase))
			{
				return SqlServerDefinitions._Error("role", "member", "$name cannot be a member of the role.", ("name", i));
			}
		}
		return null;
	}


	/// <summary>Gets the statements that create the role or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new role.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. For a role of another database
	///          than the database of the connection, the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(SqlServerRoleDefinition? original)
	{
		List<string> rval = [];
		string name = SqlServerCatalog._Quote(Name);
		if(original is null)
		{
			rval.Add("CREATE " + _Keyword + " " + name + ((Owner is null) ? string.Empty : (" AUTHORIZATION " + SqlServerCatalog._Quote(Owner))));
		}
		else
		{
			if(Name != original.Name) { rval.Add("ALTER " + _Keyword + " " + SqlServerCatalog._Quote(original.Name) + " WITH NAME = " + name); }
			if((Owner is not null) && !string.Equals(Owner, original.Owner, StringComparison.OrdinalIgnoreCase))
			{
				rval.Add("ALTER AUTHORIZATION ON " + _Keyword + "::" + name + " TO " + SqlServerCatalog._Quote(Owner));
			}
		}

		IReadOnlyList<string> members = (original?.Members ?? []);
		foreach(string i in members.Where(m => !Members.Contains(m, StringComparer.OrdinalIgnoreCase)))
		{
			rval.Add("ALTER " + _Keyword + " " + name + " DROP MEMBER " + SqlServerCatalog._Quote(i));
		}
		foreach(string i in Members.Where(m => !members.Contains(m, StringComparer.OrdinalIgnoreCase)))
		{
			rval.Add("ALTER " + _Keyword + " " + name + " ADD MEMBER " + SqlServerCatalog._Quote(i));
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
