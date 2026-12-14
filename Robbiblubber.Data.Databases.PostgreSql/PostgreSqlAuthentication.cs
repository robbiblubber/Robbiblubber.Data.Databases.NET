namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This enumeration defines how a connection signs in to the server.</summary>
public enum PostgreSqlAuthentication
{
	/// <summary>User name and password; an empty password uses the password file of PostgreSQL.</summary>
	PASSWORD = 0,

	/// <summary>Kerberos (GSSAPI, on Windows SSPI) with the account of the current user; no password is sent.</summary>
	KERBEROS = 1,

	/// <summary>Microsoft Entra ID (Azure Database for PostgreSQL): an access token is sent as password
	///          (<see cref="PostgreSqlProvider.EntraMode"/>). Needs the add-on <c>Robbiblubber.Data.Databases.PostgreSql.Azure</c>.</summary>
	ENTRA_ID = 2,

	/// <summary>AWS IAM (Amazon RDS and Aurora): an authentication token of RDS is sent as password
	///          (<see cref="PostgreSqlProvider.AwsRegion"/>, <see cref="PostgreSqlProvider.AwsProfile"/>). Needs the add-on
	///          <c>Robbiblubber.Data.Databases.PostgreSql.Aws</c>.</summary>
	AWS_IAM = 3
}
