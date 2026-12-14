namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes a permission of a principal on an object, for example <c>EXECUTE</c> on a procedure.</summary>
/// <param name="Principal">Name of the user or role.</param>
/// <param name="Permission">Permission, for example <c>EXECUTE</c>.</param>
/// <param name="State">State: <see cref="GRANT"/>, <see cref="GRANT_WITH_GRANT_OPTION"/> or <see cref="DENY"/>.</param>
public sealed record SqlServerPermission(string Principal, string Permission, string State)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>State of a granted permission.</summary>
	public const string GRANT = "GRANT";

	/// <summary>State of a permission that is granted with the right to grant it to others.</summary>
	public const string GRANT_WITH_GRANT_OPTION = "GRANT WITH GRANT OPTION";

	/// <summary>State of a denied permission.</summary>
	public const string DENY = "DENY";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the states.</summary>
	public static IReadOnlyList<string> States
	{
		get;
	} = [GRANT, GRANT_WITH_GRANT_OPTION, DENY];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the permissions of an object.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="qualifiedName">Qualified name of the object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the permissions, ordered by principal and permission.</returns>
	internal static async Task<List<SqlServerPermission>> _LoadAsync(SqlServerCatalog catalog, string? database, string qualifiedName, CancellationToken cancellationToken)
	{
		return (await catalog._QueryAsync(database, "SELECT USER_NAME(p.grantee_principal_id), p.permission_name, p.state FROM sys.database_permissions p " +
													"WHERE p.class = 1 AND p.minor_id = 0 AND p.major_id = OBJECT_ID(" + SqlServerCatalog._Literal(qualifiedName) + ") " +
													"ORDER BY 1, 2", cancellationToken).ConfigureAwait(false))
			   .Select(m => new SqlServerPermission(SqlServerCatalog._String(m[0]) ?? string.Empty, SqlServerCatalog._String(m[1]) ?? string.Empty,
													(SqlServerCatalog._String(m[2])?.Trim()) switch { "W" => GRANT_WITH_GRANT_OPTION, "D" => DENY, _ => GRANT }))
			   .Where(m => (m.Principal.Length > 0) && (m.Permission.Length > 0)).ToList();
	}


	/// <summary>Reads the users and roles that permissions can be granted to.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names, without <c>sys</c> and <c>INFORMATION_SCHEMA</c>.</returns>
	internal static async Task<List<string>> _LoadPrincipalsAsync(SqlServerCatalog catalog, string? database, CancellationToken cancellationToken)
	{
		return (await catalog._QueryAsync(database, "SELECT p.name FROM sys.database_principals p WHERE p.type IN ('S', 'U', 'G', 'R', 'A', 'E', 'X', 'C', 'K') " +
													"AND p.name NOT IN ('sys', 'INFORMATION_SCHEMA') ORDER BY p.name", cancellationToken).ConfigureAwait(false))
			   .Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).Distinct().ToList();
	}


	/// <summary>Gets the statements that change permissions on an object.</summary>
	/// <param name="qualifiedName">Qualified name of the object.</param>
	/// <param name="original">Permissions in the database; empty for a new object.</param>
	/// <param name="permissions">Permissions as they shall be.</param>
	/// <returns>Returns the statements: <c>REVOKE</c> for removed permissions, then <c>GRANT</c>, <c>DENY</c> and
	///          <c>REVOKE GRANT OPTION FOR</c> for new and changed ones.</returns>
	internal static List<string> _GetStatements(string qualifiedName, IReadOnlyList<SqlServerPermission> original, IReadOnlyList<SqlServerPermission> permissions)
	{
		return _GetStatementsOn("OBJECT::" + qualifiedName, original, permissions);
	}


	/// <summary>Gets the statements that change permissions on a securable.</summary>
	/// <param name="securable">Securable after <c>ON</c>, for example <c>SCHEMA::dbo</c>; NULL for the permissions on the database
	///                         or the server, which have no <c>ON</c>.</param>
	/// <param name="original">Permissions in the database.</param>
	/// <param name="permissions">Permissions as they shall be.</param>
	/// <returns>Returns the statements: <c>REVOKE</c> for removed permissions, then <c>GRANT</c>, <c>DENY</c> and
	///          <c>REVOKE GRANT OPTION FOR</c> for new and changed ones.</returns>
	internal static List<string> _GetStatementsOn(string? securable, IReadOnlyList<SqlServerPermission> original, IReadOnlyList<SqlServerPermission> permissions)
	{
		List<string> rval = [];
		string on = ((securable is null) ? " " : (" ON " + securable + " "));
		static string key(SqlServerPermission m) { return (m.Principal.ToUpperInvariant() + "\u0001" + m.Permission.Trim().ToUpperInvariant()); }

		Dictionary<string, SqlServerPermission> wanted = [];
		foreach(SqlServerPermission i in permissions) { wanted[key(i)] = i; }
		Dictionary<string, SqlServerPermission> existing = [];
		foreach(SqlServerPermission i in original) { existing[key(i)] = i; }

		foreach(SqlServerPermission i in original)
		{
			if(wanted.ContainsKey(key(i))) { continue; }
			rval.Add("REVOKE " + i.Permission + on + "FROM " + SqlServerCatalog._Quote(i.Principal) + ((i.State == GRANT_WITH_GRANT_OPTION) ? " CASCADE" : string.Empty));
		}
		foreach(SqlServerPermission i in permissions)
		{
			string permission = i.Permission.Trim().ToUpperInvariant(), to = SqlServerCatalog._Quote(i.Principal);
			SqlServerPermission? old = existing.GetValueOrDefault(key(i));
			if(old?.State == i.State) { continue; }

			if((old?.State == GRANT_WITH_GRANT_OPTION) && (i.State == GRANT)) { rval.Add("REVOKE GRANT OPTION FOR " + permission + on + "FROM " + to + " CASCADE"); }
			else if(i.State == DENY) { rval.Add("DENY " + permission + on + "TO " + to + ((old?.State == GRANT_WITH_GRANT_OPTION) ? " CASCADE" : string.Empty)); }
			else { rval.Add("GRANT " + permission + on + "TO " + to + ((i.State == GRANT_WITH_GRANT_OPTION) ? " WITH GRANT OPTION" : string.Empty)); }
		}
		return rval;
	}
}
