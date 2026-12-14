namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This control shows the catalog of a database connection: databases, schemas, tables, columns and so on.</summary>
/// <remarks><para>The tree shows the catalog of <see cref="Provider"/> while the provider is open. Children are loaded when a node is
///          expanded, on the catalog connection and without blocking the user interface; meanwhile the node shows a loading text,
///          after a failure the error. A failed node is loaded again when it is expanded the next time or refreshed (F5).</para>
///          <para>When the provider is closed, the tree is emptied; when it is opened again, the expanded nodes and the selection
///          are restored. Refreshing keeps them as well.</para>
///          <para>Double-click or Enter on an item that has data (<see cref="ICatalogItem.Query"/>) or no children raises
///          <see cref="ItemActivated"/>; other nodes expand as usual. Items can be dragged as their qualified name, for example
///          into a SQL editor.</para>
///          <para>The commands (<see cref="CatalogTreeCommand"/>) are available through <see cref="CanExecute"/> and
///          <see cref="ExecuteAsync"/>; the actions of the items (<see cref="ICatalogItem.Actions"/>) through
///          <see cref="ExecuteActionAsync"/>. The default context menu (<see cref="UseDefaultContextMenu"/>) shows both, the
///          application adds entries in <see cref="MenuOpening"/>.</para></remarks>
/// <example><code>
/// explorer.Provider = provider;
/// explorer.ItemActivated += (s, e) => _ShowData(e.Item);
/// </code></example>
[SupportedOSPlatform("windows")]
[ToolboxBitmap(typeof(CatalogTreeView), "Resources.CatalogTreeView.bmp")]
public class CatalogTreeView: TreeView
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Data format of dragged catalog items; the data is the <see cref="ICatalogItem"/>.</summary>
	/// <remarks>Dragged items also provide their qualified name as text.</remarks>
	public const string DRAG_FORMAT = "Robbiblubber.Data.Databases.ICatalogItem";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Window message: context menu.</summary>
	private const int _WM_CONTEXTMENU = 0x007B;

	/// <summary>Window message: left mouse button double-click.</summary>
	private const int _WM_LBUTTONDBLCLK = 0x0203;

	/// <summary>Separator of the segments of a node path.</summary>
	private const char _PATH_SEPARATOR = '\u001E';

	/// <summary>Separator of kind and name in a path segment.</summary>
	private const char _SEGMENT_SEPARATOR = '\u001F';



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if none is set.</summary>
	private IDbProvider? _Provider = null;

	/// <summary>Catalog shown, NULL if none is shown.</summary>
	private ICatalog? _Catalog = null;

	/// <summary>Images.</summary>
	private readonly CatalogImageList _Images;

	/// <summary>Default context menu.</summary>
	private readonly ContextMenuStrip _Menu = new();

	/// <summary>Fixed items of the default context menu.</summary>
	private readonly HashSet<ToolStripItem> _MenuFixed = [];

	/// <summary>Cancellation source of the current catalog; it is cancelled when the catalog is replaced.</summary>
	private CancellationTokenSource _Cancel = new();

	/// <summary>Version of the shown catalog; loads of an older version are discarded.</summary>
	private int _Generation = 0;

	/// <summary>Paths of nodes that are expanded when they appear.</summary>
	private readonly HashSet<string> _Restore = new(StringComparer.Ordinal);

	/// <summary>Path of the node that is selected when it appears, NULL if none.</summary>
	private string? _RestoreSelection = null;

	/// <summary>Determines if the default context menu is used.</summary>
	private bool _UseDefaultContextMenu = true;

	/// <summary>Shortcut keys of the refresh command.</summary>
	private Keys _RefreshShortcutKeys = Keys.F5;

	/// <summary>Determines if system objects are shown.</summary>
	private bool _ShowSystemObjects = true;

	/// <summary>Determines if the data types of columns are shown.</summary>
	private bool _ShowDataTypes = true;

	/// <summary>Determines if expanding and collapsing is suppressed, during a double-click that activates an item.</summary>
	private bool _SuppressToggle = false;

	/// <summary>Node that is being renamed in place, NULL if none.</summary>
	private _CatalogNode? _RenameNode = null;

	/// <summary>Bold font of current items (<see cref="CatalogItemFlag.CURRENT"/>), NULL until it is needed.</summary>
	private Font? _CurrentFont = null;

	/// <summary>Name of the current database, NULL if the flags of the items decide.</summary>
	private string? _CurrentDatabase = null;

	/// <summary>Name of the current schema, NULL if the flags of the items decide.</summary>
	private string? _CurrentSchema = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public CatalogTreeView(): base()
	{
		_Images = new(this);
		base.ImageList = _Images.ImageList;

		HideSelection = false;
		ShowNodeToolTips = true;
		LabelEdit = true;

		_BuildMenu();
		Locale.LocaleChanged += _Locale_LocaleChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected catalog node, NULL if none is selected.</summary>
	private _CatalogNode? _Selected
	{
		get { return (SelectedNode as _CatalogNode); }
	}


	/// <summary>Gets the window that owns message boxes.</summary>
	private IWin32Window? _Owner
	{
		get { return ((IWin32Window?) FindForm() ?? this); }
	}


	/// <summary>Gets the bold font of current items (<see cref="CatalogItemFlag.CURRENT"/>).</summary>
	private Font _BoldFont
	{
		get { return (_CurrentFont ??= new Font(Font, (Font.Style | FontStyle.Bold))); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path segment of an item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the segment; folders are identified by their locale symbol, so the segment does not depend on the
	///          locale.</returns>
	private static string _GetSegment(ICatalogItem item)
	{
		string name = (((item.Kind == CatalogKind.Folder) && (item is ILocaleSymbolBearing l)) ? l.LocaleSymbol : item.Name);
		return item.Kind.Key + _SEGMENT_SEPARATOR + name;
	}


	/// <summary>Gets the path of an item, which identifies its node independent of the item instance.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the path.</returns>
	private static string _GetPath(ICatalogItem item)
	{
		string rval = _GetSegment(item);
		for(ICatalogItem? i = item.Parent; i is not null; i = i.Parent) { rval = _GetSegment(i) + _PATH_SEPARATOR + rval; }

		return rval;
	}


	/// <summary>Gets if an item can be activated.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE for items that are not folders, otherwise returns FALSE.</returns>
	private static bool _CanActivate(ICatalogItem? item)
	{
		return ((item is not null) && (item.Kind != CatalogKind.Folder));
	}


	/// <summary>Gets if an item is a folder that contains columns.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE for folders with the content kind <see cref="CatalogKind.Column"/>, otherwise returns FALSE.</returns>
	private static bool _IsColumnFolder(ICatalogItem? item)
	{
		return ((item is CatalogFolder folder) && (folder.ContentKind == CatalogKind.Column));
	}


	/// <summary>Gets if a double-click on an item activates it instead of expanding it.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE for items with data or without children, otherwise returns FALSE.</returns>
	private static bool _ActivatesOnDoubleClick(ICatalogItem item)
	{
		return (_CanActivate(item) && ((item.Query is not null) || (!item.HasChildren)));
	}


	/// <summary>Gets if a node has loaded its children and has none.</summary>
	/// <param name="node">Node.</param>
	/// <returns>Returns TRUE if the node is known to be empty, otherwise returns FALSE.</returns>
	private static bool _IsEmpty(TreeNode? node)
	{
		return ((node is _CatalogNode n) && (n.State == _CatalogNodeState.LOADED) && (!n.Nodes.OfType<_CatalogNode>().Any()));
	}


	/// <summary>Gets if a node is a descendant of another node.</summary>
	/// <param name="node">Node.</param>
	/// <param name="ancestor">Ancestor.</param>
	/// <returns>Returns TRUE if the node is below the ancestor, otherwise returns FALSE.</returns>
	private static bool _IsDescendant(TreeNode? node, TreeNode ancestor)
	{
		for(TreeNode? i = node?.Parent; i is not null; i = i.Parent)
		{
			if(i == ancestor) { return true; }
		}
		return false;
	}


	/// <summary>Gets the tool tip of an item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="current">Determines if the item is shown as the current database or schema.</param>
	/// <returns>Returns the tool tip.</returns>
	private static string _GetToolTip(ICatalogItem item, bool current)
	{
		if(item.Kind == CatalogKind.Folder) { return string.Empty; }

		string rval = item.Kind.Text + " " + ((item.QualifiedName.Length == 0) ? item.Name : item.QualifiedName);
		if(current)
		{
			rval += Environment.NewLine + ((item.Kind == CatalogKind.Schema) ? "dbclient:tooltip.currentschema".LookUp("Current schema")
																			 : "dbclient:tooltip.current".LookUp("Current database"));
		}
		if(item is IColumnItem c)
		{
			if(!string.IsNullOrEmpty(c.DataType)) { rval += Environment.NewLine + c.DataType; }
			if(item.Flags.HasFlag(CatalogItemFlag.NOT_NULL)) { rval += " NOT NULL"; }
			if(c.Default is not null) { rval += " DEFAULT " + c.Default; }
			if(c.ReferencedTable is not null)
			{
				rval += Environment.NewLine + "\u2192 " + c.ReferencedTable + ((c.ReferencedColumn is null) ? string.Empty : ("." + c.ReferencedColumn));
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the fixed part of the default context menu.</summary>
	private void _BuildMenu()
	{
		_AddFixedItems(_Menu.Items);
		_MenuFixed.UnionWith(_Menu.Items.Cast<ToolStripItem>());
		_Menu.Opening += _Menu_Opening;
	}


	/// <summary>Adds the items of the tree commands of the default context menu: Open, Refresh, Copy Name and Copy Qualified Name.</summary>
	/// <param name="items">Items.</param>
	private void _AddFixedItems(ToolStripItemCollection items)
	{
		CatalogTreeCommand[][] groups =
		[
			[CatalogTreeCommand.OPEN],
			[CatalogTreeCommand.REFRESH],
			[CatalogTreeCommand.COPY_NAME, CatalogTreeCommand.COPY_QUALIFIED_NAME]
		];

		foreach(CatalogTreeCommand[] i in groups)
		{
			if(items.Count > 0) { items.Add(new ToolStripSeparator()); }
			foreach(CatalogTreeCommand j in i)
			{
				ToolStripMenuItem item = new() { Tag = j };
				if(j == CatalogTreeCommand.OPEN) { item.Font = new(item.Font, FontStyle.Bold); }
				item.Click += _MenuItem_Click;
				items.Add(item);
			}
		}
	}


	/// <summary>Completes the items of the default context menu for the selected item: the texts and states of the tree commands,
	///          the object items (<see cref="CreateObjectMenuItems"/>) and the items added by <see cref="MenuOpening"/>.</summary>
	/// <param name="items">Items; the tree commands are already there.</param>
	/// <param name="placeholders">Determines if the placeholders of the object items are created (<see cref="CreateObjectMenuItems"/>).</param>
	/// <returns>Returns TRUE if an item is available, otherwise returns FALSE.</returns>
	private bool _FillMenu(ToolStripItemCollection items, bool placeholders)
	{
		foreach(ToolStripItem i in items)
		{
			if(i.Tag is not CatalogTreeCommand c) { continue; }

			i.Text = c switch
			{
				CatalogTreeCommand.OPEN => ((SelectedNode?.IsExpanded == true) ? "dbclient:command.collapse".LookUp("Close")
																		  : "dbclient:command.open".LookUp("Open")),
				CatalogTreeCommand.REFRESH => "dbclient:command.refresh".LookUp("Refresh"),
				CatalogTreeCommand.COPY_NAME => "dbclient:command.copyname".LookUp("Copy Name"),
				CatalogTreeCommand.COPY_QUALIFIED_NAME => "dbclient:command.copyqualifiedname".LookUp("Copy Qualified Name"),
				_ => c.ToString()
			};
			if(i is ToolStripMenuItem m)
			{
				m.ShortcutKeyDisplayString = c switch
				{
					CatalogTreeCommand.OPEN => "Enter",
					CatalogTreeCommand.REFRESH => ((_RefreshShortcutKeys == Keys.None) ? null : new KeysConverter().ConvertToString(_RefreshShortcutKeys)),
					CatalogTreeCommand.COPY_NAME => "Ctrl+C",
					CatalogTreeCommand.COPY_QUALIFIED_NAME => "Ctrl+Shift+C",
					_ => null
				};
			}
			i.Enabled = CanExecute(c);
			i.Available = c switch
			{
				CatalogTreeCommand.REFRESH => true,
				CatalogTreeCommand.OPEN => ((SelectedItem?.Kind == CatalogKind.Folder) && (!_IsEmpty(SelectedNode))),
				_ => (SelectedItem is not null)
			};
		}

		ICatalogItem? item = SelectedItem;
		if((item is not null) || placeholders)
		{
			ToolStripItem[] objects = CreateObjectMenuItems(item, placeholders);
			if(objects.Length > 0) { items.Add(new ToolStripSeparator()); }
			items.AddRange(objects);
		}

		ToolStripItem? last = ((items.Count > 0) ? items[^1] : null);
		OnMenuOpening(new(item, items));
		int appended = ((last is null) ? 0 : (items.IndexOf(last) + 1));
		if((appended > 0) && (appended < items.Count) && (items[appended] is not ToolStripSeparator))
		{
			items.Insert(appended, new ToolStripSeparator());
		}

		ToolStripItem[] all = items.Cast<ToolStripItem>().ToArray();
		for(int i = 0; i < all.Length; i++)
		{
			if(all[i] is not ToolStripSeparator s) { continue; }

			s.Available = (all.Take(i).Any(m => (m is not ToolStripSeparator) && m.Available) &&
						   all.Skip(i + 1).TakeWhile(m => m is not ToolStripSeparator).Any(m => m.Available));
		}
		return all.Any(m => (m is not ToolStripSeparator) && m.Available);
	}


	/// <summary>Gets if an item is shown.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE if the item is shown, FALSE if it is a hidden system object.</returns>
	private bool _IsVisible(ICatalogItem item)
	{
		return (_ShowSystemObjects || (!item.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets the text of an item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the display name, for columns followed by the data type if <see cref="ShowDataTypes"/> is set.</returns>
	private string _GetText(ICatalogItem item)
	{
		if(_ShowDataTypes && (item is IColumnItem c) && (!string.IsNullOrEmpty(c.DataType))) { return item.DisplayName + " (" + c.DataType + ")"; }
		return item.DisplayName;
	}


	/// <summary>Creates a placeholder node.</summary>
	/// <returns>Returns the node.</returns>
	private TreeNode _CreatePlaceholder()
	{
		TreeNode rval = new(string.Empty);
		rval.ImageKey = rval.SelectedImageKey = _Images.GetImageKey(CatalogImages.NO_ICON);

		return rval;
	}


	/// <summary>Creates the node of an item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the node.</returns>
	private _CatalogNode _CreateNode(ICatalogItem item)
	{
		_CatalogNode rval = new(item);

		_UpdateNode(rval);
		if(item.HasChildren) { rval.Nodes.Add(_CreatePlaceholder()); }

		return rval;
	}


	/// <summary>Determines if an item is shown as the current database or schema.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE if the item is shown as the current database or schema, otherwise FALSE.</returns>
	/// <remarks><para>Without <see cref="CurrentDatabase"/>, the flag <see cref="CatalogItemFlag.CURRENT"/> decides for databases.
	///          Otherwise databases that can be current (<see cref="CatalogKind.Database"/> with
	///          <see cref="CatalogItemFlag.CURRENT"/> or <see cref="CatalogItemFlag.ON_DEMAND"/>) are current if their name is
	///          <see cref="CurrentDatabase"/>, ignoring case.</para>
	///          <para>Without <see cref="CurrentSchema"/>, the flag decides for schemas. Otherwise schemas
	///          (<see cref="CatalogKind.Schema"/>) are current if their name is <see cref="CurrentSchema"/>; the case is compared,
	///          because the databases that know a current schema compare schema names that way.</para></remarks>
	private bool _IsCurrent(ICatalogItem item)
	{
		CatalogItemFlag flags = item.Flags;
		if(item.Kind == CatalogKind.Schema)
		{
			return ((_CurrentSchema is null) ? flags.HasFlag(CatalogItemFlag.CURRENT) : string.Equals(item.Name, _CurrentSchema, StringComparison.Ordinal));
		}
		if((_CurrentDatabase is null) || (item.Kind != CatalogKind.Database) ||
		   (!(flags.HasFlag(CatalogItemFlag.CURRENT) || flags.HasFlag(CatalogItemFlag.ON_DEMAND))))
		{
			return flags.HasFlag(CatalogItemFlag.CURRENT);
		}
		return string.Equals(item.Name, _CurrentDatabase, StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Updates text, font, tool tip and image of a node.</summary>
	/// <param name="node">Node.</param>
	/// <remarks>The current database or schema (<see cref="_IsCurrent"/>) is shown in bold and with
	///          <see cref="CatalogImages.OVERLAY_CURRENT"/>. When the font changes, the text is set again, so the tree measures
	///          the node again and the bold text is not clipped.</remarks>
	private void _UpdateNode(_CatalogNode node)
	{
		bool current = _IsCurrent(node.Item);
		CatalogItemFlag flags = (current ? (node.Item.Flags | CatalogItemFlag.CURRENT) : (node.Item.Flags & ~CatalogItemFlag.CURRENT));
		string text = _GetText(node.Item);
		string image = _Images.GetImageKey(node.Item, flags);
		Font? font = (current ? _BoldFont : null);
		bool refont = !ReferenceEquals(node.NodeFont, font);

		if(refont) { node.NodeFont = font; }
		if((node.Text != text) || refont) { node.Text = text; }
		node.ToolTipText = _GetToolTip(node.Item, current);
		if(node.ImageKey != image) { node.ImageKey = node.SelectedImageKey = image; }

		_UpdatePlaceholder(node);
	}


	/// <summary>Updates the placeholder of a node for its state.</summary>
	/// <param name="node">Node.</param>
	private void _UpdatePlaceholder(_CatalogNode node)
	{
		TreeNode? p = node.Placeholder;
		if(p is null) { return; }

		if(node.State == _CatalogNodeState.FAILED)
		{
			p.Text = "dbclient:text.loadfailed".LookUp("Error: $message", ("message", node.Error?.Message));
			p.ToolTipText = (node.Error?.Message ?? string.Empty);
			p.ImageKey = p.SelectedImageKey = _Images.GetImageKey(CatalogImages.NO_ICON, CatalogImages.OVERLAY_INVALID);
		}
		else
		{
			p.Text = ((node.State == _CatalogNodeState.LOADING) ? "dbclient:text.loading".LookUp("Loading…") : string.Empty);
			p.ToolTipText = string.Empty;
			p.ImageKey = p.SelectedImageKey = _Images.GetImageKey(CatalogImages.NO_ICON);
		}
	}


	/// <summary>Updates all nodes, for example after the locale or an option has changed.</summary>
	/// <param name="nodes">Nodes.</param>
	private void _UpdateAll(TreeNodeCollection nodes)
	{
		foreach(TreeNode i in nodes)
		{
			if(i is not _CatalogNode n) { continue; }

			_UpdateNode(n);
			_UpdateAll(n.Nodes);
		}
	}


	/// <summary>Synchronizes nodes with items; nodes of items that are still present are kept with their children.</summary>
	/// <remarks>New nodes are inserted before old nodes are removed, so an expanded parent never becomes empty and stays
	///          expanded.</remarks>
	/// <param name="nodes">Nodes.</param>
	/// <param name="items">Items.</param>
	private void _Sync(TreeNodeCollection nodes, IEnumerable<ICatalogItem> items)
	{
		ICatalogItem[] visible = items.Where(_IsVisible).ToArray();
		Dictionary<ICatalogItem, _CatalogNode> existing = new(ReferenceEqualityComparer.Instance);

		foreach(TreeNode i in nodes)
		{
			if(i is _CatalogNode n) { existing.TryAdd(n.Item, n); }
		}

		for(int i = 0; i < visible.Length; i++)
		{
			if(existing.Remove(visible[i], out _CatalogNode? n))
			{
				_UpdateNode(n);
				if((i < nodes.Count) && (nodes[i] == n)) { continue; }
				n.Remove();
			}
			else { n = _CreateNode(visible[i]); }

			nodes.Insert(i, n);
		}
		while(nodes.Count > visible.Length) { nodes.RemoveAt(nodes.Count - 1); }
	}


	/// <summary>Replaces the children of a node by a placeholder; the placeholder is added first, so an expanded node stays
	///          expanded.</summary>
	/// <param name="node">Node.</param>
	private void _ResetChildren(_CatalogNode node)
	{
		if(node.Placeholder is null) { node.Nodes.Insert(0, _CreatePlaceholder()); }
		while(node.Nodes.Count > 1) { node.Nodes.RemoveAt(node.Nodes.Count - 1); }
	}


	/// <summary>Synchronizes the loaded nodes again with the cached children, for example after the system objects have been shown
	///          or hidden.</summary>
	/// <param name="nodes">Nodes.</param>
	private void _Resync(TreeNodeCollection nodes)
	{
		foreach(TreeNode i in nodes.Cast<TreeNode>().ToArray())
		{
			if((i is not _CatalogNode n) || (n.State != _CatalogNodeState.LOADED)) { continue; }

			if(n.Item.ChildrenLoaded)
			{
				ValueTask<IReadOnlyList<ICatalogItem>> children = n.Item.GetChildrenAsync();
				if(children.IsCompletedSuccessfully)
				{
					_Sync(n.Nodes, children.Result);
					_Resync(n.Nodes);
					continue;
				}
			}
			_ReloadAsync(n).Forget();
		}
	}


	/// <summary>Remembers the expanded nodes and the selected node, so they are restored when they appear again.</summary>
	/// <param name="nodes">Nodes.</param>
	private void _SaveState(TreeNodeCollection nodes)
	{
		foreach(TreeNode i in nodes)
		{
			if(i is not _CatalogNode n) { continue; }

			if(n.IsExpanded) { _Restore.Add(_GetPath(n.Item)); }
			if(n == SelectedNode) { _RestoreSelection = _GetPath(n.Item); }
			_SaveState(n.Nodes);
		}
	}


	/// <summary>Expands and selects nodes that have been remembered.</summary>
	/// <param name="nodes">Nodes that have appeared.</param>
	private void _RestoreState(TreeNodeCollection nodes)
	{
		if((_Restore.Count == 0) && (_RestoreSelection is null)) { return; }

		foreach(TreeNode i in nodes.Cast<TreeNode>().ToArray())
		{
			if((i is not _CatalogNode n) || (n.TreeView != this)) { continue; }

			string path = _GetPath(n.Item);
			if(path == _RestoreSelection)
			{
				_RestoreSelection = null;
				SelectedNode = n;
			}
			if(_Restore.Remove(path) && n.Item.HasChildren && (!n.IsExpanded)) { n.Expand(); }
		}
	}


	/// <summary>Shows the catalog of the provider again; running loads are discarded.</summary>
	/// <remarks>Remembered nodes (<see cref="_SaveState"/>) are restored. A provider without catalog shows nothing.</remarks>
	private void _Reset()
	{
		_Generation++;
		_Cancel.Cancel();
		_Cancel.Dispose();
		_Cancel = new();

		_Catalog = null;
		BeginUpdate();
		try
		{
			Nodes.Clear();
			if(_Provider?.State == DbProviderState.OPEN)
			{
				_Catalog = _Provider.Catalog;
				_Sync(Nodes, _Catalog.Items);
			}
		}
		catch(Exception ex)
		{
			_ResetError = ex;
			_Catalog = null;
			Nodes.Clear();
		}
		finally { EndUpdate(); }

		_RestoreState(Nodes);
	}


	/// <summary>Continues on the thread of the control.</summary>
	/// <returns>Returns an awaiter that continues on the thread of the control; it continues at once if the caller runs there
	///          already or the control has no handle.</returns>
	/// <remarks>Catalog items and actions may complete their tasks on other threads; nodes must only be changed on the thread of
	///          the control.</remarks>
	private _ControlThreadAwaiter _Resume()
	{
		return new(this);
	}


	/// <summary>Starts loading the children of a node, or returns the running load.</summary>
	/// <param name="node">Node.</param>
	/// <returns>Returns a task that completes when the children have been loaded or the load has failed.</returns>
	private Task _LoadAsync(_CatalogNode node)
	{
		if((node.State == _CatalogNodeState.LOADING) && (node.Load is not null)) { return node.Load; }
		if(node.State == _CatalogNodeState.LOADED) { return Task.CompletedTask; }

		node.Load = _LoadChildrenAsync(node);
		return node.Load;
	}


	/// <summary>Loads the children of a node.</summary>
	/// <param name="node">Node.</param>
	/// <returns>Returns a task that completes when the children have been loaded or the load has failed.</returns>
	private async Task _LoadChildrenAsync(_CatalogNode node)
	{
		int version = ++node.Version;
		int generation = _Generation;
		CancellationToken token = _Cancel.Token;

		node.State = _CatalogNodeState.LOADING;
		node.Error = null;
		_ResetChildren(node);
		_UpdatePlaceholder(node);

		IReadOnlyList<ICatalogItem> children = [];
		Exception? error = null;
		try
		{
			children = await node.Item.GetChildrenAsync(token);
		}
		catch(Exception ex) { error = ex; }
		await _Resume();

		if((generation != _Generation) || (version != node.Version) || (node.TreeView != this) || IsDisposed) { return; }

		if(error is not null)
		{
			node.State = _CatalogNodeState.FAILED;
			node.Error = error;
			_UpdatePlaceholder(node);
			OnChildrenLoaded(new(node.Item, 0, error));
			return;
		}

		BeginUpdate();
		try
		{
			_Sync(node.Nodes, children);
		}
		finally { EndUpdate(); }
		node.State = _CatalogNodeState.LOADED;

		_RestoreState(node.Nodes);
		OnChildrenLoaded(new(node.Item, node.Nodes.Count, null));
	}


	/// <summary>Loads the children of a node again; expanded child nodes and the selection are restored.</summary>
	/// <param name="node">Node.</param>
	/// <returns>Returns a task that completes when the children have been loaded or the load has failed.</returns>
	private Task _ReloadAsync(_CatalogNode node)
	{
		bool expanded = node.IsExpanded;

		_SaveState(node.Nodes);
		if(_IsDescendant(SelectedNode, node)) { SelectedNode = node; }

		node.Version++;
		node.State = _CatalogNodeState.NONE;
		node.Error = null;
		node.Load = null;
		if(node.Item.HasChildren)
		{
			_ResetChildren(node);
		}
		else { node.Nodes.Clear(); }
		_UpdateNode(node);

		if((!node.Item.HasChildren) || (!expanded)) { return Task.CompletedTask; }

		Task rval = _LoadAsync(node);
		node.Expand();
		return rval;
	}


	/// <summary>Asks a question.</summary>
	/// <param name="text">Text.</param>
	/// <param name="warning">Determines if a warning icon is shown.</param>
	/// <returns>Returns TRUE if the user has confirmed, otherwise returns FALSE.</returns>
	private bool _Confirm(string text, bool warning)
	{
		return (ThemedMessageBox.Show(_Owner, text, "dbclient:caption.catalog".LookUp("Catalog"), MessageBoxButtons.YesNo,
									  (warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question), MessageBoxDefaultButton.Button2) == DialogResult.Yes);
	}


	/// <summary>Shows an error.</summary>
	/// <param name="text">Text.</param>
	private void _ShowError(string text)
	{
		ThemedMessageBox.Show(_Owner, text, "dbclient:caption.catalog".LookUp("Catalog"), MessageBoxButtons.OK, MessageBoxIcon.Error);
	}


	/// <summary>Gets the item that the refresh command loads again.</summary>
	/// <returns>Returns the selected item if it has children, otherwise its parent; NULL for the whole catalog.</returns>
	private ICatalogItem? _GetRefreshTarget()
	{
		_CatalogNode? n = (_Selected ?? (SelectedNode?.Parent as _CatalogNode));
		if(n is null) { return null; }

		return (n.Item.HasChildren ? n.Item : n.Item.Parent);
	}


	/// <summary>Starts renaming the selected node in place.</summary>
	/// <remarks>The node shows the plain name while it is edited, without the data type of columns.</remarks>
	private void _BeginRename()
	{
		if((_Selected is not _CatalogNode n) || (n.Item is not IRenameableItem { CanRename: true })) { return; }

		if(!Focused) { Focus(); }
		_RenameNode = n;
		n.Text = n.Item.Name;
		n.BeginEdit();
	}


	/// <summary>Loads the whole catalog again and selects an item when it appears.</summary>
	/// <param name="parent">Item that contains the item to select, NULL to keep the selection.</param>
	/// <param name="kind">Kind of the item to select.</param>
	/// <param name="name">Name of the item to select, NULL to keep the selection.</param>
	/// <remarks>Expanded nodes are restored; the parent and its ancestors are expanded.</remarks>
	private void _RefreshAndSelect(ICatalogItem? parent, CatalogKind kind, string? name)
	{
		if(_Catalog is null) { return; }

		_SaveState(Nodes);
		if((parent is not null) && (name is not null))
		{
			for(ICatalogItem? i = parent; i is not null; i = i.Parent) { _Restore.Add(_GetPath(i)); }
			_RestoreSelection = (_GetPath(parent) + _PATH_SEPARATOR + kind.Key + _SEGMENT_SEPARATOR + name);
		}
		_Catalog.Invalidate();
		_Reset();
	}


	/// <summary>Creates a menu item for an explorer command.</summary>
	/// <param name="command">Command.</param>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the menu item.</returns>
	private ToolStripMenuItem _CreateCommandItem(ICatalogCommand command, ICatalogItem item)
	{
		ToolStripMenuItem rval = new(command.Text) { Tag = command };
		if(command.Kind == CatalogCommandKind.PROPERTIES) { rval.ShortcutKeyDisplayString = "Alt+Enter"; }
		rval.Click += async (s, e) => await ExecuteCommandAsync(command, item);

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises the <see cref="ItemActivated"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnItemActivated(CatalogTreeItemEventArgs e)
	{
		ItemActivated?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="ChildrenLoaded"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnChildrenLoaded(CatalogTreeLoadedEventArgs e)
	{
		ChildrenLoaded?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="ActionExecuting"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnActionExecuting(CatalogTreeActionExecutingEventArgs e)
	{
		ActionExecuting?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="ActionStarted"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnActionStarted(CatalogTreeActionEventArgs e)
	{
		ActionStarted?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="ActionExecuted"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnActionExecuted(CatalogTreeActionExecutedEventArgs e)
	{
		ActionExecuted?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="MenuOpening"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnMenuOpening(CatalogTreeMenuEventArgs e)
	{
		MenuOpening?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="CommandExecuting"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnCommandExecuting(CatalogTreeCommandExecutingEventArgs e)
	{
		CommandExecuting?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="CommandExecuted"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnCommandExecuted(CatalogTreeCommandExecutedEventArgs e)
	{
		CommandExecuted?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="ItemRenamed"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnItemRenamed(CatalogTreeRenamedEventArgs e)
	{
		ItemRenamed?.Invoke(this, e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the error of the last reset of the tree, NULL if it has not failed; for tests.</summary>
	internal Exception? _ResetError
	{
		get; private set;
	}


	/// <summary>Gets the default context menu.</summary>
	internal ContextMenuStrip _DefaultMenu
	{
		get { return _Menu; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the load state of the node of an item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the state, NULL if the item is not shown.</returns>
	internal _CatalogNodeState? _GetState(ICatalogItem item)
	{
		return (FindNode(item) as _CatalogNode)?.State;
	}


	/// <summary>Opens the default context menu for the selection without showing it, as the menu does before it is shown.</summary>
	internal void _PrepareMenu()
	{
		_Menu_Opening(_Menu, new CancelEventArgs());
	}


	/// <summary>Gets the items of the shown catalog in the order of the tree, as if all nodes were expanded; children that have not
	///          been loaded are loaded. Hidden system objects and references (<see cref="IReferenceItem"/>) are left out.</summary>
	/// <param name="progress">Action called from time to time with the number of items so far, NULL if none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items. Items whose children cannot be loaded are returned without children.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the search has been cancelled or another catalog is shown.</exception>
	internal async Task<IReadOnlyList<ICatalogItem>> _GetSearchItemsAsync(Action<int>? progress, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		List<ICatalogItem> rval = [];
		if(_Catalog is not ICatalog catalog) { return rval; }

		async Task add(IReadOnlyList<ICatalogItem> items)
		{
			foreach(ICatalogItem i in items)
			{
				if((!_IsVisible(i)) || (i is IReferenceItem) || ((i is CatalogFolder folder) && (folder.ContentKind == CatalogKind.Reference))) continue;

				rval.Add(i);
				if((progress is not null) && ((rval.Count % 50) == 0)) { progress(rval.Count); }
				if(!i.HasChildren) continue;

				IReadOnlyList<ICatalogItem>? children = null;
				try
				{
					children = await i.GetChildrenAsync(cancellationToken);
				}
				catch(OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
				catch(Exception) {}
				await _Resume();

				cancellationToken.ThrowIfCancellationRequested();
				if((_Catalog != catalog) || IsDisposed) { throw new OperationCanceledException(); }
				if(children is not null) { await add(children); }
			}
		}

		await add(catalog.Items);
		return rval;
	}


	/// <summary>Creates the search target of the tree: a unit for every item, with the text its node shows. A match selects the
	///          node of the item; the nodes on its path are loaded and expanded.</summary>
	/// <param name="items">Items, as returned by <see cref="_GetSearchItemsAsync"/>.</param>
	/// <param name="selecting">List that receives the task that selects a match.</param>
	/// <returns>Returns the target.</returns>
	internal _SearchTarget _CreateSearchTarget(IReadOnlyList<ICatalogItem> items, List<Task> selecting)
	{
		string[] texts = items.Select(_GetText).ToArray();
		Dictionary<ICatalogItem, int> index = new(ReferenceEqualityComparer.Instance);
		for(int i = 0; i < items.Count; i++) { index.TryAdd(items[i], i); }

		return new _SearchTarget(_SearchTargets.EXPLORER, this, items.Count, unit => texts[unit], () =>
		{
			if((SelectedNode is not _CatalogNode n) || (!index.TryGetValue(n.Item, out int unit))) { return null; }
			return (unit, 0, texts[unit].Length);
		},
		(unit, start, length) => selecting.Add(SelectItemAsync(items[unit])));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when an item is activated by double-click, Enter or <see cref="CatalogTreeCommand.OPEN"/>.</summary>
	/// <remarks>Folders and items with children but without data (<see cref="ICatalogItem.Query"/>), like databases and schemas,
	///          are expanded or collapsed instead.</remarks>
	public event EventHandler<CatalogTreeItemEventArgs>? ItemActivated;


	/// <summary>Occurs when the children of a node have been loaded or loading them has failed.</summary>
	public event EventHandler<CatalogTreeLoadedEventArgs>? ChildrenLoaded;


	/// <summary>Occurs before an action is executed; the action can be cancelled and the confirmation changed.</summary>
	public event EventHandler<CatalogTreeActionExecutingEventArgs>? ActionExecuting;


	/// <summary>Occurs when an action starts, after it has been confirmed.</summary>
	public event EventHandler<CatalogTreeActionEventArgs>? ActionStarted;


	/// <summary>Occurs after an action has been executed or has failed.</summary>
	public event EventHandler<CatalogTreeActionExecutedEventArgs>? ActionExecuted;


	/// <summary>Occurs when the default context menu opens; handlers add their own entries.</summary>
	public event EventHandler<CatalogTreeMenuEventArgs>? MenuOpening;


	/// <summary>Occurs before an explorer command is executed; handlers add services to the context or cancel the command.</summary>
	public event EventHandler<CatalogTreeCommandExecutingEventArgs>? CommandExecuting;


	/// <summary>Occurs after an explorer command has been executed or has failed.</summary>
	public event EventHandler<CatalogTreeCommandExecutedEventArgs>? CommandExecuted;


	/// <summary>Occurs after an item has been renamed or renaming has failed.</summary>
	public event EventHandler<CatalogTreeRenamedEventArgs>? ItemRenamed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the provider whose catalog is shown, NULL for none.</summary>
	/// <remarks>The catalog is shown while the provider is open.</remarks>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public IDbProvider? Provider
	{
		get { return _Provider; }
		set
		{
			if(value == _Provider) { return; }

			if(_Provider is not null) { _Provider.StateChanged -= _Provider_StateChanged; }
			_Provider = value;
			if(_Provider is not null) { _Provider.StateChanged += _Provider_StateChanged; }

			_Restore.Clear();
			_RestoreSelection = null;
			_Reset();
		}
	}


	/// <summary>Gets the catalog shown, NULL if none is shown.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ICatalog? Catalog
	{
		get { return _Catalog; }
	}


	/// <summary>Gets or sets if the default context menu is used.</summary>
	/// <remarks>The default context menu is shown only if no <see cref="Control.ContextMenuStrip"/> is set.</remarks>
	[Category("Behavior")]
	[Description("Determines if the default context menu with the catalog commands and actions is used.")]
	[DefaultValue(true)]
	public bool UseDefaultContextMenu
	{
		get { return _UseDefaultContextMenu; }
		set { _UseDefaultContextMenu = value; }
	}


	/// <summary>Gets or sets the shortcut keys of the refresh command, <see cref="Keys.None"/> for none.</summary>
	/// <remarks>The keys refresh the catalog while the tree view has the focus and are shown in the default context menu.</remarks>
	[Category("Behavior")]
	[Description("Determines the shortcut keys of the refresh command.")]
	[DefaultValue(Keys.F5)]
	public Keys RefreshShortcutKeys
	{
		get { return _RefreshShortcutKeys; }
		set { _RefreshShortcutKeys = value; }
	}


	/// <summary>Gets or sets if system objects (<see cref="CatalogItemFlag.SYSTEM"/>) are shown.</summary>
	[Category("Behavior")]
	[Description("Determines if system objects are shown.")]
	[DefaultValue(true)]
	public bool ShowSystemObjects
	{
		get { return _ShowSystemObjects; }
		set
		{
			if(value == _ShowSystemObjects) { return; }
			_ShowSystemObjects = value;

			if(_Catalog is null) { return; }
			BeginUpdate();
			try
			{
				_Sync(Nodes, _Catalog.Items);
				_Resync(Nodes);
			}
			finally { EndUpdate(); }
		}
	}


	/// <summary>Gets or sets the name of the current database, for example the database of the active tab after <c>USE</c>; NULL if
	///          the flag <see cref="CatalogItemFlag.CURRENT"/> of the items decides.</summary>
	/// <remarks>The current database is shown in bold and with <see cref="CatalogImages.OVERLAY_CURRENT"/>. Only databases that
	///          can be current are marked: <see cref="CatalogKind.Database"/> items with <see cref="CatalogItemFlag.CURRENT"/> or
	///          <see cref="CatalogItemFlag.ON_DEMAND"/>; the name is compared ignoring case. An empty name is treated as
	///          NULL.</remarks>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string? CurrentDatabase
	{
		get { return _CurrentDatabase; }
		set
		{
			if(string.IsNullOrEmpty(value)) { value = null; }
			if(value == _CurrentDatabase) { return; }
			_CurrentDatabase = value;

			BeginUpdate();
			try
			{
				_UpdateAll(Nodes);
			}
			finally { EndUpdate(); }
		}
	}


	/// <summary>Gets or sets the name of the current schema, for example the schema of the active tab after
	///          <c>SET search_path</c>; NULL if the flag <see cref="CatalogItemFlag.CURRENT"/> of the items decides.</summary>
	/// <remarks>The current schema is shown in bold and with <see cref="CatalogImages.OVERLAY_CURRENT"/>. Only
	///          <see cref="CatalogKind.Schema"/> items are marked; the name is compared with its case. An empty name is treated as
	///          NULL.</remarks>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string? CurrentSchema
	{
		get { return _CurrentSchema; }
		set
		{
			if(string.IsNullOrEmpty(value)) { value = null; }
			if(value == _CurrentSchema) { return; }
			_CurrentSchema = value;

			BeginUpdate();
			try
			{
				_UpdateAll(Nodes);
			}
			finally { EndUpdate(); }
		}
	}


	/// <summary>Gets or sets if the data types of columns are shown after their names.</summary>
	[Category("Appearance")]
	[Description("Determines if the data types of columns are shown after their names.")]
	[DefaultValue(true)]
	public bool ShowDataTypes
	{
		get { return _ShowDataTypes; }
		set
		{
			if(value == _ShowDataTypes) { return; }
			_ShowDataTypes = value;

			BeginUpdate();
			try
			{
				_UpdateAll(Nodes);
			}
			finally { EndUpdate(); }
		}
	}


	/// <summary>Gets the image list; it is provided by <see cref="Images"/>.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public new ImageList? ImageList
	{
		get { return base.ImageList; }
	}


	/// <summary>Gets the images of the control.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public CatalogImageList Images
	{
		get { return _Images; }
	}


	/// <summary>Gets the selected catalog item, NULL if nothing or a loading or error line is selected.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ICatalogItem? SelectedItem
	{
		get { return _Selected?.Item; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a command can be executed for the current selection.</summary>
	/// <param name="command">Command.</param>
	/// <returns>Returns TRUE if the command can be executed, otherwise returns FALSE.</returns>
	public bool CanExecute(CatalogTreeCommand command)
	{
		ICatalogItem? item = SelectedItem;

		return command switch
		{
			CatalogTreeCommand.OPEN => ((item is not null) && (_ActivatesOnDoubleClick(item) || item.HasChildren)),
			CatalogTreeCommand.REFRESH => (_Catalog is not null),
			CatalogTreeCommand.COPY_NAME or CatalogTreeCommand.COPY_QUALIFIED_NAME => (_CanActivate(item) || _IsColumnFolder(item)),
			CatalogTreeCommand.RENAME => ((item is IRenameableItem { CanRename: true }) && (_RenameNode is null)),
			_ => false
		};
	}


	/// <summary>Executes a command for the current selection.</summary>
	/// <param name="command">Command.</param>
	/// <returns>Returns a task that completes when the command has been executed; for <see cref="CatalogTreeCommand.REFRESH"/>
	///          when the children have been loaded again.</returns>
	/// <remarks>Commands that cannot be executed (<see cref="CanExecute"/>) are ignored.</remarks>
	public async Task ExecuteAsync(CatalogTreeCommand command)
	{
		if(!CanExecute(command)) { return; }

		ICatalogItem? item = SelectedItem;
		switch(command)
		{
			case CatalogTreeCommand.OPEN:
				if(_ActivatesOnDoubleClick(item!)) { OnItemActivated(new(item!)); }
				else if(SelectedNode is TreeNode n)
				{
					if(n.IsExpanded) { n.Collapse(); } else { n.Expand(); }
				}
				break;
			case CatalogTreeCommand.REFRESH: await RefreshItemAsync(_GetRefreshTarget()); break;
			case CatalogTreeCommand.COPY_NAME:
			case CatalogTreeCommand.COPY_QUALIFIED_NAME:
				string? text = null;
				try
				{
					text = await GetCopyTextAsync(item!, (command == CatalogTreeCommand.COPY_QUALIFIED_NAME));
				}
				catch(Exception ex) { ErrorLog.Write(ex, "explorer: copy name"); }
				if((!string.IsNullOrEmpty(text)) && (!IsDisposed)) { Clipboard.SetText(text); }
				break;
			case CatalogTreeCommand.RENAME: _BeginRename(); break;
		}
	}


	/// <summary>Gets the text that Copy Name and Copy Qualified Name copy for an item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="qualified">Determines if the qualified name is copied.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name or qualified name of the item; for a folder with columns the names of the columns separated by
	///          commas (<see cref="CatalogFolder.GetColumnListAsync"/>); NULL for other folders.</returns>
	public static async Task<string?> GetCopyTextAsync(ICatalogItem item, bool qualified, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);

		if(item is CatalogFolder folder) { return await folder.GetColumnListAsync(qualified, cancellationToken); }
		if(item.Kind == CatalogKind.Folder) { return null; }
		return ((qualified && (!string.IsNullOrEmpty(item.QualifiedName))) ? item.QualifiedName : item.Name);
	}


	/// <summary>Executes an action of a catalog item.</summary>
	/// <param name="action">Action.</param>
	/// <param name="item">Catalog item, NULL for the selected item.</param>
	/// <returns>Returns TRUE if the action has been executed, FALSE if it has been cancelled or has failed.</returns>
	/// <remarks><para>Raises <see cref="ActionExecuting"/> and asks for confirmation if the action requires it
	///          (<see cref="CatalogActionOption.CONFIRM"/>), showing its SQL and its notice (<see cref="ICatalogAction.GetNoticeAsync"/>);
	///          a notice that cannot be read is left out. <see cref="ActionStarted"/> is raised when the action
	///          starts, <see cref="ActionExecuted"/> after it, and an error is shown; the item or its parent is loaded again according to the options of the
	///          action.</para></remarks>
	public async Task<bool> ExecuteActionAsync(ICatalogAction action, ICatalogItem? item = null)
	{
		ArgumentNullException.ThrowIfNull(action);
		item ??= SelectedItem;
		if(item is null) { return false; }

		string? sql = action.GetSql(item);
		CatalogTreeActionExecutingEventArgs e = new(item, action, sql, action.Options.HasFlag(CatalogActionOption.CONFIRM));

		OnActionExecuting(e);
		if(e.Cancel) { return false; }

		if(e.Confirm)
		{
			string? notice = null;
			try
			{
				notice = await action.GetNoticeAsync(item, _Cancel.Token);
			}
			catch(Exception ex) when (ex is not OperationCanceledException) { ErrorLog.Write(ex, "explorer: notice of " + action.GetType().FullName); }
			catch(OperationCanceledException) {}
			await _Resume();
			if(IsDisposed) { return false; }

			string name = (string.IsNullOrEmpty(item.DisplayName) ? item.Name : item.DisplayName);
			string title = action.Text.Replace("&", string.Empty);
			string text = (string.IsNullOrWhiteSpace(sql)
						   ? "dbclient:confirm.action".LookUp("$action: $name\n\nContinue?", ("action", title), ("name", name))
						   : "dbclient:confirm.actionsql".LookUp("$action: $name\n\nThe following statement will be executed:\n\n$sql\n\nContinue?",
																 ("action", title), ("name", name), ("sql", sql.Trim())));
			if(!string.IsNullOrWhiteSpace(notice))
			{
				int n = text.LastIndexOf("\n\n", StringComparison.Ordinal);
				text = ((n < 0) ? (text + "\n\n" + notice.Trim()) : (text[..n] + "\n\n" + notice.Trim() + text[n..]));
			}

			if(!_Confirm(text, action.Options.HasFlag(CatalogActionOption.DESTRUCTIVE))) { return false; }
		}

		OnActionStarted(new(item, action, sql));

		Exception? error = null;
		try
		{
			await action.ExecuteAsync(item, _Cancel.Token);
		}
		catch(Exception ex) { error = ex; }
		await _Resume();
		if(IsDisposed) { return false; }

		CatalogTreeActionExecutedEventArgs done = new(item, action, error);
		OnActionExecuted(done);

		if(error is not null)
		{
			if(done.ShowError)
			{
				_ShowError("dbclient:error.action".LookUp("\"$action\" has failed: $message", ("action", action.Text), ("message", error.Message)));
			}
			return false;
		}

		if(action.Options.HasFlag(CatalogActionOption.REFRESH_ITEM))
		{
			await RefreshItemAsync(item);
			await _Resume();
		}
		if(action.Options.HasFlag(CatalogActionOption.REFRESH_PARENT) && (!IsDisposed)) { await RefreshItemAsync(item.Parent); }
		if(action.Options.HasFlag(CatalogActionOption.REFRESH_OWNER) && (!IsDisposed) && (CatalogSqlAction.GetOwner(item) is ICatalogItem owner))
		{
			await RefreshItemAsync(owner);
		}
		try
		{
			foreach(ICatalogItem i in await action.GetRelatedItemsAsync(item, _Cancel.Token))
			{
				await _Resume();
				if(IsDisposed) { break; }
				await RefreshItemAsync(i);
			}
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { ErrorLog.Write(ex, "explorer: related items of " + action.GetType().FullName); }

		return true;
	}


	/// <summary>Gets the explorer commands that are available for a catalog item.</summary>
	/// <param name="item">Catalog item, NULL for the selected item.</param>
	/// <returns>Returns the commands (<see cref="CatalogCommands.GetCommands(ICatalogItem)"/>), empty if there is no item.</returns>
	public IReadOnlyList<ICatalogCommand> GetCommands(ICatalogItem? item = null)
	{
		item ??= SelectedItem;
		return ((item is null) ? [] : CatalogCommands.GetCommands(item));
	}


	/// <summary>Executes an explorer command for a catalog item.</summary>
	/// <param name="command">Command.</param>
	/// <param name="item">Catalog item, NULL for the selected item.</param>
	/// <returns>Returns TRUE if the command has changed the catalog, FALSE if it has not, has been cancelled or has failed.</returns>
	/// <remarks><para>Raises <see cref="CommandExecuting"/>, where the application adds its services to the context, and
	///          <see cref="CommandExecuted"/> after the command; an error is shown.</para>
	///          <para>If the catalog has changed, it is loaded again and the item of the result is selected.</para></remarks>
	public async Task<bool> ExecuteCommandAsync(ICatalogCommand command, ICatalogItem? item = null)
	{
		ArgumentNullException.ThrowIfNull(command);
		item ??= SelectedItem;
		if(item is null) { return false; }

		CatalogTreeCommandExecutingEventArgs e = new(command, new(item, _Owner, _Cancel.Token));
		OnCommandExecuting(e);
		if(e.Cancel) { return false; }

		CatalogCommandResult result = CatalogCommandResult.None;
		Exception? error = null;
		try
		{
			result = await command.ExecuteAsync(e.Context);
		}
		catch(Exception ex) { error = ex; }
		await _Resume();
		if(IsDisposed) { return false; }

		CatalogTreeCommandExecutedEventArgs done = new(item, command, result, error);
		OnCommandExecuted(done);

		if(error is not null)
		{
			if(done.ShowError)
			{
				_ShowError("dbclient:error.command".LookUp("\"$command\" has failed: $message", ("command", command.Text.Replace("&", string.Empty).TrimEnd('\u2026')),
																							("message", error.Message)));
			}
			return false;
		}

		if(result.Changed) { _RefreshAndSelect(result.SelectParent, result.SelectKind, result.SelectName); }
		return result.Changed;
	}


	/// <summary>Renames a catalog item.</summary>
	/// <param name="item">Catalog item; it must implement <see cref="IRenameableItem"/>.</param>
	/// <param name="name">New name; leading and trailing blanks are removed.</param>
	/// <returns>Returns TRUE if the item has been renamed, FALSE if the name is empty or unchanged, the item cannot be renamed or
	///          renaming has failed.</returns>
	/// <remarks>Raises <see cref="ItemRenamed"/>; an error is shown. The catalog is loaded again and the renamed item is
	///          selected.</remarks>
	public async Task<bool> RenameAsync(ICatalogItem item, string name)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(name);

		name = name.Trim();
		if((item is not IRenameableItem r) || (!r.CanRename) || (name.Length == 0) || (name == item.Name)) { return false; }

		Exception? error = null;
		UseWaitCursor = true;
		try
		{
			await r.RenameAsync(name, _Cancel.Token);
		}
		catch(Exception ex) { error = ex; }
		await _Resume();
		if(IsDisposed) { return false; }
		UseWaitCursor = false;

		CatalogTreeRenamedEventArgs e = new(item, name, error);
		OnItemRenamed(e);

		if(error is not null)
		{
			if(e.ShowError) { _ShowError("dbclient:error.renameitem".LookUp("\"$name\" could not be renamed: $message", ("name", item.Name), ("message", error.Message))); }
			return false;
		}

		_RefreshAndSelect(item.Parent, item.Kind, name);
		return true;
	}


	/// <summary>Creates the menu items of the explorer commands, the actions and "Rename" for a catalog item.</summary>
	/// <param name="item">Catalog item, NULL for the selected item.</param>
	/// <param name="placeholders">Determines if "New", "Query", "Rename" and "Properties…" are always created, disabled if they are not
	///                            available, for example for a main menu; otherwise only what is available.</param>
	/// <returns>Returns the items in menu order: "New" with the commands that create objects, "Query" with the commands that create
	///          queries, the export and import commands, the actions of the item, "Rename" and "Properties…", in groups separated by
	///          separators.</returns>
	/// <remarks>The default context menu shows these items after the fixed commands. The items execute the commands for the given
	///          item. Their <see cref="ToolStripItem.Tag"/> is the command (<see cref="ICatalogCommand"/>), the action
	///          (<see cref="ICatalogAction"/>) or <see cref="CatalogTreeCommand.RENAME"/>; for "New", "Query" and the placeholder of
	///          "Properties…" it is the <see cref="CatalogCommandKind"/>, so an application can give them images.</remarks>
	public ToolStripItem[] CreateObjectMenuItems(ICatalogItem? item = null, bool placeholders = false)
	{
		item ??= SelectedItem;

		List<ToolStripItem> rval = [];
		void Separate() { if((rval.Count > 0) && (rval[^1] is not ToolStripSeparator)) { rval.Add(new ToolStripSeparator()); } }

		IReadOnlyList<ICatalogCommand> commands = GetCommands(item);

		ICatalogCommand[] create = commands.Where(m => m.Kind == CatalogCommandKind.NEW).ToArray();
		if((create.Length > 0) || placeholders)
		{
			ToolStripMenuItem menu = new("dbclient:command.new".LookUp("New")) { Tag = CatalogCommandKind.NEW, Enabled = (create.Length > 0) };
			foreach(ICatalogCommand i in create) { menu.DropDownItems.Add(_CreateCommandItem(i, item!)); }
			rval.Add(menu);
		}

		ICatalogCommand[] query = commands.Where(m => m.Kind == CatalogCommandKind.QUERY).ToArray();
		if((query.Length > 0) || placeholders)
		{
			ToolStripMenuItem menu = new("dbclient:command.query".LookUp("Query")) { Tag = CatalogCommandKind.QUERY, Enabled = (query.Length > 0) };
			foreach(ICatalogCommand i in query) { menu.DropDownItems.Add(_CreateCommandItem(i, item!)); }
			rval.Add(menu);
		}

		Separate();
		foreach(ICatalogCommand i in commands.Where(m => m.Kind is not (CatalogCommandKind.NEW or CatalogCommandKind.PROPERTIES or CatalogCommandKind.QUERY))) { rval.Add(_CreateCommandItem(i, item!)); }

		Separate();
		if(item is not null)
		{
			foreach(ICatalogAction i in item.Actions)
			{
				string text = (i.Text + (i.Options.HasFlag(CatalogActionOption.CONFIRM) ? "\u2026" : string.Empty));
				ToolStripMenuItem m = new() { Text = text, Tag = i };
				ICatalogItem target = item;
				m.Click += async (s, e) => await ExecuteActionAsync(i, target);
				rval.Add(m);
			}
		}

		bool rename = ((item is IRenameableItem { CanRename: true }) && (item == SelectedItem));
		if(rename || placeholders)
		{
			ToolStripMenuItem m = new("dbclient:command.rename".LookUp("Rename")) { Tag = CatalogTreeCommand.RENAME, ShortcutKeyDisplayString = "F2", Enabled = rename };
			m.Click += _MenuItem_Click;
			rval.Add(m);
		}

		ICatalogCommand[] properties = commands.Where(m => m.Kind == CatalogCommandKind.PROPERTIES).ToArray();
		if((properties.Length > 0) || placeholders)
		{
			Separate();
			if(properties.Length == 0) { rval.Add(new ToolStripMenuItem("dbclient:command.properties".LookUp("Properties…")) { Tag = CatalogCommandKind.PROPERTIES, ShortcutKeyDisplayString = "Alt+Enter", Enabled = false }); }
			foreach(ICatalogCommand i in properties) { rval.Add(_CreateCommandItem(i, item!)); }
		}

		if((rval.Count > 0) && (rval[^1] is ToolStripSeparator)) { rval.RemoveAt(rval.Count - 1); }
		return rval.ToArray();
	}


	/// <summary>Creates the items of the default context menu for the selected item, for example for a main menu that shows the same
	///          commands.</summary>
	/// <param name="placeholders">Determines if "New", "Query", "Rename" and "Properties…" are always created, disabled if they are not
	///                            available (<see cref="CreateObjectMenuItems"/>).</param>
	/// <returns>Returns the items in the order of the context menu: the tree commands (Open, Refresh, Copy Name, Copy Qualified Name),
	///          the object items and the items added by <see cref="MenuOpening"/>. Items and separators that do not apply are not
	///          available (<see cref="ToolStripItem.Available"/>).</returns>
	public ToolStripItem[] CreateMenuItems(bool placeholders = false)
	{
		using ContextMenuStrip menu = new();

		_AddFixedItems(menu.Items);
		_FillMenu(menu.Items, placeholders);

		ToolStripItem[] rval = menu.Items.Cast<ToolStripItem>().ToArray();
		menu.Items.Clear();
		return rval;
	}


	/// <summary>Loads an item again: its children, definition and properties are discarded and the node is updated.</summary>
	/// <param name="item">Catalog item, NULL for the whole catalog.</param>
	/// <returns>Returns a task that completes when the children of the item have been loaded again if its node is expanded.</returns>
	/// <remarks>Expanded nodes and the selection are restored.</remarks>
	public Task RefreshItemAsync(ICatalogItem? item)
	{
		if(_Catalog is null) { return Task.CompletedTask; }

		if(item is null)
		{
			_SaveState(Nodes);
			_Catalog.Invalidate();
			_Reset();
			return Task.CompletedTask;
		}

		item.Invalidate();
		return ((FindNode(item) is _CatalogNode n) ? _ReloadAsync(n) : Task.CompletedTask);
	}


	/// <summary>Finds the node of an item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the node, NULL if the item is not shown.</returns>
	public TreeNode? FindNode(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return _FindNode(Nodes, item);

		static TreeNode? _FindNode(TreeNodeCollection nodes, ICatalogItem item)
		{
			foreach(TreeNode i in nodes)
			{
				if(i is not _CatalogNode n) { continue; }
				if(ReferenceEquals(n.Item, item)) { return n; }

				TreeNode? rval = _FindNode(n.Nodes, item);
				if(rval is not null) { return rval; }
			}
			return null;
		}
	}


	/// <summary>Selects the node of an item; the nodes on its path are loaded and expanded.</summary>
	/// <param name="item">Catalog item of the shown catalog.</param>
	/// <returns>Returns TRUE if the item has been selected, FALSE if it is not shown, for example a hidden system object.</returns>
	public async Task<bool> SelectItemAsync(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		List<ICatalogItem> path = new();
		for(ICatalogItem? i = item; i is not null; i = i.Parent) { path.Insert(0, i); }

		TreeNodeCollection nodes = Nodes;
		_CatalogNode? n = null;
		foreach(ICatalogItem i in path)
		{
			if((n is not null) && (n.State != _CatalogNodeState.LOADED))
			{
				Task load = _LoadAsync(n);
				n.Expand();
				await load;
				await _Resume();
				if((n.State != _CatalogNodeState.LOADED) || (n.TreeView != this)) { return false; }
			}
			n?.Expand();

			n = nodes.OfType<_CatalogNode>().FirstOrDefault(m => ReferenceEquals(m.Item, i));
			if(n is null) { return false; }
			nodes = n.Nodes;
		}

		SelectedNode = n;
		n!.EnsureVisible();
		return true;
	}


	/// <summary>Finds an item by its qualified name and kind and selects it.</summary>
	/// <param name="qualifiedName">Qualified name, as returned by <see cref="ICatalogItem.QualifiedName"/>.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns TRUE if the item has been selected, FALSE if it has not been found or is not shown.</returns>
	public async Task<bool> NavigateAsync(string qualifiedName, CatalogKind kind)
	{
		ArgumentNullException.ThrowIfNull(qualifiedName);
		if(_Catalog is null) { return false; }

		ICatalog catalog = _Catalog;
		ICatalogItem? item;
		try
		{
			item = await catalog.FindAsync(qualifiedName, kind, _Cancel.Token);
		}
		catch(Exception) { return false; }
		await _Resume();

		if((item is null) || (catalog != _Catalog)) { return false; }
		return await SelectItemAsync(item);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the StateChanged event of the provider.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Provider_StateChanged(object? sender, DbProviderStateEventArgs e)
	{
		if(IsDisposed || Disposing) { return; }

		if(InvokeRequired)
		{
			BeginInvoke(() => _Provider_StateChanged(sender, e));
			return;
		}
		if(sender != _Provider) { return; }

		switch(e.NewState)
		{
			case DbProviderState.OPEN:
				if(_Catalog is null) { _Reset(); }
				break;
			case DbProviderState.CLOSED:
				if(_Catalog is null) { break; }
				_SaveState(Nodes);
				_Reset();
				break;
		}
	}


	/// <summary>Handles the LocaleChanged event of the locale.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_LocaleChanged(object? sender, EventArgs e)
	{
		if(IsDisposed || Disposing) { return; }

		if(InvokeRequired)
		{
			BeginInvoke(() => _Locale_LocaleChanged(sender, e));
			return;
		}

		BeginUpdate();
		try
		{
			_UpdateAll(Nodes);
		}
		finally { EndUpdate(); }
	}


	/// <summary>Handles the Opening event of the default context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_Opening(object? sender, CancelEventArgs e)
	{
		foreach(ToolStripItem i in _Menu.Items.Cast<ToolStripItem>().Where(m => !_MenuFixed.Contains(m)).ToArray())
		{
			_Menu.Items.Remove(i);
			i.Dispose();
		}
		e.Cancel = (!_FillMenu(_Menu.Items, false));
	}


	/// <summary>Handles the Click event of a command item of the default context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuItem_Click(object? sender, EventArgs e)
	{
		if((sender as ToolStripItem)?.Tag is CatalogTreeCommand c) { await ExecuteAsync(c); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] TreeView                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnBeforeExpand(TreeViewCancelEventArgs e)
	{
		if(_SuppressToggle)
		{
			e.Cancel = true;
			return;
		}

		base.OnBeforeExpand(e);
		if(e.Cancel) { return; }

		if((e.Node is _CatalogNode n) && (n.State is _CatalogNodeState.NONE or _CatalogNodeState.FAILED)) { _LoadAsync(n).Forget("CatalogTreeView: loading the children"); }
	}


	/// <inheritdoc/>
	protected override void OnBeforeCollapse(TreeViewCancelEventArgs e)
	{
		if(_SuppressToggle)
		{
			e.Cancel = true;
			return;
		}
		base.OnBeforeCollapse(e);
	}


	/// <inheritdoc/>
	protected override void OnAfterSelect(TreeViewEventArgs e)
	{
		if(e.Action != TreeViewAction.Unknown) { _RestoreSelection = null; }
		base.OnAfterSelect(e);
	}


	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if(e.Handled) { return; }

		CatalogTreeCommand? c = e.KeyData switch
		{
			Keys k when ((k == _RefreshShortcutKeys) && (k != Keys.None)) => CatalogTreeCommand.REFRESH,
			Keys.Enter => CatalogTreeCommand.OPEN,
			(Keys.Control | Keys.C) => CatalogTreeCommand.COPY_NAME,
			(Keys.Control | Keys.Shift | Keys.C) => CatalogTreeCommand.COPY_QUALIFIED_NAME,
			Keys.F2 => CatalogTreeCommand.RENAME,
			_ => null
		};
		if((e.KeyData == (Keys.Alt | Keys.Enter)) && (GetCommands().FirstOrDefault(m => m.Kind == CatalogCommandKind.PROPERTIES) is ICatalogCommand properties))
		{
			e.Handled = e.SuppressKeyPress = true;
			ExecuteCommandAsync(properties).Forget();
			return;
		}
		if((c is null) || (!CanExecute(c.Value))) { return; }

		e.Handled = e.SuppressKeyPress = true;
		ExecuteAsync(c.Value).Forget();
	}


	/// <inheritdoc/>
	/// <remarks>Nodes are only edited when they are renamed (<see cref="CatalogTreeCommand.RENAME"/>), not by clicking them.</remarks>
	protected override void OnBeforeLabelEdit(NodeLabelEditEventArgs e)
	{
		if((_RenameNode is null) || (e.Node != _RenameNode))
		{
			e.CancelEdit = true;
			return;
		}
		base.OnBeforeLabelEdit(e);
	}


	/// <inheritdoc/>
	/// <remarks>The node keeps its text; the item is renamed in the database and the catalog is loaded again.</remarks>
	protected override async void OnAfterLabelEdit(NodeLabelEditEventArgs e)
	{
		base.OnAfterLabelEdit(e);

		_CatalogNode? n = _RenameNode;
		_RenameNode = null;
		if((n is null) || (e.Node != n)) { return; }

		e.CancelEdit = true;
		BeginInvoke(() => { if(n.TreeView == this) { _UpdateNode(n); } });

		if(e.Label is string label) { await RenameAsync(n.Item, label); }
	}


	/// <inheritdoc/>
	protected override void OnMouseDown(MouseEventArgs e)
	{
		if(e.Button == MouseButtons.Right) { SelectedNode = GetNodeAt(e.Location); }
		base.OnMouseDown(e);
	}


	/// <inheritdoc/>
	protected override void OnItemDrag(ItemDragEventArgs e)
	{
		base.OnItemDrag(e);
		if((e.Button != MouseButtons.Left) || (e.Item is not _CatalogNode n) || (!_CanActivate(n.Item))) { return; }

		DataObject data = new();
		data.SetText(n.Item.QualifiedName);
		data.SetData(DRAG_FORMAT, n.Item);

		DoDragDrop(data, DragDropEffects.Copy);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Shows the default context menu if no other context menu is set. A double-click on an item that activates
	///          (<see cref="ItemActivated"/>) does not expand or collapse it.</remarks>
	protected override void WndProc(ref Message m)
	{
		if((m.Msg == _WM_CONTEXTMENU) && _UseDefaultContextMenu && (ContextMenuStrip is null))
		{
			long l = m.LParam;
			int x = (short) (l & 0xFFFF), y = (short) ((l >> 16) & 0xFFFF);
			Point pt;

			if((x == -1) && (y == -1))
			{
				pt = ((SelectedNode is null) ? Point.Empty : new(SelectedNode.Bounds.Left, SelectedNode.Bounds.Bottom));
			}
			else { pt = PointToClient(new(x, y)); }

			ThemeManager.Apply(_Menu, ThemeManager.GetTheme(this));
			_Menu.Show(this, pt);
			return;
		}

		if(m.Msg == _WM_LBUTTONDBLCLK)
		{
			long l = m.LParam;
			TreeViewHitTestInfo hit = HitTest((short) (l & 0xFFFF), (short) ((l >> 16) & 0xFFFF));

			_CatalogNode? n = (hit.Node as _CatalogNode);

			bool activate = ((n is not null) && _ActivatesOnDoubleClick(n.Item) &&
							 (hit.Location is not (TreeViewHitTestLocations.PlusMinus or TreeViewHitTestLocations.Indent)));

			_SuppressToggle = activate;
			try
			{
				base.WndProc(ref m);
			}
			finally { _SuppressToggle = false; }

			if(activate && (n!.TreeView == this)) { OnItemActivated(new(n.Item)); }
			return;
		}
		base.WndProc(ref m);
	}


	/// <inheritdoc/>
	/// <remarks>Creates the bold font of current items again.</remarks>
	protected override void OnFontChanged(EventArgs e)
	{
		Font? old = _CurrentFont;
		_CurrentFont = null;

		base.OnFontChanged(e);
		_UpdateAll(Nodes);
		old?.Dispose();
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			Locale.LocaleChanged -= _Locale_LocaleChanged;
			if(_Provider is not null) { _Provider.StateChanged -= _Provider_StateChanged; }
			_Provider = null;
			_Catalog = null;

			_Generation++;
			_Cancel.Cancel();
			_Cancel.Dispose();
			_Images.Dispose();
			_Menu.Dispose();
			_CurrentFont?.Dispose();
			_CurrentFont = null;
		}
		base.Dispose(disposing);
	}
}
