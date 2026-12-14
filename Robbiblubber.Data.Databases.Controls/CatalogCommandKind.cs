namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the kinds of explorer commands (<see cref="ICatalogCommand"/>).</summary>
/// <remarks>The kind determines where the explorer menus show a command.</remarks>
public enum CatalogCommandKind: int
{
	/// <summary>Creates an object; the menus show these commands in the "New" submenu, with the kind of object as text.</summary>
	NEW = 0,

	/// <summary>Shows and changes the properties of an object; the menus show it last, as "Properties…" (Alt+Enter).</summary>
	PROPERTIES = 1,

	/// <summary>Exports objects.</summary>
	EXPORT = 2,

	/// <summary>Imports objects.</summary>
	IMPORT = 3,

	/// <summary>Backs up a database.</summary>
	BACKUP = 4,

	/// <summary>Restores a database.</summary>
	RESTORE = 5,

	/// <summary>Creates a query for an object, for example a SELECT statement; the menus show these commands in the "Query"
	///          submenu.</summary>
	QUERY = 6,

	/// <summary>Checks a database or an object, for example its integrity.</summary>
	CHECK = 7,

	/// <summary>Changes the connection, for example attaches or detaches a database.</summary>
	CONNECTION = 8,

	/// <summary>Shows and changes the privileges of an object (GRANT and REVOKE).</summary>
	PRIVILEGES = 9,

	/// <summary>Shows the activity of a server or database, for example its sessions and locks.</summary>
	MONITOR = 10
}
