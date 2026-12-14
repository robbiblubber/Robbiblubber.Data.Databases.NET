namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface open SSH tunnels.</summary>
/// <remarks>Core only defines the interface; the implementation lives in its own assembly and is found by discovery (see
///          <see cref="DbSshConnectorAttribute"/> and <see cref="DbSsh.Discover(IEnumerable{Type})"/>).</remarks>
public interface IDbSshConnector
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a tunnel.</summary>
	/// <remarks>Implementations verify the host key with <see cref="DbSsh.HostKeyStore"/> and <see cref="DbSsh.HostKeyHandler"/>
	///          and ask for missing secrets with <see cref="DbSsh.SecretHandler"/> and <see cref="DbSsh.PromptHandler"/>.</remarks>
	/// <param name="settings">Settings.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the open tunnel.</returns>
	/// <exception cref="DbSshException">Thrown when the tunnel cannot be opened.</exception>
	/// <exception cref="OperationCanceledException">Thrown when the operation has been cancelled, also when the user has cancelled
	///                                              a question.</exception>
	public Task<IDbSshTunnel> OpenAsync(DbSshTunnelSettings settings, CancellationToken cancellationToken = default);
}
