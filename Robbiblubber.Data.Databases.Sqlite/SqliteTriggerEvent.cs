namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This enumeration defines the change that fires an SQLite trigger.</summary>
public enum SqliteTriggerEvent: int
{
	/// <summary>Rows are deleted.</summary>
	DELETE = 0,

	/// <summary>Rows are inserted.</summary>
	INSERT = 1,

	/// <summary>Rows are updated, optionally only some columns.</summary>
	UPDATE = 2
}
