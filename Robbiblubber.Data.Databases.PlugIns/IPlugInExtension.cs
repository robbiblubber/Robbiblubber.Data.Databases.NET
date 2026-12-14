namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>Extensions of plug-ins implement this interface.</summary>
/// <remarks>An extension class is marked with <see cref="PlugInExtensionAttribute"/> and has a public parameterless constructor.
///          <see cref="PlugInManager"/> creates it in a host with windows (<see cref="IPlugInHost.HasWindows"/>) after its plug-in
///          has been initialized, and calls <see cref="Initialize"/>; there the extension adds what needs windows, for example menu
///          commands that open windows. What it registers belongs to the plug-in. Exceptions thrown by
///          <see cref="Initialize"/> are shown as warnings of the plug-in; the plug-in stays loaded.</remarks>
public interface IPlugInExtension
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Initializes the extension.</summary>
	/// <param name="plugIn">Plug-in that the extension extends; it has been initialized.</param>
	/// <param name="host">Host application.</param>
	public void Initialize(IPlugIn plugIn, IPlugInHost host);
}
