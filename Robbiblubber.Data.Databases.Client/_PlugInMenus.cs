namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class adds the menu commands of the plug-ins to the main menu and the context menus of a SQL window.</summary>
/// <remarks><para>Menus are identified by paths (<see cref="PlugInMenuPaths"/>). rqoon provides the places in File, Edit, Query,
///          Data, View, Tools and Help, where commands are inserted after a separator; in Data with the submenus Export and Import.
///          The menu "Plug-Ins" follows Tools. Menus that plug-ins define in the main menu are inserted between Tools
///          and Window. The context menu of the result tables has the commands of the path "result", the context menu of the
///          SQL editors those of "editor", the context menu of the explorer those of "explorer/table" and "explorer/view" for
///          tables and views. Plug-ins share the menus;
///          within a menu, the items of different plug-ins are separated. Menus without commands are not shown.</para>
///          <para>When a menu opens, the commands ask their plug-ins if they are shown and enabled. While the menus are closed, all
///          commands are shown and enabled, so that their shortcuts work; a shortcut asks again before it executes the command.
///          A shortcut that rqoon or another plug-in uses already is ignored, the plug-in list shows a warning. Like the shortcuts
///          of rqoon, shortcuts with Ctrl+Shift or Ctrl+Alt are not shown in the menu. Shortcuts of commands in context menus are
///          ignored. Commands can have submenus.</para>
///          <para>Images of commands (<see cref="PlugInCommand.Image"/>, <see cref="PlugInCommand.DarkImage"/>) are decoded once
///          and shared by all windows; an image that cannot be read is ignored, the plug-in list shows a warning.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PlugInMenus
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Decoded images by image data, NULL for data that cannot be read.</summary>
	private static readonly ConditionalWeakTable<byte[], Image?> _Images = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Window.</summary>
	private readonly _SqlWindow _Window;

	/// <summary>Commands by menu item.</summary>
	private readonly Dictionary<ToolStripMenuItem, PlugInCommand> _Commands = [];

	/// <summary>Commands whose visibility or availability check has failed; they are hidden in this window.</summary>
	private readonly HashSet<PlugInCommand> _Failed = [];

	/// <summary>Plug-in separators by menu.</summary>
	private readonly Dictionary<ToolStripMenuItem, ToolStripSeparator> _Separators = [];

	/// <summary>Menu nodes by path.</summary>
	private readonly Dictionary<string, _Node> _Nodes = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Nodes of menus in the main menu that plug-ins define.</summary>
	private readonly List<_Node> _OwnRoots = [];

	/// <summary>Menu items of menus by item.</summary>
	private readonly Dictionary<ToolStripMenuItem, _Node> _Menus = [];

	/// <summary>Menu items in the context menus of the result tables and the SQL editors.</summary>
	private readonly HashSet<ToolStripMenuItem> _ResultItems = [];

	/// <summary>Menu items in the context menu of the run log.</summary>
	private readonly HashSet<ToolStripMenuItem> _LogItems = [];

	/// <summary>Context menu of the run log.</summary>
	private readonly ContextMenuStrip _LogMenu;

	/// <summary>Separators before the plug-in commands by context menu.</summary>
	private readonly Dictionary<ContextMenuStrip, ToolStripSeparator> _ContextSeparators = [];

	/// <summary>Menu items in the context menu of the explorer.</summary>
	private readonly HashSet<ToolStripMenuItem> _ExplorerItems = [];

	/// <summary>Paths of the context menus of the explorer that have content.</summary>
	private readonly HashSet<string> _ExplorerMenus = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Catalog item of the context menu of the explorer opened last.</summary>
	private ICatalogItem? _ExplorerItem = null;

	/// <summary>Set that collects the menu items while a context menu is created, NULL for the main menu.</summary>
	private HashSet<ToolStripMenuItem>? _Collect = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class and adds the commands to the menu.</summary>
	/// <param name="window">Window.</param>
	/// <param name="menu">Main menu.</param>
	/// <param name="places">Function that returns the menu of rqoon and the item after which plug-in commands are inserted, NULL
	///                      to append them.</param>
	/// <param name="before">Menu before which the menu "Plug-Ins" and the menus of plug-ins are inserted.</param>
	/// <param name="table">Context menu of the result tables.</param>
	/// <param name="editor">Context menu of the SQL editors.</param>
	/// <param name="log">Context menu of the run log.</param>
	/// <param name="definitions">Menus defined by plug-ins.</param>
	/// <param name="commands">Commands.</param>
	internal _PlugInMenus(_SqlWindow window, MenuStrip menu, Func<PlugInMenu, (ToolStripMenuItem Menu, ToolStripItem? After)> places,
						  ToolStripMenuItem before, ContextMenuStrip table, ContextMenuStrip editor, ContextMenuStrip log,
						  IReadOnlyList<PlugInMenuDefinition> definitions, IReadOnlyList<PlugInMenuCommand> commands)
	{
		_Window = window;
		_LogMenu = log;

		HashSet<Keys> shortcuts = [];
		_CollectShortcuts(menu.Items, shortcuts);

		foreach(string i in new[] { PlugInMenuPaths.FILE, PlugInMenuPaths.EDIT, PlugInMenuPaths.QUERY, PlugInMenuPaths.VIEW, PlugInMenuPaths.TOOLS, PlugInMenuPaths.HELP,
									PlugInMenuPaths.RESULT, PlugInMenuPaths.EDITOR, PlugInMenuPaths.LOG })
		{
			_Nodes.Add(i, new _Node(i, () => string.Empty, null));
		}
		_Nodes.Add(PlugInMenuPaths.PLUGINS, new _Node(PlugInMenuPaths.PLUGINS, () => "rqoon:menu.plugins".LookUp("&Plug-Ins"), null));
		_Node dataNode = new(PlugInMenuPaths.DATA, () => "rqoon:menu.data".LookUp("&Data"), null);
		_Nodes.Add(PlugInMenuPaths.DATA, dataNode);
		_Define(PlugInMenuPaths.DATA_EXPORT, () => "rqoon:menu.data.export".LookUp("&Export"), null);
		_Define(PlugInMenuPaths.DATA_IMPORT, () => "rqoon:menu.data.import".LookUp("&Import"), null);
		foreach(string i in new[] { PlugInMenuPaths.GetParent(PlugInMenuPaths.EXPLORER_TABLE)!, PlugInMenuPaths.EXPLORER_TABLE, PlugInMenuPaths.EXPLORER_VIEW,
								   PlugInMenuPaths.EXPLORER_SCHEMA })
		{
			_Nodes.Add(i, new _Node(i, () => string.Empty, null));
		}

		foreach(PlugInMenuDefinition i in definitions)
		{
			if(!_Nodes.ContainsKey(i.Path)) { _Define(i.Path, () => i.Text, i.Entry); }
		}
		foreach(PlugInMenuCommand i in commands) { _GetNode(i.Path, i.Entry)._Children.Add(i); }

		foreach(PlugInMenu i in new[] { PlugInMenu.FILE, PlugInMenu.EDIT, PlugInMenu.QUERY, PlugInMenu.DATA, PlugInMenu.VIEW, PlugInMenu.TOOLS, PlugInMenu.HELP })
		{
			_Node node = _Nodes[PlugInMenuPaths.GetPath(i)];
			if(!node._HasContent) continue;

			(ToolStripMenuItem target, ToolStripItem? after) = places(i);
			int index = ((after is null) ? target.DropDownItems.Count : (target.DropDownItems.IndexOf(after) + 1));
			ToolStripSeparator sep = new();
			target.DropDownItems.Insert(index, sep);
			_Separators.Add(target, sep);
			_Render(node, target.DropDownItems, index + 1, shortcuts);
			target.DropDownOpening += _Menu_DropDownOpening;
			target.DropDownClosed += _Menu_DropDownClosed;
		}

		foreach((string path, ContextMenuStrip strip) in new[] { (PlugInMenuPaths.RESULT, table), (PlugInMenuPaths.EDITOR, editor), (PlugInMenuPaths.LOG, log) })
		{
			_Node node = _Nodes[path];
			if(!node._HasContent) continue;

			if(strip.Items.Count > 0)
			{
				ToolStripSeparator sep = new();
				strip.Items.Add(sep);
				_ContextSeparators.Add(strip, sep);
			}
			_Collect = ((strip == log) ? _LogItems : _ResultItems);
			_Render(node, strip.Items, -1, null);
			strip.Opening += _Context_Opening;
		}

		foreach(string i in new[] { PlugInMenuPaths.EXPLORER_TABLE, PlugInMenuPaths.EXPLORER_VIEW, PlugInMenuPaths.EXPLORER_SCHEMA })
		{
			if(_Nodes[i]._HasContent) { _ExplorerMenus.Add(i); }
		}
		_Collect = null;

		_Node plugins = _Nodes[PlugInMenuPaths.PLUGINS];
		if(plugins._HasContent) { menu.Items.Insert(menu.Items.IndexOf(before), _CreateMenu(plugins, shortcuts)); }
		foreach(_Node i in _OwnRoots.Where(m => m._HasContent)) { menu.Items.Insert(menu.Items.IndexOf(before), _CreateMenu(i, shortcuts)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the menu items of the commands; for tests.</summary>
	internal IReadOnlyList<ToolStripMenuItem> _Items
	{
		get { return _Commands.Keys.ToArray(); }
	}


	/// <summary>Updates the commands of a context menu as if it were opened; for tests.</summary>
	/// <param name="menu">Context menu.</param>
	/// <returns>Returns TRUE if the menu would open, FALSE if it has no visible items.</returns>
	internal bool _Update(ContextMenuStrip menu)
	{
		CancelEventArgs e = new();
		_Context_Opening(menu, e);
		return (!e.Cancel);
	}


	/// <summary>Adds the commands for a catalog item to the context menu of the explorer.</summary>
	/// <remarks>The explorer disposes the items when the menu is opened again, so new items are created each time.</remarks>
	/// <param name="item">Catalog item.</param>
	/// <param name="items">Items of the context menu; the commands are appended.</param>
	/// <returns>Returns TRUE if commands have been added, otherwise FALSE.</returns>
	internal bool _AddExplorerItems(ICatalogItem item, ToolStripItemCollection items)
	{
		string? path = _GetExplorerPath(item.Kind);
		if((path is null) || (!_ExplorerMenus.Contains(path))) { return false; }

		foreach(ToolStripMenuItem i in _ExplorerItems)
		{
			_Commands.Remove(i);
			_Menus.Remove(i);
		}
		_ExplorerItems.Clear();

		ToolStripItem[] menu;
		using(ContextMenuStrip strip = new())
		{
			_Collect = _ExplorerItems;
			try { _Render(_Nodes[path], strip.Items, -1, null); }
			finally { _Collect = null; }
			menu = strip.Items.Cast<ToolStripItem>().ToArray();
			strip.Items.Clear();
		}

		_ExplorerItem = item;
		if(!_UpdateItems(menu, new _PlugInContext(_Window, item)))
		{
			foreach(ToolStripItem i in menu) { i.Dispose(); }
			return false;
		}

		foreach(ToolStripItem i in menu) { items.Add(i); }
		return true;
	}


	/// <summary>Gets the menu item of a menu, NULL if the menu is not shown; for tests.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the menu item.</returns>
	internal ToolStripMenuItem? _GetMenuForTest(string path)
	{
		return _Menus.FirstOrDefault(m => string.Equals(m.Value._Path, path, StringComparison.OrdinalIgnoreCase)).Key;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets if a shortcut is shown in the menu: rqoon does not show shortcuts with Ctrl+Shift or Ctrl+Alt.</summary>
	/// <param name="keys">Shortcut.</param>
	/// <returns>Returns TRUE if the shortcut is shown, otherwise FALSE.</returns>
	internal static bool _ShowShortcut(Keys keys)
	{
		return (!(((keys & Keys.Control) == Keys.Control) && ((keys & (Keys.Shift | Keys.Alt)) != Keys.None)));
	}


	/// <summary>Parses a shortcut.</summary>
	/// <param name="text">Text, for example <c>Ctrl+Shift+G</c>.</param>
	/// <returns>Returns the keys, <see cref="Keys.None"/> if the text is not a valid shortcut.</returns>
	internal static Keys _ParseShortcut(string text)
	{
		Keys rval = Keys.None;
		foreach(string i in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
		{
			Keys key;
			switch(i.ToLowerInvariant())
			{
				case "ctrl": case "control": key = Keys.Control; break;
				case "shift": key = Keys.Shift; break;
				case "alt": key = Keys.Alt; break;
				default:
					if((!Enum.TryParse(i, true, out key)) || (!Enum.IsDefined(key)) || ((key & Keys.Modifiers) != Keys.None) || (int.TryParse(i, out _)))
					{
						return Keys.None;
					}
					if((rval & Keys.KeyCode) != Keys.None) { return Keys.None; }
					break;
			}
			rval |= key;
		}
		return (ToolStripManager.IsValidShortcut(rval) ? rval : Keys.None);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Decodes an image of a command.</summary>
	/// <param name="data">Image data, NULL for none.</param>
	/// <param name="invalid">Returns TRUE if there is data that cannot be read.</param>
	/// <returns>Returns the image, NULL if there is none or if it cannot be read. The image is cached and shared.</returns>
	internal static Image? _DecodeImage(byte[]? data, out bool invalid)
	{
		invalid = false;
		if((data is null) || (data.Length == 0)) { return null; }

		if(!_Images.TryGetValue(data, out Image? rval))
		{
			try
			{
				using MemoryStream stream = new(data);
				using Image image = Image.FromStream(stream);
				rval = new Bitmap(image);
			}
			catch(Exception ex) when ((ex is ArgumentException) || (ex is ExternalException) || (ex is OutOfMemoryException)) { rval = null; }

			_Images.AddOrUpdate(data, rval);
		}

		invalid = (rval is null);
		return rval;
	}


	/// <summary>Sets the image of the menu item of a command and its dark variant.</summary>
	/// <param name="item">Menu item.</param>
	/// <param name="command">Command.</param>
	/// <param name="entry">Entry of the plug-in, NULL if it is not known.</param>
	private static void _SetImage(ToolStripMenuItem item, PlugInCommand command, PlugInEntry? entry)
	{
		Image? image = _DecodeImage(command.Image, out bool invalid);
		Image? dark = _DecodeImage(command.DarkImage, out bool darkInvalid);

		if(invalid || darkInvalid)
		{
			entry?.AddWarning("rqoon:plugins.imageinvalid".LookUp("The image of \"$COMMAND\" cannot be read.", ("COMMAND", command.ToString())));
		}
		if(image is null) return;

		item.Image = image;
		if(dark is not null) { _DarkImages._SetDark(item, dark); }
	}


	/// <summary>Gets the path of the context menu of the explorer for a kind of catalog items.</summary>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the path, NULL if the kind has no context menu for plug-ins.</returns>
	internal static string? _GetExplorerPath(CatalogKind kind)
	{
		CatalogKind k = (kind.Base ?? kind);
		if((kind == CatalogKind.Table) || (k == CatalogKind.Table)) { return PlugInMenuPaths.EXPLORER_TABLE; }
		if((kind == CatalogKind.View) || (kind == CatalogKind.MaterializedView) || (k == CatalogKind.View) || (k == CatalogKind.MaterializedView))
		{
			return PlugInMenuPaths.EXPLORER_VIEW;
		}
		if((kind == CatalogKind.Schema) || (kind == CatalogKind.Database) || (k == CatalogKind.Schema) || (k == CatalogKind.Database)) { return PlugInMenuPaths.EXPLORER_SCHEMA; }
		return null;
	}


	/// <summary>Collects the shortcuts of menu items.</summary>
	/// <param name="items">Items.</param>
	/// <param name="shortcuts">Shortcuts.</param>
	internal static void _CollectShortcuts(ToolStripItemCollection items, HashSet<Keys> shortcuts)
	{
		foreach(ToolStripMenuItem i in items.OfType<ToolStripMenuItem>())
		{
			if(i.ShortcutKeys != Keys.None) { shortcuts.Add(i.ShortcutKeys); }
			if(!string.IsNullOrWhiteSpace(i.ShortcutKeyDisplayString))
			{
				Keys keys = _ParseShortcut(i.ShortcutKeyDisplayString);
				if(keys != Keys.None) { shortcuts.Add(keys); }
			}
			_CollectShortcuts(i.DropDownItems, shortcuts);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Updates the texts after the language has changed.</summary>
	internal void _UpdateTexts()
	{
		foreach(KeyValuePair<ToolStripMenuItem, PlugInCommand> i in _Commands) { i.Key.Text = i.Value.Text; }
		foreach(KeyValuePair<ToolStripMenuItem, _Node> i in _Menus) { i.Key.Text = i.Value._Text(); }
	}


	/// <summary>Updates the commands of a menu as if it were opened; for tests.</summary>
	/// <param name="menu">Menu.</param>
	internal void _Update(ToolStripMenuItem menu)
	{
		_Menu_DropDownOpening(menu, EventArgs.Empty);
	}


	/// <summary>Shows and enables all commands of a menu as if it were closed; for tests.</summary>
	/// <param name="menu">Menu.</param>
	internal void _Reset(ToolStripMenuItem menu)
	{
		_Menu_DropDownClosed(menu, EventArgs.Empty);
	}


	/// <summary>Executes the command of a menu item if it is shown and enabled.</summary>
	/// <param name="item">Menu item.</param>
	/// <returns>Returns TRUE if the command has been executed, FALSE if it is hidden or disabled or has failed; the error has been
	///          shown.</returns>
	/// <remarks>Afterwards the status bar is updated, because the command can have changed the transaction of a tab.</remarks>
	internal async Task<bool> _ExecuteAsync(ToolStripMenuItem item)
	{
		if(!_Commands.TryGetValue(item, out PlugInCommand? command)) { return false; }

		_PlugInContext context = _CreateContext(item);
		if(!_IsAvailable(command, context, out _)) { return false; }

		try
		{
			await command.ExecuteAsync(context);
			return true;
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "plug-in " + (_Program._Host?.FindEntry(ex)?.Name ?? "(unknown)") + ": command " + command.DefaultText);
			_Program._ShowError(_Window, "rqoon:plugins.commandfailed".LookUp("The command \"$COMMAND\" has failed: $MESSAGE",
																			   ("COMMAND", command.ToString()), ("MESSAGE", ex.Message)));
			return false;
		}
		finally { _Window._InvokeUpdateState(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates the context for a menu item: in the context menu of the result tables without catalog item, in the context
	///          menu of the explorer with its item, in the main menu with the item selected in the focused explorer.</summary>
	/// <param name="item">Menu item.</param>
	/// <returns>Returns the context.</returns>
	private _PlugInContext _CreateContext(ToolStripMenuItem item)
	{
		if(_ResultItems.Contains(item)) { return new _PlugInContext(_Window, null); }
		if(_LogItems.Contains(item)) { return new _PlugInContext(_Window, null, _Window._GetLogEntry()); }
		if(_ExplorerItems.Contains(item)) { return new _PlugInContext(_Window, _ExplorerItem); }
		return new _PlugInContext(_Window);
	}


	/// <summary>Defines a menu node; parents that are not defined are defined with the last segment of their path as text.</summary>
	/// <param name="path">Normalized path.</param>
	/// <param name="text">Function that returns the text.</param>
	/// <param name="entry">Entry of the plug-in, NULL for rqoon.</param>
	/// <returns>Returns the node.</returns>
	private _Node _Define(string path, Func<string> text, PlugInEntry? entry)
	{
		_Node rval = new(path, text, entry);
		_Nodes.Add(path, rval);

		string? parent = PlugInMenuPaths.GetParent(path);
		if(parent is null) { _OwnRoots.Add(rval); }
		else { _GetNode(parent, entry)._Children.Add(rval); }
		return rval;
	}


	/// <summary>Gets the node of a path; a menu that is not defined is defined with the last segment of its path as text, the
	///          plug-in gets a warning.</summary>
	/// <param name="path">Normalized path.</param>
	/// <param name="entry">Entry of the plug-in, NULL for rqoon.</param>
	/// <returns>Returns the node.</returns>
	private _Node _GetNode(string path, PlugInEntry? entry)
	{
		if(_Nodes.TryGetValue(path, out _Node? rval)) { return rval; }

		entry?.AddWarning("rqoon:plugins.menuundefined".LookUp("The menu $PATH is not defined.", ("PATH", path)));
		string text = path[(path.LastIndexOf('/') + 1)..];
		return _Define(path, () => text, entry);
	}


	/// <summary>Creates the menu item of a menu node with its items.</summary>
	/// <param name="node">Node.</param>
	/// <param name="shortcuts">Shortcuts in use, NULL in a context menu, where shortcuts are ignored.</param>
	/// <returns>Returns the menu item.</returns>
	private ToolStripMenuItem _CreateMenu(_Node node, HashSet<Keys>? shortcuts)
	{
		ToolStripMenuItem rval = new() { Text = node._Text() };
		_Menus.Add(rval, node);
		_Collect?.Add(rval);
		_Render(node, rval.DropDownItems, -1, shortcuts);
		rval.DropDownOpening += _Menu_DropDownOpening;
		rval.DropDownClosed += _Menu_DropDownClosed;
		return rval;
	}


	/// <summary>Adds the items of a menu node to a menu; the items of different plug-ins are separated.</summary>
	/// <param name="node">Node.</param>
	/// <param name="menu">Items of the menu.</param>
	/// <param name="index">Index of the first item, -1 to append.</param>
	/// <param name="shortcuts">Shortcuts in use, NULL in a context menu, where shortcuts are ignored.</param>
	private void _Render(_Node node, ToolStripItemCollection menu, int index, HashSet<Keys>? shortcuts)
	{
		bool first = true;
		PlugInEntry? owner = null;
		foreach(object i in node._Children)
		{
			if((i is _Node n) && (!n._HasContent)) continue;

			PlugInEntry? current = ((i is _Node m) ? m._Owner : ((PlugInMenuCommand) i).Entry);
			List<ToolStripItem> items = [];
			if((!first) && (current != owner)) { items.Add(new ToolStripSeparator()); }
			items.Add((i is _Node k) ? _CreateMenu(k, shortcuts) : _CreateItem(((PlugInMenuCommand) i).Command, current, shortcuts));
			first = false;
			owner = current;

			foreach(ToolStripItem j in items)
			{
				if(index < 0) { menu.Add(j); }
				else { menu.Insert(index++, j); }
			}
		}
	}


	/// <summary>Creates the menu item of a command, with the items of its submenu.</summary>
	/// <param name="command">Command.</param>
	/// <param name="entry">Entry of the plug-in, NULL if it is not known.</param>
	/// <param name="shortcuts">Shortcuts in use, NULL in a context menu, where shortcuts are ignored.</param>
	/// <returns>Returns the menu item.</returns>
	private ToolStripMenuItem _CreateItem(PlugInCommand command, PlugInEntry? entry, HashSet<Keys>? shortcuts)
	{
		ToolStripMenuItem rval = new() { Text = command.Text };
		_Commands.Add(rval, command);
		_Collect?.Add(rval);
		_SetImage(rval, command, entry);

		if(command.IsSubmenu)
		{
			foreach(PlugInCommand i in command.Items) { rval.DropDownItems.Add(_CreateItem(i, entry, shortcuts)); }
			rval.DropDownOpening += _Menu_DropDownOpening;
			rval.DropDownClosed += _Menu_DropDownClosed;
			return rval;
		}

		if((shortcuts is not null) && (!string.IsNullOrWhiteSpace(command.Shortcut)))
		{
			Keys keys = _ParseShortcut(command.Shortcut);
			if(keys == Keys.None)
			{
				entry?.AddWarning("rqoon:plugins.shortcutinvalid".LookUp("The shortcut $KEYS of \"$COMMAND\" is not valid.",
																		 ("KEYS", command.Shortcut), ("COMMAND", command.ToString())));
			}
			else if(!shortcuts.Add(keys))
			{
				entry?.AddWarning("rqoon:plugins.shortcutused".LookUp("The shortcut $KEYS of \"$COMMAND\" is used already and has been ignored.",
																	  ("KEYS", command.Shortcut), ("COMMAND", command.ToString())));
			}
			else
			{
				rval.ShortcutKeys = keys;
				rval.ShowShortcutKeys = _ShowShortcut(keys);
			}
		}
		rval.Click += _Item_Click;
		return rval;
	}



	/// <summary>Determines if a command is shown and enabled, as its plug-in determines.</summary>
	/// <param name="command">Command.</param>
	/// <param name="context">Context.</param>
	/// <param name="visible">Returns if the command is shown.</param>
	/// <returns>Returns TRUE if the command is shown and enabled, otherwise FALSE.</returns>
	/// <remarks>A command whose check throws is hidden in this window from then on; the error is reported once (see
	///          <see cref="PlugInHost.ReportError"/>).</remarks>
	private bool _IsAvailable(PlugInCommand command, _PlugInContext context, out bool visible)
	{
		visible = false;
		if(_Failed.Contains(command)) { return false; }

		try
		{
			visible = command.IsVisible(context);
			return (visible && command.IsEnabled(context));
		}
		catch(Exception ex)
		{
			visible = false;
			_Failed.Add(command);
			_Program._Host?.ReportError(ex, "command " + command.DefaultText);
			return false;
		}
	}


	/// <summary>Shows and enables the commands of a menu as their plug-ins determine.</summary>
	/// <param name="items">Items of the menu.</param>
	/// <param name="context">Context.</param>
	/// <returns>Returns TRUE if a command or a menu of plug-ins is shown, otherwise FALSE.</returns>
	private bool _UpdateItems(IEnumerable<ToolStripItem> items, _PlugInContext context)
	{
		bool rval = false;
		foreach(ToolStripMenuItem i in items.OfType<ToolStripMenuItem>())
		{
			if(_Menus.ContainsKey(i)) { rval = true; }
			if(!_Commands.TryGetValue(i, out PlugInCommand? command)) continue;

			bool enabled = _IsAvailable(command, context, out bool visible);
			i.Text = command.Text;
			i.Visible = visible;
			i.Enabled = enabled;
			rval |= visible;
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Menu opening: shows and enables the commands as their plug-ins determine.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_DropDownOpening(object? sender, EventArgs e)
	{
		if(sender is not ToolStripMenuItem menu) return;

		bool any = _UpdateItems(menu.DropDownItems.Cast<ToolStripItem>(), _CreateContext(menu));
		if(_Separators.TryGetValue(menu, out ToolStripSeparator? sep)) { sep.Visible = any; }
	}


	/// <summary>Context menu opening: shows and enables the commands as their plug-ins determine; a menu without visible items does
	///          not open.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Context_Opening(object? sender, CancelEventArgs e)
	{
		if(sender is not ContextMenuStrip menu) return;

		bool any = _UpdateItems(menu.Items.Cast<ToolStripItem>(), new _PlugInContext(_Window, null, ((menu == _LogMenu) ? _Window._GetLogEntry() : null)));
		if(_ContextSeparators.TryGetValue(menu, out ToolStripSeparator? sep)) { sep.Visible = any; }
		if(!menu.Items.Cast<ToolStripItem>().Any(m => (m is not ToolStripSeparator) && m.Available)) { e.Cancel = true; }
	}


	/// <summary>Menu closed: shows and enables all commands, so that their shortcuts work.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_DropDownClosed(object? sender, EventArgs e)
	{
		if(sender is not ToolStripMenuItem menu) return;

		foreach(ToolStripMenuItem i in menu.DropDownItems.OfType<ToolStripMenuItem>())
		{
			if(!_Commands.ContainsKey(i)) continue;

			i.Visible = true;
			i.Enabled = true;
		}
	}


	/// <summary>Command clicked or its shortcut pressed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Item_Click(object? sender, EventArgs e)
	{
		if(sender is ToolStripMenuItem item) { await _ExecuteAsync(item); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Node                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class represents a menu: its submenus and commands in the order they have been added.</summary>
	/// <param name="path">Normalized path.</param>
	/// <param name="text">Function that returns the text.</param>
	/// <param name="owner">Entry of the plug-in that has defined the menu, NULL for rqoon.</param>
	private sealed class _Node(string path, Func<string> text, PlugInEntry? owner)
	{
		/// <summary>Gets the path.</summary>
		internal string _Path { get; } = path;

		/// <summary>Gets the function that returns the text.</summary>
		internal Func<string> _Text { get; } = text;

		/// <summary>Gets the entry of the plug-in that has defined the menu, NULL for rqoon.</summary>
		internal PlugInEntry? _Owner { get; } = owner;

		/// <summary>Gets the submenus (<see cref="_Node"/>) and commands (<see cref="PlugInMenuCommand"/>).</summary>
		internal List<object> _Children { get; } = [];

		/// <summary>Gets if the menu or one of its submenus has commands.</summary>
		internal bool _HasContent
		{
			get { return _Children.Any(m => (m is PlugInMenuCommand) || ((m is _Node n) && n._HasContent)); }
		}
	}
}
