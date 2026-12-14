namespace Robbiblubber.Data.Databases.Sqlite.Controls;



/// <summary>This enumeration defines the targets of an export (<see cref="_ExportEditor"/>).</summary>
internal enum _ExportTarget: int
{
	/// <summary>SQL script in a file.</summary>
	SCRIPT_FILE = 0,

	/// <summary>SQL script in a new tab of the application.</summary>
	SCRIPT_TAB = 1,

	/// <summary>New SQLite database file.</summary>
	DATABASE_FILE = 2
}
