namespace Robbiblubber.Data.Databases.Client;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.History;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the history tab of a SQL window: the statements executed with the connection of the window,
///          newest first, with a filter and a preview of the statements.</summary>
/// <remarks><para>The history is shared by all windows and tabs of a connection and by the shell. The tab reloads it when it is
///          selected, when the filter changes and when the window records a statement while the tab is shown.</para>
///          <para>The filter shows the statements that contain its text, ignoring case. Besides the commands of every statement
///          list, the context menu adds the selected statements to the favorites (<see cref="_AddToFavoritesRequested"/>) and
///          clears the history of the connection.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _HistoryPage: _StatementListPage<SqlHistoryEntry>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>"Add to Favorites" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuFavorite = new();

	/// <summary>"Clear History" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuClear = new();

	/// <summary>History, NULL if none is kept.</summary>
	private SqlHistory? _HistoryValue = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	internal _HistoryPage(): base()
	{
		_ListView.Columns.Add(string.Empty, 130);
		_ListView.Columns.Add(string.Empty, 420);
		_ListView.Columns.Add(string.Empty, 72, HorizontalAlignment.Right);
		_ListView.Columns.Add(string.Empty, 64, HorizontalAlignment.Right);
		_ListView.Columns.Add(string.Empty, 280);

		_MenuFavorite.Click += _MenuFavorite_Click;
		_MenuClear.Click += _MenuClear_Click;
		_DarkImages._Set(_MenuFavorite, "_MenuQueryFavorite");
		_DarkImages._Set(_MenuClear, "_MenuToolsClearHistory");
		_Menu.Items.AddRange([_MenuInsert, _MenuPreview, _MenuCopy, new ToolStripSeparator(), _MenuFavorite, new ToolStripSeparator(),
							  _MenuDelete, _MenuClear, new ToolStripSeparator(), _MenuRefresh]);

		_UpdateTexts();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the user wants to add the selected statements to the favorites; the argument is the text of the
	///          favorite.</summary>
	internal event EventHandler<string>? _AddToFavoritesRequested;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the history shown, NULL if none is kept.</summary>
	internal SqlHistory? _History
	{
		get { return _HistoryValue; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the history shown and reloads the tab if it is shown.</summary>
	/// <param name="history">History, NULL if none is kept.</param>
	/// <param name="connectionName">Name of the connection, NULL if the window has no connection.</param>
	/// <param name="language">Language of the connection for the preview, NULL if none.</param>
	internal void _SetHistory(SqlHistory? history, string? connectionName, ISqlLanguage? language)
	{
		if(_Preview.Language != language) { _Preview.Language = language; }
		_ConnectionName = connectionName;
		if(history == _HistoryValue)
		{
			_UpdateMessage();
			return;
		}

		if(_HistoryValue is not null) { _HistoryValue.Changed -= _History_Changed; }
		_HistoryValue = history;
		if(history is not null) { history.Changed += _History_Changed; }

		_Reset();
	}


	/// <summary>Raises <see cref="_AddToFavoritesRequested"/> for the selected statements: one statement as it is, several
	///          statements as a script, oldest first.</summary>
	internal void _AddSelectedToFavorites()
	{
		IReadOnlyList<SqlHistoryEntry> entries = _SelectedEntries;
		if(entries.Count == 0) return;

		_AddToFavoritesRequested?.Invoke(this, ((entries.Count == 1) ? entries[0].Text.Trim() : _GetScript(entries).TrimEnd()));
	}


	/// <summary>Deletes all entries of the history.</summary>
	/// <returns>Returns a task that completes when the history has been cleared and the list has been reloaded.</returns>
	internal async Task _ClearAsync()
	{
		if(_HistoryValue is not SqlHistory history) return;

		try
		{
			await Task.Run(() => history.ClearAsync()).ConfigureAwait(false);
			await _ControlThread;
		}
		catch(Exception ex)
		{
			await _ControlThread;
			_Program._ShowError(FindForm(), _LookUp("deletefailed", "The entries could not be deleted: $MESSAGE", ("MESSAGE", ex.Message)));
		}
		if(!IsDisposed) { await _ReloadAsync(); }
	}


	/// <summary>Asks the user and deletes all entries of the history.</summary>
	/// <returns>Task.</returns>
	internal async Task _ConfirmClearAsync()
	{
		if(_HistoryValue is null) return;
		if(ThemedMessageBox.Show(FindForm(), _LookUp("confirmclear", "Delete the whole history of $NAME?\n\nThis cannot be undone.", ("NAME", _ConnectionName ?? string.Empty)),
								 _LookUp("clear.title", "Clear History"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

		await _ClearAsync();
	}


	/// <inheritdoc/>
	internal override void _UpdateTexts()
	{
		Text = _LookUp("title", "History") + _ScriptTabControl._BUTTON_SPACE;
		_ListView.Columns[0].Text = _LookUp("time", "Executed");
		_ListView.Columns[1].Text = _LookUp("statement", "Statement");
		_ListView.Columns[2].Text = _LookUp("duration", "Duration");
		_ListView.Columns[3].Text = _LookUp("rows", "Rows");
		_ListView.Columns[4].Text = _LookUp("error", "Error");
		_MenuFavorite.Text = "rqoon:favorites.add".LookUp("Add to &Favorites…");
		_MenuClear.Text = _LookUp("clear", "C&lear History…");
		base._UpdateTexts();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _StatementListPage                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override bool _HasSource
	{
		get { return (_HistoryValue is not null); }
	}


	/// <inheritdoc/>
	protected override string _KeyPrefix
	{
		get { return "history"; }
	}


	/// <inheritdoc/>
	/// <remarks>At most as many entries as the history keeps are loaded, newest first.</remarks>
	protected override async Task<List<SqlHistoryEntry>> _LoadAsync(string filter)
	{
		if(_HistoryValue is not SqlHistory history) { return new(); }

		int max = ((_Settings._HistoryLimit > 0) ? _Settings._HistoryLimit : int.MaxValue);
		return (await history.SearchAsync(filter, max).ConfigureAwait(false)).ToList();
	}


	/// <inheritdoc/>
	protected override async Task _DeleteAsync(IReadOnlyList<SqlHistoryEntry> entries)
	{
		if(_HistoryValue is SqlHistory history) { await history.DeleteAsync(entries.Select(m => m.Id)).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	protected override long _GetId(SqlHistoryEntry entry)
	{
		return entry.Id;
	}


	/// <inheritdoc/>
	protected override string _GetText(SqlHistoryEntry entry)
	{
		return entry.Text;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlHistoryEntry entry)
	{
		return entry.Error;
	}


	/// <inheritdoc/>
	protected override ListViewItem _CreateItem(SqlHistoryEntry? entry)
	{
		if(entry is null) { return new ListViewItem([string.Empty, string.Empty, string.Empty, string.Empty, string.Empty]); }

		ListViewItem rval = new([entry.Time.ToString("G", CultureInfo.CurrentCulture),
								 _GetLine(entry.Text),
								 entry.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture) + " s",
								 (entry.RowCount?.ToString(CultureInfo.CurrentCulture) ?? string.Empty),
								 _GetLine(entry.Error ?? string.Empty)]);
		if(!entry.Succeeded) { rval.ForeColor = Color.Firebrick; }
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetMessage()
	{
		if(_ConnectionName is null) { return _LookUp("noconnection", "The window has no connection."); }
		if(_HistoryValue is null)
		{
			return _LookUp("none", "No history is kept for $NAME.\n\nThe history of a connection is set in its properties; an encrypted history needs the unlocked connection file.",
						   ("NAME", _ConnectionName));
		}
		if(_LoadError is not null) { return _LookUp("loadfailed", "The history could not be loaded: $MESSAGE", ("MESSAGE", _LoadError)); }
		if((_Entries.Count == 0) && _FilterEmpty) { return _LookUp("empty", "The history is empty."); }

		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Statements are inserted oldest first.</remarks>
	protected override IEnumerable<SqlHistoryEntry> _OrderForScript(IEnumerable<SqlHistoryEntry> entries)
	{
		return entries.OrderBy(m => m.Time).ThenBy(m => m.Id);
	}


	/// <inheritdoc/>
	protected override void _OnMenuOpening()
	{
		_MenuFavorite.Enabled = _HasSelection;
		_MenuClear.Enabled = _HasSource;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing && (_HistoryValue is not null)) { _HistoryValue.Changed -= _History_Changed; }
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>History changed: the tab is reloaded after a short delay if it is shown; otherwise it is reloaded when it is
	///          selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event is raised on a thread pool thread.</remarks>
	private void _History_Changed(object? sender, EventArgs e)
	{
		_OnSourceChanged(() => (sender == _HistoryValue));
	}


	/// <summary>Context menu: Add to Favorites.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuFavorite_Click(object? sender, EventArgs e)
	{
		_AddSelectedToFavorites();
	}


	/// <summary>Context menu: Clear History, after asking.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuClear_Click(object? sender, EventArgs e)
	{
		await _ConfirmClearAsync();
	}
}
