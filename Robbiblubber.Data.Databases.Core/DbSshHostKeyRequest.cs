namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a host key the user has to confirm (see <see cref="DbSsh.HostKeyHandler"/>).</summary>
public sealed class DbSshHostKeyRequest
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key the server has presented.</summary>
	public required DbSshHostKey Key
	{
		get; init;
	}


	/// <summary>Gets why the key has to be confirmed.</summary>
	public required DbSshHostKeyStatus Status
	{
		get; init;
	}


	/// <summary>Gets the known key of the same algorithm for <see cref="DbSshHostKeyStatus.CHANGED"/>, otherwise NULL.</summary>
	public DbSshHostKey? KnownKey
	{
		get; init;
	}
}
