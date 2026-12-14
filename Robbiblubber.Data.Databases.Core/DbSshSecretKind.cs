namespace Robbiblubber.Data.Databases;



/// <summary>This enumeration defines the secrets an SSH tunnel can ask for.</summary>
public enum DbSshSecretKind: int
{
	/// <summary>Password of the user on the SSH server.</summary>
	PASSWORD = 0,

	/// <summary>Passphrase of the private key file.</summary>
	PASSPHRASE = 1
}
