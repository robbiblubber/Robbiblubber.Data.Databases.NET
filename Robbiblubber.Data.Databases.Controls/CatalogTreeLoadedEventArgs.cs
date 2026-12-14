namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.ChildrenLoaded"/> event.</summary>
public sealed class CatalogTreeLoadedEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item whose children have been loaded.</param>
	/// <param name="count">Number of child nodes shown.</param>
	/// <param name="error">Error, NULL if the children have been loaded.</param>
	public CatalogTreeLoadedEventArgs(ICatalogItem item, int count, Exception? error)
	{
		ArgumentNullException.ThrowIfNull(item);

		Item = item;
		Count = count;
		Error = error;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item whose children have been loaded.</summary>
	public ICatalogItem Item
	{
		get;
	}


	/// <summary>Gets the number of child nodes shown; hidden system objects are not counted.</summary>
	public int Count
	{
		get;
	}


	/// <summary>Gets the error, NULL if the children have been loaded.</summary>
	public Exception? Error
	{
		get;
	}
}
