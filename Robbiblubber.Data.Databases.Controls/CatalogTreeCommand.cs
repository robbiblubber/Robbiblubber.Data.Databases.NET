namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the commands of a <see cref="CatalogTreeView"/>.</summary>
/// <remarks>The actions of the catalog items (<see cref="ICatalogItem.Actions"/>) are executed with
///          <see cref="CatalogTreeView.ExecuteActionAsync"/>.</remarks>
public enum CatalogTreeCommand
{
	/// <summary>Opens the selected item: items with data or without children are activated (<see cref="CatalogTreeView.ItemActivated"/>),
	///          for example to show their definitions; folders and other items with children are expanded or collapsed.</summary>
	/// <remarks>The default context menu shows the command only for folders that are not known to be empty, as "Close" while the
	///          folder is expanded.</remarks>
	OPEN = 0,

	/// <summary>Loads the selected item again, the whole catalog if nothing is selected.</summary>
	REFRESH = 1,

	/// <summary>Copies the name of the selected item to the clipboard; for a folder with columns the names of the columns.</summary>
	COPY_NAME = 2,

	/// <summary>Copies the qualified name of the selected item to the clipboard; for a folder with columns the qualified names of
	///          the columns.</summary>
	COPY_QUALIFIED_NAME = 3,

	/// <summary>Renames the selected item in place (F2); only items that can be renamed (<see cref="IRenameableItem"/>).</summary>
	/// <remarks>The default context menu shows the command with the explorer commands (<see cref="ICatalogCommand"/>).</remarks>
	RENAME = 4
}
