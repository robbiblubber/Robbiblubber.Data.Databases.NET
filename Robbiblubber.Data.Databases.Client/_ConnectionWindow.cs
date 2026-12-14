namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the connection dialog.</summary>
/// <remarks><para>The dialog is opened from a SQL window and shows the connection tree with the connection files of the
///          application; connections, folders and files can be managed with its menus as in the tree.</para>
///          <para>Activating a connection (double-click, Enter, Connect &gt; Connect or the button Connect) connects the SQL window to
///          it; Connect in New Window (Ctrl+Enter, Ctrl+double-click) opens a new SQL window for it instead. In both cases the SQL window works with its
///          own clone of the connection.</para>
///          <para>Connect &gt; Open in Shell starts the shell (rqsh) with the selected connection; the dialog stays open.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class _ConnectionWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Image resources of the tree commands, for the menus and the context menu of the tree.</summary>
	private static readonly Dictionary<ConnectionTreeCommand, string> _Images = new()
	{
		[ConnectionTreeCommand.CONNECT] = "_MenuConnectConnect", [ConnectionTreeCommand.CONNECT_NEW_WINDOW] = "_MenuFileConnections",
		[ConnectionTreeCommand.NEW_FILE] = "_MenuObjectNew", [ConnectionTreeCommand.NEW_CONNECTION] = "_MenuFileNewConnection",
		[ConnectionTreeCommand.NEW_FOLDER] = "_MenuFileNewFolder", [ConnectionTreeCommand.OPEN_FILE] = "_MenuFileOpenFile",
		[ConnectionTreeCommand.CLOSE_FILE] = "_MenuFileCloseFile", [ConnectionTreeCommand.SET_SECRET] = "_MenuFileSetPassword",
		[ConnectionTreeCommand.REMOVE_SECRET] = "_MenuFileRemovePassword", [ConnectionTreeCommand.LOCK] = "_MenuFileLock",
		[ConnectionTreeCommand.RENAME] = "_MenuObjectRename", [ConnectionTreeCommand.DELETE] = "_MenuEditDelete",
		[ConnectionTreeCommand.EDIT] = "_MenuObjectProperties"
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Item selected when the dialog is shown, NULL if none.</summary>
	private readonly object? _Selection;

	/// <summary>Menu items and the tree commands they execute.</summary>
	private readonly Dictionary<ToolStripMenuItem, ConnectionTreeCommand> _Commands = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>This constructor is used by the designer.</remarks>
	public _ConnectionWindow(): this(null)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="selection">Item selected when the dialog is shown: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/>
	///                         or an <see cref="IDbProvider"/>, NULL if none.</param>
	public _ConnectionWindow(object? selection)
	{
		InitializeComponent();
		if(LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;

		Icon = _Program._Icon;
		_Selection = selection;
		_Layout.ConfigFile = _Settings._LayoutFileName;

		_Commands.Add(_MenuFileNewFile, ConnectionTreeCommand.NEW_FILE);
		_Commands.Add(_MenuFileNewConnection, ConnectionTreeCommand.NEW_CONNECTION);
		_Commands.Add(_MenuFileNewFolder, ConnectionTreeCommand.NEW_FOLDER);
		_Commands.Add(_MenuFileOpenFile, ConnectionTreeCommand.OPEN_FILE);
		_Commands.Add(_MenuFileCloseFile, ConnectionTreeCommand.CLOSE_FILE);
		_Commands.Add(_MenuFileSetSecret, ConnectionTreeCommand.SET_SECRET);
		_Commands.Add(_MenuFileRemoveSecret, ConnectionTreeCommand.REMOVE_SECRET);
		_Commands.Add(_MenuFileLock, ConnectionTreeCommand.LOCK);
		_Commands.Add(_MenuEditRename, ConnectionTreeCommand.RENAME);
		_Commands.Add(_MenuEditDelete, ConnectionTreeCommand.DELETE);
		_Commands.Add(_MenuEditProperties, ConnectionTreeCommand.EDIT);
		_Commands.Add(_MenuConnectConnect, ConnectionTreeCommand.CONNECT);
		_Commands.Add(_MenuConnectNewWindow, ConnectionTreeCommand.CONNECT_NEW_WINDOW);
		foreach(ToolStripMenuItem i in _Commands.Keys) { i.Click += _MenuCommand_Click; }

		foreach((ToolStripMenuItem item, ConnectionTreeCommand command) in _Commands) { _DarkImages._Set(item, _Images[command]); }
		_DarkImages._Set(_MenuFileNew, "_MenuObjectNew");
		_DarkImages._Set(_MenuConnectShell, "_MenuToolsShell");
		_DarkImages._Set(_MenuHelpShowHelp, "_MenuHelpShowHelp");

		_Tree.ExpandedKeys = _Settings._ConnectionsExpanded;
		_Tree.Manager = _Program._Connections;
		FormClosed += _ConnectionWindow_FormClosed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the connection that has been chosen, NULL if the dialog has been cancelled.</summary>
	internal IDbProvider? _Result
	{
		get; private set;
	}


	/// <summary>Gets if the connection is to be opened in a new SQL window.</summary>
	internal bool _NewWindow
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Closes the dialog with a connection.</summary>
	/// <param name="connection">Connection, NULL for the selected connection.</param>
	/// <param name="newWindow">Determines if the connection is to be opened in a new SQL window.</param>
	/// <remarks>Nothing happens if no connection is selected.</remarks>
	private void _Accept(IDbProvider? connection, bool newWindow)
	{
		connection ??= _Tree.SelectedProvider;
		if(connection is null) return;

		_Result = connection;
		_NewWindow = newWindow;
		DialogResult = DialogResult.OK;
	}


	/// <summary>Enables the buttons: they need a selected connection.</summary>
	private void _UpdateButtons()
	{
		_ButtonConnect.Enabled = _ButtonConnectNew.Enabled = (_Tree.SelectedProvider is not null);
		_ButtonProperties.Enabled = _Tree.CanExecute(ConnectionTreeCommand.EDIT);
	}


	/// <summary>Enables the menu items of the tree commands; a submenu is enabled if one of its items is enabled.</summary>
	/// <param name="menu">Menu.</param>
	private void _UpdateCommands(ToolStripMenuItem menu)
	{
		foreach(ToolStripItem i in menu.DropDownItems)
		{
			if(i is not ToolStripMenuItem m) continue;

			if(_Commands.TryGetValue(m, out ConnectionTreeCommand c))
			{
				m.Enabled = _Tree.CanExecute(c);
			}
			else if(m.HasDropDownItems)
			{
				_UpdateCommands(m);
				m.Enabled = m.DropDownItems.Cast<ToolStripItem>().Any(n => n.Enabled);
			}
		}
	}


	/// <summary>Enables all menu items of the tree commands, so that their shortcuts work.</summary>
	/// <param name="menu">Menu.</param>
	/// <remarks>A command that cannot be executed does nothing.</remarks>
	private static void _EnableCommands(ToolStripMenuItem menu)
	{
		foreach(ToolStripItem i in menu.DropDownItems)
		{
			i.Enabled = true;
			if(i is ToolStripMenuItem m) { _EnableCommands(m); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Dialog loaded: the item is selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ConnectionWindow_Load(object? sender, EventArgs e)
	{
		if(DesignMode) return;

		if(_Selection is not null) { _Tree.SelectItem(_Selection); }
		_UpdateButtons();
		_Tree.Focus();
	}


	/// <summary>Dialog closed: the expanded files and folders are saved.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ConnectionWindow_FormClosed(object? sender, FormClosedEventArgs e)
	{
		if(DesignMode) return;

		List<string> keys = _Tree.ExpandedKeys.ToList();
		if(keys.SequenceEqual(_Settings._ConnectionsExpanded)) { return; }

		_Settings._ConnectionsExpanded.Clear();
		_Settings._ConnectionsExpanded.AddRange(keys);
		_Settings._Save();
	}


	/// <summary>Selection in the tree changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Tree_AfterSelect(object? sender, TreeViewEventArgs e)
	{
		_UpdateButtons();
	}


	/// <summary>Menu with tree commands opening.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuCommands_DropDownOpening(object? sender, EventArgs e)
	{
		if(sender is ToolStripMenuItem m) { _UpdateCommands(m); }
		_MenuConnectShell.Enabled = (_Tree.SelectedProvider is not null);
	}


	/// <summary>Menu with tree commands closed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuCommands_DropDownClosed(object? sender, EventArgs e)
	{
		if(sender is ToolStripMenuItem m) { _EnableCommands(m); }
	}


	/// <summary>Connect &gt; Open in Shell: starts the shell with the selected connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuConnectShell_Click(object? sender, EventArgs e)
	{
		if(_Tree.SelectedProvider is IDbProvider connection) { _Shell._Start(this, connection, null, SqlTransactionMode.AUTO_COMMIT); }
	}


	/// <summary>Menu item with a tree command clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuCommand_Click(object? sender, EventArgs e)
	{
		if((sender is not ToolStripMenuItem m) || (!_Commands.TryGetValue(m, out ConnectionTreeCommand c))) return;
		if(!_Tree.CanExecute(c)) return;

		await _Tree.ExecuteAsync(c);
		if(IsDisposed || (DialogResult != DialogResult.None)) return;

		_UpdateButtons();
		_Tree.Focus();
	}


	/// <summary>Connection activated: the SQL window is connected to it, or a new window is opened for it (Ctrl+Enter, Ctrl+double-click).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Tree_ProviderActivated(object? sender, ConnectionTreeProviderEventArgs e)
	{
		_Accept(e.Provider, e.NewWindow);
	}


	/// <summary>Context menu of the tree opening: the items get the images of the main menu, "Open in Shell" is inserted after the
	///          connect commands of a connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Tree_MenuOpening(object? sender, ConnectionTreeMenuEventArgs e)
	{
		foreach(ToolStripMenuItem i in e.Items.OfType<ToolStripMenuItem>())
		{
			if((i.Tag is ConnectionTreeCommand c) && _Images.TryGetValue(c, out string? image)) { _DarkImages._Set(i, image); }
			else if(i.DropDownItems.Cast<ToolStripItem>().Any(m => m.Tag is ConnectionTreeCommand.NEW_CONNECTION)) { _DarkImages._Set(i, "_MenuObjectNew"); }

			foreach(ToolStripItem j in i.DropDownItems)
			{
				if((j.Tag is ConnectionTreeCommand d) && _Images.TryGetValue(d, out string? sub)) { _DarkImages._Set(j, sub); }
			}
		}
		if(e.Provider is not IDbProvider connection) return;

		ToolStripMenuItem shell = _DarkImages._Set(new ToolStripMenuItem("rqoon:shell.contextmenu".LookUp("Open in Shell")), "_MenuToolsShell");
		shell.Click += (s, a) => _Shell._Start(this, connection, null, SqlTransactionMode.AUTO_COMMIT);

		ToolStripItem? after = e.Items.Cast<ToolStripItem>().FirstOrDefault(m => m.Tag is ConnectionTreeCommand.CONNECT_NEW_WINDOW);
		e.Items.Insert(((after is null) ? 0 : (e.Items.IndexOf(after) + 1)), shell);
	}


	/// <summary>Help &gt; Show Help.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelpShowHelp_Click(object? sender, EventArgs e)
	{
		_Help._Show(this, _Help._CONNECTIONS_PAGE);
	}


	/// <summary>Button Properties clicked: the connection editor of the selected connection is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonProperties_Click(object? sender, EventArgs e)
	{
		if(!_Tree.CanExecute(ConnectionTreeCommand.EDIT)) return;

		await _Tree.ExecuteAsync(ConnectionTreeCommand.EDIT);
		if(IsDisposed || (DialogResult != DialogResult.None)) return;

		_UpdateButtons();
		_Tree.Focus();
	}


	/// <summary>Button Connect clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonConnect_Click(object? sender, EventArgs e)
	{
		_Accept(null, false);
	}


	/// <summary>Button In New Window clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonConnectNew_Click(object? sender, EventArgs e)
	{
		_Accept(null, true);
	}
}
