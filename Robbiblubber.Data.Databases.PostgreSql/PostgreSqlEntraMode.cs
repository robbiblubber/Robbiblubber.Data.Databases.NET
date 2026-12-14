namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This enumeration defines how a connection with <see cref="PostgreSqlAuthentication.ENTRA_ID"/> gets its token from
///          Microsoft Entra ID.</summary>
public enum PostgreSqlEntraMode
{
	/// <summary>The usual sources of Azure in their order: environment variables, workload and managed identity, Azure CLI,
	///          Azure PowerShell, Azure Developer CLI and Visual Studio; nobody is asked to sign in.</summary>
	DEFAULT = 0,

	/// <summary>The user signs in interactively; on Windows through the Web Account Manager, elsewhere in the system browser.</summary>
	INTERACTIVE = 1,

	/// <summary>The user signs in on another device with a code (for consoles and remote sessions).</summary>
	DEVICE_CODE = 2,

	/// <summary>An application signs in with its client secret (no user); the user is the name of the application in the server.</summary>
	CLIENT_SECRET = 3
}
