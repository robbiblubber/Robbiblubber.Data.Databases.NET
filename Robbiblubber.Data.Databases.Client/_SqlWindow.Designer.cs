namespace Robbiblubber.Data.Databases.Client;

using Robbiblubber.Data.Databases.Controls;

partial class _SqlWindow
{
	/// <summary>
	/// Required designer variable.
	/// </summary>
	private System.ComponentModel.IContainer components = null;

	/// <summary>
	/// Clean up any resources being used.
	/// </summary>
	/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
	protected override void Dispose(bool disposing)
	{
		if(disposing && (components != null))
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	#region Windows Form Designer generated code

	/// <summary>
	/// Required method for Designer support - do not modify
	/// the contents of this method with the code editor.
	/// </summary>
	private void InitializeComponent()
	{
		components = new System.ComponentModel.Container();
		_Locale = new Robbiblubber.Localization.Controls.LocaleProvider(components);
		_ThemeProvider = new Robbiblubber.Spellbook.Controls.Themes.ThemeProvider(components);
		_Layout = new Robbiblubber.Spellbook.Controls.WindowLayoutProvider(components);
		_Edit = new Robbiblubber.Spellbook.Controls.EditCommandProvider(components);
		_MenuFile = new ToolStripMenuItem();
		_MenuFileNewWindow = new ToolStripMenuItem();
		_MenuFileNewTab = new ToolStripMenuItem();
		_MenuFileSep1 = new ToolStripSeparator();
		_MenuFileOpenScript = new ToolStripMenuItem();
		_MenuFileSave = new ToolStripMenuItem();
		_MenuFileSaveAs = new ToolStripMenuItem();
		_MenuFileSep2 = new ToolStripSeparator();
		_MenuFileCloseWindow = new ToolStripMenuItem();
		_MenuFileCloseTab = new ToolStripMenuItem();
		_MenuFileSep3 = new ToolStripSeparator();
		_MenuFileConnections = new ToolStripMenuItem();
		_MenuFileConnectAdHoc = new ToolStripMenuItem();
		_MenuFileConnect = new ToolStripMenuItem();
		_MenuFileDisconnect = new ToolStripMenuItem();
		_MenuFileSep4 = new ToolStripSeparator();
		_MenuFileRecent = new ToolStripMenuItem();
		_MenuFileSep5 = new ToolStripSeparator();
		_MenuFileExit = new ToolStripMenuItem();
		_MenuEdit = new ToolStripMenuItem();
		_MenuEditUndo = new ToolStripMenuItem();
		_MenuEditRedo = new ToolStripMenuItem();
		_MenuEditSep1 = new ToolStripSeparator();
		_MenuEditCut = new ToolStripMenuItem();
		_MenuEditCopy = new ToolStripMenuItem();
		_MenuEditPaste = new ToolStripMenuItem();
		_MenuEditDelete = new ToolStripMenuItem();
		_MenuEditSep2 = new ToolStripSeparator();
		_MenuEditSelectAll = new ToolStripMenuItem();
		_MenuEditSep3 = new ToolStripSeparator();
		_MenuEditFind = new ToolStripMenuItem();
		_MenuEditFindNext = new ToolStripMenuItem();
		_MenuEditFindPrevious = new ToolStripMenuItem();
		_MenuEditReplace = new ToolStripMenuItem();
		_MenuQuery = new ToolStripMenuItem();
		_MenuQueryExecute = new ToolStripMenuItem();
		_MenuQueryExecuteStatement = new ToolStripMenuItem();
		_MenuQueryExplain = new ToolStripMenuItem();
		_MenuQueryCancel = new ToolStripMenuItem();
		_MenuQuerySep1 = new ToolStripSeparator();
		_MenuQueryCommit = new ToolStripMenuItem();
		_MenuQueryRollback = new ToolStripMenuItem();
		_MenuQuerySep2 = new ToolStripSeparator();
		_MenuQueryAutoCommit = new ToolStripMenuItem();
		_MenuQueryStopOnError = new ToolStripMenuItem();
		_MenuQuerySep3 = new ToolStripSeparator();
		_MenuQueryFavorite = new ToolStripMenuItem();
		_MenuQueryRecall = new ToolStripMenuItem();
		_MenuData = new ToolStripMenuItem();
		_MenuDataEdit = new ToolStripMenuItem();
		_MenuDataApply = new ToolStripMenuItem();
		_MenuDataDiscard = new ToolStripMenuItem();
		_MenuDataShowSql = new ToolStripMenuItem();
		_MenuDataSep1 = new ToolStripSeparator();
		_MenuDataAddRow = new ToolStripMenuItem();
		_MenuDataDeleteRows = new ToolStripMenuItem();
		_MenuDataSetNull = new ToolStripMenuItem();
		_MenuDataRevert = new ToolStripMenuItem();
		_MenuDataSep2 = new ToolStripSeparator();
		_MenuDataEditTable = new ToolStripMenuItem();
		_MenuObject = new ToolStripMenuItem();
		_MenuObjectPlaceholder = new ToolStripMenuItem();
		_MenuView = new ToolStripMenuItem();
		_MenuViewExplorer = new ToolStripMenuItem();
		_MenuViewBindVariables = new ToolStripMenuItem();
		_MenuViewHistory = new ToolStripMenuItem();
		_MenuViewFavorites = new ToolStripMenuItem();
		_MenuViewSep1 = new ToolStripSeparator();
		_MenuViewSystemObjects = new ToolStripMenuItem();
		_MenuViewDataTypes = new ToolStripMenuItem();
		_MenuViewSep2 = new ToolStripSeparator();
		_MenuViewRefreshExplorer = new ToolStripMenuItem();
		_MenuViewRefresh = new ToolStripMenuItem();
		_MenuViewSep3 = new ToolStripSeparator();
		_MenuViewOutput = new ToolStripMenuItem();
		_MenuViewLog = new ToolStripMenuItem();
		_MenuViewTransactionLog = new ToolStripMenuItem();
		_MenuViewSep4 = new ToolStripSeparator();
		_MenuViewPinTab = new ToolStripMenuItem();
		_MenuViewCloseTab = new ToolStripMenuItem();
		_MenuTools = new ToolStripMenuItem();
		_MenuToolsHistory = new ToolStripMenuItem();
		_MenuToolsHistoryInsert = new ToolStripMenuItem();
		_MenuToolsHistoryPreview = new ToolStripMenuItem();
		_MenuToolsHistoryFavorite = new ToolStripMenuItem();
		_MenuToolsHistorySep1 = new ToolStripSeparator();
		_MenuToolsHistoryClear = new ToolStripMenuItem();
		_MenuToolsFavorites = new ToolStripMenuItem();
		_MenuToolsFavoritesInsert = new ToolStripMenuItem();
		_MenuToolsFavoritesPreview = new ToolStripMenuItem();
		_MenuToolsFavoritesSep1 = new ToolStripSeparator();
		_MenuToolsFavoritesEdit = new ToolStripMenuItem();
		_MenuToolsSep1 = new ToolStripSeparator();
		_MenuToolsOpenShell = new ToolStripMenuItem();
		_MenuToolsNewShell = new ToolStripMenuItem();
		_MenuToolsSep2 = new ToolStripSeparator();
		_MenuToolsPlugIns = new ToolStripMenuItem();
		_MenuToolsSettings = new ToolStripMenuItem();
		_MenuWindow = new ToolStripMenuItem();
		_MenuWindowNone = new ToolStripMenuItem();
		_MenuHelp = new ToolStripMenuItem();
		_MenuHelpShowHelp = new ToolStripMenuItem();
		_MenuHelpOn = new ToolStripMenuItem();
		_MenuHelpSep1 = new ToolStripSeparator();
		_MenuHelpFeedback = new ToolStripMenuItem();
		_MenuHelpLog = new ToolStripMenuItem();
		_MenuHelpSep2 = new ToolStripSeparator();
		_MenuHelpVisit = new ToolStripMenuItem();
		_MenuHelpAbout = new ToolStripMenuItem();
		_MenuMain = new MenuStrip();
		_SplitMain = new SplitContainer();
		_Explorer = new Robbiblubber.Data.Databases.Controls.CatalogTreeView();
		_SplitEditor = new SplitContainer();
		_Tabs = new Robbiblubber.Data.Databases.Client._ScriptTabControl();
		_StatusMain = new StatusStrip();
		_IconState = new ToolStripStatusLabel();
		_IconTransaction = new ToolStripStatusLabel();
		_LabelState = new ToolStripStatusLabel();
		_LabelTransaction = new ToolStripStatusLabel();
		_LabelEdits = new ToolStripStatusLabel();
		_LabelMessage = new ToolStripStatusLabel();
		_LabelConnection = new ToolStripStatusLabel();
		_MenuMain.SuspendLayout();
		((System.ComponentModel.ISupportInitialize) _SplitMain).BeginInit();
		_SplitMain.Panel1.SuspendLayout();
		_SplitMain.Panel2.SuspendLayout();
		_SplitMain.SuspendLayout();
		((System.ComponentModel.ISupportInitialize) _SplitEditor).BeginInit();
		_SplitEditor.Panel1.SuspendLayout();
		_SplitEditor.Panel2.SuspendLayout();
		_SplitEditor.SuspendLayout();
		_StatusMain.SuspendLayout();
		SuspendLayout();
		//
		// _Locale
		//
		_Locale.ContainerControl = this;
		//
		// _ThemeProvider
		//
		_ThemeProvider.ContainerControl = this;
		//
		// _Layout
		//
		_Layout.ContainerControl = this;
		//
		// _Edit
		//
		_Edit.ContainerControl = this;
		//
		// _MenuFile
		//
		_MenuFile.DropDownItems.AddRange(new ToolStripItem[] { _MenuFileNewWindow, _MenuFileNewTab, _MenuFileSep1, _MenuFileOpenScript, _MenuFileSave, _MenuFileSaveAs, _MenuFileSep2, _MenuFileCloseWindow, _MenuFileCloseTab, _MenuFileSep3, _MenuFileConnections, _MenuFileConnectAdHoc, _MenuFileConnect, _MenuFileDisconnect, _MenuFileSep4, _MenuFileRecent, _MenuFileSep5, _MenuFileExit });
		_Locale.SetLocaleSymbol(_MenuFile, "rqoon:menu.file");
		_MenuFile.Name = "_MenuFile";
		_MenuFile.Size = new Size(37, 20);
		_MenuFile.Text = "&File";
		_MenuFile.DropDownOpening += _MenuFile_DropDownOpening;
		_MenuFile.DropDownClosed += _MenuFile_DropDownClosed;
		//
		// _MenuFileNewWindow
		//
		_MenuFileNewWindow.Image = Properties.Resources._MenuNewWindow;
		_Locale.SetLocaleSymbol(_MenuFileNewWindow, "rqoon:menu.file.newwindow");
		_MenuFileNewWindow.Name = "_MenuFileNewWindow";
		_MenuFileNewWindow.ShortcutKeys = Keys.Control | Keys.N;
		_MenuFileNewWindow.Size = new Size(240, 22);
		_MenuFileNewWindow.Text = "&New Window";
		_MenuFileNewWindow.Click += _MenuFileNewWindow_Click;
		//
		// _MenuFileNewTab
		//
		_MenuFileNewTab.Image = Properties.Resources._MenuNewTab;
		_Locale.SetLocaleSymbol(_MenuFileNewTab, "rqoon:menu.file.newtab");
		_MenuFileNewTab.Name = "_MenuFileNewTab";
		_MenuFileNewTab.ShortcutKeys = Keys.Control | Keys.T;
		_MenuFileNewTab.Size = new Size(240, 22);
		_MenuFileNewTab.Text = "New Ta&b";
		_MenuFileNewTab.Click += _MenuFileNewTab_Click;
		//
		// _MenuFileSep1
		//
		_MenuFileSep1.Name = "_MenuFileSep1";
		_MenuFileSep1.Size = new Size(237, 6);
		//
		// _MenuFileOpenScript
		//
		_MenuFileOpenScript.Image = Properties.Resources._MenuOpen;
		_Locale.SetLocaleSymbol(_MenuFileOpenScript, "rqoon:menu.file.openscript");
		_MenuFileOpenScript.Name = "_MenuFileOpenScript";
		_MenuFileOpenScript.ShortcutKeys = Keys.Control | Keys.O;
		_MenuFileOpenScript.Size = new Size(240, 22);
		_MenuFileOpenScript.Text = "&Open…";
		_MenuFileOpenScript.Click += _MenuFileOpenScript_Click;
		//
		// _MenuFileSave
		//
		_MenuFileSave.Image = Properties.Resources._MenuFileSave;
		_Locale.SetLocaleSymbol(_MenuFileSave, "rqoon:menu.file.save");
		_MenuFileSave.Name = "_MenuFileSave";
		_MenuFileSave.ShortcutKeys = Keys.Control | Keys.S;
		_MenuFileSave.Size = new Size(240, 22);
		_MenuFileSave.Text = "&Save";
		_MenuFileSave.Click += _MenuFileSave_Click;
		//
		// _MenuFileSaveAs
		//
		_MenuFileSaveAs.Image = Properties.Resources._MenuFileSaveAs;
		_Locale.SetLocaleSymbol(_MenuFileSaveAs, "rqoon:menu.file.saveas");
		_MenuFileSaveAs.Name = "_MenuFileSaveAs";
		_MenuFileSaveAs.ShortcutKeys = Keys.Control | Keys.Shift | Keys.S;
		_MenuFileSaveAs.ShowShortcutKeys = false;
		_MenuFileSaveAs.Size = new Size(240, 22);
		_MenuFileSaveAs.Text = "Save &As…";
		_MenuFileSaveAs.Click += _MenuFileSaveAs_Click;
		//
		// _MenuFileSep2
		//
		_MenuFileSep2.Name = "_MenuFileSep2";
		_MenuFileSep2.Size = new Size(237, 6);
		//
		// _MenuFileCloseWindow
		//
		_MenuFileCloseWindow.Image = Properties.Resources._MenuCloseWindow;
		_Locale.SetLocaleSymbol(_MenuFileCloseWindow, "rqoon:menu.file.closewindow");
		_MenuFileCloseWindow.Name = "_MenuFileCloseWindow";
		_MenuFileCloseWindow.ShortcutKeys = Keys.Alt | Keys.F4;
		_MenuFileCloseWindow.Size = new Size(240, 22);
		_MenuFileCloseWindow.Text = "&Close Window";
		_MenuFileCloseWindow.Click += _MenuFileCloseWindow_Click;
		//
		// _MenuFileCloseTab
		//
		_Locale.SetLocaleSymbol(_MenuFileCloseTab, "rqoon:menu.file.closetab");
		_MenuFileCloseTab.Name = "_MenuFileCloseTab";
		_MenuFileCloseTab.ShortcutKeys = Keys.Control | Keys.F4;
		_MenuFileCloseTab.Size = new Size(240, 22);
		_MenuFileCloseTab.Text = "C&lose Tab";
		_MenuFileCloseTab.Click += _MenuFileCloseTab_Click;
		//
		// _MenuFileSep3
		//
		_MenuFileSep3.Name = "_MenuFileSep3";
		_MenuFileSep3.Size = new Size(237, 6);
		//
		// _MenuFileConnections
		//
		_MenuFileConnections.Image = Properties.Resources._MenuFileConnections;
		_Locale.SetLocaleSymbol(_MenuFileConnections, "rqoon:menu.file.connections");
		_MenuFileConnections.Name = "_MenuFileConnections";
		_MenuFileConnections.ShortcutKeys = Keys.F12;
		_MenuFileConnections.Size = new Size(240, 22);
		_MenuFileConnections.Text = "Conn&ections…";
		_MenuFileConnections.Click += _MenuFileConnections_Click;
		//
		// _MenuFileConnectAdHoc
		//
		_Locale.SetLocaleSymbol(_MenuFileConnectAdHoc, "rqoon:menu.file.connectadhoc");
		_MenuFileConnectAdHoc.Name = "_MenuFileConnectAdHoc";
		_MenuFileConnectAdHoc.ShortcutKeys = Keys.Shift | Keys.F12;
		_MenuFileConnectAdHoc.ShowShortcutKeys = false;
		_MenuFileConnectAdHoc.Size = new Size(240, 22);
		_MenuFileConnectAdHoc.Text = "Connec&t…";
		_MenuFileConnectAdHoc.Click += _MenuFileConnectAdHoc_Click;
		//
		// _MenuFileConnect
		//
		_MenuFileConnect.Image = Properties.Resources._MenuFileConnect;
		_Locale.SetLocaleSymbol(_MenuFileConnect, "rqoon:menu.file.connect");
		_MenuFileConnect.Name = "_MenuFileConnect";
		_MenuFileConnect.Size = new Size(240, 22);
		_MenuFileConnect.Text = "&Reconnect";
		_MenuFileConnect.Click += _MenuFileConnect_Click;
		//
		// _MenuFileDisconnect
		//
		_MenuFileDisconnect.Image = Properties.Resources._MenuFileDisconnect;
		_Locale.SetLocaleSymbol(_MenuFileDisconnect, "rqoon:menu.file.disconnect");
		_MenuFileDisconnect.Name = "_MenuFileDisconnect";
		_MenuFileDisconnect.Size = new Size(240, 22);
		_MenuFileDisconnect.Text = "&Disconnect";
		_MenuFileDisconnect.Click += _MenuFileDisconnect_Click;
		//
		// _MenuFileSep4
		//
		_MenuFileSep4.Name = "_MenuFileSep4";
		_MenuFileSep4.Size = new Size(237, 6);
		//
		// _MenuFileRecent
		//
		_Locale.SetLocaleSymbol(_MenuFileRecent, "rqoon:menu.file.recent");
		_MenuFileRecent.Name = "_MenuFileRecent";
		_MenuFileRecent.Size = new Size(240, 22);
		_MenuFileRecent.Text = "Recent &Files";
		//
		// _MenuFileSep5
		//
		_MenuFileSep5.Name = "_MenuFileSep5";
		_MenuFileSep5.Size = new Size(237, 6);
		//
		// _MenuFileExit
		//
		_MenuFileExit.Image = Properties.Resources._MenuFileExit;
		_Locale.SetLocaleSymbol(_MenuFileExit, "rqoon:menu.file.exit");
		_MenuFileExit.Name = "_MenuFileExit";
		_MenuFileExit.Size = new Size(240, 22);
		_MenuFileExit.Text = "E&xit";
		_MenuFileExit.Click += _MenuFileExit_Click;
		//
		// _MenuEdit
		//
		_MenuEdit.DropDownItems.AddRange(new ToolStripItem[] { _MenuEditUndo, _MenuEditRedo, _MenuEditSep1, _MenuEditCut, _MenuEditCopy, _MenuEditPaste, _MenuEditDelete, _MenuEditSep2, _MenuEditSelectAll, _MenuEditSep3, _MenuEditFind, _MenuEditFindNext, _MenuEditFindPrevious, _MenuEditReplace });
		_Locale.SetLocaleSymbol(_MenuEdit, "rqoon:menu.edit");
		_MenuEdit.Name = "_MenuEdit";
		_MenuEdit.Size = new Size(39, 20);
		_MenuEdit.Text = "&Edit";
		_MenuEdit.DropDownOpening += _MenuEdit_DropDownOpening;
		_MenuEdit.DropDownClosed += _MenuEdit_DropDownClosed;
		//
		// _MenuEditUndo
		//
		_Edit.SetEditCommand(_MenuEditUndo, Robbiblubber.Spellbook.Controls.EditCommand.UNDO);
		_MenuEditUndo.Image = Properties.Resources._MenuEditUndo;
		_Locale.SetLocaleSymbol(_MenuEditUndo, "rqoon:menu.edit.undo");
		_MenuEditUndo.Name = "_MenuEditUndo";
		_MenuEditUndo.ShortcutKeys = Keys.Control | Keys.Z;
		_MenuEditUndo.Size = new Size(260, 22);
		_MenuEditUndo.Text = "&Undo";
		//
		// _MenuEditRedo
		//
		_Edit.SetEditCommand(_MenuEditRedo, Robbiblubber.Spellbook.Controls.EditCommand.REDO);
		_MenuEditRedo.Image = Properties.Resources._MenuEditRedo;
		_Locale.SetLocaleSymbol(_MenuEditRedo, "rqoon:menu.edit.redo");
		_MenuEditRedo.Name = "_MenuEditRedo";
		_MenuEditRedo.ShortcutKeys = Keys.Control | Keys.Y;
		_MenuEditRedo.Size = new Size(260, 22);
		_MenuEditRedo.Text = "&Redo";
		//
		// _MenuEditSep1
		//
		_MenuEditSep1.Name = "_MenuEditSep1";
		_MenuEditSep1.Size = new Size(257, 6);
		//
		// _MenuEditCut
		//
		_Edit.SetEditCommand(_MenuEditCut, Robbiblubber.Spellbook.Controls.EditCommand.CUT);
		_MenuEditCut.Image = Properties.Resources._MenuEditCut;
		_Locale.SetLocaleSymbol(_MenuEditCut, "rqoon:menu.edit.cut");
		_MenuEditCut.Name = "_MenuEditCut";
		_MenuEditCut.ShortcutKeys = Keys.Control | Keys.X;
		_MenuEditCut.Size = new Size(260, 22);
		_MenuEditCut.Text = "Cu&t";
		//
		// _MenuEditCopy
		//
		_Edit.SetEditCommand(_MenuEditCopy, Robbiblubber.Spellbook.Controls.EditCommand.COPY);
		_MenuEditCopy.Image = Properties.Resources._MenuEditCopy;
		_Locale.SetLocaleSymbol(_MenuEditCopy, "rqoon:menu.edit.copy");
		_MenuEditCopy.Name = "_MenuEditCopy";
		_MenuEditCopy.ShortcutKeys = Keys.Control | Keys.C;
		_MenuEditCopy.Size = new Size(260, 22);
		_MenuEditCopy.Text = "&Copy";
		//
		// _MenuEditPaste
		//
		_Edit.SetEditCommand(_MenuEditPaste, Robbiblubber.Spellbook.Controls.EditCommand.PASTE);
		_MenuEditPaste.Image = Properties.Resources._MenuEditPaste;
		_Locale.SetLocaleSymbol(_MenuEditPaste, "rqoon:menu.edit.paste");
		_MenuEditPaste.Name = "_MenuEditPaste";
		_MenuEditPaste.ShortcutKeys = Keys.Control | Keys.V;
		_MenuEditPaste.Size = new Size(260, 22);
		_MenuEditPaste.Text = "&Paste";
		//
		// _MenuEditDelete
		//
		_Edit.SetEditCommand(_MenuEditDelete, Robbiblubber.Spellbook.Controls.EditCommand.DELETE);
		_MenuEditDelete.Image = Properties.Resources._MenuEditDelete;
		_Locale.SetLocaleSymbol(_MenuEditDelete, "rqoon:menu.edit.delete");
		_MenuEditDelete.Name = "_MenuEditDelete";
		_MenuEditDelete.ShortcutKeys = Keys.Delete;
		_MenuEditDelete.Size = new Size(260, 22);
		_MenuEditDelete.Text = "&Delete";
		//
		// _MenuEditSep2
		//
		_MenuEditSep2.Name = "_MenuEditSep2";
		_MenuEditSep2.Size = new Size(257, 6);
		//
		// _MenuEditSelectAll
		//
		_Edit.SetEditCommand(_MenuEditSelectAll, Robbiblubber.Spellbook.Controls.EditCommand.SELECT_ALL);
		_MenuEditSelectAll.Image = Properties.Resources._MenuEditSelectAll;
		_Locale.SetLocaleSymbol(_MenuEditSelectAll, "rqoon:menu.edit.selectall");
		_MenuEditSelectAll.Name = "_MenuEditSelectAll";
		_MenuEditSelectAll.ShortcutKeys = Keys.Control | Keys.A;
		_MenuEditSelectAll.Size = new Size(260, 22);
		_MenuEditSelectAll.Text = "Select &All";
		//
		// _MenuEditSep3
		//
		_MenuEditSep3.Name = "_MenuEditSep3";
		_MenuEditSep3.Size = new Size(257, 6);
		//
		// _MenuEditFind
		//
		_Locale.SetLocaleSymbol(_MenuEditFind, "rqoon:menu.edit.find");
		_MenuEditFind.Name = "_MenuEditFind";
		_MenuEditFind.ShortcutKeys = Keys.Control | Keys.F;
		_MenuEditFind.Size = new Size(260, 22);
		_MenuEditFind.Text = "&Find…";
		_MenuEditFind.Click += _MenuEditFind_Click;
		//
		// _MenuEditFindNext
		//
		_Locale.SetLocaleSymbol(_MenuEditFindNext, "rqoon:menu.edit.findnext");
		_MenuEditFindNext.Name = "_MenuEditFindNext";
		_MenuEditFindNext.ShortcutKeys = Keys.F3;
		_MenuEditFindNext.Size = new Size(260, 22);
		_MenuEditFindNext.Text = "Find Ne&xt";
		_MenuEditFindNext.Click += _MenuEditFindNext_Click;
		//
		// _MenuEditFindPrevious
		//
		_Locale.SetLocaleSymbol(_MenuEditFindPrevious, "rqoon:menu.edit.findprevious");
		_MenuEditFindPrevious.Name = "_MenuEditFindPrevious";
		_MenuEditFindPrevious.ShortcutKeys = Keys.Shift | Keys.F3;
		_MenuEditFindPrevious.ShowShortcutKeys = false;
		_MenuEditFindPrevious.Size = new Size(260, 22);
		_MenuEditFindPrevious.Text = "Find Pre&vious";
		_MenuEditFindPrevious.Click += _MenuEditFindPrevious_Click;
		//
		// _MenuEditReplace
		//
		_Locale.SetLocaleSymbol(_MenuEditReplace, "rqoon:menu.edit.replace");
		_MenuEditReplace.Name = "_MenuEditReplace";
		_MenuEditReplace.ShortcutKeys = Keys.Control | Keys.H;
		_MenuEditReplace.Size = new Size(260, 22);
		_MenuEditReplace.Text = "R&eplace…";
		_MenuEditReplace.Click += _MenuEditReplace_Click;
		//
		// _MenuQuery
		//
		_MenuQuery.DropDownItems.AddRange(new ToolStripItem[] { _MenuQueryExecute, _MenuQueryExecuteStatement, _MenuQueryExplain, _MenuQueryCancel, _MenuQuerySep1, _MenuQueryCommit, _MenuQueryRollback, _MenuQuerySep2, _MenuQueryAutoCommit, _MenuQueryStopOnError, _MenuQuerySep3, _MenuQueryFavorite, _MenuQueryRecall });
		_Locale.SetLocaleSymbol(_MenuQuery, "rqoon:menu.query");
		_MenuQuery.Name = "_MenuQuery";
		_MenuQuery.Size = new Size(51, 20);
		_MenuQuery.Text = "&Query";
		_MenuQuery.DropDownOpening += _MenuQuery_DropDownOpening;
		_MenuQuery.DropDownClosed += _MenuQuery_DropDownClosed;
		//
		// _MenuQueryExecute
		//
		_MenuQueryExecute.Image = Properties.Resources._MenuQueryExecute;
		_Locale.SetLocaleSymbol(_MenuQueryExecute, "rqoon:menu.query.execute");
		_MenuQueryExecute.Name = "_MenuQueryExecute";
		_MenuQueryExecute.ShortcutKeys = Keys.F5;
		_MenuQueryExecute.Size = new Size(250, 22);
		_MenuQueryExecute.Text = "&Execute";
		_MenuQueryExecute.Click += _MenuQueryExecute_Click;
		//
		// _MenuQueryExecuteStatement
		//
		_MenuQueryExecuteStatement.Image = Properties.Resources._MenuQueryExecuteStatement;
		_Locale.SetLocaleSymbol(_MenuQueryExecuteStatement, "rqoon:menu.query.executestatement");
		_MenuQueryExecuteStatement.Name = "_MenuQueryExecuteStatement";
		_MenuQueryExecuteStatement.ShortcutKeyDisplayString = "Ctrl+Enter";
		_MenuQueryExecuteStatement.ShortcutKeys = Keys.Control | Keys.Enter;
		_MenuQueryExecuteStatement.Size = new Size(250, 22);
		_MenuQueryExecuteStatement.Text = "Execute &Statement";
		_MenuQueryExecuteStatement.Click += _MenuQueryExecuteStatement_Click;
		//
		// _MenuQueryExplain
		//
		_MenuQueryExplain.Image = Properties.Resources._MenuQueryExplain;
		_Locale.SetLocaleSymbol(_MenuQueryExplain, "rqoon:menu.query.explain");
		_MenuQueryExplain.Name = "_MenuQueryExplain";
		_MenuQueryExplain.ShortcutKeyDisplayString = "Ctrl+L";
		_MenuQueryExplain.ShortcutKeys = Keys.Control | Keys.L;
		_MenuQueryExplain.Size = new Size(250, 22);
		_MenuQueryExplain.Text = "E&xplain";
		_MenuQueryExplain.Click += _MenuQueryExplain_Click;
		//
		// _MenuQueryCancel
		//
		_MenuQueryCancel.Image = Properties.Resources._MenuQueryCancel;
		_Locale.SetLocaleSymbol(_MenuQueryCancel, "rqoon:menu.query.cancel");
		_MenuQueryCancel.Name = "_MenuQueryCancel";
		_MenuQueryCancel.ShortcutKeys = Keys.Shift | Keys.F5;
		_MenuQueryCancel.Size = new Size(250, 22);
		_MenuQueryCancel.Text = "&Cancel";
		_MenuQueryCancel.Click += _MenuQueryCancel_Click;
		//
		// _MenuQuerySep1
		//
		_MenuQuerySep1.Name = "_MenuQuerySep1";
		_MenuQuerySep1.Size = new Size(247, 6);
		//
		// _MenuQueryCommit
		//
		_MenuQueryCommit.Image = Properties.Resources._MenuQueryCommit;
		_Locale.SetLocaleSymbol(_MenuQueryCommit, "rqoon:menu.query.commit");
		_MenuQueryCommit.Name = "_MenuQueryCommit";
		_MenuQueryCommit.ShortcutKeys = Keys.Control | Keys.Alt | Keys.C;
		_MenuQueryCommit.Size = new Size(250, 22);
		_MenuQueryCommit.Text = "C&ommit";
		_MenuQueryCommit.Click += _MenuQueryCommit_Click;
		//
		// _MenuQueryRollback
		//
		_MenuQueryRollback.Image = Properties.Resources._MenuQueryRollback;
		_Locale.SetLocaleSymbol(_MenuQueryRollback, "rqoon:menu.query.rollback");
		_MenuQueryRollback.Name = "_MenuQueryRollback";
		_MenuQueryRollback.ShortcutKeys = Keys.Control | Keys.Alt | Keys.R;
		_MenuQueryRollback.Size = new Size(250, 22);
		_MenuQueryRollback.Text = "&Rollback";
		_MenuQueryRollback.Click += _MenuQueryRollback_Click;
		//
		// _MenuQuerySep2
		//
		_MenuQuerySep2.Name = "_MenuQuerySep2";
		_MenuQuerySep2.Size = new Size(247, 6);
		//
		// _MenuQueryAutoCommit
		//
		_Locale.SetLocaleSymbol(_MenuQueryAutoCommit, "rqoon:menu.query.autocommit");
		_MenuQueryAutoCommit.Name = "_MenuQueryAutoCommit";
		_MenuQueryAutoCommit.Size = new Size(250, 22);
		_MenuQueryAutoCommit.Text = "&Auto-Commit";
		_MenuQueryAutoCommit.Click += _MenuQueryAutoCommit_Click;
		//
		// _MenuQueryStopOnError
		//
		_Locale.SetLocaleSymbol(_MenuQueryStopOnError, "rqoon:menu.query.stoponerror");
		_MenuQueryStopOnError.Name = "_MenuQueryStopOnError";
		_MenuQueryStopOnError.Size = new Size(250, 22);
		_MenuQueryStopOnError.Text = "S&top on Error";
		_MenuQueryStopOnError.Click += _MenuQueryStopOnError_Click;
		//
		// _MenuQuerySep3
		//
		_MenuQuerySep3.Name = "_MenuQuerySep3";
		_MenuQuerySep3.Size = new Size(197, 6);
		//
		// _MenuQueryFavorite
		//
		_Locale.SetLocaleSymbol(_MenuQueryFavorite, "rqoon:favorites.add");
		_MenuQueryFavorite.Name = "_MenuQueryFavorite";
		_MenuQueryFavorite.ShortcutKeys = Keys.Control | Keys.D;
		_MenuQueryFavorite.Size = new Size(200, 22);
		_MenuQueryFavorite.Text = "Add to &Favorites…";
		_MenuQueryFavorite.Click += _MenuQueryFavorite_Click;
		//
		// _MenuQueryRecall
		//
		_Locale.SetLocaleSymbol(_MenuQueryRecall, "rqoon:menu.query.recall");
		_MenuQueryRecall.Name = "_MenuQueryRecall";
		_MenuQueryRecall.ShortcutKeyDisplayString = "Ctrl+Alt+Space";
		_MenuQueryRecall.Size = new Size(200, 22);
		_MenuQueryRecall.Text = "Recall from &History/Favorites…";
		_MenuQueryRecall.Click += _MenuQueryRecall_Click;
		//
		// _MenuData
		//
		_MenuData.DropDownItems.AddRange(new ToolStripItem[] { _MenuDataEdit, _MenuDataApply, _MenuDataDiscard, _MenuDataShowSql, _MenuDataSep1, _MenuDataAddRow, _MenuDataDeleteRows, _MenuDataSetNull, _MenuDataRevert, _MenuDataSep2, _MenuDataEditTable });
		_Locale.SetLocaleSymbol(_MenuData, "rqoon:menu.data");
		_MenuData.Name = "_MenuData";
		_MenuData.Size = new Size(43, 20);
		_MenuData.Text = "&Data";
		_MenuData.DropDownOpening += _MenuData_DropDownOpening;
		//
		// _MenuDataEdit
		//
		_Locale.SetLocaleSymbol(_MenuDataEdit, "rqoon:menu.data.edit");
		_MenuDataEdit.Name = "_MenuDataEdit";
		_MenuDataEdit.Size = new Size(200, 22);
		_MenuDataEdit.Text = "&Edit Data";
		_MenuDataEdit.Click += _MenuDataEdit_Click;
		//
		// _MenuDataApply
		//
		_Locale.SetLocaleSymbol(_MenuDataApply, "rqoon:menu.data.apply");
		_MenuDataApply.Name = "_MenuDataApply";
		_MenuDataApply.ShortcutKeyDisplayString = "Ctrl+S";
		_MenuDataApply.Size = new Size(200, 22);
		_MenuDataApply.Text = "&Apply Changes";
		_MenuDataApply.Click += _MenuDataApply_Click;
		//
		// _MenuDataDiscard
		//
		_Locale.SetLocaleSymbol(_MenuDataDiscard, "rqoon:menu.data.discard");
		_MenuDataDiscard.Name = "_MenuDataDiscard";
		_MenuDataDiscard.Size = new Size(200, 22);
		_MenuDataDiscard.Text = "&Discard Changes";
		_MenuDataDiscard.Click += _MenuDataDiscard_Click;
		//
		// _MenuDataShowSql
		//
		_Locale.SetLocaleSymbol(_MenuDataShowSql, "rqoon:menu.data.showsql");
		_MenuDataShowSql.Name = "_MenuDataShowSql";
		_MenuDataShowSql.Size = new Size(200, 22);
		_MenuDataShowSql.Text = "Show &SQL…";
		_MenuDataShowSql.Click += _MenuDataShowSql_Click;
		//
		// _MenuDataSep1
		//
		_MenuDataSep1.Name = "_MenuDataSep1";
		_MenuDataSep1.Size = new Size(197, 6);
		//
		// _MenuDataAddRow
		//
		_Locale.SetLocaleSymbol(_MenuDataAddRow, "rqoon:menu.data.addrow");
		_MenuDataAddRow.Name = "_MenuDataAddRow";
		_MenuDataAddRow.ShortcutKeyDisplayString = "Ins";
		_MenuDataAddRow.Size = new Size(200, 22);
		_MenuDataAddRow.Text = "Add &Row";
		_MenuDataAddRow.Click += _MenuDataAddRow_Click;
		//
		// _MenuDataDeleteRows
		//
		_Locale.SetLocaleSymbol(_MenuDataDeleteRows, "rqoon:menu.data.deleterows");
		_MenuDataDeleteRows.Name = "_MenuDataDeleteRows";
		_MenuDataDeleteRows.ShortcutKeyDisplayString = "Del";
		_MenuDataDeleteRows.Size = new Size(200, 22);
		_MenuDataDeleteRows.Text = "De&lete Rows";
		_MenuDataDeleteRows.Click += _MenuDataDeleteRows_Click;
		//
		// _MenuDataSetNull
		//
		_Locale.SetLocaleSymbol(_MenuDataSetNull, "rqoon:menu.data.setnull");
		_MenuDataSetNull.Name = "_MenuDataSetNull";
		_MenuDataSetNull.ShortcutKeyDisplayString = "Ctrl+0";
		_MenuDataSetNull.Size = new Size(200, 22);
		_MenuDataSetNull.Text = "Set &NULL";
		_MenuDataSetNull.Click += _MenuDataSetNull_Click;
		//
		// _MenuDataRevert
		//
		_Locale.SetLocaleSymbol(_MenuDataRevert, "rqoon:menu.data.revert");
		_MenuDataRevert.Name = "_MenuDataRevert";
		_MenuDataRevert.Size = new Size(200, 22);
		_MenuDataRevert.Text = "Re&vert";
		_MenuDataRevert.Click += _MenuDataRevert_Click;
		//
		// _MenuDataSep2
		//
		_MenuDataSep2.Name = "_MenuDataSep2";
		_MenuDataSep2.Size = new Size(197, 6);
		//
		// _MenuDataEditTable
		//
		_Locale.SetLocaleSymbol(_MenuDataEditTable, "rqoon:menu.data.edittable");
		_MenuDataEditTable.Name = "_MenuDataEditTable";
		_MenuDataEditTable.Size = new Size(200, 22);
		_MenuDataEditTable.Text = "Edit &Table…";
		_MenuDataEditTable.Click += _MenuDataEditTable_Click;
		//
		// _MenuObject
		//
		_MenuObject.DropDownItems.AddRange(new ToolStripItem[] { _MenuObjectPlaceholder });
		_Locale.SetLocaleSymbol(_MenuObject, "rqoon:menu.object");
		_MenuObject.Name = "_MenuObject";
		_MenuObject.Size = new Size(54, 20);
		_MenuObject.Text = "&Object";
		_MenuObject.DropDownOpening += _MenuObject_DropDownOpening;
		//
		// _MenuObjectPlaceholder
		//
		_MenuObjectPlaceholder.Enabled = false;
		_MenuObjectPlaceholder.Name = "_MenuObjectPlaceholder";
		_MenuObjectPlaceholder.Size = new Size(200, 22);
		_MenuObjectPlaceholder.Text = "New";
		//
		// _MenuView
		//
		_MenuView.DropDownItems.AddRange(new ToolStripItem[] { _MenuViewExplorer, _MenuViewBindVariables, _MenuViewHistory, _MenuViewFavorites, _MenuViewSep1, _MenuViewSystemObjects, _MenuViewDataTypes, _MenuViewSep2, _MenuViewRefreshExplorer, _MenuViewRefresh, _MenuViewSep3, _MenuViewOutput, _MenuViewLog, _MenuViewTransactionLog, _MenuViewSep4, _MenuViewPinTab, _MenuViewCloseTab });
		_Locale.SetLocaleSymbol(_MenuView, "rqoon:menu.view");
		_MenuView.Name = "_MenuView";
		_MenuView.Size = new Size(44, 20);
		_MenuView.Text = "&View";
		_MenuView.DropDownOpening += _MenuView_DropDownOpening;
		//
		// _MenuViewExplorer
		//
		_MenuViewExplorer.Image = Properties.Resources._MenuViewExplorer;
		_Locale.SetLocaleSymbol(_MenuViewExplorer, "rqoon:menu.view.explorer");
		_MenuViewExplorer.Name = "_MenuViewExplorer";
		_MenuViewExplorer.ShortcutKeyDisplayString = "Alt+1";
		_MenuViewExplorer.Size = new Size(200, 22);
		_MenuViewExplorer.Text = "&Explorer";
		_MenuViewExplorer.Click += _MenuViewExplorer_Click;
		//
		// _MenuViewBindVariables
		//
		_Locale.SetLocaleSymbol(_MenuViewBindVariables, "rqoon:menu.view.bind");
		_MenuViewBindVariables.Name = "_MenuViewBindVariables";
		_MenuViewBindVariables.ShortcutKeyDisplayString = "Alt+2";
		_MenuViewBindVariables.Size = new Size(200, 22);
		_MenuViewBindVariables.Text = "&Bind Variables";
		_MenuViewBindVariables.Click += _MenuViewBindVariables_Click;
		//
		// _MenuViewHistory
		//
		_Locale.SetLocaleSymbol(_MenuViewHistory, "rqoon:menu.view.history");
		_MenuViewHistory.Name = "_MenuViewHistory";
		_MenuViewHistory.ShortcutKeyDisplayString = "Alt+3";
		_MenuViewHistory.Size = new Size(200, 22);
		_MenuViewHistory.Text = "&History";
		_MenuViewHistory.Click += _MenuViewHistory_Click;
		//
		// _MenuViewFavorites
		//
		_Locale.SetLocaleSymbol(_MenuViewFavorites, "rqoon:menu.view.favorites");
		_MenuViewFavorites.Name = "_MenuViewFavorites";
		_MenuViewFavorites.ShortcutKeyDisplayString = "Alt+4";
		_MenuViewFavorites.Size = new Size(200, 22);
		_MenuViewFavorites.Text = "&Favorites";
		_MenuViewFavorites.Click += _MenuViewFavorites_Click;
		//
		// _MenuViewSep1
		//
		_MenuViewSep1.Name = "_MenuViewSep1";
		_MenuViewSep1.Size = new Size(197, 6);
		//
		// _MenuViewSystemObjects
		//
		_Locale.SetLocaleSymbol(_MenuViewSystemObjects, "rqoon:menu.view.systemobjects");
		_MenuViewSystemObjects.Name = "_MenuViewSystemObjects";
		_MenuViewSystemObjects.Size = new Size(200, 22);
		_MenuViewSystemObjects.Text = "&System Objects";
		_MenuViewSystemObjects.Click += _MenuViewSystemObjects_Click;
		//
		// _MenuViewDataTypes
		//
		_Locale.SetLocaleSymbol(_MenuViewDataTypes, "rqoon:menu.view.datatypes");
		_MenuViewDataTypes.Name = "_MenuViewDataTypes";
		_MenuViewDataTypes.Size = new Size(200, 22);
		_MenuViewDataTypes.Text = "&Data Types";
		_MenuViewDataTypes.Click += _MenuViewDataTypes_Click;
		//
		// _MenuViewSep2
		//
		_MenuViewSep2.Name = "_MenuViewSep2";
		_MenuViewSep2.Size = new Size(197, 6);
		//
		// _MenuViewRefreshExplorer
		//
		_MenuViewRefreshExplorer.Image = Properties.Resources._MenuViewRefresh;
		_Locale.SetLocaleSymbol(_MenuViewRefreshExplorer, "rqoon:menu.view.refreshexplorer");
		_MenuViewRefreshExplorer.Name = "_MenuViewRefreshExplorer";
		_MenuViewRefreshExplorer.ShortcutKeys = Keys.Control | Keys.F5;
		_MenuViewRefreshExplorer.Size = new Size(200, 22);
		_MenuViewRefreshExplorer.Text = "Refresh E&xplorer";
		_MenuViewRefreshExplorer.Click += _MenuViewRefreshExplorer_Click;
		//
		// _MenuViewRefresh
		//
		_Locale.SetLocaleSymbol(_MenuViewRefresh, "rqoon:menu.view.refresh");
		_MenuViewRefresh.Name = "_MenuViewRefresh";
		_MenuViewRefresh.Size = new Size(200, 22);
		_MenuViewRefresh.Text = "&Refresh";
		_MenuViewRefresh.Click += _MenuViewRefresh_Click;
		//
		// _MenuViewSep3
		//
		_MenuViewSep3.Name = "_MenuViewSep3";
		_MenuViewSep3.Size = new Size(197, 6);
		//
		// _MenuViewOutput
		//
		_Locale.SetLocaleSymbol(_MenuViewOutput, "rqoon:menu.view.output");
		_MenuViewOutput.Name = "_MenuViewOutput";
		_MenuViewOutput.ShortcutKeys = Keys.Alt | Keys.D5;
		_MenuViewOutput.Size = new Size(200, 22);
		_MenuViewOutput.Text = "&Output";
		_MenuViewOutput.Click += _MenuViewOutput_Click;
		//
		// _MenuViewLog
		//
		_Locale.SetLocaleSymbol(_MenuViewLog, "rqoon:menu.view.log");
		_MenuViewLog.Name = "_MenuViewLog";
		_MenuViewLog.ShortcutKeys = Keys.Alt | Keys.D6;
		_MenuViewLog.Size = new Size(200, 22);
		_MenuViewLog.Text = "Run &Log";
		_MenuViewLog.Click += _MenuViewLog_Click;
		//
		// _MenuViewTransactionLog
		//
		_Locale.SetLocaleSymbol(_MenuViewTransactionLog, "rqoon:menu.view.transactionlog");
		_MenuViewTransactionLog.Name = "_MenuViewTransactionLog";
		_MenuViewTransactionLog.ShortcutKeys = Keys.Alt | Keys.D7;
		_MenuViewTransactionLog.Size = new Size(200, 22);
		_MenuViewTransactionLog.Text = "&Transaction Log";
		_MenuViewTransactionLog.Click += _MenuViewTransactionLog_Click;
		//
		// _MenuViewSep4
		//
		_MenuViewSep4.Name = "_MenuViewSep4";
		_MenuViewSep4.Size = new Size(197, 6);
		//
		// _MenuViewPinTab
		//
		_Locale.SetLocaleSymbol(_MenuViewPinTab, "rqoon:menu.view.pintab");
		_MenuViewPinTab.Name = "_MenuViewPinTab";
		_MenuViewPinTab.Size = new Size(200, 22);
		_MenuViewPinTab.Text = "&Pin Result";
		_MenuViewPinTab.Click += _MenuViewPinTab_Click;
		//
		// _MenuViewCloseTab
		//
		_Locale.SetLocaleSymbol(_MenuViewCloseTab, "rqoon:menu.view.closetab");
		_MenuViewCloseTab.Name = "_MenuViewCloseTab";
		_MenuViewCloseTab.Size = new Size(200, 22);
		_MenuViewCloseTab.Text = "&Close Result";
		_MenuViewCloseTab.Click += _MenuViewCloseTab_Click;
		//
		// _MenuTools
		//
		_MenuTools.DropDownItems.AddRange(new ToolStripItem[] { _MenuToolsHistory, _MenuToolsFavorites, _MenuToolsSep1, _MenuToolsOpenShell, _MenuToolsNewShell, _MenuToolsSep2, _MenuToolsPlugIns, _MenuToolsSettings });
		_Locale.SetLocaleSymbol(_MenuTools, "rqoon:menu.tools");
		_MenuTools.Name = "_MenuTools";
		_MenuTools.Size = new Size(46, 20);
		_MenuTools.Text = "&Tools";
		//
		// _MenuToolsHistory
		//
		_MenuToolsHistory.DropDownItems.AddRange(new ToolStripItem[] { _MenuToolsHistoryInsert, _MenuToolsHistoryPreview, _MenuToolsHistoryFavorite, _MenuToolsHistorySep1, _MenuToolsHistoryClear });
		_Locale.SetLocaleSymbol(_MenuToolsHistory, "rqoon:menu.tools.history");
		_MenuToolsHistory.Name = "_MenuToolsHistory";
		_MenuToolsHistory.Size = new Size(180, 22);
		_MenuToolsHistory.Text = "&History";
		_MenuToolsHistory.DropDownOpening += _MenuToolsHistory_DropDownOpening;
		//
		// _MenuToolsHistoryInsert
		//
		_Locale.SetLocaleSymbol(_MenuToolsHistoryInsert, "rqoon:history.insert");
		_MenuToolsHistoryInsert.Name = "_MenuToolsHistoryInsert";
		_MenuToolsHistoryInsert.ShortcutKeyDisplayString = "Enter";
		_MenuToolsHistoryInsert.Size = new Size(180, 22);
		_MenuToolsHistoryInsert.Text = "Copy to &Editor";
		_MenuToolsHistoryInsert.Click += _MenuToolsHistoryInsert_Click;
		//
		// _MenuToolsHistoryPreview
		//
		_Locale.SetLocaleSymbol(_MenuToolsHistoryPreview, "rqoon:history.preview");
		_MenuToolsHistoryPreview.Name = "_MenuToolsHistoryPreview";
		_MenuToolsHistoryPreview.ShortcutKeyDisplayString = "Space";
		_MenuToolsHistoryPreview.Size = new Size(180, 22);
		_MenuToolsHistoryPreview.Text = "&Preview";
		_MenuToolsHistoryPreview.Click += _MenuToolsHistoryPreview_Click;
		//
		// _MenuToolsHistoryFavorite
		//
		_Locale.SetLocaleSymbol(_MenuToolsHistoryFavorite, "rqoon:favorites.add");
		_MenuToolsHistoryFavorite.Name = "_MenuToolsHistoryFavorite";
		_MenuToolsHistoryFavorite.Size = new Size(200, 22);
		_MenuToolsHistoryFavorite.Text = "Add to &Favorites…";
		_MenuToolsHistoryFavorite.Click += _MenuToolsHistoryFavorite_Click;
		//
		// _MenuToolsHistorySep1
		//
		_MenuToolsHistorySep1.Name = "_MenuToolsHistorySep1";
		_MenuToolsHistorySep1.Size = new Size(177, 6);
		//
		// _MenuToolsHistoryClear
		//
		_Locale.SetLocaleSymbol(_MenuToolsHistoryClear, "rqoon:history.clear");
		_MenuToolsHistoryClear.Name = "_MenuToolsHistoryClear";
		_MenuToolsHistoryClear.Size = new Size(180, 22);
		_MenuToolsHistoryClear.Text = "C&lear History…";
		_MenuToolsHistoryClear.Click += _MenuToolsHistoryClear_Click;
		//
		// _MenuToolsFavorites
		//
		_MenuToolsFavorites.DropDownItems.AddRange(new ToolStripItem[] { _MenuToolsFavoritesInsert, _MenuToolsFavoritesPreview, _MenuToolsFavoritesSep1, _MenuToolsFavoritesEdit });
		_Locale.SetLocaleSymbol(_MenuToolsFavorites, "rqoon:menu.tools.favorites");
		_MenuToolsFavorites.Name = "_MenuToolsFavorites";
		_MenuToolsFavorites.Size = new Size(180, 22);
		_MenuToolsFavorites.Text = "&Favorites";
		_MenuToolsFavorites.DropDownOpening += _MenuToolsFavorites_DropDownOpening;
		//
		// _MenuToolsFavoritesInsert
		//
		_Locale.SetLocaleSymbol(_MenuToolsFavoritesInsert, "rqoon:favorites.insert");
		_MenuToolsFavoritesInsert.Name = "_MenuToolsFavoritesInsert";
		_MenuToolsFavoritesInsert.ShortcutKeyDisplayString = "Enter";
		_MenuToolsFavoritesInsert.Size = new Size(200, 22);
		_MenuToolsFavoritesInsert.Text = "Copy to &Editor";
		_MenuToolsFavoritesInsert.Click += _MenuToolsFavoritesInsert_Click;
		//
		// _MenuToolsFavoritesPreview
		//
		_Locale.SetLocaleSymbol(_MenuToolsFavoritesPreview, "rqoon:favorites.preview");
		_MenuToolsFavoritesPreview.Name = "_MenuToolsFavoritesPreview";
		_MenuToolsFavoritesPreview.ShortcutKeyDisplayString = "Space";
		_MenuToolsFavoritesPreview.Size = new Size(200, 22);
		_MenuToolsFavoritesPreview.Text = "&Preview";
		_MenuToolsFavoritesPreview.Click += _MenuToolsFavoritesPreview_Click;
		//
		// _MenuToolsFavoritesSep1
		//
		_MenuToolsFavoritesSep1.Name = "_MenuToolsFavoritesSep1";
		_MenuToolsFavoritesSep1.Size = new Size(197, 6);
		//
		// _MenuToolsFavoritesEdit
		//
		_Locale.SetLocaleSymbol(_MenuToolsFavoritesEdit, "rqoon:favorites.edit");
		_MenuToolsFavoritesEdit.Name = "_MenuToolsFavoritesEdit";
		_MenuToolsFavoritesEdit.ShortcutKeyDisplayString = "F2";
		_MenuToolsFavoritesEdit.Size = new Size(200, 22);
		_MenuToolsFavoritesEdit.Text = "Ed&it…";
		_MenuToolsFavoritesEdit.Click += _MenuToolsFavoritesEdit_Click;
		//
		// _MenuToolsSep1
		//
		_MenuToolsSep1.Name = "_MenuToolsSep1";
		_MenuToolsSep1.Size = new Size(177, 6);
		//
		// _MenuToolsOpenShell
		//
		_Locale.SetLocaleSymbol(_MenuToolsOpenShell, "rqoon:menu.tools.openshell");
		_MenuToolsOpenShell.Name = "_MenuToolsOpenShell";
		_MenuToolsOpenShell.ShortcutKeys = Keys.Control | Keys.Shift | Keys.L;
		_MenuToolsOpenShell.Size = new Size(180, 22);
		_MenuToolsOpenShell.Text = "&Open in Shell";
		_MenuToolsOpenShell.Click += _MenuToolsOpenShell_Click;
		//
		// _MenuToolsNewShell
		//
		_Locale.SetLocaleSymbol(_MenuToolsNewShell, "rqoon:menu.tools.newshell");
		_MenuToolsNewShell.Name = "_MenuToolsNewShell";
		_MenuToolsNewShell.Size = new Size(180, 22);
		_MenuToolsNewShell.Text = "&New Shell";
		_MenuToolsNewShell.Click += _MenuToolsNewShell_Click;
		//
		// _MenuToolsSep2
		//
		_MenuToolsSep2.Name = "_MenuToolsSep2";
		_MenuToolsSep2.Size = new Size(177, 6);
		//
		// _MenuToolsPlugIns
		//
		_Locale.SetLocaleSymbol(_MenuToolsPlugIns, "rqoon:menu.tools.plugins");
		_MenuToolsPlugIns.Name = "_MenuToolsPlugIns";
		_MenuToolsPlugIns.Size = new Size(180, 22);
		_MenuToolsPlugIns.Text = "&Plug-Ins…";
		_MenuToolsPlugIns.Click += _MenuToolsPlugIns_Click;
		//
		// _MenuToolsSettings
		//
		_MenuToolsSettings.Image = Properties.Resources._MenuToolsSettings;
		_Locale.SetLocaleSymbol(_MenuToolsSettings, "rqoon:menu.tools.settings");
		_MenuToolsSettings.Name = "_MenuToolsSettings";
		_MenuToolsSettings.ShortcutKeys = Keys.F8;
		_MenuToolsSettings.Size = new Size(180, 22);
		_MenuToolsSettings.Text = "&Settings…";
		_MenuToolsSettings.Click += _MenuToolsSettings_Click;
		//
		// _MenuWindow
		//
		_MenuWindow.DropDownItems.AddRange(new ToolStripItem[] { _MenuWindowNone });
		_Locale.SetLocaleSymbol(_MenuWindow, "rqoon:menu.window");
		_MenuWindow.Name = "_MenuWindow";
		_MenuWindow.Size = new Size(63, 20);
		_MenuWindow.Text = "&Window";
		_MenuWindow.DropDownOpening += _MenuWindow_DropDownOpening;
		//
		// _MenuWindowNone
		//
		_MenuWindowNone.Enabled = false;
		_MenuWindowNone.Name = "_MenuWindowNone";
		_MenuWindowNone.Size = new Size(180, 22);
		_MenuWindowNone.Text = "(none)";
		//
		// _MenuHelp
		//
		_MenuHelp.DropDownItems.AddRange(new ToolStripItem[] { _MenuHelpShowHelp, _MenuHelpOn, _MenuHelpSep1, _MenuHelpFeedback, _MenuHelpLog, _MenuHelpSep2, _MenuHelpVisit, _MenuHelpAbout });
		_Locale.SetLocaleSymbol(_MenuHelp, "rqoon:menu.help");
		_MenuHelp.Name = "_MenuHelp";
		_MenuHelp.Size = new Size(44, 20);
		_MenuHelp.Text = "&Help";
		_MenuHelp.DropDownOpening += _MenuHelp_DropDownOpening;
		//
		// _MenuHelpShowHelp
		//
		_MenuHelpShowHelp.Image = Properties.Resources._MenuHelpShowHelp;
		_Locale.SetLocaleSymbol(_MenuHelpShowHelp, "rqoon:menu.help.showhelp");
		_MenuHelpShowHelp.Name = "_MenuHelpShowHelp";
		_MenuHelpShowHelp.ShortcutKeys = Keys.F1;
		_MenuHelpShowHelp.Size = new Size(180, 22);
		_MenuHelpShowHelp.Text = "Show &Help…";
		_MenuHelpShowHelp.Click += _MenuHelpShowHelp_Click;
		//
		// _MenuHelpOn
		//
		_Locale.SetLocaleSymbol(_MenuHelpOn, "rqoon:menu.help.on");
		_MenuHelpOn.Name = "_MenuHelpOn";
		_MenuHelpOn.Size = new Size(180, 22);
		_MenuHelpOn.Text = "Help &On";
		//
		// _MenuHelpSep1
		//
		_MenuHelpSep1.Name = "_MenuHelpSep1";
		_MenuHelpSep1.Size = new Size(177, 6);
		//
		// _MenuHelpFeedback
		//
		_Locale.SetLocaleSymbol(_MenuHelpFeedback, "rqoon:menu.help.feedback");
		_MenuHelpFeedback.Name = "_MenuHelpFeedback";
		_MenuHelpFeedback.Size = new Size(180, 22);
		_MenuHelpFeedback.Text = "Give &Feedback…";
		_MenuHelpFeedback.Click += _MenuHelpFeedback_Click;
		//
		// _MenuHelpLog
		//
		_MenuHelpLog.Image = Properties.Resources._MenuHelpLog;
		_Locale.SetLocaleSymbol(_MenuHelpLog, "rqoon:menu.help.log");
		_MenuHelpLog.Name = "_MenuHelpLog";
		_MenuHelpLog.Size = new Size(180, 22);
		_MenuHelpLog.Text = "Error &Logs…";
		_MenuHelpLog.Click += _MenuHelpLog_Click;
		// 
		// _MenuHelpSep2
		// 
		_MenuHelpSep2.Name = "_MenuHelpSep2";
		_MenuHelpSep2.Size = new Size(177, 6);
		// 
		// _MenuHelpVisit
		// 
		_MenuHelpVisit.Image = Properties.Resources._MenuHelpVisit;
		_Locale.SetLocaleSymbol(_MenuHelpVisit, "rqoon:menu.help.visit");
		_MenuHelpVisit.Name = "_MenuHelpVisit";
		_MenuHelpVisit.Size = new Size(180, 22);
		_MenuHelpVisit.Text = "&Visit robbiblubber.org…";
		_MenuHelpVisit.Click += _MenuHelpVisit_Click;
		//
		// _MenuHelpAbout
		//
		_MenuHelpAbout.Image = Properties.Resources._MenuHelpAbout;
		_Locale.SetLocaleSymbol(_MenuHelpAbout, "rqoon:menu.help.about");
		_MenuHelpAbout.Name = "_MenuHelpAbout";
		_MenuHelpAbout.Size = new Size(180, 22);
		_MenuHelpAbout.Text = "&About…";
		_MenuHelpAbout.Click += _MenuHelpAbout_Click;
		//
		// _MenuMain
		//
		_MenuMain.Items.AddRange(new ToolStripItem[] { _MenuFile, _MenuEdit, _MenuQuery, _MenuData, _MenuObject, _MenuView, _MenuTools, _MenuWindow, _MenuHelp });
		_MenuMain.Location = new Point(0, 0);
		_MenuMain.Name = "_MenuMain";
		_MenuMain.Size = new Size(884, 24);
		_MenuMain.TabIndex = 0;
		//
		// _SplitMain
		//
		_SplitMain.Dock = DockStyle.Fill;
		_SplitMain.FixedPanel = FixedPanel.Panel1;
		_SplitMain.Location = new Point(0, 24);
		_SplitMain.Name = "_SplitMain";
		//
		// _SplitMain.Panel1
		//
		_SplitMain.Panel1.Controls.Add(_Explorer);
		//
		// _SplitMain.Panel2
		//
		_SplitMain.Panel2.Controls.Add(_SplitEditor);
		_Layout.SetSaveLayout(_SplitMain, true);
		_SplitMain.Size = new Size(884, 515);
		_SplitMain.Panel1MinSize = 120;
		_SplitMain.Panel2MinSize = 200;
		_SplitMain.SplitterDistance = 260;
		_SplitMain.TabIndex = 1;
		//
		// _Explorer
		//
		_Explorer.Dock = DockStyle.Fill;
		_Explorer.Location = new Point(0, 0);
		_Explorer.Name = "_Explorer";
		_Explorer.RefreshShortcutKeys = Keys.Control | Keys.F5;
		_Explorer.Size = new Size(260, 515);
		_Explorer.TabIndex = 0;
		_Explorer.ActionExecuted += _Explorer_ActionExecuted;
		_Explorer.ChildrenLoaded += _Explorer_ChildrenLoaded;
		_Explorer.ItemActivated += _Explorer_ItemActivated;
		_Explorer.MenuOpening += _Explorer_MenuOpening;
		_Explorer.AfterSelect += _Explorer_AfterSelect;
		//
		// _SplitEditor
		//
		_SplitEditor.Dock = DockStyle.Fill;
		_SplitEditor.Location = new Point(0, 0);
		_SplitEditor.Name = "_SplitEditor";
		_SplitEditor.Orientation = Orientation.Horizontal;
		//
		// _SplitEditor.Panel1
		//
		_SplitEditor.Panel1.Controls.Add(_Tabs);
		//
		// _SplitEditor.Panel2
		//
		_Layout.SetSaveLayout(_SplitEditor, true);
		_SplitEditor.Size = new Size(620, 515);
		_SplitEditor.Panel1MinSize = 60;
		_SplitEditor.Panel2MinSize = 60;
		_SplitEditor.SplitterDistance = 250;
		_SplitEditor.TabIndex = 0;
		//
		// _Tabs
		//
		_Tabs.Dock = DockStyle.Fill;
		_Tabs.Location = new Point(0, 0);
		_Tabs.Name = "_Tabs";
		_Tabs.Size = new Size(620, 250);
		_Tabs.TabIndex = 0;
		_Tabs.SelectedIndexChanged += _Tabs_SelectedIndexChanged;
		//
		// _StatusMain
		//
		_StatusMain.Items.AddRange(new ToolStripItem[] { _IconState, _IconTransaction, _LabelState, _LabelTransaction, _LabelEdits, _LabelMessage, _LabelConnection });
		_StatusMain.Location = new Point(0, 539);
		_StatusMain.Name = "_StatusMain";
		_StatusMain.ShowItemToolTips = true;
		_StatusMain.Size = new Size(884, 22);
		_StatusMain.TabIndex = 2;
		//
		// _IconState
		//
		_IconState.DisplayStyle = ToolStripItemDisplayStyle.Image;
		_IconState.Name = "_IconState";
		_IconState.Size = new Size(16, 17);
		//
		// _IconTransaction
		//
		_IconTransaction.DisplayStyle = ToolStripItemDisplayStyle.Image;
		_IconTransaction.Name = "_IconTransaction";
		_IconTransaction.Size = new Size(16, 17);
		//
		// _LabelState
		//
		_LabelState.DisplayStyle = ToolStripItemDisplayStyle.Text;
		_LabelState.Name = "_LabelState";
		_LabelState.Size = new Size(0, 17);
		//
		// _LabelTransaction
		//
		_LabelTransaction.DisplayStyle = ToolStripItemDisplayStyle.Text;
		_LabelTransaction.Name = "_LabelTransaction";
		_LabelTransaction.Size = new Size(0, 17);
		//
		// _LabelEdits
		//
		_LabelEdits.DisplayStyle = ToolStripItemDisplayStyle.Text;
		_LabelEdits.Name = "_LabelEdits";
		_LabelEdits.Size = new Size(0, 17);
		//
		// _LabelMessage
		//
		_LabelMessage.Name = "_LabelMessage";
		_LabelMessage.Size = new Size(869, 17);
		_LabelMessage.Spring = true;
		_LabelMessage.TextAlign = ContentAlignment.MiddleLeft;
		//
		// _LabelConnection
		//
		_LabelConnection.Name = "_LabelConnection";
		_LabelConnection.Size = new Size(0, 17);
		_LabelConnection.TextAlign = ContentAlignment.MiddleRight;
		//
		// _SqlWindow
		//
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(884, 561);
		Controls.Add(_SplitMain);
		Controls.Add(_StatusMain);
		Controls.Add(_MenuMain);
		MainMenuStrip = _MenuMain;
		MinimumSize = new Size(480, 320);
		Name = "_SqlWindow";
		Text = "rqoon";
		FormClosing += _SqlWindow_FormClosing;
		Load += _SqlWindow_Load;
		_MenuMain.ResumeLayout(false);
		_MenuMain.PerformLayout();
		_SplitMain.Panel1.ResumeLayout(false);
		_SplitMain.Panel2.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize) _SplitMain).EndInit();
		_SplitMain.ResumeLayout(false);
		_SplitEditor.Panel1.ResumeLayout(false);
		_SplitEditor.Panel2.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize) _SplitEditor).EndInit();
		_SplitEditor.ResumeLayout(false);
		_StatusMain.ResumeLayout(false);
		_StatusMain.PerformLayout();
		ResumeLayout(false);
		PerformLayout();
	}

	#endregion

	private Robbiblubber.Localization.Controls.LocaleProvider _Locale;
	private Robbiblubber.Spellbook.Controls.Themes.ThemeProvider _ThemeProvider;
	private Robbiblubber.Spellbook.Controls.WindowLayoutProvider _Layout;
	private Robbiblubber.Spellbook.Controls.EditCommandProvider _Edit;
	private System.Windows.Forms.ToolStripMenuItem _MenuFile;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileNewWindow;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileNewTab;
	private System.Windows.Forms.ToolStripSeparator _MenuFileSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileOpenScript;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileSave;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileSaveAs;
	private System.Windows.Forms.ToolStripSeparator _MenuFileSep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileCloseWindow;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileCloseTab;
	private System.Windows.Forms.ToolStripSeparator _MenuFileSep3;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileConnections;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileConnectAdHoc;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileConnect;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileDisconnect;
	private System.Windows.Forms.ToolStripSeparator _MenuFileSep4;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileRecent;
	private System.Windows.Forms.ToolStripSeparator _MenuFileSep5;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileExit;
	private System.Windows.Forms.ToolStripMenuItem _MenuEdit;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditUndo;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditRedo;
	private System.Windows.Forms.ToolStripSeparator _MenuEditSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditCut;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditCopy;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditPaste;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditDelete;
	private System.Windows.Forms.ToolStripSeparator _MenuEditSep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditSelectAll;
	private System.Windows.Forms.ToolStripSeparator _MenuEditSep3;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditFind;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditFindNext;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditFindPrevious;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditReplace;
	private System.Windows.Forms.ToolStripMenuItem _MenuQuery;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryExecute;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryExecuteStatement;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryExplain;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryCancel;
	private System.Windows.Forms.ToolStripSeparator _MenuQuerySep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryCommit;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryRollback;
	private System.Windows.Forms.ToolStripSeparator _MenuQuerySep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryAutoCommit;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryStopOnError;
	private System.Windows.Forms.ToolStripSeparator _MenuQuerySep3;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryFavorite;
	private System.Windows.Forms.ToolStripMenuItem _MenuQueryRecall;
	private System.Windows.Forms.ToolStripMenuItem _MenuData;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataEdit;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataApply;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataDiscard;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataShowSql;
	private System.Windows.Forms.ToolStripSeparator _MenuDataSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataAddRow;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataDeleteRows;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataSetNull;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataRevert;
	private System.Windows.Forms.ToolStripSeparator _MenuDataSep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuDataEditTable;
	private System.Windows.Forms.ToolStripMenuItem _MenuObject;
	private System.Windows.Forms.ToolStripMenuItem _MenuObjectPlaceholder;
	private System.Windows.Forms.ToolStripMenuItem _MenuView;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewExplorer;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewBindVariables;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewHistory;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewFavorites;
	private System.Windows.Forms.ToolStripSeparator _MenuViewSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewSystemObjects;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewDataTypes;
	private System.Windows.Forms.ToolStripSeparator _MenuViewSep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewRefreshExplorer;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewRefresh;
	private System.Windows.Forms.ToolStripSeparator _MenuViewSep3;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewOutput;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewLog;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewTransactionLog;
	private System.Windows.Forms.ToolStripSeparator _MenuViewSep4;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewPinTab;
	private System.Windows.Forms.ToolStripMenuItem _MenuViewCloseTab;
	private System.Windows.Forms.ToolStripMenuItem _MenuTools;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsHistory;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsHistoryInsert;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsHistoryPreview;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsHistoryFavorite;
	private System.Windows.Forms.ToolStripSeparator _MenuToolsHistorySep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsHistoryClear;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsFavorites;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsFavoritesInsert;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsFavoritesPreview;
	private System.Windows.Forms.ToolStripSeparator _MenuToolsFavoritesSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsFavoritesEdit;
	private System.Windows.Forms.ToolStripSeparator _MenuToolsSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsOpenShell;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsNewShell;
	private System.Windows.Forms.ToolStripSeparator _MenuToolsSep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsPlugIns;
	private System.Windows.Forms.ToolStripMenuItem _MenuToolsSettings;
	private System.Windows.Forms.ToolStripMenuItem _MenuWindow;
	private System.Windows.Forms.ToolStripMenuItem _MenuWindowNone;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelp;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelpShowHelp;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelpOn;
	private System.Windows.Forms.ToolStripSeparator _MenuHelpSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelpFeedback;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelpLog;
	private System.Windows.Forms.ToolStripSeparator _MenuHelpSep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelpVisit;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelpAbout;
	private System.Windows.Forms.MenuStrip _MenuMain;
	private System.Windows.Forms.SplitContainer _SplitMain;
	private Robbiblubber.Data.Databases.Controls.CatalogTreeView _Explorer;
	private System.Windows.Forms.SplitContainer _SplitEditor;
	private Robbiblubber.Data.Databases.Client._ScriptTabControl _Tabs;
	private System.Windows.Forms.StatusStrip _StatusMain;
	private System.Windows.Forms.ToolStripStatusLabel _IconState;
	private System.Windows.Forms.ToolStripStatusLabel _IconTransaction;
	private System.Windows.Forms.ToolStripStatusLabel _LabelState;
	private System.Windows.Forms.ToolStripStatusLabel _LabelTransaction;
	private System.Windows.Forms.ToolStripStatusLabel _LabelEdits;
	private System.Windows.Forms.ToolStripStatusLabel _LabelMessage;
	private System.Windows.Forms.ToolStripStatusLabel _LabelConnection;
}
