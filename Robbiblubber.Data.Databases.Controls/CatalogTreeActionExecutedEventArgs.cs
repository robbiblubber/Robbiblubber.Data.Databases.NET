namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.ActionExecuted"/> event.</summary>
/// <remarks>Handlers can log the result; when they show an error themselves, they set <see cref="ShowError"/> to FALSE.</remarks>
public sealed class CatalogTreeActionExecutedEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="action">Action.</param>
	/// <param name="error">Error, NULL if the action has been executed.</param>
	public CatalogTreeActionExecutedEventArgs(ICatalogItem item, ICatalogAction action, Exception? error)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(action);

		Item = item;
		Action = action;
		Error = error;
		ShowError = (error is not null);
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


	/// <summary>Gets the error, NULL if the action has been executed.</summary>
	public Exception? Error
	{
		get;
	}


	/// <summary>Gets or sets if the tree shows the error in a message box.</summary>
	/// <remarks>The initial value is TRUE if the action has failed.</remarks>
	public bool ShowError
	{
		get; set;
	}
}
