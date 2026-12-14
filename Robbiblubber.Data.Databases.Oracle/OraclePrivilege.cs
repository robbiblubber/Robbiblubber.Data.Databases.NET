namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This enumeration defines the administrative privilege a connection signs in with.</summary>
public enum OraclePrivilege
{
	/// <summary>Normal sign-in, without administrative privilege.</summary>
	NORMAL = 0,

	/// <summary>Sign-in as <c>SYSDBA</c>.</summary>
	SYSDBA = 1,

	/// <summary>Sign-in as <c>SYSOPER</c>.</summary>
	SYSOPER = 2,

	/// <summary>Sign-in as <c>SYSBACKUP</c>.</summary>
	SYSBACKUP = 3,

	/// <summary>Sign-in as <c>SYSDG</c> (Data Guard).</summary>
	SYSDG = 4,

	/// <summary>Sign-in as <c>SYSKM</c> (key management).</summary>
	SYSKM = 5
}
