namespace Robbiblubber.Data.Databases;

using System.Reflection;



/// <summary>This class provides the SSH tunnels of providers.</summary>
/// <remarks><para>A provider with <see cref="DbProviderBase.SshEnabled"/> opens its connections through a tunnel. Tunnels with the
///          same settings (<see cref="DbSshTunnelSettings.Key"/>) are shared: all clones of a connection (windows, tabs, catalog)
///          use one SSH connection with one local port. A tunnel is closed <see cref="Linger"/> after the last connection that
///          uses it has been closed; a tunnel whose SSH connection has been lost is replaced on the next use.</para>
///          <para>The tunnels are opened by an <see cref="IDbSshConnector"/> from another assembly (SSH.NET), registered with
///          <see cref="Discover(Assembly)"/>; <see cref="DbProviders.Discover(IEnumerable{Type})"/> does this for every provider
///          assembly.</para>
///          <para>Tunnels are opened on the thread pool and cannot show anything themselves. The application sets the handlers
///          once at startup: rqoon shows dialogs, rqsh asks on the console. Without handlers, unknown host keys are rejected and
///          missing secrets are errors.</para></remarks>
public static class DbSsh
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default SSH port.</summary>
	public const int DEFAULT_PORT = 22;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connector, NULL if none has been registered.</summary>
	private static IDbSshConnector? _Connector = null;

	/// <summary>Priority of the connector.</summary>
	private static int _ConnectorPriority = int.MinValue;

	/// <summary>Host key store, NULL until first use.</summary>
	private static IDbSshHostKeyStore? _HostKeyStore = null;

	/// <summary>Lock object.</summary>
	private static readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the connector that opens tunnels, NULL if SSH support is not installed.</summary>
	public static IDbSshConnector? Connector
	{
		get { lock(_Lock) { return _Connector; } }
		set
		{
			lock(_Lock)
			{
				_Connector = value;
				_ConnectorPriority = ((value is null) ? int.MinValue : int.MaxValue);
			}
		}
	}


	/// <summary>Gets if SSH support is installed (<see cref="Connector"/> is set).</summary>
	public static bool IsAvailable
	{
		get { return (Connector is not null); }
	}


	/// <summary>Gets or sets the store of the accepted host keys.</summary>
	/// <remarks>The default is a <see cref="DdnSshHostKeyStore"/> with its default file.</remarks>
	public static IDbSshHostKeyStore HostKeyStore
	{
		get { lock(_Lock) { return (_HostKeyStore ??= new DdnSshHostKeyStore()); } }
		set
		{
			ArgumentNullException.ThrowIfNull(value);
			lock(_Lock) { _HostKeyStore = value; }
		}
	}


	/// <summary>Gets or sets if the <c>known_hosts</c> file of OpenSSH in the profile of the user is read as well.</summary>
	/// <remarks>The file is never written. The default is TRUE.</remarks>
	public static bool UseKnownHostsFile
	{
		get; set;
	} = true;


	/// <summary>Gets or sets a function that asks the user to confirm an unknown or changed host key.</summary>
	/// <remarks>The function is called on any thread. NULL rejects unknown and changed keys.</remarks>
	public static Func<DbSshHostKeyRequest, CancellationToken, Task<DbSshHostKeyDecision>>? HostKeyHandler
	{
		get; set;
	}


	/// <summary>Gets or sets a function that asks the user for a password or a passphrase.</summary>
	/// <remarks>The function is called on any thread. It returns the secret, or NULL if the user has cancelled; the tunnel then
	///          throws <see cref="OperationCanceledException"/>. NULL fails when a secret is missing.</remarks>
	public static Func<DbSshSecretRequest, CancellationToken, Task<string?>>? SecretHandler
	{
		get; set;
	}


	/// <summary>Gets or sets a function that answers the questions of a keyboard-interactive sign-in, for example a one-time code.</summary>
	/// <remarks>The function is called on any thread. It returns one answer per prompt, or NULL if the user has cancelled. NULL lets
	///          the tunnel answer password prompts with the password and fail on others.</remarks>
	public static Func<DbSshPromptRequest, CancellationToken, Task<IReadOnlyList<string>?>>? PromptHandler
	{
		get; set;
	}


	/// <summary>Gets or sets how long an unused tunnel stays open.</summary>
	/// <remarks>The default is 30 seconds, so reconnecting or testing does not sign in again. <see cref="TimeSpan.Zero"/> closes
	///          tunnels right away.</remarks>
	public static TimeSpan Linger
	{
		get; set;
	} = TimeSpan.FromSeconds(30);


	/// <summary>Gets or sets the timeout for opening the SSH connection.</summary>
	/// <remarks>The default is 15 seconds.</remarks>
	public static TimeSpan ConnectTimeout
	{
		get; set;
	} = TimeSpan.FromSeconds(15);


	/// <summary>Gets the number of open tunnels.</summary>
	public static int OpenTunnels
	{
		get { return _SshTunnels._Count; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the connector of an assembly.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns TRUE if a connector has been registered, otherwise returns FALSE.</returns>
	public static bool Discover(Assembly assembly)
	{
		ArgumentNullException.ThrowIfNull(assembly);

		Type[] types;
		try
		{
			types = assembly.GetTypes();
		}
		catch(ReflectionTypeLoadException ex) { types = ex.Types.OfType<Type>().ToArray(); }

		return Discover(types);
	}


	/// <summary>Registers the connector with the highest priority from a list of types.</summary>
	/// <remarks>Types that do not implement <see cref="IDbSshConnector"/>, are abstract, have no
	///          <see cref="DbSshConnectorAttribute"/> or no public parameterless constructor are skipped. A connector replaces the
	///          registered one if its priority is at least as high.</remarks>
	/// <param name="types">Types.</param>
	/// <returns>Returns TRUE if a connector has been registered, otherwise returns FALSE.</returns>
	public static bool Discover(IEnumerable<Type> types)
	{
		ArgumentNullException.ThrowIfNull(types);

		bool rval = false;
		foreach(Type i in types)
		{
			if(i.IsAbstract || (!typeof(IDbSshConnector).IsAssignableFrom(i))) { continue; }
			if(i.GetCustomAttribute<DbSshConnectorAttribute>(false) is not DbSshConnectorAttribute a) { continue; }
			if(i.GetConstructor(Type.EmptyTypes) is null) { continue; }

			lock(_Lock)
			{
				if((_Connector is not null) && (a.Priority < _ConnectorPriority)) { continue; }
				_Connector = (IDbSshConnector) Activator.CreateInstance(i)!;
				_ConnectorPriority = a.Priority;
			}
			rval = true;
		}
		return rval;
	}


	/// <summary>Closes all tunnels, for example when the application ends.</summary>
	/// <remarks>Connections that still use a tunnel lose their connection.</remarks>
	/// <returns>Returns a task that completes when the tunnels are closed.</returns>
	public static Task CloseAllAsync()
	{
		return _SshTunnels._CloseAllAsync();
	}
}
