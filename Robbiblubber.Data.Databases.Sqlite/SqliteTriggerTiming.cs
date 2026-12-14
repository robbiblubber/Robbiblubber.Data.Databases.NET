namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This enumeration defines when an SQLite trigger fires.</summary>
public enum SqliteTriggerTiming: int
{
	/// <summary>Before the change (tables only); the default of SQLite.</summary>
	BEFORE = 0,

	/// <summary>After the change (tables only).</summary>
	AFTER = 1,

	/// <summary>Instead of the change (views only).</summary>
	INSTEAD_OF = 2
}
