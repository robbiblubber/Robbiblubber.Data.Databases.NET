namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the window "Privileges…" of the server, databases, tables, views, sequences, columns and routines
///          of the servers of the MySQL family: GRANT and REVOKE for each account (<see cref="MySqlBasePrivileges"/>).</summary>
/// <remarks><para>The grid has a row per account and "Grant option" (not for columns). Object types with few privileges (tables,
///          columns, routines) have a check box per privilege in the grid; the server and databases, which have many, show the
///          privileges of the row in a list below the grid, and the grid shows them as text.</para>
///          <para>The dialog stays open after Apply and shows the privileges as they have been read again; the explorer does not
///          change.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PrivilegesEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the account column.</summary>
	private const int _ACCOUNT = 0;

	/// <summary>Largest number of privileges that get a column each.</summary>
	private const int _MAX_COLUMNS = 13;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Privileges in the database.</summary>
	private MySqlBasePrivileges _Original;

	/// <summary>Privileges read again after the changes, NULL before.</summary>
	private MySqlBasePrivileges? _Loaded = null;

	/// <summary>Accounts as they are written in SQL by their names as they are shown.</summary>
	private readonly Dictionary<string, string> _Accounts = new(StringComparer.Ordinal);

	/// <summary>Grid of the grants.</summary>
	private readonly DataGridView _Grid = _MySqlBaseEditors._CreateGrid();

	/// <summary>List of the privileges of the selected row, NULL if the grid has a column per privilege.</summary>
	private readonly CheckedListBox? _List = null;

	/// <summary>"Add" button.</summary>
	private readonly Button _ButtonAdd = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = _MySqlBaseEditors._CreateButton();

	/// <summary>Index of the grant option column, -1 for none.</summary>
	private readonly int _OptionColumn = -1;

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="title">Name of the object for the title.</param>
	/// <param name="privileges">Privileges in the database.</param>
	/// <param name="accounts">Accounts of the server as they are written in SQL: roles, then users.</param>
	internal _PrivilegesEditor(MySqlBaseCatalog catalog, string title, MySqlBasePrivileges privileges, IEnumerable<string> accounts)
	{
		_Catalog = catalog;
		_Original = privileges;
		Title = "mysqlbase:privileges.title".LookUp("Privileges: $name", ("name", title));

		foreach(string i in accounts.Concat(privileges.Grants.Select(m => m.Account))) { _Accounts.TryAdd(MySqlBaseAccountDefinition.GetDisplayName(i), i); }

		CatalogEditorPage page = new("mysqlbase:privileges.page".LookUp("Privileges"));
		page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6), Text = _GetHint(privileges, title) });

		_Grid.Columns.Add(_MySqlBaseEditors._ComboColumn("mysqlbase:privileges.account".LookUp("Account"), 160, _Accounts.Keys.ToArray()));
		if(privileges.Available.Count <= _MAX_COLUMNS)
		{
			foreach(string i in privileges.Available) { _Grid.Columns.Add(_MySqlBaseEditors._CheckColumn(i, 70)); }
		}
		else
		{
			DataGridViewTextBoxColumn text = _MySqlBaseEditors._TextColumn("mysqlbase:privileges.privileges".LookUp("Privileges"), 400);
			text.ReadOnly = true;
			_Grid.Columns.Add(text);
			_List = new CheckedListBox { CheckOnClick = true, IntegralHeight = false, MultiColumn = true, ColumnWidth = 220, Height = 170, Dock = DockStyle.Fill, Enabled = false };
			_List.Items.AddRange(privileges.Available.ToArray<object>());
			ListCommands.Attach(_List);
		}
		if(privileges.HasGrantOption)
		{
			_OptionColumn = _Grid.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:privileges.grantoption".LookUp("Grant option"), 80));
		}

		_FixColumnWidths(_Grid);
		_ButtonAdd.Text = "mysqlbase:privileges.add".LookUp("&Add");
		_ButtonRemove.Text = "mysqlbase:privileges.remove".LookUp("&Remove");
		page.AddFill(_MySqlBaseEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove));
		if(_List is not null)
		{
			page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 3), Text = "mysqlbase:privileges.selected".LookUp("Privileges of the selected account:") });
			page.AddRow(_List);
		}
		if(privileges.HasGrantOption)
		{
			page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 0),
									Text = "mysqlbase:privileges.note".LookUp("With the grant option, the account may grant all of its privileges on the object to others.") });
		}
		if(privileges.IsRestricted)
		{
			page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 0),
									Text = "mysqlbase:privileges.restricted".LookUp("The privileges on routines cannot be read without access to mysql.procs_priv.") });
		}
		Pages = [page];

		_Fill(privileges);

		_Grid.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
		_Grid.CellValueChanged += _Grid_CellValueChanged;
		_Grid.SelectionChanged += _Grid_SelectionChanged;
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += _ButtonRemove_Click;
		if(_List is not null) { _List.ItemCheck += _List_ItemCheck; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the privileges of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the item has no privileges.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem item, CatalogCommandContext context)
	{
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) item.Catalog;
		MySqlBasePrivileges privileges = (await MySqlBasePrivileges.LoadAsync(item, context.CancellationToken)
										  ?? throw new InvalidOperationException("The item has no privileges."));
		List<string> accounts = [.. await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, true, context.CancellationToken),
								 .. await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, false, context.CancellationToken)];

		using _PrivilegesEditor editor = new(catalog, MySqlBasePrivileges.GetDisplayName(item), privileges, accounts);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gives the columns of the grid fixed widths, so that the grid scrolls horizontally when they do not fit: the
	///          account or role column and the text column are wide, the check boxes as wide as their headers.</summary>
	/// <param name="grid">Grid.</param>
	private static void _FixColumnWidths(DataGridView grid)
	{
		grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
		grid.ScrollBars = ScrollBars.Both;
		foreach(DataGridViewColumn i in grid.Columns)
		{
			i.MinimumWidth = 40;
			i.Width = i switch
			{
				DataGridViewComboBoxColumn => 170,
				DataGridViewTextBoxColumn => 380,
				_ => Math.Max(60, TextRenderer.MeasureText(i.HeaderText, grid.Font).Width + 24)
			};
		}
	}


	/// <summary>Gets the text above the grid.</summary>
	/// <param name="privileges">Privileges.</param>
	/// <param name="name">Name of the object.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetHint(MySqlBasePrivileges privileges, string name)
	{
		return privileges.ObjectType switch
		{
			MySqlBasePrivileges.SERVER => "mysqlbase:privileges.hint.server".LookUp("Global privileges of the accounts; they apply to all databases."),
			MySqlBasePrivileges.DATABASE => "mysqlbase:privileges.hint.database".LookUp("Privileges of the accounts on the database $name; they apply to all of its objects.", ("name", name)),
			MySqlBasePrivileges.COLUMN => "mysqlbase:privileges.hint.column".LookUp("Privileges of the accounts on the column $name. The privileges on the table apply to all of its columns.",
																				   ("name", privileges.Column ?? name)),
			_ => "mysqlbase:privileges.hint".LookUp("Privileges of the accounts on $name.", ("name", name))
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows privileges.</summary>
	/// <param name="privileges">Privileges.</param>
	private void _Fill(MySqlBasePrivileges privileges)
	{
		_Filling = true;
		try
		{
			_Grid.Rows.Clear();
			foreach(MySqlBaseGrant i in privileges.Grants) { _AddRow(i.Clone()); }
			_Grid.ClearSelection();
			_FillList();
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a row for a grant.</summary>
	/// <param name="grant">Grant; it becomes the tag of the row.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddRow(MySqlBaseGrant grant)
	{
		object?[] values = new object?[_Grid.Columns.Count];
		if(grant.Account.Length > 0)
		{
			string display = MySqlBaseAccountDefinition.GetDisplayName(grant.Account);
			_Accounts.TryAdd(display, grant.Account);
			values[_ACCOUNT] = _MySqlBaseEditors._GetItem(_Grid.Columns[_ACCOUNT], display);
		}
		if(_List is null)
		{
			for(int i = 0; i < _Original.Available.Count; i++) { values[i + 1] = grant.Privileges.Contains(_Original.Available[i]); }
		}
		else { values[1] = _Summary(grant); }
		if(_OptionColumn >= 0) { values[_OptionColumn] = grant.GrantOption; }

		DataGridViewRow rval = _Grid.Rows[_Grid.Rows.Add(values!)];
		rval.Tag = grant;
		return rval;
	}


	/// <summary>Gets the privileges of a grant as text.</summary>
	/// <param name="grant">Grant.</param>
	/// <returns>Returns the privileges in the order of the object type.</returns>
	private string _Summary(MySqlBaseGrant grant)
	{
		return string.Join(", ", _Original.Available.Where(grant.Privileges.Contains));
	}


	/// <summary>Gets the selected row.</summary>
	/// <returns>Returns the row, NULL if none is selected.</returns>
	private DataGridViewRow? _SelectedRow()
	{
		return ((_Grid.SelectedRows.Count > 0) ? _Grid.SelectedRows[0] : null);
	}


	/// <summary>Shows the privileges of the selected row in the list.</summary>
	private void _FillList()
	{
		if(_List is null) { return; }

		bool filling = _Filling;
		_Filling = true;
		try
		{
			MySqlBaseGrant? grant = (_SelectedRow()?.Tag as MySqlBaseGrant);
			for(int i = 0; i < _List.Items.Count; i++) { _List.SetItemChecked(i, (grant is not null) && grant.Privileges.Contains((string) _List.Items[i])); }
			_List.Enabled = ((grant is not null) && (!_Grid.ReadOnly));
		}
		finally { _Filling = filling; }
	}


	/// <summary>Raises <see cref="InputChanged"/>, unless the controls are being filled.</summary>
	private void _OnChanged()
	{
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}


	/// <summary>Gets the account of a row as it is written in SQL.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the account, empty if the cell is empty.</returns>
	private string _GetAccount(DataGridViewRow row)
	{
		string text = _MySqlBaseEditors._GetText(row, _ACCOUNT);
		if(text.Length == 0) { return string.Empty; }
		return (_Accounts.TryGetValue(text, out string? rval) ? rval : MySqlBaseAccountDefinition.QuoteAccount(text, "%"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid, for tests.</summary>
	internal DataGridView _GrantGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the list of the privileges of the selected row, NULL if the grid has a column per privilege; for tests.</summary>
	internal CheckedListBox? _PrivilegeList
	{
		get { return _List; }
	}


	/// <summary>Gets the "Add" button, for tests.</summary>
	internal Button _AddButton
	{
		get { return _ButtonAdd; }
	}


	/// <summary>Gets the "Remove" button, for tests.</summary>
	internal Button _RemoveButton
	{
		get { return _ButtonRemove; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the privileges that the grid shows.</summary>
	/// <returns>Returns the privileges.</returns>
	internal MySqlBasePrivileges _GetPrivileges()
	{
		MySqlBasePrivileges rval = _Original.Clone();
		rval.Grants.Clear();
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			MySqlBaseGrant? tag = (i.Tag as MySqlBaseGrant);
			MySqlBaseGrant grant = new(_GetAccount(i), tag?.Database);
			if(_List is null)
			{
				for(int j = 0; j < _Original.Available.Count; j++)
				{
					if(i.Cells[j + 1].Value is true) { grant.Privileges.Add(_Original.Available[j]); }
				}
			}
			else if(tag is not null) { grant.Privileges.UnionWith(tag.Privileges); }
			grant.GrantOption = ((_OptionColumn >= 0) && (i.Cells[_OptionColumn].Value is true));

			rval.Grants.Add(grant);
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _GetPrivileges().GetError(); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		MySqlBasePrivileges privileges = _GetPrivileges();
		return ((privileges.GetError() is null) ? privileges.GetStatements(_Original) : []);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed one after the other; then the privileges are read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await _Catalog.ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await MySqlBasePrivileges.LoadAsync(_Catalog, _Original.ObjectType, _Original.Database, _Original.Name, _Original.Column, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetPrivileges());
		_Loaded = null;
		_Fill(_Original);
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	/// <remarks>The explorer does not change.</remarks>
	public CatalogCommandResult GetResult()
	{
		return CatalogCommandResult.None;
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Commits check boxes and combo boxes at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if(_Grid.IsCurrentCellDirty && (_Grid.CurrentCell is DataGridViewComboBoxCell or DataGridViewCheckBoxCell)) { _Grid.CommitEdit(DataGridViewDataErrorContexts.Commit); }
	}


	/// <summary>Reports changes of the cells.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		_OnChanged();
	}


	/// <summary>Shows the privileges of the selected row in the list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_SelectionChanged(object? sender, EventArgs e)
	{
		_FillList();
	}


	/// <summary>A privilege of the list has been checked or unchecked: the grant of the selected row is changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_Filling || (_SelectedRow() is not DataGridViewRow row) || (row.Tag is not MySqlBaseGrant grant)) { return; }

		string privilege = (string) _List!.Items[e.Index];
		if(e.NewValue == CheckState.Checked) { grant.Privileges.Add(privilege); } else { grant.Privileges.Remove(privilege); }
		row.Cells[1].Value = _Summary(grant);
		_OnChanged();
	}


	/// <summary>Adds a row for an account that has no row yet, with the first privilege.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		HashSet<string> used = new(_Grid.Rows.Cast<DataGridViewRow>().Select(_GetAccount), StringComparer.Ordinal);
		MySqlBaseGrant grant = new(_Accounts.Values.FirstOrDefault(m => !used.Contains(m)) ?? string.Empty);
		grant.Privileges.Add(_Original.Available[0]);

		DataGridViewRow row = _AddRow(grant);
		_MySqlBaseEditors._Edit(_Grid, row, _ACCOUNT);
		_FillList();
		_OnChanged();
	}


	/// <summary>Removes the selected row: the account loses all its privileges on the object.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonRemove_Click(object? sender, EventArgs e)
	{
		if(_SelectedRow() is not DataGridViewRow row) { return; }

		_Grid.Rows.Remove(row);
		_FillList();
		_OnChanged();
	}
}
