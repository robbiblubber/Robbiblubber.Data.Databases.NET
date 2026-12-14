namespace Robbiblubber.Data.Databases.Sqlite.Controls;



/// <summary>This enumeration defines the sources of an import (<see cref="_ImportEditor"/>).</summary>
internal enum _ImportSource: int
{
	/// <summary>SQL script file.</summary>
	SCRIPT_FILE = 0,

	/// <summary>SQLite database file.</summary>
	DATABASE_FILE = 1
}
