namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the providers of the MySQL family (MySQL and MariaDB).</summary>
/// <remarks><para>The base class holds the settings that both products share and builds the connection string from them with the
///          builder of the driver (<see cref="_CreateConnectionStringBuilder"/>), using the keywords that the common drivers
///          understand. It does not reference a driver itself: the derived providers create builder and connection and add the
///          keywords of their driver in <see cref="_ConfigureConnectionString"/>, so each provider can change its driver on its
///          own.</para>
///          <para>A connection sees all databases of the server; <see cref="Database"/> is only the default database for
///          unqualified names, which <c>USE</c> changes;
///          <see cref="ChangeDatabaseAsync"/> changes it for the provider.</para>
///          <para>When a connection has been opened, the provider reads the product and version of the server
///          (<see cref="Features"/>). If the server is not the product of the provider (<see cref="Flavor"/>) or its version is
///          older than supported, opening succeeds and a warning is raised with <see cref="DbProviderBase.MessageReceived"/>.</para>
///          <para>Relative certificate paths are resolved against the directory of the connection file the provider belongs to.</para>
///          <para>If <see cref="DbProviderBase.EnhancedConnectionString"/> is set, the other settings are ignored.</para></remarks>
public abstract partial class MySqlBaseProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default port.</summary>
	public const int DEFAULT_PORT = 3306;

	/// <summary>Default application name.</summary>
	public const string DEFAULT_APPLICATION_NAME = "rqoon";

	/// <summary>Default character set.</summary>
	public const string DEFAULT_CHARACTER_SET = "utf8mb4";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Features of the server, NULL until a connection has been opened.</summary>
	private volatile MySqlBaseServerFeatures? _Features = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected MySqlBaseProvider(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Normalizes a keyword of a connection string for comparisons.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns the keyword in lower case, without spaces.</returns>
	private static string _NormalizeKeyword(string keyword)
	{
		return keyword.Replace(" ", string.Empty).ToLowerInvariant();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a file path.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the full path; an empty path is returned unchanged.</returns>
	private string _ResolvePath(string path)
	{
		path = path.Trim();
		if((path.Length == 0) || Path.IsPathRooted(path)) { return path; }

		string? dir = Path.GetDirectoryName(_ConnectionFile?.Path);
		return Path.GetFullPath(string.IsNullOrEmpty(dir) ? path : Path.Combine(dir, path));
	}


	/// <summary>Sets the default database in the settings, or in the enhanced connection string if that is set.</summary>
	/// <param name="database">Database.</param>
	private void _SetDatabase(string database)
	{
		if(string.IsNullOrWhiteSpace(EnhancedConnectionString))
		{
			Database = database;
			return;
		}

		DbConnectionStringBuilder cs = new() { ConnectionString = EnhancedConnectionString };
		foreach(string i in cs.Keys.Cast<string>().Where(m => _NormalizeKeyword(m) is "database" or "initialcatalog").ToList()) { cs.Remove(i); }
		cs["Database"] = database;
		EnhancedConnectionString = cs.ConnectionString;
	}


	/// <summary>Gets the warning for a server that does not fit the provider.</summary>
	/// <param name="features">Features of the server.</param>
	/// <returns>Returns the warning, NULL if the server fits.</returns>
	private string? _GetServerWarning(MySqlBaseServerFeatures features)
	{
		if(features.Flavor != Flavor)
		{
			return "mysqlbase:server.wrongflavor".LookUp("The server is $server, not $product. Most things work, but some may not; the provider $other fits better.",
													   ("server", features.ToString()), ("product", ((Flavor == MySqlBaseFlavor.MARIADB) ? "MariaDB" : "MySQL")),
													   ("other", features.ProductName));
		}
		if(!features.IsSupported)
		{
			return "mysqlbase:server.oldversion".LookUp("The server is $server; supported are MySQL 8.0 and MariaDB 10.6 or later. Some things may not work.",
													  ("server", features.ToString()));
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an empty connection string builder of the driver.</summary>
	/// <returns>Returns the builder.</returns>
	protected abstract DbConnectionStringBuilder _CreateConnectionStringBuilder();


	/// <summary>Adds the keywords of the driver to a connection string that has been built from the settings.</summary>
	/// <remarks><para>Called by <see cref="_BuildConnectionString"/> after the common keywords have been set: <c>Server</c>,
	///          <c>Port</c>, <c>Database</c>, <c>User ID</c>, <c>Password</c>, <c>SslMode</c>, <c>SslCa</c>, <c>SslCert</c>,
	///          <c>SslKey</c>, <c>CharacterSet</c>, <c>Connection Timeout</c> and <c>Default Command Timeout</c>. Implementations
	///          add the protocol (<see cref="Protocol"/>), pooling, user variables, the application name and the way of signing
	///          in, with the names of their driver.</para>
	///          <para>For an enhanced connection string, the method is called with a builder of
	///          <see cref="DbConnectionStringBuilder"/>; its keywords are added where the connection string has none. The settings
	///          are ignored then: implementations only add what the provider needs, for example pooling and user variables.</para></remarks>
	/// <param name="builder">Builder.</param>
	/// <param name="enhanced">Determines if the keywords are added to an enhanced connection string.</param>
	protected abstract void _ConfigureConnectionString(DbConnectionStringBuilder builder, bool enhanced);


	/// <summary>Gets the name of the SSL mode for the connection string.</summary>
	/// <param name="mode">SSL mode.</param>
	/// <returns>Returns the name, for example <c>VerifyCA</c>.</returns>
	protected virtual string _GetSslModeName(MySqlBaseSslMode mode)
	{
		return mode switch
		{
			MySqlBaseSslMode.NONE => "None",
			MySqlBaseSslMode.REQUIRED => "Required",
			MySqlBaseSslMode.VERIFY_CA => "VerifyCA",
			MySqlBaseSslMode.VERIFY_FULL => "VerifyFull",
			_ => "Preferred"
		};
	}


	/// <summary>Resolves the certificate paths of an enhanced connection string.</summary>
	/// <param name="builder">Builder with the connection string.</param>
	/// <param name="keywords">Keywords of the paths, for example <c>SslCa</c>.</param>
	protected void _ResolvePaths(DbConnectionStringBuilder builder, params string[] keywords)
	{
		ArgumentNullException.ThrowIfNull(builder);

		foreach(string i in keywords)
		{
			if(builder.TryGetValue(i, out object? value) && (value is string s) && (s.Trim().Length > 0)) { builder[i] = _ResolvePath(s); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the product the provider is made for.</summary>
	public abstract MySqlBaseFlavor Flavor
	{
		get;
	}


	/// <summary>Gets the features of the server, NULL until a connection has been opened.</summary>
	public MySqlBaseServerFeatures? Features
	{
		get { return _Features; }
	}


	/// <summary>Gets or sets the host name or IP address of the server; for <see cref="MySqlBaseProtocol.NAMED_PIPE"/> the name
	///          of the server, for <see cref="MySqlBaseProtocol.UNIX_SOCKET"/> the path of the socket.</summary>
	/// <remarks>It is required except for named pipes, where empty means this computer.</remarks>
	[DbSetting("mysqlbase:setting.host", "Host", Order = 100,
			   Description = "Host name or IP address of the server. For a Unix socket the path of the socket, for a named pipe the server (empty for this computer).")]
	public string Host
	{
		get; set;
	} = "localhost";


	/// <summary>Gets or sets the port of the server.</summary>
	[DbSetting("mysqlbase:setting.port", "Port", Order = 110)]
	[DbSettingCondition(nameof(Protocol), MySqlBaseProtocol.TCP)]
	public int Port
	{
		get; set;
	} = DEFAULT_PORT;


	/// <summary>Gets or sets the default database.</summary>
	/// <remarks>Empty connects without default database; names then have to be qualified until <c>USE</c> selects one.</remarks>
	[DbSetting("mysqlbase:setting.database", "Default database", Order = 120, Description = "Database for unqualified names. Empty connects without default database.")]
	public string Database
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the user name.</summary>
	[DbSetting("mysqlbase:setting.username", "User", Order = 140)]
	public string Username
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password.</summary>
	[DbSecret]
	[DbSetting("mysqlbase:setting.password", "Password", Order = 150)]
	public string Password
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if and how the connection uses SSL.</summary>
	[DbSetting("mysqlbase:setting.sslmode", "SSL", Order = 200)]
	public MySqlBaseSslMode SslMode
	{
		get; set;
	} = MySqlBaseSslMode.PREFERRED;


	/// <summary>Gets or sets the certificate of the authority (PEM) the server certificate is checked against.</summary>
	/// <remarks>Empty uses the certificate store of the system. Only used with <see cref="MySqlBaseSslMode.VERIFY_CA"/> and
	///          <see cref="MySqlBaseSslMode.VERIFY_FULL"/>.</remarks>
	[DbSetting("mysqlbase:setting.cacertificate", "CA certificate", Order = 210, Editor = DbSettingEditor.FILE,
			   Filter = "PEM|*.crt;*.pem;*.cer|*|*.*", Description = "Empty uses the certificate store of the system.")]
	[DbSettingCondition(nameof(SslMode), MySqlBaseSslMode.VERIFY_CA, MySqlBaseSslMode.VERIFY_FULL)]
	public string CaCertificate
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client certificate (PEM or PFX), for servers that require one.</summary>
	[DbSetting("mysqlbase:setting.clientcertificate", "Client certificate", Order = 220, Editor = DbSettingEditor.FILE,
			   Filter = "PEM, PFX|*.crt;*.pem;*.pfx;*.p12|*|*.*", Description = "Only for servers that require a client certificate.")]
	[DbSettingCondition(nameof(SslMode), MySqlBaseSslMode.NONE, Mode = DbSettingConditionMode.NOT_EQUALS)]
	public string ClientCertificate
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the private key (PEM) of a PEM client certificate.</summary>
	[DbSetting("mysqlbase:setting.clientkey", "Client key", Order = 230, Editor = DbSettingEditor.FILE, Filter = "PEM|*.key;*.pem|*|*.*")]
	[DbSettingCondition(nameof(ClientCertificate), Mode = DbSettingConditionMode.NOT_EMPTY)]
	public string ClientKey
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password of a PFX client certificate.</summary>
	[DbSecret]
	[DbSetting("mysqlbase:setting.clientcertificatepassword", "Client certificate password", Order = 240)]
	[DbSettingCondition(nameof(ClientCertificate), Mode = DbSettingConditionMode.NOT_EMPTY)]
	public string ClientCertificatePassword
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets how the connection reaches the server.</summary>
	/// <remarks>It comes before <see cref="Host"/>, because it decides which settings apply.</remarks>
	[DbSetting("mysqlbase:setting.protocol", "Connection", Order = 90)]
	public MySqlBaseProtocol Protocol
	{
		get; set;
	} = MySqlBaseProtocol.TCP;


	/// <summary>Gets or sets the name of the named pipe, for <see cref="MySqlBaseProtocol.NAMED_PIPE"/>.</summary>
	/// <remarks>Empty uses <c>MYSQL</c>.</remarks>
	[DbSetting("mysqlbase:setting.pipename", "Pipe name", Order = 115, Description = "Empty uses MYSQL.")]
	[DbSettingCondition(nameof(Protocol), MySqlBaseProtocol.NAMED_PIPE)]
	public string PipeName
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the character set of the connection.</summary>
	[DbSetting("mysqlbase:setting.characterset", "Character set", Order = 810, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Empty uses utf8mb4.")]
	public string CharacterSet
	{
		get; set;
	} = DEFAULT_CHARACTER_SET;


	/// <summary>Gets or sets the application name the server shows for the session, for example in
	///          <c>performance_schema.session_connect_attrs</c>.</summary>
	[DbSetting("mysqlbase:setting.applicationname", "Application name", Order = 820, Group = "databases:group.advanced", GroupText = "Advanced")]
	public string ApplicationName
	{
		get; set;
	} = DEFAULT_APPLICATION_NAME;


	/// <summary>Gets or sets the time in seconds to wait for a connection.</summary>
	[DbSetting("mysqlbase:setting.timeout", "Connection timeout (seconds)", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced")]
	public int Timeout
	{
		get; set;
	} = 15;


	/// <summary>Gets or sets the time in seconds a statement may run; 0 lets statements run without limit.</summary>
	[DbSetting("mysqlbase:setting.commandtimeout", "Statement timeout (seconds)", Order = 840, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "0 lets statements run without limit.")]
	public int CommandTimeout
	{
		get; set;
	} = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Switches the default database of the connection.</summary>
	/// <param name="database">Name of the database, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the database.</returns>
	/// <remarks><para>The database is set in <see cref="Database"/>, or in <see cref="DbProviderBase.EnhancedConnectionString"/> if
	///          that is set, so connections opened later and the catalog (<see cref="MySqlBaseCatalog.DefaultDatabase"/>) use it.
	///          If the provider is open, its connection switches within its session, like <c>USE</c>: temporary tables, user
	///          variables and session settings are kept, an open transaction stays open. If the server refuses the database, the
	///          provider keeps its database.</para>
	///          <para>The connection of the catalog keeps its database: the catalog names the databases in its queries.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	/// <exception cref="NotSupportedException">Thrown when the provider is guest of another provider.</exception>
	public async Task ChangeDatabaseAsync(string database, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(database);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("mysqlbase:switch.error.guest".LookUp("The database of a connection of another provider cannot be switched here."));
		}

		string oldDatabase = Database, oldEnhanced = EnhancedConnectionString;
		_SetDatabase(database);
		if(State != DbProviderState.OPEN) { return; }

		try
		{
			await Connection.ChangeDatabaseAsync(database, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			Database = oldDatabase;
			EnhancedConnectionString = oldEnhanced;
			throw;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The host is required except for named pipes.</remarks>
	protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{
		DbProviderSetting host = Descriptor.Settings.First(m => m.Name == nameof(Host));

		if((Protocol != MySqlBaseProtocol.NAMED_PIPE) && IsApplicable(host) && (Host.Trim().Length == 0))
		{
			issues.Add(new(nameof(Host), "databases:setting.error.required".LookUp("Please enter \"$setting\".", ("setting", host.Text))));
		}
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _SecretKeywords
	{
		get { return ["Password", "Pwd", "CertificatePassword"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["User ID", "UserID", "Uid", "User", "Username", "User name"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["Password", "Pwd"]; }
	}


	/// <inheritdoc/>
	/// <remarks>Access denied for the user (error 1045) has the SQL state 28000.</remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		return ((exception as DbException)?.SqlState == "28000");
	}


	/// <inheritdoc/>
	/// <remarks>Sets the common keywords and calls <see cref="_ConfigureConnectionString"/>.</remarks>
	protected override string _BuildConnectionString()
	{
		DbConnectionStringBuilder rval = _CreateConnectionStringBuilder();

		rval["Server"] = (((Protocol == MySqlBaseProtocol.NAMED_PIPE) && (Host.Trim().Length == 0)) ? "." : Host.Trim());
		if(Protocol == MySqlBaseProtocol.TCP) { rval["Port"] = (uint) ((Port > 0) ? Port : DEFAULT_PORT); }
		if(Database.Trim().Length > 0) { rval["Database"] = Database.Trim(); }
		if(Username.Trim().Length > 0) { rval["User ID"] = Username.Trim(); }
		if(Password.Length > 0) { rval["Password"] = Password; }
		rval["SslMode"] = _GetSslModeName(SslMode);
		if(CaCertificate.Trim().Length > 0) { rval["SslCa"] = _ResolvePath(CaCertificate); }
		if(ClientCertificate.Trim().Length > 0)
		{
			string path = _ResolvePath(ClientCertificate);
			if(path.EndsWith(".pfx", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".p12", StringComparison.OrdinalIgnoreCase))
			{
				rval["CertificateFile"] = path;
				if(ClientCertificatePassword.Length > 0) { rval["CertificatePassword"] = ClientCertificatePassword; }
			}
			else { rval["SslCert"] = path; }
		}
		if(ClientKey.Trim().Length > 0) { rval["SslKey"] = _ResolvePath(ClientKey); }
		rval["CharacterSet"] = ((CharacterSet.Trim().Length > 0) ? CharacterSet.Trim() : DEFAULT_CHARACTER_SET);
		rval["Connection Timeout"] = (uint) Math.Max(Timeout, 1);
		rval["Default Command Timeout"] = (uint) Math.Max(CommandTimeout, 0);

		_ConfigureConnectionString(rval, false);
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Resolves relative certificate paths and adds the keywords of <see cref="_ConfigureConnectionString"/> that the
	///          connection string does not set itself.</remarks>
	protected override string _PrepareEnhancedConnectionString(string connectionString)
	{
		DbConnectionStringBuilder given = new() { ConnectionString = connectionString };
		HashSet<string> keys = given.Keys.Cast<string>().Select(_NormalizeKeyword).ToHashSet(StringComparer.Ordinal);

		DbConnectionStringBuilder rval = _CreateConnectionStringBuilder();
		rval.ConnectionString = connectionString;
		_ResolvePaths(rval, "SslCa", "SslCert", "SslKey", "CertificateFile");

		DbConnectionStringBuilder extra = new();
		_ConfigureConnectionString(extra, true);
		foreach(string i in extra.Keys.Cast<string>())
		{
			if(!keys.Contains(_NormalizeKeyword(i))) { rval[i] = extra[i]; }
		}
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Reads the product and version of the server (<see cref="Features"/>).</remarks>
	protected override async Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT VERSION(), @@version_comment";

		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		if(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			_Features = MySqlBaseServerFeatures.Parse(Convert.ToString(re.GetValue(0)) ?? string.Empty, (re.IsDBNull(1) ? null : Convert.ToString(re.GetValue(1))));
		}
	}


	/// <inheritdoc/>
	/// <remarks>Raises a warning with <see cref="DbProviderBase.MessageReceived"/> if the server is not the product of the provider
	///          or older than supported.</remarks>
	public override async Task OpenAsync(CancellationToken cancellationToken = default)
	{
		bool wasOpen = (State == DbProviderState.OPEN);
		await base.OpenAsync(cancellationToken).ConfigureAwait(false);

		if((!wasOpen) && (_Features is MySqlBaseServerFeatures f) && (_GetServerWarning(f) is string warning))
		{
			_OnMessageReceived(new DbMessageEventArgs(new SqlMessage(null, SqlMessageSeverity.WARNING, warning)));
		}
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new MySqlBaseCatalog(this);
	}
}
