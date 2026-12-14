namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the severities of messages.</summary>
public enum SqlMessageSeverity: int
{
	/// <summary>Information, for example from a client command.</summary>
	INFO = 0,

	/// <summary>Notice from the server, for example a PostgreSQL notice or SQL Server PRINT output.</summary>
	NOTICE = 1,

	/// <summary>Warning.</summary>
	WARNING = 2
}
