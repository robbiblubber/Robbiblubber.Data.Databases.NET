namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This control shows the connection files of a <see cref="ConnectionManager"/> with their folders and connections.</summary>
/// <remarks><para>Connection files are the top level. A file with a single connection is shown as that connection; a locked file is
///          shown with a lock and asks for its password when it is expanded. Folders and connections keep their order.</para>
///          <para>Connections, folders and files can be renamed in place (F2); renaming a file renames it on disk. Connections and
///          folders can be moved by drag and drop within and between files, and deleted (Del). Files are reordered by drag and drop.
///          Double-click or Enter on a connection raises <see cref="ProviderActivated"/>, Ctrl+double-click and Ctrl+Enter raise it
///          for a new window;
///          Alt+Enter edits the connection.</para>
///          <para>The commands (<see cref="ConnectionTreeCommand"/>) are available through <see cref="CanExecute"/> and
///          <see cref="ExecuteAsync"/>, for menus and tool bars of the application, and through the default context menu
///          (<see cref="UseDefaultContextMenu"/>), which shows the commands that apply to the item under the mouse; the
///          application adds entries in <see cref="MenuOpening"/>. Every change is saved to its file immediately.</para>
///          <para>Before connections are deleted, files closed, locked or decrypted, <see cref="ItemRemoving"/> is raised, so the
///          application can close open connections or cancel.</para>
///          <para>Moving a connection into an unencrypted file switches off saved secrets and the encrypted history. An encrypted
///          history is bound to its file: after a move between encrypted files, the old entries cannot be read any more.</para></remarks>
/// <example><code>
/// ConnectionManager manager = new();
/// await manager.LoadAsync();
///
/// tree.Manager = manager;
/// tree.ProviderActivated += (s, e) => _Open(e.Provider);
/// </code></example>
[SupportedOSPlatform("windows")]
[ToolboxBitmap(typeof(ConnectionTreeView), "Resources.ConnectionTreeView.bmp")]
public class ConnectionTreeView: TreeView
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Window message: set the insert mark.</summary>
	private const int _TVM_SETINSERTMARK = 0x111A;

	/// <summary>Window message: set the color of the insert mark.</summary>
	private const int _TVM_SETINSERTMARKCOLOR = 0x1125;

	/// <summary>Window message: select an item.</summary>
	private const int _TVM_SELECTITEM = 0x110B;

	/// <summary>Selection flag: drop target.</summary>
	private const int _TVGN_DROPHILITE = 0x0008;

	/// <summary>Window message: vertical scroll.</summary>
	private const int _WM_VSCROLL = 0x0115;

	/// <summary>Window message: context menu.</summary>
	private const int _WM_CONTEXTMENU = 0x007B;

	/// <summary>Interval of the automatic scrolling while dragging, in milliseconds.</summary>
	private const int _SCROLL_INTERVAL = 80;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Directory of the last file dialog.</summary>
	private static string? _LastDirectory = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection manager, NULL if none is set.</summary>
	private ConnectionManager? _Manager = null;

	/// <summary>Files whose events are handled.</summary>
	private readonly HashSet<ConnectionFile> _Files = new();

	/// <summary>Images.</summary>
	private readonly CatalogImageList _Images;

	/// <summary>Default context menu.</summary>
	private readonly ContextMenuStrip _Menu = new();

	/// <summary>Lock that serializes saving.</summary>
	private readonly SemaphoreSlim _SaveLock = new(1, 1);

	/// <summary>Determines if the default context menu is used.</summary>
	private bool _UseDefaultContextMenu = true;

	/// <summary>Node that is dragged, NULL if none.</summary>
	private _ConnectionNode? _DragNode = null;

	/// <summary>Node that shows the drop mark, NULL if none.</summary>
	private _ConnectionNode? _DropNode = null;

	/// <summary>Drop position shown.</summary>
	private _DropPosition _DropPos = _DropPosition.NONE;

	/// <summary>Time of the last automatic scroll while dragging.</summary>
	private long _LastScroll = 0;

	/// <summary>Determines if the nodes are being refreshed.</summary>
	private bool _Refreshing = false;

	/// <summary>Item of the selected node when <see cref="TreeView.AfterSelect"/> was raised last, NULL if none.</summary>
	private object? _ReportedItem = null;

	/// <summary>Keys of expanded nodes set with <see cref="ExpandedKeys"/> that have not been restored yet, because their file is
	///          locked or not shown.</summary>
	private readonly HashSet<string> _PendingExpanded = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public ConnectionTreeView(): base()
	{
		_Images = new(this);
		base.ImageList = _Images.ImageList;

		LabelEdit = true;
		AllowDrop = true;
		HideSelection = false;
		ShowNodeToolTips = true;

		_Menu.Opening += _Menu_Opening;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected node.</summary>
	private _ConnectionNode? _Selected
	{
		get { return (SelectedNode as _ConnectionNode); }
	}


	/// <summary>Gets the window that owns dialogs.</summary>
	private IWin32Window? _Owner
	{
		get { return ((IWin32Window?) FindForm() ?? this); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the name, or the type name for a provider without name.</returns>
	private static string _GetText(IDbProvider provider)
	{
		return (string.IsNullOrWhiteSpace(provider.Name) ? provider.Descriptor.DisplayName : provider.Name);
	}


	/// <summary>Gets the providers of an item.</summary>
	/// <param name="item">Item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an <see cref="IDbProvider"/>.</param>
	/// <returns>Returns the providers; none for a locked file.</returns>
	private static IReadOnlyList<IDbProvider> _GetProviders(object item)
	{
		return item switch
		{
			ConnectionFile f => (f.IsLocked ? [] : f.GetProviders().ToArray()),
			ConnectionFolder d => d.GetProviders().ToArray(),
			IDbProvider p => [p],
			_ => []
		};
	}


	/// <summary>Gets a name that is not used in a folder yet.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name, followed by a number if necessary.</returns>
	private static string _UniqueName(ConnectionFolder folder, string name)
	{
		string rval = name;
		for(int i = 2; folder.Items.Any(m => string.Equals(m.Name, rval, StringComparison.CurrentCultureIgnoreCase)); i++)
		{
			rval = name + " (" + i.ToString() + ")";
		}
		return rval;
	}


	/// <summary>Gets the file dialog filter for connection files.</summary>
	/// <returns>Returns the filter.</returns>
	private static string _GetFilter()
	{
		return "dbclient:filter.files".LookUp("Connection files") + " (*" + ConnectionFile.FILE_EXTENSION + ")|*" +
			   ConnectionFile.FILE_EXTENSION + "|" +
			   "dbclient:filter.all".LookUp("All files") + " (*.*)|*.*";
	}


	/// <summary>Removes characters that are not allowed in file names.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the file name.</returns>
	private static string _ToFileName(string name)
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		string rval = new(name.Where(m => !invalid.Contains(m)).ToArray());

		return (string.IsNullOrWhiteSpace(rval) ? "connections" : rval.Trim());
	}


	/// <summary>Adapts the providers of an item to the encryption of the file they have been moved to.</summary>
	/// <param name="item">Item.</param>
	/// <param name="file">Connection file.</param>
	private static void _AdjustToFile(object item, ConnectionFile file)
	{
		if(file.IsEncrypted) { return; }

		foreach(IDbProvider i in _GetProviders(item)) { _Decrypt(i); }
	}


	/// <summary>Switches off saved secrets and the encrypted history of a provider.</summary>
	/// <param name="provider">Provider.</param>
	private static void _Decrypt(IDbProvider provider)
	{
		provider.SaveSecrets = false;
		if(provider.HistoryMode == DbHistoryMode.ENCRYPTED) { provider.HistoryMode = DbHistoryMode.PLAIN; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises <see cref="MenuOpening"/> for the default context menu and separates the entries the application has
	///          added at the end.</summary>
	/// <param name="item">Selected item, NULL if nothing is selected.</param>
	/// <param name="items">Menu items.</param>
	/// <returns>Returns the menu items.</returns>
	private ToolStripItemCollection _RaiseMenuOpening(object? item, ToolStripItemCollection items)
	{
		ToolStripItem? last = ((items.Count > 0) ? items[^1] : null);
		OnMenuOpening(new(item, items));

		int appended = ((last is null) ? 0 : (items.IndexOf(last) + 1));
		if((appended > 0) && (appended < items.Count) && (items[appended] is not ToolStripSeparator) && (last is not ToolStripSeparator))
		{
			items.Insert(appended, new ToolStripSeparator());
		}
		return items;
	}


	/// <summary>Adds the submenu New with the commands for a new connection and a new folder.</summary>
	/// <param name="items">Menu items.</param>
	private void _AddNewMenu(ToolStripItemCollection items)
	{
		ToolStripMenuItem rval = new("dbclient:command.new".LookUp("New"));

		_AddItem(rval.DropDownItems, ConnectionTreeCommand.NEW_CONNECTION, "dbclient:command.new.connection".LookUp("Connection…"));
		_AddItem(rval.DropDownItems, ConnectionTreeCommand.NEW_FOLDER, "dbclient:command.new.folder".LookUp("Folder"));
		rval.Enabled = rval.DropDownItems.Cast<ToolStripItem>().Any(m => m.Enabled);
		items.Add(rval);
	}


	/// <summary>Adds a menu item for a command.</summary>
	/// <param name="items">Menu items.</param>
	/// <param name="command">Command.</param>
	/// <param name="text">Text, NULL for the text of the command.</param>
	private void _AddItem(ToolStripItemCollection items, ConnectionTreeCommand command, string? text = null)
	{
		ToolStripMenuItem rval = new(text ?? _GetCommandText(command)) { Tag = command, Enabled = CanExecute(command) };

		rval.ShortcutKeyDisplayString = command switch
		{
			ConnectionTreeCommand.CONNECT => "Enter",
			ConnectionTreeCommand.CONNECT_NEW_WINDOW => "Ctrl+Enter",
			ConnectionTreeCommand.RENAME => "F2",
			ConnectionTreeCommand.DELETE => "Del",
			ConnectionTreeCommand.EDIT => "Alt+Enter",
			_ => null
		};
		if(command == ConnectionTreeCommand.CONNECT) { rval.Font = new(rval.Font, FontStyle.Bold); }

		rval.Click += _MenuItem_Click;
		items.Add(rval);
	}


	/// <summary>Gets the menu text of a command.</summary>
	/// <param name="command">Command.</param>
	/// <returns>Returns the text.</returns>
	private string _GetCommandText(ConnectionTreeCommand command)
	{
		return command switch
		{
			ConnectionTreeCommand.CONNECT => "dbclient:command.connect".LookUp("Connect"),
			ConnectionTreeCommand.CONNECT_NEW_WINDOW => "dbclient:command.connectnewwindow".LookUp("Connect in New Window"),
			ConnectionTreeCommand.EDIT => "dbclient:command.properties".LookUp("Properties…"),
			ConnectionTreeCommand.RENAME => "dbclient:command.rename".LookUp("Rename"),
			ConnectionTreeCommand.DELETE => "dbclient:command.delete".LookUp("Delete"),
			ConnectionTreeCommand.CLOSE_FILE => "dbclient:command.close".LookUp("Close"),
			ConnectionTreeCommand.SET_SECRET => "dbclient:command.setsecret".LookUp("Set Password…"),
			ConnectionTreeCommand.REMOVE_SECRET => "dbclient:command.removesecret".LookUp("Remove Password"),
			ConnectionTreeCommand.LOCK => "dbclient:command.lock".LookUp("Lock"),
			_ => command.ToString()
		};
	}


	/// <summary>Refreshes all nodes.</summary>
	private void _Refresh()
	{
		if(IsDisposed || _Refreshing) { return; }

		_Refreshing = true;
		BeginUpdate();
		try
		{
			IReadOnlyList<ConnectionFile> files = (_Manager?.Files ?? []);

			foreach(ConnectionFile i in _Files.Except(files).ToArray())
			{
				i.Changed -= _File_Changed;
				_Files.Remove(i);
			}
			foreach(ConnectionFile i in files)
			{
				if(_Files.Add(i)) { i.Changed += _File_Changed; }
			}

			HashSet<object> expanded = new(ReferenceEqualityComparer.Instance);
			_CollectExpanded(Nodes, expanded);

			for(int i = 0; i < files.Count; i++)
			{
				ConnectionFile f = files[i];
				object item = (f.IsSingleConnection ? f.Root.Items[0] : f);
				_ConnectionNode? n = Nodes.OfType<_ConnectionNode>().FirstOrDefault(m => (m.File == f));

				if(n is null)
				{
					n = new(f, item);
					Nodes.Insert(i, n);
				}
				else
				{
					n.Item = item;
					if(n.Index != i)
					{
						Nodes.Remove(n);
						Nodes.Insert(i, n);
					}
				}
				_UpdateNode(n, f);
			}
			while(Nodes.Count > files.Count) { Nodes.RemoveAt(Nodes.Count - 1); }

			_RestoreExpanded(Nodes, expanded);
			_RestorePending(Nodes);
			_PendingExpanded.RemoveWhere(m => files.Any(n => (!n.IsLocked) && _BelongsTo(m, n)));
		}
		finally
		{
			EndUpdate();
			_Refreshing = false;
		}
		_CheckSelection();
	}


	/// <summary>Raises <see cref="TreeView.AfterSelect"/> when the item of the selected node has changed.</summary>
	/// <remarks>The node of a file with a single connection shows the connection; when a connection is added to an empty file, or a
	///          second item to such a file, the node stays selected, but its item changes.</remarks>
	private void _CheckSelection()
	{
		if((SelectedNode is TreeNode n) && (!ReferenceEquals(_Selected?.Item, _ReportedItem)))
		{
			OnAfterSelect(new TreeViewEventArgs(n, TreeViewAction.Unknown));
		}
	}


	/// <summary>Requests a refresh on the thread of the control.</summary>
	private void _RequestRefresh()
	{
		if(IsDisposed || Disposing) { return; }

		if(InvokeRequired)
		{
			BeginInvoke(_Refresh);
			return;
		}
		_Refresh();
	}


	/// <summary>Collects the items of expanded nodes.</summary>
	/// <param name="nodes">Nodes.</param>
	/// <param name="expanded">Set of items.</param>
	private void _CollectExpanded(TreeNodeCollection nodes, HashSet<object> expanded)
	{
		foreach(TreeNode i in nodes)
		{
			if(i is not _ConnectionNode n) { continue; }

			if(n.IsExpanded) { expanded.Add(n.IsFileNode ? n.File : n.Item); }
			_CollectExpanded(n.Nodes, expanded);
		}
	}


	/// <summary>Expands the nodes of expanded items.</summary>
	/// <param name="nodes">Nodes.</param>
	/// <param name="expanded">Set of items.</param>
	private void _RestoreExpanded(TreeNodeCollection nodes, HashSet<object> expanded)
	{
		foreach(TreeNode i in nodes)
		{
			if(i is not _ConnectionNode n) { continue; }

			if((n.Nodes.Count > 0) && (!n.IsExpanded) && expanded.Contains(n.IsFileNode ? n.File : n.Item) &&
			   (n.Item is not ConnectionFile { IsLocked: true }))
			{
				n.Expand();
			}
			_RestoreExpanded(n.Nodes, expanded);
		}
	}


	/// <summary>Expands the nodes whose keys have been set with <see cref="ExpandedKeys"/>; files that are locked stay collapsed.</summary>
	/// <param name="nodes">Nodes.</param>
	private void _RestorePending(TreeNodeCollection nodes)
	{
		if(_PendingExpanded.Count == 0) { return; }

		foreach(TreeNode i in nodes)
		{
			if((i is not _ConnectionNode n) || n.File.IsLocked) { continue; }

			if((n.Nodes.Count > 0) && (!n.IsExpanded) && _PendingExpanded.Contains(_GetKey(n))) { n.Expand(); }
			_RestorePending(n.Nodes);
		}
	}


	/// <summary>Collects the keys of the expanded nodes.</summary>
	/// <param name="nodes">Nodes.</param>
	/// <param name="keys">Keys.</param>
	private static void _CollectKeys(TreeNodeCollection nodes, List<string> keys)
	{
		foreach(TreeNode i in nodes)
		{
			if((i is not _ConnectionNode n) || (!n.IsExpanded)) { continue; }

			keys.Add(_GetKey(n));
			_CollectKeys(n.Nodes, keys);
		}
	}


	/// <summary>Gets the key of a node for <see cref="ExpandedKeys"/>.</summary>
	/// <param name="node">Node.</param>
	/// <returns>Returns the path of the file for file nodes, otherwise the path of the file and the names of the folders,
	///          separated by <c>|</c>.</returns>
	private static string _GetKey(_ConnectionNode node)
	{
		if(node.IsFileNode || (node.Item is not ConnectionFolder folder)) { return node.File.Path; }

		List<string> names = [];
		for(ConnectionFolder? i = folder; i?.Parent is not null; i = i.Parent) { names.Insert(0, i.Name); }
		return (node.File.Path + "|" + string.Join("|", names));
	}


	/// <summary>Gets if a key of <see cref="ExpandedKeys"/> belongs to a file.</summary>
	/// <param name="key">Key.</param>
	/// <param name="file">File.</param>
	/// <returns>Returns TRUE if the key is the file or one of its folders.</returns>
	private static bool _BelongsTo(string key, ConnectionFile file)
	{
		return (string.Equals(key, file.Path, StringComparison.OrdinalIgnoreCase) || key.StartsWith(file.Path + "|", StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Updates a node and its child nodes.</summary>
	/// <param name="node">Node.</param>
	/// <param name="file">Connection file.</param>
	private void _UpdateNode(_ConnectionNode node, ConnectionFile file)
	{
		node.File = file;

		string image;
		switch(node.Item)
		{
			case ConnectionFile f:
				node.Text = f.Name;
				node.ToolTipText = f.Path;
				if(f.IsLocked)
				{
					image = _Images.GetImageKey(DefaultProviderVisuals.FILE_ICON, CatalogImages.OVERLAY_LOCKED);
					if(node.IsExpanded) { node.Collapse(); }
					if(!((node.Nodes.Count == 1) && (node.Nodes[0] is not _ConnectionNode)))
					{
						node.Nodes.Clear();
						node.Nodes.Add(new TreeNode());
					}
				}
				else
				{
					image = _Images.GetImageKey(DefaultProviderVisuals.FILE_ICON);
					_SyncNodes(node.Nodes, file, f.Root.Items);
				}
				break;
			case ConnectionFolder d:
				node.Text = d.Name;
				node.ToolTipText = string.Empty;
				image = _Images.GetImageKey(DefaultProviderVisuals.FOLDER_ICON);
				_SyncNodes(node.Nodes, file, d.Items);
				break;
			case IDbProvider p:
				node.Text = _GetText(p);
				node.ToolTipText = (node.IsFileNode ? file.Path : p.Descriptor.DisplayName);
				image = _Images.GetImageKey(p);
				node.Nodes.Clear();
				break;
			default: return;
		}

		if(node.ImageKey != image) { node.ImageKey = node.SelectedImageKey = image; }
	}


	/// <summary>Synchronizes child nodes with the items of a folder.</summary>
	/// <param name="nodes">Nodes.</param>
	/// <param name="file">Connection file.</param>
	/// <param name="items">Items.</param>
	private void _SyncNodes(TreeNodeCollection nodes, ConnectionFile file, IReadOnlyList<IConnectionItem> items)
	{
		for(int i = 0; i < items.Count; i++)
		{
			IConnectionItem item = items[i];
			_ConnectionNode? n = null;

			for(int j = i; j < nodes.Count; j++)
			{
				if((nodes[j] is _ConnectionNode m) && ReferenceEquals(m.Item, item))
				{
					n = m;
					break;
				}
			}

			if(n is null)
			{
				n = new(file, item);
				nodes.Insert(i, n);
			}
			else if(n.Index != i)
			{
				nodes.Remove(n);
				nodes.Insert(i, n);
			}
			_UpdateNode(n, file);
		}
		while(nodes.Count > items.Count) { nodes.RemoveAt(nodes.Count - 1); }
	}


	/// <summary>Determines if a node can be renamed: connections, folders, and files if a connection manager is set.</summary>
	/// <param name="node">Node, NULL if none.</param>
	/// <returns>Returns TRUE if the node can be renamed, otherwise returns FALSE.</returns>
	private bool _IsRenamable(_ConnectionNode? node)
	{
		return ((node?.Item is ConnectionFolder or IDbProvider) || ((node?.Item is ConnectionFile) && (_Manager is not null)));
	}


	/// <summary>Gets the folder that new items are added to and their position, unlocking the file if necessary.</summary>
	/// <returns>Returns the folder and the index, NULL if nothing is selected or the file stays locked.</returns>
	private (ConnectionFolder Folder, int Index)? _GetTarget()
	{
		_ConnectionNode? n = _Selected;
		if(n is null) { return null; }

		if(n.File.IsLocked)
		{
			if(!Unlock(n.File)) { return null; }
			n = (FindNode(n.File) as _ConnectionNode);
			if(n is null) { return null; }
		}

		if(n.IsFileNode) { return (n.File.Root, n.File.Root.Items.Count); }
		if(n.Item is ConnectionFolder d) { return (d, d.Items.Count); }

		ConnectionFolder parent = ((IDbProvider) n.Item).Parent!;
		return (parent, (parent.Items.ToList().IndexOf((IConnectionItem) n.Item) + 1));
	}


	/// <summary>Gets the position of a new file in the list.</summary>
	/// <returns>Returns the position after the selected file, NULL for the end of the list.</returns>
	private int? _GetFileIndex()
	{
		_ConnectionNode? n = _Selected;
		if((n is null) || (_Manager is null)) { return null; }

		int rval = _Manager.Files.ToList().IndexOf(n.File);
		return ((rval < 0) ? null : (rval + 1));
	}


	/// <summary>Raises <see cref="ItemRemoving"/>.</summary>
	/// <param name="item">Item.</param>
	/// <param name="reason">Reason.</param>
	/// <returns>Returns TRUE if the action can go on, FALSE if it has been cancelled.</returns>
	private bool _Removing(object item, ConnectionTreeRemoveReason reason)
	{
		ConnectionTreeRemovingEventArgs e = new(item, reason, _GetProviders(item));

		OnItemRemoving(e);
		return (!e.Cancel);
	}


	/// <summary>Asks a question.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns TRUE if the user has confirmed, otherwise returns FALSE.</returns>
	private bool _Confirm(string text)
	{
		return (ThemedMessageBox.Show(_Owner, text, "dbclient:caption".LookUp("Connections"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
									  MessageBoxDefaultButton.Button2) == DialogResult.Yes);
	}


	/// <summary>Shows an error.</summary>
	/// <param name="text">Text.</param>
	private void _ShowError(string text)
	{
		ThemedMessageBox.Show(_Owner, text, "dbclient:caption".LookUp("Connections"), MessageBoxButtons.OK, MessageBoxIcon.Error);
	}


	/// <summary>Saves a connection file and shows an error if that fails.</summary>
	/// <param name="file">Connection file.</param>
	/// <returns>Returns TRUE if the file has been saved, otherwise returns FALSE.</returns>
	private async Task<bool> _SaveAsync(ConnectionFile file)
	{
		await _SaveLock.WaitAsync();
		try
		{
			await file.SaveAsync();
			return true;
		}
		catch(Exception ex)
		{
			_ShowError("dbclient:error.save".LookUp("The connection file \"$file\" could not be saved: $message",
													("file", file.Path), ("message", ex.Message)));
			return false;
		}
		finally { _SaveLock.Release(); }
	}


	/// <summary>Asks for the path of a new connection file.</summary>
	/// <param name="name">Suggested file name.</param>
	/// <returns>Returns the full path, NULL if the user has cancelled or the file is already in the list.</returns>
	private string? _AskNewPath(string name)
	{
		using SaveFileDialog d = new()
		{
			Filter = _GetFilter(), DefaultExt = ConnectionFile.FILE_EXTENSION.TrimStart('.'), AddExtension = true, OverwritePrompt = true,
			FileName = _ToFileName(name), InitialDirectory = (_LastDirectory ?? string.Empty)
		};
		if(d.ShowDialog(_Owner) != DialogResult.OK) { return null; }

		string rval = Path.GetFullPath(d.FileName);
		_LastDirectory = Path.GetDirectoryName(rval);

		if(_Manager?.Files.Any(m => string.Equals(m.Path, rval, StringComparison.OrdinalIgnoreCase)) ?? false)
		{
			_ShowError("dbclient:error.fileopen".LookUp("The connection file \"$file\" is already open.", ("file", rval)));
			return null;
		}
		return rval;
	}


	/// <summary>Creates a new connection in the selected file or folder, or after the selected connection.</summary>
	/// <returns>Returns the provider, NULL if nothing is selected or the user has cancelled.</returns>
	private async Task<IDbProvider?> _NewConnectionAsync()
	{
		(ConnectionFolder Folder, int Index)? target = _GetTarget();
		if(target is null) { return null; }

		(ConnectionFolder folder, int index) = target.Value;

		IDbProvider? rval = ConnectionDialog.CreateNew(_Owner, folder.File);
		if(rval is null) { return null; }
		if(rval is DbProviderBase b) { b.SetBaseFile(null); }

		folder.Add(rval);
		folder.Move(rval, index);
		await _SaveAsync(folder.File);

		SelectItem(rval);
		return rval;
	}


	/// <summary>Creates a new folder and starts editing its name.</summary>
	/// <returns>Returns the folder, NULL if no file is selected.</returns>
	private async Task<ConnectionFolder?> _NewFolderAsync()
	{
		(ConnectionFolder Folder, int Index)? target = _GetTarget();
		if(target is null) { return null; }

		(ConnectionFolder folder, int index) = target.Value;
		ConnectionFolder rval = folder.AddFolder(_UniqueName(folder, "dbclient:text.newfolder".LookUp("New folder")));
		folder.Move(rval, index);

		await _SaveAsync(folder.File);

		TreeNode? n = FindNode(rval);
		if(n is not null)
		{
			SelectedNode = n;
			n.EnsureVisible();
			n.BeginEdit();
		}
		return rval;
	}


	/// <summary>Edits the selected connection.</summary>
	/// <returns>Returns a task that completes when the file has been saved.</returns>
	private async Task _EditAsync()
	{
		if((_Selected?.Item is not IDbProvider p) || (p.Parent is null)) { return; }

		if(ConnectionDialog.Edit(_Owner, p))
		{
			_Refresh();
			await _SaveAsync(p.Parent.File);
		}
	}


	/// <summary>Deletes the selected connection or folder.</summary>
	/// <returns>Returns a task that completes when the file has been saved.</returns>
	private async Task _DeleteAsync()
	{
		_ConnectionNode? n = _Selected;
		if((n is null) || (n.Item is ConnectionFile) || (((IConnectionItem) n.Item).Parent is not ConnectionFolder parent)) { return; }

		string text = ((n.Item is ConnectionFolder d)
					   ? "dbclient:confirm.deletefolder".LookUp("Delete the folder \"$name\" with all its connections?", ("name", d.Name))
					   : "dbclient:confirm.deleteconnection".LookUp("Delete the connection \"$name\"?", ("name", n.Text)));

		if((!_Confirm(text)) || (!_Removing(n.Item, ConnectionTreeRemoveReason.DELETE))) { return; }

		ConnectionFile file = parent.File;
		parent.Remove((IConnectionItem) n.Item);
		await _SaveAsync(file);
	}


	/// <summary>Creates a new, empty connection file.</summary>
	/// <returns>Returns the file, NULL if the user has cancelled.</returns>
	private async Task<ConnectionFile?> _NewFileAsync()
	{
		if(_Manager is null) { return null; }

		string? path = _AskNewPath("dbclient:text.newfile".LookUp("Connections"));
		if(path is null) { return null; }

		ConnectionFile rval = ConnectionFile.Create(path);
		if(!await _SaveAsync(rval)) { return null; }

		_Manager.Add(rval, _GetFileIndex());
		SelectItem(rval);
		return rval;
	}


	/// <summary>Asks for connection files and opens them.</summary>
	/// <returns>Returns the opened files.</returns>
	private async Task<IReadOnlyList<ConnectionFile>> _OpenFilesAsync()
	{
		List<ConnectionFile> rval = new();
		if(_Manager is null) { return rval; }

		string[] paths;
		using(OpenFileDialog d = new() { Filter = _GetFilter(), Multiselect = true, InitialDirectory = (_LastDirectory ?? string.Empty) })
		{
			if(d.ShowDialog(_Owner) != DialogResult.OK) { return rval; }
			paths = d.FileNames;
		}
		if(paths.Length > 0) { _LastDirectory = Path.GetDirectoryName(paths[0]); }

		foreach(string i in paths)
		{
			ConnectionFile? f = await OpenFileAsync(i);
			if(f is not null) { rval.Add(f); }
		}
		return rval;
	}


	/// <summary>Removes the selected file from the list.</summary>
	private void _CloseFile()
	{
		_ConnectionNode? n = _Selected;
		if((n is null) || (_Manager is null) || (!_Removing(n.File, ConnectionTreeRemoveReason.CLOSE))) { return; }

		_Manager.Remove(n.File);
	}


	/// <summary>Encrypts the selected file with a new password.</summary>
	/// <returns>Returns a task that completes when the file has been saved.</returns>
	private async Task _SetSecretAsync()
	{
		ConnectionFile? f = _Selected?.File;
		if((f is null) || f.IsLocked) { return; }

		string? secret = ConnectionSecretDialog.RequestSecret(_Owner, f);
		if(secret is null) { return; }

		Cursor? old = Cursor.Current;
		Cursor.Current = Cursors.WaitCursor;
		try
		{
			f.SetSecret(secret);
		}
		finally { Cursor.Current = old; }

		await _SaveAsync(f);
	}


	/// <summary>Removes the encryption of the selected file.</summary>
	/// <returns>Returns a task that completes when the file has been saved.</returns>
	private async Task _RemoveSecretAsync()
	{
		ConnectionFile? f = _Selected?.File;
		if((f is null) || f.IsLocked || (!f.IsEncrypted)) { return; }

		if(!_Confirm("dbclient:confirm.removesecret".LookUp("Remove the password of \"$file\"? " +
															"Passwords of its connections will not be saved any more.",
														  ("file", f.Name)))) { return; }
		if(!_Removing(f, ConnectionTreeRemoveReason.DECRYPT)) { return; }

		foreach(IDbProvider i in f.GetProviders()) { _Decrypt(i); }
		f.SetSecret(null);
		await _SaveAsync(f);
	}


	/// <summary>Locks the selected file.</summary>
	private void _Lock()
	{
		ConnectionFile? f = _Selected?.File;
		if((f is null) || f.IsLocked || (!f.IsEncrypted) || f.IsModified) { return; }
		if(!_Removing(f, ConnectionTreeRemoveReason.LOCK)) { return; }

		f.Lock();
	}


	/// <summary>Shows or removes the drop mark.</summary>
	/// <param name="node">Node, NULL to remove the mark.</param>
	/// <param name="position">Position.</param>
	private void _ShowDropMark(_ConnectionNode? node, _DropPosition position)
	{
		if((node == _DropNode) && (position == _DropPos)) { return; }
		if(!IsHandleCreated) { return; }

		_SendMessage(_TVM_SETINSERTMARK, 0, 0);
		_SendMessage(_TVM_SELECTITEM, _TVGN_DROPHILITE, 0);

		if(node is not null)
		{
			if(position == _DropPosition.INTO)
			{
				_SendMessage(_TVM_SELECTITEM, _TVGN_DROPHILITE, node.Handle);
			}
			else if(position != _DropPosition.NONE)
			{
				_SendMessage(_TVM_SETINSERTMARKCOLOR, 0, ColorTranslator.ToWin32(ForeColor));
				_SendMessage(_TVM_SETINSERTMARK, ((position == _DropPosition.AFTER) ? 1 : 0), node.Handle);
			}
		}

		_DropNode = node;
		_DropPos = position;
	}


	/// <summary>Sends a message to the native control.</summary>
	/// <param name="msg">Message.</param>
	/// <param name="wParam">First parameter.</param>
	/// <param name="lParam">Second parameter.</param>
	private void _SendMessage(int msg, nint wParam, nint lParam)
	{
		Message m = Message.Create(Handle, msg, wParam, lParam);
		DefWndProc(ref m);
	}


	/// <summary>Scrolls while dragging near the upper or lower edge.</summary>
	/// <param name="point">Mouse position in client coordinates.</param>
	private void _AutoScroll(Point point)
	{
		int edge = Math.Max(ItemHeight, LogicalToDeviceUnits(12));
		long now = Environment.TickCount64;

		if((now - _LastScroll) < _SCROLL_INTERVAL) { return; }

		if(point.Y < edge)
		{
			_ShowDropMark(null, _DropPosition.NONE);
			_SendMessage(_WM_VSCROLL, 0, 0);
			_LastScroll = now;
		}
		else if(point.Y > (ClientSize.Height - edge))
		{
			_ShowDropMark(null, _DropPosition.NONE);
			_SendMessage(_WM_VSCROLL, 1, 0);
			_LastScroll = now;
		}
	}


	/// <summary>Gets the dragged node.</summary>
	/// <param name="data">Drag data.</param>
	/// <returns>Returns the node, NULL if the data is not a node of this control.</returns>
	private _ConnectionNode? _GetDragged(IDataObject? data)
	{
		return (((data is not null) && (_DragNode is not null) && (_DragNode.TreeView == this)) ? _DragNode : null);
	}


	/// <summary>Gets the drop target for a mouse position.</summary>
	/// <param name="source">Dragged node.</param>
	/// <param name="point">Mouse position in client coordinates.</param>
	/// <returns>Returns the target node and the position.</returns>
	private (_ConnectionNode? Target, _DropPosition Position) _GetDropTarget(_ConnectionNode source, Point point)
	{
		TreeNode? hit = GetNodeAt(point);

		if(hit is null)
		{
			if(source.IsFileNode && (Nodes.Count > 0) && (Nodes[^1] is _ConnectionNode last) && (point.Y > last.Bounds.Bottom))
			{
				return _GetDropTarget(source, last, 1);
			}
			return (null, _DropPosition.NONE);
		}
		_ConnectionNode? n = ((hit as _ConnectionNode) ?? (hit.Parent as _ConnectionNode));
		if(n is null) { return (null, _DropPosition.NONE); }

		return _GetDropTarget(source, n, ((point.Y - n.Bounds.Top) / (double) Math.Max(n.Bounds.Height, 1)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises the <see cref="ProviderActivated"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnProviderActivated(ConnectionTreeProviderEventArgs e)
	{
		ProviderActivated?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="ItemRemoving"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnItemRemoving(ConnectionTreeRemovingEventArgs e)
	{
		ItemRemoving?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="MenuOpening"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnMenuOpening(ConnectionTreeMenuEventArgs e)
	{
		MenuOpening?.Invoke(this, e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the default context menu with the commands that apply to the selected item.</summary>
	/// <remarks><para>Nothing selected: New (an empty connection file), Open.</para>
	///          <para>File: Connect and Connect in New Window for a file with a single connection; New connection or folder, Rename,
	///          Close; Set or Remove Password, Lock; Properties for a file with a single connection.</para>
	///          <para>Folder: New connection or folder, Rename, Delete.</para>
	///          <para>Connection: Connect, Connect in New Window, Rename, Delete, Properties.</para>
	///          <para>Then <see cref="MenuOpening"/> is raised; entries the application adds at the end are separated by a
	///          separator.</para></remarks>
	/// <returns>Returns the menu items.</returns>
	internal ToolStripItemCollection _FillMenu()
	{
		ToolStripItem[] old = _Menu.Items.Cast<ToolStripItem>().ToArray();
		_Menu.Items.Clear();
		foreach(ToolStripItem i in old) { i.Dispose(); }

		_ConnectionNode? n = _Selected;
		ToolStripItemCollection items = _Menu.Items;

		if(n is null)
		{
			_AddItem(items, ConnectionTreeCommand.NEW_FILE, "dbclient:command.newany".LookUp("New…"));
			_AddItem(items, ConnectionTreeCommand.OPEN_FILE, "dbclient:command.openany".LookUp("Open…"));
			return _RaiseMenuOpening(null, items);
		}

		bool connection = (n.Item is IDbProvider);
		if(connection)
		{
			_AddItem(items, ConnectionTreeCommand.CONNECT);
			_AddItem(items, ConnectionTreeCommand.CONNECT_NEW_WINDOW);
			items.Add(new ToolStripSeparator());
		}

		if(n.IsFileNode)
		{
			_AddNewMenu(items);
			_AddItem(items, ConnectionTreeCommand.RENAME);
			_AddItem(items, ConnectionTreeCommand.CLOSE_FILE);
			items.Add(new ToolStripSeparator());
			_AddItem(items, (n.File.IsEncrypted ? ConnectionTreeCommand.REMOVE_SECRET : ConnectionTreeCommand.SET_SECRET));
			if(n.File.IsEncrypted && (!n.File.IsLocked)) { _AddItem(items, ConnectionTreeCommand.LOCK); }
		}
		else if(n.Item is ConnectionFolder)
		{
			_AddNewMenu(items);
			_AddItem(items, ConnectionTreeCommand.RENAME);
			_AddItem(items, ConnectionTreeCommand.DELETE);
		}
		else
		{
			_AddItem(items, ConnectionTreeCommand.RENAME);
			_AddItem(items, ConnectionTreeCommand.DELETE);
		}

		if(connection)
		{
			items.Add(new ToolStripSeparator());
			_AddItem(items, ConnectionTreeCommand.EDIT);
		}
		return _RaiseMenuOpening(n.Item, items);
	}


	/// <summary>Renames a connection file on disk.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="name">New name, without directory; the extension of the file is kept.</param>
	/// <returns>Returns TRUE if the file has been renamed, otherwise returns FALSE; the error has been shown.</returns>
	internal bool _RenameFile(ConnectionFile file, string name)
	{
		if(_Manager is null) { return false; }

		string ext = Path.GetExtension(file.Path);
		if((ext.Length > 0) && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) { name = name[..^ext.Length].TrimEnd(); }
		if(name == file.Name) { return false; }

		if((name.Length == 0) || (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) || name.EndsWith('.'))
		{
			_ShowError("dbclient:error.filename".LookUp("\"$name\" is not a valid file name.", ("name", name)));
			return false;
		}

		try
		{
			_Manager.MoveFile(file, Path.Combine(Path.GetDirectoryName(file.Path) ?? string.Empty, name + ext));
			return true;
		}
		catch(Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
		{
			_ShowError("dbclient:error.rename".LookUp("The connection file \"$file\" could not be renamed: $message",
													  ("file", file.Path), ("message", ex.Message)));
			return false;
		}
	}


	/// <summary>Gets the drop target for a node and a relative position on it.</summary>
	/// <param name="source">Dragged node.</param>
	/// <param name="hit">Node under the mouse.</param>
	/// <param name="y">Vertical position on the node, from 0 (top) to 1 (bottom).</param>
	/// <returns>Returns the target node and the position.</returns>
	internal (_ConnectionNode? Target, _DropPosition Position) _GetDropTarget(_ConnectionNode source, _ConnectionNode hit, double y)
	{
		if(source.IsFileNode)
		{
			while(hit.Parent is _ConnectionNode p) { hit = p; }
			if(hit == source) { return (null, _DropPosition.NONE); }

			return (hit, ((y < 0.5) ? _DropPosition.BEFORE : _DropPosition.AFTER));
		}

		if(hit == source) { return (null, _DropPosition.NONE); }
		for(TreeNode? i = hit.Parent; i is not null; i = i.Parent)
		{
			if(i == source) { return (null, _DropPosition.NONE); }
		}

		if(hit.IsFileNode) { return ((hit.File.IsLocked || (hit.Folder is null)) ? (null, _DropPosition.NONE) : (hit, _DropPosition.INTO)); }
		if(hit.Item is ConnectionFolder)
		{
			if(y < 0.25) { return (hit, _DropPosition.BEFORE); }
			return ((y > 0.75) ? (hit, _DropPosition.AFTER) : (hit, _DropPosition.INTO));
		}
		return (hit, ((y < 0.5) ? _DropPosition.BEFORE : _DropPosition.AFTER));
	}


	/// <summary>Moves a dragged node to a drop target.</summary>
	/// <param name="source">Dragged node.</param>
	/// <param name="target">Target node.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the files that have to be saved.</returns>
	internal IReadOnlyList<ConnectionFile> _Move(_ConnectionNode source, _ConnectionNode target, _DropPosition position)
	{
		if(position == _DropPosition.NONE) { return []; }

		if(source.IsFileNode)
		{
			if(_Manager is null) { return []; }

			int from = source.Index;
			int to = (target.Index + ((position == _DropPosition.AFTER) ? 1 : 0));
			if(from < to) { to--; }

			_Manager.Move(source.File, to);
			return [];
		}

		IConnectionItem item = (IConnectionItem) source.Item;
		ConnectionFile sourceFile = source.File;
		ConnectionFolder? folder;
		int index;

		if(position == _DropPosition.INTO)
		{
			folder = target.Folder;
			if(folder is null) { return []; }
			index = folder.Items.Count;
		}
		else
		{
			IConnectionItem t = (IConnectionItem) target.Item;
			folder = t.Parent;
			if(folder is null) { return []; }

			index = (folder.Items.ToList().IndexOf(t) + ((position == _DropPosition.AFTER) ? 1 : 0));
			if((item.Parent == folder) && (folder.Items.ToList().IndexOf(item) < index)) { index--; }
		}

		ConnectionFile targetFile = folder.File;
		folder.Move(item, index);
		if(targetFile != sourceFile) { _AdjustToFile(item, targetFile); }

		return ((targetFile == sourceFile) ? [sourceFile] : [sourceFile, targetFile]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a connection is activated by double-click, Enter or <see cref="ConnectionTreeCommand.CONNECT"/>.</summary>
	[Category("Action")]
	[Description("Occurs when a connection is activated by double-click or Enter.")]
	public event EventHandler<ConnectionTreeProviderEventArgs>? ProviderActivated;


	/// <summary>Occurs before connections are deleted or files are closed, locked or decrypted.</summary>
	[Category("Action")]
	[Description("Occurs before connections are deleted or files are closed, locked or decrypted.")]
	public event EventHandler<ConnectionTreeRemovingEventArgs>? ItemRemoving;


	/// <summary>Occurs when the default context menu opens; handlers add their own entries.</summary>
	[Category("Action")]
	[Description("Occurs when the default context menu opens; handlers add their own entries.")]
	public event EventHandler<ConnectionTreeMenuEventArgs>? MenuOpening;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the connection manager.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ConnectionManager? Manager
	{
		get { return _Manager; }
		set
		{
			if(value == _Manager) { return; }

			if(_Manager is not null) { _Manager.FilesChanged -= _Manager_FilesChanged; }
			_Manager = value;
			if(_Manager is not null) { _Manager.FilesChanged += _Manager_FilesChanged; }

			_Refresh();
		}
	}


	/// <summary>Gets or sets the keys of the expanded files and folders, to show them expanded again in a later session.</summary>
	/// <remarks><para>A key is the path of a file, or the path of a file and the names of its folders separated by <c>|</c>.</para>
	///          <para>Keys that are set are restored when their file is shown and not locked; the nodes of locked files stay collapsed
	///          until the file is unlocked, and their keys are kept in the value, so they are not lost before the password has been
	///          entered.</para></remarks>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public IReadOnlyList<string> ExpandedKeys
	{
		get
		{
			List<string> rval = [];
			_CollectKeys(Nodes, rval);
			IReadOnlyList<ConnectionFile> locked = (_Manager?.Files ?? []).Where(m => m.IsLocked).ToList();
			rval.AddRange(_PendingExpanded.Where(m => locked.Any(n => _BelongsTo(m, n)) && (!rval.Contains(m, StringComparer.OrdinalIgnoreCase))));
			return rval;
		}
		set
		{
			ArgumentNullException.ThrowIfNull(value);

			_PendingExpanded.Clear();
			_PendingExpanded.UnionWith(value.Where(m => !string.IsNullOrEmpty(m)));
			_RequestRefresh();
		}
	}


	/// <summary>Gets or sets if the default context menu is used.</summary>
	/// <remarks>The default context menu is shown only if no <see cref="Control.ContextMenuStrip"/> is set.</remarks>
	[Category("Behavior")]
	[Description("Determines if the default context menu with the connection commands is used.")]
	[DefaultValue(true)]
	public bool UseDefaultContextMenu
	{
		get { return _UseDefaultContextMenu; }
		set
		{
			_UseDefaultContextMenu = value;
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


	/// <summary>Gets the selected item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an <see cref="IDbProvider"/>;
	///          NULL if nothing is selected.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public object? SelectedItem
	{
		get { return _Selected?.Item; }
	}


	/// <summary>Gets the selected connection, NULL if no connection is selected.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public IDbProvider? SelectedProvider
	{
		get { return (_Selected?.Item as IDbProvider); }
	}


	/// <summary>Gets the connection file of the selected item, NULL if nothing is selected.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ConnectionFile? SelectedFile
	{
		get { return _Selected?.File; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a command can be executed for the current selection.</summary>
	/// <param name="command">Command.</param>
	/// <returns>Returns TRUE if the command can be executed, otherwise returns FALSE.</returns>
	public bool CanExecute(ConnectionTreeCommand command)
	{
		_ConnectionNode? n = _Selected;
		ConnectionFile? f = n?.File;
		bool types = DbProviders.All.Any(m => m.IsAvailable);

		return command switch
		{
			ConnectionTreeCommand.CONNECT or ConnectionTreeCommand.CONNECT_NEW_WINDOW => (n?.Item is IDbProvider),
			ConnectionTreeCommand.NEW_CONNECTION => (types && (n is not null)),
			ConnectionTreeCommand.NEW_FOLDER => (n is not null),
			ConnectionTreeCommand.EDIT => ((n?.Item is IDbProvider p) && p.Descriptor.IsAvailable),
			ConnectionTreeCommand.RENAME => (LabelEdit && _IsRenamable(n)),
			ConnectionTreeCommand.DELETE => (n?.Item is ConnectionFolder or IDbProvider),
			ConnectionTreeCommand.NEW_FILE or ConnectionTreeCommand.OPEN_FILE => (_Manager is not null),
			ConnectionTreeCommand.CLOSE_FILE => ((f is not null) && (_Manager is not null)),
			ConnectionTreeCommand.SET_SECRET => ((f is not null) && (!f.IsLocked)),
			ConnectionTreeCommand.REMOVE_SECRET => ((f is not null) && f.IsEncrypted && (!f.IsLocked)),
			ConnectionTreeCommand.LOCK => ((f is not null) && f.IsEncrypted && (!f.IsLocked) && (!f.IsModified)),
			_ => false
		};
	}


	/// <summary>Executes a command for the current selection.</summary>
	/// <param name="command">Command.</param>
	/// <returns>Returns a task that completes when the command has been executed and the files have been saved.</returns>
	/// <remarks>Commands that cannot be executed (<see cref="CanExecute"/>) are ignored. Dialogs are shown modally; errors are
	///          shown in message boxes.</remarks>
	public async Task ExecuteAsync(ConnectionTreeCommand command)
	{
		if(!CanExecute(command)) { return; }

		switch(command)
		{
			case ConnectionTreeCommand.CONNECT: OnProviderActivated(new((IDbProvider) _Selected!.Item)); break;
			case ConnectionTreeCommand.CONNECT_NEW_WINDOW: OnProviderActivated(new((IDbProvider) _Selected!.Item, true)); break;
			case ConnectionTreeCommand.NEW_CONNECTION: await _NewConnectionAsync(); break;
			case ConnectionTreeCommand.NEW_FOLDER: await _NewFolderAsync(); break;
			case ConnectionTreeCommand.EDIT: await _EditAsync(); break;
			case ConnectionTreeCommand.RENAME:
				_Selected!.EnsureVisible();
				_Selected.BeginEdit();
				break;
			case ConnectionTreeCommand.DELETE: await _DeleteAsync(); break;
			case ConnectionTreeCommand.NEW_FILE: await _NewFileAsync(); break;
			case ConnectionTreeCommand.OPEN_FILE: await _OpenFilesAsync(); break;
			case ConnectionTreeCommand.CLOSE_FILE: _CloseFile(); break;
			case ConnectionTreeCommand.SET_SECRET: await _SetSecretAsync(); break;
			case ConnectionTreeCommand.REMOVE_SECRET: await _RemoveSecretAsync(); break;
			case ConnectionTreeCommand.LOCK: _Lock(); break;
		}
	}


	/// <summary>Opens a connection file and adds it to the list after the selected file.</summary>
	/// <param name="path">File path.</param>
	/// <returns>Returns the file, NULL if it could not be opened; the error has been shown.</returns>
	/// <remarks>A file that is already in the list is selected.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when no <see cref="Manager"/> is set.</exception>
	public async Task<ConnectionFile?> OpenFileAsync(string path)
	{
		ArgumentException.ThrowIfNullOrEmpty(path);
		if(_Manager is null) { throw new InvalidOperationException("No connection manager is set."); }

		string full = Path.GetFullPath(path);
		ConnectionFile? rval = _Manager.Files.FirstOrDefault(m => string.Equals(m.Path, full, StringComparison.OrdinalIgnoreCase));

		if(rval is null)
		{
			try
			{
				rval = await ConnectionFile.LoadAsync(full);
			}
			catch(Exception ex)
			{
				_ShowError("dbclient:error.open".LookUp("The connection file \"$file\" could not be opened: $message",
														("file", full), ("message", ex.Message)));
				return null;
			}
			_Manager.Add(rval, _GetFileIndex());
		}

		SelectItem(rval);
		return rval;
	}


	/// <summary>Asks for the password of a locked connection file and unlocks it.</summary>
	/// <param name="file">Connection file.</param>
	/// <returns>Returns TRUE if the file is unlocked, FALSE if the user has cancelled.</returns>
	public bool Unlock(ConnectionFile file)
	{
		ArgumentNullException.ThrowIfNull(file);
		if(!file.IsLocked) { return true; }

		bool rval = ConnectionSecretDialog.Unlock(_Owner, file);
		if(rval) { _Refresh(); }

		return rval;
	}


	/// <summary>Finds the node of an item.</summary>
	/// <param name="item">Item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an <see cref="IDbProvider"/>.</param>
	/// <returns>Returns the node, NULL if the item is not shown.</returns>
	public TreeNode? FindNode(object item)
	{
		ArgumentNullException.ThrowIfNull(item);

		foreach(TreeNode i in Nodes)
		{
			if((i is _ConnectionNode n) && (n.File == item)) { return n; }
		}
		return _FindNode(Nodes, item);

		static TreeNode? _FindNode(TreeNodeCollection nodes, object item)
		{
			foreach(TreeNode i in nodes)
			{
				if((i is _ConnectionNode n) && ReferenceEquals(n.Item, item)) { return n; }

				TreeNode? rval = _FindNode(i.Nodes, item);
				if(rval is not null) { return rval; }
			}
			return null;
		}
	}


	/// <summary>Selects the node of an item.</summary>
	/// <param name="item">Item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an <see cref="IDbProvider"/>.</param>
	/// <returns>Returns TRUE if the item has been selected, FALSE if it is not shown.</returns>
	public bool SelectItem(object item)
	{
		TreeNode? n = FindNode(item);
		if(n is null) { return false; }

		SelectedNode = n;
		n.EnsureVisible();
		return true;
	}


	/// <summary>Updates all nodes, for example after names or types of connections have been changed elsewhere.</summary>
	public void RefreshItems()
	{
		_Refresh();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the FilesChanged event of the connection manager.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Manager_FilesChanged(object? sender, EventArgs e)
	{
		_RequestRefresh();
	}


	/// <summary>Handles the Changed event of a connection file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _File_Changed(object? sender, EventArgs e)
	{
		_RequestRefresh();
	}


	/// <summary>Handles the Opening event of the default context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_Opening(object? sender, CancelEventArgs e)
	{
		_FillMenu();
		e.Cancel = (_Menu.Items.Count == 0);
	}


	/// <summary>Handles the Click event of an item of the default context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuItem_Click(object? sender, EventArgs e)
	{
		if((sender as ToolStripItem)?.Tag is ConnectionTreeCommand c) { await ExecuteAsync(c); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] TreeView                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnBeforeExpand(TreeViewCancelEventArgs e)
	{
		if((e.Node is _ConnectionNode n) && (n.Item is ConnectionFile f) && f.IsLocked && (!_Refreshing))
		{
			e.Cancel = true;
			BeginInvoke(() =>
			{
				if(Unlock(f)) { FindNode(f)?.Expand(); }
			});
			return;
		}
		base.OnBeforeExpand(e);
	}


	/// <inheritdoc/>
	protected override void OnBeforeLabelEdit(NodeLabelEditEventArgs e)
	{
		if(!_IsRenamable(e.Node as _ConnectionNode))
		{
			e.CancelEdit = true;
			return;
		}
		base.OnBeforeLabelEdit(e);
	}


	/// <inheritdoc/>
	protected override async void OnAfterLabelEdit(NodeLabelEditEventArgs e)
	{
		base.OnAfterLabelEdit(e);
		if(e.CancelEdit || (e.Label is null) || (e.Node is not _ConnectionNode n)) { return; }

		string name = e.Label.Trim();
		if(name.Length == 0)
		{
			e.CancelEdit = true;
			return;
		}

		switch(n.Item)
		{
			case ConnectionFile f:
				e.CancelEdit = true;
				if(_RenameFile(f, name)) { n.Text = f.Name; }
				return;
			case ConnectionFolder d:
				d.Name = name;
				break;
			case IDbProvider p:
				p.Name = name;
				break;
			default: return;
		}

		if(name != e.Label)
		{
			e.CancelEdit = true;
			n.Text = name;
		}
		await _SaveAsync(n.File);
	}


	/// <inheritdoc/>
	/// <remarks>The item of the selected node is remembered, see <see cref="_CheckSelection"/>.</remarks>
	protected override void OnAfterSelect(TreeViewEventArgs e)
	{
		_ReportedItem = _Selected?.Item;
		base.OnAfterSelect(e);
	}


	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if(e.Handled) { return; }

		ConnectionTreeCommand? c = e.KeyData switch
		{
			Keys.F2 => ConnectionTreeCommand.RENAME,
			Keys.Delete => ConnectionTreeCommand.DELETE,
			Keys.Enter => ConnectionTreeCommand.CONNECT,
			(Keys.Control | Keys.Enter) => ConnectionTreeCommand.CONNECT_NEW_WINDOW,
			(Keys.Alt | Keys.Enter) => ConnectionTreeCommand.EDIT,
			_ => null
		};
		if((c is null) || (!CanExecute(c.Value))) { return; }

		e.Handled = e.SuppressKeyPress = true;
		ExecuteAsync(c.Value).Forget();
	}


	/// <inheritdoc/>
	protected override void OnMouseDown(MouseEventArgs e)
	{
		if(e.Button == MouseButtons.Right)
		{
			TreeNode? n = GetNodeAt(e.Location);
			SelectedNode = n;
		}
		base.OnMouseDown(e);
	}


	/// <inheritdoc/>
	/// <remarks>A double-click on a connection raises <see cref="ProviderActivated"/>, with Ctrl for a new window.</remarks>
	protected override void OnNodeMouseDoubleClick(TreeNodeMouseClickEventArgs e)
	{
		base.OnNodeMouseDoubleClick(e);
		if((e.Button == MouseButtons.Left) && (e.Node is _ConnectionNode n) && (n.Item is IDbProvider p))
		{
			OnProviderActivated(new(p, (ModifierKeys & Keys.Control) == Keys.Control));
		}
	}


	/// <inheritdoc/>
	protected override void OnItemDrag(ItemDragEventArgs e)
	{
		base.OnItemDrag(e);
		if((e.Button != MouseButtons.Left) || (e.Item is not _ConnectionNode n)) { return; }

		SelectedNode = n;
		_DragNode = n;
		try
		{
			DoDragDrop(new DataObject(typeof(_ConnectionNode).FullName!, n.Text), DragDropEffects.Move);
		}
		finally { _DragNode = null; }
		_ShowDropMark(null, _DropPosition.NONE);
	}


	/// <inheritdoc/>
	protected override void OnDragOver(DragEventArgs e)
	{
		base.OnDragOver(e);

		_ConnectionNode? source = _GetDragged(e.Data);
		if(source is null)
		{
			e.Effect = DragDropEffects.None;
			return;
		}

		Point pt = PointToClient(new(e.X, e.Y));
		_AutoScroll(pt);

		(_ConnectionNode? target, _DropPosition pos) = _GetDropTarget(source, pt);
		e.Effect = ((target is null) ? DragDropEffects.None : DragDropEffects.Move);
		_ShowDropMark(target, pos);
	}


	/// <inheritdoc/>
	protected override void OnDragLeave(EventArgs e)
	{
		base.OnDragLeave(e);
		_ShowDropMark(null, _DropPosition.NONE);
	}


	/// <inheritdoc/>
	protected override async void OnDragDrop(DragEventArgs e)
	{
		base.OnDragDrop(e);
		_ShowDropMark(null, _DropPosition.NONE);

		_ConnectionNode? source = _GetDragged(e.Data);
		if(source is null) { return; }

		(_ConnectionNode? target, _DropPosition pos) = _GetDropTarget(source, PointToClient(new(e.X, e.Y)));
		if(target is null) { return; }

		object item = (source.IsFileNode ? source.File : source.Item);
		IReadOnlyList<ConnectionFile> files;
		try
		{
			files = _Move(source, target, pos);
		}
		catch(InvalidOperationException ex)
		{
			_ShowError(ex.Message);
			return;
		}

		foreach(ConnectionFile i in files) { await _SaveAsync(i); }
		SelectItem(item);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Shows the default context menu if no other context menu is set.</remarks>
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
		base.WndProc(ref m);
	}


	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		_Refresh();
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			if(_Manager is not null) { _Manager.FilesChanged -= _Manager_FilesChanged; }
			_Manager = null;
			foreach(ConnectionFile i in _Files) { i.Changed -= _File_Changed; }
			_Files.Clear();

			_Images.Dispose();
			_Menu.Dispose();
			_SaveLock.Dispose();
		}
		base.Dispose(disposing);
	}
}
