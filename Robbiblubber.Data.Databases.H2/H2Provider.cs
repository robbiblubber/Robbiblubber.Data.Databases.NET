namespace Robbiblubber.Data.Databases.H2;

using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements the provider for H2 databases.</summary>
/// <remarks><para>H2 is a Java database. The provider starts the Java host of <c>Robbiblubber.Data.Remote</c> (see
///          <see cref="JdbcProviderBase"/>) and lets it open the database with the H2 driver, which is not delivered with the
///          provider: <c>h2.jar</c> (H2 2.x) is copied into the <c>drivers</c> directory next to <c>rqhost.jar</c>.</para>
///          <para>The database is a file (<see cref="H2ConnectionMode.FILE"/>), a database on an H2 server
///          (<see cref="H2ConnectionMode.SERVER"/>), an in-memory database of the host (<see cref="H2ConnectionMode.MEMORY"/>)
///          or given by a JDBC URL (<see cref="H2ConnectionMode.URL"/>). A file opened by the host is locked for other
///          programs, unless all of them open it with <c>AUTO_SERVER=TRUE</c> (<see cref="Options"/>).</para>
///          <para>Catalog (<see cref="H2Catalog"/>), language (<see cref="H2Language"/>) and interpreter
///          (<see cref="H2Interpreter"/>) are the ones of H2; the provider does not recognize other databases
///          (<see cref="TreatAs"/>). As guest of the JDBC provider or of robbiblubber.org Remote, recognized by
///          <see cref="H2Recognizer"/>, the provider supplies the same catalog, language and interpreter.</para></remarks>
public sealed class H2Provider: JdbcProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default port of H2 servers.</summary>
	public const int DEFAULT_PORT = 9092;

	/// <summary>File name of the H2 driver in the <c>drivers</c> directory.</summary>
	public const string DRIVER_JAR = "h2.jar";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Extensions of H2 database files, longest first.</summary>
	private static readonly string[] _FILE_EXTENSIONS = [".mv.db", ".h2.db"];

	/// <summary>Pattern of a name that needs no quotes in a setting.</summary>
	private static readonly Regex _PlainName = new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

	/// <summary>Pattern of a stored name that can be written without quotes.</summary>
	private static readonly Regex _PlainStoredName = new(@"^[A-Z_][A-Z0-9_]*$", RegexOptions.CultureInvariant);

	/// <summary>Pattern of the statements that can change the current schema: <c>SET SCHEMA</c>, <c>CREATE</c>/<c>DROP</c>/
	///          <c>ALTER SCHEMA</c>.</summary>
	private static readonly Regex _SchemaPattern = new(@"\bSCHEMA\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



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

	/// <summary>Creates a new instance of this class.</summary>
	public H2Provider(): base()
	{
		Username = "sa";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of a database file as H2 expects it: absolute, without extension and with forward slashes.</summary>
	/// <param name="file">File, with or without the extension <c>.mv.db</c>.</param>
	/// <returns>Returns the path.</returns>
	internal static string _GetDatabasePath(string file)
	{
		string rval = Path.GetFullPath(file.Trim());
		foreach(string i in _FILE_EXTENSIONS)
		{
			if(rval.EndsWith(i, StringComparison.OrdinalIgnoreCase))
			{
				rval = rval[..^i.Length];
				break;
			}
		}
		return rval.Replace('\\', '/');
	}


	/// <summary>Gets the major version of an H2 version text.</summary>
	/// <param name="version">Version, for example <c>2.3.232 (2024-08-11)</c>.</param>
	/// <returns>Returns the major version, NULL if the text does not start with a number.</returns>
	internal static int? _GetMajorVersion(string? version)
	{
		string v = (version ?? string.Empty).Trim();
		int n = 0;
		while((n < v.Length) && char.IsAsciiDigit(v[n])) { n++; }

		return ((n == 0) ? null : int.Parse(v[..n], CultureInfo.InvariantCulture));
	}



	/// <summary>Gets the name of a schema as it is written in <see cref="Schema"/>.</summary>
	/// <param name="name">Name as H2 stores it, for example <c>SALES</c> or <c>Mixed</c>.</param>
	/// <returns>Returns the name without quotes if it is a plain name in upper case, otherwise in quotes.</returns>
	internal static string _GetSchemaSetting(string name)
	{
		return (_PlainStoredName.IsMatch(name) ? name : ("\"" + name.Replace("\"", "\"\"") + "\""));
	}


	/// <summary>Gets the name of a schema as H2 stores it.</summary>
	/// <param name="setting">Name as it is written in <see cref="Schema"/>: a plain name in any case, or a name in quotes.</param>
	/// <returns>Returns the name: plain names in upper case, quoted names without their quotes.</returns>
	internal static string _GetSchemaName(string setting)
	{
		setting = setting.Trim();
		if((setting.Length >= 2) && setting.StartsWith('"') && setting.EndsWith('"')) { return setting[1..^1].Replace("\"\"", "\""); }
		return (_PlainName.IsMatch(setting) ? setting.ToUpperInvariant() : setting);
	}


	/// <summary>Gets the statement that sets the current schema of a session.</summary>
	/// <param name="name">Name as H2 stores it.</param>
	/// <returns>Returns the statement.</returns>
	internal static string _GetSchemaStatement(string name)
	{
		return ("SET SCHEMA " + _GetSchemaSetting(name));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement without result.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private static async Task _ExecuteAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the current schema of a connection into <see cref="CurrentSchema"/>.</summary>
	/// <param name="connection">Main connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the schema has been read.</returns>
	/// <remarks>Errors are ignored and keep the schema known before.</remarks>
	private async Task _ReadCurrentSchemaAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		try
		{
			_CurrentSchema = (await _H2Row._ReadAsync(connection, "SELECT CURRENT_SCHEMA AS S", cancellationToken).ConfigureAwait(false)).FirstOrDefault()?._Text("S");
		}
		catch(Exception) {}
	}


	/// <summary>Gets the database of a JDBC URL without the subprotocol.</summary>
	/// <returns>Returns the URL part after <c>jdbc:h2:</c>, without settings.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings do not name a database.</exception>
	private string _GetDatabaseUrl()
	{
		switch(Mode)
		{
			case H2ConnectionMode.SERVER:
				if(Database.Trim().Length == 0) { throw new InvalidOperationException("h2:error.nodatabase".LookUp("Enter the database on the server.")); }
				string host = ((Host.Trim().Length == 0) ? "localhost" : Host.Trim());
				return ("tcp://" + host + ((Port > 0) ? (":" + Port.ToString(CultureInfo.InvariantCulture)) : string.Empty) + "/" + Database.Trim());
			case H2ConnectionMode.MEMORY:
				if(Database.Trim().Length == 0) { throw new InvalidOperationException("h2:error.nomemory".LookUp("Enter the name of the in-memory database.")); }
				return ("mem:" + Database.Trim());
			case H2ConnectionMode.URL:
				string url = Url.Trim();
				if(!url.StartsWith("jdbc:h2:", StringComparison.OrdinalIgnoreCase)) { throw new InvalidOperationException("h2:error.nourl".LookUp("Enter a JDBC URL that starts with jdbc:h2:.")); }
				return url[8..];
			default:
				if(File.Trim().Length == 0) { throw new InvalidOperationException("h2:error.nofile".LookUp("Enter the database file.")); }
				return ("file:" + _GetDatabasePath(File));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the current schema again after a statement, if the statement may have changed it.</summary>
	/// <param name="connection">Connection the statement has been executed on.</param>
	/// <param name="text">Text of the statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when <see cref="CurrentSchema"/> is up to date.</returns>
	/// <remarks>The schema is read if the statement names <c>SCHEMA</c>, for example <c>SET SCHEMA sales</c>. Statements on
	///          other connections than the main connection are ignored.</remarks>
	internal async Task _TrackSchemaAsync(DbConnection connection, string text, CancellationToken cancellationToken)
	{
		if((State != DbProviderState.OPEN) || (!ReferenceEquals(connection, Connection)) || (!_SchemaPattern.IsMatch(text))) { return; }
		await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets how the database is reached.</summary>
	[DbSetting("h2:setting.mode", "Connection", Order = 100,
			   Description = "File opens a database file, Server a database on an H2 server, In-memory a database that is kept until the host ends, URL a JDBC URL.")]
	public H2ConnectionMode Mode
	{
		get; set;
	} = H2ConnectionMode.FILE;


	/// <summary>Gets or sets the database file for <see cref="H2ConnectionMode.FILE"/>, with or without the extension
	///          <c>.mv.db</c>.</summary>
	/// <remarks>H2 creates the database if the file does not exist.</remarks>
	[DbSetting("h2:setting.file", "Database file", Order = 110, Required = true, Editor = DbSettingEditor.FILE, Filter = "H2|*.mv.db|*|*.*",
			   Description = "The database file (.mv.db). H2 creates it if it does not exist.")]
	[DbSettingCondition(nameof(Mode), H2ConnectionMode.FILE)]
	public string File
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the host of the H2 server for <see cref="H2ConnectionMode.SERVER"/>.</summary>
	[DbSetting("h2:setting.host", "Server", Order = 120,
			   Description = "The computer the H2 server runs on.")]
	[DbSettingCondition(nameof(Mode), H2ConnectionMode.SERVER)]
	public string Host
	{
		get; set;
	} = "localhost";


	/// <summary>Gets or sets the port of the H2 server for <see cref="H2ConnectionMode.SERVER"/>; 0 for the default port
	///          (<see cref="DEFAULT_PORT"/>).</summary>
	[DbSetting("h2:setting.port", "Port", Order = 125,
			   Description = "The TCP port of the H2 server, 9092 by default.")]
	[DbSettingCondition(nameof(Mode), H2ConnectionMode.SERVER)]
	public int Port
	{
		get; set;
	} = DEFAULT_PORT;


	/// <summary>Gets or sets the database for <see cref="H2ConnectionMode.SERVER"/> (for example <c>~/shop</c> or
	///          <c>C:/Data/shop</c>) or the name of the database for <see cref="H2ConnectionMode.MEMORY"/>.</summary>
	[DbSetting("h2:setting.database", "Database", Order = 130, Required = true,
			   Description = "On a server, the database there, for example ~/shop or C:/Data/shop; in memory, the name of the database.")]
	[DbSettingCondition(nameof(Mode), H2ConnectionMode.SERVER, H2ConnectionMode.MEMORY)]
	public string Database
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the JDBC URL for <see cref="H2ConnectionMode.URL"/>, for example
	///          <c>jdbc:h2:ssl://server/~/shop</c>.</summary>
	[DbSetting("h2:setting.url", "JDBC URL", Order = 135, Required = true,
			   Description = "A JDBC URL that starts with jdbc:h2:, for example jdbc:h2:ssl://server/~/shop.")]
	[DbSettingCondition(nameof(Mode), H2ConnectionMode.URL)]
	public string Url
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets further settings that are appended to the URL, separated by semicolons, for example
	///          <c>MODE=PostgreSQL;AUTO_SERVER=TRUE</c>.</summary>
	[DbSetting("h2:setting.options", "Settings", Order = 160,
			   Description = "Appended to the URL, separated by semicolons, for example AUTO_SERVER=TRUE;IFEXISTS=TRUE.")]
	public string Options
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the default schema of the connections, empty for the default of the database (<c>PUBLIC</c>).</summary>
	/// <remarks><para>The connections are switched with <c>SET SCHEMA</c> after they have been opened. Names without quotes are set
	///          in upper case, names in quotes as they are. As guest on the connection of another provider, the setting is
	///          ignored.</para>
	///          <para>If the schema cannot be set, for example because it does not exist, the connection is opened anyway, and a
	///          warning is raised with <see cref="DbProviderBase.MessageReceived"/>. Unlike <c>SCHEMA=…</c> in
	///          <see cref="Options"/>, a missing schema does not stop the connection.</para></remarks>
	[DbSetting("h2:setting.schema", "Default schema", Order = 165, Connection = false,
			   Description = "Schema in which names without schema are looked up and created. Empty uses PUBLIC.")]
	public string Schema
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets <see cref="RemoteProviderBase.TREAT_AS_GENERIC"/>: the provider works with its own catalog and does not
	///          recognize other databases. Values that are set are ignored.</summary>
	[Ddn.Ignore]
	public override string TreatAs
	{
		get { return TREAT_AS_GENERIC; }
		set {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the default schema of the connection, in which names without schema are looked up and created.</summary>
	/// <param name="schema">Name of the schema as H2 stores it, for example <c>SALES</c>; empty for <c>PUBLIC</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the schema.</returns>
	/// <remarks>The schema is set in <see cref="Schema"/>, so connections opened later get it. If the provider is open, it is set
	///          for the session of its connection (<c>SET SCHEMA</c>; the session is kept) and for the catalog connection, and
	///          <see cref="CurrentSchema"/> is read again. If H2 rejects the schema, the provider keeps its setting.</remarks>
	/// <exception cref="NotSupportedException">Thrown when the provider is a guest.</exception>
	public async Task ChangeSchemaAsync(string schema, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(schema);
		if(HostProvider is not null)
		{
			throw new NotSupportedException("h2:schema.error.guest".LookUp("The default schema of a connection of another provider cannot be set here."));
		}

		string old = Schema;
		Schema = ((schema.Length == 0) ? string.Empty : _GetSchemaSetting(schema));
		if(State != DbProviderState.OPEN) { return; }

		DbConnection connection = Connection;
		string statement = _GetSchemaStatement((schema.Length == 0) ? "PUBLIC" : schema);
		try
		{
			await _ExecuteAsync(connection, statement, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			Schema = old;
			throw;
		}

		await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
		if(_CreatedCatalog is H2Catalog catalog) { await catalog.UseConnectionAsync((m, n) => _ExecuteAsync(m, statement, n), cancellationToken).ConfigureAwait(false); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] JdbcProviderBase                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Explains where <c>h2.jar</c> goes when the host has no H2 driver.</remarks>
	protected override string? _GetOpenHint(RemoteDbException exception)
	{
		if(!_IsMissingDriver(exception)) { return null; }

		return "h2:error.nodriver".LookUp("The H2 driver is missing: copy $FILE (H2 2.x) into $DIR.", ("FILE", DRIVER_JAR), ("DIR", _GetDriversDirectory()));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RemoteProviderBase                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Builds the JDBC URL from <see cref="Mode"/> and the settings of the mode, followed by <see cref="Options"/>. An
	///          in-memory database gets <c>DB_CLOSE_DELAY=-1</c>, so it is kept until the host ends.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the settings do not name a database.</exception>
	protected override string _GetTarget()
	{
		string rval = ("jdbc:h2:" + _GetDatabaseUrl());
		string options = Options.Trim().Trim(';').Trim();

		if((Mode == H2ConnectionMode.MEMORY) && (!rval.Contains("DB_CLOSE_DELAY", StringComparison.OrdinalIgnoreCase)) &&
		   (!options.Contains("DB_CLOSE_DELAY", StringComparison.OrdinalIgnoreCase)))
		{
			rval += ";DB_CLOSE_DELAY=-1";
		}
		if(options.Length > 0) { rval += (";" + options); }

		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Fails for H2 1.x, whose catalog differs.</remarks>
	/// <exception cref="NotSupportedException">Thrown when the database is H2 1.x.</exception>
	protected override async Task _PrepareMainConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		await base._PrepareMainConnectionAsync(connection, cancellationToken).ConfigureAwait(false);

		if((_GetMajorVersion(DbmsVersion) is int major) && (major < 2))
		{
			throw new NotSupportedException("h2:error.version".LookUp("H2 $VERSION is not supported: copy the driver of H2 2.x into $DIR.",
																	  ("VERSION", (DbmsVersion ?? string.Empty).Trim()), ("DIR", _GetDriversDirectory())));
		}

		_CurrentSchema = null;
		await _ReadCurrentSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
		if((HostProvider is null) && (_SchemaError is string error))
		{
			_OnMessageReceived(new DbMessageEventArgs(new SqlMessage(null, SqlMessageSeverity.WARNING,
										 "h2:schema.error.open".LookUp("The default schema $name could not be set: $message", ("name", Schema.Trim()), ("message", error)))));
		}
	}


	/// <inheritdoc/>
	/// <remarks>Then switches the connection to <see cref="Schema"/>, if it is set and the provider is no guest. An error is kept
	///          for <see cref="_PrepareMainConnectionAsync"/> and does not stop the connection.</remarks>
	protected override async Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		await base._PrepareConnectionAsync(connection, cancellationToken).ConfigureAwait(false);

		_SchemaError = null;
		if((HostProvider is not null) || (Schema.Trim().Length == 0)) { return; }
		try
		{
			await _ExecuteAsync(connection, _GetSchemaStatement(_GetSchemaName(Schema)), cancellationToken).ConfigureAwait(false);
		}
		catch(DbException ex) { _SchemaError = ex.Message; }
	}


	/// <inheritdoc/>
	/// <remarks>The schema is read when the provider is opened and again after statements that can change it
	///          (<see cref="ChangeSchemaAsync"/>, <c>SET SCHEMA</c>, schema changes); NULL if the provider is not open.</remarks>
	[Ddn.Ignore]
	public override string? CurrentSchema
	{
		get { return ((State == DbProviderState.OPEN) ? _CurrentSchema : null); }
	}


	/// <inheritdoc/>
	/// <remarks>A JDBC URL has to start with <c>jdbc:h2:</c>.</remarks>
	protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{
		base._ValidateSettings(issues);

		string url = Url.Trim();
		if((Mode == H2ConnectionMode.URL) && (url.Length > 0) && (!url.StartsWith("jdbc:h2:", StringComparison.OrdinalIgnoreCase)))
		{
			issues.Add(new(nameof(Url), "h2:error.nourl".LookUp("Enter a JDBC URL that starts with jdbc:h2:.")));
		}
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new H2Catalog(this);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="H2Language.Instance"/>.</remarks>
	public override ISqlLanguage Language
	{
		get { return H2Language.Instance; }
	}
}
