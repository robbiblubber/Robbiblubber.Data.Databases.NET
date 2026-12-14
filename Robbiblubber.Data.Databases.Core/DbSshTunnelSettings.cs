namespace Robbiblubber.Data.Databases;



/// <summary>This class contains the settings of an SSH tunnel.</summary>
/// <remarks>Providers create the settings from their <c>Ssh…</c> settings (see <see cref="DbProviderBase.SshEnabled"/>). Tunnels
///          with the same <see cref="Key"/> are shared (see <see cref="DbSsh"/>).</remarks>
public sealed class DbSshTunnelSettings
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the host name or IP address of the SSH server.</summary>
	public required string Host
	{
		get; init;
	}


	/// <summary>Gets the port of the SSH server.</summary>
	public int Port
	{
		get; init;
	} = DbSsh.DEFAULT_PORT;


	/// <summary>Gets the user name on the SSH server.</summary>
	public required string User
	{
		get; init;
	}


	/// <summary>Gets how the tunnel signs in.</summary>
	public DbSshAuthentication Authentication
	{
		get; init;
	} = DbSshAuthentication.PASSWORD;


	/// <summary>Gets the password, empty to ask for it (see <see cref="DbSsh.SecretHandler"/>).</summary>
	public string Password
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the full path of the private key file, for <see cref="DbSshAuthentication.KEY_FILE"/>.</summary>
	public string KeyFile
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the passphrase of the private key, empty to ask for it if the key needs one.</summary>
	public string KeyPassphrase
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the endpoint the SSH server forwards to, as the SSH server sees it.</summary>
	public required DbEndpoint Target
	{
		get; init;
	}


	/// <summary>Gets the key that identifies tunnels that can be shared: server, port, user, sign-in, key file and target.</summary>
	/// <remarks>Secrets are not part of the key.</remarks>
	public string Key
	{
		get
		{
			return string.Join("\u001F", Host.ToLowerInvariant(), Port.ToString(), User, ((int) Authentication).ToString(),
							   ((Authentication == DbSshAuthentication.KEY_FILE) ? KeyFile : string.Empty), Target.ToString().ToLowerInvariant());
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (User + "@" + Host + ((Port == DbSsh.DEFAULT_PORT) ? string.Empty : (":" + Port.ToString())) + " → " + Target.ToString());
	}
}
