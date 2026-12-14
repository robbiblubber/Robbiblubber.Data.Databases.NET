namespace Robbiblubber.Data.Databases.MongoDb;

using System.Data.Common;

using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Data.MongoDb.JavaScript;
using Robbiblubber.Localization;



/// <summary>This class implements a provider for MongoDB and MongoDB Atlas, with the ADO.NET provider
///          <c>Robbiblubber.Data.MongoDb</c>.</summary>
/// <remarks><para>The connection names the server by <see cref="Server"/>: a host with port, several hosts of a replica set
///          separated by commas, or with <see cref="UseSrv"/> the host name of a DNS seed list, as MongoDB Atlas uses it. It starts
///          in <see cref="Database"/>; <c>use</c> switches the database of the connection, <see cref="ChangeDatabaseAsync"/> the
///          database of the provider.</para>
///          <para>Commands are written in the shell syntax of mongosh and, with <see cref="JavaScript"/>, in JavaScript. Variables
///          and functions of JavaScript stay defined for the connection, so each window keeps its own, as in mongosh. With
///          <see cref="Sql"/>, queries and simple changes can be written in SQL (<c>SELECT … FROM people WHERE …</c>,
///          <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c>); they are translated into the shell syntax, and the translation is shown
///          in the output.</para>
///          <para>The enhanced connection string takes the keywords of <see cref="MongoDbConnectionStringBuilder"/> or a MongoDB URI
///          (<c>mongodb://…</c>, <c>mongodb+srv://…</c>). User name and password of a URI are moved to keywords, so the sign-in
///          dialog can replace them, and are not saved unless passwords are saved.</para>
///          <para>Connections with the same connection string share one client of the driver and its connection pool; each
///          connection has a session of its own.</para></remarks>
public sealed partial class MongoDbProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default application name.</summary>
	public const string DEFAULT_APPLICATION_NAME = "rqoon";

	/// <summary>Default port.</summary>
	public const int DEFAULT_PORT = 27017;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Server error code of a failed authentication.</summary>
	private const int _AUTHENTICATION_FAILED = 18;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits the user information off a MongoDB URI.</summary>
	/// <param name="uri">URI.</param>
	/// <returns>Returns the URI without user information, the user name and the password (both decoded, NULL if the URI has
	///          none); NULL if the text is no MongoDB URI.</returns>
	internal static (string Uri, string? User, string? Password)? _SplitUserInfo(string uri)
	{
		string text = uri.Trim();
		int scheme = text.IndexOf("://", StringComparison.Ordinal);

		if((scheme < 0) || (!(text.StartsWith("mongodb://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("mongodb+srv://", StringComparison.OrdinalIgnoreCase))))
		{
			return null;
		}

		int start = scheme + 3;
		int end = text.IndexOfAny(['/', '?'], start);
		if(end < 0) { end = text.Length; }

		int at = text.LastIndexOf('@', end - 1, end - start);
		if(at < 0) { return (text, null, null); }

		string info = text[start..at];
		int colon = info.IndexOf(':');
		string user = Uri.UnescapeDataString((colon < 0) ? info : info[..colon]);
		string? password = ((colon < 0) ? null : Uri.UnescapeDataString(info[(colon + 1)..]));

		return (text[..start] + text[(at + 1)..], user, password);
	}


	/// <summary>Puts a user name into a MongoDB URI without user information.</summary>
	/// <param name="uri">URI.</param>
	/// <param name="user">User name, NULL for none.</param>
	/// <returns>Returns the URI.</returns>
	internal static string _JoinUserInfo(string uri, string? user)
	{
		if(string.IsNullOrEmpty(user)) { return uri; }
		return uri.Insert(uri.IndexOf("://", StringComparison.Ordinal) + 3, Uri.EscapeDataString(user) + "@");
	}


	/// <summary>Gets if an exception is an error of the sign-in that other credentials may fix.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE for authentication errors of the driver and for the server error 18 (AuthenticationFailed), in the
	///          exception or its inner exceptions.</returns>
	internal static bool _IsLoginError(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			switch(i)
			{
				case MongoDbException m when (m.IsAuthenticationError || (m.ServerCode == _AUTHENTICATION_FAILED)):
				case MongoAuthenticationException:
				case MongoCommandException c when (c.Code == _AUTHENTICATION_FAILED):
					return true;
			}
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the authentication database of an enhanced connection string to the database the user signs in with now, if
	///          the connection string does not name it and it follows the database of the connection.</summary>
	/// <param name="cs">Connection string.</param>
	/// <remarks><para>Without <c>authSource</c>, MongoDB signs in with the database of the connection (<c>admin</c> if there is
	///          none). A switch would change it; so it is set explicitly for SCRAM and when no mechanism is given.</para>
	///          <para>Other mechanisms (X.509, LDAP, AWS …) sign in with <c>$external</c>, DNS seed lists usually get
	///          <c>authSource</c> from DNS: both are left unchanged.</para></remarks>
	private static void _KeepAuthSource(MongoDbConnectionStringBuilder cs)
	{
		if(cs.AuthSource.Length > 0) { return; }

		string mechanism = cs.AuthMechanism;
		string? uriDatabase = null;
		bool srv = (cs.UseSrv ?? false);
		if(cs.Uri.Length > 0)
		{
			try
			{
				MongoUrlBuilder url = new(cs.Uri);
				if(!string.IsNullOrEmpty(url.AuthenticationSource)) { return; }
				if(mechanism.Length == 0) { mechanism = (url.AuthenticationMechanism ?? string.Empty); }
				uriDatabase = url.DatabaseName;
				srv |= ((!cs.UseSrv.HasValue) && (url.Scheme == ConnectionStringScheme.MongoDBPlusSrv));
			}
			catch(Exception) { return; }
		}
		if(srv || ((mechanism.Length > 0) && (!mechanism.StartsWith("SCRAM", StringComparison.OrdinalIgnoreCase)))) { return; }

		cs.AuthSource = ((cs.Database.Length > 0) ? cs.Database : (string.IsNullOrEmpty(uriDatabase) ? "admin" : uriDatabase));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the database in the settings, or in the enhanced connection string if that is set; the database the user
	///          signs in with is kept (<see cref="_KeepAuthSource"/>).</summary>
	/// <param name="database">Database.</param>
	private void _SetDatabase(string database)
	{
		if(string.IsNullOrWhiteSpace(EnhancedConnectionString))
		{
			if((Authentication == MongoDbAuthentication.SCRAM) && (!UseSrv) && (AuthSource.Trim().Length == 0))
			{
				AuthSource = ((Database.Trim().Length > 0) ? Database.Trim() : "admin");
			}
			Database = database;
			return;
		}

		MongoDbConnectionStringBuilder cs = new(EnhancedConnectionString);
		_KeepAuthSource(cs);
		cs.Database = database;
		EnhancedConnectionString = cs.ConnectionString;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the server: a host name or IP address with an optional port (<c>host:27018</c>), the hosts of a
	///          replica set separated by commas, or with <see cref="UseSrv"/> the host name of a DNS seed list.</summary>
	/// <remarks>Hosts without a port use <see cref="Port"/>.</remarks>
	[DbSetting("mongodb:setting.server", "Server", Order = 100, Required = true,
			   Description = "Host name or IP address, several hosts separated by commas, or the host name of an Atlas cluster. A host can have its own port (host:27018).")]
	public string Server
	{
		get; set;
	} = "localhost";


	/// <summary>Gets or sets if the server is the host name of a DNS seed list (<c>mongodb+srv://</c>), as MongoDB Atlas uses it.</summary>
	/// <remarks>The hosts, the replica set and TLS come from DNS; the host name has no port.</remarks>
	[DbSetting("mongodb:setting.usesrv", "DNS seed list (mongodb+srv, Atlas)", Order = 110)]
	public bool UseSrv
	{
		get; set;
	} = false;


	/// <summary>Gets or sets the port of the hosts in <see cref="Server"/> that have no port of their own; 0 for
	///          <see cref="DEFAULT_PORT"/>.</summary>
	/// <remarks>It does not apply to DNS seed lists, whose ports come from DNS.</remarks>
	[DbSetting("mongodb:setting.port", "Port", Order = 115, Description = "For hosts without their own port, 27017 by default.")]
	[DbSettingCondition(nameof(UseSrv), false)]
	public int Port
	{
		get; set;
	} = DEFAULT_PORT;


	/// <summary>Gets or sets the database the connection starts in, empty for <c>test</c>.</summary>
	[DbSetting("mongodb:setting.database", "Database", Order = 120, Description = "Empty starts in the database test.")]
	public string Database
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets how the connection signs in.</summary>
	[DbSetting("mongodb:setting.authentication", "Sign-in", Order = 130)]
	public MongoDbAuthentication Authentication
	{
		get; set;
	} = MongoDbAuthentication.SCRAM;


	/// <summary>Gets or sets the user name, for <see cref="MongoDbAuthentication.SCRAM"/>.</summary>
	[DbSetting("mongodb:setting.username", "User", Order = 140)]
	[DbSettingCondition(nameof(Authentication), MongoDbAuthentication.SCRAM)]
	public string Username
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password, for <see cref="MongoDbAuthentication.SCRAM"/>.</summary>
	[DbSecret]
	[DbSetting("mongodb:setting.password", "Password", Order = 150)]
	[DbSettingCondition(nameof(Authentication), MongoDbAuthentication.SCRAM)]
	public string Password
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the database the user is defined in, empty for the default: <see cref="Database"/>, or <c>admin</c>
	///          if that is empty.</summary>
	[DbSetting("mongodb:setting.authsource", "Authentication database", Order = 160, Description = "Database the user is defined in. Empty uses the database above, or admin.")]
	[DbSettingCondition(nameof(Authentication), MongoDbAuthentication.SCRAM)]
	public string AuthSource
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the connection is encrypted with TLS.</summary>
	/// <remarks>DNS seed lists (<see cref="UseSrv"/>) and <see cref="MongoDbAuthentication.X509"/> always use TLS, so the setting
	///          does not apply to them.</remarks>
	[DbSetting("mongodb:setting.tls", "Encrypt the connection (TLS)", Order = 200, Group = "mongodb:group.tls", GroupText = "TLS")]
	[DbSettingCondition(nameof(UseSrv), false)]
	[DbSettingCondition(nameof(Authentication), MongoDbAuthentication.X509, Mode = DbSettingConditionMode.NOT_EQUALS)]
	public bool Tls
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if invalid certificates of the server and other host names are accepted.</summary>
	/// <remarks>It applies when the connection uses TLS (<see cref="_IsApplicable"/>), like the other settings of TLS.</remarks>
	[DbSetting("mongodb:setting.tlsinsecure", "Accept invalid server certificates", Order = 210, Group = "mongodb:group.tls", GroupText = "TLS",
			   Description = "For local tests only: the certificate and the host name of the server are not checked.")]
	public bool TlsInsecure
	{
		get; set;
	} = false;


	/// <summary>Gets or sets a PEM file with the authorities that the certificate of the server is checked against, in addition
	///          to the trusted authorities of the system.</summary>
	[DbSetting("mongodb:setting.tlscafile", "Certificate authorities (PEM)", Order = 220, Group = "mongodb:group.tls", GroupText = "TLS",
			   Editor = DbSettingEditor.FILE, Filter = "PEM|*.pem;*.crt;*.cer|*|*.*",
			   Description = "For servers with certificates of an own authority. Empty uses the authorities of the system.")]
	public string TlsCAFile
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client certificate with its private key: a PKCS #12 file or a PEM file with certificate and key.</summary>
	/// <remarks>Needed for <see cref="MongoDbAuthentication.X509"/>; servers can also require it for TLS alone.</remarks>
	[DbSetting("mongodb:setting.tlscertificatefile", "Client certificate", Order = 230, Group = "mongodb:group.tls", GroupText = "TLS",
			   Editor = DbSettingEditor.FILE, Filter = "Certificates|*.pfx;*.p12;*.pem|*|*.*",
			   Description = "Certificate with private key (.pfx, .p12 or .pem), for sign-in with X.509.")]
	public string TlsCertificateFile
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password of the client certificate file.</summary>
	[DbSecret]
	[DbSetting("mongodb:setting.tlscertificatepassword", "Certificate password", Order = 240, Group = "mongodb:group.tls", GroupText = "TLS")]
	[DbSettingCondition(nameof(TlsCertificateFile), Mode = DbSettingConditionMode.NOT_EMPTY)]
	public string TlsCertificatePassword
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the name of the replica set, empty to take it from the server.</summary>
	[DbSetting("mongodb:setting.replicaset", "Replica set", Order = 300, Group = "mongodb:group.topology", GroupText = "Replica set",
			   Description = "Name of the replica set. Empty takes it from the server.")]
	public string ReplicaSet
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the connection goes to the given host only, even if it is a secondary of a replica set.</summary>
	[DbSetting("mongodb:setting.directconnection", "Connect to this host only", Order = 310, Group = "mongodb:group.topology", GroupText = "Replica set",
			   Description = "Connects directly to the host, for example to a secondary, without discovering the replica set.")]
	[DbSettingCondition(nameof(UseSrv), false)]
	public bool DirectConnection
	{
		get; set;
	} = false;


	/// <summary>Gets or sets from which members of a replica set the connection reads.</summary>
	[DbSetting("mongodb:setting.readpreference", "Read from", Order = 320, Group = "mongodb:group.topology", GroupText = "Replica set")]
	public MongoDbReadPreference ReadPreference
	{
		get; set;
	} = MongoDbReadPreference.PRIMARY;


	/// <summary>Gets or sets the application name that the server shows for the connections.</summary>
	[DbSetting("mongodb:setting.applicationname", "Application name", Order = 800, Group = "databases:group.advanced", GroupText = "Advanced")]
	public string ApplicationName
	{
		get; set;
	} = DEFAULT_APPLICATION_NAME;


	/// <summary>Gets or sets the time in seconds to wait for a connection and for a server to be selected.</summary>
	[DbSetting("mongodb:setting.timeout", "Connection timeout (seconds)", Order = 810, Group = "databases:group.advanced", GroupText = "Advanced")]
	public int Timeout
	{
		get; set;
	} = 15;


	/// <summary>Gets or sets if writes are retried once after a network error or a failover.</summary>
	[DbSetting("mongodb:setting.retrywrites", "Retry writes", Order = 820, Group = "databases:group.advanced", GroupText = "Advanced")]
	public bool RetryWrites
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the write concern: <c>majority</c> or a number of members, empty for the default of the server.</summary>
	[DbSetting("mongodb:setting.writeconcern", "Write concern", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "majority or a number of members. Empty uses the default of the server.")]
	public string WriteConcern
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets how documents are shown: one column per field, or the whole document in one column.</summary>
	[DbSetting("mongodb:setting.resultshape", "Show documents as", Order = 840, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false)]
	public MongoDbResultShape ResultShape
	{
		get; set;
	} = MongoDbResultShape.COLUMNS;


	/// <summary>Gets or sets the number of documents whose fields make up the columns of a result.</summary>
	[DbSetting("mongodb:setting.samplesize", "Documents for the columns", Order = 850, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "Number of documents whose fields make up the columns of a result. Fields of later documents are shown in the column $more.")]
	[DbSettingCondition(nameof(ResultShape), MongoDbResultShape.COLUMNS)]
	public int SampleSize
	{
		get; set;
	} = 100;


	/// <summary>Gets or sets if commands can be written in JavaScript.</summary>
	/// <remarks>The shell syntax comes first; what it does not understand runs as JavaScript. Variables and functions stay defined
	///          for the connection.</remarks>
	[DbSetting("mongodb:setting.javascript", "JavaScript", Order = 860, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "Variables, functions, loops and conditions as in mongosh. Variables stay defined for the window.")]
	public bool JavaScript
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if queries and simple changes can be written in SQL.</summary>
	/// <remarks>SELECT is translated into <c>find()</c> or <c>aggregate()</c>, INSERT, UPDATE and DELETE into <c>insertOne()</c>,
	///          <c>insertMany()</c>, <c>updateMany()</c> and <c>deleteMany()</c> in the shell syntax (see
	///          <see cref="Robbiblubber.Data.MongoDb.Sql.MongoDbSqlTranslator"/>); the translation runs and is shown as a message in
	///          the output. Queries support INNER and LEFT JOIN, WHERE, GROUP BY, HAVING, ORDER BY, LIMIT and OFFSET, but no
	///          subqueries.</remarks>
	[DbSetting("mongodb:setting.sql", "SQL queries", Order = 865, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "SELECT, INSERT, UPDATE and DELETE are translated into the shell syntax (find, aggregate, insertOne …). The translation is shown in the output.")]
	public bool Sql
	{
		get; set;
	}


	/// <summary>Gets or sets if commands may read and write files on this computer: GridFS (<c>putFile</c>, <c>getFile</c>),
	///          <c>export</c>, <c>import</c>, <c>dump</c>, <c>restore</c> and <c>load</c>.</summary>
	[DbSetting("mongodb:setting.allowfileaccess", "Allow commands to access local files", Order = 870, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "For GridFS, export, import, dump, restore and load().")]
	public bool AllowFileAccess
	{
		get; set;
	} = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Forgets the transaction of the provider after a script has ended it with the methods of its session.</summary>
	/// <param name="committed">Determines if the transaction has been committed; FALSE if it has been rolled back.</param>
	/// <returns>Returns TRUE if a transaction has been forgotten.</returns>
	internal Task<bool> _ScriptEndedTransactionAsync(bool committed)
	{
		return _EndTransactionAsync(committed);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Switches the database of the connection, like <c>use</c>.</summary>
	/// <param name="database">Name of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the database.</returns>
	/// <remarks><para>The database is set in <see cref="Database"/>, or in <see cref="DbProviderBase.EnhancedConnectionString"/> if
	///          that is set, so connections opened later use it. If the authentication database is not given and follows the
	///          database of the connection, it is set to the database the user signs in with now, so signing in keeps working
	///          (<see cref="AuthSource"/>).</para>
	///          <para>If the provider is open, its connection and the connection of the catalog switch, like <c>use</c>: the
	///          session and the variables of JavaScript are kept, and the catalog writes the database as <c>db</c>
	///          (<see cref="MongoDbCatalog.DefaultDatabase"/>). The database does not have to exist; MongoDB creates it with the
	///          first collection.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the name is empty or no valid database name.</exception>
	/// <exception cref="NotSupportedException">Thrown when the provider is guest of another provider.</exception>
	public async Task ChangeDatabaseAsync(string database, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(database);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("mongodb:switch.error.guest".LookUp("The database of a connection of another provider cannot be switched here."));
		}

		string oldDatabase = Database, oldAuthSource = AuthSource, oldEnhanced = EnhancedConnectionString;
		_SetDatabase(database);
		if(State != DbProviderState.OPEN) { return; }

		DbConnection main = Connection;
		string previous = main.Database;
		try
		{
			main.ChangeDatabase(database);
			if(Catalog is MongoDbCatalog catalog)
			{
				await catalog.UseConnectionAsync((m, n) => { m.ChangeDatabase(database);
															 return Task.CompletedTask; }, cancellationToken).ConfigureAwait(false);
				catalog._SetDefaultDatabase(database);
			}
		}
		catch(Exception)
		{
			Database = oldDatabase;
			AuthSource = oldAuthSource;
			EnhancedConnectionString = oldEnhanced;
			try { main.ChangeDatabase(previous); }
			catch(Exception) {}
			throw;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The settings of TLS apply when the connection uses TLS: with <see cref="Tls"/>, with a DNS seed list and with
	///          <see cref="MongoDbAuthentication.X509"/>.</remarks>
	protected override bool _IsApplicable(DbProviderSetting setting)
	{
		if(setting.Name is nameof(TlsInsecure) or nameof(TlsCAFile) or nameof(TlsCertificateFile) or nameof(TlsCertificatePassword))
		{
			if(!(Tls || UseSrv || (Authentication == MongoDbAuthentication.X509))) { return false; }
		}
		return base._IsApplicable(setting);
	}


	/// <inheritdoc/>
	/// <remarks>X.509 needs a client certificate; a DNS seed list is a single host name without port.</remarks>
	protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{
		if((Authentication == MongoDbAuthentication.X509) && (TlsCertificateFile.Trim().Length == 0))
		{
			issues.Add(new(nameof(TlsCertificateFile), "mongodb:setting.error.certificate".LookUp("Sign-in with X.509 needs a client certificate.")));
		}
		if(UseSrv && (Server.Contains(',') || Server.Contains(':')))
		{
			issues.Add(new(nameof(Server), "mongodb:setting.error.srv".LookUp("A DNS seed list is a single host name without port.")));
		}
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _SecretKeywords
	{
		get { return ["Password", "Pwd", "Tls Certificate Password", "TlsCertificatePassword", "TlsCertificateKeyFilePassword", "Certificate Password"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["User", "User ID", "Uid", "Username", "User Name"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["Password", "Pwd"]; }
	}


	/// <inheritdoc/>
	/// <remarks>Credentials are asked for with <see cref="MongoDbAuthentication.SCRAM"/> and with an enhanced connection string;
	///          without sign-in and with certificates there are none.</remarks>
	public override bool SupportsCredentials
	{
		get
		{
			return (base.SupportsCredentials && ((!string.IsNullOrWhiteSpace(EnhancedConnectionString)) || (Authentication == MongoDbAuthentication.SCRAM)));
		}
	}


	/// <inheritdoc/>
	/// <remarks>Authentication errors of the driver and the server error 18 (AuthenticationFailed).</remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		if(HostProvider is not null) { return base.IsAuthenticationError(exception); }
		return _IsLoginError(exception);
	}


	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		MongoDbConnectionStringBuilder rval = new()
		{
			Host = Server.Trim(),
			AppName = ((ApplicationName.Trim().Length > 0) ? ApplicationName.Trim() : DEFAULT_APPLICATION_NAME),
			ConnectTimeout = Math.Max(Timeout, 1),
			ServerSelectionTimeout = Math.Max(Timeout, 1),
			RetryWrites = RetryWrites,
			ResultShape = ResultShape,
			SchemaSampleSize = Math.Max(SampleSize, 1),
			AllowFileAccess = AllowFileAccess
		};

		if(UseSrv) { rval.UseSrv = true; }
		else if((Port > 0) && (Port != DEFAULT_PORT)) { rval.Port = Port; }
		if(Database.Trim().Length > 0) { rval.Database = Database.Trim(); }
		switch(Authentication)
		{
			case MongoDbAuthentication.SCRAM:
				if(Username.Trim().Length > 0)
				{
					rval.User = Username.Trim();
					rval.Password = Password;
				}
				if(AuthSource.Trim().Length > 0) { rval.AuthSource = AuthSource.Trim(); }
				break;
			case MongoDbAuthentication.X509:
				rval.AuthMechanism = "MONGODB-X509";
				rval.AuthSource = "$external";
				rval.Tls = true;
				break;
		}

		if(Tls) { rval.Tls = true; }
		if(TlsInsecure) { rval.TlsInsecure = true; }
		if(TlsCAFile.Trim().Length > 0) { rval.TlsCAFile = TlsCAFile.Trim(); }
		if(TlsCertificateFile.Trim().Length > 0)
		{
			rval.TlsCertificateFile = TlsCertificateFile.Trim();
			if(TlsCertificatePassword.Length > 0) { rval.TlsCertificatePassword = TlsCertificatePassword; }
		}

		if(ReplicaSet.Trim().Length > 0) { rval.ReplicaSet = ReplicaSet.Trim(); }
		if(DirectConnection) { rval.DirectConnection = true; }
		if(ReadPreference != MongoDbReadPreference.PRIMARY)
		{
			rval.ReadPreference = ReadPreference switch
			{
				MongoDbReadPreference.PRIMARY_PREFERRED => "PrimaryPreferred",
				MongoDbReadPreference.SECONDARY => "Secondary",
				MongoDbReadPreference.SECONDARY_PREFERRED => "SecondaryPreferred",
				_ => "Nearest"
			};
		}
		if(WriteConcern.Trim().Length > 0) { rval.WriteConcern = WriteConcern.Trim(); }

		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>A URI becomes the keyword <c>Uri</c>; its user name and password become the keywords <c>User</c> and
	///          <c>Password</c>, unless they are given as keywords. Without the keyword <c>App Name</c> (and without
	///          <c>appName</c> in the URI), the application name is <see cref="DEFAULT_APPLICATION_NAME"/>. <see cref="ResultShape"/>,
	///          <see cref="SampleSize"/> and <see cref="AllowFileAccess"/> are added unless the connection string sets them.</remarks>
	protected override string _PrepareEnhancedConnectionString(string connectionString)
	{
		MongoDbConnectionStringBuilder rval = new(connectionString);

		if((rval.Uri.Length > 0) && (_SplitUserInfo(rval.Uri) is { User: not null } info))
		{
			rval.Uri = info.Uri;
			if(rval.User.Length == 0) { rval.User = info.User; }
			if((info.Password is not null) && (!rval.ContainsKey("Password"))) { rval.Password = info.Password; }
		}
		if((rval.AppName.Length == 0) && (!rval.Uri.Contains("appname=", StringComparison.OrdinalIgnoreCase))) { rval.AppName = DEFAULT_APPLICATION_NAME; }

		if(!rval.ContainsKey("Result Shape")) { rval.ResultShape = ResultShape; }
		if(!rval.ContainsKey("Schema Sample Size")) { rval.SchemaSampleSize = Math.Max(SampleSize, 1); }
		if(!rval.ContainsKey("Allow File Access")) { rval.AllowFileAccess = AllowFileAccess; }

		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Also removes the password from a URI.</remarks>
	protected override string? _RemoveSecrets(string? connectionString)
	{
		if(string.IsNullOrWhiteSpace(connectionString)) { return connectionString; }

		if(_SplitUserInfo(connectionString) is { } plain)
		{
			return ((plain.Password is null) ? connectionString : _JoinUserInfo(plain.Uri, plain.User));
		}

		try
		{
			MongoDbConnectionStringBuilder cs = new(connectionString);
			bool removed = false;

			if((cs.Uri.Length > 0) && (_SplitUserInfo(cs.Uri) is { Password: not null } info))
			{
				cs.Uri = _JoinUserInfo(info.Uri, info.User);
				removed = true;
			}
			foreach(string i in _SecretKeywords) { removed |= cs.Remove(i); }

			return (removed ? cs.ConnectionString : connectionString);
		}
		catch(ArgumentException) { return base._RemoveSecrets(connectionString); }
	}


	/// <inheritdoc/>
	/// <remarks>With <see cref="JavaScript"/>, JavaScript is enabled with variables that stay defined for the connection.</remarks>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		MongoDbConnection rval = new(connectionString);
		if(JavaScript) { rval.UseJavaScript(keepGlobals: true); }
		return rval;
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new MongoDbCatalog(this);
	}

}
