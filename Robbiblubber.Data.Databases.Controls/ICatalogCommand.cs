namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>Explorer commands implement this interface.</summary>
/// <remarks><para>Explorer commands open windows for catalog items, for example to create an index or to change the properties of
///          a trigger. They are user interface, unlike the actions of the catalog items (<see cref="ICatalogItem.Actions"/>),
///          which execute statements.</para>
///          <para>Commands belong to a provider. They are registered with <see cref="CatalogCommands.Register"/> or found by
///          <see cref="CatalogCommands.Discover(System.Reflection.Assembly)"/> through <see cref="CatalogCommandAttribute"/>; the
///          explorer shows the commands that are available for the selected item.</para></remarks>
[SupportedOSPlatform("windows")]
public interface ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the command; it is unique among the commands of a provider, for example "new.index".</summary>
	public string Key { get; }


	/// <summary>Gets the kind of the command.</summary>
	public CatalogCommandKind Kind { get; }


	/// <summary>Gets the menu text, in the current locale.</summary>
	/// <remarks>Commands of the kind <see cref="CatalogCommandKind.NEW"/> name the kind of object ("&amp;Index…"), because they
	///          are shown in the "New" submenu.</remarks>
	public string Text { get; }


	/// <summary>Gets the position of the command among the commands of the same kind; lower values come first.</summary>
	public int Order { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the command is available for a catalog item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE if the command is shown for the item, otherwise returns FALSE.</returns>
	public bool IsAvailable(ICatalogItem item);


	/// <summary>Executes the command, usually by showing a window.</summary>
	/// <param name="context">Context with the catalog item and the services of the application.</param>
	/// <returns>Returns the result: if the catalog has changed and which item the explorer selects.</returns>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context);
}
