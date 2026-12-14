namespace Robbiblubber.Data.Databases;



/// <summary>Connections, or wrappers of connections, implement this interface to pass on the messages the driver reports next to
///          the results, such as notices and warnings of the server.</summary>
/// <remarks>Native drivers have events of their own (for example the notices of Npgsql); the interface lets a provider that works
///          as guest on the connection of a generic provider read the messages without knowing the driver
///          (<see cref="IDbGuestProvider"/>).</remarks>
public interface IDbConnectionMessages
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the driver reports a message.</summary>
	public event EventHandler<DbConnectionMessageEventArgs>? MessageReceived;
}
