namespace Robbiblubber.Data.Databases;



/// <summary>This enumeration defines the kinds of SSH tunnel errors.</summary>
public enum DbSshErrorKind: int
{
	/// <summary>The SSH server cannot be reached or the SSH connection failed.</summary>
	CONNECTION = 0,

	/// <summary>The SSH server has rejected the sign-in.</summary>
	AUTHENTICATION = 1,

	/// <summary>The host key of the SSH server is unknown and has not been accepted.</summary>
	HOST_KEY_REJECTED = 2,

	/// <summary>The host key of the SSH server differs from the known one.</summary>
	HOST_KEY_CHANGED = 3,

	/// <summary>The SSH server has refused to forward the port, or the local port could not be opened.</summary>
	FORWARDING = 4,

	/// <summary>The private key file cannot be read.</summary>
	KEY_FILE = 5,

	/// <summary>The SSH agent cannot be reached or has no keys.</summary>
	AGENT = 6,

	/// <summary>SSH support is not installed: no <see cref="IDbSshConnector"/> has been registered.</summary>
	NOT_AVAILABLE = 7,

	/// <summary>The provider cannot determine a single host and port to tunnel.</summary>
	NO_ENDPOINT = 8
}
