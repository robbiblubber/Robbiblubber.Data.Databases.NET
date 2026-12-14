namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This enumeration defines how an import from a database file handles objects that exist in the database already.</summary>
public enum SqliteImportExisting: int
{
	/// <summary>The import fails before it changes anything.</summary>
	ERROR = 0,

	/// <summary>Existing objects are kept; tables keep their rows, and their indexes and triggers are not imported.</summary>
	SKIP = 1,

	/// <summary>Existing objects are dropped and imported again.</summary>
	REPLACE = 2,

	/// <summary>The rows are added to existing tables; other existing objects are kept.</summary>
	APPEND = 3
}
