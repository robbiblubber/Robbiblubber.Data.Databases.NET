namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window of an undocked plug-in panel; the SQL window owns it.</summary>
/// <remarks><para>The window is not modal. Closing it hides the panel (<see cref="_CloseRequested"/>); "Dock" in its system menu
///          shows the panel as a tab again (<see cref="_DockRequested"/>).</para>
///          <para>The control of the panel moves between this window and the tab of the docked panel (<see cref="_PanelPage"/>);
///          the window does not own it.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PanelWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Message for commands of the system menu.</summary>
	private const int _WM_SYSCOMMAND = 0x0112;

	/// <summary>Flag of a string item of a menu.</summary>
	private const uint _MF_STRING = 0x0000;

	/// <summary>Flag of a separator of a menu.</summary>
	private const uint _MF_SEPARATOR = 0x0800;

	/// <summary>Flag that identifies an item by its command.</summary>
	private const uint _MF_BYCOMMAND = 0x0000;

	/// <summary>Command of the Dock item in the system menu; the lower four bits are zero, as for system commands, which are 0xF000
	///          and above.</summary>
	private const int _SC_DOCK = 0x0110;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if the window is really closed, because its SQL window is closed.</summary>
	private bool _Releasing = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="panel">Panel.</param>
	/// <param name="owner">SQL window.</param>
	/// <param name="bounds">Saved bounds, an empty rectangle to place the window next to the SQL window.</param>
	internal _PanelWindow(PlugInPanel panel, Form owner, Rectangle bounds)
	{
		_Panel = panel;
		Name = "_PanelWindow_" + panel.Key;
		Owner = owner;
		ShowInTaskbar = false;
		ShowIcon = false;
		StartPosition = FormStartPosition.Manual;
		MinimumSize = new Size(240, 200);

		Rectangle area = Screen.FromControl(owner).WorkingArea;
		if(bounds.IsEmpty || (!Screen.AllScreens.Any(m => m.WorkingArea.IntersectsWith(bounds))))
		{
			Size size = new(Math.Min(480, area.Width), Math.Min(Math.Max(owner.Height, 400), area.Height));
			int x = owner.Right;
			if((x + size.Width) > area.Right) { x = Math.Max(area.Left, owner.Left - size.Width); }
			bounds = new Rectangle(new Point(x, Math.Max(area.Top, owner.Top)), size);
		}
		Bounds = bounds;
		_UpdateText();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the user closes the window; the window is not closed.</summary>
	internal event EventHandler? _CloseRequested;


	/// <summary>Occurs when the user has chosen "Dock" in the system menu.</summary>
	internal event EventHandler? _DockRequested;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the panel.</summary>
	internal PlugInPanel _Panel
	{
		get;
	}


	/// <summary>Gets the control of the panel, NULL if it is not in the window.</summary>
	internal Control? _Content
	{
		get { return ((Controls.Count > 0) ? Controls[0] : null); }
	}


	/// <summary>Gets the bounds of the window in the normal state.</summary>
	internal Rectangle _NormalBounds
	{
		get { return ((WindowState == FormWindowState.Normal) ? Bounds : RestoreBounds); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Puts the control of the panel into the window; a shown window shows the control when it is in place.</summary>
	/// <param name="control">Control.</param>
	internal void _SetContent(Control control)
	{
		_Redraw._SetContent(this, control);
	}


	/// <summary>Updates the texts after the language has changed.</summary>
	internal void _UpdateText()
	{
		Text = _Panel.ToString();
		if(IsHandleCreated) { _CreateSystemMenu(true); }
	}


	/// <summary>Closes the window for good, because its SQL window is closed.</summary>
	internal void _Release()
	{
		_Releasing = true;
		Close();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the system menu of a window.</summary>
	/// <param name="hWnd">Window.</param>
	/// <param name="bRevert">Determines if the menu is reset.</param>
	/// <returns>Returns the menu.</returns>
	[DllImport("user32.dll")]
	private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);


	/// <summary>Appends an item to a menu.</summary>
	/// <param name="hMenu">Menu.</param>
	/// <param name="uFlags">Flags.</param>
	/// <param name="uIDNewItem">Command.</param>
	/// <param name="lpNewItem">Text.</param>
	/// <returns>Returns TRUE on success.</returns>
	[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "AppendMenuW")]
	private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);


	/// <summary>Removes an item from a menu.</summary>
	/// <param name="hMenu">Menu.</param>
	/// <param name="uPosition">Command of the item.</param>
	/// <param name="uFlags">Flags.</param>
	/// <returns>Returns TRUE on success.</returns>
	[DllImport("user32.dll")]
	private static extern bool RemoveMenu(IntPtr hMenu, uint uPosition, uint uFlags);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the Dock item to the system menu.</summary>
	/// <param name="replace">Determines if the item exists already and is replaced.</param>
	private void _CreateSystemMenu(bool replace)
	{
		try
		{
			IntPtr menu = GetSystemMenu(Handle, false);
			if(menu == IntPtr.Zero) return;

			if(replace) { RemoveMenu(menu, _SC_DOCK, _MF_BYCOMMAND); }
			else { AppendMenu(menu, _MF_SEPARATOR, UIntPtr.Zero, null); }
			AppendMenu(menu, _MF_STRING, (UIntPtr) _SC_DOCK, "rqoon:panels.dock".LookUp("&Dock"));
		}
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
		_CreateSystemMenu(false);
	}


	/// <inheritdoc/>
	/// <remarks>Without the control of the panel, the window shows that the panel is being loaded.</remarks>
	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if(_Content is null) { _Redraw._DrawLoading(this, e.Graphics); }
	}


	/// <inheritdoc/>
	protected override void OnControlRemoved(ControlEventArgs e)
	{
		base.OnControlRemoved(e);
		Invalidate();
	}


	/// <inheritdoc/>
	/// <remarks>The Dock item of the system menu raises <see cref="_DockRequested"/>.</remarks>
	protected override void WndProc(ref Message m)
	{
		if((m.Msg == _WM_SYSCOMMAND) && ((m.WParam.ToInt64() & 0xFFF0) == _SC_DOCK))
		{
			BeginInvoke(() => _DockRequested?.Invoke(this, EventArgs.Empty));
			return;
		}
		base.WndProc(ref m);
	}


	/// <inheritdoc/>
	/// <remarks>Closing by the user only hides the panel; the window is closed with its SQL window.</remarks>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if((!_Releasing) && (e.CloseReason is CloseReason.UserClosing or CloseReason.None))
		{
			e.Cancel = true;
			_CloseRequested?.Invoke(this, EventArgs.Empty);
			return;
		}
		base.OnFormClosing(e);
	}


	/// <inheritdoc/>
	/// <remarks>The shortcuts of the panels work as in the SQL window, so the panel can be hidden with its shortcut.</remarks>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if((Owner is _SqlWindow window) && window._ProcessPanelKey(keyData)) { return true; }
		return base.ProcessCmdKey(ref msg, keyData);
	}
}
