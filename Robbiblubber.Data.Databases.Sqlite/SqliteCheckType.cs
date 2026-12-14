namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This enumeration defines the checks of an SQLite database (<see cref="SqliteDatabaseItem.CheckAsync"/>).</summary>
public enum SqliteCheckType: int
{
	/// <summary>Full check of the file, the indexes and the constraints (<c>PRAGMA integrity_check</c>).</summary>
	INTEGRITY = 0,

	/// <summary>Quick check of the file and the NOT NULL and CHECK constraints, without the indexes (<c>PRAGMA quick_check</c>).</summary>
	QUICK = 1,

	/// <summary>Check of the foreign keys (<c>PRAGMA foreign_key_check</c>), also when they are not enforced.</summary>
	FOREIGN_KEYS = 2
}
