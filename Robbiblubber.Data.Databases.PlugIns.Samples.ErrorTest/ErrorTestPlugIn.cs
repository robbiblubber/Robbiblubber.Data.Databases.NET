namespace Robbiblubber.Data.Databases.PlugIns.Samples.ErrorTest;



/// <summary>This class implements a plug-in that causes errors on request, to test the error handling of rqoon.</summary>
/// <remarks>The commands are in Plug-Ins &gt; Error Test. "Break Events" makes the handlers of WindowOpened and EditorChanged throw
///          and the command "Broken Check" fail in its visibility check, until it is chosen again.</remarks>
[PlugIn("Error Test", "robbiblubber.org", Description = "Causes errors on request to test the error handling of rqoon.")]
public sealed class ErrorTestPlugIn: IPlugIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Determines if the event handlers and the check of "Broken Check" throw.</summary>
	private bool _Broken = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Throws an exception after a second, in an <c>async void</c> method: the exception reaches the global handler of
	///          rqoon.</summary>
	private static async void _ThrowLater()
	{
		await Task.Delay(1000);
		throw new InvalidOperationException("Test error of the plug-in Error Test (async void).");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Throws if the events are broken.</summary>
	/// <param name="what">Name of the event.</param>
	private void _ThrowIfBroken(string what)
	{
		if(_Broken) { throw new InvalidOperationException("Test error of the plug-in Error Test (" + what + ")."); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Handles the WindowOpened event of the host: follows the editor changes of the window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Host_WindowOpened(object? sender, PlugInWindowEventArgs e)
	{
		_ThrowIfBroken("WindowOpened");
		e.Window.EditorChanged += _Window_EditorChanged;
	}


	/// <summary>Handles the EditorChanged event of a window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Window_EditorChanged(object? sender, EventArgs e)
	{
		_ThrowIfBroken("EditorChanged");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugIn                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	public void Initialize(IPlugInHost host)
	{
		ArgumentNullException.ThrowIfNull(host);

		host.WindowOpened += _Host_WindowOpened;
		host.AddMenuCommand(PlugInMenu.PLUGINS, new PlugInCommand("Error Test",
			new PlugInCommand("Throw in &Command", m => throw new InvalidOperationException("Test error of the plug-in Error Test (command).")),
			new PlugInCommand("Throw &Later (async void)", m => _ThrowLater()),
			new PlugInCommand("&Break Events", m =>
			{
				_Broken = !_Broken;
				m.ShowMessage("Error Test: events " + (_Broken ? "broken" : "working again") + ".");
			}),
			new PlugInCommand("Broken C&heck", m => m.ShowMessage("Error Test: the check works.")) { Visible = m => { _ThrowIfBroken("IsVisible"); return true; } }));
	}
}
