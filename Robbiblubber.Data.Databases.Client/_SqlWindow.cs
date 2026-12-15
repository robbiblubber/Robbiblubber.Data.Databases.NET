namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.History;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;

using Timer = System.Windows.Forms.Timer;



/// <summary>This class implements the SQL window.</summary>
/// <remarks><para>Every SQL window works with one connection. The explorer works with a clone of it (<see cref="IDbProvider.Clone"/>),
///          every script tab with a clone of its own: the tabs have their own connections and transactions, and share the
///          identifier and with it the history with the connection. The window connects when it is shown, a tab when a script is
///          executed in it; closing the window disconnects all of them.</para>
///          <para>A window can have no connection. File &gt; Connections opens the connection dialog, which connects the window to
///          another saved connection or opens a new window for it; File &gt; Connect connects it to a connection that is not
///          saved.</para>
///          <para>The window shows the catalog explorer of its connection on the left, the SQL editor and the results on the right.
///          Query &gt; Execute (F5) executes the selection or the whole text, Query &gt; Execute Statement (Ctrl+Enter) the
///          statement at the cursor; View &gt; Refresh Explorer (Ctrl+F5) refreshes the explorer. Activating a catalog item with
///          data executes its query, activating another item inserts its name into the editor.</para>
///          <para>Executing a script while the window is disconnected reconnects it, after asking unless the setting "Reconnect
///          automatically on execute" is on. Query &gt; Stop on Error (saved) determines if a script stops at the first error.
///          Executing does not take the focus from the editor.</para>
///          <para>A tab starts in auto-commit mode; Query &gt; Auto-Commit switches the selected tab to manual transactions. Before
///          a tab or the window is closed, disconnected or connected to another connection, running scripts are cancelled and
///          uncommitted changes are committed or rolled back, on request.</para>
///          <para>The definition (DDL) of the item selected in the explorer is shown in the definition tab of the results of the
///          selected tab; View &gt; Pin Definition pins it. The context menu of the explorer shows the definition or copies it into the editor.</para>
///          <para>The window has several scripts in tabs (File &gt; New Tab, Close Tab; Ctrl+Tab and Ctrl+Shift+Tab switch between
///          them). Every tab has its own editor and its own results; the results of the selected tab are shown below the tabs. A
///          script can be opened from and saved to a file (File &gt; Open, Save, Save As, Recent Files); opening a script uses a new
///          tab, or the selected tab if it is empty and has no file. A script that is open already is shown in its tab, also in
///          another window. The tab and the title show the file name, or "Script n", marked with <c>*</c> while the script has
///          unsaved changes; a script without a file has unsaved changes while it is not empty. Closing the last tab opens a new
///          empty tab.</para>
///          <para>Before tabs, the window or all windows (File &gt; Exit) are closed, the user is asked first to cancel running
///          scripts, then to commit or roll back uncommitted changes, then to save unsaved changes (depending on the setting
///          "Ask to save changes before closing"); each question covers all the tabs concerned.</para>
///          <para>Every tab can run one script at a time; scripts in different tabs run at the same time.</para>
///          <para>The statements executed in the tabs are recorded in the history of the connection, according to its history mode;
///          statements executed from the explorer are not. The history tab, right of the script tabs, shows the history
///          (View &gt; History shows and hides it); new script tabs are added left of it.</para>
///          <para>The status bar starts with the icons of the connection state of the window and the transaction mode of the
///          selected tab, followed by their texts; an open connection shows no text. The transaction modes are auto-commit, manual commit, and manual commit with
///          uncommitted changes.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class _SqlWindow: Form, _ISearchWindow
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Interval of the elapsed time in the status bar while a script is running, in milliseconds.</summary>
	private const int _RUN_INTERVAL = 250;

	/// <summary>Delay before the definition of the selected catalog item is loaded, in milliseconds.</summary>
	private const int _DEFINITION_DELAY = 150;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Status image of an open connection.</summary>
	private static readonly Image _ImageConnected = Properties.Resources._StateConnected;

	/// <summary>Status image of a connection that is being opened.</summary>
	private static readonly Image _ImageConnecting = Properties.Resources._StateConnecting;

	/// <summary>Status image of a closed or lost connection, or of a window without a connection.</summary>
	private static readonly Image _ImageDisconnected = Properties.Resources._StateDisconnected;

	/// <summary>Status image of auto-commit mode.</summary>
	private static readonly Image _ImageAutoCommit = Properties.Resources._StateAutoCommit;

	/// <summary>Status image of manual commit mode without uncommitted changes.</summary>
	private static readonly Image _ImageManual = Properties.Resources._StateManual;

	/// <summary>Status image of uncommitted changes.</summary>
	private static readonly Image _ImageChanges = Properties.Resources._StateChanges;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Window the window was opened from.</summary>
	private readonly Form? _Opener;

	/// <summary>Catalog cache of the editors for auto completion, NULL while the window is not connected.</summary>
	private SqlCatalogCache? _CatalogCache = null;

	/// <summary>Determines if the window is closing and waits for the connection to be closed.</summary>
	private bool _Closing = false;

	/// <summary>Menu commands of the plug-ins, NULL if there are none.</summary>
	private _PlugInMenus? _PlugInMenuCommands = null;

	/// <summary>Panels of the plug-ins, NULL if there are none.</summary>
	private _PlugInPanels? _PanelManager = null;

	/// <summary>Tabs of the sidebar: the explorer and the docked panels that are shown there; hidden while there are no panels.</summary>
	private readonly _ScriptTabControl _SidebarTabs = new() { Dock = DockStyle.Fill, Visible = false, _IsSidebar = true };

	/// <summary>Tab of the explorer in the sidebar.</summary>
	private readonly TabPage _ExplorerPage = new() { Name = "_ExplorerPage", Padding = new Padding(0), UseVisualStyleBackColor = true };

	/// <summary>View &gt; Sidebar on the Right.</summary>
	private readonly ToolStripMenuItem _MenuViewSidebarRight = new() { Name = "_MenuViewSidebarRight" };

	/// <summary>Determines if the explorer is shown.</summary>
	private bool _ExplorerVisible = true;

	/// <summary>Determines if the sidebar is on the right.</summary>
	private bool _SidebarRight = false;

	/// <summary>Determines if the sidebar is being arranged; moves of the splitter are then not the user's.</summary>
	private bool _ArrangingSidebar = false;

	/// <summary>Determines if the connection has been released and the window can be closed.</summary>
	private bool _Released = false;

	/// <summary>Determines if the connection dialog is shown when the window has been loaded.</summary>
	private bool _ChooseOnLoad = false;

	/// <summary>Determines if the definition tab is brought to the front when the definition timer elapses, because the user has
	///          selected a catalog item.</summary>
	private bool _DefinitionActivate = false;

	/// <summary>Item selected in the connection dialog shown when the window has been loaded, NULL if none.</summary>
	private object? _ChooseSelection = null;

	/// <summary>Timer that shows the elapsed time while a script is running.</summary>
	private readonly Timer _RunTimer = new() { Interval = _RUN_INTERVAL };

	/// <summary>Timer that loads the definition of the selected catalog item after a short delay.</summary>
	private readonly Timer _DefinitionTimer = new() { Interval = _DEFINITION_DELAY };

	/// <summary>Timer that shows the elapsed time while a catalog action is running.</summary>
	private readonly Timer _ActionTimer = new() { Interval = _RUN_INTERVAL };

	/// <summary>Measures the time of the running catalog action.</summary>
	private readonly Stopwatch _ActionWatch = new();

	/// <summary>Changes of the connection made by explorer commands, for example attached databases.</summary>
	internal readonly _ConnectionChanges _ConnectionChanges = new();

	/// <summary>Text of the running catalog action, for example "Compact Database: shop.db".</summary>
	private string _ActionText = string.Empty;

	/// <summary>Tab whose results are shown, NULL if none.</summary>
	private _ScriptPage? _ShownPage = null;

	/// <summary>Script tabs in the order they have been selected, the selected tab last.</summary>
	private readonly List<_ScriptPage> _History = new();

	/// <summary>Control of the target of the last match, NULL if there has been no match.</summary>
	private object? _FindKey = null;

	/// <summary>Focus and selection after the last match; if they are unchanged, the next search continues after the match.</summary>
	private object? _FindState = null;

	/// <summary>Determines if a tab is being removed; changes of the selection are ignored meanwhile.</summary>
	private bool _RemovingPage = false;

	/// <summary>Determines if the user has already confirmed closing the window (File &gt; Exit), so that closing asks nothing.</summary>
	private bool _Confirmed = false;

	/// <summary>Bind variables of the window; all script tabs share them.</summary>
	private readonly SqlBindVariables _BindVariables = new();

	/// <summary>Bind variables tab.</summary>
	private readonly _BindVariablesPage _BindTab;

	/// <summary>History tab.</summary>
	private readonly _HistoryPage _HistoryTab = new();

	/// <summary>History of the connection, NULL if none is kept.</summary>
	private volatile SqlHistory? _StatementHistory = null;

	/// <summary>Favorites tab.</summary>
	private readonly _FavoritesPage _FavoritesTab = new();

	/// <summary>Favorites of the connection, NULL if none are available.</summary>
	private SqlFavorites? _StatementFavorites = null;

	/// <summary>List that recalls favorites and statements of the history in the editors (Ctrl+Alt+Space).</summary>
	private readonly _Recall _RecallList;

	/// <summary>Context menu of the run logs.</summary>
	private readonly ContextMenuStrip _LogMenu = new();

	/// <summary>Context menu of the result tables; it has the commands of plug-ins.</summary>
	private readonly ContextMenuStrip _TableMenu = new();

	/// <summary>Context menu of the SQL editors.</summary>
	private readonly ContextMenuStrip _EditorMenu = new();

	/// <summary>Items of the context menu of the SQL editors and the items of the main menu they stand for.</summary>
	private readonly Dictionary<ToolStripMenuItem, ToolStripMenuItem> _EditorMenuItems = new();

	/// <summary>"Edit Data" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuEdit = new();

	/// <summary>"Apply Changes" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuApply = new() { ShortcutKeyDisplayString = "Ctrl+S" };

	/// <summary>"Discard Changes" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuDiscard = new();

	/// <summary>"Show SQL" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuShowSql = new();

	/// <summary>"Add Row" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuAddRow = new() { ShortcutKeyDisplayString = "Ins" };

	/// <summary>"Delete Rows" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuDeleteRows = new() { ShortcutKeyDisplayString = "Del" };

	/// <summary>"Set NULL" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuSetNull = new() { ShortcutKeyDisplayString = "Ctrl+0" };

	/// <summary>"Revert" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuRevert = new();

	/// <summary>"Edit Value" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuEditValue = new() { ShortcutKeyDisplayString = "Shift+F2" };

	/// <summary>"Load from File" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuLoadValue = new();

	/// <summary>"Save to File" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuSaveValue = new();

	/// <summary>"Refresh Data" item of the context menu of the result tables.</summary>
	private readonly ToolStripMenuItem _TableMenuRefresh = new();

	/// <summary>Data &gt; Refresh Data.</summary>
	private readonly ToolStripMenuItem _MenuDataRefresh = new();

	/// <summary>Data &gt; Edit Value.</summary>
	private readonly ToolStripMenuItem _MenuDataEditValue = new() { ShortcutKeyDisplayString = "Shift+F2" };

	/// <summary>Data &gt; Load from File.</summary>
	private readonly ToolStripMenuItem _MenuDataLoadValue = new();

	/// <summary>Data &gt; Save to File.</summary>
	private readonly ToolStripMenuItem _MenuDataSaveValue = new();

	/// <summary>"Add to Favorites" item of the context menu of the run logs.</summary>
	private readonly ToolStripMenuItem _LogMenuFavorite = new();

	/// <summary>Table editors of the window (Edit Data…).</summary>
	private readonly List<_TableEditorWindow> _TableEditors = new();

	/// <summary>Recent scripts.</summary>
	private readonly RecentFileList _Recent = new() { ListName = "scripts", ShowNumbers = true, ShowClearItem = true, DisableWhenEmpty = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connection">Connection; the window works with a clone of it. NULL for a window without a connection.</param>
	/// <param name="opener">Window the new window is opened from, NULL if none.</param>
	public _SqlWindow(IDbProvider? connection, Form? opener)
	{
		InitializeComponent();
		_RecallList = new(this);
		_BindTab = new(_BindVariables);
		_PlugInWindow = new(this);
		if(LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;

		Icon = _Program._Icon;
		_Opener = opener;
		_Layout.ConfigFile = _Settings._LayoutFileName;

		_ExplorerVisible = _Settings._ShowExplorer;
		_SidebarRight = _Settings._SidebarRight;
		_Layout.SetSaveLayout(_SplitMain, false);
		_SplitMain.Panel2MinSize = _SplitMain.Panel1MinSize;
		_SplitMain.Panel1.Controls.Add(_SidebarTabs);
		_SplitMain.SplitterMoved += _SplitMain_SplitterMoved;
		_SidebarTabs._CloseRequested += _SidebarTabs_CloseRequested;
		_SidebarTabs._UndockRequested += _Tabs_UndockRequested;
		_SidebarTabs._MoveRequested += _Tabs_MoveRequested;
		_Tabs._MoveRequested += _Tabs_MoveRequested;
		_MenuViewSidebarRight.Click += _MenuViewSidebarRight_Click;
		_MenuView.DropDownItems.Insert((_MenuView.DropDownItems.IndexOf(_MenuViewExplorer) + 1), _MenuViewSidebarRight);
		_UpdateSidebarTexts();
		_ArrangeSidebar();
		_Explorer.ShowSystemObjects = _Settings._ShowSystemObjects;
		_Explorer.ShowDataTypes = _Settings._ShowDataTypes;
		_Tabs._CloseRequested += _Tabs_CloseRequested;
		_Tabs._UndockRequested += _Tabs_UndockRequested;
		_Tabs.AllowDrop = true;
		_Tabs.DragEnter += _Tabs_DragOver;
		_Tabs.DragOver += _Tabs_DragOver;
		_Tabs.DragDrop += _Tabs_DragDrop;
		_HistoryTab._InsertRequested += _ListTab_InsertRequested;
		_HistoryTab._AddToFavoritesRequested += _HistoryTab_AddToFavoritesRequested;
		_FavoritesTab._InsertRequested += _ListTab_InsertRequested;
		_BindTab._AddFromScriptRequested += _BindTab_AddFromScriptRequested;
		_BindTab._ImportRequested += _BindTab_ImportRequested;
		_LogMenuFavorite.Click += _LogMenuFavorite_Click;
		_LogMenu.Items.Add(_LogMenuFavorite);
		_LogMenu.Opening += _LogMenu_Opening;
		_TableMenuEdit.Click += _MenuDataEdit_Click;
		_TableMenuApply.Click += _MenuDataApply_Click;
		_TableMenuDiscard.Click += _MenuDataDiscard_Click;
		_TableMenuShowSql.Click += _MenuDataShowSql_Click;
		_TableMenuAddRow.Click += _MenuDataAddRow_Click;
		_TableMenuDeleteRows.Click += _MenuDataDeleteRows_Click;
		_TableMenuSetNull.Click += _MenuDataSetNull_Click;
		_TableMenuRevert.Click += _MenuDataRevert_Click;
		_TableMenuEditValue.Click += _MenuDataEditValue_Click;
		_TableMenuLoadValue.Click += _MenuDataLoadValue_Click;
		_TableMenuSaveValue.Click += _MenuDataSaveValue_Click;
		_TableMenuRefresh.Click += _MenuDataRefresh_Click;
		_MenuDataRefresh.Click += _MenuDataRefresh_Click;
		_MenuData.DropDownItems.Insert(_MenuData.DropDownItems.IndexOf(_MenuDataEdit) + 1, _MenuDataRefresh);
		_TableMenu.Items.AddRange([_TableMenuEdit, _TableMenuRefresh, _TableMenuApply, _TableMenuDiscard, _TableMenuShowSql, new ToolStripSeparator(), _TableMenuAddRow,
								   _TableMenuDeleteRows, _TableMenuSetNull, _TableMenuRevert, new ToolStripSeparator(), _TableMenuEditValue, _TableMenuLoadValue,
								   _TableMenuSaveValue]);
		_MenuDataEditValue.Click += _MenuDataEditValue_Click;
		_MenuDataLoadValue.Click += _MenuDataLoadValue_Click;
		_MenuDataSaveValue.Click += _MenuDataSaveValue_Click;
		_MenuData.DropDownItems.Insert(_MenuData.DropDownItems.IndexOf(_MenuDataSep2), new ToolStripSeparator());
		_MenuData.DropDownItems.Insert(_MenuData.DropDownItems.IndexOf(_MenuDataSep2), _MenuDataEditValue);
		_MenuData.DropDownItems.Insert(_MenuData.DropDownItems.IndexOf(_MenuDataSep2), _MenuDataLoadValue);
		_MenuData.DropDownItems.Insert(_MenuData.DropDownItems.IndexOf(_MenuDataSep2), _MenuDataSaveValue);
		_TableMenu.ShowItemToolTips = true;
		_MenuData.DropDown.ShowItemToolTips = true;
		_TableMenu.Opening += _TableMenu_Opening;
		_SetImages();
		_CreateEditorMenu();
		_ApplyHistorySettings();
		_AddPage();
		if(_Settings._ShowBindVariables) { _Tabs.TabPages.Add(_BindTab); }
		if(_Settings._ShowHistory) { _Tabs.TabPages.Add(_HistoryTab); }
		if(_Settings._ShowFavorites) { _Tabs.TabPages.Add(_FavoritesTab); }

		_Number = _Program._GetWindowNumber(connection, this);
		if(connection is not null) { _Use(connection); }

		_Recent.ConfigFile = _Settings._RecentFileName;
		_Recent.MenuItem = _MenuFileRecent;
		_Recent.ItemSelected += _Recent_ItemSelected;
		_UpdateRecentTexts();
		_UpdateLogMenuTexts();
		_UpdateTableMenuTexts();

		_RunTimer.Tick += _RunTimer_Tick;
		_DefinitionTimer.Tick += _DefinitionTimer_Tick;
		_ActionTimer.Tick += _ActionTimer_Tick;
		_Explorer.ActionStarted += _Explorer_ActionStarted;
		_Explorer.CommandExecuting += _Explorer_CommandExecuting;
		_Explorer.CommandExecuted += _Explorer_CommandExecuted;
		_Explorer.ItemRenamed += _Explorer_ItemRenamed;
		_Locale.Localized += _Locale_Localized;
		_Settings._ZoomChanged += _Settings_ZoomChanged;
		_AddPlugInMenus();
		_InitUpdates();
		_UpdateTitle();
		_UpdateState();
		_Program._Host?.OnWindowOpened(_PlugInWindow);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the connection the window works with, NULL if the window has no connection.</summary>
	internal IDbProvider? _Connection
	{
		get; private set;
	}


	/// <summary>Gets the clone of the connection the explorer works with, NULL if the window has no connection; its state is the
	///          connection state of the window.</summary>
	internal IDbProvider? _Provider
	{
		get; private set;
	}


	/// <summary>Gets the number of the window among the windows of the same connection (or among the windows without a connection),
	///          starting at 1.</summary>
	internal int _Number
	{
		get; private set;
	}


	/// <summary>Gets the short title of the window: the name of the connection, followed by the number of the window if it is not
	///          the first window of the connection.</summary>
	internal string _Caption
	{
		get
		{
			string name = (_Connection?.Name ?? "rqoon:sql.noconnection".LookUp("No Connection"));
			return name + ((_Number > 1) ? $" ({_Number})" : string.Empty);
		}
	}


	/// <summary>Gets the script tabs.</summary>
	internal IEnumerable<_ScriptPage> _Pages
	{
		get { return _Tabs.TabPages.OfType<_ScriptPage>(); }
	}


	/// <summary>Gets if the window layout is restored and saved; FALSE in tests (see <see cref="_IsolateForTest"/>). The table
	///          editors of the window follow it.</summary>
	internal bool _LayoutEnabled
	{
		get { return _Layout.AutoSave; }
	}


	/// <summary>Gets the table editors of the window.</summary>
	internal IReadOnlyList<_TableEditorWindow> _TableEditorWindows
	{
		get { return _TableEditors.ToList(); }
	}


	/// <summary>Gets the selected script tab, NULL if another tab is selected.</summary>
	internal _ScriptPage? _SelectedScriptPage
	{
		get { return (_Tabs.SelectedTab as _ScriptPage); }
	}


	/// <summary>Gets the menu commands of the plug-ins, NULL if there are none.</summary>
	internal _PlugInMenus? _PlugInMenus
	{
		get { return _PlugInMenuCommands; }
	}


	/// <summary>Gets the panels of the plug-ins, NULL if there are none.</summary>
	internal _PlugInPanels? _PlugInPanels
	{
		get { return _PanelManager; }
	}


	/// <summary>Gets the window as plug-ins see it.</summary>
	internal _PlugInWindow _PlugInWindow
	{
		get;
	}


	/// <summary>Gets the context menu of the result tables; for tests.</summary>
	internal ContextMenuStrip _TableContextMenu
	{
		get { return _TableMenu; }
	}


	/// <summary>Gets the context menu of the run logs; for tests.</summary>
	internal ContextMenuStrip _LogContextMenu
	{
		get { return _LogMenu; }
	}


	/// <summary>Gets or sets the selected script tab; while the history or the favorites tab is selected, the script tab selected
	///          last.</summary>
	/// <remarks>The window always has at least one script tab.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal _ScriptPage _Page
	{
		get { return ((_Tabs.SelectedTab as _ScriptPage) ?? _History[^1]); }
		set { _Tabs.SelectedTab = value; }
	}


	/// <summary>Gets the text of the status bar that shows the rows of the selected table and the pending changes; for tests.</summary>
	internal string _StatusEditsText
	{
		get { return (_LabelEdits.Text ?? string.Empty); }
	}


	/// <summary>Gets the message shown in the status bar.</summary>
	internal string _StatusText
	{
		get { return (_LabelMessage.Text ?? string.Empty); }
	}


	/// <summary>Gets the bind variables tab.</summary>
	internal _BindVariablesPage _BindVariablesPage
	{
		get { return _BindTab; }
	}


	/// <summary>Gets the bind variables of the window.</summary>
	internal SqlBindVariables _WindowBindVariables
	{
		get { return _BindVariables; }
	}


	/// <summary>Gets or sets a function that shows the dialog asking for the values of bind variables instead of
	///          <see cref="Form.ShowDialog(IWin32Window)"/>, NULL for the dialog; used by tests.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<_BindDialog, DialogResult>? _BindDialogForTest
	{
		get; set;
	}


	/// <summary>Gets the history tab.</summary>
	internal _HistoryPage _HistoryPage
	{
		get { return _HistoryTab; }
	}


	/// <summary>Gets the favorites tab.</summary>
	internal _FavoritesPage _FavoritesPage
	{
		get { return _FavoritesTab; }
	}


	/// <summary>Gets if View &gt; Refresh (F5) can refresh the selected tab: the history tab is selected and a history is kept, or
	///          the favorites tab is selected and the favorites are available.</summary>
	private bool _CanRefreshTab
	{
		get
		{
			return (((_Tabs.SelectedTab == _HistoryTab) && (_HistoryTab._History is not null)) ||
					((_Tabs.SelectedTab == _FavoritesTab) && (_FavoritesTab._Favorites is not null)));
		}
	}


	/// <summary>Gets or sets if the bind variables tab is shown.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _BindVariablesVisible
	{
		get { return _Tabs.TabPages.Contains(_BindTab); }
		set { _SetTabVisible(_BindTab, value); }
	}


	/// <summary>Gets or sets if the history tab is shown.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _HistoryVisible
	{
		get { return _Tabs.TabPages.Contains(_HistoryTab); }
		set { _SetTabVisible(_HistoryTab, value); }
	}


	/// <summary>Gets or sets if the favorites tab is shown.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _FavoritesVisible
	{
		get { return _Tabs.TabPages.Contains(_FavoritesTab); }
		set { _SetTabVisible(_FavoritesTab, value); }
	}


	/// <summary>Gets if the history tab is the selected tab, so the commands of Tools &gt; History apply to it.</summary>
	internal bool _HistorySelected
	{
		get { return (_HistoryVisible && (_Tabs.SelectedTab == _HistoryTab)); }
	}


	/// <summary>Gets if the favorites tab is the selected tab, so the commands of Tools &gt; Favorites apply to it.</summary>
	internal bool _FavoritesSelected
	{
		get { return (_FavoritesVisible && (_Tabs.SelectedTab == _FavoritesTab)); }
	}


	/// <summary>Gets the menu Tools &gt; History, for tests.</summary>
	internal ToolStripMenuItem _ToolsHistoryMenuForTest
	{
		get { return _MenuToolsHistory; }
	}


	/// <summary>Gets the menu Tools &gt; Favorites, for tests.</summary>
	internal ToolStripMenuItem _ToolsFavoritesMenuForTest
	{
		get { return _MenuToolsFavorites; }
	}


	/// <summary>Gets the history of the connection, NULL if none is kept.</summary>
	internal SqlHistory? _StatementHistoryForTest
	{
		get { return _StatementHistory; }
	}


	/// <summary>Gets the favorites of the connection, NULL if none are available.</summary>
	internal SqlFavorites? _StatementFavoritesForTest
	{
		get { return _StatementFavorites; }
	}


	/// <summary>Gets the list that recalls favorites and statements of the history; for tests.</summary>
	internal _Recall _RecallForTest
	{
		get { return _RecallList; }
	}


	/// <summary>Gets the full path of the script file of the selected tab, NULL if the script has no file.</summary>
	internal string? _ScriptPath
	{
		get { return _Page._File?._Path; }
	}


	/// <summary>Gets the catalog the explorer shows, NULL if none; for tests.</summary>
	internal ICatalog? _ExplorerCatalog
	{
		get { return _Explorer.Catalog; }
	}


	/// <summary>Gets the catalog cache of the editors; for tests.</summary>
	internal SqlCatalogCache? _EditorCatalogCache
	{
		get { return _CatalogCache; }
	}


	/// <summary>Gets a description of the state of the explorer; for tests.</summary>
	internal string _ExplorerState
	{
		get
		{
			return $"explorer catalog: {((_Explorer.Catalog is null) ? "none" : (ReferenceEquals(_Explorer.Catalog, _Provider?.Catalog) ? "current" : "other"))}, " +
				   $"provider: {_Provider?.State}, explorer provider is window provider: {ReferenceEquals(_Explorer.Provider, _Provider)}, " +
				   $"reset error: {_Explorer._ResetError}";
		}
	}


	/// <summary>Gets how often the explorer has been refreshed automatically after DDL statements; for tests.</summary>
	internal int _AutoRefreshes
	{
		get; private set;
	}


	/// <summary>Gets if the script of the selected tab has unsaved changes.</summary>
	/// <remarks>A script without a file has unsaved changes while it is not empty.</remarks>
	internal bool _IsModified
	{
		get { return _Page._Modified; }
	}


	/// <summary>Gets or sets the answer to the question if unsaved changes are saved, NULL to ask the user.</summary>
	/// <remarks>Tests set the answer, so that no message box is shown.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal DialogResult? _SaveAnswer
	{
		get; set;
	}


	/// <summary>Gets or sets the answer to the question if pending changes of results are applied, NULL to ask the user.</summary>
	/// <remarks>Tests set the answer, so that no message box is shown.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal DialogResult? _EditAnswer
	{
		get; set;
	}


	/// <summary>Gets or sets the function that shows the statements of pending changes, NULL to show the dialog; it returns TRUE
	///          if the statements are inserted into the editor.</summary>
	/// <remarks>Tests set the function, so that no dialog is shown.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<string, bool>? _ShowSqlForTest
	{
		get; set;
	}


	/// <summary>Gets or sets the answer to the question if a script with unsaved changes is reloaded when it is opened again, NULL
	///          to ask the user.</summary>
	/// <remarks>Tests set the answer, so that no message box is shown.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal DialogResult? _ReloadAnswer
	{
		get; set;
	}


	/// <summary>Gets the SQL editor of the selected tab.</summary>
	internal SqlEditor _SqlEditor
	{
		get { return _Page._Editor; }
	}


	/// <summary>Gets the result view of the selected tab.</summary>
	internal SqlResultView _ResultView
	{
		get { return _Page._Results; }
	}


	/// <summary>Gets the explorer.</summary>
	internal CatalogTreeView _ExplorerTree
	{
		get { return _Explorer; }
	}


	/// <summary>Gets the tabs of the sidebar; for tests.</summary>
	internal TabControl _SidebarTabsForTest
	{
		get { return _SidebarTabs; }
	}


	/// <summary>Gets the part of the splitter that holds the sidebar and whether it is hidden; for tests.</summary>
	internal (SplitterPanel Panel, bool Collapsed) _SidebarForTest
	{
		get { return (_SidebarPanel, _SidebarCollapsed); }
	}


	/// <summary>Gets if a script is running in the selected tab.</summary>
	internal bool _IsRunning
	{
		get { return (_Page._Running is not null); }
	}


	/// <summary>Gets if a transaction is open in the selected tab.</summary>
	internal bool _HasTransaction
	{
		get { return _Page._HasTransaction; }
	}


	/// <summary>Gets if the open transaction of the selected tab has changes that have not been committed.</summary>
	internal bool _HasChanges
	{
		get { return _Page._HasChanges; }
	}


	/// <summary>Gets the transaction mode of the selected tab.</summary>
	internal SqlTransactionMode _Mode
	{
		get { return _Page._Mode; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the part of the splitter that holds the sidebar.</summary>
	private SplitterPanel _SidebarPanel
	{
		get { return (_SidebarRight ? _SplitMain.Panel2 : _SplitMain.Panel1); }
	}


	/// <summary>Gets the part of the splitter that holds the editor and the results.</summary>
	private SplitterPanel _EditorPanel
	{
		get { return (_SidebarRight ? _SplitMain.Panel1 : _SplitMain.Panel2); }
	}


	/// <summary>Gets or sets if the sidebar is hidden.</summary>
	private bool _SidebarCollapsed
	{
		get { return (_SidebarRight ? _SplitMain.Panel2Collapsed : _SplitMain.Panel1Collapsed); }
		set
		{
			if(_SidebarRight)
			{
				_SplitMain.Panel2Collapsed = value;
			}
			else { _SplitMain.Panel1Collapsed = value; }
		}
	}


	/// <summary>Gets the SQL editor of the selected tab.</summary>
	private SqlEditor _Editor
	{
		get { return _Page._Editor; }
	}


	/// <summary>Gets the result view of the selected tab.</summary>
	private SqlResultView _Results
	{
		get { return _Page._Results; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the status bar for the selected result table: the number of rows, "Read-only" if the table cannot
	///          be edited, and the number of rows with pending changes.</summary>
	/// <param name="results">Results.</param>
	/// <returns>Returns the text and the tool tip, which adds why the table cannot be edited.</returns>
	internal static (string Text, string Tip) _GetEditStateText(SqlResultView results)
	{
		List<string> parts = [];
		if(results.SelectedRowsText is string rows) { parts.Add(rows); }

		string? reason = (results.IsEditingSelected ? null : results.SelectedEditTarget?.RestrictionText);
		if(reason is not null) { parts.Add("rqoon:state.readonly".LookUp("Read-only")); }

		int count = results.PendingChangeCount;
		if(count > 0)
		{
			parts.Add((count == 1) ? "rqoon:state.edits1".LookUp("1 pending change") : "rqoon:state.edits".LookUp("$COUNT pending changes", ("COUNT", count)));
		}

		string text = string.Join("  |  ", parts);
		return (text, ((reason is null) ? text : (text + "\n" + reason)));
	}


	/// <summary>Gets the entry of the run log that the context menu of the run log refers to.</summary>
	/// <returns>Returns the entry, NULL if no entry with a statement is selected.</returns>
	internal PlugInLogEntry? _GetLogEntry()
	{
		SqlResultView? results = ((_LogMenu.SourceControl?.Parent?.Parent as SqlResultView) ?? _ShownPage?._Results);
		SqlStatement? statement = results?.SelectedLogStatement;
		return (((results is null) || (statement is null)) ? null : new PlugInLogEntry(statement, results.SelectedLogResults));
	}


	/// <summary>Opens the connection of the window, which the explorer works with.</summary>
	/// <returns>Returns TRUE if the connection is open, otherwise returns FALSE; the error has been shown.</returns>
	/// <remarks>The connections of the tabs are opened when a script is executed in them.</remarks>
	internal Task<bool> _ConnectAsync()
	{
		return _OpenAsync(_Provider);
	}


	/// <summary>Selects a tab that is shown.</summary>
	/// <param name="tab">Tab.</param>
	/// <returns>Returns the tab selected before, NULL if there was none.</returns>
	internal TabPage? _SelectTab(TabPage tab)
	{
		if(_SidebarTabs.TabPages.Contains(tab))
		{
			TabPage? previous = _SidebarTabs.SelectedTab;
			_SidebarTabs.SelectedTab = tab;
			return previous;
		}

		TabPage? rval = _Tabs.SelectedTab;
		if(_Tabs.TabPages.Contains(tab)) { _Tabs.SelectedTab = tab; }
		return rval;
	}


	/// <summary>Gets if a tab is shown.</summary>
	/// <param name="tab">Tab.</param>
	/// <returns>Returns TRUE if the tab is shown, otherwise returns FALSE.</returns>
	internal bool _IsTabVisible(TabPage tab)
	{
		return (_Tabs.TabPages.Contains(tab) || _SidebarTabs.TabPages.Contains(tab));
	}


	/// <summary>Gets if a tab is the selected tab.</summary>
	/// <param name="tab">Tab.</param>
	/// <returns>Returns TRUE if the tab is selected, otherwise returns FALSE.</returns>
	internal bool _IsSelectedTab(TabPage tab)
	{
		return ((_Tabs.SelectedTab == tab) || (_SidebarTabs.SelectedTab == tab));
	}


	/// <summary>Processes a key pressed in the window of an undocked plug-in panel: the shortcuts of the panels work there as
	///          well.</summary>
	/// <param name="keys">Keys.</param>
	/// <returns>Returns TRUE if the key has been processed, otherwise returns FALSE.</returns>
	internal bool _ProcessPanelKey(Keys keys)
	{
		return (_PanelManager?._ProcessKey(keys) ?? false);
	}


	/// <summary>Updates the status bar on the thread of the window.</summary>
	/// <remarks>The method can be called on any thread, for example after a plug-in has changed the transaction of a tab.</remarks>
	internal void _InvokeUpdateState()
	{
		if(IsDisposed || (!IsHandleCreated)) return;

		if(InvokeRequired)
		{
			BeginInvoke(_UpdateState);
		}
		else { _UpdateState(); }
	}


	/// <summary>Refreshes the explorers of this window and of the other windows with the same connection if DDL statements of a
	///          tab have changed the catalog.</summary>
	/// <param name="page">Tab.</param>
	/// <remarks><para>Nothing happens unless <see cref="_Settings._AutoRefresh"/> is set. DDL statements in an open transaction
	///          refresh the explorers when the transaction ends.</para>
	///          <para>The method can be called on any thread, for example by the continuation of a run that does not resume on the
	///          UI thread; the explorers are refreshed on the UI thread before it returns.</para></remarks>
	internal void _RefreshAfterDdl(_ScriptPage page)
	{
		if(IsDisposed) return;
		if(InvokeRequired)
		{
			Invoke(() => _RefreshAfterDdl(page));
			return;
		}
		if(page._TakeDdl()) { _RefreshExplorers(true); }
	}


	/// <summary>Refreshes the explorers of this window and of the other windows with the same connection.</summary>
	/// <param name="auto">Determines if the explorers are refreshed only if <see cref="_Settings._AutoRefresh"/> is set, because
	///                    DDL statements have changed the catalog.</param>
	/// <remarks>The method can be called on any thread; the refresh is started on the UI thread before it returns.</remarks>
	internal void _RefreshExplorers(bool auto)
	{
		if(IsDisposed) return;
		if(InvokeRequired)
		{
			Invoke(() => _RefreshExplorers(auto));
			return;
		}
		if(auto && (!_Settings._AutoRefresh)) return;

		foreach(_SqlWindow i in _Program._SqlWindows.ToList())
		{
			if(i.IsDisposed || ((i != this) && ((_Connection is null) || (i._Connection != _Connection)))) { continue; }
			if(auto) { i._AutoRefreshes++; }
			i._CatalogCache?.Invalidate();
			i._Explorer.RefreshItemAsync(null).Forget();
		}
	}


	/// <summary>Refreshes the explorers of the other windows with the same connection, after this explorer has changed the catalog
	///          and loads it again itself.</summary>
	/// <remarks>The catalog caches of all these windows are invalidated, so the autocompletion knows the changes.</remarks>
	internal void _RefreshOtherExplorers()
	{
		if(IsDisposed) return;

		_CatalogCache?.Invalidate();
		foreach(_SqlWindow i in _Program._SqlWindows.ToList())
		{
			if(i.IsDisposed || (i == this) || (_Connection is null) || (i._Connection != _Connection)) { continue; }

			i._CatalogCache?.Invalidate();
			i._Explorer.RefreshItemAsync(null).Forget();
		}
	}


	/// <summary>Closes the connections of the window and its tabs.</summary>
	/// <returns>Returns a task that completes when the connections are closed.</returns>
	/// <remarks>Active transactions are rolled back. Errors are shown in the status bar.</remarks>
	internal async Task _DisconnectAsync()
	{
		if(_Provider is null) return;

		foreach(IDbProvider i in _Pages.Select(m => m._Provider).OfType<IDbProvider>().Append(_Provider).ToList())
		{
			try
			{
				await i.CloseAsync();
			}
			catch(Exception ex) { _ShowMessage(ex.Message); }
		}
		foreach(_TableEditorWindow i in _TableEditors.ToList()) { await i._DisconnectAsync(); }
	}


	/// <summary>Connects the window to another connection.</summary>
	/// <param name="connection">Connection; the window works with a clone of it.</param>
	/// <returns>Returns TRUE if the connection is open, otherwise returns FALSE; the error has been shown.</returns>
	/// <remarks>Running scripts are cancelled and uncommitted changes are committed or rolled back first, on request; if the user
	///          cancels, the window keeps its connection. Then the current connections are closed; all tabs are connected to the
	///          new connection and keep their transaction modes.</remarks>
	internal async Task<bool> _SetConnectionAsync(IDbProvider connection)
	{
		ArgumentNullException.ThrowIfNull(connection);

		if(_Provider is not null)
		{
			if(!await _CloseTableEditorsAsync()) { return false; }
			if(!await _PrepareReleaseAsync()) { return false; }
			if(IsDisposed || _Closing || (_Provider is null)) { return false; }

			IDbProvider old = _Provider;
			_Provider = null;
			_ShowMessage("rqoon:sql.closing".LookUp("Disconnecting…"));
			await _ReleaseAsync(old);
			if(IsDisposed || _Closing) { return false; }
		}

		_Number = _Program._GetWindowNumber(connection, this);
		_Use(connection);
		_UpdateTitle();
		_UpdateState();

		return await _ConnectAsync();
	}


	/// <summary>Shows the connection dialog; the window is connected to the chosen connection, or a new window is opened for
	///          it.</summary>
	/// <param name="selection">Item selected in the dialog, NULL for the connection of the window.</param>
	/// <returns>Returns a task that completes when the dialog has been closed and the connection has been opened.</returns>
	/// <remarks>The splash window stays open behind the window until it closes by itself.</remarks>
	internal async Task _ChooseConnectionAsync(object? selection = null)
	{
		IDbProvider? connection;
		bool newWindow;
		using(_ConnectionWindow w = new(selection ?? _Connection))
		{
			if(w.ShowDialog(this) != DialogResult.OK) return;

			connection = w._Result;
			newWindow = w._NewWindow;
		}
		if((connection is null) || IsDisposed || _Closing) return;

		if(newWindow)
		{
			_Program._OpenSqlWindow(connection, this);
		}
		else { await _SetConnectionAsync(connection); }
	}


	/// <summary>Shows the connection dialog when the window has been loaded.</summary>
	/// <param name="selection">Item selected in the dialog, NULL if none.</param>
	/// <remarks>This method is called before the window is shown; it is used for windows without a connection.</remarks>
	internal void _ChooseConnectionOnLoad(object? selection)
	{
		_ChooseOnLoad = true;
		_ChooseSelection = selection;
	}


	/// <summary>Executes the selection of the editor, or the whole text if nothing is selected.</summary>
	/// <returns>Returns the run, NULL if nothing has been executed.</returns>
	internal Task<SqlRun?> _ExecuteAsync()
	{
		string script = _Editor.GetExecutionText(out int offset);
		return _RunAsync(script, offset);
	}


	/// <summary>Executes the statement at the cursor of the editor.</summary>
	/// <returns>Returns the run, NULL if nothing has been executed.</returns>
	internal Task<SqlRun?> _ExecuteStatementAsync()
	{
		SqlStatement? s = _Editor.GetCurrentStatement();
		return ((s is null) ? _RunAsync(string.Empty) : _RunAsync(s.Text, s.Start));
	}


	/// <summary>Explains the selection of the editor, or the statement at the cursor if nothing is selected: the plans are shown in
	///          the result view.</summary>
	/// <returns>Returns the run, NULL if nothing has been explained.</returns>
	internal Task<SqlRun?> _ExplainAsync()
	{
		if(_Editor.SelectionLength > 0)
		{
			string script = _Editor.GetExecutionText(out int offset);
			return _RunAsync(script, offset, false, explain: true);
		}

		SqlStatement? s = _Editor.GetCurrentStatement();
		return ((s is null) ? _RunAsync(string.Empty) : _RunAsync(s.Text, s.Start, false, explain: true));
	}


	/// <summary>Executes a script in the selected tab; the results are shown in the result view of the tab while it runs.</summary>
	/// <param name="script">Script.</param>
	/// <param name="offset">Position of the script in the editor, -1 if it does not come from the editor.</param>
	/// <param name="record">Determines if the statements are recorded in the history.</param>
	/// <param name="edit">Determines if the tables of the run are edited at once where they can be edited (Show Data, see
	///                    <see cref="_Settings._EditShowData"/>).</param>
	/// <param name="explain">Determines if the statements are explained instead of executed (<see cref="SqlExecutionOptions.Explain"/>).</param>
	/// <returns>Returns the run, NULL if nothing has been executed because the script is empty, a script is running in the tab or
	///          the window has no connection that can be opened.</returns>
	/// <remarks>The connection of the window and the connection of the tab are opened first if they are closed.</remarks>
	internal async Task<SqlRun?> _RunAsync(string script, int offset = -1, bool record = true, bool edit = false, bool explain = false)
	{
		_ScriptPage page = _Page;

		if(page._Running is not null) { return null; }
		if(_Provider is null)
		{
			_ShowMessage("rqoon:sql.notconnected".LookUp("The window has no connection. Choose one with File > Connections."));
			return null;
		}
		if(string.IsNullOrWhiteSpace(script)) { return null; }
		if(!_ConfirmReconnect()) { return null; }
		if((!await _ConfirmReplaceEditsAsync(page)) || IsDisposed || (page._Running is not null)) { return null; }

		bool editorFocused = page._Editor.Focused;
		CancellationTokenSource cts = new();
		page._Running = cts;
		try
		{
			if((!await _ConnectAsync()) || IsDisposed || (!await _OpenAsync(page._Provider)) || (page._Interpreter is not ISqlInterpreter interpreter) || IsDisposed)
			{
				return null;
			}
			await new _ControlThreadAwaiter(this);
			if(!_PrepareBindVariables(interpreter, script)) { return null; }

			_UpdateHistory();
			page._Record = record;

			SqlRun run = new(script);
			page._Run = run;
			page._RunOffset = offset;
			page._RunVersion = page._Version;
			page._Results.EditImmediately = edit;
			page._Results.Show(run);
			_ShowMessage(explain ? "rqoon:sql.explaining".LookUp("Explaining…") : "rqoon:sql.running".LookUp("Executing…"));
			_RunTimer.Start();
			_UpdateState();

			Exception? failure = null;
			try
			{
				SqlExecutionOptions options = new() { MaxRows = ((_Settings._MaxRows > 0) ? _Settings._MaxRows : null), StopOnError = _Settings._StopOnError, Explain = explain };
				page._RunTask = run.CollectAsync(interpreter.ExecuteAsync(script, options, cts.Token), cts.Token);
				await page._RunTask;
			}
			catch(Exception ex) { failure = ex; }

			// the rest of the run works with the controls; it does not rely on the synchronization context of the caller
			await new _ControlThreadAwaiter(this);
			_RaiseRunCompleted(new PlugInRunEventArgs(run, explain, failure));
			if(failure is not null)
			{
				if(!IsDisposed) { _ShowMessage("rqoon:sql.runfailed".LookUp("Execution failed: $MESSAGE", ("MESSAGE", failure.Message))); }
				return run;
			}

			if(!IsDisposed)
			{
				_ShowRunMessage(run);
				_GoToError(page, run);
			}
			return run;
		}
		finally
		{
			page._Record = true;
			page._Running = null;
			page._RunTask = null;
			page._Run = null;
			cts.Dispose();
			if(!_Pages.Any(m => m._Running is not null)) { _RunTimer.Stop(); }
			if(!IsDisposed)
			{
				_UpdateState();
				_RefreshAfterDdl(page);
				if(editorFocused && page._Results.ContainsFocus) { page._Editor.Focus(); }
			}
		}
	}


	/// <summary>Applies the pending changes of a result in a tab, with the session of the tab; the statements are shown after the
	///          results of the tab while they are executed.</summary>
	/// <param name="page">Tab.</param>
	/// <param name="changes">Changes.</param>
	/// <returns>Returns the run, NULL if nothing has been executed because there are no changes, a script is running in the tab,
	///          the cell that is edited has no valid value or the window has no connection that can be opened.</returns>
	/// <remarks><para>The transaction mode of the tab decides how the changes are committed (see
	///          <see cref="ISqlInterpreter.ApplyChangesAsync"/>). The statements are recorded in the run log and the transaction log,
	///          not in the history. Editing ends when all changes have been applied; rows that have failed keep their changes and
	///          show the error.</para>
	///          <para>The connection of the window and the connection of the tab are opened first if they are closed.</para></remarks>
	internal async Task<SqlRun?> _ApplyChangesAsync(_ScriptPage page, SqlTableChanges changes)
	{
		SqlRun? rval = await _ApplyChangesOnceAsync(page, changes);
		for(int i = 0; (i < _ConflictPrompt._MAX_ROUNDS) && (rval is not null) && (!IsDisposed) && changes.Rows.Any(m => m.IsConflict); i++)
		{
			DialogResult answer = _ConflictPrompt._Ask(this, changes);
			if((answer is not (DialogResult.Yes or DialogResult.No)) || (page._Running is not null) || (page._Interpreter is not ISqlInterpreter interpreter)) { break; }

			try
			{
				await interpreter.ResolveConflictsAsync(changes, (answer == DialogResult.Yes));
			}
			catch(Exception ex)
			{
				await new _ControlThreadAwaiter(this);
				_ShowMessage("rqoon:data.conflict.failed".LookUp("The rows could not be read again: $MESSAGE", ("MESSAGE", ex.Message)));
				break;
			}
			await new _ControlThreadAwaiter(this);
			if(IsDisposed) { break; }
			if(!changes.HasChanges)
			{
				page._Results.EndEdit(changes);
				_ShowMessage("rqoon:data.conflict.reloaded".LookUp("The current values have been read; there are no changes left to apply."));
				break;
			}
			rval = (await _ApplyChangesOnceAsync(page, changes) ?? rval);
		}
		return rval;
	}


	/// <summary>Applies the pending changes of a result once (see <see cref="_ApplyChangesAsync"/>).</summary>
	/// <param name="page">Tab.</param>
	/// <param name="changes">Changes.</param>
	/// <returns>Returns the run, NULL if nothing has been executed.</returns>
	private async Task<SqlRun?> _ApplyChangesOnceAsync(_ScriptPage page, SqlTableChanges changes)
	{
		if(page._Running is not null) { return null; }
		if(_Provider is null)
		{
			_ShowMessage("rqoon:sql.notconnected".LookUp("The window has no connection. Choose one with File > Connections."));
			return null;
		}
		if(!page._Results.EndCellEdit())
		{
			_ShowMessage("rqoon:data.invalid".LookUp("Not applied: the cell that is edited has no valid value."));
			return null;
		}
		if((!changes.HasChanges) || (!_ConfirmReconnect())) { return null; }

		CancellationTokenSource cts = new();
		page._Running = cts;
		page._Results.EditingSuspended = true;
		try
		{
			if((!await _ConnectAsync()) || IsDisposed || (!await _OpenAsync(page._Provider)) || (page._Interpreter is not ISqlInterpreter interpreter) || IsDisposed)
			{
				return null;
			}
			await new _ControlThreadAwaiter(this);

			page._Record = false;
			SqlRun run = new(changes.GetScript(interpreter.Language));
			page._Run = run;
			page._RunOffset = -1;
			page._RunVersion = page._Version;
			page._Results.Append(run);
			_ShowMessage("rqoon:data.applying".LookUp("Applying changes…"));
			_RunTimer.Start();
			_UpdateState();

			Exception? failure = null;
			try
			{
				page._RunTask = run.CollectAsync(interpreter.ApplyChangesAsync(changes, cts.Token), cts.Token);
				await page._RunTask;
			}
			catch(Exception ex) { failure = ex; }

			// the rest works with the controls; it does not rely on the synchronization context of the caller
			await new _ControlThreadAwaiter(this);
			if(IsDisposed) { return run; }

			string time = run.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture);
			int count = run.Results.OfType<SqlStatementFinished>().Count();
			if(failure is not null)
			{
				_ShowMessage("rqoon:data.applyfailed".LookUp("The changes have not been applied: $MESSAGE", ("MESSAGE", failure.Message)));
			}
			else if(run.IsCancelled)
			{
				_ShowMessage("rqoon:data.applycancelled".LookUp("Applying the changes has been cancelled; they have not been applied."));
			}
			else if((run.ErrorCount > 0) || changes.HasChanges)
			{
				string message = (run.Results.OfType<SqlError>().FirstOrDefault()?.Message ?? string.Empty);
				_ShowMessage("rqoon:data.applyerror".LookUp("The changes have not been applied: $MESSAGE", ("MESSAGE", message)));
			}
			else
			{
				page._Results.EndEdit(changes);
				_ShowMessage((count == 1) ? "rqoon:data.applied1".LookUp("Changes applied: 1 statement, time: $TIME s.", ("TIME", time))
										  : "rqoon:data.applied".LookUp("Changes applied: $COUNT statements, time: $TIME s.", ("COUNT", count), ("TIME", time)));
			}
			return run;
		}
		finally
		{
			page._Record = true;
			page._Running = null;
			page._RunTask = null;
			page._Run = null;
			page._Results.EditingSuspended = false;
			cts.Dispose();
			if(!_Pages.Any(m => m._Running is not null)) { _RunTimer.Stop(); }
			if(!IsDisposed) { _UpdateState(); }
		}
	}


	/// <summary>Executes the statement of the selected table of the selected tab again (Data &gt; Refresh Data), as a run of its
	///          own that is not recorded in the history; a table that is edited is edited again. Pending changes are asked for as
	///          before an execution.</summary>
	/// <param name="results">Results.</param>
	/// <returns>Returns the run, NULL if nothing has been executed: the table is pinned, belongs to another tab, or the run has not
	///          started.</returns>
	internal async Task<SqlRun?> _RefreshDataAsync(SqlResultView results)
	{
		if((results.SelectedTable?.Statement is not SqlStatement statement) || (!results.CanPinSelected) || (_Tabs.SelectedTab is not _ScriptPage page) || (page._Results != results))
		{
			return null;
		}
		return await _RunAsync(statement.Text, record: false, edit: results.IsEditingSelected);
	}


	/// <summary>Shows the statements that apply the pending changes of the selected table; on request they are inserted into the
	///          editor.</summary>
	/// <param name="results">Results.</param>
	internal void _ShowChangesSql(SqlResultView results)
	{
		if((results.SelectedChanges is not SqlTableChanges changes) || (!results.EndCellEdit()) || (!changes.HasChanges)) return;

		ISqlLanguage? language = (_Page._Interpreter?.Language ?? _Provider?.Language ?? results.Language);
		if(language is null) return;

		string script = changes.GetScript(language);
		bool insert = ((_ShowSqlForTest is null) ? _ChangesSqlDialog._Show(this, script, language) : _ShowSqlForTest(script));
		if(insert) { _InsertIntoEditor(script); }
	}


	/// <summary>Asks for the values of the bind variables a script uses, as the bind variables tab says.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns TRUE if the script can be executed, FALSE if the user has cancelled or variables are not defined; then a
	///          message has been shown in the status bar.</returns>
	/// <remarks>The dialog lists every variable the script uses, defined variables with their values. The values entered are set
	///          for the window. Without asking, a script with undefined variables is not executed; the bind variables tab is not
	///          selected.</remarks>
	internal bool _PrepareBindVariables(ISqlInterpreter interpreter, string script)
	{
		IReadOnlyList<string> used = interpreter.GetBindVariableNames(script);
		if(used.Count == 0) { return true; }

		IReadOnlyList<string> missing = interpreter.GetUndefinedBindVariables(script);
		_BindAsk ask = _BindTab._Ask;
		if((ask == _BindAsk.ALWAYS) || ((ask == _BindAsk.MISSING) && (missing.Count > 0)))
		{
			using _BindDialog dlg = new(used.Select(m => (m, _BindVariables[m])).ToList());
			DialogResult result = ((_BindDialogForTest is null) ? dlg.ShowDialog(this) : _BindDialogForTest(dlg));
			if((result != DialogResult.OK) || (dlg._Variables is not IReadOnlyList<SqlBindVariable> variables))
			{
				_ShowMessage("rqoon:bind.cancelled".LookUp("Not executed."));
				return false;
			}

			_BindVariables.Set(variables);
			return true;
		}

		if(missing.Count == 0) { return true; }

		_ShowMessage("rqoon:bind.undefined".LookUp("Not executed. Undefined bind variables: $NAMES", ("NAMES", string.Join(", ", missing))));
		return false;
	}


	/// <summary>Adds rows to the bind variables tab for the variables that the script of the script tab selected last uses and
	///          that have no row yet; the rows are not set.</summary>
	/// <returns>Returns the number of rows added.</returns>
	internal int _AddBindVariablesFromScript()
	{
		_ScriptPage page = _Page;
		if(page._Interpreter is not ISqlInterpreter interpreter) { return 0; }

		int rval = _BindTab._AddNames(interpreter.GetBindVariableNames(page._Editor.Text));
		_ShowMessage((rval == 0) ? "rqoon:bind.added0".LookUp("The script uses no other bind variables.")
								 : "rqoon:bind.added".LookUp("Bind variables added: $COUNT", ("COUNT", rval)));
		return rval;
	}


	/// <summary>Imports bind variables from a script: its <c>/set</c> and <c>/unset</c> statements are executed in the script tab
	///          selected last, all other statements are left out.</summary>
	/// <param name="text">Script.</param>
	/// <returns>Returns the run, NULL if nothing has been executed; then a message has been shown in the status bar.</returns>
	/// <remarks>The values are evaluated by the database, as with <c>/set</c> in a script; the statements are not recorded in the
	///          history.</remarks>
	internal async Task<SqlRun?> _ImportBindVariablesAsync(string text)
	{
		if(_Provider is null)
		{
			_ShowMessage("rqoon:sql.notconnected".LookUp("The window has no connection. Choose one with File > Connections."));
			return null;
		}

		string[] statements = _Provider.Language.Split(text).Where(m => (m.Kind == SqlStatementKind.CLIENT_COMMAND) && (m.Verb is "set" or "unset"))
																	   .Select(m => m.Text.Trim()).ToArray();
		if(statements.Length == 0)
		{
			_ShowMessage("rqoon:bind.importnone".LookUp("The script contains no /set or /unset statements."));
			return null;
		}
		return await _RunAsync(string.Join("\n", statements), -1, false);
	}


	/// <summary>Cancels the script running in the selected tab.</summary>
	/// <returns>Returns TRUE if a script was running, otherwise returns FALSE.</returns>
	internal bool _Cancel()
	{
		return _Cancel(_Page);
	}


	/// <summary>Commits the open transaction of the selected tab.</summary>
	/// <returns>Returns TRUE if the transaction has been committed, otherwise returns FALSE; an error has been shown.</returns>
	internal Task<bool> _CommitAsync()
	{
		return _EndTransactionAsync(_Page, true);
	}


	/// <summary>Rolls the open transaction of the selected tab back.</summary>
	/// <returns>Returns TRUE if the transaction has been rolled back, otherwise returns FALSE; an error has been shown.</returns>
	internal Task<bool> _RollbackAsync()
	{
		return _EndTransactionAsync(_Page, false);
	}


	/// <summary>Sets the transaction mode of the selected tab.</summary>
	/// <param name="mode">Transaction mode.</param>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open while switching to
	///                                             <see cref="SqlTransactionMode.AUTO_COMMIT"/>, or a script is running.</exception>
	internal void _SetMode(SqlTransactionMode mode)
	{
		_Page._SetMode(mode);
		_UpdateState();
	}

	/// <summary>Opens a script in a new tab; the selected tab is used if it is empty and has no file.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns TRUE if the script has been opened, FALSE if it could not be read; the error has been shown.</returns>
	/// <remarks>The method does not check if the script is open already.</remarks>
	internal bool _OpenScript(string path)
	{
		_ScriptFile file;
		string text;

		try
		{
			file = _ScriptFile._Read(path, out text);
		}
		catch(Exception ex)
		{
			_Program._ShowError(Visible ? this : null, "rqoon:script.openfailed".LookUp("The script $FILE could not be opened: $MESSAGE",
																						("FILE", path), ("MESSAGE", ex.Message)));
			return false;
		}

		_ScriptPage page = (_Page._IsBlank ? _Page : _AddPage());
		page._Load(file, text);
		_Recent.Add(file._Path);
		return true;
	}


	/// <summary>Saves the script of the selected tab.</summary>
	/// <param name="path">Path, NULL to save it to its file; a script without a file is saved under a name chosen by the user.</param>
	/// <returns>Returns TRUE if the script has been saved, FALSE if the user has cancelled or the file could not be written; the
	///          error has been shown.</returns>
	internal bool _SaveScript(string? path = null)
	{
		return _SaveScript(_Page, path);
	}


	/// <summary>Opens a new empty tab.</summary>
	/// <returns>Returns the tab.</returns>
	internal _ScriptPage _NewTab()
	{
		_ScriptPage rval = _AddPage();
		if(Visible) { rval._Editor.Focus(); }
		return rval;
	}


	/// <summary>Closes a tab; a script that is running in the tab is cancelled, uncommitted changes are committed or rolled back
	///          and unsaved changes are saved, on request; then the connection of the tab is closed. Closing the last tab opens a new
	///          empty tab.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the tab has been closed, FALSE if the user has cancelled or saving or committing has failed.</returns>
	internal async Task<bool> _CloseTabAsync(_ScriptPage page)
	{
		if(!await _ConfirmCloseAsync(this, [page])) { return false; }
		if(IsDisposed || page.IsDisposed || (!_Tabs.TabPages.Contains(page))) { return false; }

		bool selected = (_Tabs.SelectedTab == page);
		if(_Pages.Count() == 1)
		{
			_AddPage();
			selected = true;
		}
		_History.Remove(page);
		_ScriptPage next = (selected ? _History[^1] : _Page);
		if(page == _ShownPage) { _ShownPage = null; }

		_RemovingPage = true;
		try
		{
			_Tabs.TabPages.Remove(page);
			if(selected) { _Tabs.SelectedTab = next; }
		}
		finally { _RemovingPage = false; }

		page._Results.Visible = false;
		_ShowPage(next);
		await page._ReleaseAsync();
		page.Dispose();
		return true;
	}


	/// <summary>Selects the tab of a script.</summary>
	/// <param name="path">Path of the script.</param>
	/// <returns>Returns TRUE if the script is open in the window, otherwise returns FALSE.</returns>
	internal bool _SelectScript(string path)
	{
		_ScriptPage? page = _FindPage(path);
		if(page is null) { return false; }

		_Tabs.SelectedTab = page;
		return true;
	}


	/// <summary>Selects the tab of a script that is open already and reloads it from its file: a script without unsaved changes is
	///          reloaded if the file has changed, a script with unsaved changes only if the user agrees.</summary>
	/// <param name="path">Path of the script.</param>
	/// <returns>Returns TRUE if the script is open in the window, otherwise returns FALSE.</returns>
	internal bool _ReopenScript(string path)
	{
		_ScriptPage? page = _FindPage(path);
		if(page is null) { return false; }

		_Page = page;
		if(page._Modified)
		{
			DialogResult answer = (_ReloadAnswer ?? ThemedMessageBox.Show(this, "rqoon:script.reload".LookUp("$FILE is already open and has unsaved changes.\n\nReload it from the file and discard the changes?",
																												("FILE", page._Title)),
																		  "rqoon:app.name".LookUp("rqoon"), MessageBoxButtons.YesNo, MessageBoxIcon.Question));
			if(answer != DialogResult.Yes) { return true; }
		}

		_ScriptFile file;
		string text;
		try
		{
			file = _ScriptFile._Read(path, out text);
		}
		catch(Exception ex)
		{
			_Program._ShowError(Visible ? this : null, "rqoon:script.openfailed".LookUp("The script $FILE could not be opened: $MESSAGE",
																						("FILE", path), ("MESSAGE", ex.Message)));
			return true;
		}

		if(page._Modified || (text != page._Editor.Text)) { page._Load(file, text); }
		_Recent.Add(file._Path);
		return true;
	}


	/// <summary>Returns the tab that has a script open.</summary>
	/// <param name="path">Path of the script.</param>
	/// <returns>Returns the tab, NULL if no tab of the window has the script open.</returns>
	internal _ScriptPage? _FindPage(string path)
	{
		string full = Path.GetFullPath(path);
		return _Pages.FirstOrDefault(m => string.Equals(m._File?._Path, full, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Asks if the unsaved changes of the tabs are saved, and saves them on request; the setting "Ask to save changes
	///          before closing" determines which tabs are asked for.</summary>
	/// <returns>Returns TRUE if the tabs can be closed, FALSE if the user has cancelled or saving has failed.</returns>
	internal bool _ConfirmSave()
	{
		return _ConfirmSave(this, _Pages.ToList());
	}


	/// <summary>Asks before all SQL windows are closed and closes them: running scripts are cancelled, uncommitted changes are
	///          committed or rolled back and unsaved changes are saved, on request; each question covers the tabs of all
	///          windows.</summary>
	/// <param name="owner">Window the command has been given in.</param>
	/// <returns>Returns a task that completes when the windows are closing; if the user cancels, no window is closed.</returns>
	internal static async Task _ExitAsync(_SqlWindow owner)
	{
		List<_SqlWindow> windows = _Program._SqlWindows.ToList();
		foreach(_SqlWindow i in windows)
		{
			if(!await i._CloseTableEditorsAsync()) return;
		}
		if(!await _ConfirmCloseAsync(owner, windows.SelectMany(m => m._Pages).ToList())) return;

		foreach(_SqlWindow i in windows) { i._Confirmed = true; }
		_Program._Exit();
	}


	/// <summary>Applies the settings of the editors and the results.</summary>
	internal void _ApplySettings()
	{
		foreach(_ScriptPage i in _Pages) { _ApplySettings(i); }
		foreach(_TableEditorWindow i in _TableEditors) { i._ResultView.AlternatingRowColors = _Settings._AlternatingRows; }
		_ApplyHistorySettings();
	}


	/// <summary>Turns off restoring and saving the window layout and keeps the recent scripts in another file, so that tests do not
	///          depend on the files of the user and do not change them.</summary>
	/// <param name="recentFile">Full path of the recent list file.</param>
	internal void _IsolateForTest(string recentFile)
	{
		_Layout.AutoRestore = _Layout.AutoSave = false;
		_Recent.ConfigFile = recentFile;
	}


	/// <summary>Opens the table editor for a table, or brings it to the front if it is open in this window.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the editor, NULL if the window has no connection.</returns>
	internal _TableEditorWindow? _OpenTableEditor(ITableItem table)
	{
		ArgumentNullException.ThrowIfNull(table);
		if((_Connection is null) || _Closing)
		{
			_ShowMessage("rqoon:sql.notconnected".LookUp("The window has no connection. Choose one with File > Connections."));
			return null;
		}

		string key = _TableEditorWindow._GetKey(table);
		_TableEditorWindow? rval = _TableEditors.FirstOrDefault(m => (!m.IsDisposed) && (_TableEditorWindow._GetKey(m._Table) == key));
		if(rval is null)
		{
			rval = new(this, table);
			_TableEditors.Add(rval);
			rval.Show();
		}
		else
		{
			if(rval.WindowState == FormWindowState.Minimized) { rval.WindowState = FormWindowState.Normal; }
			rval.Activate();
		}
		return rval;
	}


	/// <summary>Removes a table editor that has been closed.</summary>
	/// <param name="editor">Editor.</param>
	internal void _RemoveTableEditor(_TableEditorWindow editor)
	{
		_TableEditors.Remove(editor);
	}


	/// <summary>Closes the table editors of the window; each asks for its pending and uncommitted changes.</summary>
	/// <returns>Returns TRUE if all editors have been closed, FALSE if the user has cancelled.</returns>
	internal async Task<bool> _CloseTableEditorsAsync()
	{
		foreach(_TableEditorWindow i in _TableEditors.ToList())
		{
			if(!await i._CloseAsync()) { return false; }
		}
		return (_TableEditors.Count == 0);
	}


	/// <summary>Shows a message in the status bar.</summary>
	/// <param name="text">Message; an empty string removes the message.</param>
	internal void _ShowMessage(string text)
	{
		_LabelMessage.Text = text;
	}


	/// <summary>Gets the catalog item selected in the explorer while the explorer has the focus.</summary>
	/// <returns>Returns the item, NULL if the explorer does not have the focus or nothing is selected.</returns>
	internal ICatalogItem? _GetFocusedCatalogItem()
	{
		return (_Explorer.ContainsFocus ? _Explorer.SelectedItem : null);
	}


	/// <summary>Gets the parts of the window that are searched, except the explorer, in the order they are searched: the editor of
	///          the selected script tab and the tabs of its results.</summary>
	/// <param name="kinds">Parts that are searched.</param>
	/// <returns>Returns the search targets.</returns>
	internal IReadOnlyList<_SearchTarget> _GetSearchTargets(_SearchTargets kinds)
	{
		List<_SearchTarget> rval = [];
		_ScriptPage page = _Page;

		if(kinds.HasFlag(_SearchTargets.EDITOR))
		{
			rval.Add(_SearchTargetFactory._ForTextBox(page._Editor, _SearchTargets.EDITOR, () => { if(_Tabs.SelectedTab != page) { _Tabs.SelectedTab = page; } }));
		}
		rval.AddRange(page._Results._GetSearchTargets(kinds));

		return rval;
	}


	/// <summary>Finds the next match of a search and selects it.</summary>
	/// <param name="search">Search.</param>
	/// <param name="kinds">Parts that are searched.</param>
	/// <param name="backward">Determines if the window is searched backwards.</param>
	/// <param name="progress">Action called with the number of catalog items while the catalog is loaded, NULL if none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the match, NULL if there is none.</returns>
	/// <remarks><para>The parts are searched in this order: the editor, the tabs of the results, the explorer. The search continues
	///          after the last match, as long as the focus and the selection have not changed since. Otherwise it starts at the current
	///          position of the part that has the focus, or, if that part is not searched, in the editor.</para>
	///          <para>The explorer (while it is shown) searches the whole catalog, as if all nodes were expanded: children that have
	///          not been loaded are loaded, but only when the search gets to the explorer. A match is selected in the tree, its path
	///          is expanded.</para>
	///          <para>If the window is active, the part with the match gets the focus.</para></remarks>
	/// <exception cref="System.Text.RegularExpressions.RegexMatchTimeoutException">Thrown when the regular expression takes too
	///                                                                            long.</exception>
	/// <exception cref="OperationCanceledException">Thrown when the search has been cancelled.</exception>
	internal async Task<_SearchMatch?> _FindAsync(_TextSearch search, _SearchTargets kinds, bool backward, Action<int>? progress = null,
												 CancellationToken cancellationToken = default)
	{
		IReadOnlyList<_SearchTarget> targets = _GetSearchTargets(kinds);
		bool explorer = (kinds.HasFlag(_SearchTargets.EXPLORER) && _ExplorerVisible && (_Explorer.Catalog is not null));

		List<object> keys = targets.Select(m => m._Key).ToList();
		if(explorer) { keys.Add(_Explorer); }

		Control? focused = _GetFocusedControl();
		int start = -1;
		if((_FindKey is not null) && Equals(_GetFindState(), _FindState)) { start = keys.IndexOf(_FindKey); }
		if((start < 0) && (focused is not null)) { start = keys.FindIndex(m => (m is Control c) && ((c == focused) || c.Contains(focused))); }
		if(start < 0) { start = _IndexOf(targets, m => (m._Kind == _SearchTargets.EDITOR)); }

		// the parts before the explorer are searched first: if the match is found there without passing the end, the catalog is
		// not needed
		_SearchMatch? rval = null;
		bool before = ((start >= 0) ? (start < targets.Count) : (!backward));
		if(before)
		{
			rval = search._Find(targets, start, backward);
			if(explorer && ((rval is null) || rval._Wrapped)) { rval = null; }
		}

		List<Task> selecting = [];
		if(explorer && (rval is null))
		{
			IReadOnlyList<ICatalogItem> items = await _Explorer._GetSearchItemsAsync(progress, cancellationToken);
			if(IsDisposed) { return null; }

			List<_SearchTarget> all = [.. targets, _Explorer._CreateSearchTarget(items, selecting)];
			rval = search._Find(all, start, backward);
		}
		else if((!before) && (rval is null)) { rval = search._Find(targets, start, backward); }
		if(rval is null) { return null; }

		rval._Target._SelectMatch(rval);
		foreach(Task i in selecting) { await i; }
		if(IsDisposed) { return rval; }

		if((ActiveForm == this) && (rval._Target._Key is Control target) && target.CanFocus) { target.Focus(); }

		_FindKey = rval._Target._Key;
		_FindState = _GetFindState();
		return rval;
	}


	/// <summary>Replaces the selection of the editor of the selected script tab if it is a match of a search.</summary>
	/// <param name="search">Search.</param>
	/// <param name="replacement">Replacement.</param>
	/// <returns>Returns TRUE if the selection has been replaced, FALSE if it is not a match.</returns>
	/// <remarks>The replacement can be undone; the cursor is placed after it, so that the next search continues there.</remarks>
	/// <exception cref="System.Text.RegularExpressions.RegexMatchTimeoutException">Thrown when the regular expression takes too
	///                                                                            long.</exception>
	internal bool _ReplaceCurrent(_TextSearch search, string replacement)
	{
		SqlEditor editor = _Page._Editor;
		if(editor.ReadOnly || (search._GetReplacement(editor.Text, editor.SelectionStart, editor.SelectionLength, replacement) is not string text)) { return false; }

		editor.InsertText(text);
		return true;
	}


	/// <summary>Replaces all matches of a search in the editor of the selected script tab.</summary>
	/// <param name="search">Search.</param>
	/// <param name="replacement">Replacement.</param>
	/// <param name="inSelection">Determines if only the matches in the selection are replaced.</param>
	/// <returns>Returns the number of replaced matches.</returns>
	/// <remarks>All replacements are one change, which can be undone in one step. Replacing in the selection keeps the changed
	///          selection selected.</remarks>
	/// <exception cref="System.Text.RegularExpressions.RegexMatchTimeoutException">Thrown when the regular expression takes too
	///                                                                            long.</exception>
	internal int _ReplaceAll(_TextSearch search, string replacement, bool inSelection)
	{
		SqlEditor editor = _Page._Editor;
		if(editor.ReadOnly) { return 0; }

		string text = editor.Text;
		int start = (inSelection ? editor.SelectionStart : 0);
		int end = (inSelection ? (editor.SelectionStart + editor.SelectionLength) : text.Length);
		if(search._ReplaceAll(text, start, end, replacement) is not { } r) { return 0; }

		if(_Tabs.SelectedTab != _Page) { _Tabs.SelectedTab = _Page; }
		editor.Select(r.Start, (r.End - r.Start));
		editor.InsertText(r.Text);
		if(inSelection)
		{
			editor.Select(start, ((end - start) + (r.Text.Length - (r.End - r.Start))));
		}
		else { editor.Select((r.Start + r.Text.Length), 0); }
		editor.ScrollToCaret();

		return r.Count;
	}


	/// <summary>Gets the text suggested for a search: the selected text of the editor or text box that has the focus.</summary>
	/// <returns>Returns the text, NULL if no text is selected or it spans more than one line.</returns>
	internal string? _GetSearchSuggestion()
	{
		if((_GetFocusedControl() is not TextBoxBase box) || (box.SelectionLength == 0)) { return null; }

		string rval = box.SelectedText;
		return (((rval.Length == 0) || (rval.IndexOfAny(['\r', '\n']) >= 0)) ? null : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Puts the sidebar on its side and the editor on the other, then arranges and sizes it.</summary>
	private void _ArrangeSidebar()
	{
		_ArrangingSidebar = true;
		try
		{
			_SplitMain.SuspendLayout();
			_SplitMain.Panel1Collapsed = false;
			_SplitMain.Panel2Collapsed = false;
			if(_SplitEditor.Parent != _EditorPanel) { _EditorPanel.Controls.Add(_SplitEditor); }
			if(_SidebarTabs.Parent != _SidebarPanel) { _SidebarPanel.Controls.Add(_SidebarTabs); }
			if((_Explorer.Parent is SplitterPanel) && (_Explorer.Parent != _SidebarPanel)) { _SidebarPanel.Controls.Add(_Explorer); }
			_SplitMain.FixedPanel = (_SidebarRight ? FixedPanel.Panel2 : FixedPanel.Panel1);
		}
		finally
		{
			_SplitMain.ResumeLayout();
			_ArrangingSidebar = false;
		}
		_UpdateSidebar();
		_ApplySidebarWidth();
	}


	/// <summary>Arranges the sidebar: with panels in it, the explorer is a tab of its own; without, the explorer fills it. The
	///          sidebar is hidden while it shows nothing.</summary>
	private void _UpdateSidebar()
	{
		bool panels = _SidebarTabs.TabPages.OfType<_PanelPage>().Any();
		_ArrangingSidebar = true;
		try
		{
			if(panels)
			{
				if(_ExplorerVisible)
				{
					if(!_SidebarTabs.TabPages.Contains(_ExplorerPage)) { _SidebarTabs.TabPages.Insert(0, _ExplorerPage); }
					if(_Explorer.Parent != _ExplorerPage) { _ExplorerPage.Controls.Add(_Explorer); }
				}
				else if(_SidebarTabs.TabPages.Contains(_ExplorerPage)) { _SidebarTabs.TabPages.Remove(_ExplorerPage); }
				_SidebarTabs.Visible = true;
			}
			else
			{
				if(_SidebarTabs.TabPages.Contains(_ExplorerPage)) { _SidebarTabs.TabPages.Remove(_ExplorerPage); }
				if(_Explorer.Parent != _SidebarPanel) { _SidebarPanel.Controls.Add(_Explorer); }
				_SidebarTabs.Visible = false;
			}
		}
		finally { _ArrangingSidebar = false; }

		bool show = (_ExplorerVisible || panels);
		bool collapsed = _SidebarCollapsed;
		_SidebarCollapsed = (!show);
		if(show && collapsed) { _ApplySidebarWidth(); }
	}


	/// <summary>Gives the sidebar its saved width (<see cref="_Settings._SidebarWidth"/>), as far as the window allows.</summary>
	private void _ApplySidebarWidth()
	{
		if(_SidebarCollapsed || IsDisposed) return;

		int total = (_SplitMain.Width - _SplitMain.SplitterWidth);
		int min = _SplitMain.Panel1MinSize;
		if(total < (2 * min)) return;

		int width = Math.Clamp(LogicalToDeviceUnits(_Settings._SidebarWidth), min, (total - min));
		_ArrangingSidebar = true;
		try
		{
			_SplitMain.SplitterDistance = (_SidebarRight ? (total - width) : width);
		}
		catch(Exception ex) when ((ex is ArgumentOutOfRangeException) || (ex is InvalidOperationException)) {}
		finally { _ArrangingSidebar = false; }
	}


	/// <summary>Shows the tab of the explorer, if it is in the tabs of the sidebar, and gives it the focus.</summary>
	private void _FocusExplorer()
	{
		if(_SidebarTabs.TabPages.Contains(_ExplorerPage)) { _SidebarTabs.SelectedTab = _ExplorerPage; }
		_Explorer.Focus();
	}


	/// <summary>Updates the texts of the sidebar after the language has changed.</summary>
	private void _UpdateSidebarTexts()
	{
		_ExplorerPage.Text = ("rqoon:sidebar.explorer".LookUp("Explorer") + _ScriptTabControl._BUTTON_SPACE);
		_MenuViewSidebarRight.Text = "rqoon:menu.view.sidebarright".LookUp("Sidebar on the Ri&ght");
	}


	/// <summary>Adds the panels and the menu commands of the plug-ins to the menus.</summary>
	/// <remarks>The panels come first, so that their shortcuts are in use for the commands.</remarks>
	private void _AddPlugInMenus()
	{
		PlugInHost? host = _Program._Host;
		if(host is null) return;

		if(host.Panels.Count > 0) { _PanelManager = new(this, host.Panels, _MenuMain, _MenuView, _MenuViewFavorites); }
		if(host.MenuCommands.Count > 0) { _PlugInMenuCommands = new(this, _MenuMain, _PlugInPlace, _MenuWindow, _TableMenu, _EditorMenu, _LogMenu, host.MenuDefinitions, host.MenuCommands); }
	}


	/// <summary>Raises the RunCompleted event of the window for plug-ins, after the run has been completed.</summary>
	/// <param name="e">Event arguments.</param>
	private void _RaiseRunCompleted(PlugInRunEventArgs e)
	{
		if(IsDisposed || (!IsHandleCreated)) return;
		BeginInvoke(() => _PlugInWindow._OnRunCompleted(e));
	}


	/// <summary>Gets the rank of a tab: tabs are ordered by rank, tabs of the same rank in the order they have been added.</summary>
	/// <param name="tab">Tab.</param>
	/// <returns>Returns the rank.</returns>
	private int _GetTabRank(TabPage tab)
	{
		if(tab is _PanelPage panel)
		{
			return panel._Panel.Position switch
			{
				PlugInPanelPosition.BEFORE_SCRIPTS => 0,
				PlugInPanelPosition.AFTER_SCRIPTS => 2,
				PlugInPanelPosition.AFTER_BIND_VARIABLES => 4,
				_ => 7
			};
		}
		if(tab == _BindTab) { return 3; }
		if(tab == _HistoryTab) { return 5; }
		if(tab == _FavoritesTab) { return 6; }
		return 1;
	}


	/// <summary>Adds a tab at the place of its rank: before the first tab of a higher rank.</summary>
	/// <param name="tab">Tab.</param>
	private void _InsertTab(TabPage tab)
	{
		int rank = _GetTabRank(tab);
		TabPage? next = _Tabs.TabPages.Cast<TabPage>().FirstOrDefault(m => _GetTabRank(m) > rank);
		if(next is null)
		{
			_Tabs.TabPages.Add(tab);
		}
		else { _Tabs.TabPages.Insert(_Tabs.TabPages.IndexOf(next), tab); }
	}


	/// <summary>Gets the place of plug-in commands in a menu.</summary>
	/// <param name="menu">Menu.</param>
	/// <returns>Returns the menu and the item after which the commands are inserted, NULL to append them.</returns>
	private (ToolStripMenuItem Menu, ToolStripItem? After) _PlugInPlace(PlugInMenu menu)
	{
		return menu switch
		{
			PlugInMenu.FILE => (_MenuFile, _MenuFileRecent),
			PlugInMenu.EDIT => (_MenuEdit, null),
			PlugInMenu.QUERY => (_MenuQuery, _MenuQueryStopOnError),
			PlugInMenu.VIEW => (_MenuView, _MenuViewTransactionLog),
			PlugInMenu.DATA => (_MenuData, null),
			PlugInMenu.TOOLS => (_MenuTools, _MenuToolsNewShell),
			_ => (_MenuHelp, _MenuHelpOn)
		};
	}


	/// <summary>Gets the innermost control that has the focus in the window, or would have it if the window were active.</summary>
	/// <returns>Returns the control, NULL if none.</returns>
	private Control? _GetFocusedControl()
	{
		Control? rval = ActiveControl;
		while((rval is ContainerControl c) && (c.ActiveControl is not null)) { rval = c.ActiveControl; }
		return rval;
	}


	/// <summary>Gets the focus and the selection, to find out whether they have changed since the last match.</summary>
	/// <returns>Returns the state.</returns>
	private object? _GetFindState()
	{
		return _GetFocusedControl() switch
		{
			TextBoxBase box => (box, box.SelectionStart, box.SelectionLength),
			DataGridView grid => (grid, grid.CurrentCellAddress),
			ListView list => (list, list.FocusedItem?.Index),
			TreeView tree => (tree, tree.SelectedNode),
			Control c => c,
			_ => null
		};
	}


	/// <summary>Gets the index of the first search target that matches a condition.</summary>
	/// <param name="targets">Search targets.</param>
	/// <param name="match">Condition.</param>
	/// <returns>Returns the index, -1 if no target matches.</returns>
	private static int _IndexOf(IReadOnlyList<_SearchTarget> targets, Func<_SearchTarget, bool> match)
	{
		for(int i = 0; i < targets.Count; i++)
		{
			if(match(targets[i])) { return i; }
		}
		return -1;
	}


	/// <summary>Updates the title of the window: the short title of the window, followed by the name of the script of the selected
	///          tab.</summary>
	private void _UpdateTitle()
	{
		if(_History.Count == 0) return;

		_ScriptPage page = _Page;
		string title = ((_Number > 1) ? $"{_Caption}: {page._Caption}" : $"{_Caption} ({page._Caption})") + " - " + "rqoon:app.name".LookUp("rqoon");
		if(Text != title) { Text = title; }
	}


	/// <summary>Adds a new empty tab and selects it.</summary>
	/// <returns>Returns the tab.</returns>
	/// <remarks>The tab gets the smallest number from 1 that no other tab has.</remarks>
	private _ScriptPage _AddPage()
	{
		int n = 1;
		while(_Pages.Any(m => m._Number == n)) { n++; }

		_ScriptPage rval = new(n);
		rval._StateChanged += _Page_StateChanged;
		rval._Results.StatementActivated += _Results_StatementActivated;
		rval._SessionChanged += _Page_SessionChanged;
		rval._Editor.FilesDropped += _Editor_FilesDropped;
		rval._Executed += _Page_Executed;
		rval._Results.LogContextMenuStrip = _LogMenu;
		rval._Results.TableContextMenuStrip = _TableMenu;
		rval._Editor.ContextMenuStrip = _EditorMenu;
		rval._Editor.MouseDown += _Editor_MouseDown;
		rval._Editor.SelectionChanged += _Editor_Changed;
		rval._Editor.TextChanged += _Editor_Changed;
		rval._Results.EditTargetFactory = (t, ct) => _GetEditTargetAsync(rval, t, ct);
		rval._Results.RowCommandInterpreter = () => rval._Interpreter;
		rval._Results.ConfigureRowCommand = _ConfigureRowCommand;
		rval._Results.EditStateChanged += _Results_EditStateChanged;
		rval._Editor.ZoomChanged += (s, e) => _Settings._SetZoom(script: rval._Editor.Zoom);
		rval._Results.OutputZoomChanged += (s, e) => _Settings._SetZoom(output: rval._Results.OutputZoom);
		rval._Results.TableZoomChanged += (s, e) => _Settings._SetZoom(tables: rval._Results.TableZoom);
		rval._Results.ApplyRequested += _Results_ApplyRequested;
		rval._BindVariables = _BindVariables;
		if(_Connection is not null) { rval._Use(_Connection); }
		rval._Editor.CatalogCache = _CatalogCache;
		_ApplySettings(rval);

		_SplitEditor.Panel2.Controls.Add(rval._Results);

		_RemovingPage = true;
		try
		{
			_InsertTab(rval);
			_Tabs.SelectedTab = rval;
		}
		finally { _RemovingPage = false; }

		_ShowPage(rval);
		return rval;
	}


	/// <summary>Shows the results of the selected tab and updates the title.</summary>
	/// <param name="page">Selected tab.</param>
	private void _ShowPage(_ScriptPage page)
	{
		_History.Remove(page);
		_History.Add(page);
		_UpdateTitle();
		_UpdateState();
		if(page == _ShownPage) return;

		page._Results.Visible = true;
		if(_ShownPage is not null) { _ShownPage._Results.Visible = false; }
		_ShownPage = page;
		_PlugInWindow._OnScriptTabChanged();
	}


	/// <summary>Makes the window of an explorer command save and restore its size and position, one layout per kind of window.</summary>
	/// <param name="form">Window; its name is the name of the layout.</param>
	private void _ConfigureCommandDialog(Form form)
	{
		WindowLayoutProvider layout = new(form) { ConfigFile = _Settings._LayoutFileName, LayoutName = form.Name, AutoRestore = _LayoutEnabled, AutoSave = _LayoutEnabled };
		form.Disposed += (s, e) => layout.Dispose();
	}


	/// <summary>Adds the services of the application to the context of a row command of a result (for example "Edit Document…"):
	///          the editor settings, the layout of its window, "Copy to Editor" and the catalog cache.</summary>
	/// <param name="context">Context.</param>
	/// <remarks>The table editor uses it as well.</remarks>
	internal void _ConfigureRowCommand(SqlRowCommandContext context)
	{
		context.ConfigureEditor = _ConfigureCommandEditor;
		context.ConfigureDialog = _ConfigureCommandDialog;
		context.CopyToEditor = _InsertIntoEditor;
		context.CatalogCache = _CatalogCache;
	}


	/// <summary>Applies the editor settings to an editor in the window of an explorer command.</summary>
	/// <param name="editor">Editor.</param>
	/// <remarks>The current statement is not highlighted; these editors hold one statement or a part of one.</remarks>
	private static void _ConfigureCommandEditor(SqlEditor editor)
	{
		editor.SyntaxHighlighting = _Settings._SyntaxHighlighting;
		editor.BoldKeywords = _Settings._BoldKeywords;
		editor.HighlightMatchingBraces = _Settings._MatchBraces;
		editor.AutoCompletionOnTyping = _Settings._CompletionOnTyping;
		editor.CompletionAcceptOnSpace = _Settings._CompletionSpace;
		editor.ParameterHelp = _Settings._ParameterHelp;
		editor.KeywordCase = _Settings._KeywordCase;
		editor.CompletionUsage = _Settings._CompletionUsage;
		_Settings._ApplyColors(editor.Colors);
	}


	/// <summary>Applies the settings of the editor and the results to a tab.</summary>
	/// <param name="page">Tab.</param>
	private static void _ApplySettings(_ScriptPage page)
	{
		page._Editor.HighlightCurrentStatement = _Settings._HighlightStatement;
		page._Editor.SyntaxHighlighting = _Settings._SyntaxHighlighting;
		page._Editor.BoldKeywords = _Settings._BoldKeywords;
		page._Editor.HighlightMatchingBraces = _Settings._MatchBraces;
		page._Editor.AutoCompletionOnTyping = _Settings._CompletionOnTyping;
		page._Editor.CompletionAcceptOnSpace = _Settings._CompletionSpace;
		page._Editor.ParameterHelp = _Settings._ParameterHelp;
		page._Editor.KeywordCase = _Settings._KeywordCase;
		page._Editor.CompletionUsage = _Settings._CompletionUsage;
		page._Results.SyntaxHighlighting = _Settings._SyntaxHighlighting;
		page._Results.BoldKeywords = _Settings._BoldKeywords;
		page._Results.Activation = _Settings._Activation;
		page._Results.EchoStatements = _Settings._EchoStatements;
		page._Results.ColumnSeparators = _Settings._ColumnSeparators;
		page._Results.ColumnNames = _Settings._ColumnNames;
		page._Results.AlternatingRowColors = _Settings._AlternatingRows;
		page._Editor.Zoom = _Settings._ScriptZoom;
		page._Results.OutputZoom = _Settings._OutputZoom;
		page._Results.TableZoom = _Settings._TableZoom;
		_Settings._ApplyColors(page._Editor.Colors);
		_Settings._ApplyColors(page._Results.SyntaxColors);
	}


	/// <summary>Applies the settings to the previews of the history and the favorites tab and the limit to the history.</summary>
	private void _ApplyHistorySettings()
	{
		foreach(SqlEditor i in new[] { _HistoryTab._Preview, _FavoritesTab._Preview })
		{
			i.SyntaxHighlighting = _Settings._SyntaxHighlighting;
			i.BoldKeywords = _Settings._BoldKeywords;
			_Settings._ApplyColors(i.Colors);
		}
		if(_StatementHistory is SqlHistory h) { h.MaxCount = _Settings._HistoryLimit; }
	}


	/// <summary>Shows or hides the bind variables tab; the setting applies to new windows.</summary>
	/// <param name="visible">Determines if the tab is shown.</param>
	private void _SetBindVariablesVisible(bool visible)
	{
		_BindVariablesVisible = visible;
		_Settings._ShowBindVariables = visible;
		_Settings._Save();
	}


	/// <summary>Shows or hides the history tab; the setting applies to new windows.</summary>
	/// <param name="visible">Determines if the tab is shown.</param>
	private void _SetHistoryVisible(bool visible)
	{
		_HistoryVisible = visible;
		_Settings._ShowHistory = visible;
		_Settings._Save();
	}


	/// <summary>Shows or hides the favorites tab; the setting applies to new windows.</summary>
	/// <param name="visible">Determines if the tab is shown.</param>
	private void _SetFavoritesVisible(bool visible)
	{
		_FavoritesVisible = visible;
		_Settings._ShowFavorites = visible;
		_Settings._Save();
	}


	/// <summary>Shows or hides the bind variables, the history or the favorites tab or the tab of a plug-in panel. The tabs are
	///          placed by their rank (see <see cref="_GetTabRank"/>); hiding the selected tab selects the script tab selected
	///          last.</summary>
	/// <param name="tab">Tab.</param>
	/// <param name="visible">Determines if the tab is shown.</param>
	/// <remarks>The tab of a panel at the position <see cref="PlugInPanelPosition.SIDEBAR"/> is shown in the sidebar.</remarks>
	internal void _SetTabVisible(TabPage tab, bool visible)
	{
		bool sidebar = ((tab is _PanelPage panel) && (panel._Panel.Position == PlugInPanelPosition.SIDEBAR));
		if(_SidebarTabs.TabPages.Contains(tab) && ((!visible) || (!sidebar)))
		{
			_SidebarTabs.TabPages.Remove(tab);
			_UpdateSidebar();
		}
		if(visible && sidebar)
		{
			_SetMainTabVisible(tab, false);
			if(!_SidebarTabs.TabPages.Contains(tab))
			{
				_SidebarTabs.TabPages.Add(tab);
				_UpdateSidebar();
			}
			return;
		}
		_SetMainTabVisible(tab, visible);
	}


	/// <summary>Shows or hides a tab among the script tabs (see <see cref="_SetTabVisible"/>).</summary>
	/// <param name="tab">Tab.</param>
	/// <param name="visible">Determines if the tab is shown.</param>
	private void _SetMainTabVisible(TabPage tab, bool visible)
	{
		if(visible == _Tabs.TabPages.Contains(tab)) return;

		if(visible)
		{
			_RemovingPage = true;
			try
			{
				TabPage? current = _Tabs.SelectedTab;
				_InsertTab(tab);
				if((current is not null) && (_Tabs.SelectedTab != current)) { _Tabs.SelectedTab = current; }
			}
			finally { _RemovingPage = false; }
			return;
		}

		bool selected = (_Tabs.SelectedTab == tab);
		_ScriptPage page = _Page;
		_RemovingPage = true;
		try
		{
			_Tabs.TabPages.Remove(tab);
			if(selected) { _Tabs.SelectedTab = page; }
		}
		finally { _RemovingPage = false; }

		if(selected)
		{
			_ShowPage(page);
			if(Visible) { page._Editor.Focus(); }
		}
	}


	/// <summary>Gets if a tab is the history or the favorites tab.</summary>
	/// <param name="tab">Tab.</param>
	/// <returns>Returns TRUE for the history and the favorites tab, otherwise returns FALSE.</returns>
	private bool _IsListTab(TabPage? tab)
	{
		return ((tab is not null) && ((tab == _HistoryTab) || (tab == _FavoritesTab)));
	}


	/// <summary>Gives the focus to the list of the history or the favorites tab.</summary>
	/// <param name="tab">Tab.</param>
	private void _FocusListTab(TabPage? tab)
	{
		if(tab == _HistoryTab)
		{
			_HistoryTab._FocusList();
		}
		else if(tab == _FavoritesTab) { _FavoritesTab._FocusList(); }
	}


	/// <summary>Reloads the history or the favorites tab.</summary>
	/// <param name="tab">Tab.</param>
	/// <returns>Returns a task that completes when the tab has been reloaded.</returns>
	private Task _ReloadListTabAsync(TabPage? tab)
	{
		if(tab == _HistoryTab) { return _HistoryTab._ReloadAsync(); }
		if(tab == _FavoritesTab) { return _FavoritesTab._ReloadAsync(); }
		return Task.CompletedTask;
	}


	/// <summary>Updates the localized texts of the context menu of the run logs.</summary>
	private void _UpdateLogMenuTexts()
	{
		_LogMenuFavorite.Text = "rqoon:favorites.add".LookUp("Add to &Favorites…");
	}


	/// <summary>Gets the text that Query &gt; Add to Favorites adds: the selection of the editor, or the statement at the cursor.</summary>
	/// <returns>Returns the text, NULL if there is none.</returns>
	private string? _GetFavoriteText()
	{
		SqlEditor editor = _Page._Editor;
		string text = editor.SelectedText;

		if(string.IsNullOrWhiteSpace(text)) { text = (editor.GetCurrentStatement()?.Text ?? string.Empty); }
		return (string.IsNullOrWhiteSpace(text) ? null : text.Trim());
	}


	/// <summary>Waits until the statements recorded in the background have been written to the history.</summary>
	/// <returns>Returns a task that completes when the history has been written.</returns>
	/// <remarks>Errors are written to the error log, and a warning is shown once per session.</remarks>
	private async Task _FlushHistoryAsync()
	{
		if(_StatementHistory is not SqlHistory history) return;

		try
		{
			await history.FlushAsync();
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "history: write");
			_Program._WarnOnce("history.write", "rqoon:history.writefailed".LookUp("Statements could not be written to the history: $ERROR", ("ERROR", ex.Message)));
		}
	}


	/// <summary>Gets the connection file of a connection.</summary>
	/// <param name="connection">Connection.</param>
	/// <returns>Returns the connection file, NULL if the connection is not part of a file.</returns>
	private static ConnectionFile? _GetConnectionFile(IDbProvider connection)
	{
		try
		{
			return connection.Parent?.File;
		}
		catch(InvalidOperationException) { return null; }
	}


	/// <summary>Opens the history of the connection according to its history mode, if it has not been opened or the history mode has
	///          changed, and shows it in the history tab.</summary>
	/// <remarks>An encrypted history is opened as soon as the connection file is unlocked.</remarks>
	private void _UpdateHistory()
	{
		IDbProvider? connection = _Connection;
		SqlHistory? old = _StatementHistory;
		SqlHistory? history = old;

		bool keep = ((old is not null) && (connection is not null) && (old.ConnectionId == connection.Id) &&
					 (connection.HistoryMode == (old.IsEncrypted ? DbHistoryMode.ENCRYPTED : DbHistoryMode.PLAIN)));
		if(!keep)
		{
			history = null;
			if(connection is not null)
			{
				try
				{
					history = _Program._HistoryStore.Open(connection, _GetConnectionFile(connection));
				}
				catch(Exception ex)
				{
					ErrorLog.Write(ex, "history: open " + connection.Name);
					_Program._WarnOnce("history.open:" + connection.Id, "rqoon:history.openfailed".LookUp("The history of $NAME could not be opened: $ERROR",
																										   ("NAME", connection.Name), ("ERROR", ex.Message)));
				}
			}
			if(history is not null)
			{
				history.MaxCount = _Settings._HistoryLimit;
				history.WriteFailed += _StatementHistory_WriteFailed;
			}
			_StatementHistory = history;
		}

		_HistoryTab._SetHistory(history, connection?.Name, connection?.Language);
		if((!keep) && (old is not null))
		{
			old.WriteFailed -= _StatementHistory_WriteFailed;
			old.DisposeAsync().Forget("history: dispose");
		}

		_UpdateFavorites(connection);
		_RecallList._SetSources(_StatementHistory, _StatementFavorites);
	}


	/// <summary>Opens the favorites of the connection, if they have not been opened or the encryption of the connection file has
	///          changed, and shows them in the favorites tab.</summary>
	/// <param name="connection">Connection, NULL if the window has none.</param>
	/// <remarks>The favorites of a connection with an encrypted connection file are opened as soon as the file is unlocked.</remarks>
	private void _UpdateFavorites(IDbProvider? connection)
	{
		SqlFavorites? old = _StatementFavorites;
		SqlFavorites? favorites = old;
		ConnectionFile? file = ((connection is null) ? null : _GetConnectionFile(connection));
		bool encrypted = (file?.IsEncrypted ?? false);

		bool keep = ((old is not null) && (connection is not null) && (old.ConnectionId == connection.Id) && (old.IsEncrypted == encrypted) &&
					 ((!encrypted) || (!file!.IsLocked)));
		if(!keep)
		{
			favorites = null;
			if(connection is not null)
			{
				try
				{
					favorites = _Program._HistoryStore.OpenFavorites(connection, file);
				}
				catch(Exception ex)
				{
					ErrorLog.Write(ex, "favorites: open " + connection.Name);
					_Program._WarnOnce("favorites.open:" + connection.Id, "rqoon:favorites.openfailed".LookUp("The favorites of $NAME could not be opened: $ERROR",
																											   ("NAME", connection.Name), ("ERROR", ex.Message)));
				}
			}
			_StatementFavorites = favorites;
		}

		_FavoritesTab._SetFavorites(favorites, connection?.Name, connection?.Language);
		if((!keep) && (old is not null)) { old.DisposeAsync().Forget("favorites: dispose"); }
	}


	/// <summary>Opens the list that recalls favorites and statements of the history for the cursor position of the selected script
	///          tab.</summary>
	/// <returns>Returns a task that completes when the list has been shown; if there is nothing to recall from, the status bar
	///          says why.</returns>
	internal async Task _RecallAsync()
	{
		_UpdateHistory();
		if(!_RecallList._HasSources)
		{
			_ShowMessage((_Connection is null) ? "rqoon:favorites.noconnection".LookUp("The window has no connection.")
											   : "rqoon:recall.none".LookUp("There is no history and the favorites are not available."));
			return;
		}

		await _RecallList._OpenAsync(_Page._Editor);
	}


	/// <summary>Adds a statement to the favorites of the connection after asking for its optional name.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="ask">Determines if the name is asked for.</param>
	/// <returns>Returns the favorite, NULL if it has not been added; the status bar shows the result.</returns>
	internal async Task<SqlFavorite?> _AddToFavoritesAsync(string? text, bool ask = true)
	{
		if(string.IsNullOrWhiteSpace(text)) return null;

		_UpdateHistory();
		if(_StatementFavorites is null)
		{
			_ShowMessage((_Connection is null) ? "rqoon:favorites.noconnection".LookUp("The window has no connection.")
											   : "rqoon:favorites.locked".LookUp("The favorites are available while the connection file is unlocked."));
			return null;
		}

		SqlFavorite? rval = await _FavoritesTab._AddAsync(text, ask);
		if((rval is not null) && (!IsDisposed)) { _ShowMessage("rqoon:favorites.added".LookUp("Added to the favorites: $NAME", ("NAME", rval.DisplayName))); }
		return rval;
	}


	/// <summary>Saves the script of a tab.</summary>
	/// <param name="page">Tab.</param>
	/// <param name="path">Path, NULL to save it to its file; a script without a file is saved under a name chosen by the user.</param>
	/// <returns>Returns TRUE if the script has been saved, FALSE if the user has cancelled or the file could not be written; the
	///          error has been shown.</returns>
	private bool _SaveScript(_ScriptPage page, string? path = null)
	{
		if((path is null) && (page._File is null)) { return _SaveScriptAs(page); }

		_ScriptFile file = ((path is null) ? page._File! : ((page._File is null) ? new _ScriptFile(Path.GetFullPath(path)) : page._File._WithPath(path)));
		try
		{
			page._Save(file);
		}
		catch(Exception ex)
		{
			_Program._ShowError(this, "rqoon:script.savefailed".LookUp("The script $FILE could not be saved: $MESSAGE",
																	   ("FILE", file._Path), ("MESSAGE", ex.Message)));
			return false;
		}

		_Recent.Add(file._Path);
		_ShowMessage("rqoon:script.saved".LookUp("Saved $FILE.", ("FILE", file._Name)));
		return true;
	}


	/// <summary>Saves the script of a tab under a name chosen by the user.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the script has been saved, FALSE if the user has cancelled or the file could not be written.</returns>
	private bool _SaveScriptAs(_ScriptPage page)
	{
		using SaveFileDialog d = new()
		{
			Filter = "rqoon:script.filter".LookUp("SQL scripts (*.sql)|*.sql|All files (*.*)|*.*"),
			DefaultExt = "sql",
			AddExtension = true,
			OverwritePrompt = true,
			InitialDirectory = (_GetScriptDirectory() ?? string.Empty),
			FileName = (page._File?._Name ?? string.Empty)
		};
		if(d.ShowDialog(this) != DialogResult.OK) { return false; }

		return _SaveScript(page, d.FileName);
	}


	/// <summary>Returns the SQL window of a tab.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns the window.</returns>
	private static _SqlWindow _WindowOf(_ScriptPage page)
	{
		return (_SqlWindow) page.FindForm()!;
	}


	/// <summary>Returns the names of tabs for a question, one per line; tabs of several windows are named with their window.</summary>
	/// <param name="pages">Tabs.</param>
	/// <param name="all">Tabs the question is about; if they belong to several windows, the window names are added.</param>
	/// <param name="changes">Determines if the number of uncommitted changes is added to every name.</param>
	/// <returns>Returns the names.</returns>
	private static string _GetNames(IEnumerable<_ScriptPage> pages, IEnumerable<_ScriptPage> all, bool changes = false)
	{
		bool windows = (all.Select(_WindowOf).Distinct().Count() > 1);
		return string.Join("\n", pages.Select(m =>
		{
			string rval = (windows ? $"{_WindowOf(m)._Caption}: {m._Title}" : m._Title);
			if(changes)
			{
				int count = m._ChangeCount;
				rval += " " + ((count == 1) ? "rqoon:sql.changes1".LookUp("(1 change)") : "rqoon:sql.changes".LookUp("($COUNT changes)", ("COUNT", count)));
			}
			return rval;
		}));
	}


	/// <summary>Determines if the user is asked to save the unsaved changes of a tab, according to the setting "Ask to save
	///          changes before closing".</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the user is asked, otherwise returns FALSE.</returns>
	private static bool _NeedsSave(_ScriptPage page)
	{
		if(!page._Modified) { return false; }

		return _Settings._AskSave switch
		{
			_SavePrompt.ALWAYS => true,
			_SavePrompt.FILES => (page._File is not null),
			_ => false
		};
	}


	/// <summary>Asks before tabs are closed: first to cancel running scripts, then to apply pending changes of results, then to
	///          commit or roll back uncommitted changes, then to save unsaved changes. Each question covers all tabs concerned.</summary>
	/// <param name="owner">Window that shows the questions.</param>
	/// <param name="pages">Tabs, also of other windows.</param>
	/// <returns>Returns TRUE if the tabs can be closed, FALSE if the user has cancelled or committing or saving has failed.</returns>
	private static async Task<bool> _ConfirmCloseAsync(_SqlWindow owner, IReadOnlyList<_ScriptPage> pages)
	{
		if(!await _ConfirmCancelAsync(owner, pages)) { return false; }
		if(!await _ConfirmEditsAsync(owner, pages)) { return false; }
		if(!await _ConfirmTransactionsAsync(owner, pages)) { return false; }

		return _ConfirmSave(owner, pages);
	}


	/// <summary>Asks to cancel the scripts running in tabs, and cancels them on request.</summary>
	/// <param name="owner">Window that shows the question.</param>
	/// <param name="pages">Tabs, also of other windows.</param>
	/// <returns>Returns TRUE if no script is running anymore, FALSE if the user has cancelled.</returns>
	private static async Task<bool> _ConfirmCancelAsync(_SqlWindow owner, IReadOnlyList<_ScriptPage> pages)
	{
		List<_ScriptPage> running = pages.Where(m => m._Running is not null).ToList();
		if(running.Count == 0) { return true; }

		if(running.Count == 1) { _WindowOf(running[0])._Page = running[0]; }
		string text = ((running.Count == 1) ? "rqoon:sql.stoprunning".LookUp("A script is running in $NAME. Cancel it?", ("NAME", _GetNames(running, pages)))
											: "rqoon:sql.stoprunningall".LookUp("Scripts are running in:\n\n$NAMES\n\nCancel them?", ("NAMES", _GetNames(running, pages))));
		if(ThemedMessageBox.Show(owner, text, "rqoon:sql.execute".LookUp("Execute"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
		{
			return false;
		}

		List<Task> tasks = running.Select(m => m._RunTask).OfType<Task>().ToList();
		foreach(_ScriptPage i in running) { _WindowOf(i)._Cancel(i); }
		foreach(Task i in tasks)
		{
			try
			{
				await i;
			}
			catch(Exception) {}
		}
		return (!owner.IsDisposed);
	}


	/// <summary>Asks to apply the pending changes of the results of tabs, and applies them on request; otherwise they are
	///          discarded.</summary>
	/// <param name="owner">Window that shows the question; its <see cref="_EditAnswer"/> answers it if it is set.</param>
	/// <param name="pages">Tabs, also of other windows.</param>
	/// <returns>Returns TRUE if the tabs can be closed, FALSE if the user has cancelled or applying has failed.</returns>
	private static async Task<bool> _ConfirmEditsAsync(_SqlWindow owner, IReadOnlyList<_ScriptPage> pages)
	{
		List<_ScriptPage> edited = pages.Where(m => (!m.IsDisposed) && m._Results.HasPendingChanges).ToList();
		if(edited.Count == 0) { return true; }

		if(edited.Count == 1) { _WindowOf(edited[0])._Page = edited[0]; }
		string text = ((edited.Count == 1) ? "rqoon:data.pending".LookUp("The results in $NAME have pending changes.\n\nApply them?", ("NAME", _GetNames(edited, pages)))
										   : "rqoon:data.pendingall".LookUp("The results in the following tabs have pending changes:\n\n$NAMES\n\nApply them?",
																			("NAMES", _GetNames(edited, pages))));
		DialogResult answer = (owner._EditAnswer ?? ThemedMessageBox.Show(owner, text, "rqoon:data.caption".LookUp("Edit Data"), MessageBoxButtons.YesNoCancel,
																		  MessageBoxIcon.Warning));
		if(answer == DialogResult.No) { return true; }
		if(answer != DialogResult.Yes) { return false; }

		foreach(_ScriptPage i in edited)
		{
			_SqlWindow w = _WindowOf(i);
			foreach(SqlTableChanges j in i._Results.GetPendingChanges())
			{
				SqlRun? run = await w._ApplyChangesAsync(i, j);
				if((run is null) || (run.ErrorCount > 0) || j.HasChanges || w.IsDisposed)
				{
					if(!w.IsDisposed) { w._Page = i; }
					return false;
				}
			}
		}
		return (!owner.IsDisposed);
	}


	/// <summary>Asks to commit or roll back the uncommitted changes of tabs, and commits or rolls them back.</summary>
	/// <param name="owner">Window that shows the question.</param>
	/// <param name="pages">Tabs, also of other windows.</param>
	/// <returns>Returns TRUE if no tab has uncommitted changes anymore, FALSE if the user has cancelled or committing has
	///          failed.</returns>
	private static async Task<bool> _ConfirmTransactionsAsync(_SqlWindow owner, IReadOnlyList<_ScriptPage> pages)
	{
		List<_ScriptPage> changes = pages.Where(m => (!m.IsDisposed) && m._HasChanges).ToList();
		if(changes.Count == 0) { return true; }

		if(changes.Count == 1) { _WindowOf(changes[0])._Page = changes[0]; }
		string text = ((changes.Count == 1) ? "rqoon:sql.uncommitted".LookUp("The transaction in $NAME has uncommitted changes.\n\nCommit them?", ("NAME", _GetNames(changes, pages, true)))
											: "rqoon:sql.uncommittedall".LookUp("The transactions in the following tabs have uncommitted changes:\n\n$NAMES\n\nCommit them?",
																				("NAMES", _GetNames(changes, pages, true))));
		bool commit;
		switch(ThemedMessageBox.Show(owner, text, "rqoon:sql.transaction".LookUp("Transaction"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning))
		{
			case DialogResult.Yes:
				commit = true;
				break;
			case DialogResult.No:
				commit = false;
				break;
			default:
				return false;
		}

		foreach(_ScriptPage i in changes)
		{
			if(!await _WindowOf(i)._EndTransactionAsync(i, commit)) { return false; }
		}
		return (!owner.IsDisposed);
	}


	/// <summary>Asks to save the unsaved changes of tabs, and saves them on request; the setting "Ask to save changes before
	///          closing" determines which tabs are asked for.</summary>
	/// <param name="owner">Window that shows the question; its <see cref="_SaveAnswer"/> answers it if it is set.</param>
	/// <param name="pages">Tabs, also of other windows.</param>
	/// <returns>Returns TRUE if the tabs can be closed, FALSE if the user has cancelled or saving has failed.</returns>
	private static bool _ConfirmSave(_SqlWindow owner, IReadOnlyList<_ScriptPage> pages)
	{
		List<_ScriptPage> modified = pages.Where(m => (!m.IsDisposed) && _NeedsSave(m)).ToList();
		if(modified.Count == 0) { return true; }

		if(modified.Count == 1) { _WindowOf(modified[0])._Page = modified[0]; }
		string text = ((modified.Count == 1) ? "rqoon:script.savechanges".LookUp("Save the changes to $FILE?", ("FILE", _GetNames(modified, pages)))
											 : "rqoon:script.savechangesall".LookUp("Save the changes to the following scripts?\n\n$FILES", ("FILES", _GetNames(modified, pages))));
		DialogResult answer = (owner._SaveAnswer ?? ThemedMessageBox.Show(owner, text, "rqoon:script.save".LookUp("Save"), MessageBoxButtons.YesNoCancel,
																		  MessageBoxIcon.Question));
		if(answer == DialogResult.No) { return true; }
		if(answer != DialogResult.Yes) { return false; }

		foreach(_ScriptPage i in modified)
		{
			_SqlWindow w = _WindowOf(i);
			w._Page = i;
			if(!w._SaveScript(i)) { return false; }
		}
		return true;
	}


	/// <summary>Asks for a script and opens it.</summary>
	private void _AskOpenScript()
	{
		using OpenFileDialog d = new()
		{
			Filter = "rqoon:script.filter".LookUp("SQL scripts (*.sql)|*.sql|All files (*.*)|*.*"),
			InitialDirectory = (_GetScriptDirectory() ?? string.Empty)
		};
		if(d.ShowDialog(this) != DialogResult.OK) return;

		_OpenScriptFrom(d.FileName);
	}


	/// <summary>Gets the files that are dragged over the window.</summary>
	/// <param name="e">Event arguments.</param>
	/// <returns>Returns the paths of the files, NULL if no files are dragged. Folders are left out.</returns>
	private static string[]? _GetDroppedFiles(DragEventArgs e)
	{
		if(e.Data?.GetData(DataFormats.FileDrop) is not string[] paths) { return null; }

		string[] rval = paths.Where(File.Exists).ToArray();
		return ((rval.Length == 0) ? null : rval);
	}


	/// <summary>Opens files that have been dropped on the window as scripts, like "File &gt; Open": the first one in the selected tab
	///          if it is empty, the others in new tabs; scripts that are open already are selected and reloaded.</summary>
	/// <remarks>The files are opened after the drag operation has ended, so messages do not block the drag source.</remarks>
	/// <param name="files">Paths of the files.</param>
	private void _OpenDroppedFiles(IReadOnlyList<string> files)
	{
		BeginInvoke(() =>
		{
			if(IsDisposed) return;

			MultiFormApplicationContext.ActivateForm(this);
			foreach(string i in files) { _OpenScriptFrom(i); }
		});
	}


	/// <summary>Opens a script chosen by the user. If it is open already, its window is activated and its tab selected instead,
	///          and it is reloaded (see <see cref="_ReopenScript"/>).</summary>
	/// <param name="path">Path.</param>
	private void _OpenScriptFrom(string path)
	{
		if(_Program._FindScriptWindow(path) is _SqlWindow w)
		{
			if(w != this) { MultiFormApplicationContext.ActivateForm(w); }
			w._ReopenScript(path);
			return;
		}

		_OpenScript(path);
	}


	/// <summary>Gets the directory for the file dialogs: the directory of the script of the selected tab, otherwise of the last
	///          recent script.</summary>
	/// <returns>Returns the directory, NULL if none is known.</returns>
	private string? _GetScriptDirectory()
	{
		string? path = (_Page._File?._Path ?? _Recent.Items.FirstOrDefault()?.Key);
		return ((path is null) ? null : Path.GetDirectoryName(path));
	}


	/// <summary>Sets the localized texts of the recent list.</summary>
	private void _UpdateRecentTexts()
	{
		_Recent.ClearText = "rqoon:recent.clear".LookUp("&Clear List");
		_Recent.EmptyText = "rqoon:recent.empty".LookUp("(Empty)");
		_Recent.OpenText = "rqoon:recent.open".LookUp("&Open");
		_Recent.PinText = "rqoon:recent.pin".LookUp("&Pin to List");
		_Recent.UnpinText = "rqoon:recent.unpin".LookUp("&Unpin from List");
		_Recent.RemoveText = "rqoon:recent.remove".LookUp("&Remove from List");
	}


	/// <summary>Updates the status bar with the state of the connection of the window and the transaction of the selected
	///          tab.</summary>
	private void _UpdateState()
	{
		_UpdateCatalogCache();
		_UpdateHistory();
		if(_History.Count == 0) return;

		_UpdateCurrentDatabase();
		_UpdateEditState();
		if(_HasChanges)
		{
			_SetStatus(_IconTransaction, _LabelTransaction, _ImageChanges, "rqoon:state.changecount".LookUp("Uncommitted changes: $COUNT", ("COUNT", _Page._ChangeCount)), true);
		}
		else if((_Mode == SqlTransactionMode.MANUAL) || _HasTransaction)
		{
			_SetStatus(_IconTransaction, _LabelTransaction, _ImageManual, ((_Mode == SqlTransactionMode.MANUAL) ? "rqoon:state.manual".LookUp("Manual commit")
																										 : "rqoon:state.transaction".LookUp("Transaction open")), true);
			if(_HasTransaction) { _IconTransaction.ToolTipText = _LabelTransaction.ToolTipText = "rqoon:state.transaction".LookUp("Transaction open"); }
		}
		else { _SetStatus(_IconTransaction, _LabelTransaction, _ImageAutoCommit, "rqoon:state.autocommit".LookUp("Auto-commit"), true); }

		if(_Provider is null)
		{
			_SetStatus(_IconState, _LabelState, _ImageDisconnected, "rqoon:state.none".LookUp("Not connected"), true);
			_LabelConnection.Text = _LabelConnection.ToolTipText = string.Empty;
			return;
		}

		switch(_GetConnectionState())
		{
			case DbProviderState.OPENING:
				_SetStatus(_IconState, _LabelState, _ImageConnecting, "rqoon:state.opening".LookUp("Connecting…"), true);
				break;
			case DbProviderState.OPEN:
				_SetStatus(_IconState, _LabelState, _ImageConnected, "rqoon:state.open".LookUp("Connected"), false);
				break;
			case DbProviderState.BROKEN:
				_SetStatus(_IconState, _LabelState, _ImageDisconnected, "rqoon:state.broken".LookUp("Connection lost"), true);
				break;
			default:
				_SetStatus(_IconState, _LabelState, _ImageDisconnected, "rqoon:state.closed".LookUp("Disconnected"), true);
				break;
		}

		string? file = _Connection?.Parent?.File.Path;
		string provider = _Provider.Descriptor.DisplayName;
		if((_Provider is IDbHostProvider host) && (host.GuestProduct is string guest)) { provider += " → " + guest; }
		if(_GetSshText() is string ssh)
		{
			provider += "  |  " + ssh;
			_IconState.ToolTipText = _LabelState.ToolTipText = (_LabelState.ToolTipText + " (" + ssh + ")");
		}
		_LabelConnection.Text = provider + "  |  " + (file ?? "rqoon:sql.notsaved".LookUp("not saved"));
		_LabelConnection.ToolTipText = file;
	}


	/// <summary>Gets the text for the status bar that says the connection runs through an SSH tunnel.</summary>
	/// <returns>Returns the text, for example <c>SSH alex@bastion</c>; NULL if the connection does not use an SSH tunnel.</returns>
	private string? _GetSshText()
	{
		if((_Provider is not DbProviderBase p) || (!p.SshEnabled) || (!p.SupportsSshTunnel)) { return null; }

		string server = (p.SshHost.Trim() + (((p.SshPort <= 0) || (p.SshPort == DbSsh.DEFAULT_PORT)) ? string.Empty : (":" + p.SshPort.ToString())));
		return "rqoon:state.ssh".LookUp("SSH $user@$server", ("user", p.SshUser.Trim()), ("server", server));
	}


	/// <summary>Shows the database and the schema of the selected tab as the current database and schema in the explorer, for
	///          example after <c>USE</c> or <c>SET search_path</c>.</summary>
	/// <remarks>While a script of the tab runs, the explorer keeps the database and schema shown before. If the tab is not
	///          connected, the explorer shows the database and schema of the connection of the window; the same applies to the
	///          schema if the provider does not know it (<see cref="IDbProvider.CurrentSchema"/>).</remarks>
	private void _UpdateCurrentDatabase()
	{
		_ScriptPage page = _Page;
		if(page._Running is not null) { return; }

		string? database = null, schema = null;
		try
		{
			IDbProvider? p = page._Provider;
			if(p?.State == DbProviderState.OPEN)
			{
				database = p.Connection.Database;
				schema = p.CurrentSchema;
			}
		}
		catch(Exception) { database = schema = null; }

		_Explorer.CurrentDatabase = database;
		_Explorer.CurrentSchema = schema;
	}


	/// <summary>Sets the icon and the text of a state in the status bar.</summary>
	/// <param name="icon">Icon label; the icons are at the beginning of the status bar.</param>
	/// <param name="label">Text label.</param>
	/// <param name="image">Image.</param>
	/// <param name="text">Text; it is always the tool tip.</param>
	/// <param name="showText">Determines if the text is shown.</param>
	private static void _SetStatus(ToolStripStatusLabel icon, ToolStripStatusLabel label, Image image, string text, bool showText)
	{
		if(icon.Image != image) { icon.Image = image; }
		icon.ToolTipText = label.ToolTipText = text;
		label.Text = (showText ? text : string.Empty);
	}


	/// <summary>Asks to apply the pending changes of the results of a tab before an execution replaces them; pinned tables keep
	///          their changes.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the script can be executed, FALSE if the user has cancelled or applying has failed.</returns>
	private async Task<bool> _ConfirmReplaceEditsAsync(_ScriptPage page)
	{
		IReadOnlyList<SqlTableChanges> pending = page._Results.GetPendingChanges(true);
		if(pending.Count == 0) { return true; }

		DialogResult answer = (_EditAnswer ?? ThemedMessageBox.Show(this, "rqoon:data.replace".LookUp("Results with pending changes are replaced.\n\nApply the changes first?"),
																	"rqoon:data.caption".LookUp("Edit Data"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning));
		if(answer == DialogResult.No) { return true; }
		if(answer != DialogResult.Yes)
		{
			_ShowMessage("rqoon:data.notexecuted".LookUp("Not executed: the results have pending changes."));
			return false;
		}

		foreach(SqlTableChanges i in pending)
		{
			SqlRun? run = await _ApplyChangesAsync(page, i);
			if((run is null) || (run.ErrorCount > 0) || i.HasChanges) { return false; }
		}
		return true;
	}


	/// <summary>Computes the edit target of a result of a tab, with the interpreter of the tab and the catalog of the window.</summary>
	/// <param name="page">Tab.</param>
	/// <param name="table">Result.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the target; a result cannot be edited while the tab or the window has no connection.</returns>
	private Task<SqlEditTarget> _GetEditTargetAsync(_ScriptPage page, SqlTable table, CancellationToken cancellationToken)
	{
		if((page._Interpreter is ISqlInterpreter interpreter) && (_CatalogCache is SqlCatalogCache cache)) { return interpreter.GetEditTargetAsync(table, cache, cancellationToken); }
		return Task.FromResult(SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.UNKNOWN_TABLE));
	}


	/// <summary>Shows the number of rows of the selected result table and the number of rows with pending changes of the selected
	///          tab in the status bar.</summary>
	private void _UpdateEditState()
	{
		if(_History.Count == 0) return;

		(string text, string tip) = _GetEditStateText(_Page._Results);
		if(_LabelEdits.Text != text) { _LabelEdits.Text = text; }
		if(_LabelEdits.ToolTipText != tip) { _LabelEdits.ToolTipText = tip; }
	}


	/// <summary>Updates the texts of the edit items of the context menu of the result tables.</summary>
	private void _UpdateTableMenuTexts()
	{
		_TableMenuEdit.Text = "rqoon:menu.data.edit".LookUp("&Edit Data");
		_TableMenuApply.Text = "rqoon:menu.data.apply".LookUp("&Apply Changes");
		_TableMenuDiscard.Text = "rqoon:menu.data.discard".LookUp("&Discard Changes");
		_TableMenuShowSql.Text = "rqoon:menu.data.showsql".LookUp("Show &SQL…");
		_TableMenuAddRow.Text = "rqoon:menu.data.addrow".LookUp("Add &Row");
		_TableMenuDeleteRows.Text = "rqoon:menu.data.deleterows".LookUp("De&lete Rows");
		_TableMenuSetNull.Text = "rqoon:menu.data.setnull".LookUp("Set &NULL");
		_TableMenuRevert.Text = "rqoon:menu.data.revert".LookUp("Re&vert");
		_TableMenuRefresh.Text = _MenuDataRefresh.Text = "rqoon:menu.data.refresh".LookUp("Refres&h Data");
		_TableMenuEditValue.Text = _MenuDataEditValue.Text = "rqoon:menu.data.editvalue".LookUp("Edit Val&ue…");
		_TableMenuLoadValue.Text = _MenuDataLoadValue.Text = "rqoon:menu.data.loadvalue".LookUp("Load from &File…");
		_TableMenuSaveValue.Text = _MenuDataSaveValue.Text = "rqoon:menu.data.savevalue".LookUp("Save t&o File…");
	}


	/// <summary>Shows and focuses a pane for Alt+1 to Alt+4: the explorer, the bind variables, the history or the favorites.</summary>
	/// <param name="keyData">Keys.</param>
	/// <returns>Returns TRUE if the keys belong to a pane, otherwise returns FALSE.</returns>
	/// <remarks>A hidden pane is shown and focused, a shown pane is focused; a pane that has the focus already is hidden, as in
	///          the View menu.</remarks>
	private bool _ShowPane(Keys keyData)
	{
		switch(keyData)
		{
			case Keys.Alt | Keys.D1:
				if((!_ExplorerVisible) || _Explorer.ContainsFocus) { _MenuViewExplorer_Click(this, EventArgs.Empty); }
				else { _FocusExplorer(); }
				return true;
			case Keys.Alt | Keys.D2:
				if((!_BindVariablesVisible) || ((_Tabs.SelectedTab == _BindTab) && _BindTab.ContainsFocus)) { _MenuViewBindVariables_Click(this, EventArgs.Empty); }
				else
				{
					_Tabs.SelectedTab = _BindTab;
					_BindTab._FocusGrid();
				}
				return true;
			case Keys.Alt | Keys.D3:
				if((!_HistoryVisible) || ((_Tabs.SelectedTab == _HistoryTab) && _HistoryTab.ContainsFocus)) { _MenuViewHistory_Click(this, EventArgs.Empty); }
				else
				{
					_Tabs.SelectedTab = _HistoryTab;
					_HistoryTab._FocusList();
				}
				return true;
			case Keys.Alt | Keys.D4:
				if((!_FavoritesVisible) || ((_Tabs.SelectedTab == _FavoritesTab) && _FavoritesTab.ContainsFocus)) { _MenuViewFavorites_Click(this, EventArgs.Empty); }
				else
				{
					_Tabs.SelectedTab = _FavoritesTab;
					_FavoritesTab._FocusList();
				}
				return true;
		}
		return false;
	}


	/// <summary>Creates the context menu of the SQL editors.</summary>
	/// <remarks>The items stand for items of the Query and Edit menus: they take over their texts, images and states when the menu
	///          opens and execute them. The edit items are bound to the edit commands, like those of the Edit menu. As in the other
	///          context menus, no shortcuts are shown.</remarks>
	private void _CreateEditorMenu()
	{
		ToolStripMenuItem[][] groups = [[_MenuQueryExecuteStatement, _MenuQueryExecute, _MenuQueryExplain, _MenuQueryCancel],
										[_MenuEditUndo, _MenuEditRedo],
										[_MenuEditCut, _MenuEditCopy, _MenuEditPaste, _MenuEditDelete, _MenuEditSelectAll],
										[_MenuEditFind, _MenuEditReplace],
										[_MenuQueryFavorite, _MenuQueryRecall]];

		foreach(ToolStripMenuItem[] i in groups)
		{
			if(_EditorMenu.Items.Count > 0) { _EditorMenu.Items.Add(new ToolStripSeparator()); }
			foreach(ToolStripMenuItem j in i)
			{
				ToolStripMenuItem item = new(j.Text, j.Image) { Name = j.Name };
				if(_Edit.GetEditCommand(j) is EditCommand command) { _Edit.SetEditCommand(item, command); }
				else
				{
					ToolStripMenuItem main = j;
					item.Click += (s, e) => main.PerformClick();
				}
				_EditorMenuItems[item] = j;
				_EditorMenu.Items.Add(item);
			}
		}
		_EditorMenu.Opening += _EditorMenu_Opening;
	}


	/// <summary>Sets the images of the menu items, also of the items the designer has given images, so that the dark variants are
	///          found (<see cref="_DarkImages"/>).</summary>
	private void _SetImages()
	{
		(ToolStripItem Item, string Image)[] images = [(_MenuFileNewWindow, "_MenuNewWindow"), (_MenuFileNewTab, "_MenuNewTab"),
													   (_MenuFileOpenScript, "_MenuOpen"), (_MenuFileSave, "_MenuFileSave"),
													   (_MenuFileSaveAs, "_MenuFileSaveAs"), (_MenuFileCloseWindow, "_MenuCloseWindow"),
													   (_MenuFileCloseTab, "_MenuFileCloseTab"), (_MenuFileConnections, "_MenuFileConnections"),
													   (_MenuFileConnectAdHoc, "_MenuFileConnectionAdHoc"), (_MenuFileConnect, "_MenuFileConnect"),
													   (_MenuFileDisconnect, "_MenuFileDisconnect"), (_MenuFileExit, "_MenuFileExit"),
													   (_MenuEditFind, "_MenuEditFind"), (_MenuEditFindNext, "_MenuEditFindNext"),
													   (_MenuEditFindPrevious, "_MenuEditFindPrevious"), (_MenuEditReplace, "_MenuEditReplace"),
													   (_MenuQueryFavorite, "_MenuQueryFavorite"), (_MenuQueryRecall, "_MenuQueryRecall"),
													   (_MenuDataEdit, "_MenuDataEdit"), (_TableMenuEdit, "_MenuDataEdit"),
													   (_MenuDataRefresh, "_MenuViewRefresh"), (_TableMenuRefresh, "_MenuViewRefresh"),
													   (_MenuDataApply, "_MenuDataApply"), (_TableMenuApply, "_MenuDataApply"),
													   (_MenuDataDiscard, "_MenuDataDiscard"), (_TableMenuDiscard, "_MenuDataDiscard"),
													   (_MenuDataShowSql, "_MenuDataShowSql"), (_TableMenuShowSql, "_MenuDataShowSql"),
													   (_MenuDataAddRow, "_MenuDataAddRow"), (_TableMenuAddRow, "_MenuDataAddRow"),
													   (_MenuDataDeleteRows, "_MenuDataDeleteRows"), (_TableMenuDeleteRows, "_MenuDataDeleteRows"),
													   (_MenuDataSetNull, "_MenuDataSetNull"), (_TableMenuSetNull, "_MenuDataSetNull"),
													   (_MenuDataRevert, "_MenuEditUndo"), (_TableMenuRevert, "_MenuEditUndo"),
													   (_MenuDataEditValue, "_MenuDataEditValue"), (_TableMenuEditValue, "_MenuDataEditValue"),
													   (_MenuDataLoadValue, "_MenuFileOpenFile"), (_TableMenuLoadValue, "_MenuFileOpenFile"),
													   (_MenuDataSaveValue, "_MenuFileSave"), (_TableMenuSaveValue, "_MenuFileSave"),
													   (_MenuDataEditTable, "_MenuDataEditTable"), (_MenuViewBindVariables, "_MenuViewBindVariables"),
													   (_MenuViewHistory, "_MenuViewHistory"), (_MenuViewFavorites, "_MenuViewFavorites"),
													   (_MenuViewRefreshExplorer, "_MenuViewRefresh"), (_MenuViewRefresh, "_MenuViewRefresh"),
													   (_MenuViewOutput, "_MenuViewOutput"), (_MenuViewLog, "_MenuViewRunLog"),
													   (_MenuViewTransactionLog, "_MenuViewTransactionLog"), (_MenuViewPinTab, "_MenuViewPinResult"),
													   (_MenuViewCloseTab, "_MenuFileCloseTab"), (_MenuToolsHistory, "_MenuViewHistory"),
													   (_MenuToolsHistoryInsert, "_MenuToolsCopyToEditor"), (_MenuToolsHistoryPreview, "_MenuToolsPreview"),
													   (_MenuToolsHistoryFavorite, "_MenuQueryFavorite"), (_MenuToolsHistoryClear, "_MenuToolsClearHistory"),
													   (_MenuToolsFavorites, "_MenuViewFavorites"), (_MenuToolsFavoritesInsert, "_MenuToolsCopyToEditor"),
													   (_MenuToolsFavoritesPreview, "_MenuToolsPreview"), (_MenuToolsFavoritesEdit, "_MenuToolsEdit"),
													   (_MenuToolsOpenShell, "_MenuToolsShell"), (_MenuToolsNewShell, "_MenuToolsNewShell"),
													   (_MenuToolsPlugIns, "_MenuToolsPlugIns"), (_LogMenuFavorite, "_MenuQueryFavorite")];

		foreach((ToolStripItem item, string image) in images) { _DarkImages._Set(item, image); }
	}


	/// <summary>Enables the edit items of the Data menu or the context menu of the result tables for the selected table; the text of
	///          a cell that is edited is taken over first.</summary>
	/// <remarks>Edit Data is disabled for a table that is known not to be editable, for example the result of a view; its tool tip
	///          says why. While the check is still running, it stays enabled.</remarks>
	/// <param name="results">Results the items apply to.</param>
	/// <param name="items">Items: Edit Data, Apply Changes, Discard Changes, Show SQL, Add Row, Delete Rows, Set NULL, Revert, Edit
	///                     Value, Load from File, Save to File, Refresh Data.</param>
	private void _UpdateDataItems(SqlResultView results, params ToolStripMenuItem[] items)
	{
		results.EndCellEdit();
		bool idle = (_Page._Running is null);
		bool table = (results.SelectedTable is not null);
		bool editing = results.IsEditingSelected;
		SqlTableChanges? changes = results.SelectedChanges;
		bool pending = (changes?.HasChanges ?? false);

		items[0].Enabled = (table && idle && (editing || results.CanEditSelected || (results.SelectedEditTarget is null)));
		items[0].Checked = editing;
		items[0].ToolTipText = ((table && (!editing)) ? (results.SelectedEditRestrictionText ?? string.Empty) : string.Empty);
		items[1].Enabled = (idle && pending && (_Provider is not null));
		items[2].Enabled = (idle && editing);
		items[3].Enabled = pending;
		items[4].Enabled = (idle && editing && (changes?.Target.CanInsert ?? false));
		items[5].Enabled = (idle && editing);
		items[6].Enabled = (idle && editing);
		items[7].Enabled = (idle && editing);
		items[8].Enabled = (idle && results.HasCurrentCellSelected);
		items[3].Text = _GetShowSqlText(results.Language);
		items[8].Text = _GetValueItemText(results);
		items[9].Enabled = (idle && results.CanChangeValueSelected);
		items[10].Enabled = results.HasValueSelected;
		items[11].Enabled = (idle && table && results.CanPinSelected && (_Provider is not null));
	}


	/// <summary>Gets the text of Show SQL: languages that are no SQL show the name of their statements, for example "Show Shell…"
	///          for MongoDB (<see cref="ISqlLanguage.StatementsTitle"/>).</summary>
	/// <param name="language">Language of the results, NULL if unknown.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetShowSqlText(ISqlLanguage? language)
	{
		return ((language?.StatementsTitle is string title) ? "rqoon:menu.data.showstatements".LookUp("Show &$name…", ("name", title))
															 : "rqoon:menu.data.showsql".LookUp("Show &SQL…"));
	}


	/// <summary>Gets the text of Edit Value: "View Value" while the value of the current cell cannot be changed.</summary>
	/// <param name="results">Results.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetValueItemText(SqlResultView results)
	{
		return (results.CanChangeValueSelected ? "rqoon:menu.data.editvalue".LookUp("Edit Val&ue…") : "rqoon:menu.data.viewvalue".LookUp("View Val&ue…"));
	}


	/// <summary>Gets the results the context menu of the result tables has been opened for, or the results of the selected tab.</summary>
	/// <param name="sender">Menu item that has been clicked, NULL if none.</param>
	/// <returns>Returns the results.</returns>
	private SqlResultView _GetDataResults(object? sender)
	{
		if((sender is ToolStripItem item) && (item.Owner == _TableMenu) && (_TableMenu.SourceControl?.Parent?.Parent is SqlResultView results)) { return results; }
		return _Results;
	}


	/// <summary>Gets the state of the connection as the window shows it: the state of the connection of the window, or
	///          <see cref="DbProviderState.BROKEN"/> if it is open but the connection of the selected tab has been lost.</summary>
	/// <returns>Returns the state, NULL if the window has no connection.</returns>
	private DbProviderState? _GetConnectionState()
	{
		if(_Provider is null) { return null; }
		if((_Provider.State == DbProviderState.OPEN) && (_Page._Provider?.State == DbProviderState.BROKEN)) { return DbProviderState.BROKEN; }
		return _Provider.State;
	}


	/// <summary>Asks the user to reconnect if the connection is closed or lost and a script is to be executed.</summary>
	/// <returns>Returns TRUE if the script can be executed: the connection is open or opening, it is reconnected automatically or
	///          the user has agreed. Returns FALSE if the user has declined.</returns>
	/// <remarks>The connection is not opened here; executing opens it.</remarks>
	private bool _ConfirmReconnect()
	{
		if((_GetConnectionState() is not (DbProviderState.CLOSED or DbProviderState.BROKEN)) || _Settings._AutoReconnect) { return true; }

		if(ThemedMessageBox.Show(this, "rqoon:sql.reconnect".LookUp("$NAME is not connected. Connect now?", ("NAME", _Caption)),
								 "rqoon:sql.execute".LookUp("Execute"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
		{
			return true;
		}

		_ShowMessage("rqoon:sql.notexecuted".LookUp("Not executed: $NAME is not connected.", ("NAME", _Caption)));
		return false;
	}


	/// <summary>Gets the query of Show Data for a catalog item: for tables the query of the table editor
	///          (<see cref="ISqlInterpreter.GetTableQueryAsync"/>), so that the result contains the key and can be edited, otherwise
	///          the query of the item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the query.</returns>
	private async Task<string> _GetDataQueryAsync(ICatalogItem item)
	{
		if((item is ITableItem table) && SqlCatalogCache.IsTable(item) && (_Page._Interpreter is ISqlInterpreter interpreter))
		{
			try
			{
				return await interpreter.GetTableQueryAsync(table);
			}
			catch(Exception) {}
		}
		return (item.Query ?? string.Empty);
	}


	/// <summary>Gets if the table editor can be opened for a catalog item: it is a table that can be updated, and the window has a
	///          connection.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE if the item can be edited, otherwise returns FALSE.</returns>
	private bool _CanEditTable(ICatalogItem item)
	{
		return ((_Connection is not null) && (item is ITableItem table) && table.IsUpdatable);
	}


	/// <summary>Hides the definition and details tabs of the results; pinned definitions stay.</summary>
	private void _HideDefinition()
	{
		_DefinitionTimer.Stop();
		_DefinitionActivate = false;
		if(IsDisposed) return;

		foreach(_ScriptPage i in _Pages)
		{
			i._Results.ShowDefinitionAsync(null).Forget();
			i._Results.ShowDetailsAsync(null).Forget();
		}
	}


	/// <summary>Gets if the explorer offers the properties of a catalog item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns FALSE for folders, otherwise returns TRUE.</returns>
	private static bool _HasDetails(ICatalogItem item)
	{
		return ((item.Kind.Base ?? item.Kind) != CatalogKind.Folder);
	}


	/// <summary>Gets if the explorer offers the definition of a catalog item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns FALSE for folders, servers and schemas, otherwise returns TRUE.</returns>
	private static bool _HasDefinition(ICatalogItem item)
	{
		CatalogKind kind = (item.Kind.Base ?? item.Kind);
		return ((kind != CatalogKind.Folder) && (kind != CatalogKind.Server) && (kind != CatalogKind.Schema));
	}


	/// <summary>Shows the definition of a catalog item in the definition tab of the selected tab and brings it to the front.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns a task that completes when the definition is shown; the status bar shows why if it is not.</returns>
	private async Task _ShowDefinitionAsync(ICatalogItem item)
	{
		_DefinitionTimer.Stop();
		_DefinitionActivate = false;
		if(!await _Results.ShowDefinitionAsync(item, true)) { await _GetDefinitionAsync(item); }
	}


	/// <summary>Inserts text into the editor of the selected tab and puts the focus into it.</summary>
	/// <param name="text">Text.</param>
	internal void _InsertIntoEditor(string text)
	{
		_ScriptPage page = _Page;

		_Tabs.SelectedTab = page;
		page._Editor.InsertText(text);
		page._Editor.Focus();
	}


	/// <summary>Inserts the name or the qualified name of a catalog item into the editor; for a folder with columns the names of
	///          the columns.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="qualified">Determines if the qualified name is inserted.</param>
	/// <returns>Returns a task that completes when the name has been inserted.</returns>
	private async Task _InsertNameAsync(ICatalogItem item, bool qualified)
	{
		string? text;
		try
		{
			text = await CatalogTreeView.GetCopyTextAsync(item, qualified);
		}
		catch(Exception ex)
		{
			_ShowMessage("rqoon:sql.loadfailed".LookUp("$NAME could not be loaded: $MESSAGE", ("NAME", item.Name), ("MESSAGE", ex.Message)));
			return;
		}
		if((!string.IsNullOrEmpty(text)) && (!IsDisposed)) { _InsertIntoEditor(text); }
	}


	/// <summary>Opens a script in a new tab, or in the selected tab if it is blank.</summary>
	/// <param name="text">Script.</param>
	internal void _OpenScriptTab(string text)
	{
		_ScriptPage page = (_Page._IsBlank ? _Page : _AddPage());

		_Tabs.SelectedTab = page;
		page._Editor.Text = text;
		page._Editor.Focus();
	}


	/// <summary>Loads the definition of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the definition, NULL if the item has none or it could not be loaded; the status bar shows why.</returns>
	private async Task<string?> _GetDefinitionAsync(ICatalogItem item)
	{
		string? rval = null;
		Exception? error = null;

		try
		{
			rval = await Task.Run(() => item.GetDefinitionAsync().AsTask()).ConfigureAwait(false);
		}
		catch(Exception ex) { error = ex; }
		await new _ControlThreadAwaiter(this);

		if(error is not null)
		{
			_ShowMessage("rqoon:sql.definitionfailed".LookUp("The definition of $NAME could not be loaded: $MESSAGE", ("NAME", item.DisplayName), ("MESSAGE", error.Message)));
			return null;
		}

		if(string.IsNullOrWhiteSpace(rval))
		{
			_ShowMessage("rqoon:sql.nodefinition".LookUp("$NAME has no definition.", ("NAME", item.DisplayName)));
			return null;
		}
		return rval;
	}


	/// <summary>Gives the editors a catalog cache for the catalog of the window connection, or none while it is not open; the
	///          names of the objects are loaded in the background.</summary>
	private void _UpdateCatalogCache()
	{
		ICatalog? catalog = ((_Provider?.State == DbProviderState.OPEN) ? _Provider.Catalog : null);
		if(ReferenceEquals(catalog, _CatalogCache?.Catalog)) return;

		_CatalogCache = ((catalog is null) ? null : new SqlCatalogCache(catalog));
		foreach(_ScriptPage i in _Pages) { i._Editor.CatalogCache = _CatalogCache; }

		_CatalogCache?.LoadAsync().ContinueWith(m => m.Exception, TaskContinuationOptions.OnlyOnFaulted);
	}


	/// <summary>Opens a connection of the window or of a tab.</summary>
	/// <param name="p">Connection, NULL if the window has no connection.</param>
	/// <returns>Returns TRUE if the connection is open, otherwise returns FALSE; the error has been shown.</returns>
	/// <remarks>Changes of the connection made by explorer commands (<see cref="_ConnectionChanges"/>) are applied to it.</remarks>
	private async Task<bool> _OpenAsync(IDbProvider? p)
	{
		if(p is null) { return false; }
		if(p.State == DbProviderState.OPENING) { return false; }
		if(p.State == DbProviderState.OPEN)
		{
			await _ApplyConnectionChangesAsync(p);
			return true;
		}

		_ShowMessage(string.Empty);
		try
		{
			if(p.State == DbProviderState.BROKEN) { await p.CloseAsync(); }
			await p.OpenAsync();
			await _ApplyConnectionChangesAsync(p);
			return true;
		}
		catch(Exception ex)
		{
			if(IsDisposed || ((p != _Provider) && (!_Pages.Any(m => m._Provider == p)))) { return false; }

			_Program._CloseSplash();
			if(await ConnectionSignInDialog.SignInAsync(this, p, ex)) { return await _OpenAsync(p); }
			ErrorLog.Write(ex, "connect: " + p.Name);
			_ShowMessage("rqoon:sql.connectfailed".LookUp("Connecting failed: $MESSAGE", ("MESSAGE", DbErrors.GetMessage(ex, " "))));
			ThemedMessageBox.Show(this, "rqoon:sql.connectfailed.long".LookUp("$NAME could not be connected.\n\n$MESSAGE",
																			  ("NAME", p.Name), ("MESSAGE", DbErrors.GetMessage(ex))),
								  "rqoon:sql.connect".LookUp("Connect"), MessageBoxButtons.OK, MessageBoxIcon.Error);
			return false;
		}
	}


	/// <summary>Applies the changes of the connection made by explorer commands to a clone that does not have them yet; errors are
	///          shown in the status bar. The explorer is refreshed if its clone has changed.</summary>
	/// <param name="p">Clone.</param>
	/// <returns>Returns a task that completes when the changes have been applied.</returns>
	internal async Task _ApplyConnectionChangesAsync(IDbProvider p)
	{
		try
		{
			if(await _ConnectionChanges._ApplyAsync(p) && (p == _Provider) && (!IsDisposed)) { await _Explorer.RefreshItemAsync(null); }
		}
		catch(Exception ex)
		{
			if(!IsDisposed) { _ShowMessage("rqoon:sql.changefailed".LookUp("The connection could not be changed: $MESSAGE", ("MESSAGE", ex.Message))); }
		}
	}


	/// <summary>Changes the connections of the window for an explorer command (<see cref="CatalogCommandContext.ConfigureConnections"/>):
	///          the clone of the explorer at once, the open tabs that do not run a script, the other clones when they are opened or
	///          before their next script. The state is updated afterwards, so the explorer marks the database of the selected tab
	///          at once, for example after "Switch to Database…".</summary>
	/// <param name="change">Change.</param>
	/// <param name="save">Determines if the change is applied to the saved connection as well and its file is saved.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the change has been applied.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the window has no connection.</exception>
	internal async Task _ConfigureConnectionsAsync(Func<IDbProvider, CancellationToken, Task> change, bool save, CancellationToken cancellationToken)
	{
		IDbProvider p = (_Provider ?? throw new InvalidOperationException("rqoon:favorites.noconnection".LookUp("The window has no connection.")));

		await _ConnectionChanges._AddAsync(change, p, cancellationToken);
		foreach(_ScriptPage i in _Pages.ToList())
		{
			if((i._Running is null) && (i._Provider?.State == DbProviderState.OPEN)) { await _ApplyConnectionChangesAsync(i._Provider); }
		}
		if(!IsDisposed) { _UpdateState(); }

		if(save && (_Connection is IConnectionItem { Parent: ConnectionFolder folder }))
		{
			await change(_Connection, cancellationToken);
			await folder.File.SaveAsync(cancellationToken);
		}
	}


	/// <summary>Makes the window and its tabs work with clones of a connection.</summary>
	/// <param name="connection">Connection.</param>
	/// <remarks>The changes of the connection made by explorer commands are kept for the same connection.</remarks>
	private void _Use(IDbProvider connection)
	{
		if(!ReferenceEquals(connection, _Connection)) { _ConnectionChanges._Clear(); }
		_Connection = connection;
		_Provider = connection.Clone();
		_Provider.StateChanged += _Provider_StateChanged;

		foreach(_ScriptPage i in _Pages) { i._Use(connection); }
		_BindTab._Language = connection.Language;
		_Explorer.Provider = _Provider;
		_HideDefinition();
		_UpdateHistory();
		_PlugInWindow._OnConnectionChanged();
	}


	/// <summary>Releases the clones of the connection of the window and its tabs: the explorer stops using its clone, they are
	///          closed and disposed.</summary>
	/// <param name="provider">Clone of the window.</param>
	/// <returns>Returns a task that completes when the connections have been released.</returns>
	private async Task _ReleaseAsync(IDbProvider provider)
	{
		provider.StateChanged -= _Provider_StateChanged;
		if(_Explorer.Provider == provider)
		{
			_Explorer.Provider = null;
			_HideDefinition();
		}

		foreach(_ScriptPage i in _Pages.ToList()) { await i._ReleaseAsync(); }
		if(!IsDisposed) { _UpdateState(); }

		try
		{
			await provider.CloseAsync();
		}
		catch(Exception) {}

		try
		{
			await provider.DisposeAsync();
		}
		catch(Exception) {}
	}


	/// <summary>Prepares releasing the connections of all tabs: running scripts are cancelled and uncommitted changes are
	///          committed or rolled back, both on request.</summary>
	/// <returns>Returns TRUE if the connections can be released, FALSE if the user has cancelled or committing has failed.</returns>
	private async Task<bool> _PrepareReleaseAsync()
	{
		List<_ScriptPage> pages = _Pages.ToList();

		return (await _ConfirmCancelAsync(this, pages)) && (await _ConfirmTransactionsAsync(this, pages));
	}


	/// <summary>Cancels the script running in a tab.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if a script was running, otherwise returns FALSE.</returns>
	private bool _Cancel(_ScriptPage page)
	{
		if(page._Running is null) { return false; }

		try
		{
			page._Running.Cancel();
		}
		catch(ObjectDisposedException) {}
		_ShowMessage("rqoon:sql.cancelling".LookUp("Cancelling…"));
		return true;
	}


	/// <summary>Commits or rolls back the open transaction of a tab.</summary>
	/// <param name="page">Tab.</param>
	/// <param name="commit">Determines if the transaction is committed; otherwise it is rolled back.</param>
	/// <returns>Returns TRUE if the transaction has been ended, otherwise returns FALSE; an error has been shown.</returns>
	private async Task<bool> _EndTransactionAsync(_ScriptPage page, bool commit)
	{
		IDbProvider? p = page._Provider;
		if((p?.Transaction is null) || (page._Running is not null)) { return false; }

		try
		{
			if(commit)
			{
				await p.CommitAsync();
			}
			else { await p.RollbackAsync(); }

			_ShowMessage(commit ? "rqoon:sql.committed".LookUp("Committed.") : "rqoon:sql.rolledback".LookUp("Rolled back."));
			_RefreshAfterDdl(page);
			return true;
		}
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			string text = (commit ? "rqoon:sql.commitfailed".LookUp("Commit failed: $MESSAGE", ("MESSAGE", ex.Message))
								  : "rqoon:sql.rollbackfailed".LookUp("Rollback failed: $MESSAGE", ("MESSAGE", ex.Message)));
			_ShowMessage(text);
			ThemedMessageBox.Show(this, text, "rqoon:sql.transaction".LookUp("Transaction"), MessageBoxButtons.OK, MessageBoxIcon.Error);
			return false;
		}
		finally
		{
			if(!IsDisposed) { _UpdateState(); }
		}
	}


	/// <summary>Shows the summary of a run in the status bar.</summary>
	/// <param name="run">Run.</param>
	private void _ShowRunMessage(SqlRun run)
	{
		string time = run.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture);
		int count = run.Results.OfType<SqlStatementFinished>().Count();

		if(run.IsCancelled)
		{
			_ShowMessage("rqoon:sql.cancelled".LookUp("Cancelled after $TIME s.", ("TIME", time)));
		}
		else if(run.ErrorCount > 0)
		{
			_ShowMessage("rqoon:sql.executederrors".LookUp("Statements executed: $COUNT, errors: $ERRORS, time: $TIME s.",
														   ("COUNT", count), ("ERRORS", run.ErrorCount), ("TIME", time)));
		}
		else { _ShowMessage("rqoon:sql.executed".LookUp("Statements executed: $COUNT, time: $TIME s.", ("COUNT", count), ("TIME", time))); }
	}


	/// <summary>Moves the cursor of the editor of a tab to the first error of a run.</summary>
	/// <param name="page">Tab the script has been executed in.</param>
	/// <param name="run">Run.</param>
	/// <remarks>Nothing happens if the script did not come from the editor or the text has been changed since. The editor gets the
	///          focus if the tab is selected.</remarks>
	private void _GoToError(_ScriptPage page, SqlRun run)
	{
		SqlError? e = run.Results.OfType<SqlError>().FirstOrDefault(m => m.Statement is not null);
		if(e is null) return;

		int pos = (e.Statement!.Start + Math.Clamp(e.Position ?? 0, 0, e.Statement.Length));
		if(_Select(page, pos, 0) && (page == _Page)) { page._Editor.Focus(); }
	}


	/// <summary>Selects a range of the last script of a tab in its editor.</summary>
	/// <param name="page">Tab.</param>
	/// <param name="start">Start position in the script.</param>
	/// <param name="length">Length.</param>
	/// <returns>Returns TRUE if the range has been selected, FALSE if the script did not come from the editor or the text has been
	///          changed since.</returns>
	private static bool _Select(_ScriptPage page, int start, int length)
	{
		if((page._RunOffset < 0) || (page._RunVersion != page._Version)) { return false; }

		start += page._RunOffset;
		if((start < 0) || ((start + length) > page._Editor.TextLength)) { return false; }

		page._Editor.Select(start, length);
		page._Editor.ScrollToCaret();
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] _ISearchWindow                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	Form _ISearchWindow._Form
	{
		get { return this; }
	}


	/// <inheritdoc/>
	/// <remarks>All parts can be searched.</remarks>
	_SearchTargets _ISearchWindow._SearchableTargets
	{
		get { return _SearchTargets.ALL; }
	}


	/// <inheritdoc/>
	/// <remarks>Replacing works in the editor of the selected script tab.</remarks>
	_SearchTargets _ISearchWindow._ReplaceTargets
	{
		get { return _SearchTargets.EDITOR; }
	}


	/// <inheritdoc/>
	bool _ISearchWindow._HasReplaceSelection
	{
		get { return (_Page._Editor.SelectionLength > 0); }
	}


	/// <inheritdoc/>
	Task<_SearchMatch?> _ISearchWindow._FindAsync(_TextSearch search, _SearchTargets kinds, bool backward, Action<int>? progress, CancellationToken cancellationToken)
	{
		return _FindAsync(search, kinds, backward, progress, cancellationToken);
	}


	/// <inheritdoc/>
	bool _ISearchWindow._ReplaceCurrent(_TextSearch search, string replacement)
	{
		return _ReplaceCurrent(search, replacement);
	}


	/// <inheritdoc/>
	int _ISearchWindow._ReplaceAll(_TextSearch search, string replacement, bool inSelection)
	{
		return _ReplaceAll(search, replacement, inSelection);
	}


	/// <inheritdoc/>
	string? _ISearchWindow._GetSearchSuggestion()
	{
		return _GetSearchSuggestion();
	}


	/// <inheritdoc/>
	void _ISearchWindow._ShowMessage(string text)
	{
		_ShowMessage(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Processes a command key: F5 refreshes the history or the favorites while their tab is selected (the script cannot
	///          be executed then; the menu shows F5 only for Query &gt; Execute); Ctrl+Tab and Ctrl+Shift+Tab select the next and
	///          the previous script tab, except in the results; Alt+1 to Alt+4 show and focus the explorer, the bind variables, the
	///          history and the favorites (<see cref="_ShowPane"/>).</summary>
	/// <param name="msg">Message.</param>
	/// <param name="keyData">Key.</param>
	/// <returns>Returns TRUE if the key has been processed, otherwise returns FALSE.</returns>
	/// <remarks>Ctrl+Alt+Space in a script editor opens the list that recalls favorites and statements of the history; while it is
	///          shown, it processes the keys that navigate and accept it first.</remarks>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if(_RecallList._ProcessKey(keyData)) { return true; }
		if((keyData == (Keys.Control | Keys.Alt | Keys.Space)) && (_Tabs.SelectedTab is _ScriptPage) && _Page._Editor.Focused)
		{
			_RecallAsync().Forget();
			return true;
		}
		if((keyData == Keys.F5) && _IsListTab(_Tabs.SelectedTab))
		{
			_MenuViewRefresh_Click(this, EventArgs.Empty);
			return true;
		}
		if((keyData is (Keys.Control | Keys.Tab) or (Keys.Control | Keys.Shift | Keys.Tab)) && (!_SplitEditor.Panel2.ContainsFocus))
		{
			int n = _Tabs.TabCount;
			_Tabs.SelectedIndex = ((_Tabs.SelectedIndex + (((keyData & Keys.Shift) == Keys.Shift) ? (n - 1) : 1)) % n);
			if(_IsListTab(_Tabs.SelectedTab))
			{
				_FocusListTab(_Tabs.SelectedTab);
			}
			else if(_Tabs.SelectedTab == _BindTab)
			{
				_BindTab._FocusGrid();
			}
			else if(_Tabs.SelectedTab is _PanelPage panel)
			{
				_PanelManager?._Focus(panel);
			}
			else { _Page._Editor.Focus(); }
			return true;
		}
		if(_ShowPane(keyData)) { return true; }
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <summary>Window activated: the title follows the name of the connection, which may have been changed. Scripts given on the
	///          command line of a running rqoon are opened in the window activated last.</summary>
	/// <param name="e">Event arguments.</param>
	protected override void OnActivated(EventArgs e)
	{
		base.OnActivated(e);
		if(DesignMode) return;

		_Program._LastWindow = this;
		_UpdateTitle();
		_FindWindow._Attach(this);
	}


	/// <summary>Window closed: the window stops following the language and releases the history and the favorites.</summary>
	/// <param name="e">Event arguments.</param>
	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		_Locale.Localized -= _Locale_Localized;
		_Settings._ZoomChanged -= _Settings_ZoomChanged;
		_ReleaseUpdates();
		if(_Program._LastWindow == this) { _Program._LastWindow = null; }
		_PlugInWindow._OnClosed();
		_PanelManager?._Release();
		_Recent.Dispose();
		_RunTimer.Dispose();
		_DefinitionTimer.Dispose();
		_ActionTimer.Dispose();
		if(!_BindVariablesVisible) { _BindTab.Dispose(); }
		if(!_HistoryVisible) { _HistoryTab.Dispose(); }
		if(!_FavoritesVisible) { _FavoritesTab.Dispose(); }
		_RecallList.Dispose();
		_LogMenu.Dispose();
		_TableMenu.Dispose();
		_EditorMenu.Dispose();
		if(_StatementHistory is SqlHistory history)
		{
			_StatementHistory = null;
			history.WriteFailed -= _StatementHistory_WriteFailed;
			history.DisposeAsync().Forget("history: dispose");
		}
		if(_StatementFavorites is SqlFavorites favorites)
		{
			_StatementFavorites = null;
			favorites.DisposeAsync().Forget("favorites: dispose");
		}
		base.OnFormClosed(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Handles the WriteFailed event of the history: a warning is shown once per session.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event is raised on a thread pool thread; <see cref="_Program._WarnOnce"/> shows the warning on the UI thread.</remarks>
	private void _StatementHistory_WriteFailed(object? sender, ErrorEventArgs e)
	{
		_Program._WarnOnce("history.write", "rqoon:history.writefailed".LookUp("Statements could not be written to the history: $ERROR", ("ERROR", e.GetException().Message)));
	}


	/// <summary>Window loaded: the window is placed and connects, or shows the connection dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _SqlWindow_Load(object? sender, EventArgs e)
	{
		if(DesignMode) return;

		_Program._Cascade(this, _Opener);
		ActiveControl = _Page._Editor;
		_PanelManager?._Initialize();
		_ApplySidebarWidth();
		BeginInvoke(() => _ApplySidebarWidth());
		if(_Provider is not null)
		{
			await _ConnectAsync();
		}
		else if(_ChooseOnLoad) { BeginInvoke(async () => await _ChooseConnectionAsync(_ChooseSelection)); }
	}


	/// <summary>Window closing: cells that are edited are ended (invalid texts are discarded), running scripts are cancelled,
	///          pending changes of results are applied, uncommitted changes are committed or rolled back and unsaved changes are
	///          saved, on request; then the connections are closed, then the window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _SqlWindow_FormClosing(object? sender, FormClosingEventArgs e)
	{
		if(DesignMode) return;
		if(_Released)
		{
			// a cell with an invalid value would fail the validation of the window and cancel closing
			e.Cancel = false;
			return;
		}
		foreach(_ScriptPage i in _Pages) { i._Results.EndCellEdits(); }
		if(_Closing)
		{
			e.Cancel = true;
			return;
		}
		if(_Provider is null)
		{
			if((!_Confirmed) && (!_ConfirmSave()))
			{
				e.Cancel = true;
				return;
			}
			_Closing = _Released = true;
			e.Cancel = false;
			return;
		}

		e.Cancel = true;

		_Closing = true;
		try
		{
			if((!await _CloseTableEditorsAsync()) || ((!_Confirmed) && (!await _ConfirmCloseAsync(this, _Pages.ToList()))))
			{
				_Closing = false;
				return;
			}
		}
		catch(Exception)
		{
			// the window must stay closable after an unexpected error; the exception handler shows the error
			_Closing = false;
			throw;
		}

		_ShowMessage("rqoon:sql.closing".LookUp("Disconnecting…"));
		IDbProvider? p = _Provider;
		_Provider = null;
		try
		{
			if(p is not null) { await _ReleaseAsync(p); }
			await _FlushHistoryAsync();
		}
		catch(Exception ex) { ErrorLog.Write(ex, "closing SQL window"); } // the window closes anyway

		_Released = true;
		Close();
	}


	/// <summary>State of the connection changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Provider_StateChanged(object? sender, DbProviderStateEventArgs e)
	{
		_InvokeUpdateState();
		if((e.NewState != DbProviderState.OPEN) && (!IsDisposed) && IsHandleCreated) { BeginInvoke(_HideDefinition); }
		if((!IsDisposed) && IsHandleCreated) { BeginInvoke(_PlugInWindow._OnConnectionChanged); }
	}


	/// <summary>Statement executed in a tab: it is recorded in the history.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event is raised on the thread that executes the script; the history writes in the background.</remarks>
	private void _Page_Executed(object? sender, SqlExecutedEventArgs e)
	{
		_StatementHistory?.Enqueue(new SqlHistoryEntry(e));
	}


	/// <summary>Statements to be inserted from the history or the favorites: they are inserted into the script tab selected last.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Text.</param>
	private void _ListTab_InsertRequested(object? sender, string e)
	{
		_InsertIntoEditor(e);
	}


	/// <summary>"Add from Script" in the bind variables tab: the variables the script of the script tab selected last uses get a row.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _BindTab_AddFromScriptRequested(object? sender, EventArgs e)
	{
		_AddBindVariablesFromScript();
	}


	/// <summary>"Import" in the bind variables tab: the script is read and its <c>/set</c> and <c>/unset</c> statements are
	///          executed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Path of the script.</param>
	private async void _BindTab_ImportRequested(object? sender, string e)
	{
		string text;
		try
		{
			_ScriptFile._Read(e, out text);
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			_Program._ShowError(this, "rqoon:bind.importfailed".LookUp("The bind variables could not be imported: $MESSAGE", ("MESSAGE", ex.Message)));
			return;
		}
		await _ImportBindVariablesAsync(text);
	}


	/// <summary>Statements of the history to be added to the favorites.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Text.</param>
	private async void _HistoryTab_AddToFavoritesRequested(object? sender, string e)
	{
		await _AddToFavoritesAsync(e);
	}


	/// <summary>Context menu of the SQL editors opening: the items take over the texts, images and states of the items of the main
	///          menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _EditorMenu_Opening(object? sender, CancelEventArgs e)
	{
		if((_EditorMenu.SourceControl is Control source) && (!source.Focused)) { source.Focus(); }

		_MenuQuery_DropDownOpening(_MenuQuery, EventArgs.Empty);
		foreach(KeyValuePair<ToolStripMenuItem, ToolStripMenuItem> i in _EditorMenuItems)
		{
			i.Key.Text = i.Value.Text;
			i.Key.Image = i.Value.Image;
			if(_Edit.GetEditCommand(i.Key) is null) { i.Key.Enabled = i.Value.Enabled; }
		}
		_MenuQuery_DropDownClosed(_MenuQuery, EventArgs.Empty);
	}


	/// <summary>Text, cursor or selection of an SQL editor changed: plug-ins are told if it is the editor of the shown tab.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_Changed(object? sender, EventArgs e)
	{
		if((_ShownPage is not null) && (sender == _ShownPage._Editor)) { _PlugInWindow._OnEditorChanged(); }
	}


	/// <summary>Mouse button pressed in an SQL editor: a right click outside the selection places the cursor where it was clicked,
	///          so the context menu works on the statement there.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_MouseDown(object? sender, MouseEventArgs e)
	{
		if((e.Button != MouseButtons.Right) || (sender is not SqlEditor editor)) return;

		int n = editor.GetCharIndexFromPosition(e.Location);
		if((n >= editor.SelectionStart) && (n < (editor.SelectionStart + editor.SelectionLength))) return;

		editor.Select(n, 0);
	}


	/// <summary>Context menu of the result tables opening: the edit items are enabled for the table.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TableMenu_Opening(object? sender, CancelEventArgs e)
	{
		_UpdateDataItems(_GetDataResults(_TableMenuEdit), _TableMenuEdit, _TableMenuApply, _TableMenuDiscard, _TableMenuShowSql, _TableMenuAddRow, _TableMenuDeleteRows,
						 _TableMenuSetNull, _TableMenuRevert, _TableMenuEditValue, _TableMenuLoadValue, _TableMenuSaveValue,
						 _TableMenuRefresh);
	}


	/// <summary>Ctrl+S in a table that is edited: its changes are applied.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Results_ApplyRequested(object? sender, EventArgs e)
	{
		if((sender is not SqlResultView results) || (results.SelectedChanges is not SqlTableChanges changes) ||
		   (_Pages.FirstOrDefault(m => m._Results == results) is not _ScriptPage page))
		{
			return;
		}
		if(!changes.HasChanges)
		{
			results.EndEditSelected();
			return;
		}
		await _ApplyChangesAsync(page, changes);
	}


	/// <summary>Zoom factors changed, here or in another window: all tabs apply them.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Settings_ZoomChanged(object? sender, EventArgs e)
	{
		if(IsDisposed) return;

		foreach(_ScriptPage i in _Pages)
		{
			i._Editor.Zoom = _Settings._ScriptZoom;
			i._Results.OutputZoom = _Settings._OutputZoom;
			i._Results.TableZoom = _Settings._TableZoom;
		}
	}


	/// <summary>Edit state of results changed: the status bar is updated.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Results_EditStateChanged(object? sender, EventArgs e)
	{
		if(IsDisposed) return;
		_UpdateEditState();
	}


	/// <summary>Context menu of a run log opening: "Add to Favorites" is enabled for an entry with a statement.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _LogMenu_Opening(object? sender, CancelEventArgs e)
	{
		_LogMenuFavorite.Enabled = ((_LogMenu.SourceControl?.Parent?.Parent is SqlResultView results) ? (results.SelectedLogStatement is not null)
																									 : (_ShownPage?._Results.SelectedLogStatement is not null));
	}


	/// <summary>Context menu of a run log: Add to Favorites, for the selected statement.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _LogMenuFavorite_Click(object? sender, EventArgs e)
	{
		SqlResultView? results = ((_LogMenu.SourceControl?.Parent?.Parent as SqlResultView) ?? _ShownPage?._Results);
		await _AddToFavoritesAsync(results?.SelectedLogStatement?.Text);
	}


	/// <summary>State of the connection or the transaction of a tab changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Page_SessionChanged(object? sender, EventArgs e)
	{
		_InvokeUpdateState();
	}


	/// <summary>Timer while a catalog action is running: the elapsed time is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ActionTimer_Tick(object? sender, EventArgs e)
	{
		_ShowMessage("rqoon:sql.actionrunning".LookUp("$ACTION… $TIME s", ("ACTION", _ActionText),
													 ("TIME", _ActionWatch.Elapsed.TotalSeconds.ToString("0", CultureInfo.CurrentCulture))));
	}


	/// <summary>Timer while a script is running: the elapsed time of the script of the selected tab is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _RunTimer_Tick(object? sender, EventArgs e)
	{
		_ScriptPage page = _Page;
		if((page._Run is not SqlRun run) || (page._Running is null) || page._Running.IsCancellationRequested) return;

		_ShowMessage("rqoon:sql.runningtime".LookUp("Executing… $TIME s", ("TIME", run.Elapsed.TotalSeconds.ToString("0", CultureInfo.CurrentCulture))));
	}


	/// <summary>Localized texts applied.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_Localized(object? sender, EventArgs e)
	{
		foreach(_ScriptPage i in _Pages)
		{
			i._UpdateText();
			i._Info._Update();
		}
		_UpdateRecentTexts();
		_UpdateLogMenuTexts();
		_UpdateTableMenuTexts();
		_PlugInMenuCommands?._UpdateTexts();
		_PanelManager?._UpdateTexts();
		_UpdateSidebarTexts();
		_UpdateUpdateTexts();
		_UpdateTitle();
		_UpdateState();
	}


	/// <summary>Script of a tab got or lost unsaved changes, or its file changed: the title follows the selected tab.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Page_StateChanged(object? sender, EventArgs e)
	{
		if(sender == _Tabs.SelectedTab) { _UpdateTitle(); }
	}


	/// <summary>Handles the DragEnter and DragOver events of the script tabs: files can be dropped.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Tabs_DragOver(object? sender, DragEventArgs e)
	{
		e.Effect = ((_GetDroppedFiles(e) is null) ? DragDropEffects.None : DragDropEffects.Copy);
	}


	/// <summary>Handles the DragDrop event of the script tabs: dropped files are opened as scripts.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Tabs_DragDrop(object? sender, DragEventArgs e)
	{
		if(_GetDroppedFiles(e) is string[] files) { _OpenDroppedFiles(files); }
	}


	/// <summary>Handles the FilesDropped event of an editor: the files are opened as scripts.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_FilesDropped(object? sender, SqlEditorFilesEventArgs e)
	{
		_OpenDroppedFiles(e.Files);
	}


	/// <summary>Tab selected: the results of a script tab are shown and its editor gets the focus; the history and the favorites tab
	///          are reloaded.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Tabs_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_RemovingPage) return;
		if(_IsListTab(_Tabs.SelectedTab))
		{
			TabPage tab = _Tabs.SelectedTab!;
			bool focus = _Tabs.Focused;
			_UpdateHistory();
			await _ReloadListTabAsync(tab);
			if(focus && (!IsDisposed) && (_Tabs.SelectedTab == tab) && _Tabs.Focused) { _FocusListTab(tab); }
			return;
		}
		if(_Tabs.SelectedTab == _BindTab)
		{
			if(_Tabs.Focused && IsHandleCreated) { BeginInvoke(() => { if((!_BindTab.IsDisposed) && (_Tabs.SelectedTab == _BindTab)) { _BindTab._FocusGrid(); } }); }
			return;
		}
		if(_Tabs.SelectedTab is _PanelPage panel)
		{
			if(_Tabs.Focused && IsHandleCreated) { BeginInvoke(() => { if((!panel.IsDisposed) && (_Tabs.SelectedTab == panel)) { _PanelManager?._Focus(panel); } }); }
			return;
		}
		if(_Tabs.SelectedTab is not _ScriptPage page) return;

		_ShowPage(page);
		if(_Tabs.Focused && IsHandleCreated) { BeginInvoke(() => { if((!page.IsDisposed) && (page == _Tabs.SelectedTab)) { page._Editor.Focus(); } }); }
	}


	/// <summary>Close of a tab requested: a script tab is closed, the history and the favorites tab are hidden.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Tab.</param>
	private async void _Tabs_CloseRequested(object? sender, TabPage e)
	{
		if(e == _BindTab)
		{
			_SetBindVariablesVisible(false);
		}
		else if(e == _HistoryTab)
		{
			_SetHistoryVisible(false);
		}
		else if(e == _FavoritesTab)
		{
			_SetFavoritesVisible(false);
		}
		else if(e is _PanelPage panel)
		{
			_PanelManager?._Hide(panel._Panel.Key, true);
		}
		else if(e is _ScriptPage page) { await _CloseTabAsync(page); }
	}


	/// <summary>Undocking of the tab of a plug-in panel requested: the panel is shown in a window of its own.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Tab.</param>
	private void _Tabs_UndockRequested(object? sender, _PanelPage e)
	{
		_PanelManager?._Undock(e);
	}


	/// <summary>Statement activated in the results: it is selected in the editor of the tab.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Results_StatementActivated(object? sender, SqlStatementEventArgs e)
	{
		_ScriptPage? page = _Pages.FirstOrDefault(m => m._Results == sender);
		if((page is not null) && _Select(page, e.Statement.Start, e.Statement.Length)) { page._Editor.Focus(); }
	}


	/// <summary>Catalog item activated by double-click or Enter: its definition is shown; the target of a reference is
	///          selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Explorer_ItemActivated(object? sender, CatalogTreeItemEventArgs e)
	{
		if(e.Item is IReferenceItem reference)
		{
			await _GoToAsync(reference);
			return;
		}
		await _ShowDefinitionAsync(e.Item);
	}


	/// <summary>Selects the target of a reference in the explorer.</summary>
	/// <param name="reference">Reference.</param>
	/// <returns>Returns TRUE if the target has been selected, otherwise FALSE; then a message is shown.</returns>
	internal async Task<bool> _GoToAsync(IReferenceItem reference)
	{
		ICatalogItem? target = null;
		try
		{
			target = await reference.GetTargetAsync();
		}
		catch(Exception) {}

		if((target is not null) && (!IsDisposed) && await _Explorer.SelectItemAsync(target)) { return true; }

		if(!IsDisposed) { _ShowMessage("rqoon:sql.notfound".LookUp("$NAME has not been found.", ("NAME", reference.TargetQualifiedName))); }
		return false;
	}


	/// <summary>Catalog item selected: its definition is shown after a short delay; the definition tab is brought to the front if the
	///          user has selected the item, not if the selection has been restored after a refresh.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_AfterSelect(object? sender, TreeViewEventArgs e)
	{
		if(e.Action != TreeViewAction.Unknown) { _DefinitionActivate = true; }
		_DefinitionTimer.Stop();
		_DefinitionTimer.Start();
	}


	/// <summary>Timer after a catalog item has been selected: the definition tab of the selected tab shows its definition and comes
	///          to the front if the user has selected the item; the definition tabs of the other tabs are hidden, pinned definitions
	///          stay. If the selected tab shows a details tab, it shows the properties of the item, unless it is a folder.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _DefinitionTimer_Tick(object? sender, EventArgs e)
	{
		_DefinitionTimer.Stop();
		if(IsDisposed) return;

		bool activate = _DefinitionActivate;
		_DefinitionActivate = false;

		_ScriptPage page = _Page;
		foreach(_ScriptPage i in _Pages.Where(m => m != page)) { i._Results.ShowDefinitionAsync(null).Forget("SQL window: definition"); }
		ICatalogItem? selected = _Explorer.SelectedItem;
		await page._Results.ShowDefinitionAsync(selected, activate);
		if((!IsDisposed) && (page._Results.DetailsItem is not null) && (selected is not null) && _HasDetails(selected)) { await page._Results.ShowDetailsAsync(selected); }
	}


	/// <summary>Context menu of the explorer opening, also for the Object menu: the items get images; "Show Definition"
	///          (the default for items with a definition), "Show Details" (for items that are not folders) and "Show Data" (for
	///          items with data) are inserted at the top, "Copy
	///          Definition" after the items that copy names, followed by the items that insert the name, the qualified name and the
	///          definition into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_MenuOpening(object? sender, CatalogTreeMenuEventArgs e)
	{
		foreach(ToolStripItem i in e.Items)
		{
			string? image = i.Tag switch
			{
				CatalogTreeCommand.REFRESH => "_MenuViewRefresh",
				CatalogTreeCommand.COPY_NAME => "_MenuEditCopy",
				CatalogTreeCommand.RENAME => "_MenuObjectRename",
				CatalogCommandKind.NEW => "_MenuObjectNew",
				CatalogCommandKind.QUERY => "_MenuObjectQuery",
				CatalogCommandKind.PROPERTIES => "_MenuObjectProperties",
				ICatalogCommand { Kind: CatalogCommandKind.PROPERTIES or CatalogCommandKind.PRIVILEGES } => "_MenuObjectProperties",
				ICatalogCommand { Kind: CatalogCommandKind.EXPORT } => "_MenuObjectExport",
				ICatalogCommand { Kind: CatalogCommandKind.IMPORT } => "_MenuObjectImport",
				ICatalogCommand { Kind: CatalogCommandKind.BACKUP } => "_MenuObjectBackup",
				ICatalogCommand { Kind: CatalogCommandKind.RESTORE } => "_MenuObjectRestore",
				ICatalogCommand { Kind: CatalogCommandKind.CHECK } => "_MenuObjectCheck",
				ICatalogCommand { Kind: CatalogCommandKind.MONITOR } => "_MenuViewRunLog",
				ICatalogCommand { Kind: CatalogCommandKind.CONNECTION, Key: "detach" } => "_MenuObjectDetach",
				ICatalogCommand { Kind: CatalogCommandKind.CONNECTION } => "_MenuObjectAttach",
				ICatalogAction { Key: "drop" or "drop.cascade" } => "_MenuEditDelete",
				_ => null
			};
			if(image is not null) { _DarkImages._Set(i, image); }
		}
		if(e.Item is not ICatalogItem item) return;

		bool definition = _HasDefinition(item);
		bool named = ((item.Kind != CatalogKind.Folder) || ((item is CatalogFolder folder) && (folder.ContentKind == CatalogKind.Column)));
		int index = 0;

		if(item is IReferenceItem reference)
		{
			ToolStripMenuItem go = new("rqoon:sql.gotoobject".LookUp("Go to $KIND", ("KIND", reference.TargetKind.Text)));
			go.Font = new(go.Font, FontStyle.Bold);
			go.Click += async (s, a) => await _GoToAsync(reference);
			e.Items.Insert(index++, go);
		}
		if(definition)
		{
			ToolStripMenuItem show = _DarkImages._Set(new ToolStripMenuItem("rqoon:sql.showdefinition".LookUp("Show Definition")), "_MenuObjectShowDefinition");
			if(item is not IReferenceItem) { show.Font = new(show.Font, FontStyle.Bold); }
			show.Click += async (s, a) => await _ShowDefinitionAsync(item);
			e.Items.Insert(index++, show);
		}
		if(_HasDetails(item))
		{
			ToolStripMenuItem properties = _DarkImages._Set(new ToolStripMenuItem("rqoon:sql.showdetails".LookUp("Show Details")), "_MenuObjectProperties");
			properties.Click += async (s, a) => await _Results.ShowDetailsAsync(item, true);
			e.Items.Insert(index++, properties);
		}
		if(!string.IsNullOrWhiteSpace(item.Query))
		{
			ToolStripMenuItem data = _DarkImages._Set(new ToolStripMenuItem("rqoon:sql.showdata".LookUp("Show Data")), "_MenuObjectShowData");
			data.Click += async (s, a) => await _RunAsync(await _GetDataQueryAsync(item), record: false, edit: _Settings._EditShowData);
			e.Items.Insert(index++, data);
		}
		if(_CanEditTable(item))
		{
			ToolStripMenuItem edit = _DarkImages._Set(new ToolStripMenuItem("rqoon:sql.editdata".LookUp("Edit Data…")), "_MenuDataEditTable");
			edit.Click += (s, a) => _OpenTableEditor((ITableItem) item);
			e.Items.Insert(index++, edit);
		}
		if((item is IConstraintItem constraint) && (constraint.ReferencedTable is string referenced))
		{
			ToolStripMenuItem go = new("rqoon:sql.gotoreferenced".LookUp("Go to Referenced Table"));
			go.Click += async (s, a) =>
			{
				if(!await _Explorer.NavigateAsync(referenced, CatalogKind.Table)) { _ShowMessage("rqoon:sql.notfound".LookUp("$NAME has not been found.", ("NAME", referenced))); }
			};
			e.Items.Insert(index++, go);
		}
		if(index > 0) { e.Items.Insert(index, new ToolStripSeparator()); }

		index = (e.Items.Cast<ToolStripItem>().ToList().FindIndex(m => m.Tag is CatalogTreeCommand.COPY_QUALIFIED_NAME) + 1);
		if(index == 0) { index = e.Items.Count; }

		if(definition)
		{
			ToolStripMenuItem copy = new("rqoon:sql.copydefinition".LookUp("Copy Definition"));
			copy.Click += async (s, a) =>
			{
				string? text = await _GetDefinitionAsync(item);
				if((text is null) || IsDisposed) return;

				Clipboard.SetText(text.ReplaceLineEndings().TrimEnd());
			};
			e.Items.Insert(index++, copy);
		}

		e.Items.Insert(index++, new ToolStripSeparator());

		ToolStripMenuItem name = new("rqoon:sql.nametoeditor".LookUp("Copy Name to Editor")) { Enabled = named };
		name.Click += async (s, a) => await _InsertNameAsync(item, false);
		e.Items.Insert(index++, name);

		ToolStripMenuItem qualified = new("rqoon:sql.qualifiedtoeditor".LookUp("Copy Qualified Name to Editor")) { Enabled = named };
		qualified.Click += async (s, a) => await _InsertNameAsync(item, true);
		e.Items.Insert(index++, qualified);

		if(definition)
		{
			ToolStripMenuItem editor = new("rqoon:sql.definitiontoeditor".LookUp("Copy Definition to Editor"));
			editor.Click += async (s, a) =>
			{
				string? text = await _GetDefinitionAsync(item);
				if((text is null) || IsDisposed) return;

				_InsertIntoEditor(text.ReplaceLineEndings("\n").TrimEnd() + "\n");
			};
			e.Items.Insert(index++, editor);
		}

		_PlugInMenuCommands?._AddExplorerItems(item, e.Items);
	}


	/// <summary>Children of a catalog item loaded.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_ChildrenLoaded(object? sender, CatalogTreeLoadedEventArgs e)
	{
		if(e.Error is null) return;

		_ShowMessage("rqoon:sql.loadfailed".LookUp("$NAME could not be loaded: $MESSAGE", ("NAME", e.Item.Name), ("MESSAGE", e.Error.Message)));
	}


	/// <summary>Catalog action started: the status bar shows that it is running, with the elapsed time.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_ActionStarted(object? sender, CatalogTreeActionEventArgs e)
	{
		_ActionText = (e.Action.Text.Replace("&", string.Empty) + ": " + (string.IsNullOrEmpty(e.Item.DisplayName) ? e.Item.Name : e.Item.DisplayName));
		_ActionWatch.Restart();
		_LabelMessage.Image = _ImageConnecting;
		_ShowMessage(_ActionText + "…");
		_ActionTimer.Start();
	}


	/// <summary>Explorer command executing: the context gets the editor settings, "Copy to Editor", new script tabs, the catalog cache
	///          and the changes of the connections.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_CommandExecuting(object? sender, CatalogTreeCommandExecutingEventArgs e)
	{
		e.Context.ConfigureEditor = _ConfigureCommandEditor;
		e.Context.ConfigureDialog = _ConfigureCommandDialog;
		e.Context.CopyToEditor = _InsertIntoEditor;
		e.Context.OpenScript = _OpenScriptTab;
		e.Context.CatalogCache = _CatalogCache;
		e.Context.ConfigureConnections = _ConfigureConnectionsAsync;
		e.Context.CanSaveConnection = (_Connection is IConnectionItem { Parent: not null });
	}


	/// <summary>Explorer command executed: the other explorers are refreshed if the catalog has changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_CommandExecuted(object? sender, CatalogTreeCommandExecutedEventArgs e)
	{
		if(e.Result.Changed) { _RefreshOtherExplorers(); }
	}


	/// <summary>Explorer item renamed: the other explorers are refreshed and the status bar shows the new name.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_ItemRenamed(object? sender, CatalogTreeRenamedEventArgs e)
	{
		if(e.Error is not null)
		{
			_ShowMessage("rqoon:sql.renamefailed".LookUp("Renaming $OLD has failed: $MESSAGE", ("OLD", e.OldName), ("MESSAGE", e.Error.Message)));
			return;
		}
		_RefreshOtherExplorers();
		_ShowMessage("rqoon:sql.renamed".LookUp("$OLD renamed to $NEW", ("OLD", e.OldName), ("NEW", e.NewName)));
	}


	/// <summary>Catalog action executed: the status bar shows that it is done, with its time, or why it has failed. The properties
	///          tab is updated if it shows the item and the action changes the item (<see cref="CatalogActionOption.REFRESH_ITEM"/>).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Explorer_ActionExecuted(object? sender, CatalogTreeActionExecutedEventArgs e)
	{
		_ActionTimer.Stop();
		_ActionWatch.Stop();
		_LabelMessage.Image = null;

		string time = _ActionWatch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture);
		_ShowMessage((e.Error is null) ? "rqoon:sql.actiondone".LookUp("$ACTION – done ($TIME s)", ("ACTION", _ActionText), ("TIME", time))
									   : "rqoon:sql.actionfailed".LookUp("$ACTION – failed: $MESSAGE", ("ACTION", _ActionText), ("MESSAGE", e.Error.Message)));

		if((e.Error is null) && e.Action.Options.HasFlag(CatalogActionOption.REFRESH_ITEM) && (_Results.DetailsItem == e.Item)) { _Results.ShowDetailsAsync(e.Item).Forget("SQL window: details"); }
	}


	/// <summary>File menu opening.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFile_DropDownOpening(object? sender, EventArgs e)
	{
		_Recent.Reload();
		_MenuFileConnect.Enabled = (_GetConnectionState() is DbProviderState.CLOSED or DbProviderState.BROKEN);
		_MenuFileDisconnect.Enabled = (_Provider?.State == DbProviderState.OPEN);
	}


	/// <summary>File menu closed: the items are enabled again, so that their shortcuts work.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFile_DropDownClosed(object? sender, EventArgs e)
	{
		_MenuFileConnect.Enabled = _MenuFileDisconnect.Enabled = true;
	}


	/// <summary>File &gt; New Window: a new window for the connection of the window is opened; without a connection, the new window
	///          shows the connection dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFileNewWindow_Click(object? sender, EventArgs e)
	{
		_Program._OpenSqlWindow(_Connection, this);
	}


	/// <summary>File &gt; New Tab: a new empty script tab is opened.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFileNewTab_Click(object? sender, EventArgs e)
	{
		_NewTab();
	}


	/// <summary>File &gt; Open: a script is opened in a new tab.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFileOpenScript_Click(object? sender, EventArgs e)
	{
		_AskOpenScript();
	}


	/// <summary>File &gt; Save.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFileSave_Click(object? sender, EventArgs e)
	{
		_SaveScript();
	}


	/// <summary>File &gt; Save As.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFileSaveAs_Click(object? sender, EventArgs e)
	{
		_SaveScriptAs(_Page);
	}


	/// <summary>Recent script selected: it is opened; a script that does not exist anymore is removed from the list on request.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Recent_ItemSelected(object? sender, RecentItemEventArgs e)
	{
		if(e.Available == false)
		{
			e.Remove = (ThemedMessageBox.Show(this, "rqoon:script.missing".LookUp("$FILE does not exist anymore. Remove it from the list?", ("FILE", e.Item.Key)),
											  "rqoon:app.name".LookUp("rqoon"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
			return;
		}

		_OpenScriptFrom(e.Item.Key);
	}


	/// <summary>File &gt; Connections: the connection dialog is shown with the connection of the window selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuFileConnections_Click(object? sender, EventArgs e)
	{
		await _ChooseConnectionAsync();
	}


	/// <summary>File &gt; Connect: the window is connected to a new connection that is not saved.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuFileConnectAdHoc_Click(object? sender, EventArgs e)
	{
		IDbProvider? p = ConnectionDialog.CreateNew(this);
		if((p is null) || IsDisposed || _Closing) return;

		await _SetConnectionAsync(p);
	}


	/// <summary>File &gt; Reconnect: the connection of the window is opened again, and the connection of the selected tab if it
	///          has been lost.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuFileConnect_Click(object? sender, EventArgs e)
	{
		if((!await _ConnectAsync()) || IsDisposed) { return; }

		_ScriptPage page = _Page;
		if((page._Running is null) && (page._Provider?.State == DbProviderState.BROKEN) && await _OpenAsync(page._Provider) && (!IsDisposed))
		{
			_ShowMessage("rqoon:sql.reconnected".LookUp("Reconnected."));
		}
		_UpdateState();
	}


	/// <summary>File &gt; Disconnect: the connections of the window and its tabs are closed. Running scripts are cancelled and
	///          uncommitted changes are committed or rolled back first, on request.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuFileDisconnect_Click(object? sender, EventArgs e)
	{
		if(_Provider?.State != DbProviderState.OPEN) return;
		foreach(_TableEditorWindow i in _TableEditors.ToList())
		{
			if(!await i._PrepareDisconnectAsync()) return;
		}
		if(!await _PrepareReleaseAsync()) return;

		await _DisconnectAsync();
	}


	/// <summary>File &gt; Close Window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFileCloseWindow_Click(object? sender, EventArgs e)
	{
		Close();
	}


	/// <summary>File &gt; Close Tab: the selected script tab is closed; the history and the favorites tab are hidden.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuFileCloseTab_Click(object? sender, EventArgs e)
	{
		if(_Tabs.SelectedTab == _HistoryTab)
		{
			_SetHistoryVisible(false);
		}
		else if(_Tabs.SelectedTab == _FavoritesTab)
		{
			_SetFavoritesVisible(false);
		}
		else { await _CloseTabAsync(_Page); }
	}


	/// <summary>File &gt; Exit: all windows are closed after one question for each kind of change.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuFileExit_Click(object? sender, EventArgs e)
	{
		await _ExitAsync(this);
	}


	/// <summary>Edit menu opening.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>Find Previous is hidden while the menu is shown; its shortcut (Shift+F3) works anyway.</remarks>
	private void _MenuEdit_DropDownOpening(object? sender, EventArgs e)
	{
		_MenuEditFindPrevious.Visible = false;
	}


	/// <summary>Edit menu closed: Find Previous is shown again, so that its shortcut works.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuEdit_DropDownClosed(object? sender, EventArgs e)
	{
		_MenuEditFindPrevious.Visible = true;
	}


	/// <summary>Edit &gt; Find.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuEditFind_Click(object? sender, EventArgs e)
	{
		_FindWindow._Show(this);
	}


	/// <summary>Edit &gt; Replace.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuEditReplace_Click(object? sender, EventArgs e)
	{
		_FindWindow._Show(this, true);
	}


	/// <summary>Edit &gt; Find Next.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuEditFindNext_Click(object? sender, EventArgs e)
	{
		_FindWindow._FindNextAsync(this, false).Forget();
	}


	/// <summary>Edit &gt; Find Previous.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuEditFindPrevious_Click(object? sender, EventArgs e)
	{
		_FindWindow._FindNextAsync(this, true).Forget();
	}


	/// <summary>Query menu opening.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuQuery_DropDownOpening(object? sender, EventArgs e)
	{
		bool idle = ((_Provider is not null) && (_Page._Running is null));
		bool script = (_Tabs.SelectedTab is _ScriptPage);

		_MenuQueryExecute.Enabled = (idle && script && (_Editor.TextLength > 0));
		_MenuQueryExecuteStatement.Enabled = (idle && script && (_Editor.TextLength > 0));
		_MenuQueryExplain.Enabled = (idle && script && (_Editor.TextLength > 0) && (_Page._Interpreter?.CanExplain != false));
		_MenuQueryCancel.Enabled = (_Page._Running is not null);
		bool transactions = (_Page._Interpreter?.Language.SupportsTransactions != false);

		_MenuQueryCommit.Enabled = _MenuQueryRollback.Enabled = (idle && _HasTransaction);
		_MenuQueryCommit.Visible = _MenuQueryRollback.Visible = _MenuQuerySep2.Visible = _MenuQueryAutoCommit.Visible = transactions;
		_MenuQueryAutoCommit.Enabled = ((_Page._Running is null) && transactions);
		_MenuQueryAutoCommit.Checked = (_Mode == SqlTransactionMode.AUTO_COMMIT);
		_MenuQueryStopOnError.Checked = _Settings._StopOnError;
		_MenuQueryFavorite.Enabled = (script && (_Connection is not null) && (_GetFavoriteText() is not null));
		_MenuQueryRecall.Enabled = (script && (_Connection is not null));
	}


	/// <summary>Query menu closed: the items are enabled again, so that their shortcuts work.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuQuery_DropDownClosed(object? sender, EventArgs e)
	{
		foreach(ToolStripItem i in _MenuQuery.DropDownItems) { i.Enabled = true; }
	}


	/// <summary>Object menu opening: it shows the items of the context menu of the explorer for the selected item.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>"New", "Query", "Rename" and "Properties…" are always shown, disabled if they are not available.</remarks>
	private void _MenuObject_DropDownOpening(object? sender, EventArgs e)
	{
		foreach(ToolStripItem i in _MenuObject.DropDownItems.Cast<ToolStripItem>().ToArray())
		{
			_MenuObject.DropDownItems.Remove(i);
			if(i != _MenuObjectPlaceholder) { i.Dispose(); }
		}
		_MenuObject.DropDownItems.AddRange(_Explorer.CreateMenuItems(true));
	}


	/// <summary>Data menu opening: the edit items are enabled for the selected table.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuData_DropDownOpening(object? sender, EventArgs e)
	{
		_UpdateDataItems(_Results, _MenuDataEdit, _MenuDataApply, _MenuDataDiscard, _MenuDataShowSql, _MenuDataAddRow, _MenuDataDeleteRows, _MenuDataSetNull, _MenuDataRevert,
						 _MenuDataEditValue, _MenuDataLoadValue, _MenuDataSaveValue, _MenuDataRefresh);
		_MenuDataEditTable.Enabled = ((_Explorer.SelectedItem is ICatalogItem item) && _CanEditTable(item));
	}


	/// <summary>Data &gt; Edit Table: the table editor is opened for the table selected in the explorer.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataEditTable_Click(object? sender, EventArgs e)
	{
		if((_Explorer.SelectedItem is ICatalogItem item) && _CanEditTable(item))
		{
			_OpenTableEditor((ITableItem) item);
		}
		else { _ShowMessage("rqoon:data.notable".LookUp("Select a table in the explorer to edit its data.")); }
	}


	/// <summary>Data &gt; Edit Data: editing the selected table begins, or ends if it has no pending changes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuDataEdit_Click(object? sender, EventArgs e)
	{
		SqlResultView results = _GetDataResults(sender);
		if(results.SelectedTable is null) return;

		if(!results.IsEditingSelected)
		{
			await results.EditSelectedAsync();
		}
		else if(!results.EndEditSelected()) { _ShowMessage("rqoon:data.stillpending".LookUp("The table has pending changes. Apply or discard them to end editing.")); }
	}


	/// <summary>Data &gt; Apply Changes: the pending changes of the selected table are applied.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuDataApply_Click(object? sender, EventArgs e)
	{
		SqlResultView results = _GetDataResults(sender);
		if((results.SelectedChanges is not SqlTableChanges changes) || (_Pages.FirstOrDefault(m => m._Results == results) is not _ScriptPage page)) return;

		await _ApplyChangesAsync(page, changes);
	}


	/// <summary>Data &gt; Discard Changes: the pending changes of the selected table are discarded and editing ends.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataDiscard_Click(object? sender, EventArgs e)
	{
		_GetDataResults(sender).DiscardSelected();
	}


	/// <summary>Data &gt; Show SQL: the statements that apply the pending changes are shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataShowSql_Click(object? sender, EventArgs e)
	{
		_ShowChangesSql(_GetDataResults(sender));
	}


	/// <summary>Data &gt; Add Row: a new row is added to the selected table (also Insert in the table).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataAddRow_Click(object? sender, EventArgs e)
	{
		_GetDataResults(sender).AddRowSelected();
	}


	/// <summary>Data &gt; Delete Rows: the rows of the selected cells are marked as deleted, or the mark is cleared (also Delete in
	///          the table).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataDeleteRows_Click(object? sender, EventArgs e)
	{
		_GetDataResults(sender).DeleteSelectedRows();
	}


	/// <summary>Data &gt; Set NULL: the selected cells are set to NULL (also Ctrl+0 in the table).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataSetNull_Click(object? sender, EventArgs e)
	{
		_GetDataResults(sender).SetNullSelected();
	}


	/// <summary>Data &gt; Revert: the selected cells, or the selected rows, are reverted.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataRevert_Click(object? sender, EventArgs e)
	{
		_GetDataResults(sender).RevertSelected();
	}


	/// <summary>Data &gt; Refresh Data: the statement of the selected table is executed again.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuDataRefresh_Click(object? sender, EventArgs e)
	{
		await _RefreshDataAsync(_GetDataResults(sender));
	}


	/// <summary>Data &gt; Edit Value: the value of the current cell is shown in a dialog and changed there if it can be changed
	///          (also Shift+F2 in the table).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataEditValue_Click(object? sender, EventArgs e)
	{
		_GetDataResults(sender).EditValueSelected();
	}


	/// <summary>Data &gt; Load from File: the value of the current cell is set to the content of a file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataLoadValue_Click(object? sender, EventArgs e)
	{
		_ValueFiles._Load(this, _GetDataResults(sender), _ShowMessage);
	}


	/// <summary>Data &gt; Save to File: the value of the current cell is saved to a file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDataSaveValue_Click(object? sender, EventArgs e)
	{
		_ValueFiles._Save(this, _GetDataResults(sender), _ShowMessage);
	}


	/// <summary>Query &gt; Execute: the selection or the whole text is executed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryExecute_Click(object? sender, EventArgs e)
	{
		if(_Tabs.SelectedTab is not _ScriptPage) return;

		await _ExecuteAsync();
	}


	/// <summary>Query &gt; Execute Statement: the statement at the cursor is executed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryExecuteStatement_Click(object? sender, EventArgs e)
	{
		if(_Tabs.SelectedTab is not _ScriptPage) return;

		await _ExecuteStatementAsync();
	}


	/// <summary>Query &gt; Explain: the selection, or the statement at the cursor, is explained.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryExplain_Click(object? sender, EventArgs e)
	{
		if(_Tabs.SelectedTab is not _ScriptPage) return;

		await _ExplainAsync();
	}


	/// <summary>Query &gt; Add to Favorites: the selection, or the statement at the cursor, is added to the favorites.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryFavorite_Click(object? sender, EventArgs e)
	{
		if(_Tabs.SelectedTab is not _ScriptPage) return;

		await _AddToFavoritesAsync(_GetFavoriteText());
	}


	/// <summary>Query &gt; Recall from History/Favorites: the list that recalls favorites and statements of the history is opened at
	///          the cursor of the editor (also Ctrl+Alt+Space in the editor).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryRecall_Click(object? sender, EventArgs e)
	{
		if(_Tabs.SelectedTab is not _ScriptPage) return;

		_Page._Editor.Focus();
		await _RecallAsync();
	}


	/// <summary>Query &gt; Cancel.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuQueryCancel_Click(object? sender, EventArgs e)
	{
		_Cancel();
	}


	/// <summary>Query &gt; Commit.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryCommit_Click(object? sender, EventArgs e)
	{
		await _CommitAsync();
	}


	/// <summary>Query &gt; Rollback.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryRollback_Click(object? sender, EventArgs e)
	{
		await _RollbackAsync();
	}


	/// <summary>Query &gt; Auto-Commit: the selected tab switches between auto-commit and manual commit. Switching to auto-commit
	///          with an open transaction commits or rolls it back first, on request.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuQueryAutoCommit_Click(object? sender, EventArgs e)
	{
		if(_Page._Running is not null) return;

		if(_Mode == SqlTransactionMode.MANUAL)
		{
			if(_HasTransaction)
			{
				switch(ThemedMessageBox.Show(this, "rqoon:sql.endtransaction".LookUp("A transaction is open. Commit it before switching to auto-commit?\n\nNo rolls it back."),
											 "rqoon:sql.transaction".LookUp("Transaction"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question))
				{
					case DialogResult.Yes:
						if(!await _CommitAsync()) return;
						break;
					case DialogResult.No:
						if(!await _RollbackAsync()) return;
						break;
					default:
						return;
				}
			}
			_SetMode(SqlTransactionMode.AUTO_COMMIT);
		}
		else { _SetMode(SqlTransactionMode.MANUAL); }

		_ShowMessage((_Mode == SqlTransactionMode.MANUAL) ? "rqoon:sql.manualon".LookUp("Manual commit.")
																	 : "rqoon:sql.autocommiton".LookUp("Auto-commit."));
	}


	/// <summary>Query &gt; Stop on Error: switches between stopping at the first error and continuing after errors; the setting is
	///          saved and applies to all windows.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuQueryStopOnError_Click(object? sender, EventArgs e)
	{
		_Settings._StopOnError = (!_Settings._StopOnError);
		_Settings._Save();

		_ShowMessage(_Settings._StopOnError ? "rqoon:sql.stoponerroron".LookUp("Execution stops at the first error.")
											: "rqoon:sql.stoponerroroff".LookUp("Execution continues after errors."));
	}


	/// <summary>View menu opening.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuView_DropDownOpening(object? sender, EventArgs e)
	{
		_MenuViewExplorer.Checked = _ExplorerVisible;
		_MenuViewSidebarRight.Checked = _SidebarRight;
		_MenuViewBindVariables.Checked = _BindVariablesVisible;
		_MenuViewHistory.Checked = _HistoryVisible;
		_MenuViewFavorites.Checked = _FavoritesVisible;
		_MenuViewSystemObjects.Checked = _Explorer.ShowSystemObjects;
		_MenuViewDataTypes.Checked = _Explorer.ShowDataTypes;
		_MenuViewRefreshExplorer.Enabled = (_ExplorerVisible && _Explorer.CanExecute(CatalogTreeCommand.REFRESH));
		_MenuViewRefresh.Enabled = _CanRefreshTab;
		_MenuViewOutput.Checked = _Results.OutputVisible;
		_MenuViewLog.Checked = _Results.LogVisible;
		_MenuViewTransactionLog.Checked = _Results.TabPages.Contains(_Results._TransactionPage);
		_MenuViewPinTab.Enabled = _Results.CanPinSelected;
		_MenuViewCloseTab.Enabled = (_Results.TabCount > 0);
	}


	/// <summary>View &gt; Explorer.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewExplorer_Click(object? sender, EventArgs e)
	{
		_ExplorerVisible = (!_ExplorerVisible);
		_Settings._ShowExplorer = _ExplorerVisible;
		_Settings._Save();

		_UpdateSidebar();
		if(_ExplorerVisible) { _FocusExplorer(); }
	}


	/// <summary>View &gt; Sidebar on the Right: the sidebar moves to the other side; the setting applies to new windows.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewSidebarRight_Click(object? sender, EventArgs e)
	{
		_SidebarRight = (!_SidebarRight);
		_Settings._SidebarRight = _SidebarRight;
		_Settings._Save();
		_ArrangeSidebar();
	}


	/// <summary>Splitter of the sidebar moved: the width of the sidebar is saved for new windows.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _SplitMain_SplitterMoved(object? sender, SplitterEventArgs e)
	{
		if(_ArrangingSidebar || _SidebarCollapsed || (DeviceDpi <= 0)) return;

		int width = (int) Math.Round((_SidebarPanel.Width * 96.0) / DeviceDpi);
		if((width <= 0) || (width == _Settings._SidebarWidth)) return;

		_Settings._SidebarWidth = width;
		_Settings._Save();
	}


	/// <summary>Close of a tab of the sidebar requested: the explorer is hidden, a panel as in the script tabs.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Tab.</param>
	private void _SidebarTabs_CloseRequested(object? sender, TabPage e)
	{
		if(e == _ExplorerPage)
		{
			if(_ExplorerVisible) { _MenuViewExplorer_Click(this, EventArgs.Empty); }
			return;
		}
		_Tabs_CloseRequested(sender, e);
	}


	/// <summary>Moving the tab of a plug-in panel requested: it moves between the script tabs and the sidebar in all windows.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Tab.</param>
	private void _Tabs_MoveRequested(object? sender, _PanelPage e)
	{
		e._Panel.Position = ((e._Panel.Position == PlugInPanelPosition.SIDEBAR) ? PlugInPanelPosition.LAST : PlugInPanelPosition.SIDEBAR);
	}


	/// <summary>View &gt; Bind Variables: shows and selects the bind variables tab, or hides it; the setting applies to new
	///          windows.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewBindVariables_Click(object? sender, EventArgs e)
	{
		_SetBindVariablesVisible(!_BindVariablesVisible);
		if(_BindVariablesVisible)
		{
			_Tabs.SelectedTab = _BindTab;
			_BindTab._FocusGrid();
		}
	}


	/// <summary>View &gt; History: shows and selects the history tab, or hides it; the setting applies to new windows.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewHistory_Click(object? sender, EventArgs e)
	{
		_SetHistoryVisible(!_HistoryVisible);
		if(_HistoryVisible)
		{
			_Tabs.SelectedTab = _HistoryTab;
			_HistoryTab._FocusList();
		}
	}


	/// <summary>View &gt; Favorites: shows or hides the favorites tab; a shown tab is selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewFavorites_Click(object? sender, EventArgs e)
	{
		_SetFavoritesVisible(!_FavoritesVisible);
		if(_FavoritesVisible)
		{
			_Tabs.SelectedTab = _FavoritesTab;
			_FavoritesTab._FocusList();
		}
	}


	/// <summary>View &gt; System Objects.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewSystemObjects_Click(object? sender, EventArgs e)
	{
		_Explorer.ShowSystemObjects = (!_Explorer.ShowSystemObjects);
		_Settings._ShowSystemObjects = _Explorer.ShowSystemObjects;
		_Settings._Save();
	}


	/// <summary>View &gt; Data Types.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewDataTypes_Click(object? sender, EventArgs e)
	{
		_Explorer.ShowDataTypes = (!_Explorer.ShowDataTypes);
		_Settings._ShowDataTypes = _Explorer.ShowDataTypes;
		_Settings._Save();
	}


	/// <summary>View &gt; Refresh (F5): refreshes the selected history or favorites tab.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuViewRefresh_Click(object? sender, EventArgs e)
	{
		if(!_CanRefreshTab) return;

		await _ReloadListTabAsync(_Tabs.SelectedTab);
	}


	/// <summary>View &gt; Refresh Explorer (Ctrl+F5).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuViewRefreshExplorer_Click(object? sender, EventArgs e)
	{
		if(!_Explorer.CanExecute(CatalogTreeCommand.REFRESH)) return;

		await _Explorer.ExecuteAsync(CatalogTreeCommand.REFRESH);
	}


	/// <summary>View &gt; Output: shows the output tab of the results.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewOutput_Click(object? sender, EventArgs e)
	{
		_Results.ShowOutput();
	}


	/// <summary>View &gt; Run Log: shows the run log tab of the results.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewLog_Click(object? sender, EventArgs e)
	{
		_Results.ShowLog();
	}


	/// <summary>View &gt; Transaction Log: shows the transaction log tab of the results, also if it has no entries.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewTransactionLog_Click(object? sender, EventArgs e)
	{
		_Results.ShowTransactionLog();
	}


	/// <summary>View &gt; Pin Tab: pins the selected table or definition of the results.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewPinTab_Click(object? sender, EventArgs e)
	{
		_Results.PinSelected();
	}


	/// <summary>View &gt; Close Tab: closes the selected tab of the results.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewCloseTab_Click(object? sender, EventArgs e)
	{
		_Results.CloseSelected();
	}


	/// <summary>Tools &gt; History: the commands are available only while the history tab is selected; the commands for entries
	///          need a selected entry.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsHistory_DropDownOpening(object? sender, EventArgs e)
	{
		_UpdateToolsHistory();
	}


	/// <summary>Enables the commands of Tools &gt; History for the selected tab.</summary>
	internal void _UpdateToolsHistory()
	{
		bool selected = _HistorySelected;

		_MenuToolsHistoryInsert.Enabled = _MenuToolsHistoryPreview.Enabled = _MenuToolsHistoryFavorite.Enabled = (selected && _HistoryTab._HasSelection);
		_MenuToolsHistoryClear.Enabled = (selected && (_HistoryTab._History is not null));
	}


	/// <summary>Tools &gt; History &gt; Copy to Editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsHistoryInsert_Click(object? sender, EventArgs e)
	{
		if(_HistorySelected) { _HistoryTab._InsertSelected(); }
	}


	/// <summary>Tools &gt; History &gt; Preview.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsHistoryPreview_Click(object? sender, EventArgs e)
	{
		if(!_HistorySelected) return;

		_HistoryTab._FocusList();
		_HistoryTab._HidePreview();
		_HistoryTab._TogglePreview();
	}


	/// <summary>Tools &gt; History &gt; Add to Favorites.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsHistoryFavorite_Click(object? sender, EventArgs e)
	{
		if(_HistorySelected) { _HistoryTab._AddSelectedToFavorites(); }
	}


	/// <summary>Tools &gt; Favorites: the commands are available only while the favorites tab is selected and need a selected
	///          entry.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsFavorites_DropDownOpening(object? sender, EventArgs e)
	{
		_UpdateToolsFavorites();
	}


	/// <summary>Enables the commands of Tools &gt; Favorites for the selected tab.</summary>
	internal void _UpdateToolsFavorites()
	{
		bool selected = _FavoritesSelected;

		_MenuToolsFavoritesInsert.Enabled = _MenuToolsFavoritesPreview.Enabled = (selected && _FavoritesTab._HasSelection);
		_MenuToolsFavoritesEdit.Enabled = (selected && _FavoritesTab._CanEdit);
	}


	/// <summary>Tools &gt; Favorites &gt; Copy to Editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsFavoritesInsert_Click(object? sender, EventArgs e)
	{
		if(_FavoritesSelected) { _FavoritesTab._InsertSelected(); }
	}


	/// <summary>Tools &gt; Favorites &gt; Preview.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsFavoritesPreview_Click(object? sender, EventArgs e)
	{
		if(!_FavoritesSelected) return;

		_FavoritesTab._FocusList();
		_FavoritesTab._HidePreview();
		_FavoritesTab._TogglePreview();
	}


	/// <summary>Tools &gt; Favorites &gt; Edit.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuToolsFavoritesEdit_Click(object? sender, EventArgs e)
	{
		if(!_FavoritesSelected) return;

		await _FavoritesTab._EditSelectedAsync();
	}


	/// <summary>Tools &gt; History &gt; Clear History, after asking.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuToolsHistoryClear_Click(object? sender, EventArgs e)
	{
		if(!_HistorySelected) return;

		await _HistoryTab._ConfirmClearAsync();
	}


	/// <summary>Tools &gt; Plug-Ins: shows the plug-in list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsPlugIns_Click(object? sender, EventArgs e)
	{
		_PlugInsDialog._Show(this);
	}


	/// <summary>Tools &gt; Settings.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsSettings_Click(object? sender, EventArgs e)
	{
		using _SettingsWindow w = new(_Connection?.Descriptor.Key);
		w.ShowDialog(this);
	}


	/// <summary>Tools &gt; Open in Shell: starts the shell with the connection of the window, its bind variables and the
	///          transaction mode of the selected tab; without a connection the shell starts without one.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsOpenShell_Click(object? sender, EventArgs e)
	{
		_Shell._Start(this, _Connection, _BindVariables, _Mode);
	}


	/// <summary>Tools &gt; New Shell: starts the shell without a connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuToolsNewShell_Click(object? sender, EventArgs e)
	{
		_Shell._Start(this, null, null, SqlTransactionMode.AUTO_COMMIT);
	}


	/// <summary>Help &gt; Show Help.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelpShowHelp_Click(object? sender, EventArgs e)
	{
		_Help._Show(this, _Help._START_PAGE);
	}


	/// <summary>Help menu opening: Help On gets the providers and plug-ins that have help.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelp_DropDownOpening(object? sender, EventArgs e)
	{
		_Help._FillHelpOn(_MenuHelpOn, this);
	}


	/// <summary>Help &gt; Give Feedback.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelpFeedback_Click(object? sender, EventArgs e)
	{
		using _FeedbackWindow w = new();
		w.ShowDialog(this);
	}


	/// <summary>Help &gt; Error Logs.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelpLog_Click(object? sender, EventArgs e)
	{
		_Program._OpenLogFolder(this);
	}


	/// <summary>Help &gt; Visit robbiblubber.org.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelpVisit_Click(object? sender, EventArgs e)
	{
		_Help._VisitWebSite(this);
	}


	/// <summary>Help &gt; About.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelpAbout_Click(object? sender, EventArgs e)
	{
		using _AboutWindow w = new();
		w.ShowDialog(this);
	}


	/// <summary>Window menu opening.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuWindow_DropDownOpening(object? sender, EventArgs e)
	{
		_Program._FillWindowMenu(_MenuWindow, this);
	}
}
