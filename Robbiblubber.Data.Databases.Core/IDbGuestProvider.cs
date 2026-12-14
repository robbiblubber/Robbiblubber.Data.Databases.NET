namespace Robbiblubber.Data.Databases;

using System.Data.Common;



/// <summary>Providers that implement this interface can work as guest on the connection of another provider, the host.</summary>
/// <remarks><para>A generic provider, such as ODBC, is the host: it owns the connection. When it has recognized the DBMS (see
///          <see cref="IDbRecognizer"/>), a DBMS-specific provider becomes its guest and supplies catalog, language and
///          interpreter, while the connection comes from the host.</para>
///          <para>While a host is attached, the guest passes connection, transaction, state, opening and closing, additional
///          connections, cloning, credentials, name and identifier to the host, and raises the events of the host as its own.
///          Its own settings are not used.</para>
///          <para><see cref="DbProviderBase"/> implements the interface.</para></remarks>
public interface IDbGuestProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the host, NULL if the provider works on its own.</summary>
	public IDbProvider? HostProvider { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Attaches the provider to a host.</summary>
	/// <param name="host">Host.</param>
	/// <exception cref="InvalidOperationException">Thrown when the provider is open or already has a host.</exception>
	public void AttachHost(IDbProvider host);


	/// <summary>Detaches the provider from its host; its catalog is disposed.</summary>
	/// <returns>Returns a task that completes when the provider has been detached.</returns>
	public Task DetachHostAsync();


	/// <summary>Prepares a connection of the host for the guest, for example reads the version of the server.</summary>
	/// <remarks>The host calls this for its main connection and for every additional connection it opens while the guest is
	///          attached.</remarks>
	/// <param name="connection">Open connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection is prepared.</returns>
	public Task PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken = default);


	/// <summary>Disposes the catalog of the guest; a new one is created on the next access.</summary>
	/// <remarks>The host calls this when it is closed.</remarks>
	/// <returns>Returns a task that completes when the catalog has been disposed.</returns>
	public Task ReleaseCatalogAsync();
}
