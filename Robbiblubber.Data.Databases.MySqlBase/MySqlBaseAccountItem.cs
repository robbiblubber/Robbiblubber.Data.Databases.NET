namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class represents an account of a server of the MySQL family in the catalog: a user in the folder "Users" or a
///          role in the folder "Roles", next to the server.</summary>
/// <remarks><para>The name is <c>user@host</c>; roles without host (MariaDB) or with the host <c>%</c> are shown with their
///          name only. The accounts of the server (<c>mysql.sys</c>, <c>mysql.session</c>, <c>mysql.infoschema</c>,
///          <c>mariadb.sys</c>) are system items.</para>
///          <para>The definition is <c>SHOW CREATE USER</c> (<c>CREATE ROLE</c> for roles) and <c>SHOW GRANTS</c>, without the
///          password. Accounts are dropped; before, the objects that have the account as definer are listed. Users are renamed
///          with <c>RENAME USER</c>; roles cannot be renamed while they are granted (MySQL) or at all (MariaDB), so they have no
///          rename.</para></remarks>
public sealed class MySqlBaseAccountItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of the accounts of the server.</summary>
	private static readonly HashSet<string> _SystemAccounts = new(["mysql.sys", "mysql.session", "mysql.infoschema", "mariadb.sys"], StringComparer.Ordinal);

	/// <summary>Password hash in <c>IDENTIFIED WITH plugin AS hash</c> (MySQL).</summary>
	private static readonly Regex _MySqlHash = new(@"(IDENTIFIED WITH (?:'[^']*'|\S+)) AS (?:0x[0-9A-Fa-f]+|'(?:[^'\\]|\\.|'')*')", RegexOptions.CultureInvariant);

	/// <summary>Password hash in <c>IDENTIFIED BY PASSWORD hash</c> (MariaDB).</summary>
	private static readonly Regex _MariaDbHash = new(@" IDENTIFIED BY PASSWORD '(?:[^'\\]|\\.|'')*'", RegexOptions.CultureInvariant);

	/// <summary>Authentication string in <c>IDENTIFIED VIA plugin USING text</c> (MariaDB).</summary>
	private static readonly Regex _MariaDbUsing = new(@"(IDENTIFIED VIA \S+) USING '(?:[^'\\]|\\.|'')*'", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Account.</summary>
	private readonly _MySqlBaseAccount _Account;

	/// <summary>Determines if the account is the current user.</summary>
	private readonly bool _Current;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="account">Account.</param>
	/// <param name="current">Determines if the account is the current user.</param>
	internal MySqlBaseAccountItem(MySqlBaseCatalog catalog, ICatalogItem parent, _MySqlBaseAccount account, bool current):
								  base(catalog, parent, _MySqlBaseAccount._Display(account.User, account.Host, account.IsRole), (account.IsRole ? CatalogKind.Role : CatalogKind.User), false,
									   (_SystemAccounts.Contains(account.User) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE))
	{
		_Account = account;
		_Current = current;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the users or the roles of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="roles">Determines if the roles are loaded, otherwise the users.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the accounts, the system accounts last.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadAsync(MySqlBaseCatalog catalog, CatalogFolder folder, bool roles, CancellationToken cancellationToken)
	{
		IReadOnlyList<_MySqlBaseAccount> accounts = await _MySqlBaseAccount._LoadAsync(catalog, cancellationToken).ConfigureAwait(false);
		string current = (MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT CURRENT_USER()", cancellationToken).ConfigureAwait(false))[0][0]) ?? string.Empty);
		(string user, string host) = _MySqlBaseAccount._Split(current, "%");

		return accounts.Where(m => m.IsRole == roles).OrderBy(m => _SystemAccounts.Contains(m.User))
					   .Select(m => (ICatalogItem) new MySqlBaseAccountItem(catalog, folder, m, (m.User == user) && (m.Host == host))).ToList();
	}


	/// <summary>Removes the password from a statement of <c>SHOW CREATE USER</c> or <c>SHOW GRANTS</c>.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement without password hash.</returns>
	internal static string _RemovePassword(string sql)
	{
		sql = _MySqlHash.Replace(sql, "$1");
		sql = _MariaDbHash.Replace(sql, string.Empty);
		return _MariaDbUsing.Replace(sql, "$1");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the notice before the account is dropped: the objects that have the account as definer.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if the account is the definer of no object.</returns>
	private async Task<string?> _GetDropNoticeAsync(CancellationToken cancellationToken)
	{
		string definer = (User + "@" + Host);
		List<object?[]> rows = await ((MySqlBaseCatalog) Catalog)._QueryAsync("SELECT ROUTINE_TYPE, ROUTINE_SCHEMA, ROUTINE_NAME FROM information_schema.ROUTINES WHERE DEFINER = @d " +
																			 "UNION ALL SELECT 'VIEW', TABLE_SCHEMA, TABLE_NAME FROM information_schema.VIEWS WHERE DEFINER = @d " +
																			 "UNION ALL SELECT 'TRIGGER', TRIGGER_SCHEMA, TRIGGER_NAME FROM information_schema.TRIGGERS WHERE DEFINER = @d " +
																			 "UNION ALL SELECT 'EVENT', EVENT_SCHEMA, EVENT_NAME FROM information_schema.EVENTS WHERE DEFINER = @d " +
																			 "ORDER BY 2, 1, 3", cancellationToken, ("d", definer)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		StringBuilder rval = new("mysqlbase:notice.definer".LookUp("The account is the definer of these objects; when it has been dropped, they fail when they run, because they run with the privileges of their definer:"));
		rval.Append('\n');
		foreach(object?[] i in rows.Take(25))
		{
			rval.Append("\n• ").Append(MySqlBaseCatalog._String(i[0])?.ToLowerInvariant()).Append(' ')
				.Append(MySqlBaseCatalog._String(i[1])).Append('.').Append(MySqlBaseCatalog._String(i[2]));
		}
		if(rows.Count > 25) { rval.Append("\n… ").Append("mysqlbase:notice.more".LookUp("and $n more", ("n", (rows.Count - 25).ToString(CultureInfo.InvariantCulture)))); }
		return rval.ToString();
	}


	/// <summary>Gets the text of a limit.</summary>
	/// <param name="value">Value, 0 for no limit.</param>
	/// <returns>Returns the value, NULL for no limit.</returns>
	private static long? _Limit(long value)
	{
		return ((value == 0) ? null : value);
	}


	/// <summary>Creates a property.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Text.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the property.</returns>
	private static CatalogProperty _Property(string key, string text, object? value)
	{
		return new CatalogProperty(key, ("mysqlbase:property." + key).LookUp(text), value);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the account.</summary>
	internal _MySqlBaseAccount _Data
	{
		get { return _Account; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user name, the name of the role for roles.</summary>
	public string User
	{
		get { return _Account.User; }
	}


	/// <summary>Gets the host; empty for roles of MariaDB.</summary>
	public string Host
	{
		get { return _Account.Host; }
	}


	/// <summary>Gets if the account is a role.</summary>
	public bool IsRole
	{
		get { return _Account.IsRole; }
	}


	/// <summary>Gets if the account is the current user.</summary>
	public bool IsCurrentUser
	{
		get { return _Current; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of the account for the account editor.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the account no longer exists.</returns>
	public Task<MySqlBaseAccountDefinition?> GetAccountDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return MySqlBaseAccountDefinition.LoadAsync((MySqlBaseCatalog) Catalog, User, Host, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return _Account.QualifiedName; }
	}


	/// <inheritdoc/>
	/// <remarks>Without the password, which is only shown as hash by the server.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) Catalog;
		StringBuilder rval = new();

		if(IsRole) { rval.Append("CREATE ROLE ").Append(QualifiedName).Append(";\n"); }
		else
		{
			List<object?[]> create = await catalog._QueryAsync("SHOW CREATE USER " + QualifiedName, cancellationToken).ConfigureAwait(false);
			if(create.Count == 0) { return null; }
			rval.Append(_RemovePassword(MySqlBaseCatalog._String(create[0][0]) ?? string.Empty)).Append(";\n");
		}

		foreach(object?[] i in await catalog._QueryAsync("SHOW GRANTS FOR " + QualifiedName, cancellationToken).ConfigureAwait(false))
		{
			rval.Append(_RemovePassword(MySqlBaseCatalog._String(i[0]) ?? string.Empty)).Append(";\n");
		}
		return rval.ToString();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		_MySqlBaseAccount a = _Account;
		List<CatalogProperty> rval = [_Property("user", "User", a.User)];
		if(a.Host.Length > 0) { rval.Add(_Property("host", "Host", a.Host)); }
		rval.Add(_Property("currentuser", "Current user", _Current));
		if(a.IsRestricted) { return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval); }

		if(!a.IsRole)
		{
			string lifetime = a.PasswordLifetime switch
			{
				null => "mysqlbase:account.lifetime.default".LookUp("Default of the server"),
				0 => "mysqlbase:account.lifetime.never".LookUp("Never"),
				long n => "mysqlbase:account.lifetime.days".LookUp("$n days", ("n", n.ToString(CultureInfo.InvariantCulture)))
			};

			rval.AddRange([_Property("plugin", "Authentication", a.Plugin),
						   _Property("haspassword", "Has a password", a.HasPassword),
						   _Property("locked", "Locked", a.IsLocked),
						   _Property("passwordexpired", "Password expired", a.IsPasswordExpired),
						   _Property("passwordlifetime", "Password expires", lifetime),
						   _Property("passwordchanged", "Password changed", a.PasswordLastChanged),
						   _Property("ssl", "Requires", a.SslType switch { "ANY" => "SSL", "X509" => "X509", "SPECIFIED" => "mysqlbase:account.ssl.specified".LookUp("Certificate or cipher"), _ => null }),
						   _Property("maxqueries", "Queries per hour", _Limit(a.MaxQueries)),
						   _Property("maxupdates", "Updates per hour", _Limit(a.MaxUpdates)),
						   _Property("maxconnections", "Connections per hour", _Limit(a.MaxConnections)),
						   _Property("maxuserconnections", "Simultaneous connections", _Limit(a.MaxUserConnections))]);
			if(a.MaxStatementTime is decimal t) { rval.Add(_Property("maxstatementtime", "Maximum statement time", ((t == 0) ? null : t))); }
		}

		rval.Add(_Property("memberof", "Member of", (a.Roles.Count == 0) ? null : string.Join(", ", a.Roles)));
		if(a.IsRole) { rval.Add(_Property("members", "Members", (a.Members.Count == 0) ? null : string.Join(", ", a.Members))); }
		else { rval.Add(_Property("defaultroles", "Default roles", (a.DefaultRoles.Count == 0) ? null : string.Join(", ", a.DefaultRoles))); }
		if(((MySqlBaseCatalog) Catalog).Features.Flavor == MySqlBaseFlavor.MYSQL) { rval.Add(_Property("comment", "Comment", a.Comment)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}


	/// <inheritdoc/>
	/// <remarks>Accounts are dropped (<c>DROP USER</c>, <c>DROP ROLE</c>); system accounts have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => (IsRole ? "DROP ROLE " : "DROP USER ") + m.QualifiedName, (m, n) => _GetDropNoticeAsync(n))];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Users can be renamed, roles and system accounts cannot.</remarks>
	public bool CanRename
	{
		get { return ((!IsRole) && (!Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (!_Account.IsRestricted)); }
	}


	/// <inheritdoc/>
	/// <remarks>The name is <c>user@host</c>; without host, the host stays the same.</remarks>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }

		(string user, string host) = _MySqlBaseAccount._Split(name, Host);
		if((user == User) && (host == Host)) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }

		return ValueTask.FromResult<IReadOnlyList<string>>(["RENAME USER " + QualifiedName + " TO " + _MySqlBaseAccount._Quote(user, host)]);
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _MySqlBaseActions._RenameAsync(this, name, cancellationToken);
	}
}
