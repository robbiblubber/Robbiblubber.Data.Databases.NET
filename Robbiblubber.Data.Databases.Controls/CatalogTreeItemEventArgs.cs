namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for events of a <see cref="CatalogTreeView"/> that concern a catalog item.</summary>
public sealed class CatalogTreeItemEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item.</param>
	public CatalogTreeItemEventArgs(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		Item = item;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item.</summary>
	public ICatalogItem Item
	{
		get;
	}
}
