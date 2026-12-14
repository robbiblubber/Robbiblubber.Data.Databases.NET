namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;

using Timer = System.Windows.Forms.Timer;



/// <summary>This class is the base class of the tabs of a SQL window that list statements of the connection, like the history and
///          the favorites: a filter, a list with a preview of the statements like a tool tip, and a context menu.</summary>
/// <typeparam name="T">Type of the entries.</typeparam>
/// <remarks><para>The tab reloads its entries when it is selected, when the filter changes and, after a short delay, when the
///          entries change while the tab is shown (<see cref="_OnSourceChanged"/>).</para>
///          <para>Double-click or Enter inserts the selected statements into the script tab selected last, with their delimiters
///          (<see cref="_InsertRequested"/>); Space shows the preview of the focused entry. While the list has the focus,
///          Edit &gt; Copy and Delete work on the selected statements.</para>
///          <para>Derived classes add the columns to <see cref="_ListView"/> and the items to <see cref="_Menu"/>, and provide the
///          entries.</para></remarks>
[SupportedOSPlatform("windows")]
internal abstract class _StatementListPage<T>: TabPage, IEditableBearing where T: class
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected constants                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Maximum length of texts in the list.</summary>
	protected const int _MAX_TEXT_LENGTH = 250;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Delay before the entries are reloaded after the filter has changed, in milliseconds.</summary>
	private const int _RELOAD_DELAY = 250;

	/// <summary>Time the mouse rests on an entry before its preview is shown, in milliseconds.</summary>
	private const int _HOVER_DELAY = 500;

	/// <summary>Delimiter of statements.</summary>
	private const string _DELIMITER = ";";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Filter text box.</summary>
	private readonly TextBox _Filter = new();

	/// <summary>Preview of an entry.</summary>
	private readonly _PreviewPopup _Popup = new();

	/// <summary>Timer that shows the preview when the mouse rests on an entry.</summary>
	private readonly Timer _HoverTimer = new() { Interval = _HOVER_DELAY };

	/// <summary>Index of the entry under the mouse, -1 if none.</summary>
	private int _HoverIndex = -1;

	/// <summary>Index of the entry shown in the preview, -1 if the preview is hidden.</summary>
	private int _PreviewIndex = -1;

	/// <summary>Determines if the preview has been opened with the keyboard; it then follows the focused entry.</summary>
	private bool _KeyboardPreview = false;

	/// <summary>List of the entries.</summary>
	private readonly _StatementList _List;

	/// <summary>Message shown instead of the list.</summary>
	private readonly Label _Message = new();

	/// <summary>Timer that reloads the entries after a short delay.</summary>
	private readonly Timer _ReloadTimer = new() { Interval = _RELOAD_DELAY };

	/// <summary>Entries shown.</summary>
	private List<T> _EntriesValue = new();

	/// <summary>Number of the last load; results of older loads are dropped.</summary>
	private int _LoadVersion = 0;

	/// <summary>Edit commands of the list.</summary>
	private readonly _ListCommands _Commands;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	protected _StatementListPage(): base()
	{
		_Commands = new _ListCommands(this);
		_List = new _StatementList(this);

		_Filter.Dock = DockStyle.Top;
		_Filter.BorderStyle = BorderStyle.FixedSingle;
		_Filter.TextChanged += _Filter_TextChanged;
		_Filter.KeyDown += _Filter_KeyDown;

		_List.Dock = DockStyle.Fill;
		_List.View = View.Details;
		_List.FullRowSelect = true;
		_List.HideSelection = false;
		_List.MultiSelect = true;
		_List.HeaderStyle = ColumnHeaderStyle.Nonclickable;
		_List.BorderStyle = BorderStyle.None;
		_List.ShowItemToolTips = false;
		_List.VirtualMode = true;
		_List.ContextMenuStrip = _Menu;
		_List.RetrieveVirtualItem += _List_RetrieveVirtualItem;
		_List.SelectedIndexChanged += _List_SelectionChanged;
		_List.VirtualItemsSelectionRangeChanged += _List_SelectionChanged;
		_List.ItemActivate += _List_ItemActivate;
		_List.MouseMove += _List_MouseMove;
		_List.MouseLeave += _List_HidePreview;
		_List.MouseDown += _List_HidePreview;
		_List.MouseWheel += _List_HidePreview;
		_List.KeyDown += _List_KeyDown;
		_List.VisibleChanged += _List_HidePreview;
		_List.Leave += _List_HidePreview;
		VisibleChanged += _List_HidePreview;
		_HoverTimer.Tick += _HoverTimer_Tick;

		_Message.Dock = DockStyle.Fill;
		_Message.TextAlign = ContentAlignment.MiddleCenter;
		_Message.Visible = false;

		_MenuInsert.Font = new Font(_MenuInsert.Font, FontStyle.Bold);
		_MenuInsert.Click += _MenuInsert_Click;
		_MenuPreview.Click += _MenuPreview_Click;
		_MenuCopy.Click += _MenuCopy_Click;
		_MenuDelete.Click += _MenuDelete_Click;
		_MenuRefresh.Click += _MenuRefresh_Click;
		_Menu.Opening += _Menu_Opening;
		_DarkImages._Set(_MenuInsert, "_MenuToolsCopyToEditor");
		_DarkImages._Set(_MenuPreview, "_MenuToolsPreview");
		_DarkImages._Set(_MenuCopy, "_MenuEditCopy");
		_DarkImages._Set(_MenuDelete, "_MenuEditDelete");
		_DarkImages._Set(_MenuRefresh, "_MenuViewRefresh");

		_ReloadTimer.Tick += _ReloadTimer_Tick;

		Controls.Add(_List);
		Controls.Add(_Message);
		Controls.Add(_Filter);
		Locale.LocaleChanged += _Locale_LocaleChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the user wants to insert statements into the editor; the argument is the text to insert.</summary>
	internal event EventHandler<string>? _InsertRequested;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the list view; derived classes add the columns.</summary>
	protected ListView _ListView
	{
		get { return _List; }
	}


	/// <summary>Gets the context menu of the list; derived classes add the items.</summary>
	protected ContextMenuStrip _Menu
	{
		get;
	} = new();


	/// <summary>Gets the "Copy to Editor" item of the context menu.</summary>
	protected ToolStripMenuItem _MenuInsert
	{
		get;
	} = new();


	/// <summary>Gets the "Preview" item of the context menu.</summary>
	protected ToolStripMenuItem _MenuPreview
	{
		get;
	} = new();


	/// <summary>Gets the "Copy" item of the context menu.</summary>
	protected ToolStripMenuItem _MenuCopy
	{
		get;
	} = new();


	/// <summary>Gets the "Delete" item of the context menu.</summary>
	protected ToolStripMenuItem _MenuDelete
	{
		get;
	} = new();


	/// <summary>Gets the "Refresh" item of the context menu.</summary>
	protected ToolStripMenuItem _MenuRefresh
	{
		get;
	} = new();


	/// <summary>Gets or sets the name of the connection, NULL if the window has no connection.</summary>
	protected string? _ConnectionName
	{
		get; set;
	}


	/// <summary>Gets the error of the last load, NULL if none.</summary>
	protected string? _LoadError
	{
		get; private set;
	}


	/// <summary>Gets if the filter is empty.</summary>
	protected bool _FilterEmpty
	{
		get { return string.IsNullOrWhiteSpace(_Filter.Text); }
	}


	/// <summary>Gets if entries can be loaded: a source of entries is set.</summary>
	protected abstract bool _HasSource
	{
		get;
	}


	/// <summary>Gets the prefix of the locale keys of the texts of the tab, for example <c>history</c>.</summary>
	protected abstract string _KeyPrefix
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the editor of the preview.</summary>
	internal SqlEditor _Preview
	{
		get { return _Popup._Editor; }
	}


	/// <summary>Gets if the preview is shown.</summary>
	internal bool _PreviewVisible
	{
		get { return _Popup.Visible; }
	}


	/// <summary>Gets the entries shown, in the order of the list.</summary>
	internal IReadOnlyList<T> _Entries
	{
		get { return _EntriesValue; }
	}


	/// <summary>Gets or sets the filter text.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _FilterText
	{
		get { return _Filter.Text; }
		set { _Filter.Text = value; }
	}


	/// <summary>Gets the selected entries, in the order of the list.</summary>
	internal IReadOnlyList<T> _SelectedEntries
	{
		get { return _List.SelectedIndices.Cast<int>().Where(m => m < _EntriesValue.Count).Order().Select(m => _EntriesValue[m]).ToList(); }
	}


	/// <summary>Gets if entries are selected.</summary>
	internal bool _HasSelection
	{
		get { return (_List.SelectedIndices.Count > 0); }
	}


	/// <summary>Gets the message shown instead of the list, an empty string if the list is shown.</summary>
	internal string _MessageText
	{
		get { return _Message.Text; }
	}


	/// <summary>Gets an awaiter that continues on the thread of the window (or of the tab, if it is not part of a window).</summary>
	/// <remarks>Continuations after background work do not rely on the synchronization context of the caller.</remarks>
	protected _ControlThreadAwaiter _ControlThread
	{
		get { return new _ControlThreadAwaiter((Control?) FindForm() ?? this); }
	}


	/// <summary>Gets if the tab is the selected tab of its tab control.</summary>
	protected bool _IsShown
	{
		get { return ((Parent is TabControl tabs) && (tabs.SelectedTab == this)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Loads the entries; called on a thread pool thread.</summary>
	/// <param name="filter">Filter text, trimmed; an empty string for all entries.</param>
	/// <returns>Returns the entries in the order of the list.</returns>
	protected abstract Task<List<T>> _LoadAsync(string filter);


	/// <summary>Deletes entries; called on a thread pool thread.</summary>
	/// <param name="entries">Entries.</param>
	/// <returns>Returns a task that completes when the entries have been deleted.</returns>
	protected abstract Task _DeleteAsync(IReadOnlyList<T> entries);


	/// <summary>Gets the identifier of an entry; the selection is kept by it when the entries are reloaded.</summary>
	/// <param name="entry">Entry.</param>
	/// <returns>Returns the identifier.</returns>
	protected abstract long _GetId(T entry);


	/// <summary>Gets the statement text of an entry.</summary>
	/// <param name="entry">Entry.</param>
	/// <returns>Returns the text.</returns>
	protected abstract string _GetText(T entry);


	/// <summary>Gets the error message of an entry shown in the preview.</summary>
	/// <param name="entry">Entry.</param>
	/// <returns>Returns the error message, NULL if none.</returns>
	protected virtual string? _GetError(T entry)
	{
		return null;
	}


	/// <summary>Creates the item of the list for an entry.</summary>
	/// <param name="entry">Entry, NULL for an empty item.</param>
	/// <returns>Returns the item, with a text for each column.</returns>
	protected abstract ListViewItem _CreateItem(T? entry);


	/// <summary>Gets the message shown instead of the list.</summary>
	/// <returns>Returns the message, NULL to show the list.</returns>
	/// <remarks><see cref="_ConnectionName"/>, <see cref="_HasSource"/>, <see cref="_LoadError"/>, <see cref="_Entries"/> and
	///          <see cref="_FilterEmpty"/> describe the state.</remarks>
	protected abstract string? _GetMessage();


	/// <summary>Orders entries for a script.</summary>
	/// <param name="entries">Entries.</param>
	/// <returns>Returns the entries in the order they are inserted. The default keeps the order.</returns>
	protected virtual IEnumerable<T> _OrderForScript(IEnumerable<T> entries)
	{
		return entries;
	}


	/// <summary>Called when the context menu opens, after the common items have been enabled.</summary>
	protected virtual void _OnMenuOpening()
	{}


	/// <summary>Removes the entries shown and reloads the tab if it is shown, for example when the source of the entries has
	///          changed.</summary>
	protected void _Reset()
	{
		_EntriesValue = new();
		_List.VirtualListSize = 0;
		_LoadError = null;
		_UpdateMessage();
		if(_IsShown) { _ReloadAsync().Forget("statement list: loading"); }
	}


	/// <summary>Reloads the entries after a short delay if the tab is shown; call it when the entries have changed.</summary>
	/// <param name="source">Source that has changed; the tab is not reloaded if it is no longer the source of the tab.</param>
	/// <remarks>The method may be called on any thread.</remarks>
	protected void _OnSourceChanged(Func<bool> source)
	{
		if(IsDisposed || Disposing || (!IsHandleCreated)) return;

		try
		{
			BeginInvoke(() =>
			{
				if((!IsDisposed) && source() && _IsShown) { _ReloadTimer.Stop(); _ReloadTimer.Start(); }
			});
		}
		catch(InvalidOperationException) {}
	}


	/// <summary>Selects the entry with an identifier, if it is listed, and makes it visible.</summary>
	/// <param name="id">Identifier.</param>
	/// <returns>Returns TRUE if the entry has been selected, otherwise returns FALSE.</returns>
	protected bool _SelectId(long id)
	{
		int index = _EntriesValue.FindIndex(m => _GetId(m) == id);
		if(index < 0) { return false; }

		_Select(index);
		_List.FocusedItem = _List.Items[index];
		_List.EnsureVisible(index);
		return true;
	}


	/// <summary>Gets a text on one line, shortened.</summary>
	/// <param name="text">Text.</param>
	/// <param name="max">Maximum length.</param>
	/// <returns>Returns the text.</returns>
	protected static string _GetLine(string text, int max = _MAX_TEXT_LENGTH)
	{
		string rval = string.Join(' ', text.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
		return ((rval.Length > max) ? (rval[..max] + "…") : rval);
	}


	/// <summary>Looks up a text of the tab.</summary>
	/// <param name="key">Key, without the prefix.</param>
	/// <param name="text">Default text.</param>
	/// <param name="variables">Variables.</param>
	/// <returns>Returns the text.</returns>
	protected string _LookUp(string key, string text, params (string Name, object? Value)[] variables)
	{
		return $"rqoon:{_KeyPrefix}.{key}".LookUp(text, variables);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Reloads the entries; the selection is kept.</summary>
	/// <returns>Returns a task that completes when the entries have been loaded.</returns>
	internal async Task _ReloadAsync()
	{
		_ReloadTimer.Stop();

		int version = ++_LoadVersion;
		string filter = _Filter.Text.Trim();
		List<T> entries = new();
		string? error = null;

		if(_HasSource)
		{
			try
			{
				entries = await Task.Run(() => _LoadAsync(filter)).ConfigureAwait(false);
			}
			catch(Exception ex) { error = ex.Message; }
			await _ControlThread;
		}
		if(IsDisposed || (version != _LoadVersion)) return;

		HashSet<long> selected = _SelectedEntries.Select(_GetId).ToHashSet();
		_EntriesValue = entries;
		try
		{
			_List.BeginUpdate();
			try
			{
				_List.SelectedIndices.Clear();
				_List.VirtualListSize = entries.Count;
				for(int i = 0; i < entries.Count; i++)
				{
					if(selected.Contains(_GetId(entries[i]))) { _List.SelectedIndices.Add(i); }
				}
			}
			finally { _List.EndUpdate(); }
			_List.Invalidate();
		}
		catch(Exception ex) { error ??= $"{ex.GetType().Name}: {ex.Message}"; }

		_LoadError = error;
		_UpdateMessage();
	}


	/// <summary>Selects entries; for tests.</summary>
	/// <param name="indexes">Indexes of the entries in the list.</param>
	internal void _Select(params int[] indexes)
	{
		_List.SelectedIndices.Clear();
		foreach(int i in indexes) { _List.SelectedIndices.Add(i); }
	}


	/// <summary>Gets the text that inserts entries into a script: the statements, each with its delimiter on a line of its own.</summary>
	/// <param name="entries">Entries.</param>
	/// <returns>Returns the text.</returns>
	/// <remarks>Client commands get no delimiter.</remarks>
	internal string _GetScript(IEnumerable<T> entries)
	{
		string? prefix = _Preview.Language?.ClientCommandPrefix;
		StringBuilder rval = new();

		foreach(T i in _OrderForScript(entries))
		{
			string text = _GetText(i).Trim().ReplaceLineEndings("\n");
			bool command = ((!string.IsNullOrEmpty(prefix)) && text.StartsWith(prefix, StringComparison.Ordinal));

			rval.Append(text);
			if((!command) && (!text.EndsWith(_DELIMITER, StringComparison.Ordinal))) { rval.Append(_DELIMITER); }
			rval.Append('\n');
		}
		return rval.ToString();
	}


	/// <summary>Raises <see cref="_InsertRequested"/> for the selected entries.</summary>
	internal void _InsertSelected()
	{
		IReadOnlyList<T> entries = _SelectedEntries;
		if(entries.Count == 0) return;

		_InsertRequested?.Invoke(this, _GetScript(entries));
	}


	/// <summary>Copies the selected entries to the clipboard.</summary>
	internal void _CopySelected()
	{
		IReadOnlyList<T> entries = _SelectedEntries;
		if(entries.Count == 0) return;

		Clipboard.SetText(_GetScript(entries).ReplaceLineEndings());
	}


	/// <summary>Deletes the selected entries.</summary>
	/// <returns>Returns a task that completes when the entries have been deleted and the list has been reloaded.</returns>
	internal async Task _DeleteSelectedAsync()
	{
		IReadOnlyList<T> entries = _SelectedEntries;
		if((!_HasSource) || (entries.Count == 0)) return;

		int index = _List.SelectedIndices.Cast<int>().Min();
		try
		{
			await Task.Run(() => _DeleteAsync(entries)).ConfigureAwait(false);
			await _ControlThread;
		}
		catch(Exception ex)
		{
			await _ControlThread;
			_Program._ShowError(FindForm(), _LookUp("deletefailed", "The entries could not be deleted: $MESSAGE", ("MESSAGE", ex.Message)));
		}
		if(IsDisposed) return;

		await _ReloadAsync();
		if(IsDisposed || (_EntriesValue.Count == 0)) return;

		_Select(Math.Min(index, _EntriesValue.Count - 1));
		_List.FocusedItem = _List.Items[Math.Min(index, _EntriesValue.Count - 1)];
	}


	/// <summary>Gives the focus to the list, or to the filter if the list is empty.</summary>
	internal void _FocusList()
	{
		if(_EntriesValue.Count == 0)
		{
			_Filter.Focus();
			return;
		}

		if(_List.SelectedIndices.Count == 0) { _Select(0); }
		if(_List.FocusedItem is null) { _List.FocusedItem = _List.Items[_List.SelectedIndices[0]]; }
		_List.Focus();
	}


	/// <summary>Shows the preview of an entry below its row, like a tool tip.</summary>
	/// <param name="index">Index of the entry in the list.</param>
	internal void _ShowPreview(int index)
	{
		_HoverTimer.Stop();
		if((index < 0) || (index >= _EntriesValue.Count) || (!_List.Visible) || (!_List.IsHandleCreated))
		{
			_HidePreview();
			return;
		}

		T entry = _EntriesValue[index];
		Rectangle row = _List.GetItemRect(index);
		int left = (_List.Columns.Count > 1) ? _List.Columns[0].Width : 0;
		Point location = _List.PointToScreen(new Point(Math.Max(0, row.Left + left), row.Bottom + LogicalToDeviceUnits(2)));

		_PreviewIndex = index;
		_Popup._ShowAt(FindForm(), location, _GetText(entry), _GetError(entry));
	}


	/// <summary>Hides the preview.</summary>
	internal void _HidePreview()
	{
		_KeyboardPreview = false;
		_HoverTimer.Stop();
		_PreviewIndex = -1;
		if(_Popup.Visible) { _Popup.Hide(); }
	}


	/// <summary>Shows or hides the preview of the focused entry (Space in the list); while it is shown, it follows the focused
	///          entry when the cursor keys move it.</summary>
	internal void _TogglePreview()
	{
		if(_Popup.Visible)
		{
			_HidePreview();
			return;
		}

		int index = ((_List.FocusedItem?.Index) ?? ((_List.SelectedIndices.Count > 0) ? _List.SelectedIndices[0] : -1));
		_ShowPreview(index);
		_KeyboardPreview = _Popup.Visible;
	}


	/// <summary>Updates the localized texts; derived classes set the title and the column headers.</summary>
	internal virtual void _UpdateTexts()
	{
		_Filter.PlaceholderText = _LookUp("filter", "Filter");
		_MenuInsert.Text = _LookUp("insert", "Copy to &Editor");
		_MenuPreview.Text = _LookUp("preview", "&Preview");
		_MenuCopy.Text = _LookUp("copy", "&Copy");
		_MenuDelete.Text = _LookUp("delete", "&Delete");
		_MenuRefresh.Text = _LookUp("refresh", "&Refresh");
		_UpdateMessage();
		_List.Invalidate();
	}


	/// <summary>Shows the list, or a message instead of it.</summary>
	internal void _UpdateMessage()
	{
		string? text = _GetMessage();

		_Message.Text = (text ?? string.Empty);
		_Message.Visible = (text is not null);
		_List.Visible = (text is null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IEditableBearing                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	/// <remarks>The edit commands work on the selected statements while the list has the focus; otherwise the focused control
	///          handles them.</remarks>
	IEditable? IEditableBearing.Editable
	{
		get { return (_List.Focused ? _Commands : null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	/// <remarks>In the list, Ctrl+C copies the selected entries and Delete deletes them, before the commands of the Edit menu get
	///          the keys.</remarks>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		switch(keyData)
		{
			case Keys.Control | Keys.C:
			case Keys.Control | Keys.Insert:
				if(!_List.Focused) break;
				_CopySelected();
				return true;
			case Keys.Delete:
				if(!_List.Focused) break;
				_DeleteSelectedAsync().Forget();
				return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			Locale.LocaleChanged -= _Locale_LocaleChanged;
			_ReloadTimer.Dispose();
			_HoverTimer.Dispose();
			_Popup.Dispose();
			_Menu.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Filter changed: the entries are reloaded after a short delay.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Filter_TextChanged(object? sender, EventArgs e)
	{
		_ReloadTimer.Stop();
		_ReloadTimer.Start();
	}


	/// <summary>Key pressed in the filter: Down and Enter move to the list, Escape clears the filter.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Filter_KeyDown(object? sender, KeyEventArgs e)
	{
		switch(e.KeyData)
		{
			case Keys.Down:
			case Keys.Enter:
				e.Handled = e.SuppressKeyPress = true;
				if(_ReloadTimer.Enabled) { await _ReloadAsync(); }
				_FocusList();
				break;
			case Keys.Escape:
				if(_Filter.TextLength == 0) return;
				e.Handled = e.SuppressKeyPress = true;
				_Filter.Clear();
				break;
		}
	}


	/// <summary>Reload timer elapsed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ReloadTimer_Tick(object? sender, EventArgs e)
	{
		await _ReloadAsync();
	}


	/// <summary>Item of the virtual list requested.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_RetrieveVirtualItem(object? sender, RetrieveVirtualItemEventArgs e)
	{
		e.Item = _CreateItem((e.ItemIndex < _EntriesValue.Count) ? _EntriesValue[e.ItemIndex] : null);
	}


	/// <summary>Selection of the list changed: the state of the edit commands changes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_SelectionChanged(object? sender, EventArgs e)
	{
		_Commands._OnEditStateChanged();
	}


	/// <summary>Mouse moved over the list: the preview of the entry under the mouse is shown after a short rest.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_MouseMove(object? sender, MouseEventArgs e)
	{
		ListViewHitTestInfo hit = _List.HitTest(e.Location);
		int index = (hit.Item?.Index ?? -1);
		if(index == _HoverIndex) return;

		_HoverIndex = index;
		if(_PreviewIndex != index) { _HidePreview(); }
		if(index >= 0) { _HoverTimer.Start(); }
	}


	/// <summary>Hover timer elapsed: the preview of the entry under the mouse is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _HoverTimer_Tick(object? sender, EventArgs e)
	{
		_HoverTimer.Stop();
		if((_HoverIndex < 0) || (!_List.ClientRectangle.Contains(_List.PointToClient(Cursor.Position))) || (Form.ActiveForm != FindForm())) return;

		_ShowPreview(_HoverIndex);
	}


	/// <summary>Mouse left or clicked the list, the wheel or a key was used, or the list was hidden: the preview is hidden.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_HidePreview(object? sender, EventArgs e)
	{
		if(e is not MouseEventArgs) { _HoverIndex = -1; }
		_HidePreview();
	}


	/// <summary>Key pressed in the list: Space shows or hides the preview of the focused entry; while a preview opened with the
	///          keyboard is shown, the cursor keys move it to the newly focused entry; other keys hide the preview.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_KeyDown(object? sender, KeyEventArgs e)
	{
		if(e.KeyData == Keys.Space)
		{
			e.Handled = e.SuppressKeyPress = true;
			_TogglePreview();
			return;
		}

		if(_KeyboardPreview && (e.KeyCode is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End) && (!e.Alt))
		{
			BeginInvoke(() =>
			{
				if(IsDisposed || (!_KeyboardPreview) || (_List.FocusedItem is not ListViewItem item)) return;

				_ShowPreview(item.Index);
				_KeyboardPreview = true;
			});
			return;
		}

		_HoverIndex = -1;
		_HidePreview();
	}


	/// <summary>Entry activated by double-click or Enter: the selected entries are inserted into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_ItemActivate(object? sender, EventArgs e)
	{
		_InsertSelected();
	}


	/// <summary>Context menu opening: the items are enabled for the selection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_Opening(object? sender, CancelEventArgs e)
	{
		bool selected = _HasSelection;

		_MenuInsert.Enabled = _MenuPreview.Enabled = _MenuCopy.Enabled = selected;
		_MenuDelete.Enabled = (selected && _HasSource);
		_MenuRefresh.Enabled = _HasSource;
		_OnMenuOpening();
	}


	/// <summary>Context menu: Copy to Editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuInsert_Click(object? sender, EventArgs e)
	{
		_InsertSelected();
	}


	/// <summary>Context menu: Preview, for the focused entry.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuPreview_Click(object? sender, EventArgs e)
	{
		_HidePreview();
		_TogglePreview();
	}


	/// <summary>Context menu: Copy.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuCopy_Click(object? sender, EventArgs e)
	{
		_CopySelected();
	}


	/// <summary>Context menu: Delete.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuDelete_Click(object? sender, EventArgs e)
	{
		await _DeleteSelectedAsync();
	}


	/// <summary>Context menu: Refresh.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuRefresh_Click(object? sender, EventArgs e)
	{
		await _ReloadAsync();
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _ListCommands                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements the edit commands of the list: Copy copies the selected statements, Delete deletes them.</summary>
	private sealed class _ListCommands: IEditable
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Tab.</summary>
		private readonly _StatementListPage<T> _Page;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="page">Tab.</param>
		internal _ListCommands(_StatementListPage<T> page)
		{
			_Page = page;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal methods                                                                                             //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Raises the <see cref="EditStateChanged"/> event.</summary>
		internal void _OnEditStateChanged()
		{
			EditStateChanged?.Invoke(this, EventArgs.Empty);
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IEditable                                                                                        //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <inheritdoc/>
		public event EventHandler? EditStateChanged;


		/// <inheritdoc/>
		public bool CanExecute(EditCommand command)
		{
			bool selected = _Page._HasSelection;

			return command switch
			{
				EditCommand.COPY => selected,
				EditCommand.DELETE => (selected && _Page._HasSource),
				_ => false
			};
		}


		/// <inheritdoc/>
		public void Execute(EditCommand command)
		{
			switch(command)
			{
				case EditCommand.COPY:
					_Page._CopySelected();
					break;
				case EditCommand.DELETE:
					_Page._DeleteSelectedAsync().Forget();
					break;
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _StatementList                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements the list of the entries, a list view in virtual mode.</summary>
	/// <remarks>The list localizes itself through the tab: the locale provider of the window must not enumerate its items, which a
	///          list view in virtual mode does not allow.</remarks>
	private sealed class _StatementList: ListView, ILocalizable
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Tab.</summary>
		private readonly _StatementListPage<T> _Page;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="page">Tab.</param>
		internal _StatementList(_StatementListPage<T> page): base()
		{
			_Page = page;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] ILocalizable                                                                                     //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <inheritdoc/>
		/// <remarks>The tab sets the texts of the columns.</remarks>
		public void Localize()
		{
			_Page._UpdateTexts();
		}
	}
}
