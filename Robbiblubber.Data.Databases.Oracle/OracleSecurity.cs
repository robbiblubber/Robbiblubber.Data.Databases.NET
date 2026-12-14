namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class provides the names that the editors of users, roles, profiles, tablespaces and privileges offer, and
///          reads and writes sizes such as <c>100M</c>.</summary>
/// <remarks>The lists come from the <c>DBA_</c> views; reading them needs <c>SELECT_CATALOG_ROLE</c> or
///          <c>SELECT ANY DICTIONARY</c>. Without the right, the methods throw an <see cref="InvalidOperationException"/> that
///          names the missing role.</remarks>
public static class OracleSecurity
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Grantee that stands for all users.</summary>
	public const string PUBLIC = "PUBLIC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Units of sizes, the largest first.</summary>
	private static readonly (char Unit, long Factor)[] _Units = [('T', 1L << 40), ('G', 1L << 30), ('M', 1L << 20), ('K', 1L << 10)];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog of an Oracle connection.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the catalog.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	internal static OracleCatalog _Catalog(ICatalog catalog)
	{
		return ((catalog as OracleCatalog) ?? throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)));
	}


	/// <summary>Reads rows from a view that needs <c>SELECT_CATALOG_ROLE</c>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="view">Name of the view, for the message.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read the view.</exception>
	internal static async Task<List<object?[]>> _ReadDbaAsync(DbConnection connection, string view, string sql, CancellationToken cancellationToken,
															 params (string Name, object? Value)[] parameters)
	{
		try
		{
			return await OracleCatalog._ReadAsync(connection, sql, cancellationToken, parameters).ConfigureAwait(false);
		}
		catch(DbException ex) when (ex.Message.Contains("ORA-00942", StringComparison.Ordinal) || ex.Message.Contains("ORA-01031", StringComparison.Ordinal))
		{
			throw new InvalidOperationException("oracle:catalog.noright".LookUp("Reading $view requires the role SELECT_CATALOG_ROLE.", ("view", view)), ex);
		}
	}


	/// <summary>Reads the roles granted to a user or role.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="grantee">Grantee as the data dictionary stores it.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the roles, ordered by name.</returns>
	internal static async Task<List<OracleRoleGrant>> _LoadRolesAsync(DbConnection connection, string grantee, CancellationToken cancellationToken)
	{
		return (await _ReadDbaAsync(connection, "DBA_ROLE_PRIVS", "SELECT granted_role, admin_option, default_role FROM dba_role_privs WHERE grantee = :g ORDER BY granted_role",
									cancellationToken, ("g", grantee)).ConfigureAwait(false))
			   .Select(m => new OracleRoleGrant(OracleCatalog._String(m[0])!, OracleCatalog._Bool(m[1]), OracleCatalog._Bool(m[2]))).ToList();
	}


	/// <summary>Reads the system privileges granted to a user or role.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="grantee">Grantee as the data dictionary stores it.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges, ordered by name.</returns>
	internal static async Task<List<OraclePrivilegeGrant>> _LoadPrivilegesAsync(DbConnection connection, string grantee, CancellationToken cancellationToken)
	{
		return (await _ReadDbaAsync(connection, "DBA_SYS_PRIVS", "SELECT privilege, admin_option FROM dba_sys_privs WHERE grantee = :g ORDER BY privilege",
									cancellationToken, ("g", grantee)).ConfigureAwait(false))
			   .Select(m => new OraclePrivilegeGrant(OracleCatalog._String(m[0])!, OracleCatalog._Bool(m[1]))).ToList();
	}


	/// <summary>Gets the statements that grant and revoke roles and system privileges.</summary>
	/// <param name="grantee">Grantee as it is written in SQL.</param>
	/// <param name="roles">Roles the grantee shall have.</param>
	/// <param name="privileges">System privileges the grantee shall have.</param>
	/// <param name="originalRoles">Roles the grantee has.</param>
	/// <param name="originalPrivileges">System privileges the grantee has.</param>
	/// <returns>Returns the statements: revokes first, then grants. Removing the admin option revokes the grant and grants it
	///          again.</returns>
	internal static List<string> _GetGrantStatements(string grantee, IEnumerable<OracleRoleGrant> roles, IEnumerable<OraclePrivilegeGrant> privileges,
													 IEnumerable<OracleRoleGrant> originalRoles, IEnumerable<OraclePrivilegeGrant> originalPrivileges)
	{
		Dictionary<string, bool> target = new(StringComparer.Ordinal), current = new(StringComparer.Ordinal);
		foreach(OracleRoleGrant i in roles) { target[_OracleDefinitions._Quote(i.Role)] = i.AdminOption; }
		foreach(OraclePrivilegeGrant i in privileges) { target[i.Privilege.Trim().ToUpperInvariant()] = i.AdminOption; }
		foreach(OracleRoleGrant i in originalRoles) { current[_OracleDefinitions._Quote(i.Role)] = i.AdminOption; }
		foreach(OraclePrivilegeGrant i in originalPrivileges) { current[i.Privilege.Trim().ToUpperInvariant()] = i.AdminOption; }

		List<string> revoke = current.Where(m => (!target.TryGetValue(m.Key, out bool admin)) || (m.Value && (!admin))).Select(m => m.Key).ToList();
		List<string> grant = target.Where(m => (!m.Value) && ((!current.TryGetValue(m.Key, out bool admin)) || admin)).Select(m => m.Key).ToList();
		List<string> admins = target.Where(m => m.Value && ((!current.TryGetValue(m.Key, out bool admin)) || (!admin))).Select(m => m.Key).ToList();

		List<string> rval = [];
		if(revoke.Count > 0) { rval.Add("REVOKE " + string.Join(", ", revoke) + " FROM " + grantee); }
		if(grant.Count > 0) { rval.Add("GRANT " + string.Join(", ", grant) + " TO " + grantee); }
		if(admins.Count > 0) { rval.Add("GRANT " + string.Join(", ", admins) + " TO " + grantee + " WITH ADMIN OPTION"); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the names of the system privileges, for example <c>CREATE TABLE</c>.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges, ordered by name.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<IReadOnlyList<string>> GetSystemPrivilegesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await _Catalog(catalog)._QueryAsync("SELECT name FROM system_privilege_map ORDER BY name", cancellationToken).ConfigureAwait(false))
			   .Select(m => OracleCatalog._String(m[0])!).ToList();
	}


	/// <summary>Reads the names of the users.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the users, ordered by name.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<IReadOnlyList<string>> GetUserNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await _Catalog(catalog)._QueryAsync("SELECT username FROM all_users ORDER BY username", cancellationToken).ConfigureAwait(false))
			   .Select(m => OracleCatalog._String(m[0])!).ToList();
	}


	/// <summary>Reads the names of the roles.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the roles, ordered by name; without the right to read <c>DBA_ROLES</c>, the roles granted to the user.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<IReadOnlyList<string>> GetRoleNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = _Catalog(catalog);
		List<object?[]> rows = (await _OracleServerFolders._TryQueryAsync(c, "SELECT role FROM dba_roles ORDER BY role", cancellationToken).ConfigureAwait(false)) ??
							   await c._QueryAsync("SELECT granted_role FROM user_role_privs ORDER BY granted_role", cancellationToken).ConfigureAwait(false);
		return rows.Select(m => OracleCatalog._String(m[0])!).ToList();
	}


	/// <summary>Reads the names of the profiles.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the profiles, ordered by name; only <c>DEFAULT</c> without the right to read <c>DBA_PROFILES</c>.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<IReadOnlyList<string>> GetProfileNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		List<object?[]>? rows = await _OracleServerFolders._TryQueryAsync(_Catalog(catalog), "SELECT DISTINCT profile FROM dba_profiles ORDER BY profile", cancellationToken)
														  .ConfigureAwait(false);
		return ((rows is null) ? ["DEFAULT"] : rows.Select(m => OracleCatalog._String(m[0])!).ToList());
	}


	/// <summary>Reads the names of the tablespaces.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="temporary">Determines if the temporary tablespaces are read; otherwise the permanent ones.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tablespaces, ordered by name; without the right to read <c>DBA_TABLESPACES</c>, those the user may use.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<IReadOnlyList<string>> GetTablespaceNamesAsync(ICatalog catalog, bool temporary, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = _Catalog(catalog);
		string where = (temporary ? " WHERE contents = 'TEMPORARY'" : " WHERE contents = 'PERMANENT'") + " ORDER BY tablespace_name";
		List<object?[]> rows = (await _OracleServerFolders._TryQueryAsync(c, "SELECT tablespace_name FROM dba_tablespaces" + where, cancellationToken).ConfigureAwait(false)) ??
							   await c._QueryAsync("SELECT tablespace_name FROM user_tablespaces" + where, cancellationToken).ConfigureAwait(false);
		return rows.Select(m => OracleCatalog._String(m[0])!).ToList();
	}


	/// <summary>Writes a number of bytes as size, with the largest unit that fits exactly: <c>100M</c>, <c>2G</c>, <c>8192</c>.</summary>
	/// <param name="bytes">Number of bytes.</param>
	/// <returns>Returns the size as it is written in SQL.</returns>
	public static string FormatSize(long bytes)
	{
		if(bytes > 0)
		{
			foreach((char unit, long factor) in _Units)
			{
				if((bytes % factor) == 0) { return (bytes / factor).ToString(CultureInfo.InvariantCulture) + unit; }
			}
		}
		return bytes.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Reads a size such as <c>100M</c>, <c>2 G</c> or <c>8192</c>.</summary>
	/// <param name="text">Text: a whole number of bytes, optionally followed by K, M, G or T.</param>
	/// <returns>Returns the number of bytes, NULL if the text is no size.</returns>
	public static long? ParseSize(string? text)
	{
		text = text?.Trim().ToUpperInvariant();
		if(string.IsNullOrEmpty(text)) { return null; }

		long factor = 1;
		foreach((char unit, long f) in _Units)
		{
			if(text.EndsWith(unit))
			{
				factor = f;
				text = text[..^1].TrimEnd();
				break;
			}
		}
		if((!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long value)) || (value > (long.MaxValue / factor))) { return null; }
		return (value * factor);
	}
}
