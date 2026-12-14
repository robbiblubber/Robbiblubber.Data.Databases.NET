namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the commands of a <see cref="ConnectionTreeView"/>.</summary>
public enum ConnectionTreeCommand
{
	/// <summary>Activates the selected connection (<see cref="ConnectionTreeView.ProviderActivated"/>).</summary>
	CONNECT = 0,

	/// <summary>Creates a new connection in the selected file or folder, or after the selected connection. New connection files are
	///          created empty with <see cref="NEW_FILE"/>.</summary>
	NEW_CONNECTION = 1,

	/// <summary>Creates a new folder in the selected folder.</summary>
	NEW_FOLDER = 3,

	/// <summary>Edits the selected connection.</summary>
	EDIT = 4,

	/// <summary>Renames the selected connection or folder, or the selected connection file on disk.</summary>
	RENAME = 5,

	/// <summary>Deletes the selected connection or folder.</summary>
	DELETE = 6,

	/// <summary>Creates a new, empty connection file.</summary>
	NEW_FILE = 7,

	/// <summary>Opens connection files.</summary>
	OPEN_FILE = 8,

	/// <summary>Removes the selected connection file from the list; the file itself is kept.</summary>
	CLOSE_FILE = 9,

	/// <summary>Encrypts the selected connection file with a new password.</summary>
	SET_SECRET = 10,

	/// <summary>Removes the encryption of the selected connection file.</summary>
	REMOVE_SECRET = 11,

	/// <summary>Locks the selected encrypted connection file.</summary>
	LOCK = 12,

	/// <summary>Activates the selected connection to be opened in a new window (<see cref="ConnectionTreeView.ProviderActivated"/> with
	///          <see cref="ConnectionTreeProviderEventArgs.NewWindow"/> set).</summary>
	CONNECT_NEW_WINDOW = 13
}
