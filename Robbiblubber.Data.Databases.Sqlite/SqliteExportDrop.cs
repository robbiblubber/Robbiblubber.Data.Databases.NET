namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This enumeration defines how an exported script handles objects that exist already.</summary>
public enum SqliteExportDrop: int
{
	/// <summary>The objects are created; existing objects are errors.</summary>
	NONE = 0,

	/// <summary>Each object is dropped first (<c>DROP … IF EXISTS</c>).</summary>
	DROP_IF_EXISTS = 1,

	/// <summary>Objects are only created if they do not exist (<c>CREATE … IF NOT EXISTS</c>).</summary>
	IF_NOT_EXISTS = 2
}
