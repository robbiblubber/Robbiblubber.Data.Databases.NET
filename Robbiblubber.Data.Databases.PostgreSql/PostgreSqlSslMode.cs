namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This enumeration defines if and how a connection uses SSL.</summary>
public enum PostgreSqlSslMode
{
	/// <summary>SSL is not used.</summary>
	DISABLE = 0,

	/// <summary>SSL is used only if the server requires it.</summary>
	ALLOW = 1,

	/// <summary>SSL is used if the server supports it.</summary>
	PREFER = 2,

	/// <summary>SSL is required; the server certificate is not checked.</summary>
	REQUIRE = 3,

	/// <summary>SSL is required; the server certificate has to be issued by a trusted authority.</summary>
	VERIFY_CA = 4,

	/// <summary>SSL is required; the server certificate has to be issued by a trusted authority for the host name.</summary>
	VERIFY_FULL = 5
}
