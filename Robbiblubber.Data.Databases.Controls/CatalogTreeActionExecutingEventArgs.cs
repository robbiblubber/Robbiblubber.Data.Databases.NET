namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.ActionExecuting"/> event.</summary>
/// <remarks>Handlers can cancel the action or decide if the tree asks for confirmation, for example to ask with an own dialog that
///          shows the SQL.</remarks>
public sealed class CatalogTreeActionExecutingEventArgs: CancelEventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="action">Action.</param>
	/// <param name="sql">SQL the action executes, NULL if it does not execute plain SQL.</param>
	/// <param name="confirm">Determines if the tree asks for confirmation.</param>
	public CatalogTreeActionExecutingEventArgs(ICatalogItem item, ICatalogAction action, string? sql, bool confirm)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(action);

		Item = item;
		Action = action;
		Sql = sql;
		Confirm = confirm;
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


	/// <summary>Gets or sets if the tree asks for confirmation.</summary>
	/// <remarks>The initial value is TRUE for actions with <see cref="CatalogActionOption.CONFIRM"/>.</remarks>
	public bool Confirm
	{
		get; set;
	}
}
