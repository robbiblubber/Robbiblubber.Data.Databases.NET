namespace Robbiblubber.Data.Databases.Client;

using Robbiblubber.Data.Databases.Controls;

partial class _ConnectionWindow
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
		_MenuFile = new ToolStripMenuItem();
		_MenuFileNew = new ToolStripMenuItem();
		_MenuFileNewFile = new ToolStripMenuItem();
		_MenuFileNewConnection = new ToolStripMenuItem();
		_MenuFileNewFolder = new ToolStripMenuItem();
		_MenuFileOpenFile = new ToolStripMenuItem();
		_MenuFileCloseFile = new ToolStripMenuItem();
		_MenuFileSep1 = new ToolStripSeparator();
		_MenuFileSetSecret = new ToolStripMenuItem();
		_MenuFileRemoveSecret = new ToolStripMenuItem();
		_MenuFileSep2 = new ToolStripSeparator();
		_MenuFileLock = new ToolStripMenuItem();
		_MenuEdit = new ToolStripMenuItem();
		_MenuEditRename = new ToolStripMenuItem();
		_MenuEditDelete = new ToolStripMenuItem();
		_MenuEditSep1 = new ToolStripSeparator();
		_MenuEditProperties = new ToolStripMenuItem();
		_MenuConnect = new ToolStripMenuItem();
		_MenuConnectConnect = new ToolStripMenuItem();
		_MenuConnectNewWindow = new ToolStripMenuItem();
		_MenuConnectSep1 = new ToolStripSeparator();
		_MenuConnectShell = new ToolStripMenuItem();
		_MenuHelp = new ToolStripMenuItem();
		_MenuHelpShowHelp = new ToolStripMenuItem();
		_MenuMain = new MenuStrip();
		_Tree = new Robbiblubber.Data.Databases.Controls.ConnectionTreeView();
		_PanelButtons = new Panel();
		_ButtonProperties = new Button();
		_ButtonConnect = new Button();
		_ButtonConnectNew = new Button();
		_ButtonCancel = new Button();
		_MenuMain.SuspendLayout();
		_PanelButtons.SuspendLayout();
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
		// _MenuFile
		//
		_MenuFile.DropDownItems.AddRange(new ToolStripItem[] { _MenuFileNew, _MenuFileOpenFile, _MenuFileCloseFile, _MenuFileSep1, _MenuFileSetSecret, _MenuFileRemoveSecret, _MenuFileSep2, _MenuFileLock });
		_Locale.SetLocaleSymbol(_MenuFile, "rqoon:menu.file");
		_MenuFile.Name = "_MenuFile";
		_MenuFile.Size = new Size(37, 20);
		_MenuFile.Text = "&File";
		_MenuFile.DropDownOpening += _MenuCommands_DropDownOpening;
		_MenuFile.DropDownClosed += _MenuCommands_DropDownClosed;
		//
		// _MenuFileNew
		//
		_MenuFileNew.DropDownItems.AddRange(new ToolStripItem[] { _MenuFileNewFile, _MenuFileNewConnection, _MenuFileNewFolder });
		_Locale.SetLocaleSymbol(_MenuFileNew, "rqoon:menu.file.new");
		_MenuFileNew.Name = "_MenuFileNew";
		_MenuFileNew.Size = new Size(220, 22);
		_MenuFileNew.Text = "&New";
		//
		// _MenuFileNewFile
		//
		_Locale.SetLocaleSymbol(_MenuFileNewFile, "rqoon:menu.file.new.file");
		_MenuFileNewFile.Name = "_MenuFileNewFile";
		_MenuFileNewFile.ShortcutKeys = Keys.Control | Keys.Shift | Keys.N;
		_MenuFileNewFile.ShowShortcutKeys = false;
		_MenuFileNewFile.Size = new Size(180, 22);
		_MenuFileNewFile.Text = "&File…";
		//
		// _MenuFileNewConnection
		//
		_MenuFileNewConnection.Image = Properties.Resources._MenuFileNewConnection;
		_Locale.SetLocaleSymbol(_MenuFileNewConnection, "rqoon:menu.file.new.connection");
		_MenuFileNewConnection.Name = "_MenuFileNewConnection";
		_MenuFileNewConnection.ShortcutKeys = Keys.Control | Keys.N;
		_MenuFileNewConnection.Size = new Size(180, 22);
		_MenuFileNewConnection.Text = "&Connection…";
		//
		// _MenuFileNewFolder
		//
		_Locale.SetLocaleSymbol(_MenuFileNewFolder, "rqoon:menu.file.new.folder");
		_MenuFileNewFolder.Name = "_MenuFileNewFolder";
		_MenuFileNewFolder.ShortcutKeys = Keys.Control | Keys.Shift | Keys.F;
		_MenuFileNewFolder.ShowShortcutKeys = false;
		_MenuFileNewFolder.Size = new Size(180, 22);
		_MenuFileNewFolder.Text = "F&older";
		//
		// _MenuFileOpenFile
		//
		_MenuFileOpenFile.Image = Properties.Resources._MenuFileOpenFile;
		_Locale.SetLocaleSymbol(_MenuFileOpenFile, "rqoon:menu.file.open");
		_MenuFileOpenFile.Name = "_MenuFileOpenFile";
		_MenuFileOpenFile.ShortcutKeys = Keys.Control | Keys.O;
		_MenuFileOpenFile.Size = new Size(220, 22);
		_MenuFileOpenFile.Text = "&Open…";
		//
		// _MenuFileCloseFile
		//
		_Locale.SetLocaleSymbol(_MenuFileCloseFile, "rqoon:menu.file.closefile");
		_MenuFileCloseFile.Name = "_MenuFileCloseFile";
		_MenuFileCloseFile.Size = new Size(220, 22);
		_MenuFileCloseFile.Text = "&Close";
		//
		// _MenuFileSep1
		//
		_MenuFileSep1.Name = "_MenuFileSep1";
		_MenuFileSep1.Size = new Size(217, 6);
		//
		// _MenuFileSetSecret
		//
		_Locale.SetLocaleSymbol(_MenuFileSetSecret, "rqoon:menu.file.setsecret");
		_MenuFileSetSecret.Name = "_MenuFileSetSecret";
		_MenuFileSetSecret.Size = new Size(220, 22);
		_MenuFileSetSecret.Text = "Set &Password…";
		//
		// _MenuFileRemoveSecret
		//
		_Locale.SetLocaleSymbol(_MenuFileRemoveSecret, "rqoon:menu.file.removesecret");
		_MenuFileRemoveSecret.Name = "_MenuFileRemoveSecret";
		_MenuFileRemoveSecret.Size = new Size(220, 22);
		_MenuFileRemoveSecret.Text = "&Remove Password";
		//
		// _MenuFileSep2
		//
		_MenuFileSep2.Name = "_MenuFileSep2";
		_MenuFileSep2.Size = new Size(217, 6);
		//
		// _MenuFileLock
		//
		_Locale.SetLocaleSymbol(_MenuFileLock, "rqoon:menu.file.lock");
		_MenuFileLock.Name = "_MenuFileLock";
		_MenuFileLock.ShortcutKeys = Keys.Control | Keys.L;
		_MenuFileLock.Size = new Size(220, 22);
		_MenuFileLock.Text = "&Lock";
		//
		// _MenuEdit
		//
		_MenuEdit.DropDownItems.AddRange(new ToolStripItem[] { _MenuEditRename, _MenuEditDelete, _MenuEditSep1, _MenuEditProperties });
		_Locale.SetLocaleSymbol(_MenuEdit, "rqoon:menu.edit");
		_MenuEdit.Name = "_MenuEdit";
		_MenuEdit.Size = new Size(39, 20);
		_MenuEdit.Text = "&Edit";
		_MenuEdit.DropDownOpening += _MenuCommands_DropDownOpening;
		_MenuEdit.DropDownClosed += _MenuCommands_DropDownClosed;
		//
		// _MenuEditRename
		//
		_Locale.SetLocaleSymbol(_MenuEditRename, "rqoon:menu.edit.rename");
		_MenuEditRename.Name = "_MenuEditRename";
		_MenuEditRename.ShortcutKeyDisplayString = "F2";
		_MenuEditRename.Size = new Size(200, 22);
		_MenuEditRename.Text = "&Rename";
		//
		// _MenuEditDelete
		//
		_MenuEditDelete.Image = Properties.Resources._MenuEditDelete;
		_Locale.SetLocaleSymbol(_MenuEditDelete, "rqoon:menu.edit.delete");
		_MenuEditDelete.Name = "_MenuEditDelete";
		_MenuEditDelete.ShortcutKeyDisplayString = "Del";
		_MenuEditDelete.Size = new Size(200, 22);
		_MenuEditDelete.Text = "&Delete";
		//
		// _MenuEditSep1
		//
		_MenuEditSep1.Name = "_MenuEditSep1";
		_MenuEditSep1.Size = new Size(197, 6);
		//
		// _MenuEditProperties
		//
		_Locale.SetLocaleSymbol(_MenuEditProperties, "rqoon:menu.edit.properties");
		_MenuEditProperties.Name = "_MenuEditProperties";
		_MenuEditProperties.ShortcutKeyDisplayString = "Alt+Enter";
		_MenuEditProperties.ShortcutKeys = Keys.Alt | Keys.Enter;
		_MenuEditProperties.Size = new Size(200, 22);
		_MenuEditProperties.Text = "&Properties…";
		//
		// _MenuConnect
		//
		_MenuConnect.DropDownItems.AddRange(new ToolStripItem[] { _MenuConnectConnect, _MenuConnectNewWindow, _MenuConnectSep1, _MenuConnectShell });
		_Locale.SetLocaleSymbol(_MenuConnect, "rqoon:menu.connect");
		_MenuConnect.Name = "_MenuConnect";
		_MenuConnect.Size = new Size(64, 20);
		_MenuConnect.Text = "&Connect";
		_MenuConnect.DropDownOpening += _MenuCommands_DropDownOpening;
		_MenuConnect.DropDownClosed += _MenuCommands_DropDownClosed;
		//
		// _MenuConnectConnect
		//
		_MenuConnectConnect.Image = Properties.Resources._MenuConnectConnect;
		_Locale.SetLocaleSymbol(_MenuConnectConnect, "rqoon:menu.connect.connect");
		_MenuConnectConnect.Name = "_MenuConnectConnect";
		_MenuConnectConnect.ShortcutKeyDisplayString = "Enter";
		_MenuConnectConnect.Size = new Size(250, 22);
		_MenuConnectConnect.Text = "&Connect";
		//
		// _MenuConnectNewWindow
		//
		_Locale.SetLocaleSymbol(_MenuConnectNewWindow, "rqoon:menu.connect.newwindow");
		_MenuConnectNewWindow.Name = "_MenuConnectNewWindow";
		_MenuConnectNewWindow.ShortcutKeyDisplayString = "Ctrl+Enter";
		_MenuConnectNewWindow.ShortcutKeys = Keys.Control | Keys.Enter;
		_MenuConnectNewWindow.Size = new Size(250, 22);
		_MenuConnectNewWindow.Text = "Connect in New &Window";
		//
		// _MenuConnectSep1
		//
		_MenuConnectSep1.Name = "_MenuConnectSep1";
		_MenuConnectSep1.Size = new Size(247, 6);
		//
		// _MenuConnectShell
		//
		_Locale.SetLocaleSymbol(_MenuConnectShell, "rqoon:menu.connect.shell");
		_MenuConnectShell.Name = "_MenuConnectShell";
		_MenuConnectShell.Size = new Size(250, 22);
		_MenuConnectShell.Text = "Open in &Shell";
		_MenuConnectShell.Click += _MenuConnectShell_Click;
		//
		// _MenuHelp
		//
		_MenuHelp.DropDownItems.AddRange(new ToolStripItem[] { _MenuHelpShowHelp });
		_Locale.SetLocaleSymbol(_MenuHelp, "rqoon:menu.help");
		_MenuHelp.Name = "_MenuHelp";
		_MenuHelp.Size = new Size(44, 20);
		_MenuHelp.Text = "&Help";
		//
		// _MenuHelpShowHelp
		//
		_MenuHelpShowHelp.Image = Properties.Resources._MenuHelpShowHelp;
		_Locale.SetLocaleSymbol(_MenuHelpShowHelp, "rqoon:menu.help.showhelp");
		_MenuHelpShowHelp.Name = "_MenuHelpShowHelp";
		_MenuHelpShowHelp.ShortcutKeys = Keys.F1;
		_MenuHelpShowHelp.Size = new Size(180, 22);
		_MenuHelpShowHelp.Text = "Show &Help";
		_MenuHelpShowHelp.Click += _MenuHelpShowHelp_Click;
		//
		// _MenuMain
		//
		_MenuMain.Items.AddRange(new ToolStripItem[] { _MenuFile, _MenuEdit, _MenuConnect, _MenuHelp });
		_MenuMain.Location = new Point(0, 0);
		_MenuMain.Name = "_MenuMain";
		_MenuMain.Size = new Size(470, 24);
		_MenuMain.TabIndex = 0;
		//
		// _Tree
		//
		_Tree.Dock = DockStyle.Fill;
		_Tree.Location = new Point(0, 24);
		_Tree.Name = "_Tree";
		_Tree.Size = new Size(470, 449);
		_Tree.TabIndex = 1;
		_Tree.AfterSelect += _Tree_AfterSelect;
		_Tree.ProviderActivated += _Tree_ProviderActivated;
		_Tree.MenuOpening += _Tree_MenuOpening;
		//
		// _PanelButtons
		//
		_PanelButtons.Controls.Add(_ButtonProperties);
		_PanelButtons.Controls.Add(_ButtonConnect);
		_PanelButtons.Controls.Add(_ButtonConnectNew);
		_PanelButtons.Controls.Add(_ButtonCancel);
		_PanelButtons.Dock = DockStyle.Bottom;
		_PanelButtons.Location = new Point(0, 473);
		_PanelButtons.Name = "_PanelButtons";
		_PanelButtons.Size = new Size(470, 48);
		_PanelButtons.TabIndex = 2;
		//
		// _ButtonProperties
		//
		_ButtonProperties.Anchor =  AnchorStyles.Bottom | AnchorStyles.Left;
		_Locale.SetLocaleSymbol(_ButtonProperties, "rqoon:connections.properties");
		_ButtonProperties.Location = new Point(12, 10);
		_ButtonProperties.Name = "_ButtonProperties";
		_ButtonProperties.Size = new Size(96, 26);
		_ButtonProperties.TabIndex = 0;
		_ButtonProperties.Text = "Properties…";
		_ButtonProperties.UseVisualStyleBackColor = true;
		_ButtonProperties.Click += _ButtonProperties_Click;
		//
		// _ButtonConnect
		//
		_ButtonConnect.Anchor =  AnchorStyles.Bottom | AnchorStyles.Right;
		_Locale.SetLocaleSymbol(_ButtonConnect, "rqoon:connections.connect");
		_ButtonConnect.Location = new Point(136, 10);
		_ButtonConnect.Name = "_ButtonConnect";
		_ButtonConnect.Size = new Size(96, 26);
		_ButtonConnect.TabIndex = 1;
		_ButtonConnect.Text = "Connect";
		_ButtonConnect.UseVisualStyleBackColor = true;
		_ButtonConnect.Click += _ButtonConnect_Click;
		//
		// _ButtonConnectNew
		//
		_ButtonConnectNew.Anchor =  AnchorStyles.Bottom | AnchorStyles.Right;
		_Locale.SetLocaleSymbol(_ButtonConnectNew, "rqoon:connections.connectnew");
		_ButtonConnectNew.Location = new Point(238, 10);
		_ButtonConnectNew.Name = "_ButtonConnectNew";
		_ButtonConnectNew.Size = new Size(132, 26);
		_ButtonConnectNew.TabIndex = 2;
		_ButtonConnectNew.Text = "In New Window";
		_ButtonConnectNew.UseVisualStyleBackColor = true;
		_ButtonConnectNew.Click += _ButtonConnectNew_Click;
		//
		// _ButtonCancel
		//
		_ButtonCancel.Anchor =  AnchorStyles.Bottom | AnchorStyles.Right;
		_ButtonCancel.DialogResult = DialogResult.Cancel;
		_Locale.SetLocaleSymbol(_ButtonCancel, "rqoon:dialog.cancel");
		_ButtonCancel.Location = new Point(376, 10);
		_ButtonCancel.Name = "_ButtonCancel";
		_ButtonCancel.Size = new Size(82, 26);
		_ButtonCancel.TabIndex = 3;
		_ButtonCancel.Text = "Cancel";
		_ButtonCancel.UseVisualStyleBackColor = true;
		//
		// _ConnectionWindow
		//
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		CancelButton = _ButtonCancel;
		ClientSize = new Size(470, 521);
		Controls.Add(_Tree);
		Controls.Add(_PanelButtons);
		Controls.Add(_MenuMain);
		_Locale.SetLocaleSymbol(this, "rqoon:connections.title");
		MainMenuStrip = _MenuMain;
		MaximizeBox = false;
		MinimizeBox = false;
		MinimumSize = new Size(486, 300);
		Name = "_ConnectionWindow";
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Text = "Connections";
		Load += _ConnectionWindow_Load;
		_MenuMain.ResumeLayout(false);
		_MenuMain.PerformLayout();
		_PanelButtons.ResumeLayout(false);
		ResumeLayout(false);
		PerformLayout();
	}

	#endregion

	private Robbiblubber.Localization.Controls.LocaleProvider _Locale;
	private Robbiblubber.Spellbook.Controls.Themes.ThemeProvider _ThemeProvider;
	private Robbiblubber.Spellbook.Controls.WindowLayoutProvider _Layout;
	private System.Windows.Forms.ToolStripMenuItem _MenuFile;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileNew;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileNewFile;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileNewConnection;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileNewFolder;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileOpenFile;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileCloseFile;
	private System.Windows.Forms.ToolStripSeparator _MenuFileSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileSetSecret;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileRemoveSecret;
	private System.Windows.Forms.ToolStripSeparator _MenuFileSep2;
	private System.Windows.Forms.ToolStripMenuItem _MenuFileLock;
	private System.Windows.Forms.ToolStripMenuItem _MenuEdit;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditRename;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditDelete;
	private System.Windows.Forms.ToolStripSeparator _MenuEditSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuEditProperties;
	private System.Windows.Forms.ToolStripMenuItem _MenuConnect;
	private System.Windows.Forms.ToolStripMenuItem _MenuConnectConnect;
	private System.Windows.Forms.ToolStripMenuItem _MenuConnectNewWindow;
	private System.Windows.Forms.ToolStripSeparator _MenuConnectSep1;
	private System.Windows.Forms.ToolStripMenuItem _MenuConnectShell;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelp;
	private System.Windows.Forms.ToolStripMenuItem _MenuHelpShowHelp;
	private System.Windows.Forms.MenuStrip _MenuMain;
	private Robbiblubber.Data.Databases.Controls.ConnectionTreeView _Tree;
	private System.Windows.Forms.Panel _PanelButtons;
	private System.Windows.Forms.Button _ButtonProperties;
	private System.Windows.Forms.Button _ButtonConnect;
	private System.Windows.Forms.Button _ButtonConnectNew;
	private System.Windows.Forms.Button _ButtonCancel;
}
