namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of an account of a server of the MySQL family, a user or a role, for the account
///          editor and creates the statements that create or change it.</summary>
/// <remarks><para>A new password is sent as hash where the plug-in allows it: <c>mysql_native_password</c> and, on MySQL,
///          <c>caching_sha2_password</c>. Other plug-ins get the password as text (<c>IDENTIFIED WITH … BY</c>,
///          <c>IDENTIFIED VIA … USING PASSWORD(…)</c>); the servers do not write it to their logs. Plug-ins without password,
///          such as <c>auth_socket</c> and <c>unix_socket</c>, get none.</para>
///          <para>Roles have no password, limits or SSL requirements. MySQL roles have a host (<c>%</c> by default); MariaDB roles
///          do not. Users can be renamed (<c>RENAME USER</c>), roles cannot.</para>
///          <para>Roles are granted with <c>GRANT role TO account</c>, optionally <c>WITH ADMIN OPTION</c>. MySQL can activate
///          several default roles at login, MariaDB one.</para></remarks>
public sealed class MySqlBaseAccountDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>SSL is not required.</summary>
	public const string SSL_NONE = "";

	/// <summary>SSL is required (<c>REQUIRE SSL</c>).</summary>
	public const string SSL_ANY = "ANY";

	/// <summary>A valid client certificate is required (<c>REQUIRE X509</c>).</summary>
	public const string SSL_X509 = "X509";

	/// <summary>A certificate with issuer or subject, or a cipher, is required (<c>REQUIRE ISSUER … AND SUBJECT … AND CIPHER …</c>).</summary>
	public const string SSL_SPECIFIED = "SPECIFIED";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Plug-ins without password.</summary>
	private static readonly HashSet<string> _NoPassword = new(["auth_socket", "unix_socket", "gssapi", "named_pipe", "pam", "authentication_windows",
															   "authentication_kerberos", "authentication_ldap_sasl", "authentication_oci", "authentication_webauthn"],
															  StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="user">User name, the name of the role for roles.</param>
	/// <param name="host">Host; ignored for roles of MariaDB.</param>
	/// <param name="isRole">Determines if the account is a role.</param>
	public MySqlBaseAccountDefinition(MySqlBaseCatalog catalog, string user, string host, bool isRole)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(user);
		ArgumentNullException.ThrowIfNull(host);

		_Catalog = catalog;
		User = user;
		Host = ((isRole && IsMariaDb) ? string.Empty : host);
		IsRole = isRole;
		Plugin = (isRole ? null : (IsMariaDb ? "mysql_native_password" : "caching_sha2_password"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an account.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="user">User name.</param>
	/// <param name="host">Host; empty for roles of MariaDB.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the account does not exist.</returns>
	public static async Task<MySqlBaseAccountDefinition?> LoadAsync(MySqlBaseCatalog catalog, string user, string host, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_MySqlBaseAccount? a = await _MySqlBaseAccount._LoadAsync(catalog, user, host, cancellationToken).ConfigureAwait(false);
		if(a is null) { return null; }

		MySqlBaseAccountDefinition rval = new(catalog, a.User, a.Host, a.IsRole)
		{
			Plugin = a.Plugin,
			HasPassword = a.HasPassword,
			IsLocked = a.IsLocked,
			IsPasswordExpired = a.IsPasswordExpired,
			PasswordLifetime = a.PasswordLifetime,
			SslType = a.SslType,
			SslCipher = a.SslCipher,
			X509Issuer = a.X509Issuer,
			X509Subject = a.X509Subject,
			MaxQueries = a.MaxQueries,
			MaxUpdates = a.MaxUpdates,
			MaxConnections = a.MaxConnections,
			MaxUserConnections = a.MaxUserConnections,
			MaxStatementTime = (a.MaxStatementTime ?? 0),
			Comment = a.Comment
		};
		rval.Roles.AddRange(a.Roles);
		rval.Members.AddRange(a.Members);
		rval.DefaultRoles.AddRange(a.DefaultRoles);
		return rval;
	}


	/// <summary>Gets the accounts of the server, for the lists of the account editor.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="roles">Determines if the roles are returned, otherwise the users.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the accounts as they are written in SQL, for example <c>`reader`@`%`</c>, without the system accounts.</returns>
	public static async Task<IReadOnlyList<string>> GetAccountsAsync(MySqlBaseCatalog catalog, bool roles, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		return (await _MySqlBaseAccount._LoadAsync(catalog, cancellationToken).ConfigureAwait(false))
			   .Where(m => (m.IsRole == roles) && (!m.User.StartsWith("mysql.", StringComparison.Ordinal)) && (m.User != "mariadb.sys")).Select(m => m.QualifiedName).ToList();
	}


	/// <summary>Gets the name of an account as it is shown.</summary>
	/// <param name="account">Account as it is written in SQL, for example <c>`reader`@`%`</c>.</param>
	/// <returns>Returns <c>user@host</c>, for roles with the host <c>%</c> or without host the name.</returns>
	public static string GetDisplayName(string account)
	{
		ArgumentNullException.ThrowIfNull(account);

		(string user, string host) = _MySqlBaseAccount._Split(account, string.Empty);
		return _MySqlBaseAccount._Display(user, host, (host.Length == 0) || (host == "%"));
	}


	/// <summary>Gets an account as it is written in SQL.</summary>
	/// <param name="account">Account, for example <c>reader</c>, <c>app@localhost</c> or <c>`app`@`%`</c>.</param>
	/// <param name="defaultHost">Host for an account without host.</param>
	/// <returns>Returns the account in backticks.</returns>
	public static string QuoteAccount(string account, string defaultHost)
	{
		ArgumentNullException.ThrowIfNull(account);
		ArgumentNullException.ThrowIfNull(defaultHost);

		(string user, string host) = _MySqlBaseAccount._Split(account, defaultHost);
		return _MySqlBaseAccount._Quote(user, host);
	}


	/// <summary>Gets if a plug-in takes a password.</summary>
	/// <param name="plugin">Plug-in, NULL for the default of the server.</param>
	/// <returns>Returns FALSE for plug-ins like <c>auth_socket</c> and <c>unix_socket</c>, otherwise TRUE.</returns>
	public static bool TakesPassword(string? plugin)
	{
		return (string.IsNullOrWhiteSpace(plugin) || (!_NoPassword.Contains(plugin.Trim())));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of an error.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("mysqlbase:account.error." + key).LookUp(text);
	}


	/// <summary>Gets a number as it is written in SQL.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number.</returns>
	private static string _Number(decimal value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the authentication clause.</summary>
	/// <returns>Returns the clause with a leading space, empty if there is none.</returns>
	private string _GetIdentified()
	{
		string plugin = (Plugin?.Trim() ?? string.Empty);
		string? password = Password;

		if(plugin.Length == 0) { return ((password is null) ? string.Empty : (" IDENTIFIED BY " + MySqlBaseCatalog._Literal(password))); }

		if(IsMariaDb)
		{
			if((password is null) || (!TakesPassword(plugin))) { return (" IDENTIFIED VIA " + plugin); }
			if(plugin.Equals("mysql_native_password", StringComparison.OrdinalIgnoreCase))
			{
				return (" IDENTIFIED VIA mysql_native_password USING " + MySqlBaseCatalog._Literal(_MySqlBasePassword._Native(password)));
			}
			return (" IDENTIFIED VIA " + plugin + " USING PASSWORD(" + MySqlBaseCatalog._Literal(password) + ")");
		}

		if((password is null) || (!TakesPassword(plugin))) { return (" IDENTIFIED WITH " + plugin); }
		if(plugin.Equals("mysql_native_password", StringComparison.OrdinalIgnoreCase))
		{
			return (" IDENTIFIED WITH mysql_native_password AS " + MySqlBaseCatalog._Literal(_MySqlBasePassword._Native(password)));
		}
		if(plugin.Equals("caching_sha2_password", StringComparison.OrdinalIgnoreCase))
		{
			return (" IDENTIFIED WITH caching_sha2_password AS " + MySqlBaseCatalog._Literal(_MySqlBasePassword._CachingSha2(password)));
		}
		return (" IDENTIFIED WITH " + plugin + " BY " + MySqlBaseCatalog._Literal(password));
	}


	/// <summary>Gets the REQUIRE clause.</summary>
	/// <returns>Returns the clause with a leading space.</returns>
	private string _GetRequire()
	{
		switch(SslType)
		{
			case SSL_ANY: return " REQUIRE SSL";
			case SSL_X509: return " REQUIRE X509";
			case SSL_SPECIFIED:
				List<string> parts = [];
				if(X509Issuer.Trim().Length > 0) { parts.Add("ISSUER " + MySqlBaseCatalog._Literal(X509Issuer.Trim())); }
				if(X509Subject.Trim().Length > 0) { parts.Add("SUBJECT " + MySqlBaseCatalog._Literal(X509Subject.Trim())); }
				if(SslCipher.Trim().Length > 0) { parts.Add("CIPHER " + MySqlBaseCatalog._Literal(SslCipher.Trim())); }
				return (" REQUIRE " + string.Join(" AND ", parts));
		}
		return " REQUIRE NONE";
	}


	/// <summary>Gets the WITH clause of the limits.</summary>
	/// <param name="original">Original definition, NULL for a new account.</param>
	/// <returns>Returns the clause with a leading space, empty if no limit is set or has changed.</returns>
	private string _GetLimits(MySqlBaseAccountDefinition? original)
	{
		StringBuilder rval = new();
		void add(string name, decimal value, decimal? old)
		{
			if((old is null) ? (value == 0) : (value == old)) { return; }
			rval.Append(' ').Append(name).Append(' ').Append(_Number(value));
		}

		add("MAX_QUERIES_PER_HOUR", MaxQueries, original?.MaxQueries);
		add("MAX_UPDATES_PER_HOUR", MaxUpdates, original?.MaxUpdates);
		add("MAX_CONNECTIONS_PER_HOUR", MaxConnections, original?.MaxConnections);
		add("MAX_USER_CONNECTIONS", MaxUserConnections, original?.MaxUserConnections);
		if(IsMariaDb) { add("MAX_STATEMENT_TIME", MaxStatementTime, original?.MaxStatementTime); }

		return ((rval.Length == 0) ? string.Empty : (" WITH" + rval));
	}


	/// <summary>Gets the clause of the password lifetime.</summary>
	/// <returns>Returns the clause with a leading space.</returns>
	private string _GetLifetime()
	{
		return PasswordLifetime switch
		{
			null => " PASSWORD EXPIRE DEFAULT",
			0 => " PASSWORD EXPIRE NEVER",
			long n => (" PASSWORD EXPIRE INTERVAL " + n.ToString(CultureInfo.InvariantCulture) + " DAY")
		};
	}


	/// <summary>Gets the statements that grant and revoke roles.</summary>
	/// <param name="current">Current grants.</param>
	/// <param name="original">Original grants.</param>
	/// <param name="grant">Function that gets the statement for a grant, with the account of the grant.</param>
	/// <param name="revoke">Function that gets the statement for a revoke, with the account of the grant.</param>
	/// <param name="revokeAdmin">Function that gets the statement that takes the ADMIN OPTION away (MariaDB).</param>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetGrants(IEnumerable<MySqlBaseRoleGrant> current, IEnumerable<MySqlBaseRoleGrant> original, Func<string, string> grant, Func<string, string> revoke,
									Func<string, string> revokeAdmin)
	{
		Dictionary<string, MySqlBaseRoleGrant> old = original.GroupBy(m => m.Account).ToDictionary(m => m.Key, m => m.Last());
		Dictionary<string, MySqlBaseRoleGrant> now = current.GroupBy(m => m.Account).ToDictionary(m => m.Key, m => m.Last());
		List<string> rval = [];

		foreach(MySqlBaseRoleGrant i in old.Values.Where(m => !now.ContainsKey(m.Account))) { rval.Add(revoke(i.Account)); }
		foreach(MySqlBaseRoleGrant i in now.Values)
		{
			if(!old.TryGetValue(i.Account, out MySqlBaseRoleGrant? o)) { rval.Add(grant(i.Account) + (i.WithAdmin ? " WITH ADMIN OPTION" : string.Empty)); }
			else if(i.WithAdmin && (!o.WithAdmin)) { rval.Add(grant(i.Account) + " WITH ADMIN OPTION"); }
			else if((!i.WithAdmin) && o.WithAdmin)
			{
				if(IsMariaDb) { rval.Add(revokeAdmin(i.Account)); }
				else
				{
					rval.Add(revoke(i.Account));
					rval.Add(grant(i.Account));
				}
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the server is MariaDB.</summary>
	public bool IsMariaDb
	{
		get { return (_Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB); }
	}


	/// <summary>Gets or sets the user name, the name of the role for roles.</summary>
	public string User
	{
		get; set;
	}


	/// <summary>Gets or sets the host, for example <c>%</c> or <c>localhost</c>; empty for roles of MariaDB.</summary>
	public string Host
	{
		get; set;
	}


	/// <summary>Gets if the account is a role.</summary>
	public bool IsRole
	{
		get;
	}


	/// <summary>Gets or sets the authentication plug-in, NULL for the default of the server.</summary>
	public string? Plugin
	{
		get; set;
	}


	/// <summary>Gets or sets the new password, NULL to keep the password.</summary>
	public string? Password
	{
		get; set;
	}


	/// <summary>Gets if the account has a password.</summary>
	public bool HasPassword
	{
		get; private set;
	}


	/// <summary>Gets or sets if the account is locked.</summary>
	public bool IsLocked
	{
		get; set;
	}


	/// <summary>Gets or sets if the password has expired, so that it must be changed at the next login.</summary>
	public bool IsPasswordExpired
	{
		get; set;
	}


	/// <summary>Gets or sets the lifetime of the password in days: NULL for the default of the server, 0 for never.</summary>
	public long? PasswordLifetime
	{
		get; set;
	}


	/// <summary>Gets or sets the SSL requirement (<see cref="SSL_NONE"/>, <see cref="SSL_ANY"/>, <see cref="SSL_X509"/>,
	///          <see cref="SSL_SPECIFIED"/>).</summary>
	public string SslType
	{
		get; set;
	} = SSL_NONE;


	/// <summary>Gets or sets the required cipher (<see cref="SSL_SPECIFIED"/>).</summary>
	public string SslCipher
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the required issuer of the certificate (<see cref="SSL_SPECIFIED"/>).</summary>
	public string X509Issuer
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the required subject of the certificate (<see cref="SSL_SPECIFIED"/>).</summary>
	public string X509Subject
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the maximum number of queries per hour, 0 for no limit.</summary>
	public long MaxQueries
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum number of updates per hour, 0 for no limit.</summary>
	public long MaxUpdates
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum number of connections per hour, 0 for no limit.</summary>
	public long MaxConnections
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum number of connections at the same time, 0 for the default of the server.</summary>
	public long MaxUserConnections
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum time of a statement in seconds, 0 for no limit (MariaDB).</summary>
	public decimal MaxStatementTime
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none (MySQL).</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the roles granted to the account.</summary>
	public List<MySqlBaseRoleGrant> Roles
	{
		get;
	} = [];


	/// <summary>Gets the accounts that the role is granted to (roles only).</summary>
	public List<MySqlBaseRoleGrant> Members
	{
		get;
	} = [];


	/// <summary>Gets the default roles, which are active after login; MariaDB has at most one.</summary>
	public List<string> DefaultRoles
	{
		get;
	} = [];


	/// <summary>Gets the account as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _MySqlBaseAccount._Quote(User.Trim(), Host.Trim()); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseAccountDefinition Clone()
	{
		MySqlBaseAccountDefinition rval = new(_Catalog, User, Host, IsRole)
		{
			Plugin = Plugin,
			Password = Password,
			HasPassword = HasPassword,
			IsLocked = IsLocked,
			IsPasswordExpired = IsPasswordExpired,
			PasswordLifetime = PasswordLifetime,
			SslType = SslType,
			SslCipher = SslCipher,
			X509Issuer = X509Issuer,
			X509Subject = X509Subject,
			MaxQueries = MaxQueries,
			MaxUpdates = MaxUpdates,
			MaxConnections = MaxConnections,
			MaxUserConnections = MaxUserConnections,
			MaxStatementTime = MaxStatementTime,
			Comment = Comment
		};
		rval.Roles.AddRange(Roles);
		rval.Members.AddRange(Members);
		rval.DefaultRoles.AddRange(DefaultRoles);
		return rval;
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Original definition, NULL for a new account.</param>
	/// <returns>Returns the error, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseAccountDefinition? original)
	{
		if(User.Trim().Length == 0) { return (IsRole ? _Error("role", "Enter the name of the role.") : _Error("user", "Enter the user name.")); }
		if((!(IsRole && IsMariaDb)) && (Host.Trim().Length == 0)) { return _Error("host", "Enter the host, for example % for all hosts or localhost."); }
		if(IsRole && (original is not null) && ((User.Trim() != original.User) || (Host.Trim() != original.Host))) { return _Error("rename", "Roles cannot be renamed."); }

		if(!IsRole)
		{
			bool changed = (original is null) || (!string.Equals(Plugin?.Trim(), original.Plugin, StringComparison.OrdinalIgnoreCase));
			if((Password is not null) && (!TakesPassword(Plugin))) { return _Error("nopassword", "The plug-in does not use a password."); }
			if(changed && (original is not null) && (Password is null) && TakesPassword(Plugin))
			{
				return _Error("pluginpassword", "Another authentication plug-in needs a new password.");
			}
			if((original is not null) && original.IsPasswordExpired && (!IsPasswordExpired) && (Password is null))
			{
				return _Error("expired", "An expired password is renewed by a new password.");
			}
			if(PasswordLifetime is < 0 or > 65535) { return _Error("lifetime", "The password expires after 1 to 65535 days."); }
			if((MaxQueries < 0) || (MaxUpdates < 0) || (MaxConnections < 0) || (MaxUserConnections < 0) || (MaxStatementTime < 0))
			{
				return _Error("limit", "Limits are 0 or more; 0 is no limit.");
			}
			if((SslType == SSL_SPECIFIED) && ((X509Issuer + X509Subject + SslCipher).Trim().Length == 0))
			{
				return _Error("ssl", "Enter the issuer, the subject or the cipher that is required.");
			}
		}

		if(Roles.Any(m => m.Account == QualifiedName)) { return _Error("self", "A role cannot be granted to itself."); }
		if(IsMariaDb && (DefaultRoles.Count > 1)) { return _Error("defaultone", "MariaDB has one default role."); }
		if(DefaultRoles.Any(m => !Roles.Any(n => n.Account == m))) { return _Error("default", "A default role must be granted to the account."); }

		return null;
	}


	/// <summary>Gets the statements that create the account, or that change it.</summary>
	/// <param name="original">Original definition, NULL for a new account.</param>
	/// <returns>Returns the statements, empty if nothing has changed.</returns>
	public IReadOnlyList<string> GetStatements(MySqlBaseAccountDefinition? original)
	{
		List<string> rval = [];
		string q = QualifiedName;

		if(original is null)
		{
			if(IsRole) { rval.Add("CREATE ROLE " + q); }
			else
			{
				StringBuilder create = new("CREATE USER " + q);
				create.Append(_GetIdentified());
				if(SslType != SSL_NONE) { create.Append(_GetRequire()); }
				create.Append(_GetLimits(null));
				if(IsMariaDb)
				{
					if(IsLocked) { create.Append(" ACCOUNT LOCK"); }
					if(PasswordLifetime is not null) { create.Append(_GetLifetime()); }
				}
				else
				{
					if(PasswordLifetime is not null) { create.Append(_GetLifetime()); }
					if(IsLocked) { create.Append(" ACCOUNT LOCK"); }
					if(!string.IsNullOrEmpty(Comment)) { create.Append(" COMMENT ").Append(MySqlBaseCatalog._Literal(Comment)); }
				}
				rval.Add(create.ToString());
				if(IsPasswordExpired) { rval.Add("ALTER USER " + q + " PASSWORD EXPIRE"); }
			}
		}
		else
		{
			if((!IsRole) && ((User.Trim() != original.User) || (Host.Trim() != original.Host))) { rval.Add("RENAME USER " + original.QualifiedName + " TO " + q); }

			if(!IsRole)
			{
				StringBuilder alter = new();
				if((Password is not null) || (!string.Equals(Plugin?.Trim() ?? string.Empty, original.Plugin ?? string.Empty, StringComparison.OrdinalIgnoreCase)))
				{
					alter.Append(_GetIdentified());
				}

				string require = _GetRequire();
				if(require != original._GetRequire()) { alter.Append(require); }
				alter.Append(_GetLimits(original));

				string lifetime = ((PasswordLifetime != original.PasswordLifetime) ? _GetLifetime() : string.Empty);
				string locked = ((IsLocked != original.IsLocked) ? (IsLocked ? " ACCOUNT LOCK" : " ACCOUNT UNLOCK") : string.Empty);
				alter.Append(IsMariaDb ? (locked + lifetime) : (lifetime + locked));

				if((!IsMariaDb) && ((Comment ?? string.Empty) != (original.Comment ?? string.Empty)))
				{
					alter.Append(string.IsNullOrEmpty(Comment) ? " ATTRIBUTE '{\"comment\": null}'" : (" COMMENT " + MySqlBaseCatalog._Literal(Comment)));
				}

				if(alter.Length > 0) { rval.Add("ALTER USER " + q + alter); }
				if(IsPasswordExpired && ((!original.IsPasswordExpired) || (Password is not null))) { rval.Add("ALTER USER " + q + " PASSWORD EXPIRE"); }
			}
		}

		List<string> roles = _GetGrants(Roles, original?.Roles ?? [], m => ("GRANT " + m + " TO " + q), m => ("REVOKE " + m + " FROM " + q),
										m => ("REVOKE ADMIN OPTION FOR " + m + " FROM " + q));
		rval.AddRange(roles);
		if(IsRole)
		{
			rval.AddRange(_GetGrants(Members, original?.Members ?? [], m => ("GRANT " + q + " TO " + m), m => ("REVOKE " + q + " FROM " + m),
									 m => ("REVOKE ADMIN OPTION FOR " + q + " FROM " + m)));
		}

		bool defaults = (!DefaultRoles.SequenceEqual(original?.DefaultRoles ?? []));
		if((!IsRole) && (defaults || ((!IsMariaDb) && (roles.Count > 0) && (DefaultRoles.Count > 0))))
		{
			if(IsMariaDb) { rval.Add("SET DEFAULT ROLE " + ((DefaultRoles.Count == 0) ? "NONE" : DefaultRoles[0]) + " FOR " + q); }
			else if(defaults || (DefaultRoles.Count > 0)) { rval.Add("SET DEFAULT ROLE " + ((DefaultRoles.Count == 0) ? "NONE" : string.Join(", ", DefaultRoles)) + " TO " + q); }
		}
		return rval;
	}
}
