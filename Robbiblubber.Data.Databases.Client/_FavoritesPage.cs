namespace Robbiblubber.Data.Databases.Client;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.History;
using Robbiblubber.Localization;



/// <summary>This class implements the favorites tab of a SQL window: the favorite statements of the connection of the window,
///          sorted by name, with a filter and a preview of the statements.</summary>
/// <remarks><para>Favorites are kept per connection; the favorites of a connection with an encrypted connection file are
///          encrypted and are available while the file is unlocked.</para>
///          <para>The filter shows the favorites whose name or statement contains its text, ignoring case. Besides the commands of
///          every statement list, the context menu edits the name and the statement of the selected favorite; F2 does the same
///          in the list. <see cref="_AddAsync"/> adds a favorite after asking for its optional name; the statement can be changed
///          there, too.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _FavoritesPage: _StatementListPage<SqlFavorite>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>"Edit" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuEdit = new();

	/// <summary>Favorites, NULL if none are available.</summary>
	private SqlFavorites? _FavoritesValue = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	internal _FavoritesPage(): base()
	{
		_ListView.Columns.Add(string.Empty, 220);
		_ListView.Columns.Add(string.Empty, 480);
		_ListView.Columns.Add(string.Empty, 130);
		_ListView.KeyDown += _List_KeyDown;

		_MenuEdit.Click += _MenuEdit_Click;
		_DarkImages._Set(_MenuEdit, "_MenuToolsEdit");
		_Menu.Items.AddRange([_MenuInsert, _MenuPreview, _MenuCopy, new ToolStripSeparator(), _MenuEdit, _MenuDelete, new ToolStripSeparator(), _MenuRefresh]);

		_UpdateTexts();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the favorites shown, NULL if none are available.</summary>
	internal SqlFavorites? _Favorites
	{
		get { return _FavoritesValue; }
	}


	/// <summary>Gets if one favorite is selected, so that it can be edited.</summary>
	internal bool _CanEdit
	{
		get { return (_HasSource && (_SelectedEntries.Count == 1)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the favorites shown and reloads the tab if it is shown.</summary>
	/// <param name="favorites">Favorites, NULL if none are available.</param>
	/// <param name="connectionName">Name of the connection, NULL if the window has no connection.</param>
	/// <param name="language">Language of the connection for the preview, NULL if none.</param>
	internal void _SetFavorites(SqlFavorites? favorites, string? connectionName, ISqlLanguage? language)
	{
		if(_Preview.Language != language) { _Preview.Language = language; }
		_ConnectionName = connectionName;
		if(favorites == _FavoritesValue)
		{
			_UpdateMessage();
			return;
		}

		if(_FavoritesValue is not null) { _FavoritesValue.Changed -= _Favorites_Changed; }
		_FavoritesValue = favorites;
		if(favorites is not null) { favorites.Changed += _Favorites_Changed; }

		_Reset();
	}


	/// <summary>Adds a favorite after asking for its optional name.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="ask">Determines if the name is asked for; FALSE adds the favorite without a name.</param>
	/// <returns>Returns the favorite, NULL if the user has cancelled, the text is empty, no favorites are available or adding has
	///          failed.</returns>
	/// <remarks>The tab is reloaded and the favorite is selected.</remarks>
	internal async Task<SqlFavorite?> _AddAsync(string text, bool ask = true)
	{
		text = text.Trim();
		if((_FavoritesValue is not SqlFavorites favorites) || (text.Length == 0)) { return null; }

		string? name = null;
		if(ask && (!_FavoriteDialog._Ask(FindForm(), "rqoon:favorites.dialog.add".LookUp("Add to Favorites"), ref text, ref name, _Preview.Language))) { return null; }

		SqlFavorite? rval = null;
		try
		{
			rval = await Task.Run(() => favorites.AddAsync(text, name)).ConfigureAwait(false);
			await _ControlThread;
		}
		catch(Exception ex)
		{
			await _ControlThread;
			_Program._ShowError(FindForm(), _LookUp("addfailed", "The favorite could not be added: $MESSAGE", ("MESSAGE", ex.Message)));
		}
		if(IsDisposed || (rval is null)) { return rval; }

		await _ReloadAsync();
		if(!IsDisposed) { _SelectId(rval.Id); }
		return rval;
	}


	/// <summary>Edits the name and the statement of the selected favorite in a dialog.</summary>
	/// <returns>Returns a task that completes when the favorite has been changed and the list has been reloaded.</returns>
	internal async Task _EditSelectedAsync()
	{
		IReadOnlyList<SqlFavorite> selected = _SelectedEntries;
		if((_FavoritesValue is null) || (selected.Count != 1)) return;

		SqlFavorite favorite = selected[0];
		string text = favorite.Text;
		string? name = favorite.Name;
		if(!_FavoriteDialog._Ask(FindForm(), "rqoon:favorites.dialog.edit".LookUp("Edit Favorite"), ref text, ref name, _Preview.Language)) return;

		await _UpdateAsync(favorite, text, name);
	}


	/// <summary>Changes the name and the statement of a favorite.</summary>
	/// <param name="favorite">Favorite.</param>
	/// <param name="text">New statement text.</param>
	/// <param name="name">New name, NULL for none.</param>
	/// <returns>Returns TRUE if the favorite has been changed, otherwise FALSE; an error is shown.</returns>
	/// <remarks>The list is reloaded and the favorite stays selected.</remarks>
	internal async Task<bool> _UpdateAsync(SqlFavorite favorite, string text, string? name)
	{
		if(_FavoritesValue is not SqlFavorites favorites) return false;

		bool rval = false;
		try
		{
			rval = (await Task.Run(() => favorites.UpdateAsync(favorite.Id, text, name)).ConfigureAwait(false) is not null);
			await _ControlThread;
		}
		catch(InvalidOperationException)
		{
			await _ControlThread;
			_Program._ShowError(FindForm(), _LookUp("exists", "The statement is already a favorite."));
		}
		catch(Exception ex)
		{
			await _ControlThread;
			_Program._ShowError(FindForm(), _LookUp("editfailed", "The favorite could not be changed: $MESSAGE", ("MESSAGE", ex.Message)));
		}
		if(IsDisposed) return rval;

		await _ReloadAsync();
		if(!IsDisposed) { _SelectId(favorite.Id); }
		return rval;
	}


	/// <inheritdoc/>
	internal override void _UpdateTexts()
	{
		Text = _LookUp("title", "Favorites") + _ScriptTabControl._BUTTON_SPACE;
		_ListView.Columns[0].Text = _LookUp("name", "Name");
		_ListView.Columns[1].Text = _LookUp("statement", "Statement");
		_ListView.Columns[2].Text = _LookUp("time", "Added");
		_MenuEdit.Text = _LookUp("edit", "Ed&it…");
		base._UpdateTexts();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _StatementListPage                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override bool _HasSource
	{
		get { return (_FavoritesValue is not null); }
	}


	/// <inheritdoc/>
	protected override string _KeyPrefix
	{
		get { return "favorites"; }
	}


	/// <inheritdoc/>
	protected override async Task<List<SqlFavorite>> _LoadAsync(string filter)
	{
		if(_FavoritesValue is not SqlFavorites favorites) { return new(); }

		return (await favorites.ListAsync(filter).ConfigureAwait(false)).ToList();
	}


	/// <inheritdoc/>
	protected override async Task _DeleteAsync(IReadOnlyList<SqlFavorite> entries)
	{
		if(_FavoritesValue is SqlFavorites favorites) { await favorites.DeleteAsync(entries.Select(m => m.Id)).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	protected override long _GetId(SqlFavorite entry)
	{
		return entry.Id;
	}


	/// <inheritdoc/>
	protected override string _GetText(SqlFavorite entry)
	{
		return entry.Text;
	}


	/// <inheritdoc/>
	protected override ListViewItem _CreateItem(SqlFavorite? entry)
	{
		if(entry is null) { return new ListViewItem([string.Empty, string.Empty, string.Empty]); }

		return new ListViewItem([_GetLine(entry.DisplayName), _GetLine(entry.Text), entry.Time.ToString("G", CultureInfo.CurrentCulture)]);
	}


	/// <inheritdoc/>
	protected override string? _GetMessage()
	{
		if(_ConnectionName is null) { return _LookUp("noconnection", "The window has no connection."); }
		if(_FavoritesValue is null)
		{
			return _LookUp("none", "The favorites of $NAME are encrypted with its connection file.\n\nThey are available while the connection file is unlocked.",
						   ("NAME", _ConnectionName));
		}
		if(_LoadError is not null) { return _LookUp("loadfailed", "The favorites could not be loaded: $MESSAGE", ("MESSAGE", _LoadError)); }
		if((_Entries.Count == 0) && _FilterEmpty)
		{
			return _LookUp("empty", "There are no favorites yet.\n\nAdd statements with \"Query > Add to Favorites…\", or from the run log or the history.");
		}

		return null;
	}


	/// <inheritdoc/>
	protected override void _OnMenuOpening()
	{
		_MenuEdit.Enabled = _CanEdit;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing && (_FavoritesValue is not null)) { _FavoritesValue.Changed -= _Favorites_Changed; }
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Favorites changed, for example by another tab of the window: the tab is reloaded after a short delay if it is
	///          shown; otherwise it is reloaded when it is selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Favorites_Changed(object? sender, EventArgs e)
	{
		_OnSourceChanged(() => (sender == _FavoritesValue));
	}


	/// <summary>Key pressed in the list: F2 edits the selected favorite.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _List_KeyDown(object? sender, KeyEventArgs e)
	{
		if(e.KeyData != Keys.F2) return;

		e.Handled = e.SuppressKeyPress = true;
		await _EditSelectedAsync();
	}


	/// <summary>Context menu: Edit.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _MenuEdit_Click(object? sender, EventArgs e)
	{
		await _EditSelectedAsync();
	}
}
