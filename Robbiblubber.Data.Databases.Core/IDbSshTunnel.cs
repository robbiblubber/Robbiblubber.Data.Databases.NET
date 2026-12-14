namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface represent an open SSH tunnel: an SSH connection that forwards a local port to a
///          target endpoint.</summary>
/// <remarks>A tunnel accepts any number of connections on its local endpoint. It is created by an <see cref="IDbSshConnector"/>
///          and disposed by <see cref="DbSsh"/> when the last connection that uses it has been closed.</remarks>
public interface IDbSshTunnel: IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the SSH connection has been lost or the tunnel has been disposed.</summary>
	/// <remarks>Can be raised on any thread.</remarks>
	public event EventHandler? Closed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings of the tunnel.</summary>
	public DbSshTunnelSettings Settings { get; }


	/// <summary>Gets the local endpoint that forwards to <see cref="DbSshTunnelSettings.Target"/>.</summary>
	public DbEndpoint LocalEndpoint { get; }


	/// <summary>Gets if the SSH connection is open.</summary>
	public bool IsConnected { get; }


	/// <summary>Gets the last error of the tunnel, for example a forwarding the SSH server has refused; NULL if there was none.</summary>
	public Exception? LastError { get; }
}
