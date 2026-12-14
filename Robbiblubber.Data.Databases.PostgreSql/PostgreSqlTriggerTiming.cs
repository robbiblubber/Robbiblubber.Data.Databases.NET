namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This enumeration defines when a PostgreSQL trigger fires.</summary>
public enum PostgreSqlTriggerTiming: int
{
	/// <summary>Before the event.</summary>
	BEFORE = 0,

	/// <summary>After the event.</summary>
	AFTER = 1,

	/// <summary>Instead of the event; for row triggers of views.</summary>
	INSTEAD_OF = 2
}
