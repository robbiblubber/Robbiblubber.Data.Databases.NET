namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the privileges on an Oracle object (Privileges… of tables, views, materialized
///          views, sequences, PL/SQL units, types and directories).</summary>
/// <remarks><para>Each row is a user, a role or <c>PUBLIC</c> with a check box per privilege of the object type and the grant
///          option. The grant option is three-state: indeterminate keeps the grant option of each privilege as it is.</para>
///          <para>Privileges on columns are shown as a hint and are not changed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ObjectPrivilegesEditor: _DefinitionEditor<OracleObjectPrivileges>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the grantee.</summary>
	private const int _COL_GRANTEE = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Grid of the grants.</summary>
	private readonly DataGridView _Grid = _OracleEditors._CreateGrid();

	/// <summary>Column of the grantees.</summary>
	private readonly DataGridViewComboBoxColumn _ColumnGrantee;

	/// <summary>Grantees to choose from.</summary>
	private readonly string[] _Grantees;

	/// <summary>Privileges of the object type, in the order of the columns.</summary>
	private readonly IReadOnlyList<string> _Privileges;

	/// <summary>"Add" button.</summary>
	private readonly Button _ButtonAdd = _OracleEditors._CreateButton("oracle:privileges.add".LookUp("&Add"));

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = _OracleEditors._CreateButton("oracle:privileges.remove".LookUp("&Remove"));



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="grantees">Users and roles to choose from.</param>
	/// <param name="original">Privileges in the database.</param>
	internal _ObjectPrivilegesEditor(ICatalog catalog, IEnumerable<string> grantees, OracleObjectPrivileges original): base(catalog, null, OracleKinds.Object, original)
	{
		Title = "oracle:privileges.title".LookUp("Privileges: $name", ("name", original.Target));
		_Privileges = original.AvailablePrivileges;
		_Grantees = [OracleSecurity.PUBLIC, .. grantees.Where(m => (m != original.Owner) && (m != OracleSecurity.PUBLIC))];

		_ColumnGrantee = _OracleEditors._ComboColumn("oracle:privileges.grantee".LookUp("User or Role"), 30F, _Grantees);
		_Grid.Columns.Add(_ColumnGrantee);
		float weight = (55F / Math.Max(_Privileges.Count, 1));
		foreach(string i in _Privileges) { _Grid.Columns.Add(_OracleEditors._CheckColumn(i, weight)); }
		DataGridViewCheckBoxColumn option = _OracleEditors._CheckColumn("oracle:privileges.grantoption".LookUp("Grant Option"), 15F);
		option.ThreeState = true;
		_Grid.Columns.Add(option);

		CatalogEditorPage page = new("oracle:privileges.page".LookUp("Privileges"));
		page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
								Text = "oracle:privileges.hint".LookUp("Privileges of users and roles on $object. The owner $owner has all privileges.", ("object", original.Target), ("owner", original.Owner)) });
		page.AddFill(_OracleEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove));
		_OracleEditors._AddHint(page, "oracle:privileges.note".LookUp("The grant option allows granting the privilege to others; a shaded box keeps it as it is. Privileges granted by other users are revoked too."));
		if(original.ColumnGrants.Count > 0)
		{
			_OracleEditors._AddHint(page, "oracle:privileges.columns".LookUp("Privileges on columns (not changed here): $list", ("list", string.Join("; ", original.ColumnGrants))));
		}
		Pages = [page];

		_Show(original);
		_OracleEditors._WatchGrid(_Grid, _OnInputChanged);
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += (s, e) => { if(_Grid.SelectedRows.Count > 0) { _Grid.Rows.Remove(_Grid.SelectedRows[0]); } };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the owner, the name and the object type (<see cref="OracleObjectPrivileges.TABLE"/> and the others); NULL if
	///          the command is not available for the item.</returns>
	/// <remarks>Tables, views and materialized views, sequences, procedures, functions, packages and types of user schemas
	///          count, and the directories of the server.</remarks>
	internal static (string Owner, string Name, string ObjectType)? _GetTarget(ICatalogItem item)
	{
		if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return null; }
		if(item is OracleTableItem table)
		{
			string? type = ((table.Kind == CatalogKind.Table) ? OracleObjectPrivileges.TABLE : (table.Kind == CatalogKind.View) ? OracleObjectPrivileges.VIEW :
							(table.Kind == CatalogKind.MaterializedView) ? OracleObjectPrivileges.MATERIALIZED_VIEW : null);
			return (((type is not null) && _OracleEditors._IsUserObject(table, table.Kind)) ? (table.Owner, table.Name, type) : null);
		}
		if(item is OracleObjectItem { ObjectType: OracleObjectPrivileges.SEQUENCE or OracleObjectPrivileges.PROCEDURE or OracleObjectPrivileges.FUNCTION or
												  OracleObjectPrivileges.PACKAGE or OracleObjectPrivileges.TYPE } unit)
		{
			return (((unit.Parent is CatalogFolder) && _OracleEditors._IsUserObject(unit, unit.Kind)) ? (unit.Owner, unit.Name, unit.ObjectType) : null);
		}
		if((item is OracleDictionaryItem) && (item.Kind == OracleKinds.Directory)) { return ("SYS", item.Name, OracleObjectPrivileges.DIRECTORY); }
		return null;
	}


	/// <summary>Shows the editor for an object.</summary>
	/// <param name="item">Item of the object.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the item has no privileges.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem item, CatalogCommandContext context)
	{
		(string owner, string name, string type) = (_GetTarget(item) ?? throw new InvalidOperationException("The item has no object privileges."));
		OracleObjectPrivileges original = await OracleObjectPrivileges.LoadAsync(item.Catalog, owner, name, type, context.CancellationToken);
		List<string> grantees = [.. await OracleSecurity.GetUserNamesAsync(item.Catalog, context.CancellationToken), .. await OracleSecurity.GetRoleNamesAsync(item.Catalog, context.CancellationToken)];

		using _ObjectPrivilegesEditor editor = new(item.Catalog, grantees, original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid of the grants, for tests.</summary>
	internal DataGridView _GrantGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the "Add" button, for tests.</summary>
	internal Button _AddButton
	{
		get { return _ButtonAdd; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a row for a grantee.</summary>
	/// <param name="grantee">Grantee, empty for none.</param>
	/// <param name="grants">Grants of the grantee.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddRow(string grantee, IReadOnlyCollection<OracleObjectGrant> grants)
	{
		object[] values = new object[_Grid.Columns.Count];
		if(grantee.Length > 0) { _OracleEditors._AddItem(_ColumnGrantee, grantee); }
		values[_COL_GRANTEE] = ((grantee.Length == 0) ? null! : grantee);
		for(int i = 0; i < _Privileges.Count; i++) { values[i + 1] = grants.Any(m => m.Privilege == _Privileges[i]); }

		int options = grants.Count(m => m.Grantable);
		values[^1] = ((options == 0) ? CheckState.Unchecked : ((options == grants.Count) ? CheckState.Checked : CheckState.Indeterminate));
		return _Grid.Rows[_Grid.Rows.Add(values)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleObjectPrivileges definition)
	{
		_Grid.Rows.Clear();
		foreach(IGrouping<string, OracleObjectGrant> i in definition.Grants.GroupBy(m => m.Grantee)) { _AddRow(i.Key, i.ToList()); }
	}


	/// <inheritdoc/>
	protected override OracleObjectPrivileges _GetDefinition(out string? error)
	{
		error = null;
		OracleObjectPrivileges rval = _Original!.Clone();
		rval.Grants.Clear();
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			string grantee = _OracleEditors._GetText(i, _COL_GRANTEE);
			object? option = i.Cells[_Grid.Columns.Count - 1].Value;
			for(int j = 0; j < _Privileges.Count; j++)
			{
				if(i.Cells[j + 1].Value is not true) { continue; }
				if(rval.Grants.Any(m => (m.Grantee == grantee) && (m.Privilege == _Privileges[j]))) { continue; }

				bool grantable = ((option is CheckState.Checked or true) ||
								  ((option is CheckState.Indeterminate) && _Original.Grants.Any(m => (m.Grantee == grantee) && (m.Privilege == _Privileges[j]) && m.Grantable)));
				rval.Grants.Add(new OracleObjectGrant(grantee, _Privileges[j], grantable));
			}
		}
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleObjectPrivileges definition)
	{
		return definition.GetError();
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleObjectPrivileges definition)
	{
		return definition.GetStatements(_Original!);
	}


	/// <inheritdoc/>
	protected override async Task<OracleObjectPrivileges?> _LoadAsync(OracleObjectPrivileges definition, CancellationToken cancellationToken)
	{
		return await OracleObjectPrivileges.LoadAsync(_Catalog, definition.Owner, definition.Name, definition.ObjectType, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleObjectPrivileges definition)
	{
		return definition.Name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] ICatalogObjectEditor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Privileges do not change the explorer.</remarks>
	public override CatalogCommandResult GetResult()
	{
		return CatalogCommandResult.None;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a row for the first grantee that has none, with the first privilege.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		HashSet<string> used = _Grid.Rows.Cast<DataGridViewRow>().Select(m => _OracleEditors._GetText(m, _COL_GRANTEE)).ToHashSet(StringComparer.Ordinal);
		string grantee = (_Grantees.FirstOrDefault(m => !used.Contains(m)) ?? string.Empty);

		DataGridViewRow row = _AddRow(grantee, (_Privileges.Count == 0) ? [] : [new OracleObjectGrant(grantee, _Privileges[0])]);
		_OracleEditors._Edit(_Grid, row, _COL_GRANTEE);
	}
}
