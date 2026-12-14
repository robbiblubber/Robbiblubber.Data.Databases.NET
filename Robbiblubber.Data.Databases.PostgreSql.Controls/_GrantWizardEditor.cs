namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the grant wizard of a PostgreSQL schema (Grant Wizard…): it grants or revokes the same privileges
///          on many objects of the schema to or from many roles (<see cref="PostgreSqlGrantWizard"/>).</summary>
/// <remarks><para>The page "Objects" lists the tables, views, sequences, functions and procedures of the schema; the objects of the
///          folder the wizard has been opened from are selected. The page "Privileges" has the action (grant or revoke), the
///          roles and the privileges per object type; only the object types of the selected objects are enabled.</para>
///          <para>The dialog stays open after Apply, so more privileges can be granted; the explorer does not change.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _GrantWizardEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Wizard.</summary>
	private readonly PostgreSqlGrantWizard _Wizard;

	/// <summary>Objects; the first column selects them.</summary>
	private readonly DataGridView _GridObjects = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Select All" button.</summary>
	private readonly Button _ButtonAll = _PostgreSqlEditors._CreateButton();

	/// <summary>"Select None" button.</summary>
	private readonly Button _ButtonNone = _PostgreSqlEditors._CreateButton();

	/// <summary>Action: grant or revoke.</summary>
	private readonly ComboBox _ComboAction = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Roles.</summary>
	private readonly CheckedListBox _ListRoles = new() { CheckOnClick = true, IntegralHeight = false, Height = 120 };

	/// <summary>Check boxes of the privileges by object type.</summary>
	private readonly Dictionary<string, List<CheckBox>> _Privileges = [];

	/// <summary>Panels of the privileges by object type.</summary>
	private readonly Dictionary<string, FlowLayoutPanel> _Panels = [];

	/// <summary>Grant option: WITH GRANT OPTION, or only the grant option for REVOKE.</summary>
	private readonly CheckBox _CheckOption = new() { AutoSize = true };

	/// <summary>Number of the times the statements have been applied.</summary>
	private int _Applied = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="wizard">Wizard with the objects and roles of the schema.</param>
	/// <param name="kind">Kind of the objects that are selected, NULL for none.</param>
	internal _GrantWizardEditor(ICatalog catalog, PostgreSqlGrantWizard wizard, CatalogKind? kind)
	{
		ListCommands.Attach(_ListRoles);
		_Catalog = catalog;
		_Wizard = wizard;
		Title = "postgresql:grantwizard.title".LookUp("Grant Wizard: $name", ("name", wizard.Schema));

		_GridObjects.Columns.Add(_PostgreSqlEditors._CheckColumn(string.Empty, 12));
		_GridObjects.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:grantwizard.col.kind".LookUp("Type"), 40));
		_GridObjects.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:grantwizard.col.name".LookUp("Name"), 120));
		_GridObjects.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:grantwizard.col.owner".LookUp("Owner"), 50));
		for(int i = 1; i < _GridObjects.Columns.Count; i++) { _GridObjects.Columns[i].ReadOnly = true; }
		foreach(PostgreSqlGrantObject i in wizard.Objects)
		{
			int n = _GridObjects.Rows.Add(((kind is CatalogKind k) && (i.Kind == k)), i.Kind.Text, i.Name, i.Owner);
			_GridObjects.Rows[n].Tag = i;
		}
		_ButtonAll.Text = "postgresql:grantwizard.all".LookUp("Select &All");
		_ButtonNone.Text = "postgresql:grantwizard.none".LookUp("Select &None");

		CatalogEditorPage objects = new("postgresql:grantwizard.page.objects".LookUp("Objects"));
		objects.AddFill(_PostgreSqlEditors._CreateGridPanel(_GridObjects, _ButtonAll, _ButtonNone));

		_ComboAction.Items.AddRange(["postgresql:grantwizard.grant".LookUp("Grant"), "postgresql:grantwizard.revoke".LookUp("Revoke")]);
		_ComboAction.SelectedIndex = 0;
		foreach(string i in wizard.Roles) { _ListRoles.Items.Add(i); }

		CatalogEditorPage privileges = new("postgresql:grantwizard.page.privileges".LookUp("Privileges"));
		privileges.AddField("postgresql:grantwizard.action".LookUp("&Action:"), _ComboAction);
		privileges.AddField("postgresql:grantwizard.roles".LookUp("&Roles:"), _ListRoles, true);
		foreach((string type, string label) in new[] { ("TABLE", "postgresql:grantwizard.tables".LookUp("Tables and views:")),
													   ("SEQUENCE", "postgresql:grantwizard.sequences".LookUp("Sequences:")),
													   ("FUNCTION", "postgresql:grantwizard.functions".LookUp("Functions:")),
													   ("PROCEDURE", "postgresql:grantwizard.procedures".LookUp("Procedures:")) })
		{
			FlowLayoutPanel panel = new() { AutoSize = true, WrapContents = true, Margin = new Padding(0) };
			List<CheckBox> boxes = [];
			foreach(string i in wizard.Available[type])
			{
				CheckBox box = new() { Text = i, AutoSize = true, Margin = new Padding(0, 3, 12, 3), Tag = i };
				box.CheckedChanged += _Input_Changed;
				boxes.Add(box);
				panel.Controls.Add(box);
			}
			_Privileges[type] = boxes;
			_Panels[type] = privileges.AddField(label, panel);
		}
		privileges.AddRow(_CheckOption);
		Pages = [objects, privileges];

		_GridObjects.CurrentCellDirtyStateChanged += _GridObjects_CurrentCellDirtyStateChanged;
		_GridObjects.CellValueChanged += _GridObjects_CellValueChanged;
		_ButtonAll.Click += (s, e) => _SelectAll(true);
		_ButtonNone.Click += (s, e) => _SelectAll(false);
		_ComboAction.SelectedIndexChanged += _ComboAction_SelectedIndexChanged;
		_ListRoles.ItemCheck += _ListRoles_ItemCheck;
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


	/// <summary>Gets the list of the roles, for tests.</summary>
	internal CheckedListBox _Roles
	{
		get { return _ListRoles; }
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

	/// <summary>Gets the check box of a privilege.</summary>
	/// <param name="objectType">Object type, for example <c>TABLE</c>.</param>
	/// <param name="privilege">Privilege, for example <c>SELECT</c>.</param>
	/// <returns>Returns the check box.</returns>
	internal CheckBox _GetPrivilegeBox(string objectType, string privilege)
	{
		return _Privileges[objectType].Single(m => (string) m.Tag! == privilege);
	}


	/// <summary>Gets if the privileges of an object type are enabled, because one of the selected objects has that type.</summary>
	/// <param name="objectType">Object type.</param>
	/// <returns>Returns TRUE if the privileges are enabled.</returns>
	internal bool _IsEnabled(string objectType)
	{
		return _Panels[objectType].Enabled;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected objects.</summary>
	private List<PostgreSqlGrantObject> _SelectedObjects
	{
		get { return _GridObjects.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[0].Value is true).Select(m => (PostgreSqlGrantObject) m.Tag!).ToList(); }
	}


	/// <summary>Gets the selected roles.</summary>
	private List<string> _SelectedRoles
	{
		get { return _ListRoles.CheckedItems.Cast<string>().ToList(); }
	}


	/// <summary>Gets the selected privileges by object type.</summary>
	private Dictionary<string, IReadOnlyCollection<string>> _SelectedPrivileges
	{
		get { return _Privileges.ToDictionary(m => m.Key, m => (IReadOnlyCollection<string>) m.Value.Where(n => n.Checked).Select(n => (string) n.Tag!).ToList()); }
	}


	/// <summary>Gets if the privileges are revoked.</summary>
	private bool _Revoke
	{
		get { return (_ComboAction.SelectedIndex == 1); }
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


	/// <summary>Enables the privileges of the object types of the selected objects.</summary>
	private void _UpdatePanels()
	{
		HashSet<string> types = _SelectedObjects.Select(m => m.ObjectType).ToHashSet();
		foreach(KeyValuePair<string, FlowLayoutPanel> i in _Panels) { i.Value.Enabled = types.Contains(i.Key); }
	}


	/// <summary>Sets the text of the grant option for the action.</summary>
	private void _UpdateOption()
	{
		_CheckOption.Text = (_Revoke ? "postgresql:grantwizard.optiononly".LookUp("Only the &grant option")
									 : "postgresql:grantwizard.option".LookUp("With &grant option"));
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
		get { return _Wizard.GetError(_SelectedObjects, _SelectedRoles, _SelectedPrivileges, _Revoke, _CheckOption.Checked); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return ((Error is null) ? _Wizard.GetStatements(_SelectedObjects, _SelectedRoles, _SelectedPrivileges, _Revoke, _CheckOption.Checked) : []);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction.</remarks>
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


	/// <summary>A role has been checked or unchecked: the change is reported when the list has taken it.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ListRoles_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_ListRoles.IsHandleCreated) { _ListRoles.BeginInvoke(() => InputChanged?.Invoke(this, EventArgs.Empty)); }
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
