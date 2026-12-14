namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This enumeration defines how a connection signs in to the server.</summary>
/// <remarks>Other mechanisms (LDAP with <c>PLAIN</c>, Kerberos with <c>GSSAPI</c>, <c>MONGODB-AWS</c> and <c>MONGODB-OIDC</c>) are set
///          in the enhanced connection string, with <c>Auth Mechanism</c> or in a URI.</remarks>
public enum MongoDbAuthentication
{
	/// <summary>No sign-in, for servers without access control.</summary>
	NONE = 0,

	/// <summary>User name and password (SCRAM-SHA-256 or SCRAM-SHA-1, as the server offers).</summary>
	SCRAM = 1,

	/// <summary>Client certificate (<c>MONGODB-X509</c>); the user is the subject of the certificate
	///          (<see cref="MongoDbProvider.TlsCertificateFile"/>).</summary>
	X509 = 2
}
