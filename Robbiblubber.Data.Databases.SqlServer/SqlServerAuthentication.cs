namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This enumeration defines how a connection signs in to the server.</summary>
public enum SqlServerAuthentication
{
	/// <summary>SQL Server authentication with login name and password.</summary>
	SQL_SERVER = 0,

	/// <summary>Windows authentication with the account of the user (Integrated Security; Kerberos on other systems).</summary>
	WINDOWS = 1,

	/// <summary>Microsoft Entra ID (Azure SQL Database, Azure SQL Managed Instance, Microsoft Fabric and SQL Server with Azure
	///          Arc): the connection sends an access token instead of a login and a password
	///          (<see cref="SqlServerProvider.EntraMode"/>). Needs the add-on <c>Robbiblubber.Data.Databases.SqlServer.Azure</c>.</summary>
	ENTRA_ID = 2
}
