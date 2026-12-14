namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface keep the accepted host keys of SSH servers.</summary>
/// <remarks>Implementations must be thread-safe.</remarks>
public interface IDbSshHostKeyStore
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keys saved for a server.</summary>
	/// <param name="host">Host name or IP address, case-insensitive.</param>
	/// <param name="port">Port.</param>
	/// <returns>Returns the keys, an empty list if there are none.</returns>
	public IReadOnlyList<DbSshHostKey> Find(string host, int port);


	/// <summary>Saves a key; a saved key of the same server and algorithm is replaced.</summary>
	/// <param name="key">Key.</param>
	public void Save(DbSshHostKey key);


	/// <summary>Removes all keys of a server.</summary>
	/// <param name="host">Host name or IP address, case-insensitive.</param>
	/// <param name="port">Port.</param>
	/// <returns>Returns TRUE if keys have been removed, otherwise returns FALSE.</returns>
	public bool Remove(string host, int port);
}
