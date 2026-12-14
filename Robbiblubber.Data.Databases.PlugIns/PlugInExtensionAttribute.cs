namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class implements an attribute that marks a class that extends a plug-in with what only rqoon offers, for
///          example windows.</summary>
/// <remarks><para>Extensions are in the assembly <c>&lt;plug-in&gt;.Controls.dll</c> next to the plug-in assembly, for example
///          <c>MyPlugIn.Controls.dll</c> for <c>MyPlugIn.dll</c>. <see cref="PlugInManager"/> loads it only in a host with windows
///          (<see cref="IPlugInHost.HasWindows"/>), so the plug-in itself can be built for every platform and is used by the shell
///          as well, while the extension is built for Windows.</para>
///          <para>The extension class implements <see cref="IPlugInExtension"/> and has a public parameterless constructor. It is
///          created after its plug-in has been initialized; the plug-in assembly usually grants the extension assembly access to
///          its internal members (<c>InternalsVisibleTo</c>).</para>
///          <para>The extension assembly itself has no plug-in classes, so it is not listed as a plug-in of its own.</para></remarks>
/// <example><code>
/// [PlugInExtension(typeof(GuidPlugIn))]
/// public sealed class GuidPlugInWindows: IPlugInExtension
/// {
///     public void Initialize(IPlugIn plugIn, IPlugInHost host)
///     {
///         host.AddMenuCommand(PlugInMenuPaths.TOOLS, new PlugInCommand("&amp;GUID Window…", m => GuidWindow.Show(m)));
///     }
/// }
/// </code></example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class PlugInExtensionAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="plugIn">Plug-in class that the class extends.</param>
	public PlugInExtensionAttribute(Type plugIn): base()
	{
		PlugIn = plugIn;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the plug-in class that the class extends.</summary>
	public Type PlugIn
	{
		get;
	}
}
