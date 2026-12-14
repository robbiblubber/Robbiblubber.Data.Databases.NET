namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the grant wizard of Oracle schemas (<see cref="OracleGrantWizard"/>).</summary>
/// <remarks><para>Pages: "Objects" with the tables, views, materialized views, sequences, PL/SQL units and types of the schema;
///          "Privileges" with grant or revoke, the users and roles and the privileges. A privilege is only granted on the
///          selected objects whose type has it.</para>
///          <para>The dialog can apply more than once; the grants of the objects are read again after each run, so revoking
///          only touches privileges the grantees have.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _GrantWizardEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the check box.</summary>
	private const int _COL_SELECTED = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Wizard.</summary>
	private OracleGrantWizard _Wizard;

	/// <summary>Wizard read again after the statements have been executed, NULL if none.</summary>
	private OracleGrantWizard? _Loaded = null;

	/// <summary>Grid of the objects.</summary>
	private readonly DataGridView _GridObjects = _OracleEditors._CreateGrid();

	/// <summary>"Select All" button.</summary>
	private readonly Button _ButtonAll = _OracleEditors._CreateButton("oracle:grantwizard.all".LookUp("Select &All"));

	/// <summary>"Select None" button.</summary>
	private readonly Button _ButtonNone = _OracleEditors._CreateButton("oracle:grantwizard.none".LookUp("Select &None"));

	/// <summary>Grant or revoke.</summary>
	private readonly ComboBox _ComboAction = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Users and roles.</summary>
	private readonly CheckedListBox _ListGrantees = new() { CheckOnClick = true, IntegralHeight = false, Height = 140 };

	/// <summary>Check boxes of the privileges.</summary>
	private readonly List<CheckBox> _Privileges = [];

	/// <summary>"With grant option" check box.</summary>
	private readonly CheckBox _CheckOption = new() { AutoSize = true };

	/// <summary>Number of runs, for tests.</summary>
	private int _Applied = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="wizard">Wizard.</param>
	/// <param name="grantees">Users and roles to choose from.</param>
	/// <param name="objectType">Object type whose objects are selected, NULL for none.</param>
	internal _GrantWizardEditor(ICatalog catalog, OracleGrantWizard wizard, IEnumerable<string> grantees, string? objectType)
	{
		ListCommands.Attach(_ListGrantees);
		_Catalog = catalog;
		_Wizard = wizard;
		Title = "oracle:grantwizard.title".LookUp("Grant Wizard: $name", ("name", wizard.Owner));

		_GridObjects.Columns.Add(_OracleEditors._CheckColumn(string.Empty, 8F));
		_GridObjects.Columns.Add(_OracleEditors._TextColumn("oracle:grantwizard.column.type".LookUp("Type"), 27F));
		_GridObjects.Columns.Add(_OracleEditors._TextColumn("oracle:grantwizard.column.name".LookUp("Name"), 65F));
		for(int i = 1; i < _GridObjects.Columns.Count; i++) { _GridObjects.Columns[i].ReadOnly = true; }
		_GridObjects.AllowUserToAddRows = _GridObjects.AllowUserToDeleteRows = false;
		foreach(OracleGrantWizardObject i in wizard.Objects)
		{
			_GridObjects.Rows[_GridObjects.Rows.Add((i.ObjectType == objectType), i.ObjectType, i.Name)].Tag = i;
		}
		CatalogEditorPage objects = new("oracle:grantwizard.page.objects".LookUp("Objects"));
		objects.AddFill(_OracleEditors._CreateGridPanel(_GridObjects, _ButtonAll, _ButtonNone));

		_ComboAction.Items.AddRange(["oracle:grantwizard.grant".LookUp("Grant"), "oracle:grantwizard.revoke".LookUp("Revoke")]);
		_ComboAction.SelectedIndex = 0;
		_ListGrantees.Items.Add(OracleSecurity.PUBLIC);
		foreach(string i in grantees.Where(m => (m != wizard.Owner) && (m != OracleSecurity.PUBLIC)).Distinct()) { _ListGrantees.Items.Add(i); }

		FlowLayoutPanel panel = new() { AutoSize = true, WrapContents = true, Margin = new Padding(0), MaximumSize = new Size(440, 0) };
		foreach(string i in OracleGrantWizard.ObjectTypes.SelectMany(OracleObjectPrivileges.GetPrivileges).Distinct())
		{
			CheckBox box = new() { Text = i, AutoSize = true, Margin = new Padding(0, 3, 12, 3), Tag = i };
			box.CheckedChanged += _Input_Changed;
			_Privileges.Add(box);
			panel.Controls.Add(box);
		}

		CatalogEditorPage privileges = new("oracle:grantwizard.page.privileges".LookUp("Privileges"));
		privileges.AddField("oracle:grantwizard.action".LookUp("&Action:"), _ComboAction);
		privileges.AddField("oracle:grantwizard.grantees".LookUp("&Users and roles:"), _ListGrantees, true);
		privileges.AddField("oracle:grantwizard.privileges".LookUp("&Privileges:"), panel);
		privileges.AddRow(_CheckOption);
		_OracleEditors._AddHint(privileges, "oracle:grantwizard.hint".LookUp("A privilege is only granted on the selected objects that have it, for example EXECUTE on procedures, functions, packages and types."));
		_CheckOption.Text = "oracle:grantwizard.option".LookUp("With &grant option");
		Pages = [objects, privileges];

		_OracleEditors._WatchGrid(_GridObjects, _OnObjectsChanged);
		_ButtonAll.Click += (s, e) => _SelectAll(true);
		_ButtonNone.Click += (s, e) => _SelectAll(false);
		_ComboAction.SelectedIndexChanged += _ComboAction_SelectedIndexChanged;
		_ListGrantees.ItemCheck += _ListGrantees_ItemCheck;
		_CheckOption.CheckedChanged += _Input_Changed;
		_UpdatePrivileges();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema and the selected object type of an item.</summary>
	/// <param name="item">Item: a user schema or one of its folders.</param>
	/// <returns>Returns the schema and the object type of the folder (NULL for the schema itself); NULL if the command is not
	///          available for the item.</returns>
	internal static (OracleSchemaItem Schema, string? ObjectType)? _GetTarget(ICatalogItem item)
	{
		if(item is OracleSchemaItem schema) { return (_EditorCommand._IsUserSchema(schema) ? (schema, null) : null); }
		if((item is CatalogFolder folder) && (_GetObjectType(folder.ContentKind) is string type) && (_OracleEditors._GetSchema(item, folder.ContentKind) is OracleSchemaItem owner))
		{
			return (owner, type);
		}
		return null;
	}


	/// <summary>Shows the wizard.</summary>
	/// <param name="item">Schema or one of its folders.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _ShowAsync(ICatalogItem item, CatalogCommandContext context)
	{
		if(_GetTarget(item) is not { } target) { return CatalogCommandResult.None; }

		OracleGrantWizard wizard = await OracleGrantWizard.LoadAsync(item.Catalog, target.Schema.Name, context.CancellationToken);
		List<string> grantees = [.. await OracleSecurity.GetUserNamesAsync(item.Catalog, context.CancellationToken), .. await OracleSecurity.GetRoleNamesAsync(item.Catalog, context.CancellationToken)];

		using _GrantWizardEditor editor = new(item.Catalog, wizard, grantees, target.ObjectType);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid of the objects, for tests.</summary>
	internal DataGridView _Objects
	{
		get { return _GridObjects; }
	}


	/// <summary>Gets the list of users and roles, for tests.</summary>
	internal CheckedListBox _Grantees
	{
		get { return _ListGrantees; }
	}


	/// <summary>Gets the box of the action, for tests.</summary>
	internal ComboBox _Action
	{
		get { return _ComboAction; }
	}


	/// <summary>Gets the "With grant option" check box, for tests.</summary>
	internal CheckBox _GrantOption
	{
		get { return _CheckOption; }
	}


	/// <summary>Gets the number of runs, for tests.</summary>
	internal int _AppliedCount
	{
		get { return _Applied; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the check box of a privilege, for tests.</summary>
	/// <param name="privilege">Privilege.</param>
	/// <returns>Returns the check box.</returns>
	internal CheckBox _GetPrivilegeBox(string privilege)
	{
		return _Privileges.Single(m => (string) m.Tag! == privilege);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type of the objects of a folder.</summary>
	/// <param name="kind">Content kind of the folder.</param>
	/// <returns>Returns the object type, NULL if the wizard has no objects of the kind.</returns>
	private static string? _GetObjectType(CatalogKind kind)
	{
		if(kind == CatalogKind.Table) { return OracleObjectPrivileges.TABLE; }
		if(kind == CatalogKind.View) { return OracleObjectPrivileges.VIEW; }
		if(kind == CatalogKind.MaterializedView) { return OracleObjectPrivileges.MATERIALIZED_VIEW; }
		if(kind == CatalogKind.Sequence) { return OracleObjectPrivileges.SEQUENCE; }
		if(kind == CatalogKind.Procedure) { return OracleObjectPrivileges.PROCEDURE; }
		if(kind == CatalogKind.Function) { return OracleObjectPrivileges.FUNCTION; }
		if(kind == CatalogKind.Package) { return OracleObjectPrivileges.PACKAGE; }
		if(kind == CatalogKind.UserDefinedType) { return OracleObjectPrivileges.TYPE; }
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the privileges are revoked.</summary>
	private bool _Revoke
	{
		get { return (_ComboAction.SelectedIndex == 1); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Passes the input to the wizard.</summary>
	/// <returns>Returns the wizard.</returns>
	private OracleGrantWizard _Update()
	{
		foreach(DataGridViewRow i in _GridObjects.Rows) { ((OracleGrantWizardObject) i.Tag!).IsSelected = (i.Cells[_COL_SELECTED].Value is true); }
		_Wizard.Grantees.Clear();
		_Wizard.Grantees.AddRange(_ListGrantees.CheckedItems.Cast<string>());
		_Wizard.Privileges.Clear();
		_Wizard.Privileges.UnionWith(_Privileges.Where(m => m.Checked && m.Enabled).Select(m => (string) m.Tag!));
		_Wizard.Revoke = _Revoke;
		_Wizard.GrantOption = ((!_Revoke) && _CheckOption.Checked);
		return _Wizard;
	}


	/// <summary>Enables the privileges that apply to the selected objects.</summary>
	private void _UpdatePrivileges()
	{
		HashSet<string> available = _GridObjects.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[_COL_SELECTED].Value is true)
												.SelectMany(m => OracleObjectPrivileges.GetPrivileges(((OracleGrantWizardObject) m.Tag!).ObjectType)).ToHashSet(StringComparer.Ordinal);
		foreach(CheckBox i in _Privileges) { i.Enabled = available.Contains((string) i.Tag!); }
	}


	/// <summary>Selects all objects or none.</summary>
	/// <param name="value">Determines if the objects are selected.</param>
	private void _SelectAll(bool value)
	{
		_GridObjects.EndEdit();
		foreach(DataGridViewRow i in _GridObjects.Rows) { i.Cells[_COL_SELECTED].Value = value; }
		_OnObjectsChanged();
	}


	/// <summary>Is called when the selection of the objects has changed.</summary>
	private void _OnObjectsChanged()
	{
		_UpdatePrivileges();
		InputChanged?.Invoke(this, EventArgs.Empty);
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
		get { return _Update().GetError(); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		OracleGrantWizard wizard = _Update();
		return ((wizard.GetError() is null) ? wizard.GetStatements() : []);
	}


	/// <inheritdoc/>
	/// <remarks>The objects are read again, with their grants.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await OracleGrantWizard.LoadAsync(_Catalog, _Wizard.Owner, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>The selection stays; objects that no longer exist are removed from the list.</remarks>
	public void Applied()
	{
		_Applied++;
		if(_Loaded is null) { return; }

		Dictionary<string, OracleGrantWizardObject> loaded = _Loaded.Objects.ToDictionary(m => m.ObjectType + "\0" + m.Name, StringComparer.Ordinal);
		foreach(DataGridViewRow i in _GridObjects.Rows.Cast<DataGridViewRow>().ToList())
		{
			OracleGrantWizardObject old = (OracleGrantWizardObject) i.Tag!;
			if(loaded.TryGetValue(old.ObjectType + "\0" + old.Name, out OracleGrantWizardObject? current)) { i.Tag = current; }
			else { _GridObjects.Rows.Remove(i); }
		}
		_Wizard = _Loaded;
		_Loaded = null;
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	/// <remarks>Privileges do not change the explorer.</remarks>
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

	/// <summary>Reports a change of the input.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Reports a change of the grantees after the check has been applied.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ListGrantees_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_ListGrantees.IsHandleCreated) { _ListGrantees.BeginInvoke(() => InputChanged?.Invoke(this, EventArgs.Empty)); }
	}


	/// <summary>Disables the grant option for revoking; Oracle revokes the privileges with it.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboAction_SelectedIndexChanged(object? sender, EventArgs e)
	{
		_CheckOption.Enabled = (!_Revoke);
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
