namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This enumeration defines how a connection is encrypted.</summary>
public enum SqlServerEncryption
{
	/// <summary>The connection is encrypted and the certificate of the server is checked, unless it is trusted
	///          (<see cref="SqlServerProvider.TrustServerCertificate"/>). Default of SqlClient.</summary>
	MANDATORY = 0,

	/// <summary>The connection is encrypted only if the server requires it.</summary>
	OPTIONAL = 1,

	/// <summary>TDS 8.0: the connection is encrypted before the login and the certificate is always checked (SQL Server 2022 and
	///          later, Azure SQL).</summary>
	STRICT = 2
}
