namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the tab control of the scripts of a SQL window; the sidebar uses it as well.</summary>
/// <remarks>Every tab has a cross in its header. A click on the cross, a middle click or "Close Tab" in the context menu of the tab
///          raises <see cref="_CloseRequested"/>; the window decides if the tab is closed. The context menu of the tab of a plug-in
///          panel also has "Undock", which raises <see cref="_UndockRequested"/>, and "Move to the Sidebar" or "Move to the Script
///          Tabs", which raises <see cref="_MoveRequested"/>.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ScriptTabControl: ThemedTabControl
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Space appended to the text of the tabs, to make room for the cross in their header.</summary>
	internal const string _BUTTON_SPACE = "     ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Size of the cross, in pixels at 96 dpi.</summary>
	private const int _BUTTON_SIZE = 12;

	/// <summary>Space after the cross, in pixels at 96 dpi.</summary>
	private const int _BUTTON_GAP = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Context menu of the tab headers.</summary>
	private readonly ContextMenuStrip _TabMenu = new();

	/// <summary>Close item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuClose = new();

	/// <summary>Undock item of the context menu, for the tabs of plug-in panels.</summary>
	private readonly ToolStripMenuItem _MenuUndock = new();

	/// <summary>Item "Move to the Sidebar" or "Move to the Script Tabs" of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuMove = new();

	/// <summary>Tab the context menu has been opened for, NULL if none.</summary>
	private TabPage? _MenuPage = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	public _ScriptTabControl(): base()
	{
		ShowToolTips = true;
		_MenuClose.Click += _MenuClose_Click;
		_MenuUndock.Click += _MenuUndock_Click;
		_MenuMove.Click += _MenuMove_Click;
		_TabMenu.Items.Add(_MenuMove);
		_TabMenu.Items.Add(_MenuUndock);
		_TabMenu.Items.Add(_MenuClose);
		_UpdateTexts();
		Locale.LocaleChanged += _Locale_LocaleChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the user wants to close a tab.</summary>
	internal event EventHandler<TabPage>? _CloseRequested;


	/// <summary>Occurs when the user wants to show the panel of a tab in a window of its own.</summary>
	internal event EventHandler<_PanelPage>? _UndockRequested;


	/// <summary>Occurs when the user wants to move the tab of a panel between the script tabs and the sidebar.</summary>
	internal event EventHandler<_PanelPage>? _MoveRequested;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the control is the sidebar; the context menu of a panel then moves it to the script tabs.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _IsSidebar
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Updates the localized texts.</summary>
	private void _UpdateTexts()
	{
		_MenuClose.Text = "rqoon:menu.file.closetab".LookUp("C&lose Tab");
		_MenuUndock.Text = "rqoon:panels.undock".LookUp("&Undock");
		_MenuMove.Text = (_IsSidebar ? "rqoon:panels.toscripts".LookUp("Move to the Script &Tabs") : "rqoon:panels.tosidebar".LookUp("Move to the &Sidebar"));
	}


	/// <summary>Gets the area of the cross in the header of a tab.</summary>
	/// <param name="index">Index of the tab.</param>
	/// <returns>Returns the area, an empty rectangle if there is no such tab.</returns>
	private Rectangle _GetButtonRect(int index)
	{
		if((index < 0) || (index >= TabPages.Count)) { return Rectangle.Empty; }

		Rectangle tab = GetTabRect(index);
		int size = LogicalToDeviceUnits(_BUTTON_SIZE);
		return new Rectangle(tab.Right - size - LogicalToDeviceUnits(_BUTTON_GAP), tab.Top + ((tab.Height - size) / 2), size, size);
	}


	/// <summary>Gets the index of the tab at a point.</summary>
	/// <param name="point">Point.</param>
	/// <returns>Returns the index, -1 if there is no tab at the point.</returns>
	private int _GetPageIndex(Point point)
	{
		for(int i = 0; i < TabPages.Count; i++)
		{
			if(GetTabRect(i).Contains(point)) { return i; }
		}
		return -1;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] TabControl                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	/// <remarks>Nothing is painted while the selected index is beyond the tabs. The crosses are drawn over the headers.</remarks>
	protected override void OnPaint(PaintEventArgs e)
	{
		if(SelectedIndex >= TabPages.Count) return;
		base.OnPaint(e);

		Color color = Colors.TextColor;
		if(color.IsEmpty) { color = Colors.EffectiveTheme[ThemeColor.TEXT]; }

		e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
		using Pen pen = new(color, Math.Max(1f, LogicalToDeviceUnits(_BUTTON_SIZE) / 8f));
		for(int i = 0; i < TabPages.Count; i++)
		{
			Rectangle r = _GetButtonRect(i);
			float d = (r.Width * .2f);

			e.Graphics.DrawLine(pen, r.Left + d, r.Top + d, r.Right - d, r.Bottom - d);
			e.Graphics.DrawLine(pen, r.Right - d, r.Top + d, r.Left + d, r.Bottom - d);
		}
	}


	/// <inheritdoc/>
	/// <remarks>A click on a cross or a middle click asks to close a tab; a right click opens the context menu of the tab.</remarks>
	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);

		int i = _GetPageIndex(e.Location);
		if(i < 0) return;

		TabPage page = TabPages[i];
		if(((e.Button == MouseButtons.Left) && _GetButtonRect(i).Contains(e.Location)) || (e.Button == MouseButtons.Middle))
		{
			_CloseRequested?.Invoke(this, page);
		}
		else if(e.Button == MouseButtons.Right)
		{
			_MenuPage = page;
			_MenuUndock.Visible = _MenuMove.Visible = (page is _PanelPage);
			_UpdateTexts();
			ThemeManager.Apply(_TabMenu, ThemeManager.GetTheme(this));
			_TabMenu.Show(this, e.Location);
		}
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			Locale.LocaleChanged -= _Locale_LocaleChanged;
			_TabMenu.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Close item of the context menu clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuClose_Click(object? sender, EventArgs e)
	{
		if(_MenuPage is not null) { _CloseRequested?.Invoke(this, _MenuPage); }
		_MenuPage = null;
	}


	/// <summary>Undock item of the context menu clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuUndock_Click(object? sender, EventArgs e)
	{
		if(_MenuPage is _PanelPage page) { _UndockRequested?.Invoke(this, page); }
		_MenuPage = null;
	}


	/// <summary>Move item of the context menu clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuMove_Click(object? sender, EventArgs e)
	{
		if(_MenuPage is _PanelPage page) { _MoveRequested?.Invoke(this, page); }
		_MenuPage = null;
	}


	/// <summary>Language changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_LocaleChanged(object? sender, EventArgs e)
	{
		if(IsDisposed || Disposing) return;

		if(InvokeRequired)
		{
			BeginInvoke(() => _Locale_LocaleChanged(sender, e));
			return;
		}
		_UpdateTexts();
	}
}
