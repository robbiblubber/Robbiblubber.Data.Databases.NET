namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the connection states of a provider.</summary>
public enum DbProviderState: int
{
	/// <summary>The connection is closed.</summary>
	CLOSED = 0,

	/// <summary>The connection is being opened.</summary>
	OPENING = 1,

	/// <summary>The connection is open.</summary>
	OPEN = 2,

	/// <summary>The connection has been opened but is no longer usable.</summary>
	BROKEN = 3
}
