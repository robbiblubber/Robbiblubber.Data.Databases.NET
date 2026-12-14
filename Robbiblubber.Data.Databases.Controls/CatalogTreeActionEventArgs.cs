namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.ActionStarted"/> event.</summary>
/// <remarks>Handlers can show that the action is running, for example in a status bar.</remarks>
public sealed class CatalogTreeActionEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="action">Action.</param>
	/// <param name="sql">SQL the action executes, NULL if it does not execute plain SQL.</param>
	public CatalogTreeActionEventArgs(ICatalogItem item, ICatalogAction action, string? sql)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(action);

		Item = item;
		Action = action;
		Sql = sql;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item.</summary>
	public ICatalogItem Item
	{
		get;
	}


	/// <summary>Gets the action.</summary>
	public ICatalogAction Action
	{
		get;
	}


	/// <summary>Gets the SQL the action executes, NULL if it does not execute plain SQL.</summary>
	public string? Sql
	{
		get;
	}
}
