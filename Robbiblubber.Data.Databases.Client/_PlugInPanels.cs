namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class shows the panels of the plug-ins in a SQL window (see <see cref="PlugInPanel"/>).</summary>
/// <remarks><para>Every panel has an item in the View menu that shows and hides it. A docked panel is a tab of the window, at the
///          position the panel defines; its context menu has "Undock" and its cross hides it. An undocked panel has a window of
///          its own, which the SQL window owns; its system menu has "Dock" and closing it hides the panel.</para>
///          <para>The control of a panel is created when the panel is shown for the first time and kept while it is hidden, so
///          that it keeps its state; it is disposed with the window. Position and docking apply to all windows
///          (<see cref="PlugInPanel.Changed"/>). Whether a panel is shown is saved when the user shows or hides it and applies to
///          new windows.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PlugInPanels
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Window.</summary>
	private readonly _SqlWindow _Window;

	/// <summary>Panels in the order they have been added.</summary>
	private readonly List<_Item> _Items = [];

	/// <summary>View menu.</summary>
	private readonly ToolStripMenuItem _ViewMenu;

	/// <summary>Determines if the panels have been released.</summary>
	private bool _Released = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class and adds the items of the panels to the View menu.</summary>
	/// <param name="window">Window.</param>
	/// <param name="panels">Panels.</param>
	/// <param name="menu">Main menu; its shortcuts are in use.</param>
	/// <param name="viewMenu">View menu.</param>
	/// <param name="after">Item of the View menu after which the items are inserted.</param>
	internal _PlugInPanels(_SqlWindow window, IReadOnlyList<PlugInPanel> panels, MenuStrip menu, ToolStripMenuItem viewMenu, ToolStripItem after)
	{
		_Window = window;
		_ViewMenu = viewMenu;

		HashSet<Keys> shortcuts = [];
		_PlugInMenus._CollectShortcuts(menu.Items, shortcuts);

		int index = (viewMenu.DropDownItems.IndexOf(after) + 1);
		foreach(PlugInPanel i in panels)
		{
			_Item item = new(i, new ToolStripMenuItem(i.Text));
			_SetShortcut(item, shortcuts);
			item._MenuItem.Click += (s, e) => _Toggle(item);
			viewMenu.DropDownItems.Insert(index++, item._MenuItem);
			i.Changed += _Panel_Changed;
			_Items.Add(item);
		}
		viewMenu.DropDownOpening += _ViewMenu_DropDownOpening;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Applies the saved positions to the panels and saves them when they change; called once when the plug-ins have been
	///          loaded.</summary>
	/// <param name="panels">Panels.</param>
	internal static void _Attach(IReadOnlyList<PlugInPanel> panels)
	{
		foreach(PlugInPanel i in panels)
		{
			_PanelSettings settings = _Settings._GetPanel(i.Key);
			if(settings._Position is PlugInPanelPosition position) { i.Position = position; }
			if(settings._Docked is bool docked) { i.IsDocked = docked; }

			i.Changed += (s, e) =>
			{
				_PanelSettings p = _Settings._GetPanel(i.Key);
				p._Position = i.Position;
				p._Docked = i.IsDocked;
				_Settings._Save();
			};
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the panels that are shown in new windows; called when the window is loaded.</summary>
	internal void _Initialize()
	{
		foreach(_Item i in _Items)
		{
			if(_Settings._GetPanel(i._Panel.Key)._Visible ?? i._Panel.ShowByDefault) { _Show(i, false, false); }
		}
	}


	/// <summary>Gets if a panel is shown.</summary>
	/// <param name="key">Key of the panel.</param>
	/// <returns>Returns TRUE if the panel is shown, otherwise returns FALSE.</returns>
	internal bool _IsVisible(string key)
	{
		return (_Find(key)?._Visible ?? false);
	}


	/// <summary>Shows a panel.</summary>
	/// <param name="key">Key of the panel.</param>
	/// <param name="activate">Determines if the tab is selected or the window is activated.</param>
	/// <param name="remember">Determines if new windows show the panel.</param>
	/// <returns>Returns the control, NULL if there is no such panel or it could not be created.</returns>
	internal Control? _Show(string key, bool activate, bool remember)
	{
		return ((_Find(key) is _Item item) ? _Show(item, activate, remember) : null);
	}


	/// <summary>Hides a panel.</summary>
	/// <param name="key">Key of the panel.</param>
	/// <param name="remember">Determines if new windows hide the panel.</param>
	internal void _Hide(string key, bool remember)
	{
		if(_Find(key) is _Item item) { _Hide(item, remember); }
	}


	/// <summary>Shows the panel as a window of its own; the panel is undocked in all windows.</summary>
	/// <param name="page">Tab of the panel.</param>
	internal void _Undock(_PanelPage page)
	{
		page._Panel.IsDocked = false;
		if(_Find(page._Panel.Key) is _Item item) { _Show(item, true, false); }
	}


	/// <summary>Processes a key: the shortcut of a panel shows or hides it.</summary>
	/// <param name="keys">Keys.</param>
	/// <returns>Returns TRUE if the key has been processed, otherwise returns FALSE.</returns>
	internal bool _ProcessKey(Keys keys)
	{
		if(_Released || (keys == Keys.None)) { return false; }

		_Item? item = _Items.FirstOrDefault(m => m._MenuItem.ShortcutKeys == keys);
		if(item is null) { return false; }

		_Toggle(item);
		return true;
	}


	/// <summary>Gives the focus to the control of a panel.</summary>
	/// <param name="page">Tab of the panel.</param>
	internal void _Focus(_PanelPage page)
	{
		Control? control = page._Content;
		if((control is not null) && control.CanFocus) { control.Focus(); }
	}


	/// <summary>Updates the texts after the language has changed.</summary>
	internal void _UpdateTexts()
	{
		foreach(_Item i in _Items)
		{
			i._MenuItem.Text = i._Panel.Text;
			i._Page?._UpdateText();
			i._Form?._UpdateText();
		}
	}


	/// <summary>Releases the panels when the window is closed: the windows of the panels are closed, the controls disposed.</summary>
	internal void _Release()
	{
		if(_Released) return;
		_Released = true;

		_ViewMenu.DropDownOpening -= _ViewMenu_DropDownOpening;
		foreach(_Item i in _Items)
		{
			i._Panel.Changed -= _Panel_Changed;
			if(i._Form is _PanelWindow form)
			{
				if(form.Visible) { _Settings._GetPanel(i._Panel.Key)._Bounds = form._NormalBounds; }
				form._Release();
				form.Dispose();
			}
			try
			{
				i._Control?.Dispose();
			}
			catch(Exception) {}
			if((i._Page is not null) && (i._Page.Parent is null)) { i._Page.Dispose(); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the item of a panel.</summary>
	/// <param name="key">Key.</param>
	/// <returns>Returns the item, NULL if there is no such panel.</returns>
	private _Item? _Find(string key)
	{
		return _Items.FirstOrDefault(m => string.Equals(m._Panel.Key, key, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Sets the shortcut of the menu item of a panel; a shortcut that is not valid or used already is ignored, the plug-in
	///          gets a warning.</summary>
	/// <param name="item">Item.</param>
	/// <param name="shortcuts">Shortcuts in use.</param>
	private static void _SetShortcut(_Item item, HashSet<Keys> shortcuts)
	{
		string? text = item._Panel.Shortcut;
		if(string.IsNullOrWhiteSpace(text)) return;

		Keys keys = _PlugInMenus._ParseShortcut(text);
		if(keys == Keys.None)
		{
			item._Panel.Entry?.AddWarning("rqoon:plugins.shortcutinvalid".LookUp("The shortcut $KEYS of \"$COMMAND\" is not valid.", ("KEYS", text), ("COMMAND", item._Panel.ToString())));
		}
		else if(!shortcuts.Add(keys))
		{
			item._Panel.Entry?.AddWarning("rqoon:plugins.shortcutused".LookUp("The shortcut $KEYS of \"$COMMAND\" is used already and has been ignored.",
																			   ("KEYS", text), ("COMMAND", item._Panel.ToString())));
		}
		else
		{
			item._MenuItem.ShortcutKeys = keys;
			item._MenuItem.ShowShortcutKeys = _PlugInMenus._ShowShortcut(keys);
		}
	}


	/// <summary>Gets the control of a panel; it is created when it is needed for the first time.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the control, NULL if it could not be created; the status bar shows the error and the plug-in gets a
	///          warning.</returns>
	private Control? _GetControl(_Item item)
	{
		if(item._Control is not null) { return item._Control; }

		try
		{
			object control = item._Panel.CreateControl(_Window._PlugInWindow);
			if(control is not Control c) { throw new InvalidOperationException($"The panel has created a {control.GetType().Name}, not a control."); }

			item._Control = c;
			return c;
		}
		catch(Exception ex)
		{
			string text = "rqoon:panels.failed".LookUp("The panel \"$PANEL\" could not be created: $MESSAGE", ("PANEL", item._Panel.ToString()), ("MESSAGE", ex.Message));
			ErrorLog.Write(ex, "plug-in " + (item._Panel.Entry?.Name ?? "(unknown)") + ": panel " + item._Panel.Key);
			item._Panel.Entry?.AddWarning(text);
			_Window._ShowMessage(text);
			return null;
		}
	}


	/// <summary>Shows a panel, docked or in its window as its panel determines.</summary>
	/// <param name="item">Item.</param>
	/// <param name="activate">Determines if the tab is selected or the window is activated.</param>
	/// <param name="remember">Determines if new windows show the panel.</param>
	/// <returns>Returns the control, NULL if it could not be created.</returns>
	/// <remarks>The tab or the window comes first and shows that the panel is being loaded; then the control is created or moved
	///          there, which can take a while.</remarks>
	private Control? _Show(_Item item, bool activate, bool remember)
	{
		if(_Released) { return null; }

		Control? control;
		if(item._Panel.IsDocked)
		{
			_HideWindow(item);
			item._Page ??= new _PanelPage(item._Panel);
			bool shown = _Window._IsTabVisible(item._Page);
			_Window._SetTabVisible(item._Page, true);
			TabPage? selected = (activate ? _Window._SelectTab(item._Page) : null);
			_Paint(item._Page);

			if((control = _GetControl(item)) is null)
			{
				if(selected is not null) { _Window._SelectTab(selected); }
				if(!shown) { _Window._SetTabVisible(item._Page, false); }
				return null;
			}
			item._Page._SetContent(control);
			if(activate) { _Focus(item._Page); }
		}
		else
		{
			if(item._Page is not null) { _Window._SetTabVisible(item._Page, false); }
			if(item._Form is null)
			{
				item._Form = new _PanelWindow(item._Panel, _Window, _Settings._GetPanel(item._Panel.Key)._Bounds);
				item._Form._CloseRequested += (s, e) => _Hide(item, true);
				item._Form._DockRequested += (s, e) =>
				{
					item._Panel.IsDocked = true;
					_Show(item, true, false);
				};
			}
			bool shown = item._Form.Visible;
			if(!shown)
			{
				if(activate) { item._Form.Show(_Window); }
				else { _ShowInactive(item._Form); }
			}
			if(activate) { item._Form.Activate(); }
			_Paint(item._Form);

			if((control = _GetControl(item)) is null)
			{
				if(!shown) { item._Form.Hide(); }
				return null;
			}
			item._Form._SetContent(control);
			if(activate && control.CanFocus) { control.Focus(); }
		}

		item._Visible = true;
		if(remember) { _Remember(item, true); }
		return control;
	}


	/// <summary>Draws the tab or the window of a panel at once, so that it shows up before its control is created or moved
	///          there.</summary>
	/// <param name="host">Tab or window.</param>
	private static void _Paint(Control host)
	{
		if((!host.IsHandleCreated) || (!host.Visible)) return;

		host.Parent?.Update();
		host.Update();
	}


	/// <summary>Shows a window without activating it.</summary>
	/// <param name="form">Window.</param>
	private void _ShowInactive(_PanelWindow form)
	{
		form.Show(_Window);
		if(_Window.Visible) { _Window.Activate(); }
	}


	/// <summary>Hides a panel; its control is kept.</summary>
	/// <param name="item">Item.</param>
	/// <param name="remember">Determines if new windows hide the panel.</param>
	private void _Hide(_Item item, bool remember)
	{
		if(_Released) return;

		if(item._Page is not null) { _Window._SetTabVisible(item._Page, false); }
		_HideWindow(item);
		item._Visible = false;
		if(remember) { _Remember(item, false); }
	}


	/// <summary>Hides the window of a panel and saves its bounds.</summary>
	/// <param name="item">Item.</param>
	private static void _HideWindow(_Item item)
	{
		if((item._Form is not _PanelWindow form) || (!form.Visible)) return;

		_Settings._GetPanel(item._Panel.Key)._Bounds = form._NormalBounds;
		form.Hide();
	}


	/// <summary>Shows or hides a panel from the View menu or its shortcut: a hidden panel is shown and activated, a shown panel is
	///          hidden.</summary>
	/// <param name="item">Item.</param>
	private void _Toggle(_Item item)
	{
		if(item._Visible) { _Hide(item, true); }
		else { _Show(item, true, true); }
	}


	/// <summary>Saves whether new windows show a panel.</summary>
	/// <param name="item">Item.</param>
	/// <param name="visible">Determines if the panel is shown.</param>
	private static void _Remember(_Item item, bool visible)
	{
		_Settings._GetPanel(item._Panel.Key)._Visible = visible;
		_Settings._Save();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Position or docking of a panel changed: a shown panel moves to its new place.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Panel_Changed(object? sender, EventArgs e)
	{
		if(_Released || _Window.IsDisposed) return;
		if(_Window.InvokeRequired)
		{
			_Window.BeginInvoke(() => _Panel_Changed(sender, e));
			return;
		}

		if((_Items.FirstOrDefault(m => m._Panel == sender) is not _Item item) || (!item._Visible)) return;

		bool selected = ((item._Page is not null) && _Window._IsSelectedTab(item._Page));
		if(item._Page is not null) { _Window._SetTabVisible(item._Page, false); }
		_Show(item, selected, false);
	}


	/// <summary>View menu opening: the items of the panels are checked if the panels are shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ViewMenu_DropDownOpening(object? sender, EventArgs e)
	{
		foreach(_Item i in _Items)
		{
			i._MenuItem.Text = i._Panel.Text;
			i._MenuItem.Checked = i._Visible;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Item                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class keeps the state of a panel in the window.</summary>
	/// <param name="panel">Panel.</param>
	/// <param name="menuItem">Item of the View menu.</param>
	private sealed class _Item(PlugInPanel panel, ToolStripMenuItem menuItem)
	{
		/// <summary>Gets the panel.</summary>
		internal PlugInPanel _Panel
		{
			get;
		} = panel;


		/// <summary>Gets the item of the View menu.</summary>
		internal ToolStripMenuItem _MenuItem
		{
			get;
		} = menuItem;


		/// <summary>Gets or sets the control, NULL if it has not been created yet.</summary>
		internal Control? _Control
		{
			get; set;
		}


		/// <summary>Gets or sets the tab, NULL if the panel has not been docked yet.</summary>
		internal _PanelPage? _Page
		{
			get; set;
		}


		/// <summary>Gets or sets the window, NULL if the panel has not been undocked yet.</summary>
		internal _PanelWindow? _Form
		{
			get; set;
		}


		/// <summary>Gets or sets if the panel is shown.</summary>
		internal bool _Visible
		{
			get; set;
		}
	}
}
