namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the options of catalog actions.</summary>
[Flags]
public enum CatalogActionOption: int
{
	/// <summary>No options.</summary>
	NONE = 0,

	/// <summary>The client asks for confirmation before the action is executed.</summary>
	CONFIRM = 1,

	/// <summary>The action deletes or changes data or objects irreversibly.</summary>
	DESTRUCTIVE = 2,

	/// <summary>The item is reloaded after the action.</summary>
	REFRESH_ITEM = 4,

	/// <summary>The parent of the item is reloaded after the action.</summary>
	REFRESH_PARENT = 8,

	/// <summary>The object that contains the item is reloaded after the action: the parent, or the parent of the folder that holds
	///          the item, for example the table of a column; so other folders of the object are reloaded as well.</summary>
	REFRESH_OWNER = 16
}
