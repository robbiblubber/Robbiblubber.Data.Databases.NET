namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;



/// <summary>This class provides the arguments for the <see cref="CatalogTreeView.CommandExecuting"/> event.</summary>
/// <remarks>Handlers add the services of the application to <see cref="Context"/>, for example the editor settings, or cancel the
///          command.</remarks>
[SupportedOSPlatform("windows")]
public sealed class CatalogTreeCommandExecutingEventArgs: CancelEventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="command">Command.</param>
	/// <param name="context">Context; it holds the catalog item.</param>
	public CatalogTreeCommandExecutingEventArgs(ICatalogCommand command, CatalogCommandContext context): base(false)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(context);

		Command = command;
		Context = context;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item.</summary>
	public ICatalogItem Item
	{
		get { return Context.Item; }
	}


	/// <summary>Gets the command.</summary>
	public ICatalogCommand Command
	{
		get;
	}


	/// <summary>Gets the context the command is executed with.</summary>
	public CatalogCommandContext Context
	{
		get;
	}
}
