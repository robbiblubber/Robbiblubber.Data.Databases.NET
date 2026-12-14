namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This enumeration defines how a connection names the database it connects to.</summary>
public enum OracleConnectionType
{
	/// <summary>Host, port and service name (Easy Connect).</summary>
	EASY_CONNECT = 0,

	/// <summary>Net service name (alias) of a <c>tnsnames.ora</c> file.</summary>
	TNS_ALIAS = 1,

	/// <summary>Connect descriptor, for example <c>(DESCRIPTION=(ADDRESS=…)(CONNECT_DATA=…))</c>.</summary>
	DESCRIPTOR = 2
}
