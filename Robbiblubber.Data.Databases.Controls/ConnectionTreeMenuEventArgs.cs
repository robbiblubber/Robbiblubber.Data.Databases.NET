namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for the <see cref="ConnectionTreeView.MenuOpening"/> event.</summary>
/// <remarks>Handlers add their own entries to <see cref="Items"/>, for example "Open in Shell". The entries are removed again
///          before the menu opens the next time, so they are added on every opening.</remarks>
public sealed class ConnectionTreeMenuEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Selected item, NULL if nothing is selected.</param>
	/// <param name="items">Items of the context menu.</param>
	public ConnectionTreeMenuEventArgs(object? item, ToolStripItemCollection items)
	{
		ArgumentNullException.ThrowIfNull(items);

		Item = item;
		Items = items;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an
	///          <see cref="IDbProvider"/>; NULL if nothing is selected.</summary>
	public object? Item
	{
		get;
	}


	/// <summary>Gets the selected connection, NULL if no connection is selected.</summary>
	public IDbProvider? Provider
	{
		get { return (Item as IDbProvider); }
	}


	/// <summary>Gets the items of the context menu.</summary>
	/// <remarks>Entries added at the end are separated from the entries of the tree automatically. Entries can also be inserted
	///          between them, for example after the entry of a <see cref="ConnectionTreeCommand"/> (its
	///          <see cref="ToolStripItem.Tag"/>).</remarks>
	public ToolStripItemCollection Items
	{
		get;
	}
}
