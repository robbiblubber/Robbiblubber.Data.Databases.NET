namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the grant wizard of a SQL Server schema (Grant Wizard…): it grants, denies or revokes the same
///          permissions on many objects of the schema for many users and roles (<see cref="SqlServerGrantWizard"/>).</summary>
/// <remarks><para>The page "Objects" lists the tables, views, functions, procedures, sequences and synonyms of the schema; the
///          objects of the folder the wizard has been opened from are selected. The page "Users and Roles" has the action (grant,
///          deny or revoke), the users and roles and the grant option; the page "Permissions" the permissions per object type, where
///          only the object types of the selected objects are enabled.</para>
///          <para>The dialog stays open after Apply, so more permissions can be applied; the explorer does not change.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _GrantWizardEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Wizard.</summary>
	private readonly SqlServerGrantWizard _Wizard;

	/// <summary>Objects; the first column selects them.</summary>
	private readonly DataGridView _GridObjects = _SqlServerEditors._CreateGrid();

	/// <summary>"Select All" button.</summary>
	private readonly Button _ButtonAll;

	/// <summary>"Select None" button.</summary>
	private readonly Button _ButtonNone;

	/// <summary>Action: grant, deny or revoke.</summary>
	private readonly ComboBox _ComboAction = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Users and roles.</summary>
	private readonly CheckedListBox _ListPrincipals;

	/// <summary>Check boxes of the permissions by object type.</summary>
	private readonly Dictionary<string, List<CheckBox>> _Permissions = [];

	/// <summary>Panels of the permissions by object type.</summary>
	private readonly Dictionary<string, FlowLayoutPanel> _Panels = [];

	/// <summary>Grant option: WITH GRANT OPTION, or only the grant option for REVOKE.</summary>
	private readonly CheckBox _CheckOption = new() { AutoSize = true };

	/// <summary>Number of the times the statements have been applied.</summary>
	private int _Applied = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="wizard">Wizard with the objects, users and roles of the schema.</param>
	/// <param name="kind">Kind of the objects that are selected, NULL for none.</param>
	internal _GrantWizardEditor(ICatalog catalog, SqlServerGrantWizard wizard, CatalogKind? kind)
	{
		_Catalog = catalog;
		_Wizard = wizard;
		Title = "sqlserver:grantwizard.title".LookUp("Grant Wizard: $name", ("name", wizard.Schema));

		_GridObjects.Columns.Add(_SqlServerEditors._CheckColumn(string.Empty, 12F));
		_GridObjects.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:grantwizard.col.kind".LookUp("Type"), 40F));
		_GridObjects.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:grantwizard.col.name".LookUp("Name"), 120F));
		for(int i = 1; i < _GridObjects.Columns.Count; i++) { _GridObjects.Columns[i].ReadOnly = true; }
		foreach(SqlServerGrantObject i in wizard.Objects)
		{
			int n = _GridObjects.Rows.Add(((kind is CatalogKind k) && (i.Kind == k)), i.Kind.Text, i.Name);
			_GridObjects.Rows[n].Tag = i;
		}
		_ButtonAll = _SqlServerEditors._CreateButton("sqlserver:grantwizard.all".LookUp("Select &All"));
		_ButtonNone = _SqlServerEditors._CreateButton("sqlserver:grantwizard.none".LookUp("Select &None"));

		CatalogEditorPage objects = new("sqlserver:grantwizard.page.objects".LookUp("Objects"));
		objects.AddFill(_SqlServerEditors._CreateGridPanel(_GridObjects, _ButtonAll, _ButtonNone));

		_ComboAction.Items.AddRange(["sqlserver:grantwizard.grant".LookUp("Grant"), "sqlserver:grantwizard.deny".LookUp("Deny"), "sqlserver:grantwizard.revoke".LookUp("Revoke")]);
		_ComboAction.SelectedIndex = 0;
		_ListPrincipals = _SqlServerEditors._CreateCheckedList(wizard.Principals);

		CatalogEditorPage principals = new("sqlserver:grantwizard.page.principals".LookUp("Users and Roles"));
		principals.AddField("sqlserver:grantwizard.action".LookUp("&Action:"), _ComboAction);
		principals.AddField("sqlserver:grantwizard.principals".LookUp("&Users and roles:"), _ListPrincipals, true);
		principals.AddRow(_CheckOption);

		CatalogEditorPage permissions = new("sqlserver:grantwizard.page.permissions".LookUp("Permissions"));
		foreach((string type, string label) in new[] { (SqlServerGrantWizard.TABLE, "sqlserver:grantwizard.tables".LookUp("Tables and views:")),
													   (SqlServerGrantWizard.TABLE_FUNCTION, "sqlserver:grantwizard.tablefunctions".LookUp("Table-valued functions:")),
													   (SqlServerGrantWizard.ROUTINE, "sqlserver:grantwizard.routines".LookUp("Procedures and scalar functions:")),
													   (SqlServerGrantWizard.SEQUENCE, "sqlserver:grantwizard.sequences".LookUp("Sequences:")),
													   (SqlServerGrantWizard.SYNONYM, "sqlserver:grantwizard.synonyms".LookUp("Synonyms:")) })
		{
			FlowLayoutPanel panel = new() { AutoSize = true, WrapContents = true, Margin = new Padding(0), MaximumSize = new Size(460, 0) };
			List<CheckBox> boxes = [];
			foreach(string i in SqlServerGrantWizard.Available[type])
			{
				CheckBox box = new() { Text = i, AutoSize = true, Margin = new Padding(0, 3, 12, 3), Tag = i };
				box.CheckedChanged += _Input_Changed;
				boxes.Add(box);
				panel.Controls.Add(box);
			}
			_Permissions[type] = boxes;
			_Panels[type] = permissions.AddField(label, panel);
		}
		Pages = [objects, principals, permissions];

		_GridObjects.CurrentCellDirtyStateChanged += _GridObjects_CurrentCellDirtyStateChanged;
		_GridObjects.CellValueChanged += _GridObjects_CellValueChanged;
		_ButtonAll.Click += (s, e) => _SelectAll(true);
		_ButtonNone.Click += (s, e) => _SelectAll(false);
		_ComboAction.SelectedIndexChanged += _ComboAction_SelectedIndexChanged;
		_SqlServerEditors._WatchList(_ListPrincipals, () => InputChanged?.Invoke(this, EventArgs.Empty));
		_CheckOption.CheckedChanged += _Input_Changed;

		_UpdateOption();
		_UpdatePanels();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid of the objects, for tests.</summary>
	internal DataGridView _Objects
	{
		get { return _GridObjects; }
	}


	/// <summary>Gets the list of the users and roles, for tests.</summary>
	internal CheckedListBox _Principals
	{
		get { return _ListPrincipals; }
	}


	/// <summary>Gets the action box, for tests.</summary>
	internal ComboBox _Action
	{
		get { return _ComboAction; }
	}


	/// <summary>Gets the grant option box, for tests.</summary>
	internal CheckBox _GrantOption
	{
		get { return _CheckOption; }
	}


	/// <summary>Gets the number of the times the statements have been applied, for tests.</summary>
	internal int _AppliedCount
	{
		get { return _Applied; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the check box of a permission.</summary>
	/// <param name="objectType">Object type, for example <see cref="SqlServerGrantWizard.TABLE"/>.</param>
	/// <param name="permission">Permission, for example <c>SELECT</c>.</param>
	/// <returns>Returns the check box.</returns>
	internal CheckBox _GetPermissionBox(string objectType, string permission)
	{
		return _Permissions[objectType].Single(m => (string) m.Tag! == permission);
	}


	/// <summary>Gets if the permissions of an object type are enabled, because one of the selected objects has that type.</summary>
	/// <param name="objectType">Object type.</param>
	/// <returns>Returns TRUE if the permissions are enabled.</returns>
	internal bool _IsEnabled(string objectType)
	{
		return _Panels[objectType].Enabled;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected objects.</summary>
	private List<SqlServerGrantObject> _SelectedObjects
	{
		get { return _GridObjects.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[0].Value is true).Select(m => (SqlServerGrantObject) m.Tag!).ToList(); }
	}


	/// <summary>Gets the selected permissions by object type.</summary>
	private Dictionary<string, IReadOnlyCollection<string>> _SelectedPermissions
	{
		get { return _Permissions.ToDictionary(m => m.Key, m => (IReadOnlyCollection<string>) m.Value.Where(n => n.Checked).Select(n => (string) n.Tag!).ToList()); }
	}


	/// <summary>Gets the action.</summary>
	private string _ActionKeyword
	{
		get
		{
			return _ComboAction.SelectedIndex switch
			{
				1 => SqlServerGrantWizard.DENY,
				2 => SqlServerGrantWizard.REVOKE,
				_ => SqlServerGrantWizard.GRANT
			};
		}
	}


	/// <summary>Gets if the grant option is used: only for GRANT and REVOKE.</summary>
	private bool _Option
	{
		get { return (_CheckOption.Checked && (_ActionKeyword != SqlServerGrantWizard.DENY)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Selects all objects or none.</summary>
	/// <param name="value">Determines if the objects are selected.</param>
	private void _SelectAll(bool value)
	{
		_GridObjects.EndEdit();
		foreach(DataGridViewRow i in _GridObjects.Rows) { i.Cells[0].Value = value; }
		_UpdatePanels();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Enables the permissions of the object types of the selected objects.</summary>
	private void _UpdatePanels()
	{
		HashSet<string> types = _SelectedObjects.Select(m => m.ObjectType).ToHashSet();
		foreach(KeyValuePair<string, FlowLayoutPanel> i in _Panels) { i.Value.Enabled = types.Contains(i.Key); }
	}


	/// <summary>Sets the text of the grant option for the action; DENY has none.</summary>
	private void _UpdateOption()
	{
		_CheckOption.Text = ((_ActionKeyword == SqlServerGrantWizard.REVOKE) ? "sqlserver:grantwizard.optiononly".LookUp("Only the &grant option")
																				: "sqlserver:grantwizard.option".LookUp("With &grant option"));
		_CheckOption.Enabled = (_ActionKeyword != SqlServerGrantWizard.DENY);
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
		get { return _Wizard.GetError(_SelectedObjects, _SqlServerEditors._GetChecked(_ListPrincipals), _SelectedPermissions, _ActionKeyword, _Option); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return ((Error is null) ? _Wizard.GetStatements(_SelectedObjects, _SqlServerEditors._GetChecked(_ListPrincipals), _SelectedPermissions, _ActionKeyword, _Option) : []);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction, in the database of the schema.</remarks>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return SqlServerDefinitions.ExecuteAsync(_Catalog, _Wizard.Database, statements, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Applied++;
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

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>A check box of the objects has been clicked: the change is committed at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridObjects_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if(_GridObjects.IsCurrentCellDirty && (_GridObjects.CurrentCell?.ColumnIndex == 0)) { _GridObjects.CommitEdit(DataGridViewDataErrorContexts.Commit); }
	}


	/// <summary>An object has been selected or deselected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridObjects_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(e.ColumnIndex != 0) { return; }

		_UpdatePanels();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>The action has changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboAction_SelectedIndexChanged(object? sender, EventArgs e)
	{
		_UpdateOption();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
