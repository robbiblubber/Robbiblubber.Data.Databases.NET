namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines how the statement history of a connection is kept.</summary>
public enum DbHistoryMode: int
{
	/// <summary>No history is kept.</summary>
	NONE = 0,

	/// <summary>The history is kept unencrypted.</summary>
	PLAIN = 1,

	/// <summary>The history is kept encrypted with a key derived from the secret of the connection file.</summary>
	/// <remarks>Requires an encrypted connection file; for a connection in an unencrypted file, no history is kept.</remarks>
	ENCRYPTED = 2
}
