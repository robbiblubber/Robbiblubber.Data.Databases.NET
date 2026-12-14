namespace Robbiblubber.Data.Databases;



/// <summary>This enumeration defines the answers to a host key question.</summary>
public enum DbSshHostKeyDecision: int
{
	/// <summary>The key is rejected; the tunnel is not opened.</summary>
	REJECT = 0,

	/// <summary>The key is accepted until the application ends.</summary>
	ACCEPT_ONCE = 1,

	/// <summary>The key is accepted and saved in <see cref="DbSsh.HostKeyStore"/>; a saved key of the same algorithm is replaced.</summary>
	ACCEPT_ALWAYS = 2
}
