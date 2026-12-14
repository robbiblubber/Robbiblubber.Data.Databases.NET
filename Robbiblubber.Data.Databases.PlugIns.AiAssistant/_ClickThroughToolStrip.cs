namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;



/// <summary>This class implements a tool bar that reacts to the first click while its window is inactive.</summary>
/// <remarks>A tool strip normally answers WM_MOUSEACTIVATE with MA_ACTIVATEANDEAT, so that the first click only activates the
///          window; this class lets the click through, as buttons do.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ClickThroughToolStrip: ToolStrip
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Message WM_MOUSEACTIVATE.</summary>
	private const int _WM_MOUSEACTIVATE = 0x0021;

	/// <summary>Result of WM_MOUSEACTIVATE: the window is activated and the mouse message is passed on.</summary>
	private const int _MA_ACTIVATE = 1;

	/// <summary>Result of WM_MOUSEACTIVATE: the window is activated and the mouse message is discarded.</summary>
	private const int _MA_ACTIVATEANDEAT = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] ToolStrip                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		if((m.Msg == _WM_MOUSEACTIVATE) && (m.Result == _MA_ACTIVATEANDEAT)) { m.Result = _MA_ACTIVATE; }
	}
}
