namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class holds the privileges of the accounts on an object of a server of the MySQL family and creates the GRANT and
///          REVOKE statements that change them.</summary>
/// <remarks><para>Privileges belong to the server (global privileges, <c>ON *.*</c>), databases (<c>ON `db`.*</c>), tables, views
///          and sequences (<c>ON `db`.`t`</c>), columns (<c>SELECT (`c`) ON `db`.`t`</c>) and routines
///          (<c>ON FUNCTION `db`.`f`</c>, <c>ON PROCEDURE `db`.`p`</c>). Each account has one grant option per object, which lets it
///          grant all of its privileges on the object; columns have none.</para>
///          <para>The privileges are read from <c>information_schema</c> (<c>USER_PRIVILEGES</c>, <c>SCHEMA_PRIVILEGES</c>,
///          <c>TABLE_PRIVILEGES</c>, <c>COLUMN_PRIVILEGES</c>) and, for routines, from <c>mysql.procs_priv</c>; users without access
///          to the privileges of others only see their own (<see cref="IsRestricted"/> for routines). The global privileges are those
///          of <c>SHOW PRIVILEGES</c>, so the dynamic privileges of MySQL and the privileges of MariaDB are included.</para>
///          <para>Grants on a database whose name has been escaped, for example <c>`sales\_db`.*</c>, belong to the database as
///          well; they keep their name (<see cref="MySqlBaseGrant.Database"/>). The system accounts (<c>mysql.sys</c>,
///          <c>mysql.session</c>, <c>mysql.infoschema</c>, <c>mariadb.sys</c>) are left out.</para></remarks>
public sealed class MySqlBasePrivileges
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object type of the global privileges.</summary>
	public const string SERVER = "SERVER";

	/// <summary>Object type of the privileges on a database.</summary>
	public const string DATABASE = "DATABASE";

	/// <summary>Object type of the privileges on a table, view or sequence.</summary>
	public const string TABLE = "TABLE";

	/// <summary>Object type of the privileges on a column.</summary>
	public const string COLUMN = "COLUMN";

	/// <summary>Object type of the privileges on a function.</summary>
	public const string FUNCTION = "FUNCTION";

	/// <summary>Object type of the privileges on a procedure.</summary>
	public const string PROCEDURE = "PROCEDURE";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Privileges on tables.</summary>
	private static readonly string[] _Table = ["SELECT", "INSERT", "UPDATE", "DELETE", "CREATE", "DROP", "REFERENCES", "INDEX", "ALTER", "CREATE VIEW", "SHOW VIEW", "TRIGGER"];

	/// <summary>Privileges on databases.</summary>
	private static readonly string[] _Database = ["SELECT", "INSERT", "UPDATE", "DELETE", "CREATE", "DROP", "REFERENCES", "INDEX", "ALTER", "CREATE TEMPORARY TABLES",
												  "LOCK TABLES", "EXECUTE", "CREATE VIEW", "SHOW VIEW", "CREATE ROUTINE", "ALTER ROUTINE", "EVENT", "TRIGGER"];

	/// <summary>Privileges on columns.</summary>
	private static readonly string[] _Column = ["SELECT", "INSERT", "UPDATE", "REFERENCES"];

	/// <summary>Privileges on routines.</summary>
	private static readonly string[] _Routine = ["EXECUTE", "ALTER ROUTINE"];

	/// <summary>Privileges of SHOW PRIVILEGES that are not granted as global privileges.</summary>
	private static readonly string[] _NotGlobal = ["USAGE", "GRANT OPTION", "PROXY"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="objectType">Object type: <see cref="SERVER"/>, <see cref="DATABASE"/>, <see cref="TABLE"/>,
	///                          <see cref="COLUMN"/>, <see cref="FUNCTION"/> or <see cref="PROCEDURE"/>.</param>
	/// <param name="database">Database, NULL for the server.</param>
	/// <param name="name">Name of the table or routine, NULL for the server and a database.</param>
	/// <param name="column">Name of the column for column privileges, NULL otherwise.</param>
	/// <param name="available">Privileges of the object type.</param>
	private MySqlBasePrivileges(string objectType, string? database, string? name, string? column, IReadOnlyList<string> available)
	{
		ObjectType = objectType;
		Database = database;
		Name = name;
		Column = column;
		Available = available;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the privileges on tables.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the privileges; MariaDB also has <c>DELETE HISTORY</c>.</returns>
	internal static IReadOnlyList<string> _GetTablePrivileges(MySqlBaseCatalog catalog)
	{
		return ((catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) ? [.. _Table, "DELETE HISTORY"] : _Table);
	}


	/// <summary>Gets the privileges on routines.</summary>
	/// <returns>Returns the privileges.</returns>
	internal static IReadOnlyList<string> _GetRoutinePrivileges()
	{
		return _Routine;
	}


	/// <summary>Gets if an account is a system account.</summary>
	/// <param name="user">User name.</param>
	/// <returns>Returns TRUE for <c>mysql.sys</c>, <c>mysql.session</c>, <c>mysql.infoschema</c> and <c>mariadb.sys</c>.</returns>
	internal static bool _IsSystemAccount(string user)
	{
		return (user.StartsWith("mysql.", StringComparison.Ordinal) || (user == "mariadb.sys"));
	}


	/// <summary>Gets an account from the grantee of <c>information_schema</c>.</summary>
	/// <param name="grantee">Grantee, for example <c>'app'@'%'</c>.</param>
	/// <returns>Returns the user and the host, NULL if the grantee cannot be read.</returns>
	internal static (string User, string Host)? _ParseGrantee(string? grantee)
	{
		if(grantee is null) { return null; }

		int n = grantee.LastIndexOf("'@'", StringComparison.Ordinal);
		if((n < 1) || (!grantee.StartsWith('\'')) || (!grantee.EndsWith('\''))) { return null; }
		return (grantee[1..n].Replace("''", "'"), grantee[(n + 3)..^1].Replace("''", "'"));
	}


	/// <summary>Escapes the wildcards of a name of a database, as GRANT stores it for <c>`sales\_db`.*</c>.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name with a backslash before <c>_</c>, <c>%</c> and backslashes.</returns>
	internal static string _EscapeWildcards(string name)
	{
		return name.Replace("\\", "\\\\").Replace("_", "\\_").Replace("%", "\\%");
	}


	/// <summary>Gets the global privileges of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges of <c>SHOW PRIVILEGES</c> in upper case without <c>USAGE</c>, <c>GRANT OPTION</c> and
	///          <c>PROXY</c>: first the static privileges in the order of the server, then the dynamic privileges (MySQL) by
	///          name.</returns>
	internal static async Task<IReadOnlyList<string>> _GetGlobalPrivilegesAsync(MySqlBaseCatalog catalog, CancellationToken cancellationToken)
	{
		List<string> rval = [], dynamic = [];
		foreach(object?[] i in await catalog._QueryAsync("SHOW PRIVILEGES", cancellationToken).ConfigureAwait(false))
		{
			string? name = MySqlBaseCatalog._String(i[0]);
			if(string.IsNullOrWhiteSpace(name)) { continue; }

			string upper = name.Trim().ToUpperInvariant();
			if(_NotGlobal.Contains(upper) || rval.Contains(upper) || dynamic.Contains(upper)) { continue; }
			if(name.Any(char.IsLower)) { rval.Add(upper); } else { dynamic.Add(upper); }
		}
		dynamic.Sort(StringComparer.Ordinal);
		return [.. rval, .. dynamic];
	}


	/// <summary>Reads the grants of the routines of a database from <c>mysql.procs_priv</c>.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name of the routine, NULL for all routines.</param>
	/// <param name="type">Type of the routine (<c>FUNCTION</c>, <c>PROCEDURE</c>), NULL for both.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows: type, name, user, host and the privileges as they are stored (<c>Execute,Grant</c>); NULL if
	///          the table cannot be read.</returns>
	internal static async Task<List<(string Type, string Name, string User, string Host, string Privileges)>?> _ReadRoutineGrantsAsync(MySqlBaseCatalog catalog, string database, string? name,
																																  string? type, CancellationToken cancellationToken)
	{
		List<object?[]> rows;
		try
		{
			rows = await catalog._QueryAsync("SELECT Routine_type, Routine_name, User, Host, Proc_priv FROM mysql.procs_priv WHERE Db = @d" +
											 ((name is null) ? string.Empty : " AND LOWER(Routine_name) = LOWER(@n)") + ((type is null) ? string.Empty : " AND Routine_type = @t") +
											 " ORDER BY User, Host", cancellationToken, ("d", database), ("n", name), ("t", type)).ConfigureAwait(false);
		}
		catch(DbException) { return null; }

		return rows.Select(m => ((MySqlBaseCatalog._String(m[0]) ?? string.Empty).ToUpperInvariant(), MySqlBaseCatalog._String(m[1]) ?? string.Empty, MySqlBaseCatalog._String(m[2]) ?? string.Empty,
								 MySqlBaseCatalog._String(m[3]) ?? string.Empty, MySqlBaseCatalog._String(m[4]) ?? string.Empty)).ToList();
	}


	/// <summary>Adds the privileges of a routine as <c>mysql.procs_priv</c> stores them to a grant.</summary>
	/// <param name="grant">Grant.</param>
	/// <param name="privileges">Privileges, for example <c>Execute,Alter Routine,Grant</c>.</param>
	internal static void _AddRoutinePrivileges(MySqlBaseGrant grant, string privileges)
	{
		foreach(string i in privileges.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if(i.Equals("Grant", StringComparison.OrdinalIgnoreCase)) { grant.GrantOption = true; } else { grant.Privileges.Add(i.ToUpperInvariant()); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type, database, name and column of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the target, NULL if the item has no privileges.</returns>
	private static (string ObjectType, string? Database, string? Name, string? Column)? _GetTarget(ICatalogItem item)
	{
		if(item is MySqlBaseServerItem) { return (SERVER, null, null, null); }
		if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return null; }

		return item switch
		{
			MySqlBaseDatabaseItem d => (DATABASE, d.Name, null, null),
			MySqlBaseColumnItem c => (c.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM) ? null : (COLUMN, c.Table.Database, c.Table.Name, c.Name)),
			MySqlBaseTableItem t => (TABLE, t.Database, t.Name, null),
			MySqlBaseObjectItem o when (o.Kind == CatalogKind.Sequence) => (TABLE, o.Database, o.Name, null),
			MySqlBaseObjectItem o when (o.Kind == CatalogKind.Function) => (FUNCTION, o.Database, o.Name, null),
			MySqlBaseObjectItem o when (o.Kind == CatalogKind.Procedure) => (PROCEDURE, o.Database, o.Name, null),
			_ => null
		};
	}


	/// <summary>Gets or creates the grant of an account.</summary>
	/// <param name="grants">Grants by account and stored database name.</param>
	/// <param name="rval">Privileges.</param>
	/// <param name="user">User name.</param>
	/// <param name="host">Host.</param>
	/// <param name="database">Stored database name if it differs from the name of the database, NULL otherwise.</param>
	/// <returns>Returns the grant, NULL for system accounts.</returns>
	private static MySqlBaseGrant? _GetGrant(Dictionary<(string, string?), MySqlBaseGrant> grants, MySqlBasePrivileges rval, string user, string host, string? database = null)
	{
		if(_IsSystemAccount(user)) { return null; }

		string account = _MySqlBaseAccount._Quote(user, host);
		if(!grants.TryGetValue((account, database), out MySqlBaseGrant? grant))
		{
			grants[(account, database)] = grant = new MySqlBaseGrant(account, database);
			rval.Grants.Add(grant);
		}
		return grant;
	}


	/// <summary>Adds a privilege of <c>information_schema</c> to a grant.</summary>
	/// <param name="grant">Grant, NULL to skip.</param>
	/// <param name="privilege">Privilege type.</param>
	/// <param name="grantable">IS_GRANTABLE.</param>
	/// <param name="available">Privileges of the object type; privileges that are not listed are added.</param>
	private static void _Add(MySqlBaseGrant? grant, string? privilege, string? grantable, List<string> available)
	{
		if((grant is null) || string.IsNullOrWhiteSpace(privilege)) { return; }

		privilege = privilege.Trim().ToUpperInvariant();
		if(grantable == "YES") { grant.GrantOption = true; }
		if(privilege == "USAGE") { return; }

		grant.Privileges.Add(privilege);
		if(!available.Contains(privilege, StringComparer.OrdinalIgnoreCase)) { available.Add(privilege); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an item has privileges.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for the server, user databases, their tables, views, sequences, columns, functions and procedures.</returns>
	public static bool HasPrivileges(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return ((item.Catalog is MySqlBaseCatalog) && (_GetTarget(item) is not null));
	}


	/// <summary>Reads the privileges of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges, NULL if the item has none.</returns>
	public static async Task<MySqlBasePrivileges?> LoadAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		if((item.Catalog is not MySqlBaseCatalog catalog) || (_GetTarget(item) is not { } target)) { return null; }

		return await LoadAsync(catalog, target.ObjectType, target.Database, target.Name, target.Column, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Reads the privileges of an object.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="objectType">Object type: <see cref="SERVER"/>, <see cref="DATABASE"/>, <see cref="TABLE"/>,
	///                          <see cref="COLUMN"/>, <see cref="FUNCTION"/> or <see cref="PROCEDURE"/>.</param>
	/// <param name="database">Database, NULL for the server.</param>
	/// <param name="name">Name of the table or routine, NULL for the server and a database.</param>
	/// <param name="column">Name of the column for column privileges, NULL otherwise.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges; the owner of the privileges are the accounts.</returns>
	/// <exception cref="ArgumentException">Thrown when the object type is unknown or a name is missing.</exception>
	public static async Task<MySqlBasePrivileges> LoadAsync(MySqlBaseCatalog catalog, string objectType, string? database, string? name, string? column, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(objectType);
		if((objectType != SERVER) && (database is null)) { throw new ArgumentException("The privileges of the type " + objectType + " need a database.", nameof(database)); }
		if((objectType is TABLE or COLUMN or FUNCTION or PROCEDURE) && (name is null)) { throw new ArgumentException("The privileges of the type " + objectType + " need a name.", nameof(name)); }
		if((objectType == COLUMN) && (column is null)) { throw new ArgumentException("Column privileges need a column.", nameof(column)); }

		List<string> available = objectType switch
		{
			SERVER => [.. await _GetGlobalPrivilegesAsync(catalog, cancellationToken).ConfigureAwait(false)],
			DATABASE => ((catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) ? [.. _Database, "DELETE HISTORY"] : [.. _Database]),
			TABLE => [.. _GetTablePrivileges(catalog)],
			COLUMN => [.. _Column],
			FUNCTION or PROCEDURE => [.. _Routine],
			_ => throw new ArgumentException("There are no privileges of the type " + objectType + ".", nameof(objectType))
		};

		MySqlBasePrivileges rval = new(objectType, database, ((objectType is SERVER or DATABASE) ? null : name), column, available);
		Dictionary<(string, string?), MySqlBaseGrant> grants = [];

		if(objectType is FUNCTION or PROCEDURE)
		{
			List<(string Type, string Name, string User, string Host, string Privileges)>? rows = await _ReadRoutineGrantsAsync(catalog, database!, name, objectType, cancellationToken).ConfigureAwait(false);
			if(rows is null) { rval.IsRestricted = true; }
			foreach((string Type, string Name, string User, string Host, string Privileges) i in (rows ?? []))
			{
				if(_GetGrant(grants, rval, i.User, i.Host) is MySqlBaseGrant g) { _AddRoutinePrivileges(g, i.Privileges); }
			}
		}
		else
		{
			string sql;
			(string Name, object? Value)[] parameters;
			switch(objectType)
			{
				case SERVER:
					sql = "SELECT GRANTEE, PRIVILEGE_TYPE, IS_GRANTABLE, NULL FROM information_schema.USER_PRIVILEGES";
					parameters = [];
					break;
				case DATABASE:
					sql = "SELECT GRANTEE, PRIVILEGE_TYPE, IS_GRANTABLE, TABLE_SCHEMA FROM information_schema.SCHEMA_PRIVILEGES WHERE TABLE_SCHEMA IN (@d, @e)";
					parameters = [("d", database), ("e", _EscapeWildcards(database!))];
					break;
				case TABLE:
					sql = "SELECT GRANTEE, PRIVILEGE_TYPE, IS_GRANTABLE, NULL FROM information_schema.TABLE_PRIVILEGES WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @n";
					parameters = [("d", database), ("n", name)];
					break;
				default:
					sql = "SELECT GRANTEE, PRIVILEGE_TYPE, IS_GRANTABLE, NULL FROM information_schema.COLUMN_PRIVILEGES WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @n AND LOWER(COLUMN_NAME) = LOWER(@c)";
					parameters = [("d", database), ("n", name), ("c", column)];
					break;
			}
			foreach(object?[] i in await catalog._QueryAsync(sql + " ORDER BY GRANTEE", cancellationToken, parameters).ConfigureAwait(false))
			{
				if(_ParseGrantee(MySqlBaseCatalog._String(i[0])) is not { } account) { continue; }

				string? stored = MySqlBaseCatalog._String(i[3]);
				_Add(_GetGrant(grants, rval, account.User, account.Host, ((stored is null) || (stored == database)) ? null : stored), MySqlBaseCatalog._String(i[1]),
					 MySqlBaseCatalog._String(i[2]), available);
			}
		}

		if(objectType == COLUMN) { foreach(MySqlBaseGrant i in rval.Grants) { i.GrantOption = false; } }
		rval.Grants.RemoveAll(m => (m.Privileges.Count == 0) && (!m.GrantOption));
		rval.Grants.Sort((a, b) => string.CompareOrdinal(a.Account, b.Account));
		return rval;
	}


	/// <summary>Gets the name of an object for the title of a window.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the name: <c>table.column</c> for columns, otherwise the name of the item.</returns>
	public static string GetDisplayName(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return ((item is MySqlBaseColumnItem c) ? (c.Table.DisplayName + "." + c.DisplayName) : item.DisplayName);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets privileges in the order of <see cref="Available"/>.</summary>
	/// <param name="privileges">Privileges.</param>
	/// <returns>Returns the privileges separated by commas, with the column in parentheses for column privileges.</returns>
	private string _List(IEnumerable<string> privileges)
	{
		HashSet<string> set = new(privileges, StringComparer.OrdinalIgnoreCase);
		string suffix = ((Column is null) ? string.Empty : (" (" + MySqlBaseCatalog._Backtick(Column) + ")"));
		return string.Join(", ", Available.Where(set.Contains).Concat(set.Where(m => !Available.Contains(m, StringComparer.OrdinalIgnoreCase))).Select(m => m + suffix));
	}


	/// <summary>Gets the target of GRANT and REVOKE.</summary>
	/// <param name="grant">Grant.</param>
	/// <returns>Returns the text after ON, for example <c>`sales`.*</c> or <c>PROCEDURE `sales`.`close`</c>.</returns>
	private string _GetOn(MySqlBaseGrant grant)
	{
		return ObjectType switch
		{
			SERVER => "*.*",
			DATABASE => (MySqlBaseCatalog._Backtick(grant.Database ?? Database!) + ".*"),
			FUNCTION or PROCEDURE => (ObjectType + " " + MySqlBaseCatalog._Backtick(Database!) + "." + MySqlBaseCatalog._Backtick(Name!)),
			_ => (MySqlBaseCatalog._Backtick(Database!) + "." + MySqlBaseCatalog._Backtick(Name!))
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type: <see cref="SERVER"/>, <see cref="DATABASE"/>, <see cref="TABLE"/>, <see cref="COLUMN"/>,
	///          <see cref="FUNCTION"/> or <see cref="PROCEDURE"/>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the database, NULL for the server.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the name of the table or routine, NULL for the server and databases.</summary>
	public string? Name
	{
		get;
	}


	/// <summary>Gets the name of the column of column privileges, NULL otherwise.</summary>
	public string? Column
	{
		get;
	}


	/// <summary>Gets the privileges of the object type, in upper case.</summary>
	public IReadOnlyList<string> Available
	{
		get;
	}


	/// <summary>Gets if the object type has a grant option; columns have none.</summary>
	public bool HasGrantOption
	{
		get { return (ObjectType != COLUMN); }
	}


	/// <summary>Gets if the privileges could not be read completely, because the current user may not read
	///          <c>mysql.procs_priv</c>.</summary>
	public bool IsRestricted
	{
		get; private set;
	}


	/// <summary>Gets the grants, one per account.</summary>
	public List<MySqlBaseGrant> Grants
	{
		get; private set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBasePrivileges Clone()
	{
		MySqlBasePrivileges rval = (MySqlBasePrivileges) MemberwiseClone();
		rval.Grants = Grants.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Checks the grants.</summary>
	/// <returns>Returns the first error, NULL if the grants are valid.</returns>
	public string? GetError()
	{
		if(Grants.Any(m => m.Account.Trim().Length == 0)) { return "mysqlbase:privileges.error.account".LookUp("Every row of the privileges needs an account."); }
		if(Grants.GroupBy(m => (m.Account, m.Database)).FirstOrDefault(m => m.Count() > 1) is { } twice)
		{
			return "mysqlbase:privileges.error.duplicate".LookUp("The privileges of $name are listed more than once.", ("name", MySqlBaseAccountDefinition.GetDisplayName(twice.Key.Account)));
		}
		return null;
	}


	/// <summary>Gets the GRANT and REVOKE statements that change the privileges.</summary>
	/// <param name="original">Privileges in the database.</param>
	/// <returns>Returns the statements: first the REVOKE statements, then the GRANT statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the grants are not valid.</exception>
	public IReadOnlyList<string> GetStatements(MySqlBasePrivileges original)
	{
		ArgumentNullException.ThrowIfNull(original);
		if(GetError() is string error) { throw new InvalidOperationException(error); }

		List<string> revoke = [], grant = [];
		foreach((string, string?) key in original.Grants.Select(m => (m.Account, m.Database)).Union(Grants.Select(m => (m.Account, m.Database))))
		{
			MySqlBaseGrant? o = original.Grants.FirstOrDefault(m => (m.Account, m.Database) == key), n = Grants.FirstOrDefault(m => (m.Account, m.Database) == key);
			MySqlBaseGrant target = (n ?? o)!;
			string on = (" ON " + _GetOn(target)), account = target.Account;

			HashSet<string> op = new(o?.Privileges ?? [], StringComparer.OrdinalIgnoreCase), np = new(n?.Privileges ?? [], StringComparer.OrdinalIgnoreCase);
			bool og = (HasGrantOption && (o?.GrantOption ?? false)), ng = (HasGrantOption && (n?.GrantOption ?? false));

			string removed = _List(op.Except(np, StringComparer.OrdinalIgnoreCase));
			if(removed.Length > 0) { revoke.Add("REVOKE " + removed + on + " FROM " + account); }
			if(og && (!ng)) { revoke.Add("REVOKE GRANT OPTION" + on + " FROM " + account); }

			string added = _List(np.Except(op, StringComparer.OrdinalIgnoreCase));
			if(added.Length > 0) { grant.Add("GRANT " + added + on + " TO " + account + ((ng && (!og)) ? " WITH GRANT OPTION" : string.Empty)); }
			else if(ng && (!og)) { grant.Add("GRANT USAGE" + on + " TO " + account + " WITH GRANT OPTION"); }
		}
		return [.. revoke, .. grant];
	}
}
