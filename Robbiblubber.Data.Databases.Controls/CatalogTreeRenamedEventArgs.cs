namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.ItemRenamed"/> event.</summary>
/// <remarks>Handlers refresh what else shows the catalog when the item has been renamed; when they show an error themselves, they
///          set <see cref="ShowError"/> to FALSE.</remarks>
public sealed class CatalogTreeRenamedEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item, with its old name.</param>
	/// <param name="name">New name.</param>
	/// <param name="error">Error, NULL if the item has been renamed.</param>
	public CatalogTreeRenamedEventArgs(ICatalogItem item, string name, Exception? error)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(name);

		Item = item;
		OldName = item.Name;
		NewName = name;
		Error = error;
		ShowError = (error is not null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item; the explorer loads the catalog again, so it is no longer shown.</summary>
	public ICatalogItem Item
	{
		get;
	}


	/// <summary>Gets the old name.</summary>
	public string OldName
	{
		get;
	}


	/// <summary>Gets the new name.</summary>
	public string NewName
	{
		get;
	}


	/// <summary>Gets the error, NULL if the item has been renamed.</summary>
	public Exception? Error
	{
		get;
	}


	/// <summary>Gets or sets if the tree shows the error in a message box.</summary>
	/// <remarks>The initial value is TRUE if renaming has failed.</remarks>
	public bool ShowError
	{
		get; set;
	}
}
