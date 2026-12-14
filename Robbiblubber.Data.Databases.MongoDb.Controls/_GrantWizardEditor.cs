namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the grant wizard of MongoDB (<see cref="MongoDbGrantWizard"/>).</summary>
/// <remarks><para>The page "General" chooses what is granted or revoked: privileges on collections for roles, or roles for users.
///          "Collections" and "Actions" are used for privileges, "Users" for roles; the page "Roles" lists the roles of the
///          database for privileges and all roles that can be granted for users.</para>
///          <para>The dialog stays open after Apply, so more rights can be granted. On <c>$external</c>, only roles can be
///          granted to users.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _GrantWizardEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Wizard.</summary>
	private readonly MongoDbGrantWizard _Wizard;

	/// <summary>Privileges on collections for roles.</summary>
	private readonly RadioButton _RadioPrivileges = new() { AutoSize = true, Margin = new Padding(0, 3, 0, 3) };

	/// <summary>Roles for users.</summary>
	private readonly RadioButton _RadioRoles = new() { AutoSize = true, Margin = new Padding(0, 3, 0, 3) };

	/// <summary>Grant or revoke.</summary>
	private readonly ComboBox _ComboAction = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };

	/// <summary>Collections.</summary>
	private readonly DataGridView _GridCollections = _MongoDbEditors._CreateGrid();

	/// <summary>Page of the collections.</summary>
	private readonly CatalogEditorPage _PageCollections;

	/// <summary>Users.</summary>
	private readonly CheckedListBox _ListUsers;

	/// <summary>Page of the users.</summary>
	private readonly CatalogEditorPage _PageUsers;

	/// <summary>Roles of the database, for privileges.</summary>
	private readonly CheckedListBox _ListRoles;

	/// <summary>Roles that can be granted, for users.</summary>
	private readonly CheckedListBox _ListGrantRoles;

	/// <summary>Actions.</summary>
	private readonly CheckedListBox _ListActions;

	/// <summary>Page of the actions.</summary>
	private readonly CatalogEditorPage _PageActions;

	/// <summary>Number of successful applies.</summary>
	private int _Applied = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="wizard">Wizard.</param>
	/// <param name="roles">Determines if roles are granted to users, instead of privileges to roles.</param>
	/// <param name="collection">Collection that is selected, NULL for none.</param>
	internal _GrantWizardEditor(ICatalog catalog, MongoDbGrantWizard wizard, bool roles, string? collection)
	{
		_Catalog = catalog;
		_Wizard = wizard;
		Title = "mongodb:grant.title".LookUp("Grant Wizard: $name", ("name", wizard.Database));

		_RadioPrivileges.Text = "mongodb:grant.privileges".LookUp("&Privileges on collections for roles");
		_RadioRoles.Text = "mongodb:grant.roles".LookUp("&Roles for users");
		_ComboAction.Items.AddRange(["mongodb:grant.grant".LookUp("Grant"), "mongodb:grant.revoke".LookUp("Revoke")]);
		_ComboAction.SelectedIndex = 0;

		CatalogEditorPage general = new("mongodb:editor.page.general".LookUp("General"));
		FlowLayoutPanel mode = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
		mode.Controls.AddRange([_RadioPrivileges, _RadioRoles]);
		general.AddField("mongodb:grant.what".LookUp("Rights:"), mode);
		general.AddField("mongodb:grant.action".LookUp("&Action:"), _ComboAction);
		_MongoDbEditors._AddHint(general, "mongodb:grant.hint".LookUp("In MongoDB, privileges belong to roles; users get them through their roles. Revoking what a role or user does not have is no error."));

		_GridCollections.Columns.Add(_MongoDbEditors._CheckColumn(string.Empty, 12F));
		_GridCollections.Columns.Add(_MongoDbEditors._TextColumn("mongodb:grant.col.collection".LookUp("Collection"), 120F));
		_GridCollections.Columns[1].ReadOnly = true;
		int all = _GridCollections.Rows.Add(false, "mongodb:grant.allcollections".LookUp("(all collections)"));
		_GridCollections.Rows[all].Tag = string.Empty;
		foreach(string i in wizard.Collections)
		{
			int n = _GridCollections.Rows.Add((i == collection), i);
			_GridCollections.Rows[n].Tag = i;
		}
		Button buttonAll = _MongoDbEditors._CreateButton("mongodb:grant.selectall".LookUp("Select &All"));
		Button buttonNone = _MongoDbEditors._CreateButton("mongodb:grant.selectnone".LookUp("Select &None"));
		_PageCollections = new("mongodb:grant.page.collections".LookUp("Collections"));
		_PageCollections.AddFill(_MongoDbEditors._CreateGridPanel(_GridCollections, buttonAll, buttonNone));

		_ListUsers = _MongoDbEditors._CreateCheckedList(wizard.Users);
		_PageUsers = new("mongodb:grant.page.users".LookUp("Users"));
		_PageUsers.AddFill(_ListUsers);

		_ListRoles = _MongoDbEditors._CreateCheckedList(wizard.Roles);
		_ListGrantRoles = _MongoDbEditors._CreateCheckedList(wizard.AvailableRoles.Select(m => m.ToString()));
		CatalogEditorPage pageRoles = new("mongodb:grant.page.roles".LookUp("Roles"));
		Panel lists = new() { Margin = new Padding(0) };
		lists.Controls.AddRange([_ListRoles, _ListGrantRoles]);
		pageRoles.AddFill(lists);

		_ListActions = _MongoDbEditors._CreateCheckedList(MongoDbPrivilege.CollectionActions);
		_ListActions.MultiColumn = true;
		_ListActions.ColumnWidth = 190;
		Button buttonRead = _MongoDbEditors._CreateButton("mongodb:grant.read".LookUp("&Read"));
		Button buttonWrite = _MongoDbEditors._CreateButton("mongodb:grant.write".LookUp("Read and &Write"));
		Button buttonClear = _MongoDbEditors._CreateButton("mongodb:grant.clear".LookUp("&Clear"));
		_PageActions = new("mongodb:grant.page.actions".LookUp("Actions"));
		FlowLayoutPanel presets = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 6) };
		foreach(Button i in new[] { buttonRead, buttonWrite, buttonClear }) { i.Margin = new Padding(0, 0, 6, 0); presets.Controls.Add(i); }
		_PageActions.AddRow(presets);
		_PageActions.AddFill(_ListActions);

		Pages = [general, _PageCollections, _PageUsers, pageRoles, _PageActions];

		((roles || wizard.IsExternal) ? _RadioRoles : _RadioPrivileges).Checked = true;
		_RadioPrivileges.Enabled = (!wizard.IsExternal);
		_UpdateMode();

		_RadioPrivileges.CheckedChanged += (s, e) => { _UpdateMode(); _OnInputChanged(); };
		_ComboAction.SelectedIndexChanged += (s, e) => _OnInputChanged();
		_MongoDbEditors._WatchGrid(_GridCollections, _OnInputChanged);
		foreach(CheckedListBox i in new[] { _ListUsers, _ListRoles, _ListGrantRoles, _ListActions }) { _MongoDbEditors._WatchList(i, _OnInputChanged); }
		buttonAll.Click += (s, e) => _SelectAll(true);
		buttonNone.Click += (s, e) => _SelectAll(false);
		buttonRead.Click += (s, e) => _SetActions(MongoDbPrivilege.ReadActions);
		buttonWrite.Click += (s, e) => _SetActions([.. MongoDbPrivilege.ReadActions, .. MongoDbPrivilege.WriteActions]);
		buttonClear.Click += (s, e) => _SetActions([]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the button for roles for users, for tests.</summary>
	internal RadioButton _RolesMode
	{
		get { return _RadioRoles; }
	}


	/// <summary>Gets the action, for tests.</summary>
	internal ComboBox _Action
	{
		get { return _ComboAction; }
	}


	/// <summary>Gets the grid of the collections, for tests.</summary>
	internal DataGridView _Collections
	{
		get { return _GridCollections; }
	}


	/// <summary>Gets the list of the users, for tests.</summary>
	internal CheckedListBox _Users
	{
		get { return _ListUsers; }
	}


	/// <summary>Gets the list of the roles of the database, for tests.</summary>
	internal CheckedListBox _Roles
	{
		get { return _ListRoles; }
	}


	/// <summary>Gets the list of the roles that can be granted, for tests.</summary>
	internal CheckedListBox _GrantRoles
	{
		get { return _ListGrantRoles; }
	}


	/// <summary>Gets the list of the actions, for tests.</summary>
	internal CheckedListBox _Actions
	{
		get { return _ListActions; }
	}


	/// <summary>Gets the number of successful applies.</summary>
	internal int _AppliedCount
	{
		get { return _Applied; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if roles are granted to users.</summary>
	private bool _IsRoles
	{
		get { return _RadioRoles.Checked; }
	}


	/// <summary>Gets if the rights are revoked.</summary>
	private bool _IsRevoke
	{
		get { return (_ComboAction.SelectedIndex == 1); }
	}


	/// <summary>Gets the selected collections; the empty name stands for all collections.</summary>
	private List<string> _SelectedCollections
	{
		get { return _GridCollections.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[0].Value is true).Select(m => (string) m.Tag!).ToList(); }
	}


	/// <summary>Gets the selected roles for users.</summary>
	private List<MongoDbRoleReference> _SelectedGrantRoles
	{
		get { return _MongoDbEditors._GetChecked(_ListGrantRoles).Select(m => MongoDbRoleReference.Parse(m, _Wizard.Database)).OfType<MongoDbRoleReference>().ToList(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises <see cref="InputChanged"/>.</summary>
	private void _OnInputChanged()
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Enables the pages of the chosen rights.</summary>
	private void _UpdateMode()
	{
		_PageCollections.Enabled = _PageActions.Enabled = _ListRoles.Visible = (!_IsRoles);
		_PageUsers.Enabled = _ListGrantRoles.Visible = _IsRoles;
	}


	/// <summary>Selects all collections or none.</summary>
	/// <param name="value">TRUE for all, FALSE for none.</param>
	private void _SelectAll(bool value)
	{
		_GridCollections.EndEdit();
		foreach(DataGridViewRow i in _GridCollections.Rows) { i.Cells[0].Value = (value && ((string) i.Tag! != string.Empty)); }
		_OnInputChanged();
	}


	/// <summary>Checks actions and unchecks the others.</summary>
	/// <param name="actions">Actions.</param>
	private void _SetActions(IEnumerable<string> actions)
	{
		_MongoDbEditors._SetChecked(_ListActions, actions);
		_OnInputChanged();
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
		get
		{
			if(_IsRoles) { return _Wizard.GetRolesError(_MongoDbEditors._GetChecked(_ListUsers), _SelectedGrantRoles); }
			return _Wizard.GetPrivilegesError(_SelectedCollections, _MongoDbEditors._GetChecked(_ListRoles), _MongoDbEditors._GetChecked(_ListActions));
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		if(Error is not null) { return []; }
		if(_IsRoles) { return _Wizard.GetRolesStatements(_MongoDbEditors._GetChecked(_ListUsers), _SelectedGrantRoles, _IsRevoke); }
		return _Wizard.GetPrivilegesStatements(_SelectedCollections, _MongoDbEditors._GetChecked(_ListRoles), _MongoDbEditors._GetChecked(_ListActions), _IsRevoke);
	}


	/// <inheritdoc/>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Applied++;
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return CatalogCommandResult.None;
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}
}
