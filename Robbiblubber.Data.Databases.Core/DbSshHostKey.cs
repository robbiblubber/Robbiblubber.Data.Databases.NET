namespace Robbiblubber.Data.Databases;

using System.Security.Cryptography;



/// <summary>This class describes the host key of an SSH server.</summary>
public sealed class DbSshHostKey
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="host">Host name or IP address of the SSH server.</param>
	/// <param name="port">Port of the SSH server.</param>
	/// <param name="algorithm">Key algorithm, for example <c>ssh-ed25519</c>.</param>
	/// <param name="key">Public key in SSH wire format.</param>
	public DbSshHostKey(string host, int port, string algorithm, byte[] key)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(host);
		ArgumentException.ThrowIfNullOrWhiteSpace(algorithm);
		ArgumentNullException.ThrowIfNull(key);

		Host = host.Trim().ToLowerInvariant();
		Port = port;
		Algorithm = algorithm;
		Key = key;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the host name or IP address of the SSH server, in lower case.</summary>
	public string Host
	{
		get;
	}


	/// <summary>Gets the port of the SSH server.</summary>
	public int Port
	{
		get;
	}


	/// <summary>Gets the key algorithm, for example <c>ssh-ed25519</c>.</summary>
	public string Algorithm
	{
		get;
	}


	/// <summary>Gets the public key in SSH wire format.</summary>
	public byte[] Key
	{
		get;
	}


	/// <summary>Gets the fingerprint as OpenSSH shows it: <c>SHA256:</c> and the Base64 hash without padding.</summary>
	public string Fingerprint
	{
		get { return ("SHA256:" + Convert.ToBase64String(SHA256.HashData(Key)).TrimEnd('=')); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if this key is the same key as another one: same algorithm and same key data.</summary>
	/// <param name="other">Other key.</param>
	/// <returns>Returns TRUE if the keys are equal, otherwise returns FALSE.</returns>
	public bool Matches(DbSshHostKey other)
	{
		ArgumentNullException.ThrowIfNull(other);
		return (string.Equals(Algorithm, other.Algorithm, StringComparison.Ordinal) && Key.AsSpan().SequenceEqual(other.Key));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (Algorithm + " " + Fingerprint);
	}
}
