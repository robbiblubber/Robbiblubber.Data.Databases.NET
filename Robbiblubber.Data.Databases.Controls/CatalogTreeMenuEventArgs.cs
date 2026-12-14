namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.MenuOpening"/> event.</summary>
/// <remarks>Handlers add their own entries to <see cref="Items"/>, for example "Script as SELECT". The entries are removed
///          again before the menu opens the next time, so they are added on every opening.</remarks>
public sealed class CatalogTreeMenuEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Selected catalog item, NULL if nothing is selected.</param>
	/// <param name="items">Items of the context menu.</param>
	public CatalogTreeMenuEventArgs(ICatalogItem? item, ToolStripItemCollection items)
	{
		ArgumentNullException.ThrowIfNull(items);

		Item = item;
		Items = items;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected catalog item, NULL if nothing is selected.</summary>
	public ICatalogItem? Item
	{
		get;
	}


	/// <summary>Gets the items of the context menu.</summary>
	/// <remarks>Entries added at the end are separated from the entries of the tree automatically. Entries can also be inserted
	///          between them, for example before the first entry or after the entry of a <see cref="CatalogTreeCommand"/> (its
	///          <see cref="ToolStripItem.Tag"/>); separators that are not needed are hidden.</remarks>
	public ToolStripItemCollection Items
	{
		get;
	}
}
