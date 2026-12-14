namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This window manages the chats, the memory and the sources of a connection: chats are opened, renamed, deleted and
///          saved, memory entries and sources are added, edited and deleted.</summary>
/// <remarks><para>The check box of a chat shows if Joey remembers points from it. Checking it lets Joey pick points (see
///          <see cref="_Picker"/>), which the user reviews if <see cref="_ReviewPoints"/> is set; unchecking it forgets them.</para>
///          <para>The window changes the data directly; <see cref="_Changed"/> tells the caller to save it.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ChatManagerWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Data of the connection.</summary>
	private readonly _ConnectionData _Data;

	/// <summary>Tabs.</summary>
	private readonly TabControl _Tabs = new() { Dock = DockStyle.Fill };

	/// <summary>Tab "Chats".</summary>
	private readonly TabPage _PageChats = new() { Padding = new Padding(8), UseVisualStyleBackColor = true };

	/// <summary>Tab "Memory".</summary>
	private readonly TabPage _PageMemory = new() { Padding = new Padding(8), UseVisualStyleBackColor = true };

	/// <summary>Tab "Sources".</summary>
	private readonly TabPage _PageSources = new() { Padding = new Padding(8), UseVisualStyleBackColor = true };

	/// <summary>List of the chats.</summary>
	private readonly ListView _ListChats = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true, HideSelection = false,
												   LabelEdit = true, CheckBoxes = true };

	/// <summary>List of the memory entries.</summary>
	private readonly ListView _ListMemory = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true, HideSelection = false };

	/// <summary>Label above the memory.</summary>
	private readonly Label _LabelMemory = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 6) };

	/// <summary>List of the sources.</summary>
	private readonly ListView _ListSources = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true, HideSelection = false,
													 AllowDrop = true, ShowItemToolTips = true };

	/// <summary>Label above the sources.</summary>
	private readonly Label _LabelSources = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 6) };

	/// <summary>Check box "Joey may read the sources without asking".</summary>
	private readonly CheckBox _CheckSourcesAllowed = new() { AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(0, 6, 0, 0) };

	/// <summary>Button "Open".</summary>
	private readonly Button _ButtonOpen = _CreateButton();

	/// <summary>Button "Rename".</summary>
	private readonly Button _ButtonRename = _CreateButton();

	/// <summary>Button "Save as".</summary>
	private readonly Button _ButtonSave = _CreateButton();

	/// <summary>Button "Delete" of the chats.</summary>
	private readonly Button _ButtonDeleteChats = _CreateButton();

	/// <summary>Button "Add".</summary>
	private readonly Button _ButtonAdd = _CreateButton();

	/// <summary>Button "Edit".</summary>
	private readonly Button _ButtonEdit = _CreateButton();

	/// <summary>Button "Delete" of the memory.</summary>
	private readonly Button _ButtonDeleteMemory = _CreateButton();

	/// <summary>Button "Add Folder".</summary>
	private readonly Button _ButtonAddFolder = _CreateButton();

	/// <summary>Button "Add Files".</summary>
	private readonly Button _ButtonAddFiles = _CreateButton();

	/// <summary>Button "Edit" of the sources.</summary>
	private readonly Button _ButtonEditSource = _CreateButton();

	/// <summary>Button "Remove" of the sources.</summary>
	private readonly Button _ButtonRemoveSources = _CreateButton();

	/// <summary>Status, for example while Joey picks what to remember.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(0, 6, 0, 0) };

	/// <summary>Cancels picking what to remember when the window closes.</summary>
	private readonly CancellationTokenSource _Cancel = new();

	/// <summary>Determines if the lists are being filled; changes of the check boxes are then not the user's.</summary>
	private bool _Filling = false;

	/// <summary>Determines if Joey is picking what to remember.</summary>
	private bool _Busy = false;

	/// <summary>Button "Close".</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="data">Data of the connection.</param>
	/// <param name="connectionName">Name of the connection.</param>
	internal _ChatManagerWindow(_ConnectionData data, string connectionName): base()
	{
		_Data = data;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(700, 440);
		MinimumSize = new Size(480, 300);
		ShowIcon = false;
		ShowInTaskbar = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = "dbai:chats.title".LookUp("Chats, Memory and Sources of $NAME", ("NAME", connectionName));

		_PageChats.Text = "dbai:chats.chats".LookUp("Chats");
		_PageMemory.Text = "dbai:chats.memory".LookUp("Memory");
		_PageSources.Text = "dbai:sources.sources".LookUp("Sources");
		_ListChats.Columns.Add("dbai:chats.chat".LookUp("Chat"), 330);
		_ListChats.Columns.Add("dbai:chats.messages".LookUp("Messages"), 80, HorizontalAlignment.Right);
		_ListChats.Columns.Add("dbai:chats.remembered".LookUp("Remembered"), 90, HorizontalAlignment.Right);
		_ListChats.Columns.Add("dbai:chats.changed".LookUp("Last Change"), 140);
		_ListMemory.Columns.Add("dbai:chats.entry".LookUp("Joey Remembers"), 360);
		_ListMemory.Columns.Add("dbai:chats.source".LookUp("From Chat"), 160);
		_ListMemory.Columns.Add("dbai:chats.created".LookUp("Date"), 110);
		_LabelMemory.Text = "dbai:chats.memoryinfo".LookUp("Joey uses these points in every chat with this connection; they are sent to the model with every question.");
		_ListSources.Columns.Add("dbai:sources.source".LookUp("File or Folder"), 300);
		_ListSources.Columns.Add("dbai:sources.files".LookUp("Files"), 110);
		_ListSources.Columns.Add("dbai:sources.descriptioncolumn".LookUp("Description"), 210);
		_LabelSources.Text = "dbai:sources.info".LookUp("Joey can list, search and read these files when they help to answer, for example source code that uses the database. What he reads is sent to the model. This needs a model that supports tools.");
		_CheckSourcesAllowed.Text = "dbai:sources.allowed".LookUp("Joey may read the sources &without asking");
		_CheckSourcesAllowed.Checked = _Data._SourcesAllowed;

		_ButtonOpen.Text = "dbai:chats.open".LookUp("&Open");
		_ButtonRename.Text = "dbai:chats.rename".LookUp("&Rename");
		_ButtonSave.Text = "dbai:chats.save".LookUp("&Save as…");
		_ButtonDeleteChats.Text = "dbai:chats.delete".LookUp("&Delete");
		_ButtonAdd.Text = "dbai:chats.add".LookUp("&Add…");
		_ButtonEdit.Text = "dbai:chats.edit".LookUp("&Edit…");
		_ButtonDeleteMemory.Text = "dbai:chats.delete".LookUp("&Delete");
		_ButtonAddFolder.Text = "dbai:sources.addfolder".LookUp("Add &Folder…");
		_ButtonAddFiles.Text = "dbai:sources.addfiles".LookUp("Add F&iles…");
		_ButtonEditSource.Text = "dbai:chats.edit".LookUp("&Edit…");
		_ButtonRemoveSources.Text = "dbai:sources.remove".LookUp("&Remove");
		_ButtonClose.Text = "dbai:window.close".LookUp("Close");

		_PageChats.Controls.Add(_CreateLayout(_ListChats, null, _ButtonOpen, _ButtonRename, _ButtonSave, _ButtonDeleteChats));
		_PageMemory.Controls.Add(_CreateLayout(_ListMemory, _LabelMemory, _ButtonAdd, _ButtonEdit, _ButtonDeleteMemory));
		_PageSources.Controls.Add(_CreateLayout(_ListSources, _LabelSources, _ButtonAddFolder, _ButtonAddFiles, _ButtonEditSource, _ButtonRemoveSources));
		_PageSources.Controls.Add(_CheckSourcesAllowed);
		_Tabs.TabPages.AddRange([_PageChats, _PageMemory, _PageSources]);

		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Dock = DockStyle.Bottom,
										  Padding = new Padding(0, 8, 0, 0) };
		buttons.Controls.Add(_ButtonClose);
		Controls.Add(_Tabs);
		Controls.Add(_LabelStatus);
		Controls.Add(buttons);
		CancelButton = _ButtonClose;

		_ListChats.SelectedIndexChanged += (s, e) => _UpdateButtons();
		_ListMemory.SelectedIndexChanged += (s, e) => _UpdateButtons();
		_ListSources.SelectedIndexChanged += (s, e) => _UpdateButtons();
		_ListSources.ItemActivate += (s, e) => _ButtonEditSource.PerformClick();
		_ListSources.DragEnter += _ListSources_DragEnter;
		_ListSources.DragDrop += _ListSources_DragDrop;
		_CheckSourcesAllowed.CheckedChanged += _CheckSourcesAllowed_CheckedChanged;
		_ButtonAddFolder.Click += (s, e) => _AddFolder();
		_ButtonAddFiles.Click += (s, e) => _AddFiles();
		_ButtonEditSource.Click += (s, e) => _EditSource();
		_ButtonRemoveSources.Click += (s, e) => _RemoveSources();
		_ListChats.ItemActivate += (s, e) => _ButtonOpen.PerformClick();
		_ListMemory.ItemActivate += (s, e) => _ButtonEdit.PerformClick();
		_ListChats.AfterLabelEdit += _ListChats_AfterLabelEdit;
		_ListChats.ItemCheck += _ListChats_ItemCheck;
		_ButtonOpen.Click += _ButtonOpen_Click;
		_ButtonRename.Click += (s, e) => _SelectedItems(_ListChats).FirstOrDefault()?.BeginEdit();
		_ButtonSave.Click += _ButtonSave_Click;
		_ButtonDeleteChats.Click += _ButtonDeleteChats_Click;
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonEdit.Click += _ButtonEdit_Click;
		_ButtonDeleteMemory.Click += _ButtonDeleteMemory_Click;

		ListCommands.Attach(_ListChats, _ButtonOpen, _ButtonRename, _ButtonSave, _ButtonDeleteChats);
		ListCommands.Attach(_ListMemory, _ButtonAdd, _ButtonEdit, _ButtonDeleteMemory);
		ListCommands.Attach(_ListSources, _ButtonAddFolder, _ButtonAddFiles, _ButtonEditSource, _ButtonRemoveSources);

		_FillChats();
		_FillMemory();
		_FillSources();
		ThemeManager.Apply(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a button of the button column.</summary>
	/// <returns>Returns the button.</returns>
	private static Button _CreateButton()
	{
		return new() { Size = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };
	}


	/// <summary>Creates the layout of a tab: the list on the left, the buttons on the right.</summary>
	/// <param name="list">List.</param>
	/// <param name="label">Label above the list, NULL for none.</param>
	/// <param name="buttons">Buttons.</param>
	/// <returns>Returns the layout.</returns>
	private static Control _CreateLayout(ListView list, Label? label, params Button[] buttons)
	{
		TableLayoutPanel rval = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
		rval.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		rval.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

		Panel left = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
		left.Controls.Add(list);
		if(label is not null) { left.Controls.Add(label); }

		FlowLayoutPanel right = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
		right.Controls.AddRange(buttons);

		rval.Controls.Add(left, 0, 0);
		rval.Controls.Add(right, 1, 0);
		return rval;
	}


	/// <summary>Lets the user review the points Joey has picked to remember: they are shown one per line and can be changed or
	///          deleted.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="points">Points.</param>
	/// <param name="replace">Determines if the points replace those remembered from the chat so far.</param>
	/// <returns>Returns the points the user keeps, NULL if the user has cancelled.</returns>
	internal static List<string>? _Review(IWin32Window? owner, IEnumerable<string> points, bool replace)
	{
		string info = (replace ? "dbai:memory.replaceinfo".LookUp("These points replace what Joey has remembered from this chat so far. Change or delete lines; every line is one point. You can change them later under Chats > Manage Chats and Memory.")
							   : "dbai:memory.info".LookUp("Joey will remember these points in every chat with this connection. Change or delete lines; every line is one point. You can change them later under Chats > Manage Chats and Memory."));
		using _TextWindow window = new("dbai:memory.title".LookUp("Remember"), info,
									   string.Join("\n", points.Select(m => "- " + m)), true);
		if(window.ShowDialog(owner) != DialogResult.OK) { return null; }
		return _Prompts._ParseMemory(window._Value);
	}


	/// <summary>Gets the text that tells what Joey remembers from a chat after it has been remembered.</summary>
	/// <param name="before">Number of points before.</param>
	/// <param name="count">Number of points now.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetRememberedText(int before, int count)
	{
		if(before == 0)
		{
			return ((count == 1) ? "dbai:memory.added1".LookUp("Joey remembers 1 new point.")
								 : "dbai:memory.added".LookUp("Joey remembers $COUNT new points.", ("COUNT", count)));
		}
		if(count == 0) { return "dbai:memory.cleared".LookUp("Joey no longer remembers anything from this chat."); }
		return "dbai:memory.updated".LookUp("Joey has updated what he remembers from this chat: $COUNT points.", ("COUNT", count));
	}


	/// <summary>Gets the selected items of a list.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns the items.</returns>
	/// <remarks>Reads <see cref="ListViewItem.Selected"/> of the items instead of <see cref="ListView.SelectedItems"/>: before the
	///          list has a handle (window not shown yet, page not shown yet), WinForms does not keep the selection set on items in
	///          <see cref="ListView.SelectedItems"/>, which then stays empty.</remarks>
	private static List<ListViewItem> _SelectedItems(ListView list)
	{
		return list.Items.Cast<ListViewItem>().Where(m => m.Selected).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the buttons as the selections allow.</summary>
	private void _UpdateButtons()
	{
		int chats = (_Busy ? 0 : _SelectedItems(_ListChats).Count);
		_ButtonOpen.Enabled = _ButtonRename.Enabled = (chats == 1);
		_ButtonSave.Enabled = ((chats == 1) && (_SelectedChats.FirstOrDefault()?._Messages.Count > 0));
		_ButtonDeleteChats.Enabled = (chats > 0);

		int entries = (_Busy ? 0 : _SelectedItems(_ListMemory).Count);
		_ButtonAdd.Enabled = (!_Busy);
		_ButtonEdit.Enabled = (entries == 1);
		_ButtonDeleteMemory.Enabled = (entries > 0);

		int sources = _SelectedItems(_ListSources).Count;
		_ButtonEditSource.Enabled = (sources == 1);
		_ButtonRemoveSources.Enabled = (sources > 0);
	}


	/// <summary>Lets the user edit a source.</summary>
	/// <param name="source">Source; it is changed if the user confirms.</param>
	/// <returns>Returns TRUE if the user has confirmed, otherwise returns FALSE.</returns>
	private bool _EditSourceValues(_Source source)
	{
		if(_EditSourceForTest is Func<_Source, bool> edit) { return edit(source); }
		return _SourceWindow._Edit(this, source);
	}


	/// <summary>Asks a question.</summary>
	/// <param name="question">Question.</param>
	/// <returns>Returns TRUE if the user agrees, otherwise returns FALSE.</returns>
	private bool _Confirm(string question)
	{
		if(_ConfirmForTest is Func<string, bool> confirm) { return confirm(question); }
		return (ThemedMessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
	}


	/// <summary>Edits the text of a memory entry.</summary>
	/// <param name="text">Text so far.</param>
	/// <returns>Returns the text, NULL if the user has cancelled or the text is empty.</returns>
	private string? _EditText(string text)
	{
		if(_EditForTest is Func<string, string?> edit) { return edit(text); }

		using _TextWindow window = new("dbai:chats.entrytitle".LookUp("Memory Entry"),
									   "dbai:chats.entryinfo".LookUp("Write one fact Joey should remember for every chat with this connection."), text, true);
		if(window.ShowDialog(this) != DialogResult.OK) { return null; }

		string rval = window._Value.Trim();
		return ((rval.Length > 0) ? rval : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the chat the user wants to open, NULL if none.</summary>
	internal _Chat? _OpenChat
	{
		get; private set;
	}


	/// <summary>Gets if the data has been changed and has to be saved.</summary>
	internal bool _Changed
	{
		get; private set;
	}


	/// <summary>Gets the chats in the order of the list.</summary>
	internal IReadOnlyList<_Chat> _ListedChats
	{
		get { return _ListChats.Items.Cast<ListViewItem>().Select(m => (_Chat) m.Tag!).ToList(); }
	}


	/// <summary>Gets the chats that are checked as remembered, in the order of the list.</summary>
	internal IReadOnlyList<_Chat> _RememberedChats
	{
		get { return _ListChats.Items.Cast<ListViewItem>().Where(m => m.Checked).Select(m => (_Chat) m.Tag!).ToList(); }
	}


	/// <summary>Gets the selected chats.</summary>
	internal IReadOnlyList<_Chat> _SelectedChats
	{
		get { return _SelectedItems(_ListChats).Select(m => (_Chat) m.Tag!).ToList(); }
	}


	/// <summary>Gets the sources in the order of the list.</summary>
	internal IReadOnlyList<_Source> _ListedSources
	{
		get { return _ListSources.Items.Cast<ListViewItem>().Select(m => (_Source) m.Tag!).ToList(); }
	}


	/// <summary>Gets the selected sources.</summary>
	internal IReadOnlyList<_Source> _SelectedSources
	{
		get { return _SelectedItems(_ListSources).Select(m => (_Source) m.Tag!).ToList(); }
	}


	/// <summary>Gets or sets the function that edits a source instead of the user, NULL to show the window; for tests.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<_Source, bool>? _EditSourceForTest
	{
		get; set;
	}


	/// <summary>Gets or sets the function that picks a folder instead of the user, NULL to show the dialog; for tests.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<string?>? _PickFolderForTest
	{
		get; set;
	}


	/// <summary>Gets or sets the function that picks files instead of the user, NULL to show the dialog; for tests.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<string[]?>? _PickFilesForTest
	{
		get; set;
	}


	/// <summary>Gets the selected memory entries.</summary>
	internal IReadOnlyList<_MemoryEntry> _SelectedMemory
	{
		get { return _SelectedItems(_ListMemory).Select(m => (_MemoryEntry) m.Tag!).ToList(); }
	}


	/// <summary>Gets or sets if the user reviews the points Joey has picked before they are remembered.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _ReviewPoints
	{
		get; set;
	}


	/// <summary>Gets or sets the function that lets Joey pick what to remember from a chat, NULL if checking a chat does
	///          nothing. It returns NULL if there is no model.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<_Chat, CancellationToken, Task<List<string>?>>? _Picker
	{
		get; set;
	}


	/// <summary>Gets or sets the function that reviews picked points instead of the user, NULL to show them as
	///          <see cref="_ReviewPoints"/> says; for tests.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<List<string>, List<string>?>? _ReviewForTest
	{
		get; set;
	}


	/// <summary>Gets the status text; for tests.</summary>
	internal string _StatusText
	{
		get { return _LabelStatus.Text; }
	}


	/// <summary>Gets or sets the function that answers questions instead of the user, NULL to ask the user; for tests.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<string, bool>? _ConfirmForTest
	{
		get; set;
	}


	/// <summary>Gets or sets the function that edits a memory entry instead of the user, NULL to show the editor; for tests.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<string, string?>? _EditForTest
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the list of the chats, the most recently changed first; the current chat is bold.</summary>
	internal void _FillChats()
	{
		_ListChats.BeginUpdate();
		try
		{
			_Filling = true;
			_ListChats.Items.Clear();
			foreach(_Chat i in _Data._Chats.Where(m => (m._Messages.Count > 0) || (m == _Data._Current)).OrderByDescending(m => m._Changed))
			{
				int remembered = _Data._GetMemory(i).Count;
				ListViewItem item = new([i._DisplayTitle, i._Messages.Count.ToString(), ((remembered > 0) ? remembered.ToString() : string.Empty),
										 ((i._Changed == DateTime.MinValue) ? string.Empty : i._Changed.ToString("g"))]) { Tag = i, Checked = (remembered > 0) };
				if(i == _Data._Current) { item.Font = new Font(_ListChats.Font, FontStyle.Bold); }
				_ListChats.Items.Add(item);
			}
		}
		finally
		{
			_ListChats.EndUpdate();
			_Filling = false;
		}
		_UpdateButtons();
	}


	/// <summary>Fills the list of the memory entries.</summary>
	internal void _FillMemory()
	{
		_ListMemory.BeginUpdate();
		try
		{
			_ListMemory.Items.Clear();
			foreach(_MemoryEntry i in _Data._Memory)
			{
				_ListMemory.Items.Add(new ListViewItem([i._Text.Replace("\n", " "), _Data._GetSource(i), ((i._Created == DateTime.MinValue) ? string.Empty : i._Created.ToString("d"))]) { Tag = i });
			}
		}
		finally { _ListMemory.EndUpdate(); }
		_UpdateButtons();
	}


	/// <summary>Selects items of a list by their objects.</summary>
	/// <param name="chats">Determines if chats are selected, otherwise memory entries.</param>
	/// <param name="tags">Chats or memory entries.</param>
	internal void _SelectItems(bool chats, params object[] tags)
	{
		foreach(ListViewItem i in (chats ? _ListChats : _ListMemory).Items) { i.Selected = tags.Contains(i.Tag); }
		_UpdateButtons();
	}


	/// <summary>Selects sources in their list.</summary>
	/// <param name="sources">Sources.</param>
	internal void _SelectSourceItems(params _Source[] sources)
	{
		foreach(ListViewItem i in _ListSources.Items) { i.Selected = ((i.Tag is _Source source) && sources.Contains(source)); }
		_UpdateButtons();
	}


	/// <summary>Shows the tab of the sources.</summary>
	internal void _SelectSources()
	{
		_Tabs.SelectedTab = _PageSources;
	}


	/// <summary>Fills the list of the sources; files and folders that do not exist are marked.</summary>
	internal void _FillSources()
	{
		_ListSources.BeginUpdate();
		try
		{
			_ListSources.Items.Clear();
			foreach(_Source i in _Data._Sources)
			{
				bool exists = i._Exists;
				string files = (File.Exists(i._Path) ? "dbai:sources.file".LookUp("(file)")
													  : ((i._Filter.Trim().Length == 0) ? "dbai:sources.allfiles".LookUp("all") : string.Join("; ", i._Patterns)));
				string path = (exists ? i._Path : (i._Path + "  " + "dbai:sources.missing".LookUp("(not found)")));
				ListViewItem item = new([path, files, i._Description.Replace("\n", " ")]) { Tag = i, ToolTipText = i._Path };
				if(!exists) { item.ForeColor = SystemColors.GrayText; }
				_ListSources.Items.Add(item);
			}
		}
		finally { _ListSources.EndUpdate(); }
		_UpdateButtons();
	}


	/// <summary>Adds sources and selects them; paths that are sources already are left out.</summary>
	/// <param name="sources">Sources.</param>
	/// <returns>Returns the number of sources added.</returns>
	internal int _AddSources(IEnumerable<_Source> sources)
	{
		List<_Source> added = [];
		foreach(_Source i in sources)
		{
			string path = i._Path.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			if((path.Length == 0) || _Data._Sources.Any(m => string.Equals(m._Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), path, StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}
			i._Path = path;
			_Data._Sources.Add(i);
			added.Add(i);
		}
		if(added.Count == 0) { return 0; }

		_Changed = true;
		_FillSources();
		_SelectSourceItems([.. added]);
		return added.Count;
	}


	/// <summary>Lets the user choose a folder, its filter and its description, and adds it.</summary>
	/// <returns>Returns TRUE if a folder has been added, otherwise returns FALSE.</returns>
	internal bool _AddFolder()
	{
		string? folder;
		if(_PickFolderForTest is Func<string?> pick)
		{
			folder = pick();
		}
		else
		{
			using FolderBrowserDialog dialog = new() { UseDescriptionForTitle = true, Description = "dbai:sources.choosefolder".LookUp("Choose a folder") };
			folder = ((dialog.ShowDialog(this) == DialogResult.OK) ? dialog.SelectedPath : null);
		}
		if(string.IsNullOrWhiteSpace(folder)) { return false; }

		_Source source = new(folder);
		if(!_EditSourceValues(source)) { return false; }
		return (_AddSources([source]) > 0);
	}


	/// <summary>Lets the user choose files and adds them.</summary>
	/// <returns>Returns TRUE if files have been added, otherwise returns FALSE.</returns>
	internal bool _AddFiles()
	{
		string[]? files;
		if(_PickFilesForTest is Func<string[]?> pick)
		{
			files = pick();
		}
		else
		{
			using OpenFileDialog dialog = new() { Multiselect = true, CheckFileExists = true, Title = "dbai:sources.choosefiles".LookUp("Choose files") };
			files = ((dialog.ShowDialog(this) == DialogResult.OK) ? dialog.FileNames : null);
		}
		if((files is null) || (files.Length == 0)) { return false; }

		return (_AddSources(files.Select(m => new _Source(m))) > 0);
	}


	/// <summary>Edits the selected source.</summary>
	/// <returns>Returns TRUE if it has been changed, otherwise returns FALSE.</returns>
	internal bool _EditSource()
	{
		if(_SelectedSources.FirstOrDefault() is not _Source source) { return false; }

		_Source copy = new(source._Path, source._Filter, source._Description);
		if(!_EditSourceValues(copy)) { return false; }

		source._Path = copy._Path;
		source._Filter = copy._Filter;
		source._Description = copy._Description;
		_Changed = true;
		_FillSources();
		_SelectSourceItems(source);
		return true;
	}


	/// <summary>Removes the selected sources after a question.</summary>
	/// <returns>Returns TRUE if they have been removed, otherwise returns FALSE.</returns>
	/// <remarks>Only the entries are removed; the files stay as they are.</remarks>
	internal bool _RemoveSources()
	{
		IReadOnlyList<_Source> sources = _SelectedSources;
		if(sources.Count == 0) { return false; }

		string question = ((sources.Count == 1) ? "dbai:sources.removeone".LookUp("Remove \"$NAME\" from the sources? The files are not deleted.", ("NAME", sources[0]._Path))
												: "dbai:sources.removemany".LookUp("Remove $COUNT sources? The files are not deleted.", ("COUNT", sources.Count)));
		if(!_Confirm(question)) { return false; }

		foreach(_Source i in sources) { _Data._Sources.Remove(i); }
		_Changed = true;
		_FillSources();
		return true;
	}


	/// <summary>Renames a chat; an empty title gives it the title of its first question again.</summary>
	/// <param name="chat">Chat.</param>
	/// <param name="title">Title.</param>
	internal void _Rename(_Chat chat, string? title)
	{
		string value = (title ?? string.Empty).Trim();
		if(value == _Chat._DeriveTitle(chat._Messages)) { value = string.Empty; }
		if(value == chat._Title) return;

		chat._Title = value;
		_Changed = true;
	}


	/// <summary>Deletes the selected chats after a question.</summary>
	/// <returns>Returns TRUE if they have been deleted, otherwise returns FALSE.</returns>
	internal bool _DeleteChats()
	{
		IReadOnlyList<_Chat> chats = _SelectedChats;
		if(chats.Count == 0) { return false; }

		string question = ((chats.Count == 1) ? "dbai:chats.deleteone".LookUp("Delete the chat \"$NAME\"?", ("NAME", chats[0]._DisplayTitle))
											  : "dbai:chats.deletemany".LookUp("Delete $COUNT chats?", ("COUNT", chats.Count)));
		if(!_Confirm(question)) { return false; }

		foreach(_Chat i in chats) { _Data._Remove(i); }
		_Changed = true;
		_FillChats();
		return true;
	}


	/// <summary>Lets Joey pick what to remember from a chat; the user reviews the points, which replace those remembered from the
	///          chat so far.</summary>
	/// <param name="chat">Chat.</param>
	/// <returns>Returns TRUE if the memory has been changed, otherwise returns FALSE.</returns>
	internal async Task<bool> _RememberChatAsync(_Chat chat)
	{
		if(_Busy || (_Picker is null) || (chat._Messages.Count == 0)) { return false; }

		_Busy = true;
		_UpdateButtons();
		_LabelStatus.Text = "dbai:memory.picking".LookUp("Joey is picking what to remember…");
		List<string>? points;
		try
		{
			points = await _Picker(chat, _Cancel.Token);
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(!IsDisposed) { _LabelStatus.Text = "dbai:memory.failed".LookUp("Joey could not pick what to remember: $MESSAGE", ("MESSAGE", ex.Message)); }
			return false;
		}
		finally
		{
			_Busy = false;
			if(!IsDisposed) { _UpdateButtons(); }
		}
		if(IsDisposed || (points is null))
		{
			if(!IsDisposed) { _LabelStatus.Text = string.Empty; }
			return false;
		}
		if(points.Count == 0)
		{
			_LabelStatus.Text = "dbai:memory.nothing".LookUp("Joey has found nothing worth remembering here.");
			return false;
		}

		_LabelStatus.Text = string.Empty;
		int before = _Data._GetMemory(chat).Count;
		List<string>? accepted = ((_ReviewForTest is Func<List<string>, List<string>?> review) ? review(points)
																			   : (_ReviewPoints ? _Review(this, points, (before > 0)) : points));
		if(accepted is null) { return false; }
		int count = _Data._SetMemory(chat, accepted);
		if((before == 0) && (count == 0)) { return false; }

		_Changed = true;
		_LabelStatus.Text = _GetRememberedText(before, count);
		_FillChats();
		_FillMemory();
		return true;
	}


	/// <summary>Forgets the points taken from a chat after a question.</summary>
	/// <param name="chat">Chat.</param>
	/// <returns>Returns TRUE if they have been forgotten, otherwise returns FALSE.</returns>
	internal bool _ForgetChat(_Chat chat)
	{
		int count = _Data._GetMemory(chat).Count;
		if(count == 0) { return false; }

		string question = "dbai:chats.forgetchat".LookUp("Should Joey forget the $COUNT points from \"$NAME\"?", ("COUNT", count), ("NAME", chat._DisplayTitle));
		if(!_Confirm(question)) { return false; }

		_Data._Forget(chat);
		_Changed = true;
		_FillChats();
		_FillMemory();
		return true;
	}


	/// <summary>Adds a memory entry the user writes.</summary>
	/// <returns>Returns TRUE if it has been added, otherwise returns FALSE.</returns>
	internal bool _AddMemory()
	{
		if(_EditText(string.Empty) is not string text) { return false; }

		_MemoryEntry entry = new(text);
		_Data._Memory.Add(entry);
		_Changed = true;
		_FillMemory();
		_SelectItems(false, entry);
		return true;
	}


	/// <summary>Edits the selected memory entry.</summary>
	/// <returns>Returns TRUE if it has been changed, otherwise returns FALSE.</returns>
	internal bool _EditMemory()
	{
		if(_SelectedMemory.FirstOrDefault() is not _MemoryEntry entry) { return false; }
		if((_EditText(entry._Text) is not string text) || (text == entry._Text)) { return false; }

		entry._Text = text;
		_Changed = true;
		_FillMemory();
		_SelectItems(false, entry);
		return true;
	}


	/// <summary>Deletes the selected memory entries after a question.</summary>
	/// <returns>Returns TRUE if they have been deleted, otherwise returns FALSE.</returns>
	internal bool _DeleteMemory()
	{
		IReadOnlyList<_MemoryEntry> entries = _SelectedMemory;
		if(entries.Count == 0) { return false; }

		string question = ((entries.Count == 1) ? "dbai:chats.forgetone".LookUp("Should Joey forget this point?")
												: "dbai:chats.forgetmany".LookUp("Should Joey forget these $COUNT points?", ("COUNT", entries.Count)));
		if(!_Confirm(question)) { return false; }

		foreach(_MemoryEntry i in entries) { _Data._Memory.Remove(i); }
		_Changed = true;
		_FillMemory();
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the AfterLabelEdit event of the list of the chats: the chat is renamed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ListChats_AfterLabelEdit(object? sender, LabelEditEventArgs e)
	{
		if((e.Label is null) || (e.Item < 0) || (e.Item >= _ListChats.Items.Count) || (_ListChats.Items[e.Item].Tag is not _Chat chat)) return;

		_Rename(chat, e.Label);
		e.CancelEdit = true;
		_ListChats.Items[e.Item].Text = chat._DisplayTitle;
	}


	/// <summary>Handles the ItemCheck event of the list of the chats: checking a chat lets Joey pick what to remember from it,
	///          unchecking it forgets the points; the check box follows the memory.</summary>
	/// <remarks>The list view also raises the event for the items that are checked already when its handle is created; the
	///          memory is only changed if the requested state differs from it.</remarks>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ListChats_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_Filling || (e.Index < 0) || (e.Index >= _ListChats.Items.Count) || (_ListChats.Items[e.Index].Tag is not _Chat chat)) { return; }

		bool remembered = (_Data._GetMemory(chat).Count > 0);
		bool requested = (e.NewValue == CheckState.Checked);
		e.NewValue = (remembered ? CheckState.Checked : CheckState.Unchecked);
		if(_Busy || (requested == remembered)) { return; }

		BeginInvoke(new Action(async () =>
		{
			if(IsDisposed) { return; }
			if(remembered) { _ForgetChat(chat); }
			else { await _RememberChatAsync(chat); }
		}));
	}


	/// <summary>Handles the Click event of the button "Open": the window closes and the chat is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonOpen_Click(object? sender, EventArgs e)
	{
		if(_SelectedChats.FirstOrDefault() is not _Chat chat) return;

		_OpenChat = chat;
		DialogResult = DialogResult.OK;
	}


	/// <summary>Handles the Click event of the button "Save as": the chat is saved as a Markdown file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonSave_Click(object? sender, EventArgs e)
	{
		if(_SelectedChats.FirstOrDefault() is not _Chat chat) return;

		string text = _Prompts._GetConversationText(chat._Messages, 0);
		if(text.Length == 0) return;

		using SaveFileDialog dialog = new()
		{
			Title = "dbai:message.savetitle".LookUp("Save as Markdown"),
			Filter = "dbai:message.savefilter".LookUp("Markdown files (*.md)|*.md|All files (*.*)|*.*"),
			DefaultExt = "md",
			AddExtension = true,
			OverwritePrompt = true,
			FileName = _Prompts._GetFileName(chat._DisplayTitle)
		};
		if(dialog.ShowDialog(this) != DialogResult.OK) return;

		try
		{
			File.WriteAllText(dialog.FileName, _Prompts._ToFileText(text));
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			ThemedMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}


	/// <summary>Handles the Click event of the button "Delete" of the chats.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonDeleteChats_Click(object? sender, EventArgs e)
	{
		_DeleteChats();
	}


	/// <summary>Handles the Click event of the button "Add".</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		_AddMemory();
	}


	/// <summary>Handles the Click event of the button "Edit".</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonEdit_Click(object? sender, EventArgs e)
	{
		_EditMemory();
	}


	/// <summary>Handles the Click event of the button "Delete" of the memory.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonDeleteMemory_Click(object? sender, EventArgs e)
	{
		_DeleteMemory();
	}



	/// <summary>Handles the CheckedChanged event of the check box "without asking".</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _CheckSourcesAllowed_CheckedChanged(object? sender, EventArgs e)
	{
		if(_Data._SourcesAllowed == _CheckSourcesAllowed.Checked) return;

		_Data._SourcesAllowed = _CheckSourcesAllowed.Checked;
		_Changed = true;
	}


	/// <summary>Handles the DragEnter event of the list of the sources: files and folders can be dropped.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ListSources_DragEnter(object? sender, DragEventArgs e)
	{
		e.Effect = ((e.Data?.GetDataPresent(DataFormats.FileDrop) ?? false) ? DragDropEffects.Copy : DragDropEffects.None);
	}


	/// <summary>Handles the DragDrop event of the list of the sources: dropped files and folders are added with all files.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ListSources_DragDrop(object? sender, DragEventArgs e)
	{
		if(e.Data?.GetData(DataFormats.FileDrop) is string[] paths) { _AddSources(paths.Select(m => new _Source(m))); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_Cancel.Cancel();
		base.OnFormClosing(e);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Cancel.Dispose(); }
		base.Dispose(disposing);
	}
}
