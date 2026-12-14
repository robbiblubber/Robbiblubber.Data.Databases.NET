namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;




/// <summary>This class turns the drawing of a control off and on, so that messages that are built show up at once and not in
///          parts.</summary>
[SupportedOSPlatform("windows")]
internal static class _Redraw
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Message WM_SETREDRAW.</summary>
	private const int _WM_SETREDRAW = 0x000B;

	/// <summary>Flag of RedrawWindow: the window is invalidated.</summary>
	private const uint _RDW_INVALIDATE = 0x0001;

	/// <summary>Flag of RedrawWindow: the background is erased.</summary>
	private const uint _RDW_ERASE = 0x0004;

	/// <summary>Flag of RedrawWindow: the children are included.</summary>
	private const uint _RDW_ALLCHILDREN = 0x0080;

	/// <summary>Flag of RedrawWindow: the frame is drawn.</summary>
	private const uint _RDW_FRAME = 0x0400;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Turns the drawing of a control off.</summary>
	/// <param name="control">Control.</param>
	/// <returns>Returns TRUE if the drawing has been turned off, FALSE if the control is not shown; then
	///          <see cref="_Resume"/> must not be called.</returns>
	internal static bool _Suspend(Control control)
	{
		if((!control.IsHandleCreated) || (!control.Visible)) { return false; }

		SendMessage(control.Handle, _WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
		return true;
	}


	/// <summary>Turns the drawing of a control on again and draws it with its children.</summary>
	/// <param name="control">Control.</param>
	internal static void _Resume(Control control)
	{
		if(!control.IsHandleCreated) return;

		SendMessage(control.Handle, _WM_SETREDRAW, (IntPtr) 1, IntPtr.Zero);
		RedrawWindow(control.Handle, IntPtr.Zero, IntPtr.Zero, (_RDW_INVALIDATE | _RDW_ERASE | _RDW_ALLCHILDREN | _RDW_FRAME));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends a message to a window.</summary>
	/// <param name="hWnd">Window.</param>
	/// <param name="msg">Message.</param>
	/// <param name="wParam">First parameter.</param>
	/// <param name="lParam">Second parameter.</param>
	/// <returns>Returns the result of the message.</returns>
	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);


	/// <summary>Redraws a window.</summary>
	/// <param name="hWnd">Window.</param>
	/// <param name="lprcUpdate">Rectangle, zero for the whole window.</param>
	/// <param name="hrgnUpdate">Region, zero for the whole window.</param>
	/// <param name="flags">Flags.</param>
	/// <returns>Returns TRUE on success.</returns>
	[DllImport("user32.dll")]
	private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);
}
