namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;
using System.Runtime.ExceptionServices;

using Microsoft.Data.SqlClient;

using Robbiblubber.Localization;



/// <summary>This class implements a provider for Microsoft SQL Server, Azure SQL Database and Azure SQL Managed Instance, with
///          Microsoft.Data.SqlClient.</summary>
/// <remarks><para>The connection names the server by <see cref="Server"/>, which can hold a named instance (<c>host\instance</c>)
///          or a port (<c>host,1433</c>), and starts in <see cref="Database"/>; <c>USE</c> switches the database of the
///          connection, within the same server session; <see cref="ChangeDatabaseAsync"/> opens the connection again with
///          another database, which also works with Azure SQL Database.</para>
///          <para>SqlClient encrypts connections by default and checks the certificate of the server. Local servers often have a
///          self-signed certificate; they are reached with <see cref="TrustServerCertificate"/> or with
///          <see cref="SqlServerEncryption.OPTIONAL"/>.</para>
///          <para>Connection pooling is switched off, so the server session ends as soon as a connection is closed, and every
///          connection starts with a fresh session.</para>
///          <para>Everything except opening connections works with <see cref="DbConnection"/>, so the provider also works as guest
///          on the connection of another provider, such as ODBC; the parts that need SqlClient are capabilities
///          (<see cref="SqlServerCapabilities"/>).</para>
///          <para>With <see cref="SqlServerAuthentication.ENTRA_ID"/>, the connections get their access tokens from an implementation
///          of <see cref="ISqlServerSignIn"/> in an add-on assembly (<see cref="SqlServerSignIns"/>), through
///          <see cref="SqlConnection.AccessTokenCallback"/>; the provider itself needs no Azure packages.</para></remarks>
public sealed partial class SqlServerProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default application name.</summary>
	public const string DEFAULT_APPLICATION_NAME = "rqoon";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an exception is an error of the sign-in that other credentials may fix.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE for error 18456 (login failed) of SqlClient and for the SQL state 28000 (invalid authorization) of
	///          other drivers, in the exception or its inner exceptions.</returns>
	internal static bool _IsLoginError(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if((i is SqlException s) && s.Errors.Cast<SqlError>().Any(m => m.Number == 18456)) { return true; }
			if((i is DbException d) && (d.SqlState == "28000")) { return true; }
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the connections get their access tokens from <see cref="ISqlServerSignIn"/>.</summary>
	private bool _UsesSignIn
	{
		get { return (string.IsNullOrWhiteSpace(EnhancedConnectionString) && (Authentication == SqlServerAuthentication.ENTRA_ID)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the server: host name or IP address, optionally with the name of an instance
	///          (<c>host\instance</c>) or a port (<c>host,1433</c>).</summary>
	[DbSetting("sqlserver:setting.server", "Server", Order = 100, Required = true,
			   Description = "Host name or IP address, with a named instance (host\\instance) or a port (host,1433) if needed.")]
	public string Server
	{
		get; set;
	} = "localhost";


	/// <summary>Gets or sets the database the connection starts in, empty for the default database of the login.</summary>
	[DbSetting("sqlserver:setting.database", "Database", Order = 110, Description = "Empty connects to the default database of the login.")]
	public string Database
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets how the connection signs in.</summary>
	[DbSetting("sqlserver:setting.authentication", "Sign-in", Order = 120)]
	public SqlServerAuthentication Authentication
	{
		get; set;
	} = SqlServerAuthentication.SQL_SERVER;


	/// <summary>Gets or sets the login name, for <see cref="SqlServerAuthentication.SQL_SERVER"/>.</summary>
	/// <remarks>With <see cref="SqlServerAuthentication.ENTRA_ID"/>, it is not sent; interactive sign-in suggests it as the
	///          account (<see cref="SqlServerEntraMode.INTERACTIVE"/>). It applies to these two cases only
	///          (<see cref="_IsApplicable"/>).</remarks>
	[DbSetting("sqlserver:setting.username", "Login", Order = 130)]
	public string Username
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password, for <see cref="SqlServerAuthentication.SQL_SERVER"/>.</summary>
	[DbSecret]
	[DbSetting("sqlserver:setting.password", "Password", Order = 140)]
	[DbSettingCondition(nameof(Authentication), SqlServerAuthentication.SQL_SERVER)]
	public string Password
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets how the connection is encrypted.</summary>
	[DbSetting("sqlserver:setting.encrypt", "Encryption", Order = 200, Group = "sqlserver:group.security", GroupText = "Encryption",
			   Description = "Mandatory and Strict encrypt the connection and check the certificate of the server.")]
	public SqlServerEncryption Encrypt
	{
		get; set;
	} = SqlServerEncryption.MANDATORY;


	/// <summary>Gets or sets if the certificate of the server is accepted without being checked.</summary>
	/// <remarks>Needed for servers with a self-signed certificate, for example a local installation or a container. It does not
	///          apply to <see cref="SqlServerEncryption.STRICT"/>.</remarks>
	[DbSetting("sqlserver:setting.trustservercertificate", "Trust the server certificate", Order = 210, Group = "sqlserver:group.security", GroupText = "Encryption",
			   Description = "Accepts a self-signed certificate, for example of a local server or a container. The connection is still encrypted.")]
	[DbSettingCondition(nameof(Encrypt), SqlServerEncryption.STRICT, Mode = DbSettingConditionMode.NOT_EQUALS)]
	public bool TrustServerCertificate
	{
		get; set;
	} = false;


	/// <summary>Gets or sets how the connection gets its token, for <see cref="SqlServerAuthentication.ENTRA_ID"/>.</summary>
	/// <remarks>The token names the Entra user, group, managed identity or application; it needs a login or a contained user
	///          in the server (<c>CREATE USER ... FROM EXTERNAL PROVIDER</c>).</remarks>
	[DbSetting("sqlserver:setting.entramode", "Entra ID sign-in", Order = 300, Group = "sqlserver:group.cloud", GroupText = "Cloud sign-in")]
	[DbSettingCondition(nameof(Authentication), SqlServerAuthentication.ENTRA_ID)]
	public SqlServerEntraMode EntraMode
	{
		get; set;
	} = SqlServerEntraMode.DEFAULT;


	/// <summary>Gets or sets the tenant of Microsoft Entra ID (ID or domain), for <see cref="SqlServerAuthentication.ENTRA_ID"/>.</summary>
	/// <remarks>Empty uses the tenant that the server names, otherwise the home tenant of the account;
	///          <see cref="SqlServerEntraMode.CLIENT_SECRET"/> needs it unless the server names one.</remarks>
	[DbSetting("sqlserver:setting.entratenant", "Entra tenant", Order = 310, Group = "sqlserver:group.cloud", GroupText = "Cloud sign-in",
			   Description = "Tenant ID or domain. Empty uses the tenant of the server.")]
	[DbSettingCondition(nameof(Authentication), SqlServerAuthentication.ENTRA_ID)]
	public string EntraTenant
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client ID of the application in Microsoft Entra ID, for <see cref="SqlServerAuthentication.ENTRA_ID"/>.</summary>
	/// <remarks>Empty uses the application of the Azure tools for interactive sign-in and the device code;
	///          <see cref="SqlServerEntraMode.CLIENT_SECRET"/> needs it, <see cref="SqlServerEntraMode.DEFAULT"/> uses it as the
	///          client ID of a user-assigned managed identity.</remarks>
	[DbSetting("sqlserver:setting.entraclientid", "Entra client ID", Order = 320, Group = "sqlserver:group.cloud", GroupText = "Cloud sign-in",
			   Description = "Empty uses the application of the Azure tools. For a client secret, the ID of the application.")]
	[DbSettingCondition(nameof(Authentication), SqlServerAuthentication.ENTRA_ID)]
	public string EntraClientId
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client secret of the application in Microsoft Entra ID, for
	///          <see cref="SqlServerEntraMode.CLIENT_SECRET"/>.</summary>
	[DbSecret]
	[DbSetting("sqlserver:setting.clientsecret", "Client secret", Order = 330, Required = true, Group = "sqlserver:group.cloud", GroupText = "Cloud sign-in")]
	[DbSettingCondition(nameof(Authentication), SqlServerAuthentication.ENTRA_ID)]
	[DbSettingCondition(nameof(EntraMode), SqlServerEntraMode.CLIENT_SECRET)]
	public string ClientSecret
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the application name that the server shows for the sessions.</summary>
	[DbSetting("sqlserver:setting.applicationname", "Application name", Order = 800, Group = "databases:group.advanced", GroupText = "Advanced")]
	public string ApplicationName
	{
		get; set;
	} = DEFAULT_APPLICATION_NAME;


	/// <summary>Gets or sets if the connection only reads (<c>ApplicationIntent=ReadOnly</c>), for readable secondary replicas.</summary>
	[DbSetting("sqlserver:setting.readonlyintent", "Read-only intent", Order = 810, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Connects to a readable secondary replica of an availability group, if the listener routes there.")]
	public bool ReadOnlyIntent
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the connection tries all addresses of the server at once, for availability groups over several
	///          subnets.</summary>
	[DbSetting("sqlserver:setting.multisubnetfailover", "Multi-subnet failover", Order = 820, Group = "databases:group.advanced", GroupText = "Advanced")]
	public bool MultiSubnetFailover
	{
		get; set;
	} = false;


	/// <summary>Gets or sets the time in seconds to wait for a connection.</summary>
	[DbSetting("sqlserver:setting.timeout", "Connection timeout (seconds)", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced")]
	public int Timeout
	{
		get; set;
	} = 15;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Forgets the transaction of the provider after the server has ended it on its own.</summary>
	/// <param name="committed">Determines if the server has committed the transaction; FALSE if it has rolled it back.</param>
	/// <returns>Returns TRUE if a transaction has been forgotten.</returns>
	internal Task<bool> _ServerEndedTransactionAsync(bool committed)
	{
		return _EndTransactionAsync(committed);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the database: in <see cref="DbProviderBase.EnhancedConnectionString"/> if that is set, otherwise in
	///          <see cref="Database"/>.</summary>
	/// <param name="database">Name of the database.</param>
	/// <remarks>In the enhanced connection string, the other keywords keep their values; synonyms of <c>Database</c>
	///          (<c>Initial Catalog</c>) are replaced.</remarks>
	private void _SetDatabase(string database)
	{
		if(string.IsNullOrWhiteSpace(EnhancedConnectionString))
		{
			Database = database;
			return;
		}

		DbConnectionStringBuilder cs = new() { ConnectionString = EnhancedConnectionString };
		foreach(string i in cs.Keys.Cast<string>().Where(m => m.Trim().ToLowerInvariant() is "database" or "initial catalog").ToList()) { cs.Remove(i); }
		cs["Database"] = database;
		EnhancedConnectionString = cs.ConnectionString;
	}



	/// <summary>Gets if an exception of SqlClient wraps an error of the sign-in.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE if the connections sign in with <see cref="ISqlServerSignIn"/> and the inner exception is an error of
	///          the sign-in.</returns>
	private bool _IsSignInError(SqlException exception)
	{
		return (_UsesSignIn && (exception.InnerException is InvalidOperationException or NotSupportedException));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Switches the connection to another database of the server.</summary>
	/// <param name="database">Name of the database, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the database.</returns>
	/// <remarks><para>The database is set in <see cref="Database"/>, or in <see cref="DbProviderBase.EnhancedConnectionString"/> if
	///          that is set. If the provider is open, it is closed and opened again, so its connection, its session and its
	///          catalog belong to the database; the catalog is created again, and temporary tables and session settings of the
	///          old session are gone. If the database cannot be opened, the provider keeps its database and is opened again
	///          with it.</para>
	///          <para>Once the provider has been closed, cancelling does not stop the switch any more.</para>
	///          <para>Switching to the database the connection works with does nothing; after <c>USE</c>, that is the database
	///          of <c>USE</c>.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	/// <exception cref="NotSupportedException">Thrown when the provider is guest of another provider.</exception>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open.</exception>
	public async Task ChangeDatabaseAsync(string database, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(database);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("sqlserver:switch.error.guest".LookUp("The database of a connection of another provider cannot be switched here."));
		}
		if((State == DbProviderState.OPEN) && (Transaction is not null))
		{
			throw new InvalidOperationException("sqlserver:switch.error.transaction".LookUp("The database cannot be switched while a transaction is open."));
		}

		string current = ((State == DbProviderState.OPEN) ? Connection.Database : new SqlConnectionStringBuilder(ConnectionString).InitialCatalog);
		if(string.Equals(current, database, StringComparison.OrdinalIgnoreCase)) { return; }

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
	protected override IReadOnlyList<string> _SecretKeywords
	{
		get { return ["Password", "PWD"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["User ID", "UID", "User", "UserID", "User Id"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["Password", "PWD"]; }
	}


	/// <inheritdoc/>
	/// <remarks><see cref="Username"/> applies to <see cref="SqlServerAuthentication.SQL_SERVER"/> and to the interactive sign-in
	///          with Microsoft Entra ID, where it is the suggested account.</remarks>
	protected override bool _IsApplicable(DbProviderSetting setting)
	{
		if(setting.Name == nameof(Username))
		{
			return ((Authentication == SqlServerAuthentication.SQL_SERVER) ||
					((Authentication == SqlServerAuthentication.ENTRA_ID) && (EntraMode == SqlServerEntraMode.INTERACTIVE)));
		}
		return base._IsApplicable(setting);
	}


	/// <inheritdoc/>
	/// <remarks>A client secret needs the client ID of the application.</remarks>
	protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{
		if((Authentication == SqlServerAuthentication.ENTRA_ID) && (EntraMode == SqlServerEntraMode.CLIENT_SECRET) && (EntraClientId.Trim().Length == 0))
		{
			issues.Add(new(nameof(EntraClientId), "sqlserver:setting.error.clientid".LookUp("Please enter the client ID of the application.")));
		}
	}


	/// <inheritdoc/>
	/// <remarks>Credentials are asked for with <see cref="SqlServerAuthentication.SQL_SERVER"/> and with an enhanced connection
	///          string; Windows authentication has none, and Microsoft Entra ID signs in with tokens.</remarks>
	public override bool SupportsCredentials
	{
		get
		{
			return (base.SupportsCredentials && ((!string.IsNullOrWhiteSpace(EnhancedConnectionString)) || (Authentication == SqlServerAuthentication.SQL_SERVER)));
		}
	}


	/// <inheritdoc/>
	/// <remarks>Login failed (18456); with other drivers, the SQL state 28000.</remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		if(HostProvider is not null) { return base.IsAuthenticationError(exception); }
		return _IsLoginError(exception);
	}


	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		SqlConnectionStringBuilder rval = new()
		{
			DataSource = Server.Trim(),
			Pooling = false,
			ConnectTimeout = Math.Max(Timeout, 1),
			Encrypt = Encrypt switch
			{
				SqlServerEncryption.OPTIONAL => SqlConnectionEncryptOption.Optional,
				SqlServerEncryption.STRICT => SqlConnectionEncryptOption.Strict,
				_ => SqlConnectionEncryptOption.Mandatory
			},
			TrustServerCertificate = TrustServerCertificate,
			ApplicationName = ((ApplicationName.Trim().Length > 0) ? ApplicationName.Trim() : DEFAULT_APPLICATION_NAME)
		};

		if(Database.Trim().Length > 0) { rval.InitialCatalog = Database.Trim(); }
		if(Authentication == SqlServerAuthentication.WINDOWS) { rval.IntegratedSecurity = true; }
		else if(Authentication == SqlServerAuthentication.SQL_SERVER)
		{
			if(Username.Trim().Length > 0) { rval.UserID = Username.Trim(); }
			if(Password.Length > 0) { rval.Password = Password; }
		}
		if(ReadOnlyIntent) { rval.ApplicationIntent = ApplicationIntent.ReadOnly; }
		if(MultiSubnetFailover) { rval.MultiSubnetFailover = true; }

		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Pooling is switched off unless the connection string says otherwise.</remarks>
	protected override string _PrepareEnhancedConnectionString(string connectionString)
	{
		SqlConnectionStringBuilder rval = new(connectionString);
		DbConnectionStringBuilder given = new() { ConnectionString = connectionString };

		if(!given.Keys.Cast<string>().Any(m => m.Trim().Equals("Pooling", StringComparison.OrdinalIgnoreCase))) { rval.Pooling = false; }
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>With <see cref="SqlServerAuthentication.ENTRA_ID"/> (and without an enhanced connection string), the connection
	///          gets its access token from <see cref="ISqlServerSignIn"/>; errors of the sign-in are thrown as they are when the
	///          connection is opened.</remarks>
	/// <exception cref="NotSupportedException">Thrown when the add-on of the sign-in is not installed.</exception>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		SqlConnection rval = new(connectionString);
		if(_UsesSignIn)
		{
			ISqlServerSignIn signIn = SqlServerSignIns.Get(Authentication);
			rval.AccessTokenCallback = (p, ct) => signIn.GetTokenAsync(this, p.Resource, p.Authority, ct).AsTask();
		}
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Errors of the sign-in with <see cref="ISqlServerSignIn"/> are thrown as they are, not wrapped by SqlClient.</remarks>
	public override async Task OpenAsync(CancellationToken cancellationToken = default)
	{
		try { await base.OpenAsync(cancellationToken).ConfigureAwait(false); }
		catch(SqlException ex) when (_IsSignInError(ex)) { ExceptionDispatchInfo.Throw(ex.InnerException!); }
	}


	/// <inheritdoc/>
	/// <remarks>Errors of the sign-in with <see cref="ISqlServerSignIn"/> are thrown as they are, not wrapped by SqlClient.</remarks>
	public override async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
	{
		try { return await base.OpenConnectionAsync(cancellationToken).ConfigureAwait(false); }
		catch(SqlException ex) when (_IsSignInError(ex)) { ExceptionDispatchInfo.Throw(ex.InnerException!); throw; }
	}


	/// <inheritdoc/>
	/// <remarks>As guest, the capabilities that need SqlClient (<see cref="SqlServerCapabilities"/>) are not supported.</remarks>
	public override bool Supports(string capability)
	{
		return ((HostProvider is null) || (!SqlServerCapabilities._Native.Contains(capability)));
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new SqlServerCatalog(this);
	}
}
