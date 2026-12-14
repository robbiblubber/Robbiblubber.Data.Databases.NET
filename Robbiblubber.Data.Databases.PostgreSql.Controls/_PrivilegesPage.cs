namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the page "Privileges" of the PostgreSQL editors: GRANT and REVOKE for each role.</summary>
/// <remarks><para>The grid has a row per role (or <c>PUBLIC</c>), a check box per privilege of the object type and "Grant option".
///          The grant option applies to all privileges of the row that are checked; it is shown undetermined if only some of
///          them have it, and such a row keeps the grant options it has.</para>
///          <para>The page belongs to an editor: the editor appends <see cref="GetStatements"/> to its own statements, calls
///          <see cref="ReloadAsync"/> after they have been executed and <see cref="Applied"/> when the dialog has applied them.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PrivilegesPage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the role column.</summary>
	private const int _ROLE = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Privileges in the database, NULL for a new object.</summary>
	private PostgreSqlPrivileges? _Original;

	/// <summary>Privileges that are shown, as they were filled in.</summary>
	private PostgreSqlPrivileges _Shown;

	/// <summary>Privileges read again after the changes, NULL before.</summary>
	private PostgreSqlPrivileges? _Loaded = null;

	/// <summary>Grid of the grants.</summary>
	private readonly DataGridView _Grid = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Add" button.</summary>
	private readonly Button _ButtonAdd = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = _PostgreSqlEditors._CreateButton();

	/// <summary>Names of the roles for the role column.</summary>
	private readonly string[] _Roles;

	/// <summary>Determines if the grid is being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="privileges">Privileges in the database, or of a new object (<see cref="PostgreSqlPrivileges.CreateAsync"/>).</param>
	/// <param name="roles">Names of the roles of the server.</param>
	/// <param name="isNew">Determines if the object is new.</param>
	/// <param name="hint">Text above the grid, NULL for the hint about the owner of the object.</param>
	/// <param name="note">Determines if the note about REVOKE is shown below the grid.</param>
	internal _PrivilegesPage(PostgreSqlPrivileges privileges, IReadOnlyList<string> roles, bool isNew, string? hint = null, bool note = true)
	{
		_Original = (isNew ? null : privileges);
		_Shown = privileges;
		_Roles = [PostgreSqlPrivileges.PUBLIC, .. roles];

		Page = new("postgresql:privileges.page".LookUp("Privileges"));
		Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
								Text = hint ?? ((privileges.ObjectType == "COLUMN") ? "postgresql:privileges.hint.column".LookUp("Privileges of the roles on the column $column. The privileges on the table apply to all of its columns.",
																																  ("column", privileges.Column ?? "?")) :
												"postgresql:privileges.hint".LookUp("Privileges of the roles on $object. The owner $owner has all privileges unless they are revoked.",
																		          ("object", privileges.ObjectType), ("owner", privileges.Owner ?? "?"))) });

		_Grid.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:privileges.role".LookUp("Role"), 160, _Roles));
		foreach(string i in privileges.Available)
		{
			_Grid.Columns.Add(_PostgreSqlEditors._CheckColumn(i, 70));
		}
		DataGridViewCheckBoxColumn option = _PostgreSqlEditors._CheckColumn("postgresql:privileges.grantoption".LookUp("Grant option"), 80);
		option.ThreeState = true;
		_Grid.Columns.Add(option);

		_FixColumnWidths(_Grid);
		_ButtonAdd.Text = "postgresql:privileges.add".LookUp("&Add");
		_ButtonRemove.Text = "postgresql:privileges.remove".LookUp("&Remove");
		Page.AddFill(_PostgreSqlEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove));
		if(note)
		{
			Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 0),
									Text = "postgresql:privileges.note".LookUp("REVOKE only removes the privileges you have granted; privileges granted by other roles stay.") });
		}

		_Fill(privileges);

		_Grid.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
		_Grid.CellValueChanged += _Grid_CellValueChanged;
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += _ButtonRemove_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the page for an object.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="objectType">Object type of a new object as it is written in GRANT, for example <c>TABLE</c>; not used for an
	///                          existing object.</param>
	/// <param name="item">Item of the object, NULL for a new object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the page, NULL if the privileges of the object cannot be read.</returns>
	internal static async Task<_PrivilegesPage?> _CreateAsync(ICatalog catalog, string objectType, ICatalogItem? item, CancellationToken cancellationToken)
	{
		PostgreSqlPrivileges? privileges = ((item is null) ? await PostgreSqlPrivileges.CreateAsync(catalog, objectType, cancellationToken)
														   : await PostgreSqlPrivileges.LoadAsync(item, cancellationToken));
		if(privileges is null) { return null; }

		return new(privileges, await PostgreSqlRoleDefinition.GetRoleNamesAsync(catalog, cancellationToken), (item is null));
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows privileges.</summary>
	/// <param name="privileges">Privileges.</param>
	private void _Fill(PostgreSqlPrivileges privileges)
	{
		_Filling = true;
		try
		{
			_Shown = privileges.Clone();
			_Grid.Rows.Clear();
			foreach(PostgreSqlGrant i in _Shown.Grants) { _AddRow(i); }
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a row for a grant.</summary>
	/// <param name="grant">Grant.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddRow(PostgreSqlGrant grant)
	{
		object[] values = new object[_Grid.Columns.Count];
		values[_ROLE] = ((grant.Role.Length == 0) ? null! : _PostgreSqlEditors._GetItem(_Grid.Columns[_ROLE], grant.Role));
		for(int i = 0; i < _Shown.Available.Count; i++) { values[i + 1] = grant.Privileges.Contains(_Shown.Available[i]); }

		HashSet<string> options = new(grant.GrantOptions.Where(grant.Privileges.Contains));
		values[^1] = ((options.Count == 0) ? CheckState.Unchecked : ((options.Count == grant.Privileges.Count) ? CheckState.Checked : CheckState.Indeterminate));

		DataGridViewRow rval = _Grid.Rows[_Grid.Rows.Add(values)];
		rval.Tag = grant;
		return rval;
	}


	/// <summary>Raises <see cref="Changed"/>, unless the grid is being filled.</summary>
	private void _OnChanged()
	{
		if(!_Filling) { Changed?.Invoke(this, EventArgs.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the privileges have been changed.</summary>
	internal event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the page.</summary>
	internal CatalogEditorPage Page
	{
		get;
	}


	/// <summary>Gets or sets if the privileges cannot be changed.</summary>
	internal bool ReadOnly
	{
		get { return _Grid.ReadOnly; }
		set { _Grid.ReadOnly = value; _ButtonAdd.Enabled = _ButtonRemove.Enabled = (!value); }
	}


	/// <summary>Gets why the privileges cannot be applied, NULL if they are valid.</summary>
	internal string? Error
	{
		get { return GetPrivileges().GetError(); }
	}


	/// <summary>Gets the grid, for tests.</summary>
	internal DataGridView _GrantGrid
	{
		get { return _Grid; }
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

	/// <summary>Gets the privileges of the grid.</summary>
	/// <returns>Returns the privileges.</returns>
	internal PostgreSqlPrivileges GetPrivileges()
	{
		PostgreSqlPrivileges rval = _Shown.Clone();
		rval.Grants.Clear();
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			PostgreSqlGrant grant = new(_PostgreSqlEditors._GetText(i, _ROLE));
			for(int j = 0; j < rval.Available.Count; j++)
			{
				if(i.Cells[j + 1].Value is true) { grant.Privileges.Add(rval.Available[j]); }
			}

			object? option = i.Cells[_Grid.Columns.Count - 1].Value;
			if((option is CheckState.Checked) || (option is true)) { grant.GrantOptions.UnionWith(grant.Privileges); }
			else if((option is CheckState.Indeterminate) && (i.Tag is PostgreSqlGrant old)) { grant.GrantOptions.UnionWith(old.GrantOptions.Where(grant.Privileges.Contains)); }

			rval.Grants.Add(grant);
		}
		return rval;
	}


	/// <summary>Gets the GRANT and REVOKE statements.</summary>
	/// <param name="sqlName">Name of the object as it is written after the object type.</param>
	/// <param name="defaults">Determines if the object has its default privileges (<see cref="PostgreSqlPrivileges.GetDefault"/>),
	///                        for example because it is new or created again; the statements change them to those shown.</param>
	/// <returns>Returns the statements; none if the input is not valid or nothing has changed.</returns>
	internal IReadOnlyList<string> GetStatements(string sqlName, bool defaults = false)
	{
		PostgreSqlPrivileges privileges = GetPrivileges();
		if(ReadOnly || (privileges.GetError() is not null)) { return []; }

		return privileges.GetStatements((defaults ? (_Original ?? _Shown).GetDefault() : _Original), sqlName);
	}


	/// <summary>Reads the privileges again after the statements have been executed.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="sqlName">Name of the object as it is written after the object type.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	internal async Task ReloadAsync(ICatalog catalog, string sqlName, CancellationToken cancellationToken)
	{
		_Loaded = await PostgreSqlPrivileges.LoadByNameAsync(catalog, _Shown.ObjectType, sqlName, cancellationToken);
	}


	/// <summary>Shows the privileges read by <see cref="ReloadAsync"/>; the object is no longer new.</summary>
	internal void Applied()
	{
		_Original = (_Loaded ?? GetPrivileges());
		_Loaded = null;
		_Fill(_Original);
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


	/// <summary>Adds a row for a role that has no row yet, with the first privilege.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		HashSet<string> used = new(_Grid.Rows.Cast<DataGridViewRow>().Select(m => _PostgreSqlEditors._GetText(m, _ROLE)), StringComparer.Ordinal);
		PostgreSqlGrant grant = new(_Roles.FirstOrDefault(m => !used.Contains(m)) ?? string.Empty);
		grant.Privileges.Add(_Shown.Available[0]);

		DataGridViewRow row = _AddRow(grant);
		row.Tag = null;
		_PostgreSqlEditors._Edit(_Grid, row, _ROLE);
		_OnChanged();
	}


	/// <summary>Removes the selected row: the role loses all its privileges.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonRemove_Click(object? sender, EventArgs e)
	{
		if(_Grid.SelectedRows.Count == 0) { return; }

		_Grid.Rows.Remove(_Grid.SelectedRows[0]);
		_OnChanged();
	}
}
