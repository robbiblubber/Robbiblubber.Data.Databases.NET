namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.CommandExecuted"/> event.</summary>
/// <remarks>Handlers refresh what else shows the catalog when <see cref="CatalogCommandResult.Changed"/> is set; when they show an
///          error themselves, they set <see cref="ShowError"/> to FALSE.</remarks>
[SupportedOSPlatform("windows")]
public sealed class CatalogTreeCommandExecutedEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="command">Command.</param>
	/// <param name="result">Result.</param>
	/// <param name="error">Error, NULL if the command has not failed.</param>
	public CatalogTreeCommandExecutedEventArgs(ICatalogItem item, ICatalogCommand command, CatalogCommandResult result, Exception? error)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(result);

		Item = item;
		Command = command;
		Result = result;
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


	/// <summary>Gets the command.</summary>
	public ICatalogCommand Command
	{
		get;
	}


	/// <summary>Gets the result; <see cref="CatalogCommandResult.None"/> if the command has failed.</summary>
	public CatalogCommandResult Result
	{
		get;
	}


	/// <summary>Gets the error, NULL if the command has not failed.</summary>
	public Exception? Error
	{
		get;
	}


	/// <summary>Gets or sets if the tree shows the error in a message box.</summary>
	/// <remarks>The initial value is TRUE if the command has failed.</remarks>
	public bool ShowError
	{
		get; set;
	}
}
