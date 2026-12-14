namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This enumeration defines if and how a connection uses SSL.</summary>
public enum MySqlBaseSslMode: int
{
	/// <summary>SSL is not used.</summary>
	NONE = 0,

	/// <summary>SSL is used if the server supports it.</summary>
	PREFERRED = 1,

	/// <summary>SSL is required; the server certificate is not checked.</summary>
	REQUIRED = 2,

	/// <summary>SSL is required; the server certificate has to be issued by a trusted authority.</summary>
	VERIFY_CA = 3,

	/// <summary>SSL is required; the server certificate has to be issued by a trusted authority for the host name.</summary>
	VERIFY_FULL = 4
}
