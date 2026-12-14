namespace Robbiblubber.Data.Databases;



/// <summary>This enumeration defines why a host key has to be confirmed.</summary>
public enum DbSshHostKeyStatus: int
{
	/// <summary>The host key is not known yet.</summary>
	UNKNOWN = 0,

	/// <summary>A different key of the same algorithm is known for the server: the server may have been replaced, or someone is
	///          intercepting the connection.</summary>
	CHANGED = 1
}
