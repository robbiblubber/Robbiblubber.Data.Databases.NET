namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class provides the data of the <see cref="IPlugInHost.WindowOpened"/> event.</summary>
public sealed class PlugInWindowEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="window">Window.</param>
	public PlugInWindowEventArgs(IPlugInWindow window): base()
	{
		ArgumentNullException.ThrowIfNull(window);
		Window = window;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the window.</summary>
	public IPlugInWindow Window
	{
		get;
	}
}
