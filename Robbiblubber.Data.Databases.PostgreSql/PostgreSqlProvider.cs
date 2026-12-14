namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data.Common;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.RegularExpressions;

using Npgsql;

using NpgsqlSslMode = Npgsql.SslMode;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements a provider for PostgreSQL databases, with Npgsql.</summary>
/// <remarks><para>A connection works with one database (<see cref="Database"/>); the catalog shows the schemas of that
///          database. <see cref="ChangeDatabaseAsync"/> switches to another database.</para>
///          <para>Relative certificate paths are resolved against the directory of the connection file the provider belongs to,
///          so connection files can be moved together with their certificates.</para>
///          <para>Connection pooling is switched off, so the server session ends as soon as a connection is closed, and every
///          connection starts with a fresh session.</para>
///          <para>If <see cref="DbProviderBase.EnhancedConnectionString"/> is set, the other settings are ignored, except for
///          <see cref="StatementSavepoints"/>, which is a setting of the interpreter.</para>
///          <para>With <see cref="PostgreSqlAuthentication.ENTRA_ID"/> and <see cref="PostgreSqlAuthentication.AWS_IAM"/>, the
///          connections get their passwords from an implementation of <see cref="IPostgreSqlSignIn"/> in an add-on assembly
///          (<see cref="PostgreSqlSignIns"/>), through a data source of Npgsql.</para></remarks>
public sealed partial class PostgreSqlProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default port.</summary>
	public const int DEFAULT_PORT = 5432;

	/// <summary>Default application name.</summary>
	public const string DEFAULT_APPLICATION_NAME = "rqoon";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the statements that can change the current schema: they set or reset the search path, create, drop or
	///          rename a schema, or roll back.</summary>
	private static readonly Regex _SchemaPattern = new(@"\b(?:search_path|SCHEMA|RESET|DISCARD|ROLLBACK|ABORT)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Current schema of the main connection, NULL if it is not known.</summary>
	private volatile string? _CurrentSchema = null;

	/// <summary>Search path the server has last reported for the main connection (PostgreSQL 18 and later), NULL if none.</summary>
	private string? _ReportedSearchPath = null;

	/// <summary>Data source of the connections that sign in with <see cref="IPostgreSqlSignIn"/>, NULL for none.</summary>
	private NpgsqlDataSource? _DataSource = null;

	/// <summary>Connection string of <see cref="_DataSource"/>.</summary>
	private string? _DataSourceConnectionString = null;

	/// <summary>Lock of <see cref="_DataSource"/>.</summary>
	private readonly object _DataSourceLock = new();

	/// <summary>Main connection whose notifications are passed on, NULL for none.</summary>
	private NpgsqlConnection? _Listened = null;

	/// <summary>Number of statements that are being executed and take the notifications as their results.</summary>
	private int _Collecting = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal members                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database of the connection of the host (<c>current_database()</c>), NULL if the provider works on its own or
	///          has not been opened.</summary>
	/// <remarks>The connection string of a host is no connection string of Npgsql.</remarks>
	internal volatile string? _HostDatabase = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the connections get their passwords from <see cref="IPostgreSqlSignIn"/>.</summary>
	private bool _UsesSignIn
	{
		get { return string.IsNullOrWhiteSpace(EnhancedConnectionString) && ((Authentication == PostgreSqlAuthentication.ENTRA_ID) || (Authentication == PostgreSqlAuthentication.AWS_IAM)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the Npgsql SSL mode for an SSL mode.</summary>
	/// <param name="mode">SSL mode.</param>
	/// <returns>Returns the Npgsql SSL mode.</returns>
	private static NpgsqlSslMode _ToSslMode(PostgreSqlSslMode mode)
	{
		return mode switch
		{
			PostgreSqlSslMode.DISABLE => NpgsqlSslMode.Disable,
			PostgreSqlSslMode.ALLOW => NpgsqlSslMode.Allow,
			PostgreSqlSslMode.REQUIRE => NpgsqlSslMode.Require,
			PostgreSqlSslMode.VERIFY_CA => NpgsqlSslMode.VerifyCA,
			PostgreSqlSslMode.VERIFY_FULL => NpgsqlSslMode.VerifyFull,
			_ => NpgsqlSslMode.Prefer
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if Npgsql falls back to an unencrypted connection when the encrypted one fails.</summary>
	/// <returns>Returns TRUE for <c>SslMode=Prefer</c> (the default) and <c>Allow</c>, FALSE otherwise or if the connection
	///          string cannot be read.</returns>
	private bool _FallsBackToPlain()
	{
		try
		{
			return (new NpgsqlConnectionStringBuilder(ConnectionString).SslMode is Npgsql.SslMode.Prefer or Npgsql.SslMode.Allow);
		}
		catch(Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException) { return false; }
	}


	/// <summary>Sets the database: in <see cref="DbProviderBase.EnhancedConnectionString"/> if that is set, otherwise in
	///          <see cref="Database"/>.</summary>
	/// <param name="database">Name of the database.</param>
	/// <remarks>In the enhanced connection string, the other keywords keep their values (their names are written in lower
	///          case); synonyms of <c>Database</c> are replaced.</remarks>
	private void _SetDatabase(string database)
	{
		if(string.IsNullOrWhiteSpace(EnhancedConnectionString))
		{
			Database = database;
			return;
		}

		DbConnectionStringBuilder cs = new() { ConnectionString = EnhancedConnectionString };
		foreach(string i in cs.Keys.Cast<string>().Where(m => m.Trim().ToLowerInvariant() is "database" or "db").ToList()) { cs.Remove(i); }
		cs["Database"] = database;
		EnhancedConnectionString = cs.ConnectionString;
	}


	/// <summary>Sets the search path: in <see cref="DbProviderBase.EnhancedConnectionString"/> if that is set, otherwise in
	///          <see cref="SearchPath"/>.</summary>
	/// <param name="searchPath">Search path.</param>
	/// <remarks>In the enhanced connection string, the other keywords keep their values; synonyms of <c>Search Path</c> are
	///          replaced.</remarks>
	private void _SetSearchPath(string searchPath)
	{
		if(string.IsNullOrWhiteSpace(EnhancedConnectionString))
		{
			SearchPath = searchPath;
			return;
		}

		DbConnectionStringBuilder cs = new() { ConnectionString = EnhancedConnectionString };
		foreach(string i in cs.Keys.Cast<string>().Where(m => m.Replace(" ", string.Empty).ToLowerInvariant() == "searchpath").ToList()) { cs.Remove(i); }
		cs["Search Path"] = searchPath;
		EnhancedConnectionString = cs.ConnectionString;
	}


	/// <summary>Reads the current schema of a connection into <see cref="CurrentSchema"/>.</summary>
	/// <param name="connection">Main connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the schema has been read.</returns>
	/// <remarks>Errors are ignored and keep the schema known before, for example in a failed transaction, which rejects every
	///          query until it is rolled back.</remarks>
	private async Task _ReadCurrentSchemaAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		try
		{
			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = "SELECT current_schema()::text";
			object? value = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
			_CurrentSchema = (((value is null) || (value is DBNull)) ? null : Convert.ToString(value));
		}
		catch(Exception) {}
	}


	/// <summary>Gets the data source of the connections that sign in with <see cref="IPostgreSqlSignIn"/>.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="signIn">Implementation of the sign-in.</param>
	/// <returns>Returns the data source; it is created again when the connection string has changed.</returns>
	private NpgsqlDataSource _GetDataSource(string connectionString, IPostgreSqlSignIn signIn)
	{
		NpgsqlDataSource? old = null;
		try
		{
			lock(_DataSourceLock)
			{
				if((_DataSource is not null) && (_DataSourceConnectionString == connectionString)) { return _DataSource; }

				NpgsqlDataSourceBuilder b = new(connectionString);
				b.UsePasswordProvider(m => signIn.GetPasswordAsync(this, _RestoreEndpoint(m), CancellationToken.None).AsTask().GetAwaiter().GetResult(),
									  (m, n) => signIn.GetPasswordAsync(this, _RestoreEndpoint(m), n));
				old = _DataSource;
				_DataSource = b.Build();
				_DataSourceConnectionString = connectionString;
				return _DataSource;
			}
		}
		finally { old?.Dispose(); }
	}


	/// <summary>Gets if an exception of Npgsql wraps an error of the sign-in.</summary>
	/// <param name="ex">Exception.</param>
	/// <returns>Returns TRUE if the exception was thrown by the password provider of the sign-in.</returns>
	private bool _IsSignInError(NpgsqlException ex)
	{
		return (_UsesSignIn && (ex is not PostgresException) && (ex.InnerException is InvalidOperationException or NotSupportedException));
	}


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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the host name or IP address of the server.</summary>
	/// <remarks>A path starting with <c>/</c> is the directory of a Unix domain socket.</remarks>
	[DbSetting("postgresql:setting.host", "Host", Order = 100, Required = true, Description = "Host name or IP address of the server.")]
	public string Host
	{
		get; set;
	} = "localhost";


	/// <summary>Gets or sets the port of the server.</summary>
	[DbSetting("postgresql:setting.port", "Port", Order = 110)]
	public int Port
	{
		get; set;
	} = DEFAULT_PORT;


	/// <summary>Gets or sets the database.</summary>
	/// <remarks>Empty connects to the database with the name of the user, as PostgreSQL does.</remarks>
	[DbSetting("postgresql:setting.database", "Database", Order = 120, Description = "Empty connects to the database with the name of the user.")]
	public string Database
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the way the connection signs in.</summary>
	[DbSetting("postgresql:setting.authentication", "Sign-in", Order = 130)]
	public PostgreSqlAuthentication Authentication
	{
		get; set;
	} = PostgreSqlAuthentication.PASSWORD;


	/// <summary>Gets or sets the user name.</summary>
	/// <remarks>With <see cref="PostgreSqlAuthentication.KERBEROS"/>, empty uses the name of the Kerberos principal.</remarks>
	[DbSetting("postgresql:setting.username", "User", Order = 140)]
	public string Username
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password, for <see cref="PostgreSqlAuthentication.PASSWORD"/>.</summary>
	/// <remarks>Empty uses the password file of PostgreSQL (<c>pgpass.conf</c> or <c>.pgpass</c>), if there is one.</remarks>
	[DbSecret]
	[DbSetting("postgresql:setting.password", "Password", Order = 150)]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.PASSWORD)]
	public string Password
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if and how the connection uses SSL.</summary>
	[DbSetting("postgresql:setting.sslmode", "SSL", Order = 200)]
	public PostgreSqlSslMode SslMode
	{
		get; set;
	} = PostgreSqlSslMode.PREFER;


	/// <summary>Gets or sets the root certificate (PEM) the server certificate is checked against.</summary>
	/// <remarks>Empty uses the certificate store of the system. Only used with <see cref="PostgreSqlSslMode.VERIFY_CA"/> and
	///          <see cref="PostgreSqlSslMode.VERIFY_FULL"/>.</remarks>
	[DbSetting("postgresql:setting.rootcertificate", "Root certificate", Order = 210, Editor = DbSettingEditor.FILE,
			   Filter = "PEM|*.crt;*.pem;*.cer|*|*.*", Description = "Empty uses the certificate store of the system.")]
	[DbSettingCondition(nameof(SslMode), PostgreSqlSslMode.VERIFY_CA, PostgreSqlSslMode.VERIFY_FULL)]
	public string RootCertificate
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client certificate (PEM or PFX), for servers that require one.</summary>
	[DbSetting("postgresql:setting.clientcertificate", "Client certificate", Order = 220, Editor = DbSettingEditor.FILE,
			   Filter = "PEM, PFX|*.crt;*.pem;*.pfx;*.p12|*|*.*", Description = "Only for servers that require a client certificate.")]
	[DbSettingCondition(nameof(SslMode), PostgreSqlSslMode.DISABLE, Mode = DbSettingConditionMode.NOT_EQUALS)]
	public string ClientCertificate
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the private key of a PEM client certificate.</summary>
	[DbSetting("postgresql:setting.clientkey", "Client key", Order = 230, Editor = DbSettingEditor.FILE, Filter = "PEM|*.key;*.pem|*|*.*")]
	[DbSettingCondition(nameof(ClientCertificate), Mode = DbSettingConditionMode.NOT_EMPTY)]
	public string ClientKey
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password of the client key or of a PFX client certificate.</summary>
	[DbSecret]
	[DbSetting("postgresql:setting.clientkeypassword", "Client key password", Order = 240)]
	[DbSettingCondition(nameof(ClientCertificate), Mode = DbSettingConditionMode.NOT_EMPTY)]
	public string ClientKeyPassword
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the interpreter protects open transactions from errors with a savepoint per statement.</summary>
	/// <remarks><para>After an error, PostgreSQL rejects all further statements of the transaction until it is rolled back. With
	///          this setting, the interpreter sets a savepoint before each statement in an open transaction and rolls back to it
	///          after an error, so only the failed statement is undone and the transaction can go on, like
	///          <c>ON_ERROR_ROLLBACK</c> in psql.</para>
	///          <para>The default is TRUE. The client command <c>/savepoints on|off</c> switches it for a single
	///          interpreter.</para></remarks>
	[DbSetting("postgresql:setting.statementsavepoints", "Undo only the failed statement after an error in a transaction", Order = 800,
			   Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "Sets a savepoint before each statement in an open transaction. Without it, PostgreSQL rejects all further statements until the transaction is rolled back.")]
	public bool StatementSavepoints
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the search path, the schemas that are searched for unqualified names.</summary>
	/// <remarks>Empty uses the search path of the server or of the user.</remarks>
	[DbSetting("postgresql:setting.searchpath", "Search path", Order = 810, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Schemas separated by commas, for example sales, public. Empty uses the search path of the server.")]
	public string SearchPath
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the application name the server shows for the session, for example in <c>pg_stat_activity</c>.</summary>
	[DbSetting("postgresql:setting.applicationname", "Application name", Order = 820, Group = "databases:group.advanced", GroupText = "Advanced")]
	public string ApplicationName
	{
		get; set;
	} = DEFAULT_APPLICATION_NAME;


	/// <summary>Gets or sets the time in seconds to wait for a connection.</summary>
	[DbSetting("postgresql:setting.timeout", "Connection timeout (seconds)", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced")]
	public int Timeout
	{
		get; set;
	} = 15;


	/// <summary>Gets or sets the time in seconds a statement may run; 0 lets statements run without limit.</summary>
	/// <remarks>The default is 0: statements in the SQL window run until they end or are cancelled.</remarks>
	[DbSetting("postgresql:setting.commandtimeout", "Statement timeout (seconds)", Order = 840, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "0 lets statements run without limit.")]
	public int CommandTimeout
	{
		get; set;
	} = 0;


	/// <summary>Gets or sets how often in seconds an idle connection checks for notifications of <c>LISTEN</c>; 0 checks only when
	///          a statement is executed.</summary>
	/// <remarks><para>The check is the keepalive of Npgsql: a short message to the server, after which the notifications that
	///          have arrived are raised with <see cref="DbProviderBase.MessageReceived"/>. Without it, they arrive with the next
	///          statement.</para>
	///          <para>The default is 2 seconds. The keepalive keeps the session busy, so servers that suspend idle databases do not
	///          suspend them while a connection is open; 0 avoids that. A <c>Keepalive</c> in
	///          <see cref="DbProviderBase.EnhancedConnectionString"/> takes precedence.</para></remarks>
	[DbSetting("postgresql:setting.notificationinterval", "Check for notifications (seconds)", Order = 845, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "How often an idle connection asks for notifications of LISTEN. 0 shows them only with the next statement.")]
	public int NotificationInterval
	{
		get; set;
	} = 2;


	/// <summary>Gets or sets how the connection gets its token, for <see cref="PostgreSqlAuthentication.ENTRA_ID"/>.</summary>
	/// <remarks>The user is the name of the Entra user, group, managed identity or application in the server.</remarks>
	[DbSetting("postgresql:setting.entramode", "Entra ID sign-in", Order = 300, Group = "postgresql:group.cloud", GroupText = "Cloud sign-in")]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.ENTRA_ID)]
	public PostgreSqlEntraMode EntraMode
	{
		get; set;
	} = PostgreSqlEntraMode.DEFAULT;


	/// <summary>Gets or sets the tenant of Microsoft Entra ID (ID or domain), for <see cref="PostgreSqlAuthentication.ENTRA_ID"/>.</summary>
	/// <remarks>Empty uses the home tenant of the account; <see cref="PostgreSqlEntraMode.CLIENT_SECRET"/> needs it.</remarks>
	[DbSetting("postgresql:setting.entratenant", "Entra tenant", Order = 310, Group = "postgresql:group.cloud", GroupText = "Cloud sign-in",
			   Description = "Tenant ID or domain. Empty uses the home tenant of the account.")]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.ENTRA_ID)]
	public string EntraTenant
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client ID of the application in Microsoft Entra ID, for <see cref="PostgreSqlAuthentication.ENTRA_ID"/>.</summary>
	/// <remarks>Empty uses the application of the Azure tools for interactive sign-in and the device code;
	///          <see cref="PostgreSqlEntraMode.CLIENT_SECRET"/> needs it, <see cref="PostgreSqlEntraMode.DEFAULT"/> uses it as the
	///          client ID of a user-assigned managed identity.</remarks>
	[DbSetting("postgresql:setting.entraclientid", "Entra client ID", Order = 320, Group = "postgresql:group.cloud", GroupText = "Cloud sign-in",
			   Description = "Empty uses the application of the Azure tools. For a client secret, the ID of the application.")]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.ENTRA_ID)]
	public string EntraClientId
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client secret of the application in Microsoft Entra ID, for
	///          <see cref="PostgreSqlEntraMode.CLIENT_SECRET"/>.</summary>
	[DbSecret]
	[DbSetting("postgresql:setting.clientsecret", "Client secret", Order = 325, Required = true, Group = "postgresql:group.cloud", GroupText = "Cloud sign-in")]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.ENTRA_ID)]
	[DbSettingCondition(nameof(EntraMode), PostgreSqlEntraMode.CLIENT_SECRET)]
	public string ClientSecret
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the AWS region of the server, for <see cref="PostgreSqlAuthentication.AWS_IAM"/>.</summary>
	/// <remarks>Empty takes the region from the host name of RDS (<c>….eu-central-1.rds.amazonaws.com</c>).</remarks>
	[DbSetting("postgresql:setting.awsregion", "AWS region", Order = 330, Group = "postgresql:group.cloud", GroupText = "Cloud sign-in",
			   Description = "For example eu-central-1. Empty takes it from the host name.")]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.AWS_IAM)]
	public string AwsRegion
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the AWS profile of the credentials, for <see cref="PostgreSqlAuthentication.AWS_IAM"/>.</summary>
	/// <remarks>Empty uses the default credentials of AWS (environment variables, the default profile, SSO, the role of an EC2
	///          instance or a container).</remarks>
	[DbSetting("postgresql:setting.awsprofile", "AWS profile", Order = 340, Group = "postgresql:group.cloud", GroupText = "Cloud sign-in",
			   Description = "Profile of the AWS configuration. Empty uses the default credentials.")]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.AWS_IAM)]
	public string AwsProfile
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the Kerberos service name of the server, for <see cref="PostgreSqlAuthentication.KERBEROS"/>.</summary>
	[DbSetting("postgresql:setting.kerberosservice", "Kerberos service name", Order = 850, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Empty uses postgres.")]
	[DbSettingCondition(nameof(Authentication), PostgreSqlAuthentication.KERBEROS)]
	public string KerberosServiceName
	{
		get; set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits a search path into its entries.</summary>
	/// <param name="searchPath">Search path, for example <c>"$user", public</c>.</param>
	/// <returns>Returns the entries as they are written, without the spaces around them; quoted entries keep their quotes.</returns>
	public static IReadOnlyList<string> SplitSearchPath(string searchPath)
	{
		ArgumentNullException.ThrowIfNull(searchPath);

		List<string> rval = [];
		StringBuilder entry = new();
		bool quoted = false;
		foreach(char i in searchPath)
		{
			if(i == '"') { quoted = !quoted; }
			if((i == ',') && !quoted)
			{
				rval.Add(entry.ToString().Trim());
				entry.Clear();
				continue;
			}
			entry.Append(i);
		}
		rval.Add(entry.ToString().Trim());

		return rval.Where(m => m.Length > 0).ToList();
	}


	/// <summary>Gets the name of a schema that an entry of a search path stands for.</summary>
	/// <param name="entry">Entry, for example <c>Sales</c> or <c>"Sales"</c>.</param>
	/// <returns>Returns the name: quoted entries without their quotes, other entries in lower case, as PostgreSQL folds them.
	///          <c>$user</c> stays as it is.</returns>
	public static string GetSearchPathName(string entry)
	{
		ArgumentNullException.ThrowIfNull(entry);

		entry = entry.Trim();
		if((entry.Length >= 2) && entry.StartsWith('"') && entry.EndsWith('"')) { return entry[1..^1].Replace("\"\"", "\""); }
		return entry.ToLowerInvariant();
	}


	/// <summary>Gets the search path that makes a schema the default schema.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="searchPath">Search path of the connection.</param>
	/// <param name="currentSchema">Current schema of the connection, NULL if none.</param>
	/// <returns>Returns the search path: the schema first, then the entries of the search path without the schema and without the
	///          current schema, which the schema replaces; <c>public</c> and <c>$user</c> are always kept.</returns>
	/// <remarks>So setting the default schema twice does not collect schemas: <c>"$user", public</c> becomes
	///          <c>sales, "$user", public</c>, and with <c>hr</c> then <c>hr, "$user", public</c>.</remarks>
	/// <exception cref="ArgumentException">Thrown when the schema is empty.</exception>
	public static string GetSearchPathForSchema(string schema, string searchPath, string? currentSchema)
	{
		ArgumentException.ThrowIfNullOrEmpty(schema);
		ArgumentNullException.ThrowIfNull(searchPath);

		List<string> rval = [PostgreSqlCatalog._Quote(schema)];
		foreach(string i in SplitSearchPath(searchPath))
		{
			string name = GetSearchPathName(i);
			if(name == schema) { continue; }
			if((name == currentSchema) && (name != "public") && (name != "$user")) { continue; }
			rval.Add(i);
		}
		return string.Join(", ", rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Changes the search path of the connection, the schemas in which unqualified names are looked up; the first schema
	///          of it that exists is the default schema, in which unqualified names are created.</summary>
	/// <param name="searchPath">Search path, for example <c>sales, "$user", public</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the search path.</returns>
	/// <remarks><para>The search path is set in <see cref="SearchPath"/>, or in <see cref="DbProviderBase.EnhancedConnectionString"/>
	///          if that is set, so connections opened later get it. If the provider is open, it is set for the session of its
	///          connection (<c>set_config('search_path', …)</c>; the session is kept) and for the catalog connection, and
	///          <see cref="CurrentSchema"/> is read again. If the server rejects the search path, the provider keeps its
	///          settings.</para>
	///          <para>Schemas of the search path that do not exist are allowed; PostgreSQL skips them.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the search path is empty.</exception>
	/// <exception cref="NotSupportedException">Thrown when the provider is a guest.</exception>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open.</exception>
	public async Task ChangeSearchPathAsync(string searchPath, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(searchPath);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("postgresql:schema.error.guest".LookUp("The default schema of a connection of another provider cannot be set here."));
		}
		if((State == DbProviderState.OPEN) && (Transaction is not null))
		{
			throw new InvalidOperationException("postgresql:schema.error.transaction".LookUp("The default schema cannot be set while a transaction is open."));
		}

		searchPath = searchPath.Trim();
		string oldPath = SearchPath, oldEnhanced = EnhancedConnectionString;
		_SetSearchPath(searchPath);
		if(State != DbProviderState.OPEN) { return; }

		DbConnection connection = Connection;
		try
		{
			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = "SELECT set_config('search_path', @p, false)";
			DbParameter p = cmd.CreateParameter();
			p.ParameterName = "p";
			p.Value = searchPath;
			cmd.Parameters.Add(p);
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			SearchPath = oldPath;
			EnhancedConnectionString = oldEnhanced;
			throw;
		}

		await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
		if(_CreatedCatalog is PostgreSqlCatalog catalog) { await catalog._ChangeSearchPathAsync(searchPath, cancellationToken).ConfigureAwait(false); }
	}


	/// <summary>Switches the connection to another database of the server.</summary>
	/// <param name="database">Name of the database, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the database.</returns>
	/// <remarks><para>The database is set in <see cref="Database"/>, or in <see cref="DbProviderBase.EnhancedConnectionString"/> if
	///          that is set. If the provider is open, it is closed and opened again, so its connection, its session and its
	///          catalog belong to the database; the catalog is created again. If the database cannot be opened, the provider
	///          keeps its database and is opened again with it.</para>
	///          <para>Once the provider has been closed, cancelling does not stop the switch any more: closing it may cancel
	///          the operations of the catalog, such as the command of the explorer that switches.</para>
	///          <para>Switching to the database the provider works with does nothing.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open.</exception>
	public async Task ChangeDatabaseAsync(string database, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(database);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("postgresql:switch.error.guest".LookUp("The database of a connection of another provider cannot be switched here."));
		}
		if((State == DbProviderState.OPEN) && (Transaction is not null))
		{
			throw new InvalidOperationException("postgresql:switch.error.transaction".LookUp("The database cannot be switched while a transaction is open."));
		}

		string old = (new NpgsqlConnectionStringBuilder(ConnectionString).Database ?? string.Empty);
		if(old == database) { return; }

		string oldDatabase = Database, oldEnhanced = EnhancedConnectionString;
		_SetDatabase(database);
		if(State != DbProviderState.OPEN) { return; }

		cancellationToken.ThrowIfCancellationRequested();
		await CloseAsync().ConfigureAwait(false);
		try
		{
			await OpenAsync(CancellationToken.None).ConfigureAwait(false);
		}
		catch(Exception)
		{
			Database = oldDatabase;
			EnhancedConnectionString = oldEnhanced;
			try { await OpenAsync(CancellationToken.None).ConfigureAwait(false); }
			catch(Exception) {}
			throw;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>A client secret needs the tenant and the client ID of the application.</remarks>
	protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{
		if((Authentication != PostgreSqlAuthentication.ENTRA_ID) || (EntraMode != PostgreSqlEntraMode.CLIENT_SECRET)) { return; }

		if(EntraTenant.Trim().Length == 0)
		{
			issues.Add(new(nameof(EntraTenant), "postgresql:setting.error.tenant".LookUp("Please enter the tenant of the application.")));
		}
		if(EntraClientId.Trim().Length == 0)
		{
			issues.Add(new(nameof(EntraClientId), "postgresql:setting.error.clientid".LookUp("Please enter the client ID of the application.")));
		}
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _SecretKeywords
	{
		get { return ["Password", "SSL Password"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["Username", "User Name", "UserId", "User Id", "UID"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["Password", "PSW", "PWD"]; }
	}


	/// <inheritdoc/>
	/// <remarks>TRUE for password authentication and for an enhanced connection string; FALSE for Kerberos, Microsoft Entra ID
	///          and AWS IAM.</remarks>
	public override bool SupportsCredentials
	{
		get
		{
			return (base.SupportsCredentials && ((!string.IsNullOrWhiteSpace(EnhancedConnectionString)) || (Authentication == PostgreSqlAuthentication.PASSWORD)));
		}
	}


	/// <inheritdoc/>
	/// <remarks><para>A wrong password (28P01), a rejected user (28000, except a missing entry in <c>pg_hba.conf</c>, which other
	///          credentials do not fix) and a missing password the server asks for.</para>
	///          <para>With <c>SslMode=Prefer</c> or <c>Allow</c>, a missing entry in <c>pg_hba.conf</c> for an unencrypted
	///          connection counts too: Npgsql first connects with TLS, fails for the missing or wrong password and then tries
	///          without encryption, which <c>pg_hba.conf</c> rejects (<c>hostssl</c> only); only this last error is
	///          reported.</para></remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		if(exception is PostgresException pg)
		{
			if(pg.SqlState == PostgresErrorCodes.InvalidPassword) { return true; }
			if(pg.SqlState != PostgresErrorCodes.InvalidAuthorizationSpecification) { return false; }
			if(!pg.MessageText.Contains("pg_hba.conf", StringComparison.OrdinalIgnoreCase)) { return true; }
			return (pg.MessageText.Contains("no encryption", StringComparison.OrdinalIgnoreCase) && _FallsBackToPlain());
		}
		return ((exception is NpgsqlException) && exception.Message.Contains("No password has been provided", StringComparison.OrdinalIgnoreCase));
	}


	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		NpgsqlConnectionStringBuilder rval = new()
		{
			Host = Host.Trim(),
			Port = ((Port > 0) ? Port : DEFAULT_PORT),
			SslMode = _ToSslMode(SslMode),
			Pooling = false,
			Timeout = Math.Max(Timeout, 1),
			CommandTimeout = Math.Max(CommandTimeout, 0),
			IncludeErrorDetail = true,
			KeepAlive = Math.Max(NotificationInterval, 0)
		};

		if(Database.Trim().Length > 0) { rval.Database = Database.Trim(); }
		if(Username.Trim().Length > 0) { rval.Username = Username.Trim(); }
		if((Authentication == PostgreSqlAuthentication.PASSWORD) && (Password.Length > 0)) { rval.Password = Password; }
		if(RootCertificate.Trim().Length > 0) { rval.RootCertificate = _ResolvePath(RootCertificate); }
		if(ClientCertificate.Trim().Length > 0) { rval.SslCertificate = _ResolvePath(ClientCertificate); }
		if(ClientKey.Trim().Length > 0) { rval.SslKey = _ResolvePath(ClientKey); }
		if(ClientKeyPassword.Length > 0) { rval.SslPassword = ClientKeyPassword; }
		if(SearchPath.Trim().Length > 0) { rval.SearchPath = SearchPath.Trim(); }
		if(ApplicationName.Trim().Length > 0) { rval.ApplicationName = ApplicationName.Trim(); }
		if(KerberosServiceName.Trim().Length > 0) { rval.KerberosServiceName = KerberosServiceName.Trim(); }

		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Relative certificate paths are resolved like <see cref="RootCertificate"/>; everything else is used as it
	///          is. Error details are included and pooling is switched off, unless the connection string says otherwise.</remarks>
	protected override string _PrepareEnhancedConnectionString(string connectionString)
	{
		NpgsqlConnectionStringBuilder rval = new(connectionString);

		DbConnectionStringBuilder given = new() { ConnectionString = connectionString };
		if(!given.Keys.Cast<string>().Any(m => m.Replace(" ", string.Empty).StartsWith("IncludeErrorDetail", StringComparison.OrdinalIgnoreCase))) { rval.IncludeErrorDetail = true; }
		if(!given.Keys.Cast<string>().Any(m => m.Trim().Equals("Pooling", StringComparison.OrdinalIgnoreCase))) { rval.Pooling = false; }
		if(!given.Keys.Cast<string>().Any(m => m.Replace(" ", string.Empty).Equals("Keepalive", StringComparison.OrdinalIgnoreCase))) { rval.KeepAlive = Math.Max(NotificationInterval, 0); }
		if(!string.IsNullOrEmpty(rval.RootCertificate)) { rval.RootCertificate = _ResolvePath(rval.RootCertificate); }
		if(!string.IsNullOrEmpty(rval.SslCertificate)) { rval.SslCertificate = _ResolvePath(rval.SslCertificate); }
		if(!string.IsNullOrEmpty(rval.SslKey)) { rval.SslKey = _ResolvePath(rval.SslKey); }
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>With <see cref="PostgreSqlAuthentication.ENTRA_ID"/> and <see cref="PostgreSqlAuthentication.AWS_IAM"/> (and
	///          without <see cref="DbProviderBase.EnhancedConnectionString"/>), the connection is created by a data source that gets
	///          the password from <see cref="IPostgreSqlSignIn"/>.</remarks>
	/// <exception cref="NotSupportedException">Thrown when the add-on of the way of signing in is not installed.</exception>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		if(_UsesSignIn) { return _GetDataSource(connectionString, PostgreSqlSignIns.Get(Authentication)).CreateConnection(); }
		return new NpgsqlConnection(connectionString);
	}


	/// <inheritdoc/>
	/// <remarks>As guest, the database of the connection is read (<see cref="_HostDatabase"/>).</remarks>
	protected override async Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(HostProvider is null) { return; }

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT current_database()";
		_HostDatabase = Convert.ToString(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false));
	}


	/// <inheritdoc/>
	/// <remarks><para>Errors of the sign-in are thrown as they are, not wrapped by Npgsql.</para>
	///          <para>Notifications of the main connection that arrive while no statement is executed are raised with
	///          <see cref="DbProviderBase.MessageReceived"/> (<see cref="NotificationInterval"/>).</para></remarks>
	public override async Task OpenAsync(CancellationToken cancellationToken = default)
	{
		try { await base.OpenAsync(cancellationToken).ConfigureAwait(false); }
		catch(NpgsqlException ex) when (_IsSignInError(ex)) { ExceptionDispatchInfo.Throw(ex.InnerException!); }

		if((Connection is NpgsqlConnection connection) && (connection != _Listened))
		{
			if(_Listened is not null) { _Listened.Notification -= _Connection_Notification; }
			connection.Notification += _Connection_Notification;
			_Listened = connection;
		}

		_ReportedSearchPath = ((Connection as NpgsqlConnection)?.PostgresParameters.GetValueOrDefault("search_path"));
		_CurrentSchema = null;
		await _ReadCurrentSchemaAsync(Connection, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	/// <remarks>Errors of the sign-in are thrown as they are, not wrapped by Npgsql.</remarks>
	public override async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
	{
		try { return await base.OpenConnectionAsync(cancellationToken).ConfigureAwait(false); }
		catch(NpgsqlException ex) when (_IsSignInError(ex)) { ExceptionDispatchInfo.Throw(ex.InnerException!); throw; }
	}


	/// <inheritdoc/>
	/// <remarks>Also disposes of the data source of the sign-in.</remarks>
	public override async ValueTask DisposeAsync()
	{
		await base.DisposeAsync().ConfigureAwait(false);

		NpgsqlDataSource? source;
		lock(_DataSourceLock)
		{
			source = _DataSource;
			_DataSource = null;
			_DataSourceConnectionString = null;
		}
		if(source is not null) { await source.DisposeAsync().ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	/// <remarks>As guest, the capabilities that need Npgsql (<see cref="PostgreSqlCapabilities"/>) are not supported.</remarks>
	public override bool Supports(string capability)
	{
		return ((HostProvider is null) || (!PostgreSqlCapabilities._Npgsql.Contains(capability)));
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new PostgreSqlCatalog(this);
	}


	/// <inheritdoc/>
	/// <remarks>The current schema is read after the transaction has been rolled back, because the rollback also undoes
	///          <c>SET search_path</c>.</remarks>
	public override async Task RollbackAsync(CancellationToken cancellationToken = default)
	{
		await base.RollbackAsync(cancellationToken).ConfigureAwait(false);
		if(State == DbProviderState.OPEN) { await _ReadCurrentSchemaAsync(Connection, CancellationToken.None).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	/// <remarks>The schema is read when the provider is opened and again after statements that can change it
	///          (<see cref="ChangeSearchPathAsync"/>, <c>SET search_path</c>, schema changes, rollbacks; with PostgreSQL 18 and
	///          later also when the server reports another search path); NULL if the provider is not open or no schema of the
	///          search path exists.</remarks>
	[Ddn.Ignore]
	public override string? CurrentSchema
	{
		get { return ((State == DbProviderState.OPEN) ? _CurrentSchema : null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Begins a statement that takes the notifications as its results; they are not raised as events until
	///          <see cref="_EndCollecting"/>.</summary>
	internal void _BeginCollecting()
	{
		Interlocked.Increment(ref _Collecting);
	}


	/// <summary>Ends a statement that has taken the notifications as its results.</summary>
	internal void _EndCollecting()
	{
		Interlocked.Decrement(ref _Collecting);
	}


	/// <summary>Reads the current schema again after a statement, if the statement may have changed it.</summary>
	/// <param name="connection">Connection the statement has been executed on.</param>
	/// <param name="text">Text of the statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when <see cref="CurrentSchema"/> is up to date.</returns>
	/// <remarks>The schema is read if the statement looks like it changes the schema (<c>SET search_path</c>, <c>SET SCHEMA</c>,
	///          <c>set_config('search_path', …)</c>, <c>CREATE</c>/<c>DROP</c>/<c>ALTER SCHEMA</c>, <c>RESET</c>,
	///          <c>DISCARD</c>, <c>ROLLBACK</c>), or if the server reports another search path than before (PostgreSQL 18 and
	///          later report it, so changes inside functions are noticed as well). Statements on other connections than the main
	///          connection are ignored.</remarks>
	internal async Task _TrackSchemaAsync(DbConnection connection, string text, CancellationToken cancellationToken)
	{
		if((State != DbProviderState.OPEN) || (!ReferenceEquals(connection, Connection))) { return; }

		bool read = _SchemaPattern.IsMatch(text);
		if((connection is NpgsqlConnection npgsql) && npgsql.PostgresParameters.TryGetValue("search_path", out string? path) && (path != _ReportedSearchPath))
		{
			_ReportedSearchPath = path;
			read = true;
		}
		if(read) { await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Notification arrived on the main connection: outside a statement, it is raised with
	///          <see cref="DbProviderBase.MessageReceived"/>.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event is raised on the thread that reads from the connection, for example the timer of the keepalive.</remarks>
	private void _Connection_Notification(object? sender, NpgsqlNotificationEventArgs e)
	{
		if(Volatile.Read(ref _Collecting) > 0) { return; }

		_OnMessageReceived(new DbMessageEventArgs(new SqlMessage(null, SqlMessageSeverity.INFO, PostgreSqlInterpreter._GetNotificationText(e.Channel, e.Payload, e.PID))));
	}
}
