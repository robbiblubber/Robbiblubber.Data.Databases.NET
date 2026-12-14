namespace Robbiblubber.Data.Databases.Odbc;

using System.Data.Common;
using System.Data.Odbc;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements a provider for any database with an ODBC driver.</summary>
/// <remarks><para>The connection is made with a data source name (<see cref="DataSource"/>) or with a driver
///          (<see cref="Driver"/>); further attributes of the driver, such as server or database, are given in
///          <see cref="Attributes"/>. If <see cref="DbProviderBase.EnhancedConnectionString"/> is set, it is passed to the driver
///          as it is.</para>
///          <para>ODBC does not know the DBMS before the connection is open. When a connection has been opened, the provider
///          reads what the driver says about the database (<see cref="DbmsName"/>, <see cref="DbmsVersion"/>,
///          <see cref="DriverName"/>), its identifier quotes and data types, and keeps them per connection
///          (<see cref="IDbProvider.Id"/>) in a profile next to the options file. The language (<see cref="Language"/>) is built
///          from the profile, so the editor knows the quotes and types of the database even before the next connection.</para>
///          <para>The driver of .NET for ODBC works synchronously; the connections of the provider run the calls of the driver on
///          the thread pool, cancel commands with <see cref="DbCommand.Cancel"/> and pass named parameters to the driver as
///          positional markers (<c>?</c>).</para>
///          <para>When the main connection is opened, the provider asks the recognizers (<see cref="DbRecognizers"/>) about the
///          database, unless <see cref="TreatAs"/> says otherwise. The provider of the best recognition becomes guest
///          (<see cref="IDbGuestProvider"/>) and supplies catalog, language and interpreter; the recognized provider is kept in the
///          profile, so the guest is in place before the next connection. Without a guest, the provider works with its generic
///          catalog, language and interpreter. The provider knows the guest only by its interfaces.</para></remarks>
public sealed class OdbcProvider: DbProviderBase, IDbHostProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Value of <see cref="TreatAs"/> that recognizes the database when connecting.</summary>
	public const string TREAT_AS_AUTO = "auto";

	/// <summary>Value of <see cref="TreatAs"/> that works without guest.</summary>
	public const string TREAT_AS_GENERIC = "odbc";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the guest.</summary>
	private readonly object _GuestLock = new();

	/// <summary>Guest, NULL if the provider works on its own.</summary>
	private IDbProvider? _Guest = null;

	/// <summary>Language, NULL if it has not been created for the current profile.</summary>
	private OdbcLanguage? _Language = null;

	/// <summary>Profile the language has been created for.</summary>
	private _OdbcProfile? _LanguageProfile = null;

	/// <summary>Catalog the connections switch to when they have been opened (<see cref="ChangeDatabaseAsync"/>), NULL for the
	///          catalog of the connection string.</summary>
	private string? _CurrentCatalog = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public OdbcProvider(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the profile of the connection.</summary>
	private _OdbcProfile _Profile
	{
		get { return _OdbcProfile._Get(Id); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the data sources (DSN) of the user and of the system.</summary>
	/// <returns>Returns the names, ordered; an empty list if the driver manager cannot be loaded.</returns>
	public static IReadOnlyList<string> GetDataSourceNames()
	{
		return _OdbcNative._GetDataSources();
	}


	/// <summary>Gets the values that <see cref="TreatAs"/> suggests: <see cref="TREAT_AS_AUTO"/>, <see cref="TREAT_AS_GENERIC"/> and
	///          the keys of the providers that recognizers are registered for.</summary>
	/// <returns>Returns the values.</returns>
	public static IReadOnlyList<string> GetTreatAsChoices()
	{
		return [TREAT_AS_AUTO, TREAT_AS_GENERIC, ..DbRecognizers.ProviderKeys.Where(m => DbProviders.Find(m) is { IsAvailable: true })];
	}


	/// <summary>Gets the names of the installed ODBC drivers.</summary>
	/// <returns>Returns the names, ordered; an empty list if the driver manager cannot be loaded.</returns>
	public static IReadOnlyList<string> GetDriverNames()
	{
		return _OdbcNative._GetDrivers();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the data source (DSN).</summary>
	/// <remarks>Empty to connect with <see cref="Driver"/>.</remarks>
	[DbSetting("odbc:setting.datasource", "Data source (DSN)", Order = 100, Editor = DbSettingEditor.CHOICE, Choices = nameof(GetDataSourceNames),
			   Description = "Name of a data source of the user or of the system. Empty to connect with a driver.")]
	public string DataSource
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the name of the driver.</summary>
	/// <remarks>Only used if <see cref="DataSource"/> is empty.</remarks>
	[DbSetting("odbc:setting.driver", "Driver", Order = 110, Editor = DbSettingEditor.CHOICE, Choices = nameof(GetDriverNames))]
	[DbSettingCondition(nameof(DataSource), Mode = DbSettingConditionMode.EMPTY)]
	public string Driver
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets further attributes of the connection string, one <c>name=value</c> pair per entry.</summary>
	/// <remarks>The names depend on the driver, for example <c>Server</c>, <c>Port</c> and <c>Database</c>. Entries without
	///          <c>=</c> and empty entries are ignored.</remarks>
	[DbSetting("odbc:setting.attributes", "Attributes", Order = 120,
			   Description = "Further attributes of the driver, one name=value per line, for example Server=localhost.")]
	public string[] Attributes
	{
		get; set;
	} = [];


	/// <summary>Gets or sets how the database is handled.</summary>
	/// <remarks><see cref="TREAT_AS_AUTO"/> (or empty) recognizes the database when connecting, <see cref="TREAT_AS_GENERIC"/>
	///          works with generic ODBC functions only; the key of a provider, such as <c>mariadb</c>, makes that provider guest
	///          without asking the recognizers. An unknown or unavailable key works like <see cref="TREAT_AS_GENERIC"/>.</remarks>
	[DbSetting("odbc:setting.treatas", "Treat as", Order = 130, Editor = DbSettingEditor.CHOICE, Choices = nameof(GetTreatAsChoices), Connection = false,
			   Description = "auto recognizes the database when connecting, odbc uses generic ODBC functions only, a provider key, such as mariadb, uses that provider.")]
	public string TreatAs
	{
		get; set;
	} = TREAT_AS_AUTO;


	/// <summary>Gets or sets the user name.</summary>
	/// <remarks>Empty to use the user of the data source.</remarks>
	[DbSetting("odbc:setting.username", "User", Order = 140)]
	public string Username
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password.</summary>
	[DbSecret]
	[DbSetting("odbc:setting.password", "Password", Order = 150)]
	public string Password
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the time in seconds to wait for a connection.</summary>
	[DbSetting("odbc:setting.timeout", "Connection timeout (seconds)", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false)]
	public int Timeout
	{
		get; set;
	} = 15;


	/// <summary>Gets or sets the time in seconds a statement may run; 0 lets statements run without limit.</summary>
	[DbSetting("odbc:setting.commandtimeout", "Statement timeout (seconds)", Order = 840, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "0 lets statements run without limit.")]
	public int CommandTimeout
	{
		get; set;
	} = 0;


	/// <summary>Gets if the database can be saved in the connection: if an attribute (<see cref="Attributes"/>) or the enhanced
	///          connection string names it with <c>Database</c> or <c>Initial Catalog</c>.</summary>
	/// <remarks>Otherwise <see cref="ChangeDatabaseAsync"/> switches only the connections of the provider; the keywords of the
	///          drivers differ, so the provider does not add one.</remarks>
	[Ddn.Ignore]
	public bool CanSaveDatabase
	{
		get
		{
			if(!string.IsNullOrWhiteSpace(EnhancedConnectionString))
			{
				DbConnectionStringBuilder cs = new(true) { ConnectionString = EnhancedConnectionString };
				return cs.Keys.Cast<string>().Any(_IsDatabaseKeyword);
			}
			return Attributes.Any(m => (m.IndexOf('=') is int n) && (n > 0) && _IsDatabaseKeyword(m[..n]));
		}
	}


	/// <summary>Gets the name of the DBMS as the driver reports it, NULL if no connection has been opened yet.</summary>
	[Ddn.Ignore]
	public string? DbmsName
	{
		get { return _Profile._DbmsName; }
	}


	/// <summary>Gets the version of the DBMS as the driver reports it, NULL if no connection has been opened yet.</summary>
	[Ddn.Ignore]
	public string? DbmsVersion
	{
		get { return _Profile._DbmsVersion; }
	}


	/// <summary>Gets the key of the provider that works as guest, NULL if the provider works on its own.</summary>
	/// <remarks>Determined by <see cref="TreatAs"/> and, in automatic mode, by the last recognition; available without
	///          connection.</remarks>
	[Ddn.Ignore]
	public string? Dialect
	{
		get
		{
			string t = TreatAs.Trim();
			string? rval;

			if((t.Length == 0) || string.Equals(t, TREAT_AS_AUTO, StringComparison.OrdinalIgnoreCase)) { rval = _Profile._Dialect; }
			else if(string.Equals(t, TREAT_AS_GENERIC, StringComparison.OrdinalIgnoreCase)) { rval = null; }
			else { rval = t; }

			if(string.IsNullOrEmpty(rval) || string.Equals(rval, Descriptor.Key, StringComparison.OrdinalIgnoreCase)) { return null; }
			return ((DbProviders.Find(rval) is { IsAvailable: true } d) ? d.Key : null);
		}
	}


	/// <summary>Gets the file name of the driver, NULL if no connection has been opened yet.</summary>
	[Ddn.Ignore]
	public string? DriverName
	{
		get { return _Profile._DriverName; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a keyword of a connection string names the database.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns TRUE for <c>Database</c> and <c>Initial Catalog</c>.</returns>
	private static bool _IsDatabaseKeyword(string keyword)
	{
		return (keyword.Trim().ToLowerInvariant() is "database" or "initial catalog");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the database in the attribute or the keyword of the enhanced connection string that names it, if there is
	///          one.</summary>
	/// <param name="database">Database.</param>
	private void _SetDatabaseAttribute(string database)
	{
		if(!string.IsNullOrWhiteSpace(EnhancedConnectionString))
		{
			DbConnectionStringBuilder cs = new(true) { ConnectionString = EnhancedConnectionString };
			List<string> keys = cs.Keys.Cast<string>().Where(_IsDatabaseKeyword).ToList();
			if(keys.Count == 0) { return; }

			foreach(string i in keys) { cs[i] = database; }
			EnhancedConnectionString = cs.ConnectionString;
			return;
		}

		Attributes = Attributes.Select(m => (((m.IndexOf('=') is int n) && (n > 0) && _IsDatabaseKeyword(m[..n])) ? (m[..n] + "=" + database) : m)).ToArray();
	}


	/// <summary>Gets the guest for the current dialect; creates or replaces it if the dialect has changed.</summary>
	/// <remarks>A replaced guest is detached; <see cref="GuestChanged"/> is raised after the lock has been released.</remarks>
	/// <returns>Returns the guest, NULL if the provider works on its own.</returns>
	private IDbProvider? _GetGuest()
	{
		string? key = Dialect;
		IDbProvider? old = null;
		IDbProvider? rval;

		lock(_GuestLock)
		{
			if((_Guest is not null) && string.Equals(_Guest.Descriptor.Key, key, StringComparison.OrdinalIgnoreCase)) { return _Guest; }
			if((_Guest is null) && (key is null)) { return null; }

			old = _Guest;
			_Guest = null;

			if(key is not null)
			{
				try
				{
					IDbProvider g = DbProviders.Create(key);
					if(g is IDbGuestProvider gp)
					{
						gp.AttachHost(this);
						_Guest = g;
					}
				}
				catch(Exception) {}
			}
			rval = _Guest;
		}

		if(old is IDbGuestProvider o) { _ = o.DetachHostAsync().ContinueWith(m => ErrorLog.Write(m.Exception!, "detaching the guest provider"), TaskContinuationOptions.OnlyOnFaulted); }
		if(!ReferenceEquals(old, rval)) { GuestChanged?.Invoke(this, EventArgs.Empty); }

		return rval;
	}


	/// <summary>Asks the recognizers about the database of a connection and keeps the result in the profile.</summary>
	/// <param name="connection">Open connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the database has been recognized.</returns>
	private async Task _RecognizeAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		_OdbcProfile profile = _Profile;
		DbRecognitionContext context = new(connection, profile._DbmsName, profile._DbmsVersion, profile._DriverName);

		IReadOnlyList<DbRecognition> found = await DbRecognizers.RecognizeAsync(context, cancellationToken).ConfigureAwait(false);
		DbRecognition? best = found.FirstOrDefault(m => !string.Equals(m.ProviderKey, Descriptor.Key, StringComparison.OrdinalIgnoreCase));

		_OdbcProfile._SetDialect(Id, (best?.ProviderKey ?? string.Empty), best?.Product);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Switches the current catalog (database) of the connection.</summary>
	/// <param name="database">Name of the catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection works with the catalog.</returns>
	/// <remarks><para>The driver switches the connection within its session (<c>SQL_ATTR_CURRENT_CATALOG</c>); whether it can,
	///          depends on the driver. The connections the provider opens later switch as well, among them the connection of the
	///          catalog.</para>
	///          <para>If an attribute or the enhanced connection string names the database (<see cref="CanSaveDatabase"/>), it is
	///          set there, so the switch can be saved. If the driver refuses the catalog, the provider keeps its catalog.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	/// <exception cref="NotSupportedException">Thrown when another provider works as guest (<see cref="Dialect"/>).</exception>
	public async Task ChangeDatabaseAsync(string database, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(database);
		if(Dialect is not null)
		{
			throw new NotSupportedException("odbc:switch.error.guest".LookUp("The database cannot be switched here while another provider works with the connection."));
		}

		string? oldCurrent = _CurrentCatalog;
		string[] oldAttributes = Attributes;
		string oldEnhanced = EnhancedConnectionString;
		_CurrentCatalog = database;
		_SetDatabaseAttribute(database);
		if(State != DbProviderState.OPEN) { return; }

		DbConnection main = Connection;
		string previous = main.Database;
		try
		{
			await Task.Run(() => main.ChangeDatabase(database), cancellationToken).ConfigureAwait(false);
			if(Catalog is OdbcCatalog catalog)
			{
				await catalog.UseConnectionAsync((m, n) => Task.Run(() => m.ChangeDatabase(database), n), cancellationToken).ConfigureAwait(false);
			}
		}
		catch(Exception)
		{
			_CurrentCatalog = oldCurrent;
			Attributes = oldAttributes;
			EnhancedConnectionString = oldEnhanced;
			if((previous.Length > 0) && (!string.Equals(main.Database, previous, StringComparison.OrdinalIgnoreCase)))
			{
				try { main.ChangeDatabase(previous); }
				catch(Exception) {}
			}
			throw;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The connection needs a data source or a driver, which can also be given as an attribute (<c>DSN</c>,
	///          <c>Driver</c> or <c>FILEDSN</c>).</remarks>
	protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{
		if((DataSource.Trim().Length > 0) || (Driver.Trim().Length > 0)) { return; }

		foreach(string i in Attributes)
		{
			int n = i.IndexOf('=');
			if(n <= 0) { continue; }

			string name = i[..n].Trim();
			if(name.Equals("DSN", StringComparison.OrdinalIgnoreCase) || name.Equals("Driver", StringComparison.OrdinalIgnoreCase) ||
			   name.Equals("FILEDSN", StringComparison.OrdinalIgnoreCase)) { return; }
		}
		issues.Add(new(nameof(DataSource), "odbc:error.nosource".LookUp("Choose a data source or a driver.")));
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _SecretKeywords
	{
		get { return ["PWD", "Password"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["UID", "User ID", "User", "Username"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["PWD", "Password"]; }
	}


	/// <inheritdoc/>
	/// <remarks>An error of the driver with the SQL state 28000 (invalid authorization). Drivers that report the sign-in
	///          otherwise are left to the recognizers (<see cref="IDbRecognizer.IsAuthenticationError"/>): the one of the
	///          <see cref="Dialect"/>, or all of them in automatic mode before a database has been recognized.</remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		if(exception is OdbcException odbc) { if(odbc.Errors.Cast<OdbcError>().Any(m => m.SQLState == "28000")) { return true; } }
		else if((exception as DbException)?.SqlState == "28000") { return true; }

		string? dialect = Dialect;
		string t = TreatAs.Trim();
		if((dialect is null) && (!((t.Length == 0) || string.Equals(t, TREAT_AS_AUTO, StringComparison.OrdinalIgnoreCase)))) { return false; }

		return DbRecognizers.All.Where(m => (dialect is null) || string.Equals(m.ProviderKey, dialect, StringComparison.OrdinalIgnoreCase))
								.Any(m => m.IsAuthenticationError(exception));
	}


	/// <inheritdoc/>
	/// <remarks>Asks the guest if there is one.</remarks>
	public override bool Supports(string capability)
	{
		return ((_GetGuest() as IDbCapabilities)?.Supports(capability) ?? true);
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE.</remarks>
	protected override bool _UsesOdbcRules
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when neither a data source nor a driver is given.</exception>
	protected override string _BuildConnectionString()
	{
		OdbcConnectionStringBuilder rval = new();

		if(DataSource.Trim().Length > 0) { rval.Dsn = DataSource.Trim(); }
		else if(Driver.Trim().Length > 0) { rval.Driver = Driver.Trim(); }

		foreach(string i in Attributes)
		{
			int n = i.IndexOf('=');
			if(n <= 0) { continue; }

			string name = i[..n].Trim();
			if(name.Length > 0) { rval[name] = i[(n + 1)..].Trim(); }
		}

		if(Username.Trim().Length > 0) { rval["UID"] = Username.Trim(); }
		if(Password.Length > 0) { rval["PWD"] = Password; }

		DbConnectionStringBuilder given = new(true) { ConnectionString = rval.ConnectionString };
		if(!(given.ContainsKey("DSN") || given.ContainsKey("Driver") || given.ContainsKey("FILEDSN")))
		{
			throw new InvalidOperationException("odbc:error.nosource".LookUp("Choose a data source or a driver."));
		}
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		OdbcConnection cn = new(connectionString) { ConnectionTimeout = Math.Max(Timeout, 0) };
		return new _OdbcConnection(cn, () => Language, Math.Max(CommandTimeout, 0));
	}


	/// <inheritdoc/>
	/// <remarks>Switches to the catalog of <see cref="ChangeDatabaseAsync"/>, if there is one, and reads the profile of the database:
	///          name and version of the DBMS, driver, identifier quotes and data types.</remarks>
	protected override async Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(connection is not _OdbcConnection cn) { return; }
		if(_CurrentCatalog is string current) { await Task.Run(() => cn.ChangeDatabase(current), cancellationToken).ConfigureAwait(false); }

		if(!_OdbcProfile._IsCurrent(Id, connection.ConnectionString))
		{
			_OdbcProfile old = _Profile;
			_OdbcProfile profile = await Task.Run(() => _OdbcProfile._Read(cn._Inner), cancellationToken).ConfigureAwait(false);
			_OdbcProfile._Set(Id, connection.ConnectionString, profile._WithDialect(old._Dialect, old._Product));
		}

		// the main connection is prepared for the guest in _PrepareMainConnectionAsync
		if((State == DbProviderState.OPEN) && (_GetGuest() is IDbGuestProvider g)) { await g.PrepareConnectionAsync(connection, cancellationToken).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	/// <remarks>Recognizes the database unless <see cref="TreatAs"/> says otherwise, puts the guest in place and prepares the
	///          connection for it.</remarks>
	protected override async Task _PrepareMainConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		string t = TreatAs.Trim();
		if((t.Length == 0) || string.Equals(t, TREAT_AS_AUTO, StringComparison.OrdinalIgnoreCase)) { await _RecognizeAsync(connection, cancellationToken).ConfigureAwait(false); }

		if(_GetGuest() is IDbGuestProvider g) { await g.PrepareConnectionAsync(connection, cancellationToken).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	/// <remarks>The catalog of the guest is released.</remarks>
	public override async Task CloseAsync()
	{
		await base.CloseAsync().ConfigureAwait(false);

		IDbProvider? guest;
		lock(_GuestLock) { guest = _Guest; }
		if(guest is IDbGuestProvider g) { await g.ReleaseCatalogAsync().ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	/// <remarks>The guest is detached.</remarks>
	public override async ValueTask DisposeAsync()
	{
		await base.DisposeAsync().ConfigureAwait(false);

		IDbProvider? guest;
		lock(_GuestLock)
		{
			guest = _Guest;
			_Guest = null;
		}
		if(guest is IDbGuestProvider g) { await g.DetachHostAsync().ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the catalog of the guest if there is one.</remarks>
	[Ddn.Ignore]
	public override ICatalog Catalog
	{
		get { return (_GetGuest()?.Catalog ?? base.Catalog); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the interpreter of the guest if there is one.</remarks>
	public override ISqlInterpreter CreateInterpreter()
	{
		return (_GetGuest()?.CreateInterpreter() ?? base.CreateInterpreter());
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new OdbcCatalog(this);
	}


	/// <inheritdoc/>
	/// <remarks>The language of the guest if there is one. Otherwise the language is built from the profile of the connection;
	///          without a profile, it has ANSI identifier quotes and data types.</remarks>
	public override ISqlLanguage Language
	{
		get
		{
			if(_GetGuest() is IDbProvider guest) { return guest.Language; }

			_OdbcProfile profile = _Profile;
			if((_Language is null) || (!ReferenceEquals(profile, _LanguageProfile)))
			{
				_Language = new OdbcLanguage(profile._QuotePrefix, profile._QuoteSuffix, profile._DataTypes);
				_LanguageProfile = profile;
			}
			return _Language;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbHostProvider                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? GuestChanged;


	/// <inheritdoc/>
	[Ddn.Ignore]
	public IDbProvider? Guest
	{
		get { return _GetGuest(); }
	}


	/// <inheritdoc/>
	/// <remarks>The product of the last recognition; without one, the display name of the guest provider.</remarks>
	[Ddn.Ignore]
	public string? GuestProduct
	{
		get
		{
			IDbProvider? guest = _GetGuest();
			if(guest is null) { return null; }

			_OdbcProfile profile = _Profile;
			if(string.Equals(profile._Dialect, guest.Descriptor.Key, StringComparison.OrdinalIgnoreCase) && (profile._Product is not null)) { return profile._Product; }
			return guest.Descriptor.DisplayName;
		}
	}
}
