namespace Robbiblubber.Data.Databases;



/// <summary>This enumeration defines how an SSH tunnel signs in to the SSH server.</summary>
public enum DbSshAuthentication: int
{
	/// <summary>Password; the server can also ask with keyboard-interactive prompts, for example for a one-time code.</summary>
	PASSWORD = 0,

	/// <summary>Private key file, optionally protected by a passphrase.</summary>
	KEY_FILE = 1,

	/// <summary>Keys of an SSH agent: Pageant or the OpenSSH agent.</summary>
	AGENT = 2
}
