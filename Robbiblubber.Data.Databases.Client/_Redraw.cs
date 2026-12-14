namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class turns the drawing of a control off and on, so that a control that is built or moved shows up at once and
///          not in parts, and draws the notice of a panel that is being loaded.</summary>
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


	/// <summary>Draws the notice that a panel is being loaded, in the middle of a control.</summary>
	/// <param name="control">Control.</param>
	/// <param name="graphics">Graphics.</param>
	internal static void _DrawLoading(Control control, Graphics graphics)
	{
		TextRenderer.DrawText(graphics, "rqoon:panels.loading".LookUp("Loading…"), control.Font, control.ClientRectangle, ThemeManager.GetTheme(control)[ThemeColor.GRAY_TEXT],
							  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
	}


	/// <summary>Puts a control into a panel host (a tab or a window), with the drawing of the host turned off, so that the
	///          control shows up when it is in place.</summary>
	/// <param name="host">Host.</param>
	/// <param name="control">Control.</param>
	internal static void _SetContent(Control host, Control control)
	{
		if(control.Parent == host) return;

		bool suspended = _Suspend(host);
		try
		{
			control.Dock = DockStyle.Fill;
			host.Controls.Add(control);
			if(suspended)
			{
				host.PerformLayout();
				control.CreateControl();
			}
		}
		finally
		{
			if(suspended) { _Resume(host); }
		}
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
