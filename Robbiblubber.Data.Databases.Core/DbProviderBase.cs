namespace Robbiblubber.Data.Databases;

using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Reflection;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class provides a base implementation for providers.</summary>
/// <remarks><para>The base class implements the connection state, the transaction handling, cloning and the serialization of the
///          configuration. A concrete provider declares its settings as public properties and implements
///          <see cref="_BuildConnectionString"/>, <see cref="_CreateConnection"/> and <see cref="_CreateCatalog"/>.</para>
///          <para>Instead of the single settings, every provider accepts a complete connection string in
///          <see cref="EnhancedConnectionString"/>. It is saved like other settings, but without the keywords of
///          <see cref="_SecretKeywords"/> unless <see cref="SaveSecrets"/> is set.</para>
///          <para>Settings are all public instance properties with a public getter and a public setter; properties marked with
///          <see cref="Ddn.IgnoreAttribute"/> are skipped, properties marked with <see cref="DbSecretAttribute"/> are only saved if
///          <see cref="SaveSecrets"/> is set. The element name is the property name or the name given with
///          <see cref="Ddn.SerializeAttribute"/>; values are written with <see cref="Ddn"/>. The provider key is saved as
///          <c>provider</c>, the identifier as <c>id</c>.</para>
///          <para>Opening, closing and transactions are serialized. Events are raised on the thread that performed the operation;
///          handlers must not wait for other operations of the provider.</para>
///          <para>A provider can work as guest on the connection of a host (<see cref="IDbGuestProvider"/>). While a host is
///          attached, connection, transaction, state, opening and closing, additional connections, cloning, credentials, name,
///          identifier and parent are those of the host, and the events of the host are raised as events of this provider.
///          Catalog, language and interpreter stay with this provider.</para></remarks>
/// <example><code>
/// public sealed class PostgreSqlProvider: DbProviderBase
/// {
///     public string Server { get; set; } = "localhost";
///     public int Port { get; set; } = 5432;
///     public string Database { get; set; } = "";
///     public string User { get; set; } = "";
///     [DbSecret] public string Password { get; set; } = "";
///
///     protected override string _BuildConnectionString() { ... }
///     protected override DbConnection _CreateConnection(string connectionString) { ... }
///     protected override ICatalog _CreateCatalog() { ... }
/// }
///
/// [DbProvider("postgresql", "PostgreSQL")]
/// public sealed class PostgreSqlProviderDescriptor: DbProviderDescriptor&lt;PostgreSqlProvider&gt;
/// { ... }
/// </code></example>
public abstract class DbProviderBase: IDbProvider, IDbGuestProvider, IDbCapabilities, IConnectionItem, IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Element name of the provider key.</summary>
	internal const string _PROVIDER_ELEMENT = "provider";

	/// <summary>Element name of the identifier.</summary>
	internal const string _ID_ELEMENT = "id";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings per provider type.</summary>
	private static readonly ConcurrentDictionary<Type, (PropertyInfo Property, string Name, bool Secret)[]> _Settings = new();

	/// <summary>Credentials of this session per identifier, with the connection string they have been set for.</summary>
	private static readonly ConcurrentDictionary<string, (string Base, string UserName, string Password)> _Credentials = new(StringComparer.Ordinal);

	/// <summary>Names of the SSH tunnel settings.</summary>
	internal static readonly HashSet<string> _SshSettings = new(StringComparer.Ordinal)
	{
		nameof(SshEnabled), nameof(SshHost), nameof(SshPort), nameof(SshUser), nameof(SshAuthentication), nameof(SshPassword),
		nameof(SshKeyFile), nameof(SshKeyPassphrase), nameof(SshTargetHost), nameof(SshTargetPort)
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for opening, closing and transactions.</summary>
	private readonly SemaphoreSlim _Lock = new(1, 1);

	/// <summary>Lock for the catalog.</summary>
	private readonly object _CatalogLock = new();

	/// <summary>Descriptor, NULL if it has not been looked up yet.</summary>
	private DbProviderDescriptor? _Descriptor;

	/// <summary>Connection, NULL if the provider is not open.</summary>
	private DbConnection? _Connection = null;

	/// <summary>Current transaction.</summary>
	private DbTransaction? _Transaction = null;

	/// <summary>Catalog, NULL if it has not been created.</summary>
	private ICatalog? _Catalog = null;

	/// <summary>Connection state.</summary>
	private volatile DbProviderState _State = DbProviderState.CLOSED;

	/// <summary>Identifier.</summary>
	internal string _Id = StringOp.Unique();

	/// <summary>Folder that contains the provider.</summary>
	internal ConnectionFolder? _Parent = null;

	/// <summary>Provider this provider has been cloned from, NULL if it is not a clone.</summary>
	internal DbProviderBase? _Origin = null;

	/// <summary>Connection file that relative paths are resolved against while the provider is not part of a connection file.</summary>
	private ConnectionFile? _BaseFile = null;

	/// <summary>Host, NULL if the provider works on its own.</summary>
	private IDbProvider? _Host = null;

	/// <summary>Name.</summary>
	private string _Name = string.Empty;

	/// <summary>Protected secrets that could not be read, per element name, NULL if there are none.</summary>
	/// <remarks>A secret protected by another user or on another machine is kept and saved again unchanged as long as its setting
	///          stays empty, so that opening the file elsewhere does not destroy it.</remarks>
	private Dictionary<string, string>? _Unreadable = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>The descriptor is the one registered for the concrete type (see <see cref="DbProviders.Find(Type)"/>); it is
	///          looked up on first access. A new provider gets a new <see cref="Id"/> created with
	///          <see cref="StringOp.Unique"/>.</remarks>
	protected DbProviderBase()
	{
		_Descriptor = null;
	}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="descriptor">Descriptor.</param>
	/// <exception cref="ArgumentNullException">Thrown when the descriptor is NULL.</exception>
	protected DbProviderBase(DbProviderDescriptor descriptor)
	{
		ArgumentNullException.ThrowIfNull(descriptor);
		_Descriptor = descriptor;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if secrets are protected when the configuration is saved.</summary>
	/// <remarks>Secrets are protected if they are saved, the platform supports it, and the provider is not part of an encrypted
	///          connection file, whose contents are encrypted as a whole.</remarks>
	private bool _ProtectsSecrets
	{
		get { return (SaveSecrets && _SecretProtection._IsAvailable && (!(Parent?.File.IsEncrypted ?? _BaseFile?.IsEncrypted ?? false))); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings of a provider type.</summary>
	/// <remarks>The SSH settings only belong to types with <see cref="DbSshTunnelAttribute"/>.</remarks>
	/// <param name="t">Provider type.</param>
	/// <returns>Returns the setting properties with their element names and secret flags.</returns>
	private static (PropertyInfo Property, string Name, bool Secret)[] _GetSettings(Type t)
	{
		return _Settings.GetOrAdd(t, m => m.GetProperties(BindingFlags.Instance | BindingFlags.Public)
										   .Where(n => (n.GetIndexParameters().Length == 0) && (n.GetMethod?.IsPublic ?? false) &&
													   (n.SetMethod?.IsPublic ?? false) && (n.GetCustomAttribute<Ddn.IgnoreAttribute>() is null) &&
													   ((n.DeclaringType != typeof(DbProviderBase)) || (!_SshSettings.Contains(n.Name)) ||
														m.IsDefined(typeof(DbSshTunnelAttribute), true)))
										   .Select(n => (n, (n.GetCustomAttribute<Ddn.SerializeAttribute>()?.Name ?? n.Name),
														 (n.GetCustomAttribute<DbSecretAttribute>() is not null)))
										   .ToArray());
	}


	/// <summary>Expands environment variables and a leading <c>~</c> in a path.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the expanded path; an empty path stays empty.</returns>
	private static string _ExpandPath(string path)
	{
		if(string.IsNullOrWhiteSpace(path)) { return string.Empty; }

		string rval = Environment.ExpandEnvironmentVariables(path.Trim());
		if((rval == "~") || rval.StartsWith("~/") || rval.StartsWith("~\\"))
		{
			rval = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), rval.Substring(1).TrimStart('/', '\\'));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Changes the state.</summary>
	/// <param name="state">New state.</param>
	/// <returns>Returns the event arguments, NULL if the state has not changed.</returns>
	private DbProviderStateEventArgs? _SetState(DbProviderState state)
	{
		DbProviderState old = _State;

		if(old == state) { return null; }
		_State = state;

		return new(old, state);
	}


	/// <summary>Saves the configuration.</summary>
	/// <param name="target">Target element.</param>
	/// <param name="secrets">Determines if secrets are saved.</param>
	/// <param name="protect">Determines if saved secrets are protected (see <see cref="_SecretProtection"/>).</param>
	/// <param name="all">Determines if settings that do not apply are saved as well; otherwise they are removed from the target.</param>
	/// <remarks>Protected are the settings marked with <see cref="DbSecretAttribute"/> and the enhanced connection string if it
	///          contains secrets. A protected secret that could not be read on loading is saved again unchanged while its setting
	///          is empty.</remarks>
	private void _Save(DdnElement target, bool secrets, bool protect, bool all)
	{
		HashSet<string> skip = (all ? [] : DbProviderSetting._GetAll(GetType()).Where(m => !IsApplicable(m)).Select(m => m.Name).ToHashSet());

		target.Set(_PROVIDER_ELEMENT, Descriptor.Key);
		target.Set(_ID_ELEMENT, _Id);

		foreach((PropertyInfo Property, string Name, bool Secret) i in _GetSettings(GetType()))
		{
			if((i.Secret && (!secrets)) || skip.Contains(i.Property.Name))
			{
				target.Remove(i.Name);
				continue;
			}
			object? value = i.Property.GetValue(this);
			bool enhanced = (i.Property.Name == nameof(EnhancedConnectionString));
			if((!secrets) && enhanced) { value = _RemoveSecrets((string?) value); }

			if(secrets && (i.Secret || enhanced) && (value is string text))
			{
				string? data = null;
				if(text.Length == 0)
				{
					if(_Unreadable is not null) { _Unreadable.TryGetValue(i.Name, out data); }
				}
				else if(protect && (i.Secret || (_RemoveSecrets(text) != text))) { data = _SecretProtection._Protect(text); }

				if(data is not null)
				{
					target.Remove(i.Name);
					target.Element(i.Name).Set(_SecretProtection._ELEMENT, data);
					continue;
				}
			}

			if(target[i.Name][_SecretProtection._ELEMENT].Exists) { target.Remove(i.Name); }
			Ddn.Serialize(value, target.Element(i.Name));
		}
	}


	/// <summary>Throws an exception if the settings of the connection contain errors.</summary>
	/// <remarks>Errors of secrets are ignored: they can be given for the session (<see cref="SetCredentials"/>) or asked for when the
	///          connection fails.</remarks>
	/// <exception cref="DbSettingsException">Thrown when <see cref="ValidateSettings"/> finds an error in a setting of the connection
	///                                       or in the settings as a whole.</exception>
	private void _ThrowOnSettingErrors()
	{
		IReadOnlyList<DbProviderSetting> settings = DbProviderSetting._GetAll(GetType());
		IReadOnlyList<DbSettingIssue> issues = ValidateSettings();

		bool _IsRelevant(DbSettingIssue issue)
		{
			if(!issue.IsError) { return false; }
			if(issue.Setting is null) { return true; }

			DbProviderSetting? setting = settings.FirstOrDefault(m => m.Name == issue.Setting);
			return ((setting is null) || (setting.IsConnectionSetting && (!setting.IsSecret)));
		}

		if(issues.Any(_IsRelevant)) { throw new DbSettingsException(issues); }
	}


	/// <summary>Gets the connection string of the configuration, without the credentials of the session.</summary>
	/// <returns>Returns the connection string.</returns>
	private string _GetBaseConnectionString()
	{
		return (string.IsNullOrWhiteSpace(EnhancedConnectionString) ? _BuildConnectionString() : _PrepareEnhancedConnectionString(EnhancedConnectionString));
	}


	/// <summary>Replaces the user name and the password of a connection string with the credentials of the session.</summary>
	/// <param name="connectionString">Connection string of the configuration.</param>
	/// <returns>Returns the connection string to use; it is unchanged if there are no credentials for it.</returns>
	private string _ApplyCredentials(string connectionString)
	{
		if(!SupportsCredentials) { return connectionString; }
		if(!_Credentials.TryGetValue(_Id, out (string Base, string UserName, string Password) c)) { return connectionString; }
		if(!string.Equals(c.Base, connectionString, StringComparison.Ordinal)) { return connectionString; }

		try
		{
			DbConnectionStringBuilder rval = new(_UsesOdbcRules) { ConnectionString = connectionString };
			if(c.UserName.Length > 0)
			{
				foreach(string i in _UserKeywords) { rval.Remove(i); }
				rval[_UserKeywords[0]] = c.UserName;
			}
			foreach(string i in _PasswordKeywords) { rval.Remove(i); }
			if(c.Password.Length > 0) { rval[_PasswordKeywords[0]] = c.Password; }

			// the builder drops empty values; ODBC needs the empty password, so it replaces one of the data source
			if((c.Password.Length == 0) && _UsesOdbcRules) { return (rval.ConnectionString.TrimEnd(';') + ";" + _PasswordKeywords[0] + "="); }
			return rval.ConnectionString;
		}
		catch(ArgumentException) { return connectionString; }
	}


	/// <summary>Rolls back and disposes the current transaction, ignoring errors.</summary>
	/// <returns>Returns the event arguments, NULL if there was no transaction.</returns>
	private async Task<DbTransactionEventArgs?> _DiscardTransactionAsync()
	{
		DbTransaction? tx = _Transaction;

		if(tx is null) { return null; }
		_Transaction = null;

		try
		{
			await tx.RollbackAsync().ConfigureAwait(false);
		}
		catch(Exception) {}
		await tx.DisposeAsync().ConfigureAwait(false);

		return new(DbTransactionChange.ROLLED_BACK, tx);
	}



	/// <summary>Gets the settings of the SSH tunnel for a connection string.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the settings and the endpoint of the database in the connection string.</returns>
	/// <exception cref="DbSshException">Thrown when the provider cannot determine a single endpoint.</exception>
	private (DbSshTunnelSettings Settings, DbEndpoint Original) _GetSshSettings(string connectionString)
	{
		DbEndpoint? original = null;
		try
		{
			original = _GetEndpoint(connectionString);
		}
		catch(Exception ex) when (ex is ArgumentException or FormatException) {}

		if(original is null)
		{
			throw new DbSshException(DbSshErrorKind.NO_ENDPOINT, "databases:ssh.error.noendpoint".LookUp("The connection has no single host and port that can be reached through an SSH tunnel."));
		}

		DbEndpoint target = new((string.IsNullOrWhiteSpace(SshTargetHost) ? original.Host : SshTargetHost.Trim()),
								((SshTargetPort > 0) ? SshTargetPort : original.Port));
		DbSshTunnelSettings settings = new()
		{
			Host = SshHost.Trim(),
			Port = ((SshPort > 0) ? SshPort : DbSsh.DEFAULT_PORT),
			User = SshUser.Trim(),
			Authentication = SshAuthentication,
			Password = SshPassword,
			KeyFile = _ExpandPath(SshKeyFile),
			KeyPassphrase = SshKeyPassphrase,
			Target = target
		};
		return (settings, original);
	}


	/// <summary>Creates a connection and opens it, through the SSH tunnel if one is configured.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the open connection; it is not prepared yet.</returns>
	private async Task<DbConnection> _CreateOpenConnectionAsync(CancellationToken cancellationToken)
	{
		string cs = ConnectionString;
		_SshLease? lease = null;

		if(SshEnabled && SupportsSshTunnel)
		{
			(DbSshTunnelSettings settings, DbEndpoint original) = _GetSshSettings(cs);
			lease = await _SshTunnels._AcquireAsync(settings, cancellationToken).ConfigureAwait(false);
			cs = _SetEndpoint(cs, lease.Tunnel.LocalEndpoint, original);
		}

		DbConnection rval;
		try
		{
			rval = _CreateConnection(cs);
		}
		catch(Exception)
		{
			lease?.Dispose();
			throw;
		}

		Exception? error = lease?.Tunnel.LastError;
		try
		{
			lease?._Bind(rval);
			await rval.OpenAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex)
		{
			await rval.DisposeAsync().ConfigureAwait(false);
			lease?.Dispose();

			// the driver only sees a closed socket; the tunnel knows why
			if((lease is not null) && (ex is not OperationCanceledException) && (lease.Tunnel.LastError is Exception tunnel) && (!ReferenceEquals(tunnel, error)))
			{
				throw new DbSshException(DbSshErrorKind.FORWARDING, tunnel.Message, ex);
			}
			throw;
		}
		return rval;
	}


	/// <summary>Checks the SSH tunnel settings.</summary>
	/// <param name="issues">Issues; the issues found are added.</param>
	private void _ValidateSshSettings(ICollection<DbSettingIssue> issues)
	{
		if((!SshEnabled) || (!SupportsSshTunnel)) { return; }

		if(!DbSsh.IsAvailable)
		{
			issues.Add(new(nameof(SshEnabled), "databases:ssh.error.notavailable".LookUp("SSH support is not installed.")));
		}

		if((SshPort < 0) || (SshPort > 65535))
		{
			issues.Add(new(nameof(SshPort), "databases:ssh.error.port".LookUp("The port must be between 1 and 65535.")));
		}
		if((SshTargetPort < 0) || (SshTargetPort > 65535))
		{
			issues.Add(new(nameof(SshTargetPort), "databases:ssh.error.port".LookUp("The port must be between 1 and 65535.")));
		}

		if((SshAuthentication == DbSshAuthentication.KEY_FILE) && (!string.IsNullOrWhiteSpace(SshKeyFile)) && (!File.Exists(_ExpandPath(SshKeyFile))))
		{
			issues.Add(new(nameof(SshKeyFile), "databases:ssh.error.keyfile".LookUp("The key file does not exist."), DbSettingIssueSeverity.WARNING));
		}

		string cs = _GetBaseConnectionString();
		int count = issues.Count;
		_ValidateSshTunnel(cs, issues);

		bool endpoint;
		try
		{
			endpoint = (_GetEndpoint(cs) is not null);
		}
		catch(Exception) { endpoint = false; }

		if((!endpoint) && (!issues.Skip(count).Any(m => m.IsError)))
		{
			issues.Add(new(nameof(SshEnabled), "databases:ssh.error.noendpoint".LookUp("The connection has no single host and port that can be reached through an SSH tunnel.")));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the connection file of the provider, NULL if it is not part of a connection file.</summary>
	/// <remarks>A clone that has not been added to a folder returns the file of the provider it has been cloned from, so that
	///          relative paths are resolved the same way, for example when a changed copy is tested. A provider that is not part of a
	///          connection file returns the file set with <see cref="SetBaseFile"/>.</remarks>
	protected ConnectionFile? _ConnectionFile
	{
		get
		{
			try
			{
				return ((_Parent ?? _Origin?._Parent)?.File ?? _BaseFile ?? _Origin?._BaseFile);
			}
			catch(InvalidOperationException) { return null; }
		}
	}


	/// <summary>Gets the catalog if it has been created, without creating it.</summary>
	/// <remarks>Used by changes of the session that the catalog connection has to follow, so that a catalog that is not used is not
	///          created and does not open a connection.</remarks>
	protected ICatalog? _CreatedCatalog
	{
		get
		{
			lock(_CatalogLock) { return _Catalog; }
		}
	}



	/// <summary>Gets if the provider can open its connections through an SSH tunnel.</summary>
	/// <remarks>Providers that support tunnels are marked with <see cref="DbSshTunnelAttribute"/> and implement
	///          <see cref="_GetEndpoint"/> and <see cref="_SetEndpoint"/>; the default implementation returns if the type has the
	///          attribute. Without support the SSH settings are not shown and not saved.</remarks>
	protected virtual bool _SupportsSshTunnel
	{
		get { return GetType().IsDefined(typeof(DbSshTunnelAttribute), true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keywords of a connection string that contain secrets.</summary>
	/// <remarks>The default implementation returns <c>Password</c> and <c>Pwd</c>. Comparison ignores case.</remarks>
	protected virtual IReadOnlyList<string> _SecretKeywords
	{
		get { return ["Password", "Pwd"]; }
	}


	/// <summary>Gets the keywords of a connection string for the user name; the first one is used to set it.</summary>
	/// <remarks>Used by <see cref="SetCredentials"/>. The default implementation returns an empty list, so the provider does not
	///          support credentials. Comparison ignores case.</remarks>
	protected virtual IReadOnlyList<string> _UserKeywords
	{
		get { return []; }
	}


	/// <summary>Gets the keywords of a connection string for the password of the sign-in; the first one is used to set it.</summary>
	/// <remarks>Used by <see cref="SetCredentials"/>; unlike <see cref="_SecretKeywords"/>, other secrets such as passwords of
	///          certificates are not included. The default implementation returns an empty list. Comparison ignores case.</remarks>
	protected virtual IReadOnlyList<string> _PasswordKeywords
	{
		get { return []; }
	}


	/// <summary>Gets if connection strings follow the rules of ODBC, where values are quoted with braces (<c>{…}</c>).</summary>
	/// <remarks>Used when secrets are removed from <see cref="EnhancedConnectionString"/>. The default implementation returns
	///          FALSE.</remarks>
	protected virtual bool _UsesOdbcRules
	{
		get { return false; }
	}


	/// <summary>Removes the secrets from a connection string before it is saved without secrets.</summary>
	/// <remarks>The default implementation removes the keywords of <see cref="_SecretKeywords"/>. DBMS implementations whose
	///          connection strings can hold secrets elsewhere, for example in a URI, override it.</remarks>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the connection string without secrets; a connection string without secrets or one that cannot be
	///          parsed is returned unchanged.</returns>
	protected virtual string? _RemoveSecrets(string? connectionString)
	{
		if(string.IsNullOrWhiteSpace(connectionString)) { return connectionString; }

		try
		{
			DbConnectionStringBuilder rval = new(_UsesOdbcRules) { ConnectionString = connectionString };
			bool removed = false;

			foreach(string i in _SecretKeywords) { removed |= rval.Remove(i); }
			return (removed ? rval.ConnectionString : connectionString);
		}
		catch(ArgumentException) { return connectionString; }
	}


	/// <summary>Builds the connection string from the single settings.</summary>
	/// <remarks>Implementations use the builder of the driver, never concatenation.</remarks>
	/// <returns>Returns the connection string.</returns>
	protected abstract string _BuildConnectionString();


	/// <summary>Prepares an enhanced connection string before it is used.</summary>
	/// <remarks>The default implementation returns the connection string unchanged. Implementations can resolve relative paths
	///          or add required keywords.</remarks>
	/// <param name="connectionString">Enhanced connection string.</param>
	/// <returns>Returns the connection string to use.</returns>
	protected virtual string _PrepareEnhancedConnectionString(string connectionString)
	{
		return connectionString;
	}


	/// <summary>Gets the endpoint of the database server from a connection string.</summary>
	/// <remarks>Called for SSH tunnels (<see cref="SshEnabled"/>) with the final connection string, so it covers
	///          <see cref="EnhancedConnectionString"/> as well. Implementations parse it with the builder of the driver. The default
	///          implementation returns NULL.</remarks>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the endpoint, NULL if the connection string has no single TCP endpoint, for example a list of hosts, a
	///          local pipe or a net service name.</returns>
	protected virtual DbEndpoint? _GetEndpoint(string connectionString)
	{
		return null;
	}


	/// <summary>Replaces the endpoint of the database server in a connection string.</summary>
	/// <remarks>Called for SSH tunnels with the local endpoint of the tunnel. Implementations use the builder of the driver and can
	///          use the original endpoint, for example for the host name the server certificate is checked against. The default
	///          implementation throws <see cref="NotSupportedException"/>.</remarks>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="endpoint">New endpoint.</param>
	/// <param name="original">Original endpoint, as returned by <see cref="_GetEndpoint"/>.</param>
	/// <returns>Returns the changed connection string.</returns>
	/// <exception cref="NotSupportedException">Thrown when the provider does not support SSH tunnels.</exception>
	protected virtual string _SetEndpoint(string connectionString, DbEndpoint endpoint, DbEndpoint original)
	{
		throw new NotSupportedException("The provider does not support SSH tunnels.");
	}


	/// <summary>Checks the connection for an SSH tunnel.</summary>
	/// <remarks>Called by <see cref="ValidateSettings"/> while <see cref="SshEnabled"/> is set and the provider supports SSH tunnels,
	///          with the connection string without the credentials of the session. Implementations report why the connection
	///          cannot be tunnelled (errors) and what may fail through a tunnel (warnings), for example the check of the host name
	///          in the server certificate. If no error is added and <see cref="_GetEndpoint"/> returns NULL, a general error is
	///          reported. The default implementation does nothing.</remarks>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="issues">Issues; add the issues found.</param>
	protected virtual void _ValidateSshTunnel(string connectionString, ICollection<DbSettingIssue> issues)
	{}


	/// <summary>Creates a new, closed connection.</summary>
	/// <param name="connectionString">Connection string, see <see cref="ConnectionString"/>.</param>
	/// <returns>Returns the connection.</returns>
	protected abstract DbConnection _CreateConnection(string connectionString);


	/// <summary>Creates the catalog for this provider.</summary>
	/// <remarks>Called when <see cref="Catalog"/> is accessed and no catalog exists. The catalog is disposed when the provider
	///          is closed, so its connection is closed too; a new catalog is created on the next access. Implementations
	///          usually derive from <see cref="CatalogBase"/>.</remarks>
	/// <returns>Returns the catalog.</returns>
	protected abstract ICatalog _CreateCatalog();


	/// <summary>Called after a connection has been opened, before it is used.</summary>
	/// <remarks>Called for the main connection and for every connection opened by <see cref="OpenConnectionAsync"/>.
	///          Implementations can set session options here. The default implementation does nothing.</remarks>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection is prepared.</returns>
	protected virtual Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		return Task.CompletedTask;
	}


	/// <summary>Called after the main connection has been opened and prepared (<see cref="_PrepareConnectionAsync"/>), before the
	///          provider becomes <see cref="DbProviderState.OPEN"/>.</summary>
	/// <remarks>Called only for the main connection, while the state is <see cref="DbProviderState.OPENING"/>. Hosts recognize the
	///          database here, so the guest is in place when the provider is open. An exception makes opening fail. The default
	///          implementation does nothing.</remarks>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection is prepared.</returns>
	protected virtual Task _PrepareMainConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		return Task.CompletedTask;
	}


	/// <summary>Gets if a setting applies to the current values of the other settings.</summary>
	/// <remarks>Called by <see cref="IsApplicable(DbProviderSetting)"/> for settings that are not excluded by
	///          <see cref="EnhancedConnectionString"/>. The default implementation evaluates the
	///          <see cref="DbSettingConditionAttribute"/>s of the setting. Override it for rules that the attributes cannot express;
	///          conditions of other settings that refer to this setting do not see the override.</remarks>
	/// <param name="setting">Setting.</param>
	/// <returns>Returns TRUE if the setting applies, otherwise returns FALSE.</returns>
	protected virtual bool _IsApplicable(DbProviderSetting setting)
	{
		return setting.IsApplicable(this);
	}


	/// <summary>Checks the settings in combination.</summary>
	/// <remarks>Called by <see cref="ValidateSettings"/> after the required settings have been checked. Only check settings that
	///          apply (<see cref="IsApplicable(DbProviderSetting)"/>). The default implementation does nothing.</remarks>
	/// <param name="issues">Issues; add the issues found.</param>
	protected virtual void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{}


	/// <summary>Raises the <see cref="StateChanged"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void _OnStateChanged(DbProviderStateEventArgs e)
	{
		StateChanged?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="TransactionChanged"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void _OnTransactionChanged(DbTransactionEventArgs e)
	{
		TransactionChanged?.Invoke(this, e);
	}


	/// <summary>Forgets the current transaction after the database has ended it on its own, and raises
	///          <see cref="TransactionChanged"/>.</summary>
	/// <remarks>DBMS implementations call it when the server has committed or rolled back the transaction without the provider,
	///          for example with <c>COMMIT</c> inside a batch or after an error that ends the transaction. The transaction is
	///          disposed without a rollback; errors are ignored. As guest, the transaction of the host provider is forgotten.</remarks>
	/// <param name="committed">Determines if the database has committed the transaction; FALSE if it has rolled it back.</param>
	/// <returns>Returns TRUE if a transaction has been forgotten, FALSE if none was open.</returns>
	protected internal async Task<bool> _EndTransactionAsync(bool committed)
	{
		DbTransaction? tx;

		if(_Host is not null) { return ((_Host is DbProviderBase host) && await host._EndTransactionAsync(committed).ConfigureAwait(false)); }

		await _Lock.WaitAsync().ConfigureAwait(false);
		try
		{
			tx = _Transaction;
			if(tx is null) { return false; }

			_Transaction = null;
			try { await tx.DisposeAsync().ConfigureAwait(false); }
			catch(Exception) {}
		}
		finally { _Lock.Release(); }

		_OnTransactionChanged(new((committed ? DbTransactionChange.COMMITTED : DbTransactionChange.ROLLED_BACK), tx));
		return true;
	}


	/// <summary>Raises the <see cref="MessageReceived"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void _OnMessageReceived(DbMessageEventArgs e)
	{
		MessageReceived?.Invoke(this, e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the provider can open its connections through an SSH tunnel.</summary>
	[Ddn.Ignore]
	public bool SupportsSshTunnel
	{
		get { return _SupportsSshTunnel; }
	}


	/// <summary>Gets or sets if the connections are opened through an SSH tunnel.</summary>
	/// <remarks>The tunnel forwards a local port to the host and port of the connection (or to <see cref="SshTargetHost"/> and
	///          <see cref="SshTargetPort"/>), as the SSH server sees them. Tunnels are shared, see <see cref="DbSsh"/>.</remarks>
	[DbSetting("databases:setting.sshenabled", "Connect through SSH", Order = 700, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false)]
	public bool SshEnabled
	{
		get; set;
	} = false;


	/// <summary>Gets or sets the host name or IP address of the SSH server.</summary>
	[DbSetting("databases:setting.sshhost", "SSH server", Order = 710, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false, Required = true,
			   Description = "Host name or IP address of the SSH server.")]
	[DbSettingCondition(nameof(SshEnabled), true)]
	public string SshHost
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the port of the SSH server.</summary>
	[DbSetting("databases:setting.sshport", "SSH port", Order = 720, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false)]
	[DbSettingCondition(nameof(SshEnabled), true)]
	public int SshPort
	{
		get; set;
	} = DbSsh.DEFAULT_PORT;


	/// <summary>Gets or sets the user name on the SSH server.</summary>
	[DbSetting("databases:setting.sshuser", "SSH user", Order = 730, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false, Required = true)]
	[DbSettingCondition(nameof(SshEnabled), true)]
	public string SshUser
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets how the tunnel signs in to the SSH server.</summary>
	[DbSetting("databases:setting.sshauthentication", "SSH sign-in", Order = 740, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false)]
	[DbSettingCondition(nameof(SshEnabled), true)]
	public DbSshAuthentication SshAuthentication
	{
		get; set;
	} = DbSshAuthentication.PASSWORD;


	/// <summary>Gets or sets the password on the SSH server, empty to ask for it.</summary>
	[DbSetting("databases:setting.sshpassword", "SSH password", Order = 750, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false,
			   Description = "Empty asks for the password when connecting.")]
	[DbSettingCondition(nameof(SshEnabled), true)]
	[DbSettingCondition(nameof(SshAuthentication), DbSshAuthentication.PASSWORD)]
	[DbSecret]
	public string SshPassword
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the private key file.</summary>
	/// <remarks>OpenSSH, PEM, PKCS#8 and PuTTY (.ppk) keys are supported. Environment variables and a leading <c>~</c> are expanded.</remarks>
	[DbSetting("databases:setting.sshkeyfile", "Private key", Order = 760, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false, Required = true,
			   Editor = DbSettingEditor.FILE, Filter = "Private keys|id_*;*.pem;*.key;*.ppk|*|*.*")]
	[DbSettingCondition(nameof(SshEnabled), true)]
	[DbSettingCondition(nameof(SshAuthentication), DbSshAuthentication.KEY_FILE)]
	public string SshKeyFile
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the passphrase of the private key, empty to ask for it if the key needs one.</summary>
	[DbSetting("databases:setting.sshkeypassphrase", "Key passphrase", Order = 770, Group = "databases:group.ssh", GroupText = "SSH tunnel", Connection = false,
			   Description = "Empty asks for the passphrase if the key needs one.")]
	[DbSettingCondition(nameof(SshEnabled), true)]
	[DbSettingCondition(nameof(SshAuthentication), DbSshAuthentication.KEY_FILE)]
	[DbSecret]
	public string SshKeyPassphrase
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the host the SSH server forwards to, empty for the host of the connection.</summary>
	/// <remarks>The host is resolved by the SSH server. Enter <c>localhost</c> if the database runs on the SSH server and only
	///          listens there.</remarks>
	[DbSetting("databases:setting.sshtargethost", "Database host (seen from the SSH server)", Order = 780, Group = "databases:group.ssh", GroupText = "SSH tunnel",
			   Connection = false, Description = "Empty uses the host of the connection. Enter localhost if the database only listens on the SSH server itself.")]
	[DbSettingCondition(nameof(SshEnabled), true)]
	public string SshTargetHost
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the port the SSH server forwards to, 0 for the port of the connection.</summary>
	[DbSetting("databases:setting.sshtargetport", "Database port (seen from the SSH server)", Order = 790, Group = "databases:group.ssh", GroupText = "SSH tunnel",
			   Connection = false, Description = "0 uses the port of the connection.")]
	[DbSettingCondition(nameof(SshEnabled), true)]
	public int SshTargetPort
	{
		get; set;
	} = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the connection file that relative paths are resolved against while the provider is not part of a connection file.</summary>
	/// <remarks>The client sets the file for new providers that are edited and tested before they are added to a folder. Clones of the
	///          provider resolve relative paths the same way. Once the provider is part of a connection file, the file it belongs to is
	///          used.</remarks>
	/// <param name="file">Connection file, NULL to resolve relative paths against the current directory.</param>
	public void SetBaseFile(ConnectionFile? file)
	{
		_BaseFile = file;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles state changes of the connection: a connection that breaks or is closed while the provider is open (for
	///          example because the server has terminated the session) makes the provider <see cref="DbProviderState.BROKEN"/>.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>Some drivers, Npgsql among them, report a broken connection as <see cref="ConnectionState.Closed"/>. The provider
	///          closes its connection only in <see cref="CloseAsync"/>, after removing this handler.</remarks>
	private void _Connection_StateChange(object sender, StateChangeEventArgs e)
	{
		if((e.CurrentState is ConnectionState.Broken or ConnectionState.Closed) && (_State == DbProviderState.OPEN))
		{
			DbProviderStateEventArgs? args = _SetState(DbProviderState.BROKEN);
			if(args is not null) { _OnStateChanged(args); }
		}
	}



	/// <summary>Raises state changes of the host as own events.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Host_StateChanged(object? sender, DbProviderStateEventArgs e)
	{
		_OnStateChanged(e);
	}


	/// <summary>Raises transaction changes of the host as own events.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Host_TransactionChanged(object? sender, DbTransactionEventArgs e)
	{
		_OnTransactionChanged(e);
	}


	/// <summary>Raises messages of the host as own events.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Host_MessageReceived(object? sender, DbMessageEventArgs e)
	{
		_OnMessageReceived(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbProvider                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when the provider type is not registered.</exception>
	[Ddn.Ignore]
	public DbProviderDescriptor Descriptor
	{
		get
		{
			return (_Descriptor ??= (DbProviders.Find(GetType()) ??
									 throw new InvalidOperationException($"Provider type {GetType().FullName} is not registered.")));
		}
	}


	/// <inheritdoc/>
	[DbSetting("databases:setting.name", "Name", Order = 0, Required = true, Connection = false)]
	public string Name
	{
		get { return (_Host?.Name ?? _Name); }
		set { _Name = value; }
	}


	/// <inheritdoc/>
	[Ddn.Ignore]
	public string Id
	{
		get { return (_Host?.Id ?? _Id); }
	}


	/// <inheritdoc/>
	[DbSetting("databases:setting.enhancedconnectionstring", "Connection string", Order = 10, Editor = DbSettingEditor.CONNECTION_STRING, Connection = false,
			   Description = "A complete connection string with all settings of the connection.")]
	public string EnhancedConnectionString
	{
		get; set;
	} = string.Empty;


	/// <inheritdoc/>
	[Ddn.Ignore]
	public string ConnectionString
	{
		get { return (_Host?.ConnectionString ?? _ApplyCredentials(_GetBaseConnectionString())); }
	}


	/// <inheritdoc/>
	[DbSetting("databases:setting.savesecrets", "Save passwords", Order = 910, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false)]
	public bool SaveSecrets
	{
		get; set;
	} = false;


	/// <inheritdoc/>
	[DbSetting("databases:setting.historymode", "History", Order = 920, Group = "databases:group.advanced", GroupText = "Advanced", Connection = false)]
	public DbHistoryMode HistoryMode
	{
		get; set;
	} = DbHistoryMode.PLAIN;


	/// <inheritdoc/>
	[Ddn.Ignore]
	public DbProviderState State
	{
		get { return (_Host?.State ?? _State); }
	}


	/// <inheritdoc/>
	[Ddn.Ignore]
	public DbConnection Connection
	{
		get { return (_Host?.Connection ?? _Connection ?? throw new InvalidOperationException("The provider is not open.")); }
	}


	/// <inheritdoc/>
	[Ddn.Ignore]
	public DbTransaction? Transaction
	{
		get { return ((_Host is null) ? _Transaction : _Host.Transaction); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns NULL; providers that know the current schema override it.</remarks>
	[Ddn.Ignore]
	public virtual string? CurrentSchema
	{
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>Hosts can return the catalog of their guest.</remarks>
	[Ddn.Ignore]
	public virtual ICatalog Catalog
	{
		get
		{
			lock(_CatalogLock)
			{
				return (_Catalog ??= _CreateCatalog());
			}
		}
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="DbProviderDescriptor.Language"/> of <see cref="Descriptor"/>.</remarks>
	[Ddn.Ignore]
	public virtual ISqlLanguage Language
	{
		get { return Descriptor.Language; }
	}


	/// <inheritdoc/>
	public event EventHandler<DbProviderStateEventArgs>? StateChanged;


	/// <inheritdoc/>
	public event EventHandler<DbTransactionEventArgs>? TransactionChanged;


	/// <inheritdoc/>
	public event EventHandler<DbMessageEventArgs>? MessageReceived;


	/// <inheritdoc/>
	public virtual async Task OpenAsync(CancellationToken cancellationToken = default)
	{
		DbProviderStateEventArgs? opening;
		DbProviderStateEventArgs? done;

		if(_Host is not null)
		{
			await _Host.OpenAsync(cancellationToken).ConfigureAwait(false);
			return;
		}

		_ThrowOnSettingErrors();

		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_State == DbProviderState.OPEN) { return; }

			opening = _SetState(DbProviderState.OPENING);
			if(opening is not null) { _OnStateChanged(opening); }

			DbConnection cn;
			try
			{
				cn = await _CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
			}
			catch(Exception)
			{
				done = _SetState(DbProviderState.CLOSED);
				if(done is not null) { _OnStateChanged(done); }
				throw;
			}

			try
			{
				await _PrepareConnectionAsync(cn, cancellationToken).ConfigureAwait(false);
				await _PrepareMainConnectionAsync(cn, cancellationToken).ConfigureAwait(false);
			}
			catch(Exception)
			{
				await cn.DisposeAsync().ConfigureAwait(false);

				done = _SetState(DbProviderState.CLOSED);
				if(done is not null) { _OnStateChanged(done); }
				throw;
			}

			cn.StateChange += _Connection_StateChange;
			_Connection = cn;
			done = _SetState(DbProviderState.OPEN);
		}
		finally { _Lock.Release(); }

		if(done is not null) { _OnStateChanged(done); }
	}


	/// <inheritdoc/>
	public virtual async Task CloseAsync()
	{
		DbTransactionEventArgs? tx;
		DbProviderStateEventArgs? done;
		ICatalog? catalog;

		if(_Host is not null)
		{
			await _Host.CloseAsync().ConfigureAwait(false);
			return;
		}

		await _Lock.WaitAsync().ConfigureAwait(false);
		try
		{
			tx = await _DiscardTransactionAsync().ConfigureAwait(false);

			lock(_CatalogLock)
			{
				catalog = _Catalog;
				_Catalog = null;
			}
			if(catalog is not null) { await catalog.DisposeAsync().ConfigureAwait(false); }

			if(_Connection is not null)
			{
				_Connection.StateChange -= _Connection_StateChange;
				await _Connection.DisposeAsync().ConfigureAwait(false);
				_Connection = null;
			}
			done = _SetState(DbProviderState.CLOSED);
		}
		finally { _Lock.Release(); }

		if(tx is not null) { _OnTransactionChanged(tx); }
		if(done is not null) { _OnStateChanged(done); }
	}


	/// <inheritdoc/>
	public virtual async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
	{
		if(_Host is not null) { return await _Host.OpenConnectionAsync(cancellationToken).ConfigureAwait(false); }

		_ThrowOnSettingErrors();
		DbConnection rval = await _CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			await _PrepareConnectionAsync(rval, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			await rval.DisposeAsync().ConfigureAwait(false);
			throw;
		}
		return rval;
	}


	/// <inheritdoc/>
	public virtual async Task TestAsync(CancellationToken cancellationToken = default)
	{
		DbConnection cn = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await cn.DisposeAsync().ConfigureAwait(false);
	}


	/// <inheritdoc/>
	public virtual async Task<DbTransaction> BeginTransactionAsync(IsolationLevel? isolationLevel = null, CancellationToken cancellationToken = default)
	{
		DbTransaction rval;

		if(_Host is not null) { return await _Host.BeginTransactionAsync(isolationLevel, cancellationToken).ConfigureAwait(false); }

		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_Transaction is not null) { throw new InvalidOperationException("A transaction is already active."); }

			rval = ((isolationLevel is null) ? await Connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
											 : await Connection.BeginTransactionAsync(isolationLevel.Value, cancellationToken).ConfigureAwait(false));
			_Transaction = rval;
		}
		finally { _Lock.Release(); }

		_OnTransactionChanged(new(DbTransactionChange.BEGUN, rval));
		return rval;
	}


	/// <inheritdoc/>
	public virtual async Task CommitAsync(CancellationToken cancellationToken = default)
	{
		DbTransaction tx;

		if(_Host is not null)
		{
			await _Host.CommitAsync(cancellationToken).ConfigureAwait(false);
			return;
		}

		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			tx = (_Transaction ?? throw new InvalidOperationException("No transaction is active."));

			await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
			_Transaction = null;
			await tx.DisposeAsync().ConfigureAwait(false);
		}
		finally { _Lock.Release(); }

		_OnTransactionChanged(new(DbTransactionChange.COMMITTED, tx));
	}


	/// <inheritdoc/>
	public virtual async Task RollbackAsync(CancellationToken cancellationToken = default)
	{
		DbTransaction tx;

		if(_Host is not null)
		{
			await _Host.RollbackAsync(cancellationToken).ConfigureAwait(false);
			return;
		}

		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			tx = (_Transaction ?? throw new InvalidOperationException("No transaction is active."));

			await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
			_Transaction = null;
			await tx.DisposeAsync().ConfigureAwait(false);
		}
		finally { _Lock.Release(); }

		_OnTransactionChanged(new(DbTransactionChange.ROLLED_BACK, tx));
	}


	/// <inheritdoc/>
	/// <remarks>Calls <see cref="DbProviderDescriptor.CreateInterpreter"/> of <see cref="Descriptor"/>.</remarks>
	public virtual ISqlInterpreter CreateInterpreter()
	{
		return Descriptor.CreateInterpreter(this);
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns TRUE if the provider has keywords for the user name and the password
	///          (<see cref="_UserKeywords"/>, <see cref="_PasswordKeywords"/>).</remarks>
	[Ddn.Ignore]
	public virtual bool SupportsCredentials
	{
		get { return (_Host?.SupportsCredentials ?? ((_UserKeywords.Count > 0) && (_PasswordKeywords.Count > 0))); }
	}


	/// <inheritdoc/>
	public virtual string GetUserName()
	{
		if(_Host is not null) { return _Host.GetUserName(); }
		if(!SupportsCredentials) { return string.Empty; }

		try
		{
			DbConnectionStringBuilder cs = new(_UsesOdbcRules) { ConnectionString = ConnectionString };
			foreach(string i in _UserKeywords)
			{
				if(!cs.TryGetValue(i, out object? value)) { continue; }

				string rval = (Convert.ToString(value) ?? string.Empty);
				if(_UsesOdbcRules && (rval.Length >= 2) && rval.StartsWith('{') && rval.EndsWith('}')) { rval = rval[1..^1].Replace("}}", "}"); }
				return rval;
			}
		}
		catch(Exception) {}
		return string.Empty;
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns FALSE.</remarks>
	public virtual bool IsAuthenticationError(Exception exception)
	{
		if(_Host is not null) { return _Host.IsAuthenticationError(exception); }
		return false;
	}


	/// <inheritdoc/>
	public void SetCredentials(string userName, string password)
	{
		ArgumentNullException.ThrowIfNull(userName);
		ArgumentNullException.ThrowIfNull(password);
		if(_Host is not null)
		{
			_Host.SetCredentials(userName, password);
			return;
		}
		if(!SupportsCredentials) { throw new NotSupportedException("The provider does not support credentials."); }

		_Credentials[_Id] = (_GetBaseConnectionString(), userName.Trim(), password);
	}


	/// <inheritdoc/>
	public void ClearCredentials()
	{
		if(_Host is not null)
		{
			_Host.ClearCredentials();
			return;
		}
		_Credentials.TryRemove(_Id, out _);
	}


	/// <inheritdoc/>
	/// <remarks>The clone gets all settings including secrets, regardless of <see cref="SaveSecrets"/>. Until it is added to a folder,
	///          it resolves relative paths against the connection file of this provider. A guest returns a clone of its host.</remarks>
	public virtual IDbProvider Clone(bool newId = false)
	{
		if(_Host is not null) { return _Host.Clone(newId); }

		DdnElement data = Ddn.Create();
		IDbProvider rval = Descriptor.Create();

		_Save(data, true, false, true);
		rval.Load(data);

		if(rval is DbProviderBase p)
		{
			p._Origin = this;
			if(newId) { p._Id = StringOp.Unique(); }
		}
		return rval;
	}


	/// <inheritdoc/>
	public virtual void Save(DdnElement target)
	{
		ArgumentNullException.ThrowIfNull(target);
		_Save(target, SaveSecrets, _ProtectsSecrets, false);
	}


	/// <inheritdoc/>
	/// <remarks><para>Settings that are missing in the source keep their current values.</para>
	///          <para>Protected secrets are decrypted. A secret that cannot be decrypted, for example because it has been protected by
	///          another user, is loaded as an empty string; it is kept and saved again as long as the setting stays empty.</para></remarks>
	public virtual void Load(DdnElement source)
	{
		ArgumentNullException.ThrowIfNull(source);

		string? id = source[_ID_ELEMENT].Value;
		if(!string.IsNullOrEmpty(id)) { _Id = id; }

		foreach((PropertyInfo Property, string Name, bool Secret) i in _GetSettings(GetType()))
		{
			DdnElement e = source[i.Name];

			if(!e.Exists) { continue; }

			DdnElement p = e[_SecretProtection._ELEMENT];
			if(p.Exists && (i.Property.PropertyType == typeof(string)))
			{
				string data = (p.Value ?? string.Empty);
				string? value = _SecretProtection._Unprotect(data);

				if(value is null) { (_Unreadable ??= new(StringComparer.Ordinal))[i.Name] = data; }
				else { _Unreadable?.Remove(i.Name); }

				i.Property.SetValue(this, (value ?? string.Empty));
				continue;
			}

			_Unreadable?.Remove(i.Name);
			i.Property.SetValue(this, Ddn.Deserialize(i.Property.PropertyType, e));
		}
	}


	/// <inheritdoc/>
	/// <remarks>Settings of the connection (<see cref="DbProviderSetting.IsConnectionSetting"/>) do not apply while
	///          <see cref="EnhancedConnectionString"/> is set, the SSH settings only if the provider supports SSH tunnels
	///          (<see cref="SupportsSshTunnel"/>); otherwise <see cref="_IsApplicable"/> decides.</remarks>
	public bool IsApplicable(DbProviderSetting setting)
	{
		ArgumentNullException.ThrowIfNull(setting);

		if(setting.IsConnectionSetting && (!string.IsNullOrWhiteSpace(EnhancedConnectionString))) { return false; }
		if(_SshSettings.Contains(setting.Name) && (!_SupportsSshTunnel)) { return false; }
		return _IsApplicable(setting);
	}


	/// <inheritdoc/>
	/// <remarks>Reports required settings that apply and are empty, then calls <see cref="_ValidateSettings"/>.</remarks>
	public IReadOnlyList<DbSettingIssue> ValidateSettings()
	{
		List<DbSettingIssue> rval = [];

		foreach(DbProviderSetting i in DbProviderSetting._GetAll(GetType()))
		{
			if(i.IsRequired && IsApplicable(i) && i.IsEmpty(this))
			{
				rval.Add(new(i.Name, "databases:setting.error.required".LookUp("Please enter \"$setting\".", ("setting", i.Text))));
			}
		}
		_ValidateSshSettings(rval);
		_ValidateSettings(rval);

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbCapabilities                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The base implementation supports everything.</remarks>
	public virtual bool Supports(string capability)
	{
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IConnectionItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[Ddn.Ignore]
	public ConnectionFolder? Parent
	{
		get { return (_Host?.Parent ?? _Parent); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbGuestProvider                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[Ddn.Ignore]
	public IDbProvider? HostProvider
	{
		get { return _Host; }
	}


	/// <inheritdoc/>
	public virtual void AttachHost(IDbProvider host)
	{
		ArgumentNullException.ThrowIfNull(host);
		if(ReferenceEquals(host, this)) { throw new ArgumentException("A provider cannot be its own host.", nameof(host)); }
		if(_Host is not null) { throw new InvalidOperationException("The provider already has a host."); }
		if(_State != DbProviderState.CLOSED) { throw new InvalidOperationException("The provider is open."); }

		_Host = host;
		host.StateChanged += _Host_StateChanged;
		host.TransactionChanged += _Host_TransactionChanged;
		host.MessageReceived += _Host_MessageReceived;
	}


	/// <inheritdoc/>
	public virtual async Task DetachHostAsync()
	{
		IDbProvider? host = _Host;
		if(host is null) { return; }

		host.StateChanged -= _Host_StateChanged;
		host.TransactionChanged -= _Host_TransactionChanged;
		host.MessageReceived -= _Host_MessageReceived;

		await ReleaseCatalogAsync().ConfigureAwait(false);
		_Host = null;
	}


	/// <inheritdoc/>
	/// <remarks>Calls <see cref="_PrepareConnectionAsync"/>.</remarks>
	public Task PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(connection);
		return _PrepareConnectionAsync(connection, cancellationToken);
	}


	/// <inheritdoc/>
	public async Task ReleaseCatalogAsync()
	{
		ICatalog? catalog;

		lock(_CatalogLock)
		{
			catalog = _Catalog;
			_Catalog = null;
		}
		if(catalog is not null) { await catalog.DisposeAsync().ConfigureAwait(false); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Closes the provider. A guest is detached from its host; the host stays open.</remarks>
	public virtual async ValueTask DisposeAsync()
	{
		if(_Host is not null) { await DetachHostAsync().ConfigureAwait(false); }
		else { await CloseAsync().ConfigureAwait(false); }
		GC.SuppressFinalize(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
