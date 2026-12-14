namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This enumeration defines how a connection reaches the server.</summary>
public enum MySqlBaseProtocol: int
{
	/// <summary>TCP/IP, with host and port.</summary>
	TCP = 0,

	/// <summary>Named pipe on Windows; the host is the server name (<c>.</c> for the local computer).</summary>
	NAMED_PIPE = 1,

	/// <summary>Unix domain socket; the host is the path of the socket file.</summary>
	UNIX_SOCKET = 2
}
