namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Text.RegularExpressions;

using global::Oracle.ManagedDataAccess.Client;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements a provider for Oracle databases, with ODP.NET (managed driver).</summary>
/// <remarks><para>The connection names the database by Easy Connect (<see cref="Host"/>, <see cref="Port"/>,
///          <see cref="ServiceName"/>), by a net service name of <c>tnsnames.ora</c> (<see cref="TnsAlias"/>) or by a connect
///          descriptor (<see cref="ConnectDescriptor"/>). Relative paths of <see cref="TnsAdmin"/> and <see cref="WalletLocation"/> are
///          resolved against the directory of the connection file.</para>
///          <para>Connection pooling is switched off, so the server session ends as soon as a connection is closed, and every
///          connection starts with a fresh session.</para>
///          <para>Everything except opening connections works with <see cref="DbConnection"/>, so the provider also works as guest
///          on the connection of another provider, such as ODBC; the parts that need ODP.NET are capabilities
///          (<see cref="OracleCapabilities"/>).</para>
///          <para>With the Oracle ODBC driver, the provider works around the driver: it rewrites statements outside of literals,
///          so stored PL/SQL objects and views are created with <c>EXECUTE IMMEDIATE</c> and positions of errors are mapped back
///          (<see cref="OracleInterpreter"/>); it reports no base tables, so they are taken from simple queries; it reports
///          errors only by message, so they are recognized by their <c>ORA-</c> number. Limits of the driver: it does not support
///          intervals (statements that read them fail), it reads <c>NUMBER</c> without precision as floating-point number (about 15
///          digits), it reads time stamps with time zone without offset, and its messages keep the help links.</para>
///          <para>ODP.NET binds parameters by position unless a command binds them by name. The provider switches binding by name
///          on for all commands of the process (<c>OracleConfiguration.BindByName</c>), because the catalog and the interpreter
///          name their parameters.</para>
///          <para>In a container database, <see cref="Container"/> switches every connection to a container after it has been
///          opened (<c>ALTER SESSION SET CONTAINER</c>); <see cref="ChangeContainerAsync"/> switches an open provider.</para></remarks>
public sealed partial class OracleProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default port of the listener.</summary>
	public const int DEFAULT_PORT = 1521;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of a net service name at the start of a line of <c>tnsnames.ora</c>.</summary>
	private static readonly Regex _AliasPattern = new(@"^([A-Za-z][A-Za-z0-9_.\-]*(?:\s*,\s*[A-Za-z][A-Za-z0-9_.\-]*)*)\s*=", RegexOptions.Multiline | RegexOptions.CultureInvariant);

	/// <summary>Pattern of a container name that needs no quotes.</summary>
	private static readonly Regex _PlainName = new(@"^[A-Za-z][A-Za-z0-9_$#]*$", RegexOptions.CultureInvariant);

	/// <summary>Pattern of a stored name that can be written without quotes.</summary>
	private static readonly Regex _PlainStoredName = new(@"^[A-Z][A-Z0-9_$#]*$", RegexOptions.CultureInvariant);

	/// <summary>Pattern of the statements that can change the current schema.</summary>
	private static readonly Regex _SchemaPattern = new(@"\b(?:CURRENT_SCHEMA|CONTAINER)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Current schema of the main connection, NULL if it is not known.</summary>
	private volatile string? _CurrentSchema = null;

	/// <summary>Error of the last attempt to set <see cref="Schema"/> on a new connection, NULL if it has worked.</summary>
	private volatile string? _SchemaError = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Initializes the class.</summary>
	/// <remarks>ODP.NET binds parameters by name (as the interpreter names them) and leaves out the help links of error
	///          messages.</remarks>
	static OracleProvider()
	{
		OracleConfiguration.BindByName = true;
		OracleConfiguration.SuppressErrorURL = true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the net service names of a <c>tnsnames.ora</c> file.</summary>
	/// <param name="text">Content of the file.</param>
	/// <returns>Returns the names in the order of the file, without duplicates.</returns>
	/// <remarks>A name is a word at the start of a line, followed by <c>=</c>; several names can share an entry, separated by
	///          commas. Comments (<c>#</c>) are ignored, and so are <c>IFILE</c> lines.</remarks>
	internal static IReadOnlyList<string> _ParseTnsNames(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		string clean = string.Join('\n', text.Replace("\r", string.Empty).Split('\n').Select(m => ((m.IndexOf('#') is int n and >= 0) ? m[..n] : m)));
		List<string> rval = [];
		int depth = 0, pos = 0;

		foreach(Match i in _AliasPattern.Matches(clean))
		{
			for(; pos < i.Index; pos++)
			{
				if(clean[pos] == '(') { depth++; }
				else if((clean[pos] == ')') && (depth > 0)) { depth--; }
			}
			if(depth > 0) { continue; }

			foreach(string j in i.Groups[1].Value.Split(',').Select(m => m.Trim()))
			{
				if(j.Equals("IFILE", StringComparison.OrdinalIgnoreCase)) { continue; }
				if(!rval.Contains(j, StringComparer.OrdinalIgnoreCase)) { rval.Add(j); }
			}
		}
		return rval;
	}


	/// <summary>Gets the statement that switches a session to a container.</summary>
	/// <param name="container">Name of the container, for example <c>FREEPDB1</c> or <c>CDB$ROOT</c>.</param>
	/// <returns>Returns the statement; a name of letters, digits, <c>_</c>, <c>$</c> and <c>#</c> is written in upper case
	///          without quotes, other names are quoted as they are.</returns>
	internal static string _GetContainerStatement(string container)
	{
		container = container.Trim();
		return "ALTER SESSION SET CONTAINER = " + (_PlainName.IsMatch(container) ? container.ToUpperInvariant() : ("\"" + container.Replace("\"", "\"\"") + "\""));
	}


	/// <summary>Gets the name of a schema as it is written in <see cref="Schema"/>.</summary>
	/// <param name="name">Name as the data dictionary stores it, for example <c>HR</c> or <c>Mixed</c>.</param>
	/// <returns>Returns the name without quotes if it is a plain name in upper case, otherwise in quotes.</returns>
	internal static string _GetSchemaSetting(string name)
	{
		return (_PlainStoredName.IsMatch(name) ? name : ("\"" + name.Replace("\"", "\"\"") + "\""));
	}


	/// <summary>Gets the name of a schema as the data dictionary stores it.</summary>
	/// <param name="setting">Name as it is written in <see cref="Schema"/>: a plain name in any case, or a name in quotes.</param>
	/// <returns>Returns the name: plain names in upper case, quoted names without their quotes.</returns>
	internal static string _GetSchemaName(string setting)
	{
		setting = setting.Trim();
		if((setting.Length >= 2) && setting.StartsWith('"') && setting.EndsWith('"')) { return setting[1..^1].Replace("\"\"", "\""); }
		return (_PlainName.IsMatch(setting) ? setting.ToUpperInvariant() : setting);
	}


	/// <summary>Gets the statement that sets the current schema of a session.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <returns>Returns the statement.</returns>
	internal static string _GetSchemaStatement(string name)
	{
		return ("ALTER SESSION SET CURRENT_SCHEMA = " + _GetSchemaSetting(name));
	}


	/// <summary>Gets the directories in which <c>tnsnames.ora</c> is looked for.</summary>
	/// <returns>Returns <c>TNS_ADMIN</c> and <c>ORACLE_HOME/network/admin</c> from the environment, the directory of the
	///          application and the current directory.</returns>
	internal static IEnumerable<string> _GetTnsDirectories()
	{
		if(Environment.GetEnvironmentVariable("TNS_ADMIN") is { Length: > 0 } tns) { yield return tns; }
		if(Environment.GetEnvironmentVariable("ORACLE_HOME") is { Length: > 0 } home) { yield return Path.Combine(home, "network", "admin"); }
		yield return AppContext.BaseDirectory;
		yield return Environment.CurrentDirectory;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a path.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the full path; an empty path is returned unchanged.</returns>
	private string _ResolvePath(string path)
	{
		path = path.Trim();
		if((path.Length == 0) || Path.IsPathRooted(path)) { return path; }

		string? dir = Path.GetDirectoryName(_ConnectionFile?.Path);
		return Path.GetFullPath(string.IsNullOrEmpty(dir) ? path : Path.Combine(dir, path));
	}


	/// <summary>Reads the current schema of a connection into <see cref="CurrentSchema"/>.</summary>
	/// <param name="connection">Main connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the schema has been read.</returns>
	/// <remarks>Errors are ignored and keep the schema known before.</remarks>
	private async Task _ReadCurrentSchemaAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		try
		{
			_CurrentSchema = OracleCatalog._String((await OracleCatalog._ReadAsync(connection, "SELECT SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA') FROM DUAL",
																				   cancellationToken).ConfigureAwait(false))[0][0]);
		}
		catch(Exception) {}
	}


	/// <summary>Gets the data source of the connection string.</summary>
	/// <returns>Returns the Easy Connect string, the alias or the descriptor without line breaks.</returns>
	private string _GetDataSource()
	{
		switch(ConnectionType)
		{
			case OracleConnectionType.TNS_ALIAS:
				return TnsAlias.Trim();
			case OracleConnectionType.DESCRIPTOR:
				return string.Join(' ', ConnectDescriptor.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(m => m.Trim()));
		}

		string host = Host.Trim();
		if(host.Contains(':') && (!host.StartsWith('['))) { host = "[" + host + "]"; }
		return "//" + host + ":" + ((Port > 0) ? Port : DEFAULT_PORT) + ((ServiceName.Trim().Length > 0) ? ("/" + ServiceName.Trim()) : string.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the net service names of the <c>tnsnames.ora</c> file that ODP.NET finds without <see cref="TnsAdmin"/>.</summary>
	/// <returns>Returns the names of the first <c>tnsnames.ora</c> in the directory of <c>TNS_ADMIN</c>,
	///          <c>ORACLE_HOME/network/admin</c>, the application directory or the current directory; an empty list if there is
	///          none.</returns>
	public static IReadOnlyList<string> GetTnsAliases()
	{
		foreach(string i in _GetTnsDirectories())
		{
			string file = Path.Combine(i, "tnsnames.ora");
			if(File.Exists(file)) { return _ParseTnsNames(File.ReadAllText(file)); }
		}
		return [];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets how the connection names the database.</summary>
	[DbSetting("oracle:setting.connectiontype", "Connect with", Order = 100)]
	public OracleConnectionType ConnectionType
	{
		get; set;
	} = OracleConnectionType.EASY_CONNECT;


	/// <summary>Gets or sets the host name or IP address of the listener, for <see cref="OracleConnectionType.EASY_CONNECT"/>.</summary>
	[DbSetting("oracle:setting.host", "Host", Order = 110, Required = true, Description = "Host name or IP address of the listener.")]
	[DbSettingCondition(nameof(ConnectionType), OracleConnectionType.EASY_CONNECT)]
	public string Host
	{
		get; set;
	} = "localhost";


	/// <summary>Gets or sets the port of the listener, for <see cref="OracleConnectionType.EASY_CONNECT"/>.</summary>
	[DbSetting("oracle:setting.port", "Port", Order = 120)]
	[DbSettingCondition(nameof(ConnectionType), OracleConnectionType.EASY_CONNECT)]
	public int Port
	{
		get; set;
	} = DEFAULT_PORT;


	/// <summary>Gets or sets the service name of the database, for <see cref="OracleConnectionType.EASY_CONNECT"/>.</summary>
	/// <remarks>Empty uses the default service of the listener. A database that is only known by its SID is reached with a
	///          descriptor (<c>CONNECT_DATA=(SID=…)</c>).</remarks>
	[DbSetting("oracle:setting.servicename", "Service name", Order = 130,
			   Description = "Service name of the database or pluggable database, for example FREEPDB1. For a SID, use a descriptor.")]
	[DbSettingCondition(nameof(ConnectionType), OracleConnectionType.EASY_CONNECT)]
	public string ServiceName
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the net service name (alias) of <c>tnsnames.ora</c>, for <see cref="OracleConnectionType.TNS_ALIAS"/>.</summary>
	[DbSetting("oracle:setting.tnsalias", "Net service name (TNS)", Order = 140, Required = true, Editor = DbSettingEditor.CHOICE, Choices = nameof(GetTnsAliases),
			   Description = "Alias of tnsnames.ora. The list shows the aliases of TNS_ADMIN, not those of the folder set below.")]
	[DbSettingCondition(nameof(ConnectionType), OracleConnectionType.TNS_ALIAS)]
	public string TnsAlias
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the connect descriptor, for <see cref="OracleConnectionType.DESCRIPTOR"/>.</summary>
	[DbSetting("oracle:setting.descriptor", "Descriptor", Order = 150, Required = true, Editor = DbSettingEditor.MULTILINE,
			   Description = "For example (DESCRIPTION=(ADDRESS=(PROTOCOL=TCP)(HOST=db)(PORT=1521))(CONNECT_DATA=(SID=ORCL))).")]
	[DbSettingCondition(nameof(ConnectionType), OracleConnectionType.DESCRIPTOR)]
	public string ConnectDescriptor
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the user name.</summary>
	[DbSetting("oracle:setting.username", "User", Order = 160)]
	public string Username
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password.</summary>
	[DbSecret]
	[DbSetting("oracle:setting.password", "Password", Order = 170)]
	public string Password
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the administrative privilege the connection signs in with.</summary>
	[DbSetting("oracle:setting.privilege", "Sign in as", Order = 180)]
	public OraclePrivilege Privilege
	{
		get; set;
	} = OraclePrivilege.NORMAL;


	/// <summary>Gets or sets the directory of <c>tnsnames.ora</c> and <c>sqlnet.ora</c>.</summary>
	/// <remarks>Empty uses the environment variable <c>TNS_ADMIN</c>, if it is set.</remarks>
	[DbSetting("oracle:setting.tnsadmin", "Configuration folder (TNS_ADMIN)", Order = 300, Editor = DbSettingEditor.DIRECTORY,
			   Group = "oracle:group.network", GroupText = "Network and wallet",
			   Description = "Folder of tnsnames.ora and sqlnet.ora. Empty uses the environment variable TNS_ADMIN.")]
	public string TnsAdmin
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the directory of the wallet, for TCPS connections and Autonomous Database.</summary>
	[DbSetting("oracle:setting.walletlocation", "Wallet folder", Order = 310, Editor = DbSettingEditor.DIRECTORY,
			   Group = "oracle:group.network", GroupText = "Network and wallet",
			   Description = "Folder of cwallet.sso, for TCPS and Autonomous Database. Empty uses the setting of sqlnet.ora.")]
	public string WalletLocation
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the SQL window shows the output of <c>DBMS_OUTPUT</c>.</summary>
	/// <remarks>The default is TRUE. <c>SET SERVEROUTPUT ON|OFF</c> switches it for a single interpreter.</remarks>
	[DbSetting("oracle:setting.serveroutput", "Show output of DBMS_OUTPUT", Order = 800, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "Like SET SERVEROUTPUT ON in SQL*Plus.")]
	public bool ServerOutput
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the container (pluggable database) the connections switch to, empty for the container of the
	///          service.</summary>
	/// <remarks>The connections are switched with <c>ALTER SESSION SET CONTAINER</c> after they have been opened, which needs a
	///          common user with the privilege <c>SET CONTAINER</c>. As guest on the connection of another provider, the setting
	///          is ignored.</remarks>
	[DbSetting("oracle:setting.container", "Container", Order = 810, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "Pluggable database or CDB$ROOT that the connection switches to. Empty uses the container of the service.")]
	public string Container
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the default schema of the connections, empty for the schema of the user.</summary>
	/// <remarks><para>The connections are switched with <c>ALTER SESSION SET CURRENT_SCHEMA</c> after they have been opened (after
	///          <see cref="Container"/>). Names without quotes are set in upper case, names in quotes as they are. As guest on the
	///          connection of another provider, the setting is ignored.</para>
	///          <para>If the schema cannot be set, for example because it does not exist in the container, the connection is
	///          opened anyway with the schema of the user, and a warning is raised with
	///          <see cref="DbProviderBase.MessageReceived"/>.</para></remarks>
	[DbSetting("oracle:setting.schema", "Default schema", Order = 815, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "Schema in which names without schema are looked up and created. Empty uses the schema of the user.")]
	public string Schema
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the time in seconds to wait for a connection.</summary>
	[DbSetting("oracle:setting.timeout", "Connection timeout (seconds)", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced")]
	public int Timeout
	{
		get; set;
	} = 15;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the default schema of the connection, in which names without schema are looked up and created.</summary>
	/// <param name="schema">Name of the schema as the data dictionary stores it, for example <c>HR</c>; empty for the schema of
	///                      the user.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the schema.</returns>
	/// <remarks><para>The schema is set in <see cref="Schema"/>, so connections opened later get it. If the provider is open, it is
	///          set for the session of its connection (<c>ALTER SESSION SET CURRENT_SCHEMA</c>; the session is kept) and for the
	///          catalog connection, and <see cref="CurrentSchema"/> is read again. If the server rejects the schema, the provider
	///          keeps its setting.</para>
	///          <para>Oracle does not check privileges when the schema is set, only when its objects are used.</para></remarks>
	/// <exception cref="NotSupportedException">Thrown when the provider is a guest.</exception>
	public async Task ChangeSchemaAsync(string schema, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(schema);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("oracle:schema.error.guest".LookUp("The default schema of a connection of another provider cannot be set here."));
		}

		string old = Schema;
		Schema = ((schema.Length == 0) ? string.Empty : _GetSchemaSetting(schema));
		if(State != DbProviderState.OPEN) { return; }

		DbConnection connection = Connection;
		string name = schema;
		try
		{
			if(name.Length == 0)
			{
				name = (OracleCatalog._String((await OracleCatalog._ReadAsync(connection, "SELECT SYS_CONTEXT('USERENV', 'SESSION_USER') FROM DUAL",
																			  cancellationToken).ConfigureAwait(false))[0][0]) ?? string.Empty);
			}
			await OracleCatalog._ExecuteAsync(connection, _GetSchemaStatement(name), cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			Schema = old;
			throw;
		}

		await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
		if(_CreatedCatalog is OracleCatalog catalog) { await catalog._ChangeSchemaAsync(_GetSchemaStatement(name), cancellationToken).ConfigureAwait(false); }
	}


	/// <summary>Switches the connection to another container of the container database.</summary>
	/// <param name="container">Name of the container, for example <c>FREEPDB1</c> or <c>CDB$ROOT</c>; empty switches back to
	///                         the container of the service. A name without quotes is set in upper case.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the container.</returns>
	/// <remarks><para>The container is set in <see cref="Container"/>. If the provider is open, it is closed and opened again,
	///          so its connection, its session and its catalog belong to the container; the catalog is created again. If the
	///          container cannot be opened, the provider keeps its container and is opened again with it.</para>
	///          <para>Once the provider has been closed, cancelling does not stop the switch any more.</para>
	///          <para>Switching to the container the provider works with does nothing.</para></remarks>
	/// <exception cref="NotSupportedException">Thrown when the provider is a guest.</exception>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open.</exception>
	public async Task ChangeContainerAsync(string container, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(container);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("oracle:switch.error.guest".LookUp("The container of a connection of another provider cannot be switched here."));
		}
		if((State == DbProviderState.OPEN) && (Transaction is not null))
		{
			throw new InvalidOperationException("oracle:switch.error.transaction".LookUp("The container cannot be switched while a transaction is open."));
		}

		container = container.Trim();
		if(_PlainName.IsMatch(container)) { container = container.ToUpperInvariant(); }
		if(container.Equals(Container.Trim(), StringComparison.OrdinalIgnoreCase)) { return; }

		string old = Container;
		Container = container;
		if(State != DbProviderState.OPEN) { return; }

		cancellationToken.ThrowIfCancellationRequested();
		await CloseAsync().ConfigureAwait(false);
		try
		{
			await OpenAsync(CancellationToken.None).ConfigureAwait(false);
		}
		catch(Exception)
		{
			Container = old;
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
		get { return ["Password", "Proxy Password"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["User Id", "UserId", "User", "UID"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["Password", "PWD"]; }
	}


	/// <inheritdoc/>
	/// <remarks>A wrong user name or password (ORA-01017) and a missing password (ORA-01005); the error is recognized by its
	///          number in the message, so it is recognized with every driver.</remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		if(HostProvider is not null) { return base.IsAuthenticationError(exception); }
		return OracleRecognizer._IsAuthenticationError(exception);
	}


	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		OracleConnectionStringBuilder rval = new()
		{
			DataSource = _GetDataSource(),
			Pooling = false,
			ConnectionTimeout = Math.Max(Timeout, 1)
		};

		if(Username.Trim().Length > 0) { rval.UserID = Username.Trim(); }
		if(Password.Length > 0) { rval.Password = Password; }
		if(Privilege != OraclePrivilege.NORMAL) { rval.DBAPrivilege = Privilege.ToString(); }
		if(TnsAdmin.Trim().Length > 0) { rval.TnsAdmin = _ResolvePath(TnsAdmin); }
		if(WalletLocation.Trim().Length > 0) { rval.WalletLocation = _ResolvePath(WalletLocation); }

		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Pooling is switched off unless the connection string says otherwise; relative paths of <c>Tns_Admin</c> and
	///          <c>Wallet_Location</c> are resolved like <see cref="TnsAdmin"/>.</remarks>
	protected override string _PrepareEnhancedConnectionString(string connectionString)
	{
		OracleConnectionStringBuilder rval = new(connectionString);
		DbConnectionStringBuilder given = new() { ConnectionString = connectionString };

		if(!given.Keys.Cast<string>().Any(m => m.Trim().Equals("Pooling", StringComparison.OrdinalIgnoreCase))) { rval.Pooling = false; }
		if(!string.IsNullOrEmpty(rval.TnsAdmin)) { rval.TnsAdmin = _ResolvePath(rval.TnsAdmin); }
		if(!string.IsNullOrEmpty(rval.WalletLocation)) { rval.WalletLocation = _ResolvePath(rval.WalletLocation); }
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		return new OracleConnection(connectionString);
	}


	/// <inheritdoc/>
	/// <remarks>Switches the connection to <see cref="Container"/> and then to <see cref="Schema"/>, if they are set and the
	///          provider is no guest. An error of the schema is kept for <see cref="_PrepareMainConnectionAsync"/> and does not
	///          stop the connection.</remarks>
	protected override async Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(HostProvider is not null) { return; }

		if(Container.Trim().Length > 0)
		{
			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = _GetContainerStatement(Container);
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}

		_SchemaError = null;
		if(Schema.Trim().Length == 0) { return; }
		try
		{
			await OracleCatalog._ExecuteAsync(connection, _GetSchemaStatement(_GetSchemaName(Schema)), cancellationToken).ConfigureAwait(false);
		}
		catch(DbException ex) { _SchemaError = ex.Message; }
	}


	/// <inheritdoc/>
	/// <remarks>Reads the current schema; if <see cref="Schema"/> could not be set, a warning is raised with
	///          <see cref="DbProviderBase.MessageReceived"/>.</remarks>
	protected override async Task _PrepareMainConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		await base._PrepareMainConnectionAsync(connection, cancellationToken).ConfigureAwait(false);

		_CurrentSchema = null;
		await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
		if((HostProvider is null) && (_SchemaError is string error))
		{
			_OnMessageReceived(new DbMessageEventArgs(new SqlMessage(null, SqlMessageSeverity.WARNING,
										 "oracle:schema.error.open".LookUp("The default schema $name could not be set: $message", ("name", Schema.Trim()), ("message", error)))));
		}
	}


	/// <inheritdoc/>
	/// <remarks>The schema is read when the provider is opened and again after statements that can change it
	///          (<see cref="ChangeSchemaAsync"/>, <c>ALTER SESSION SET CURRENT_SCHEMA</c> or <c>CONTAINER</c>); NULL if the provider
	///          is not open.</remarks>
	[Ddn.Ignore]
	public override string? CurrentSchema
	{
		get { return ((State == DbProviderState.OPEN) ? _CurrentSchema : null); }
	}


	/// <inheritdoc/>
	/// <remarks>As guest, the capabilities that need ODP.NET (<see cref="OracleCapabilities"/>) are not supported.</remarks>
	public override bool Supports(string capability)
	{
		return ((HostProvider is null) || (!OracleCapabilities._Native.Contains(capability)));
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new OracleCatalog(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the current schema again after a statement, if the statement may have changed it.</summary>
	/// <param name="connection">Connection the statement has been executed on.</param>
	/// <param name="text">Text of the statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when <see cref="CurrentSchema"/> is up to date.</returns>
	/// <remarks>The schema is read if the statement names <c>CURRENT_SCHEMA</c> or <c>CONTAINER</c>, for example
	///          <c>ALTER SESSION SET CURRENT_SCHEMA = hr</c> or a PL/SQL block that executes it. Statements on other connections
	///          than the main connection are ignored.</remarks>
	internal async Task _TrackSchemaAsync(DbConnection connection, string text, CancellationToken cancellationToken)
	{
		if((State != DbProviderState.OPEN) || (!ReferenceEquals(connection, Connection)) || (!_SchemaPattern.IsMatch(text))) { return; }
		await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
	}
}
