namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.History;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class recalls favorites and statements of the history in the SQL editors of a window (Ctrl+Alt+Space).</summary>
/// <remarks><para>The list shows the favorites first, then the statements of the history, that match the current statement up to
///          the cursor (<see cref="SqlRecall.Find"/>); it is filtered while the user types. A preview of the selected entry is
///          shown next to the list.</para>
///          <para>Tab or Enter replaces the current statement with the selected entry; at a position without a statement the
///          entry is inserted. A statement delimiter is added if none follows. The change is undone in one step. Escape closes
///          the list, as do moving the cursor out of the statement, selecting text, scrolling the statement out of view and leaving
///          the editor; while the editor is scrolled otherwise, the list follows the statement.</para>
///          <para>The favorites and the latest <see cref="_HISTORY_COUNT"/> statements of the history are kept in memory; they
///          are loaded again when they have changed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _Recall: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Number of statements of the history kept in memory.</summary>
	private const int _HISTORY_COUNT = 2000;

	/// <summary>Number of times the sources are loaded at most, if they change while they are loaded.</summary>
	private const int _LOAD_ATTEMPTS = 5;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Window.</summary>
	private readonly Form _Window;

	/// <summary>List.</summary>
	private readonly _RecallPopup _Popup = new();

	/// <summary>Preview of the selected entry.</summary>
	private readonly _PreviewPopup _Preview = new();

	/// <summary>History, NULL if none is kept.</summary>
	private SqlHistory? _History = null;

	/// <summary>Favorites, NULL if none are available.</summary>
	private SqlFavorites? _Favorites = null;

	/// <summary>Favorites kept in memory, NULL if they have to be loaded.</summary>
	private IReadOnlyList<SqlFavorite>? _CachedFavorites = null;

	/// <summary>Statements of the history kept in memory, NULL if they have to be loaded.</summary>
	private IReadOnlyList<SqlHistoryEntry>? _CachedHistory = null;

	/// <summary>Version of the sources; loading discards its result if the sources have changed meanwhile.</summary>
	private int _Version = 0;

	/// <summary>Editor the list is shown for, NULL if the list is closed.</summary>
	private SqlEditor? _Editor = null;

	/// <summary>Start of the statement the list is shown for, or the position where it has been opened.</summary>
	private int _Anchor = 0;

	/// <summary>Pattern the entries have been found for, NULL if none have been found.</summary>
	private string? _Pattern = null;

	/// <summary>Determines if an entry is being inserted; changes of the editor are ignored meanwhile.</summary>
	private bool _Applying = false;

	/// <summary>Length of the text of the editor when it was last changed.</summary>
	/// <remarks>The editor reports the new cursor position of a typed character before the change of its text, when the statements
	///          of its document are not yet updated; such a cursor change is ignored, the change of the text follows.</remarks>
	private int _TextLength = 0;

	/// <summary>Why the list was closed or not opened last, NULL if it has not been closed yet.</summary>
	private string? _CloseReasonValue = null;

	/// <summary>Determines if the instance has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="window">Window.</param>
	internal _Recall(Form window)
	{
		_Window = window;
		_Window.Deactivate += _Window_Changed;
		_Window.Move += _Window_Changed;
		_Window.Resize += _Window_Changed;

		_Popup._SelectionChanged += _Popup_SelectionChanged;
		_Popup._EntryActivated += _Popup_EntryActivated;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets if the list is shown.</summary>
	internal bool _IsOpen
	{
		get { return (_Editor is not null); }
	}


	/// <summary>Gets if there are favorites or a history to recall from.</summary>
	internal bool _HasSources
	{
		get { return ((_History is not null) || (_Favorites is not null)); }
	}


	/// <summary>Gets the entries of the list.</summary>
	internal IReadOnlyList<SqlRecallEntry> _Entries
	{
		get { return _Popup._Entries; }
	}


	/// <summary>Gets or sets the index of the selected entry, -1 if none.</summary>
	internal int _SelectedIndex
	{
		get { return _Popup._SelectedIndex; }
		set { _Popup._SelectedIndex = value; }
	}


	/// <summary>Gets or sets if the focus of the editor and the activation of the window are ignored; for tests, where the window
	///          is not the foreground window.</summary>
	internal bool _IgnoreFocusForTest
	{
		get; set;
	}


	/// <summary>Gets why the list was closed or not opened last, NULL if it has not been closed yet; for tests.</summary>
	internal string? _CloseReason
	{
		get { return _CloseReasonValue; }
	}


	/// <summary>Gets the pattern the entries have been found for, NULL if the list is closed.</summary>
	internal string? _CurrentPattern
	{
		get { return (_IsOpen ? _Pattern : null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the history and the favorites to recall from.</summary>
	/// <param name="history">History, NULL if none is kept.</param>
	/// <param name="favorites">Favorites, NULL if none are available.</param>
	internal void _SetSources(SqlHistory? history, SqlFavorites? favorites)
	{
		if(history != _History)
		{
			if(_History is not null) { _History.Changed -= _History_Changed; }
			_History = history;
			if(history is not null) { history.Changed += _History_Changed; }
			_CachedHistory = null;
			_Version++;
		}
		if(favorites != _Favorites)
		{
			if(_Favorites is not null) { _Favorites.Changed -= _Favorites_Changed; }
			_Favorites = favorites;
			if(favorites is not null) { favorites.Changed += _Favorites_Changed; }
			_CachedFavorites = null;
			_Version++;
		}
		if((!_HasSources) && _IsOpen) { _Close("no sources"); }
	}


	/// <summary>Opens the list for the cursor position of an editor.</summary>
	/// <param name="editor">Editor.</param>
	/// <returns>Returns a task that completes when the list has been shown; it is not shown if the editor has lost the focus while the
	///          entries were loaded; it is shown for the cursor position after loading.</returns>
	internal async Task _OpenAsync(SqlEditor editor)
	{
		_Close("reopened");
		if(editor.ReadOnly || (editor.Language is null) || (!_HasSources))
		{
			_CloseReasonValue = $"not opened: read only {editor.ReadOnly}, language {editor.Language is not null}, sources {_HasSources}";
			return;
		}

		bool focused = editor.Focused;
		await _LoadAsync();
		await new _ControlThreadAwaiter(_Window);
		if(_Disposed || editor.IsDisposed || (focused && (!editor.Focused) && (!_IgnoreFocusForTest)) || _IsOpen)
		{
			_CloseReasonValue = $"not opened after loading: disposed {_Disposed}/{editor.IsDisposed}, focus {focused}/{editor.Focused}, open {_IsOpen}";
			return;
		}

		int caret = editor.SelectionStart;
		SqlStatement? s = editor.GetCurrentStatement();
		_Anchor = (_IsInside(s, caret) ? s!.Start : caret);
		_Editor = editor;
		_Pattern = null;

		editor._CompletionProvider.CloseCompletion();
		editor._CompletionProvider.Starting += _Completion_Starting;
		_TextLength = editor.TextLength;
		editor.TextChanged += _Editor_TextChanged;
		editor.SelectionChanged += _Editor_SelectionChanged;
		editor.LostFocus += _Editor_Closing;
		editor.VScroll += _Editor_Scrolled;
		editor.HScroll += _Editor_Scrolled;
		editor.Disposed += _Editor_Closing;

		_Update();
	}


	/// <summary>Closes the list.</summary>
	/// <param name="reason">Why the list is closed, for tests.</param>
	internal void _Close(string reason = "closed")
	{
		if(_IsOpen) { _CloseReasonValue = reason; }
		if(_Editor is SqlEditor editor)
		{
			_Editor = null;
			editor._CompletionProvider.Starting -= _Completion_Starting;
			editor.TextChanged -= _Editor_TextChanged;
			editor.SelectionChanged -= _Editor_SelectionChanged;
			editor.LostFocus -= _Editor_Closing;
			editor.VScroll -= _Editor_Scrolled;
			editor.HScroll -= _Editor_Scrolled;
			editor.Disposed -= _Editor_Closing;
		}
		_Pattern = null;
		if(_Popup.Visible) { _Popup.Hide(); }
		if(_Preview.Visible) { _Preview.Hide(); }
	}


	/// <summary>Processes a key while the list is shown.</summary>
	/// <param name="keyData">Key.</param>
	/// <returns>Returns TRUE if the key has been processed, otherwise FALSE.</returns>
	/// <remarks>Up, Down, Page Up and Page Down move the selection; Tab and Enter insert the selected entry, Escape closes the
	///          list. Other keys are passed to the editor, as are Tab and Enter while the list is empty.</remarks>
	internal bool _ProcessKey(Keys keyData)
	{
		if(!_IsOpen) { return false; }

		switch(keyData)
		{
			case Keys.Up:
				_Popup._Move(-1);
				return true;
			case Keys.Down:
				_Popup._Move(1);
				return true;
			case Keys.PageUp:
				_Popup._Move(-(_RecallPopup._VISIBLE_ROWS - 1));
				return true;
			case Keys.PageDown:
				_Popup._Move(_RecallPopup._VISIBLE_ROWS - 1);
				return true;
			case Keys.Tab:
			case Keys.Enter:
				if(_Accept()) { return true; }
				_Close("nothing to accept");
				return false;
			case Keys.Escape:
				_Close("escape");
				return true;
		}
		return false;
	}


	/// <summary>Replaces the current statement with the selected entry, or inserts it at a position without a statement, and closes
	///          the list.</summary>
	/// <returns>Returns TRUE if the entry has been inserted, FALSE if no entry is selected.</returns>
	internal bool _Accept()
	{
		if((_Editor is not SqlEditor editor) || (_Popup._SelectedEntry is not SqlRecallEntry entry)) { return false; }
		if(!_GetRange(editor, out int start, out int length, out _))
		{
			_Close("cursor outside the statement");
			return false;
		}

		string text = editor.Text;
		string insert = entry.Text.Trim().ReplaceLineEndings("\n");
		bool delimited = _IsDelimited(text, start + length);
		if(delimited)
		{
			if(insert.EndsWith(';')) { insert = insert[..^1].TrimEnd(); }
		}
		else if((!insert.EndsWith(';')) && (!_IsClientCommand(editor.Language, insert))) { insert += ";"; }

		_Close("accepted");
		_Applying = true;
		try
		{
			editor.Select(start, length);
			editor.InsertText(insert);
		}
		finally { _Applying = false; }
		return true;
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		if(_Disposed) return;

		_Disposed = true;
		_Close("disposed");
		_SetSources(null, null);
		_Window.Deactivate -= _Window_Changed;
		_Window.Move -= _Window_Changed;
		_Window.Resize -= _Window_Changed;
		_Popup.Dispose();
		_Preview.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Loads the favorites and the history that are not kept in memory.</summary>
	/// <returns>Returns a task that completes when they have been loaded; entries that cannot be loaded are left out, and the error is
	///          written to the error log.</returns>
	/// <remarks>If a source changes while it is loaded (its <c>Changed</c> event arrives on the thread of the window), it is loaded
	///          again, up to <see cref="_LOAD_ATTEMPTS"/> times.</remarks>
	private async Task _LoadAsync()
	{
		for(int attempt = 0; (attempt < _LOAD_ATTEMPTS) && (!_Disposed) && ((_CachedFavorites is null) || (_CachedHistory is null)); attempt++)
		{
			int version = _Version;
			SqlFavorites? favorites = ((_CachedFavorites is null) ? _Favorites : null);
			SqlHistory? history = ((_CachedHistory is null) ? _History : null);

			(IReadOnlyList<SqlFavorite>? f, IReadOnlyList<SqlHistoryEntry>? h) = await Task.Run(async () =>
			{
				IReadOnlyList<SqlFavorite>? f = null;
				IReadOnlyList<SqlHistoryEntry>? h = null;
				try
				{
					if(favorites is not null) { f = await favorites.ListAsync().ConfigureAwait(false); }
				}
				catch(Exception ex) { ErrorLog.Write(ex, "recall: load favorites"); }
				try
				{
					if(history is not null)
					{
						await history.FlushAsync().ConfigureAwait(false);
						h = await history.SearchAsync(null, _HISTORY_COUNT).ConfigureAwait(false);
					}
				}
				catch(Exception ex) { ErrorLog.Write(ex, "recall: load history"); }
				return (f, h);
			}).ConfigureAwait(false);
			await new _ControlThreadAwaiter(_Window);

			// a source that has changed while loading is loaded again
			if(_Disposed || (version != _Version)) continue;
			if(_CachedFavorites is null) { _CachedFavorites = (f ?? (IReadOnlyList<SqlFavorite>) []); }
			if(_CachedHistory is null) { _CachedHistory = (h ?? (IReadOnlyList<SqlHistoryEntry>) []); }
		}
	}


	/// <summary>Filters the list for the current statement and shows it with the preview, or closes it if the cursor has left the
	///          statement.</summary>
	private void _Update()
	{
		if((_Editor is not SqlEditor editor) || _Applying) return;
		if(!_GetRange(editor, out _, out _, out string pattern))
		{
			_Close($"cursor outside the statement: anchor {_Anchor}, cursor {editor.SelectionStart}, selection {editor.SelectionLength}, statement {editor.GetCurrentStatement()?.Start}/{editor.GetCurrentStatement()?.Length}");
			return;
		}

		if(pattern != _Pattern)
		{
			_Pattern = pattern;
			IReadOnlyList<SqlRecallEntry> entries = SqlRecall.Find(pattern, (_CachedFavorites ?? []), (_CachedHistory ?? []));
			_Popup._SetEntries(entries, (string.IsNullOrWhiteSpace(pattern) ? "rqoon:recall.empty".LookUp("There are no favorites and no history yet.")
																		   : "rqoon:recall.nomatch".LookUp("No favorite and no statement of the history matches.")));
		}

		Point p = editor.GetPositionFromCharIndex(Math.Min(_Anchor, editor.TextLength));
		int line = editor.Font.Height;
		if(editor.IsHandleCreated && editor.Visible && ((p.Y + line) <= 0 || (p.Y >= editor.ClientSize.Height)))
		{
			_Close("statement scrolled out of view");
			return;
		}
		Rectangle caret = editor.RectangleToScreen(new Rectangle(p.X, p.Y, 1, line));
		_Popup._ShowAt(_Window, editor.Font, caret);
		_UpdatePreview();
	}


	/// <summary>Shows the preview of the selected entry next to the list, or hides it if no entry is selected.</summary>
	private void _UpdatePreview()
	{
		if((_Editor is not SqlEditor editor) || (_Popup._SelectedEntry is not SqlRecallEntry entry) || (!_Popup.Visible))
		{
			if(_Preview.Visible) { _Preview.Hide(); }
			return;
		}

		Rectangle row = _Popup._SelectedBounds;
		Rectangle list = _Popup.Bounds;
		if(!list.IntersectsWith(row))
		{
			if(_Preview.Visible) { _Preview.Hide(); }
			return;
		}

		if(_Preview._Editor.Language != editor.Language) { _Preview._Editor.Language = editor.Language; }
		_Preview._ShowAt(_Window, new Point(list.Right + 2, row.Top), entry.Text.Trim(), entry.Error);

		if(_Preview.Bounds.IntersectsWith(list))
		{
			Rectangle screen = Screen.FromRectangle(list).WorkingArea;
			_Preview.Left = Math.Max(screen.Left, list.Left - _Preview.Width - 2);
		}
	}


	/// <summary>Gets the range of the editor that the selected entry replaces and the pattern the entries are found for.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="start">Receives the start of the range.</param>
	/// <param name="length">Receives the length of the range.</param>
	/// <param name="pattern">Receives the pattern: the statement up to the cursor.</param>
	/// <returns>Returns TRUE if the cursor is in the statement the list has been opened for, or still at a position without a
	///          statement; FALSE if the list has to be closed.</returns>
	/// <remarks>Whitespace typed before the first character of a statement moves the start of the statement; whitespace typed
	///          after its last character belongs to the pattern, so a space does not close the list.</remarks>
	private bool _GetRange(SqlEditor editor, out int start, out int length, out string pattern)
	{
		start = length = 0;
		pattern = string.Empty;

		string text = editor.Text;
		int caret = editor.SelectionStart;
		if((editor.SelectionLength > 0) || (caret < _Anchor) || (_Anchor > text.Length)) { return false; }

		SqlStatement? s = editor.GetCurrentStatement();
		if(_IsInside(s, caret))
		{
			if(s!.Start != _Anchor)
			{
				if((s.Start < _Anchor) || (!string.IsNullOrWhiteSpace(text[_Anchor..s.Start]))) { return false; }
				_Anchor = s.Start;
			}

			start = s.Start;
			length = s.Length;
			pattern = text[s.Start..caret];
			return true;
		}

		if((s is not null) && (s.Start >= _Anchor) && (caret > (s.Start + s.Length)) && string.IsNullOrWhiteSpace(text[_Anchor..s.Start]) &&
		   string.IsNullOrWhiteSpace(text[(s.Start + s.Length)..caret]))
		{
			_Anchor = start = s.Start;
			length = (caret - s.Start);
			pattern = text[s.Start..caret];
			return true;
		}

		if(!string.IsNullOrWhiteSpace(text[_Anchor..caret])) { return false; }

		start = caret;
		return true;
	}


	/// <summary>Gets if a position is inside a statement or directly after it.</summary>
	/// <param name="statement">Statement, NULL if none.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns TRUE if the position is inside the statement, otherwise FALSE.</returns>
	private static bool _IsInside(SqlStatement? statement, int position)
	{
		return ((statement is not null) && (position >= statement.Start) && (position <= (statement.Start + statement.Length)));
	}


	/// <summary>Gets if a statement delimiter follows a position, after whitespace.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns TRUE if a delimiter follows, otherwise FALSE.</returns>
	private static bool _IsDelimited(string text, int position)
	{
		for(int i = position; i < text.Length; i++)
		{
			if(text[i] == ';') { return true; }
			if(!char.IsWhiteSpace(text[i])) { return false; }
		}
		return false;
	}


	/// <summary>Gets if a text is a client command, which does not need a delimiter.</summary>
	/// <param name="language">Language, NULL if none.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns TRUE if the last statement of the text is a client command, otherwise FALSE.</returns>
	private static bool _IsClientCommand(ISqlLanguage? language, string text)
	{
		if(language is null) { return false; }

		try
		{
			return (language.Split(text).LastOrDefault()?.Kind == SqlStatementKind.CLIENT_COMMAND);
		}
		catch(Exception) { return false; }
	}


	/// <summary>Marks a source as changed and loads it again if the list is shown.</summary>
	/// <param name="sender">Source.</param>
	private void _OnSourceChanged(object? sender)
	{
		if(_Disposed) return;

		if((sender is not null) && (sender == _History)) { _CachedHistory = null; }
		else if((sender is not null) && (sender == _Favorites)) { _CachedFavorites = null; }
		else return;
		_Version++;

		if(_IsOpen) { _ReloadAsync().Forget("recall: loading"); }
	}


	/// <summary>Loads the sources again and filters the list.</summary>
	/// <returns>Task.</returns>
	private async Task _ReloadAsync()
	{
		await _LoadAsync();
		await new _ControlThreadAwaiter(_Window);
		if(!_IsOpen) return;

		_Pattern = null;
		_Update();
	}


	/// <summary>Raises a change of a source on the thread of the window.</summary>
	/// <param name="sender">Source.</param>
	/// <remarks>The sources raise their events on any thread.</remarks>
	private void _PostSourceChanged(object? sender)
	{
		if(_Disposed || _Window.IsDisposed || (!_Window.IsHandleCreated)) return;

		try
		{
			_Window.BeginInvoke(() => _OnSourceChanged(sender));
		}
		catch(InvalidOperationException) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>History changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _History_Changed(object? sender, EventArgs e)
	{
		_PostSourceChanged(sender);
	}


	/// <summary>Favorites changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Favorites_Changed(object? sender, EventArgs e)
	{
		_PostSourceChanged(sender);
	}


	/// <summary>Text of the editor changed: the list is filtered or closed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_TextChanged(object? sender, EventArgs e)
	{
		if(_Editor is SqlEditor editor) { _TextLength = editor.TextLength; }
		_Update();
	}


	/// <summary>Cursor of the editor changed: the list is filtered or closed, unless the text has changed and its change has not
	///          been reported yet.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_SelectionChanged(object? sender, EventArgs e)
	{
		if((_Editor is SqlEditor editor) && (editor.TextLength != _TextLength)) return;
		_Update();
	}


	/// <summary>Editor scrolled: the list follows the statement; it is closed if the statement is scrolled out of view.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_Scrolled(object? sender, EventArgs e)
	{
		_Update();
	}


	/// <summary>Editor lost the focus or was disposed: the list is closed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_Closing(object? sender, EventArgs e)
	{
		if(_IgnoreFocusForTest && (sender is SqlEditor { IsDisposed: false })) return;
		_Close("editor lost the focus");
	}


	/// <summary>Window deactivated, moved or resized: the list is closed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Window_Changed(object? sender, EventArgs e)
	{
		if(_IgnoreFocusForTest) return;
		_Close("window deactivated, moved or resized");
	}


	/// <summary>Auto completion is starting while the list is shown: it is cancelled.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Completion_Starting(object? sender, AutoCompletionStartingEventArgs e)
	{
		if(_IsOpen) { e.Cancel = true; }
	}


	/// <summary>Selection of the list changed: the preview follows it.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Popup_SelectionChanged(object? sender, EventArgs e)
	{
		_UpdatePreview();
	}


	/// <summary>Entry double-clicked: it is inserted.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Popup_EntryActivated(object? sender, EventArgs e)
	{
		_Accept();
	}
}
