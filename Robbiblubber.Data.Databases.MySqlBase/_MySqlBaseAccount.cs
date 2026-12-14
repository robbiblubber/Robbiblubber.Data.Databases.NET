namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;
using System.Globalization;



/// <summary>This class holds an account of the server as the accounts query reads it: a user or a role with its settings and
///          its role grants.</summary>
/// <remarks><para>MySQL keeps users and roles in <c>mysql.user</c>; a role is an account that has been granted to another
///          account (<c>mysql.role_edges</c>), or one that is locked, has an expired password and no password, as
///          <c>CREATE ROLE</c> creates it. MariaDB marks roles (<c>is_role</c>); they have no host. Its settings are in
///          <c>mysql.global_priv</c>.</para>
///          <para>Users who may not read the tables of the <c>mysql</c> database only see their own account.</para></remarks>
internal sealed class _MySqlBaseAccount
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="user">User name.</param>
	/// <param name="host">Host.</param>
	/// <param name="isRole">Determines if the account is a role.</param>
	internal _MySqlBaseAccount(string user, string host, bool isRole)
	{
		User = user;
		Host = host;
		IsRole = isRole;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of an account as it is written in SQL.</summary>
	/// <param name="user">User name.</param>
	/// <param name="host">Host; empty for a role of MariaDB.</param>
	/// <returns>Returns the account in backticks, for example <c>`app`@`%`</c>, or only the name for a role without host.</returns>
	internal static string _Quote(string user, string host)
	{
		if(host.Length == 0) { return MySqlBaseCatalog._Backtick(user); }
		return (MySqlBaseCatalog._Backtick(user) + "@" + MySqlBaseCatalog._Backtick(host));
	}


	/// <summary>Gets the name of an account as it is shown.</summary>
	/// <param name="user">User name.</param>
	/// <param name="host">Host; empty for a role of MariaDB.</param>
	/// <param name="isRole">Determines if the account is a role.</param>
	/// <returns>Returns <c>user@host</c>; roles without host or with the host <c>%</c> only show their name.</returns>
	internal static string _Display(string user, string host, bool isRole)
	{
		if((host.Length == 0) || (isRole && (host == "%"))) { return user; }
		return (user + "@" + host);
	}


	/// <summary>Splits an account that is written as <c>user@host</c>.</summary>
	/// <param name="account">Account, quoted or not, for example <c>app@localhost</c> or <c>`app`@`%`</c>.</param>
	/// <param name="defaultHost">Host for an account without host.</param>
	/// <returns>Returns the user and the host, unquoted.</returns>
	internal static (string User, string Host) _Split(string account, string defaultHost)
	{
		account = account.Trim();
		int at = _FindAt(account);
		if(at < 0) { return (_Unquote(account), defaultHost); }

		return (_Unquote(account[..at].Trim()), _Unquote(account[(at + 1)..].Trim()));
	}


	/// <summary>Reads the accounts of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the accounts, ordered by name and host.</returns>
	internal static async Task<IReadOnlyList<_MySqlBaseAccount>> _LoadAsync(MySqlBaseCatalog catalog, CancellationToken cancellationToken)
	{
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);
		List<object?[]> rows;
		List<object?[]> edges;
		List<object?[]> defaults;

		try
		{
			if(maria)
			{
				rows = await catalog._QueryAsync("SELECT u.User, u.Host, u.is_role = 'Y', COALESCE(JSON_VALUE(g.Priv, '$.account_locked'), 'false') IN ('true', '1'), " +
												 "u.password_expired = 'Y', u.plugin, JSON_VALUE(g.Priv, '$.password_lifetime'), " +
												 "FROM_UNIXTIME(NULLIF(JSON_VALUE(g.Priv, '$.password_last_changed'), 0)), u.ssl_type, u.ssl_cipher, " +
												 "u.x509_issuer, u.x509_subject, u.max_questions, u.max_updates, u.max_connections, u.max_user_connections, " +
												 "u.max_statement_time, NULL, u.authentication_string = '' " +
												 "FROM mysql.user u LEFT JOIN mysql.global_priv g ON g.User = u.User AND g.Host = u.Host ORDER BY u.User, u.Host",
												 cancellationToken).ConfigureAwait(false);
				edges = await catalog._QueryAsync("SELECT Role, '', User, Host, Admin_option = 'Y' FROM mysql.roles_mapping ORDER BY Role, User, Host", cancellationToken).ConfigureAwait(false);
				defaults = await catalog._QueryAsync("SELECT User, Host, default_role, '' FROM mysql.user WHERE default_role <> ''", cancellationToken).ConfigureAwait(false);
			}
			else
			{
				rows = await catalog._QueryAsync("SELECT u.User, u.Host, (u.account_locked = 'Y' AND u.password_expired = 'Y' AND u.authentication_string = '') OR " +
												 "EXISTS(SELECT 1 FROM mysql.role_edges e WHERE e.FROM_USER = u.User AND e.FROM_HOST = u.Host), " +
												 "u.account_locked = 'Y', u.password_expired = 'Y', u.plugin, u.password_lifetime, u.password_last_changed, " +
												 "u.ssl_type, u.ssl_cipher, u.x509_issuer, u.x509_subject, u.max_questions, u.max_updates, u.max_connections, " +
												 "u.max_user_connections, NULL, JSON_UNQUOTE(JSON_EXTRACT(u.User_attributes, '$.metadata.comment')), u.authentication_string = '' " +
												 "FROM mysql.user u ORDER BY u.User, u.Host", cancellationToken).ConfigureAwait(false);
				edges = await catalog._QueryAsync("SELECT FROM_USER, FROM_HOST, TO_USER, TO_HOST, WITH_ADMIN_OPTION = 'Y' FROM mysql.role_edges ORDER BY FROM_USER, FROM_HOST, TO_USER, TO_HOST",
												  cancellationToken).ConfigureAwait(false);
				defaults = await catalog._QueryAsync("SELECT USER, HOST, DEFAULT_ROLE_USER, DEFAULT_ROLE_HOST FROM mysql.default_roles ORDER BY DEFAULT_ROLE_USER, DEFAULT_ROLE_HOST",
													 cancellationToken).ConfigureAwait(false);
			}
		}
		catch(DbException)
		{
			object?[] row = (await catalog._QueryAsync("SELECT CURRENT_USER()", cancellationToken).ConfigureAwait(false))[0];
			(string user, string host) = _Split(MySqlBaseCatalog._String(row[0]) ?? string.Empty, "%");
			return [new _MySqlBaseAccount(user, host, false) { IsRestricted = true }];
		}

		Dictionary<(string, string), _MySqlBaseAccount> rval = [];
		foreach(object?[] i in rows)
		{
			string user = MySqlBaseCatalog._String(i[0]) ?? string.Empty;
			string host = MySqlBaseCatalog._String(i[1]) ?? string.Empty;
			string? lifetime = MySqlBaseCatalog._String(i[6]);

			rval[(user, host)] = new _MySqlBaseAccount(user, host, MySqlBaseCatalog._Bool(i[2]))
			{
				IsLocked = MySqlBaseCatalog._Bool(i[3]),
				IsPasswordExpired = MySqlBaseCatalog._Bool(i[4]),
				Plugin = _Empty(MySqlBaseCatalog._String(i[5])),
				PasswordLifetime = (((lifetime is null) || (maria && (lifetime == "-1"))) ? null : long.Parse(lifetime, CultureInfo.InvariantCulture)),
				PasswordLastChanged = _Empty(MySqlBaseCatalog._String((i[7] is DateTime d) ? d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : i[7])),
				SslType = (MySqlBaseCatalog._String(i[8]) ?? string.Empty).ToUpperInvariant(),
				SslCipher = (MySqlBaseCatalog._String(i[9]) ?? string.Empty),
				X509Issuer = (MySqlBaseCatalog._String(i[10]) ?? string.Empty),
				X509Subject = (MySqlBaseCatalog._String(i[11]) ?? string.Empty),
				MaxQueries = (MySqlBaseCatalog._Long(i[12]) ?? 0),
				MaxUpdates = (MySqlBaseCatalog._Long(i[13]) ?? 0),
				MaxConnections = (MySqlBaseCatalog._Long(i[14]) ?? 0),
				MaxUserConnections = (MySqlBaseCatalog._Long(i[15]) ?? 0),
				MaxStatementTime = ((i[16] is null) ? null : Convert.ToDecimal(i[16], CultureInfo.InvariantCulture)),
				Comment = _Empty(MySqlBaseCatalog._String(i[17])),
				HasPassword = (!MySqlBaseCatalog._Bool(i[18]))
			};
		}

		foreach(object?[] i in edges)
		{
			string roleUser = MySqlBaseCatalog._String(i[0]) ?? string.Empty;
			string roleHost = MySqlBaseCatalog._String(i[1]) ?? string.Empty;
			string user = MySqlBaseCatalog._String(i[2]) ?? string.Empty;
			string host = MySqlBaseCatalog._String(i[3]) ?? string.Empty;
			bool admin = MySqlBaseCatalog._Bool(i[4]);

			if(rval.TryGetValue((user, host), out _MySqlBaseAccount? member)) { member.Roles.Add(new(_Quote(roleUser, roleHost), admin)); }
			if(rval.TryGetValue((roleUser, roleHost), out _MySqlBaseAccount? role)) { role.Members.Add(new(_Quote(user, host), admin)); }
		}

		foreach(object?[] i in defaults)
		{
			string user = MySqlBaseCatalog._String(i[0]) ?? string.Empty;
			string host = MySqlBaseCatalog._String(i[1]) ?? string.Empty;
			if(rval.TryGetValue((user, host), out _MySqlBaseAccount? account))
			{
				account.DefaultRoles.Add(_Quote(MySqlBaseCatalog._String(i[2]) ?? string.Empty, MySqlBaseCatalog._String(i[3]) ?? string.Empty));
			}
		}
		return rval.Values.ToList();
	}


	/// <summary>Reads an account of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="user">User name.</param>
	/// <param name="host">Host.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the account, NULL if it does not exist.</returns>
	internal static async Task<_MySqlBaseAccount?> _LoadAsync(MySqlBaseCatalog catalog, string user, string host, CancellationToken cancellationToken)
	{
		return (await _LoadAsync(catalog, cancellationToken).ConfigureAwait(false)).FirstOrDefault(m => (m.User == user) && (m.Host == host));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the <c>@</c> between user and host.</summary>
	/// <param name="account">Account.</param>
	/// <returns>Returns the index, -1 if there is none.</returns>
	private static int _FindAt(string account)
	{
		char quote = '\0';
		for(int i = 0; i < account.Length; i++)
		{
			char c = account[i];
			if(quote != '\0')
			{
				if(c == quote) { quote = '\0'; }
			}
			else if(c is '`' or '\'' or '"') { quote = c; }
			else if(c == '@') { return i; }
		}
		return -1;
	}


	/// <summary>Removes the quotes of a name.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name without quotes.</returns>
	private static string _Unquote(string name)
	{
		if((name.Length >= 2) && (name[0] is '`' or '\'' or '"') && (name[^1] == name[0]))
		{
			string q = name[0].ToString();
			return name[1..^1].Replace(q + q, q);
		}
		return name;
	}


	/// <summary>Returns NULL for an empty text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, NULL if it is empty.</returns>
	private static string? _Empty(string? text)
	{
		return (string.IsNullOrEmpty(text) ? null : text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user name.</summary>
	internal string User
	{
		get;
	}


	/// <summary>Gets the host.</summary>
	internal string Host
	{
		get;
	}


	/// <summary>Gets if the account is a role.</summary>
	internal bool IsRole
	{
		get;
	}


	/// <summary>Gets if the settings could not be read, because the user may not read the tables of the <c>mysql</c> database.</summary>
	internal bool IsRestricted
	{
		get; init;
	}


	/// <summary>Gets if the account is locked.</summary>
	internal bool IsLocked
	{
		get; init;
	}


	/// <summary>Gets if the password has expired.</summary>
	internal bool IsPasswordExpired
	{
		get; init;
	}


	/// <summary>Gets if the account has a password.</summary>
	internal bool HasPassword
	{
		get; init;
	}


	/// <summary>Gets the authentication plug-in.</summary>
	internal string? Plugin
	{
		get; init;
	}


	/// <summary>Gets the lifetime of the password in days: NULL for the default of the server, 0 for never.</summary>
	internal long? PasswordLifetime
	{
		get; init;
	}


	/// <summary>Gets when the password has been changed.</summary>
	internal string? PasswordLastChanged
	{
		get; init;
	}


	/// <summary>Gets the SSL requirement: empty, <c>ANY</c>, <c>X509</c> or <c>SPECIFIED</c>.</summary>
	internal string SslType
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the required cipher.</summary>
	internal string SslCipher
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the required issuer of the certificate.</summary>
	internal string X509Issuer
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the required subject of the certificate.</summary>
	internal string X509Subject
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the maximum number of queries per hour, 0 for no limit.</summary>
	internal long MaxQueries
	{
		get; init;
	}


	/// <summary>Gets the maximum number of updates per hour, 0 for no limit.</summary>
	internal long MaxUpdates
	{
		get; init;
	}


	/// <summary>Gets the maximum number of connections per hour, 0 for no limit.</summary>
	internal long MaxConnections
	{
		get; init;
	}


	/// <summary>Gets the maximum number of connections at the same time, 0 for the default of the server.</summary>
	internal long MaxUserConnections
	{
		get; init;
	}


	/// <summary>Gets the maximum time of a statement in seconds (MariaDB), 0 for no limit; NULL for MySQL.</summary>
	internal decimal? MaxStatementTime
	{
		get; init;
	}


	/// <summary>Gets the comment (MySQL).</summary>
	internal string? Comment
	{
		get; init;
	}


	/// <summary>Gets the roles granted to the account.</summary>
	internal List<MySqlBaseRoleGrant> Roles
	{
		get;
	} = [];


	/// <summary>Gets the accounts that the role is granted to.</summary>
	internal List<MySqlBaseRoleGrant> Members
	{
		get;
	} = [];


	/// <summary>Gets the default roles of the account.</summary>
	internal List<string> DefaultRoles
	{
		get;
	} = [];


	/// <summary>Gets the name of the account as it is written in SQL.</summary>
	internal string QualifiedName
	{
		get { return _Quote(User, Host); }
	}
}
