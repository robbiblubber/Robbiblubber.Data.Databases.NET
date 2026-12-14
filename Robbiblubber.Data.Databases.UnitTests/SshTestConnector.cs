namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class implements an SSH connector for tests: its tunnels do not connect anywhere.</summary>
public sealed class SshTestConnector: IDbSshConnector
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Next local port.</summary>
	private int _NextPort = 40000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tunnels opened so far.</summary>
	public List<Tunnel> Tunnels
	{
		get;
	} = new();


	/// <summary>Gets or sets a function that returns an exception to throw on opening, NULL to open.</summary>
	public Func<DbSshTunnelSettings, Exception?>? OpenError
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbSshConnector                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public Task<IDbSshTunnel> OpenAsync(DbSshTunnelSettings settings, CancellationToken cancellationToken = default)
	{
		if(OpenError?.Invoke(settings) is Exception ex) { return Task.FromException<IDbSshTunnel>(ex); }

		Tunnel rval = new(settings, new("127.0.0.1", Interlocked.Increment(ref _NextPort)));
		lock(Tunnels) { Tunnels.Add(rval); }
		return Task.FromResult<IDbSshTunnel>(rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] Tunnel                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a test tunnel.</summary>
	public sealed class Tunnel: IDbSshTunnel
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="settings">Settings.</param>
		/// <param name="local">Local endpoint.</param>
		public Tunnel(DbSshTunnelSettings settings, DbEndpoint local)
		{
			Settings = settings;
			LocalEndpoint = local;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets if the tunnel has been disposed.</summary>
		public bool IsDisposed
		{
			get; private set;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public methods                                                                                               //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Simulates a lost SSH connection.</summary>
		/// <param name="error">Error to report.</param>
		public void Lose(Exception? error = null)
		{
			LastError = error;
			IsConnected = false;
			Closed?.Invoke(this, EventArgs.Empty);
		}


		/// <summary>Simulates a forwarding the server has refused, without losing the connection.</summary>
		/// <param name="error">Error.</param>
		public void Fail(Exception error)
		{
			LastError = error;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IDbSshTunnel                                                                                     //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public event EventHandler? Closed;


		/// <inheritdoc/>
		public DbSshTunnelSettings Settings
		{
			get;
		}


		/// <inheritdoc/>
		public DbEndpoint LocalEndpoint
		{
			get;
		}


		/// <inheritdoc/>
		public bool IsConnected
		{
			get; private set;
		} = true;


		/// <inheritdoc/>
		public Exception? LastError
		{
			get; private set;
		}


		/// <inheritdoc/>
		public ValueTask DisposeAsync()
		{
			IsDisposed = true;
			IsConnected = false;
			return ValueTask.CompletedTask;
		}
	}
}
