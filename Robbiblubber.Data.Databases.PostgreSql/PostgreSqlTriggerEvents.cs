namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This enumeration defines the events of a PostgreSQL trigger.</summary>
[Flags]
public enum PostgreSqlTriggerEvents: int
{
	/// <summary>No event.</summary>
	NONE = 0,

	/// <summary>INSERT.</summary>
	INSERT = 1,

	/// <summary>UPDATE.</summary>
	UPDATE = 2,

	/// <summary>DELETE.</summary>
	DELETE = 4,

	/// <summary>TRUNCATE; for statement triggers.</summary>
	TRUNCATE = 8
}
