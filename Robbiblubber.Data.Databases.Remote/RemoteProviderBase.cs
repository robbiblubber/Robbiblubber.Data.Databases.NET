namespace Robbiblubber.Data.Databases.Remote;

using System.Data.Common;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Data.Remote.Codecs;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class is the base class of providers that reach their database through a remote host
///          (<c>Robbiblubber.Data.Remote</c>), for example the Java host for JDBC databases.</summary>
/// <remarks><para>A derived provider names the host (<see cref="_SetHost"/>), either a host program or the endpoint of an HTTP
///          host, and the connection string the host opens (<see cref="_GetTarget"/>). A host program is started once for all
///          providers with the same command line and serves their connections over standard input and output, each as a session
///          of its own; it ends when the last connection is closed. Connections to an HTTP host have a transport of their own. A
///          complete connection string of <c>Robbiblubber.Data.Remote</c> in <see cref="DbProviderBase.EnhancedConnectionString"/>
///          is used as it is.</para>
///          <para>When a connection has been opened, the provider reads what the host reports about the database
///          (<see cref="DbmsName"/>, <see cref="DbmsVersion"/>, identifier quote and data types) and keeps it per connection
///          (<see cref="IDbProvider.Id"/>) in a profile next to the options file. The language (<see cref="Language"/>) is built
///          from the profile.</para>
///          <para>The connections send named parameters to the host as positional markers (<c>?</c>), so statements work with
///          every parameter style of the host.</para>
///          <para>When the main connection is opened, the provider asks the recognizers (<see cref="DbRecognizers"/>) about the
///          database, unless <see cref="TreatAs"/> says otherwise. The provider of the best recognition becomes guest
///          (<see cref="IDbGuestProvider"/>) and supplies catalog, language and interpreter; the recognized provider is kept in the
///          profile, so the guest is in place before the next connection. Without a guest, the provider works with its generic
///          catalog (<see cref="RemoteCatalog"/>), language and interpreter, which use the metadata of the host.</para></remarks>
public abstract class RemoteProviderBase: DbProviderBase, IDbHostProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Value of <see cref="TreatAs"/> that recognizes the database when connecting.</summary>
	public const string TREAT_AS_AUTO = "auto";

	/// <summary>Value of <see cref="TreatAs"/> that works without guest.</summary>
	public const string TREAT_AS_GENERIC = "generic";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the guest.</summary>
	private readonly object _GuestLock = new();

	/// <summary>Guest, NULL if the provider works on its own.</summary>
	private IDbProvider? _Guest = null;

	/// <summary>Language, NULL if it has not been created for the current profile.</summary>
	private RemoteLanguage? _Language = null;

	/// <summary>Profile the language has been created for.</summary>
	private _RemoteProfile? _LanguageProfile = null;

	/// <summary>Lock for the host process.</summary>
	private readonly object _ProcessLock = new();

	/// <summary>Host process of the last connection, NULL if none has been started.</summary>
	private _RemoteHost? _Process = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected RemoteProviderBase(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the profile of the connection.</summary>
	private _RemoteProfile _Profile
	{
		get { return _RemoteProfile._Get(Id); }
	}


	/// <summary>Gets if <see cref="TreatAs"/> recognizes the database.</summary>
	private bool _IsAuto
	{
		get
		{
			string t = TreatAs.Trim();
			return ((t.Length == 0) || string.Equals(t, TREAT_AS_AUTO, StringComparison.OrdinalIgnoreCase));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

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
		_RemoteProfile profile = _Profile;
		DbRecognitionContext context = new(connection, profile._DbmsName, profile._DbmsVersion, profile._DriverName);

		IReadOnlyList<DbRecognition> found = await DbRecognizers.RecognizeAsync(context, cancellationToken).ConfigureAwait(false);
		DbRecognition? best = found.FirstOrDefault(m => !string.Equals(m.ProviderKey, Descriptor.Key, StringComparison.OrdinalIgnoreCase));

		_RemoteProfile._SetDialect(Id, (best?.ProviderKey ?? string.Empty), best?.Product);
	}


	/// <summary>Gets the shared host for a command line and acquires it for a connection.</summary>
	/// <param name="command">Command.</param>
	/// <param name="arguments">Arguments.</param>
	/// <param name="codec">Codec, NULL for the default.</param>
	/// <returns>Returns the acquired host.</returns>
	private _RemoteHost _AcquireHost(string command, IReadOnlyList<string> arguments, IRemoteCodec? codec)
	{
		lock(_ProcessLock)
		{
			_Process = _RemoteHost._Get(command, arguments, codec);
			return _Process;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the host in a connection string: the host program and its arguments
	///          (<see cref="RemoteConnectionStringBuilder.Command"/>, <see cref="RemoteConnectionStringBuilder.Arguments"/>) or the
	///          endpoint of an HTTP host (<see cref="RemoteConnectionStringBuilder.Endpoint"/>, with token and codec).</summary>
	/// <param name="builder">Connection string.</param>
	/// <exception cref="InvalidOperationException">Thrown when the settings do not name a host.</exception>
	protected abstract void _SetHost(RemoteConnectionStringBuilder builder);


	/// <summary>Gets the connection string the host opens, for example a JDBC URL.</summary>
	/// <returns>Returns the connection string, empty to leave the choice to the host.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings do not name a database.</exception>
	protected abstract string _GetTarget();


	/// <summary>Gets a hint for an error of the host when a connection is opened, for example how to configure a missing
	///          driver.</summary>
	/// <param name="exception">Error.</param>
	/// <returns>Returns the hint that is appended to the message; the default implementation returns NULL.</returns>
	protected virtual string? _GetOpenHint(RemoteDbException exception)
	{
		return null;
	}


	/// <summary>Gets the name of the driver for a target, as the recognizers get it
	///          (<see cref="DbRecognitionContext.DriverName"/>).</summary>
	/// <param name="target">Connection string the host opens.</param>
	/// <returns>Returns the name; the default implementation returns NULL.</returns>
	protected virtual string? _GetDriverName(string target)
	{
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the host process of the last connection, NULL if none has been started.</summary>
	internal _RemoteHost? _CurrentHost
	{
		get
		{
			lock(_ProcessLock) { return _Process; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? GuestChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets how the database is handled.</summary>
	/// <remarks><see cref="TREAT_AS_AUTO"/> (or empty) recognizes the database when connecting, <see cref="TREAT_AS_GENERIC"/>
	///          works with the generic catalog of the provider only; the key of a provider, such as <c>postgresql</c>, makes that
	///          provider guest without asking the recognizers. An unknown or unavailable key works like
	///          <see cref="TREAT_AS_GENERIC"/>. Providers for one DBMS, such as H2, override it with
	///          <see cref="TREAT_AS_GENERIC"/> and hide it.</remarks>
	[DbSetting("remote:setting.treatas", "Treat as", Order = 130, Editor = DbSettingEditor.CHOICE, Choices = nameof(GetTreatAsChoices), Connection = false,
			   Description = "auto recognizes the database when connecting, generic uses the metadata of the host only, a provider key, such as postgresql, uses that provider.")]
	public virtual string TreatAs
	{
		get; set;
	} = TREAT_AS_AUTO;


	/// <summary>Gets or sets the user name.</summary>
	/// <remarks>Empty to connect without user name or with the user of the target.</remarks>
	[DbSetting("remote:setting.username", "User", Order = 140)]
	public string Username
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password.</summary>
	[DbSecret]
	[DbSetting("remote:setting.password", "Password", Order = 150)]
	public string Password
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the time in seconds to wait for a connection, including the start of the host; 0 waits without
	///          limit.</summary>
	[DbSetting("remote:setting.timeout", "Connection timeout (seconds)", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "Includes the start of the host. 0 waits without limit.")]
	public int Timeout
	{
		get; set;
	} = 30;


	/// <summary>Gets or sets the time in seconds a statement may run; 0 uses the default of the host.</summary>
	[DbSetting("remote:setting.commandtimeout", "Statement timeout (seconds)", Order = 840, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false,
			   Description = "0 uses the default of the host, usually without limit.")]
	public int CommandTimeout
	{
		get; set;
	} = 0;


	/// <summary>Gets the name of the DBMS as the host reports it, NULL if no connection has been opened yet.</summary>
	[Ddn.Ignore]
	public string? DbmsName
	{
		get { return _Profile._DbmsName; }
	}


	/// <summary>Gets the version of the DBMS as the host reports it, NULL if no connection has been opened yet.</summary>
	[Ddn.Ignore]
	public string? DbmsVersion
	{
		get { return _Profile._DbmsVersion; }
	}


	/// <summary>Gets the name of the driver, for JDBC the subprotocol; NULL if no connection has been opened yet.</summary>
	[Ddn.Ignore]
	public string? DriverName
	{
		get { return _Profile._DriverName; }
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

			if(_IsAuto) { rval = _Profile._Dialect; }
			else if(string.Equals(t, TREAT_AS_GENERIC, StringComparison.OrdinalIgnoreCase)) { rval = null; }
			else { rval = t; }

			if(string.IsNullOrEmpty(rval) || string.Equals(rval, Descriptor.Key, StringComparison.OrdinalIgnoreCase)) { return null; }
			return ((DbProviders.Find(rval) is { IsAvailable: true } d) ? d.Key : null);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the values that <see cref="TreatAs"/> suggests: <see cref="TREAT_AS_AUTO"/>, <see cref="TREAT_AS_GENERIC"/>
	///          and the keys of the providers that recognizers are registered for.</summary>
	/// <returns>Returns the values.</returns>
	public static IReadOnlyList<string> GetTreatAsChoices()
	{
		return [TREAT_AS_AUTO, TREAT_AS_GENERIC, ..DbRecognizers.ProviderKeys.Where(m => DbProviders.Find(m) is { IsAvailable: true })];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override IReadOnlyList<string> _SecretKeywords
	{
		get { return ["Password", "Token"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["User ID"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["Password"]; }
	}


	/// <inheritdoc/>
	/// <remarks>A sign-in error of the host (<see cref="RemoteErrorClass.AUTH"/>) or an error with a SQL state of class
	///          <c>28</c> (invalid authorization). Drivers that report the sign-in otherwise are left to the recognizers
	///          (<see cref="IDbRecognizer.IsAuthenticationError"/>): the one of the <see cref="Dialect"/>, or all of them in
	///          automatic mode before a database has been recognized.</remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		if(exception is RemoteDbException { Class: RemoteErrorClass.AUTH }) { return true; }
		if((exception as DbException)?.SqlState?.StartsWith("28", StringComparison.Ordinal) == true) { return true; }

		string? dialect = Dialect;
		if((dialect is null) && (!_IsAuto)) { return false; }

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
	/// <remarks>Builds a connection string of <c>Robbiblubber.Data.Remote</c> with the host (<see cref="_SetHost"/>), the target
	///          (<see cref="_GetTarget"/>) and the credentials.</remarks>
	protected override string _BuildConnectionString()
	{
		RemoteConnectionStringBuilder rval = new();
		_SetHost(rval);
		rval.Target = _GetTarget();

		if(Username.Trim().Length > 0) { rval.UserId = Username.Trim(); }
		if(Password.Length > 0) { rval.Password = Password; }

		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Connections with a host program share one host process; connections with an endpoint have their own
	///          transport.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the connection string names no host, or a host program without
	///                                              target.</exception>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		RemoteConnectionStringBuilder b = new(connectionString);
		int timeout = Math.Max(Timeout, 0);
		int commandTimeout = Math.Max(CommandTimeout, 0);

		if(b.Endpoint is not null) { return new _RemoteConnection(connectionString, () => Language, commandTimeout, timeout, _GetOpenHint); }
		if(b.Command is null) { throw new InvalidOperationException("remote:error.nohost".LookUp("The connection names no host.")); }
		if(string.IsNullOrWhiteSpace(b.Target)) { throw new InvalidOperationException("remote:error.notarget".LookUp("The connection names no database.")); }

		IRemoteCodec? codec = ((b.Codec is null) ? null : RemoteCodecs.Get(b.Codec));
		IReadOnlyList<string> arguments = b.GetArgumentList();
		string command = b.Command;
		if(command.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
		{
			arguments = [command, ..arguments];
			command = "dotnet";
		}

		_RemoteHost host = _AcquireHost(command, arguments, codec);
		try
		{
			return new _RemoteConnection(host, connectionString, () => Language, commandTimeout, timeout, _GetOpenHint);
		}
		catch(Exception)
		{
			host._Release();
			throw;
		}
	}


	/// <inheritdoc/>
	/// <remarks>Reads the profile of the database: name and version of the DBMS, identifier quote and data types.</remarks>
	protected override async Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(connection is not RemoteConnection cn) { return; }

		if(!_RemoteProfile._IsCurrent(Id, connection.ConnectionString))
		{
			_RemoteProfile old = _Profile;
			string target = (new RemoteConnectionStringBuilder(connection.ConnectionString).Target ?? string.Empty);
			_RemoteProfile profile = await _RemoteProfile._ReadAsync(cn, _GetDriverName(target), cancellationToken).ConfigureAwait(false);
			_RemoteProfile._Set(Id, connection.ConnectionString, profile._WithDialect(old._Dialect, old._Product));
		}

		// the main connection is prepared for the guest in _PrepareMainConnectionAsync
		if((State == DbProviderState.OPEN) && (_GetGuest() is IDbGuestProvider g)) { await g.PrepareConnectionAsync(connection, cancellationToken).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	/// <remarks>Recognizes the database unless <see cref="TreatAs"/> says otherwise, puts the guest in place and prepares the
	///          connection for it.</remarks>
	protected override async Task _PrepareMainConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(_IsAuto) { await _RecognizeAsync(connection, cancellationToken).ConfigureAwait(false); }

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
		return new RemoteCatalog(this);
	}


	/// <inheritdoc/>
	/// <remarks>The language of the guest if there is one. Otherwise the language is built from the profile of the connection;
	///          without a profile, it has ANSI identifier quotes and data types.</remarks>
	public override ISqlLanguage Language
	{
		get
		{
			if(_GetGuest() is IDbProvider guest) { return guest.Language; }

			_RemoteProfile profile = _Profile;
			if((_Language is null) || (!ReferenceEquals(profile, _LanguageProfile)))
			{
				_Language = new RemoteLanguage(profile._QuotePrefix, profile._QuoteSuffix, profile._DataTypes);
				_LanguageProfile = profile;
			}
			return _Language;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbHostProvider                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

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

			_RemoteProfile profile = _Profile;
			if(string.Equals(profile._Dialect, guest.Descriptor.Key, StringComparison.OrdinalIgnoreCase) && (profile._Product is not null)) { return profile._Product; }
			return guest.Descriptor.DisplayName;
		}
	}
}
