namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a secret an SSH tunnel asks for (see <see cref="DbSsh.SecretHandler"/>).</summary>
public sealed class DbSshSecretRequest
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings of the tunnel.</summary>
	public required DbSshTunnelSettings Settings
	{
		get; init;
	}


	/// <summary>Gets the secret asked for.</summary>
	public required DbSshSecretKind Kind
	{
		get; init;
	}


	/// <summary>Gets if the previous secret was wrong.</summary>
	public bool Retry
	{
		get; init;
	}
}
