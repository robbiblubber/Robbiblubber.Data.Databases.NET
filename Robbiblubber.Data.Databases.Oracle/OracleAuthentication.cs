namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This enumeration defines how a user or a role is authenticated.</summary>
public enum OracleAuthentication
{
	/// <summary>No authentication: a user without password who cannot sign in (schema-only account), a role that is enabled
	///          without password (<c>NOT IDENTIFIED</c>).</summary>
	NONE = 0,

	/// <summary>Password (<c>IDENTIFIED BY</c>).</summary>
	PASSWORD = 1,

	/// <summary>Operating system or network service (<c>IDENTIFIED EXTERNALLY</c>).</summary>
	EXTERNAL = 2,

	/// <summary>Directory service (<c>IDENTIFIED GLOBALLY</c>).</summary>
	GLOBAL = 3,

	/// <summary>A role that a package enables (<c>IDENTIFIED USING</c>); only for roles.</summary>
	PACKAGE = 4
}
