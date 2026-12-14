namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of MongoDB roles (<see cref="MongoDbRoleDefinition"/>).</summary>
/// <remarks><para>The page "Privileges" lists the privileges: the type of the resource, the database and collection (empty for
///          all), and the actions. The actions of the selected privilege are checked in the list below; actions the list does not
///          know are kept in the field. "Inherits" lists the roles the role inherits from, "Effective Privileges" shows the
///          privileges with those of the inherited roles, as the server has read them.</para>
///          <para>Built-in roles are shown read-only. Roles cannot be renamed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RoleEditor: _DefinitionEditor<MongoDbRoleDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the type of the resource.</summary>
	private const int _COL_TYPE = 0;

	/// <summary>Column of the database.</summary>
	private const int _COL_DATABASE = 1;

	/// <summary>Column of the collection.</summary>
	private const int _COL_COLLECTION = 2;

	/// <summary>Column of the actions.</summary>
	private const int _COL_ACTIONS = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Template with the roles and collections of the database.</summary>
	private readonly MongoDbRoleDefinition _Template;

	/// <summary>Texts of the types of resources, by <see cref="MongoDbResourceType"/>.</summary>
	private readonly string[] _Types;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Privileges.</summary>
	private readonly DataGridView _GridPrivileges = _MongoDbEditors._CreateGrid();

	/// <summary>Actions of the selected privilege.</summary>
	private readonly CheckedListBox _ListActions;

	/// <summary>"Add" button of the privileges.</summary>
	private readonly Button _ButtonAdd;

	/// <summary>"Remove" button of the privileges.</summary>
	private readonly Button _ButtonRemove;

	/// <summary>Roles the role inherits from.</summary>
	private readonly CheckedListBox _ListRoles;

	/// <summary>Effective privileges.</summary>
	private readonly DataGridView _GridEffective = _MongoDbEditors._CreateGrid();

	/// <summary>Authentication restrictions.</summary>
	private readonly SqlEditor _Restrictions;

	/// <summary>Determines if the list of actions is being filled.</summary>
	private bool _FillingActions = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder of the roles, NULL if it is not known.</param>
	/// <param name="template">Template of a new role, or the definition of an existing role.</param>
	/// <param name="isNew">Determines if a role is created.</param>
	/// <param name="context">Context of the command, NULL for tests.</param>
	internal _RoleEditor(ICatalog catalog, CatalogFolder? folder, MongoDbRoleDefinition template, bool isNew, CatalogCommandContext? context):
						 base(catalog, template.Database, folder, CatalogKind.Role, (isNew ? null : template))
	{
		_Template = template;
		_Types = ["mongodb:privilege.type.collection".LookUp("Collection"), "mongodb:privilege.type.cluster".LookUp("Cluster"),
				  "mongodb:privilege.type.any".LookUp("Any resource")];
		_ListActions = _MongoDbEditors._CreateCheckedList(MongoDbPrivilege.CollectionActions);
		_ListActions.MultiColumn = true;
		_ListActions.ColumnWidth = 190;
		_ListRoles = _MongoDbEditors._CreateCheckedList(template.AvailableRoles);
		_Restrictions = _MongoDbEditors._CreateShellEditor(context);
		_ButtonAdd = _MongoDbEditors._CreateButton("mongodb:role.add".LookUp("&Add"));
		_ButtonRemove = _MongoDbEditors._CreateButton("mongodb:role.remove".LookUp("&Remove"));
		Title = (isNew ? "mongodb:role.title.new".LookUp("New Role")
					   : "mongodb:role.title.properties".LookUp("Role Properties: $name", ("name", template.QualifiedName)));

		CatalogEditorPage general = new("mongodb:editor.page.general".LookUp("General"));
		general.AddField("mongodb:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("mongodb:editor.database".LookUp("Database:"), _TextDatabase);
		_MongoDbEditors._AddHint(general, ((template.Database == "admin") ? "mongodb:role.adminhint".LookUp("Roles of admin may hold privileges on all databases and on the cluster.")
																		  : "mongodb:role.dbhint".LookUp("The role may only hold privileges on collections of its database.")));
		_MongoDbEditors._AddFooter(general, template.ReadOnlyReason ?? (isNew ? null : "mongodb:role.renamehint".LookUp("Roles cannot be renamed.")));

		DataGridViewComboBoxColumn type = _MongoDbEditors._ComboColumn("mongodb:role.col.type".LookUp("Resource"), 45F, _Types);
		DataGridViewComboBoxColumn collection = _MongoDbEditors._ComboColumn("mongodb:role.col.collection".LookUp("Collection"), 60F, [string.Empty, .. template.Collections]);
		_GridPrivileges.Columns.AddRange([type, _MongoDbEditors._TextColumn("mongodb:role.col.database".LookUp("Database"), 50F), collection,
										  _MongoDbEditors._TextColumn("mongodb:role.col.actions".LookUp("Actions"), 120F)]);
		_MongoDbEditors._AllowOtherValues(_GridPrivileges, _COL_COLLECTION);

		CatalogEditorPage privileges = new("mongodb:role.page.privileges".LookUp("Privileges"));
		TableLayoutPanel split = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
		split.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
		split.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		split.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
		split.Controls.Add(_MongoDbEditors._CreateGridPanel(_GridPrivileges, _ButtonAdd, _ButtonRemove), 0, 0);
		split.Controls.Add(new Label { AutoSize = true, Margin = new Padding(0, 8, 0, 4),
									   Text = "mongodb:role.actionshint".LookUp("Actions of the selected privilege; an empty database or collection stands for all of them:") }, 0, 1);
		split.Controls.Add(_ListActions, 0, 2);
		privileges.AddFill(split);

		CatalogEditorPage roles = new("mongodb:role.page.inherits".LookUp("Inherits"));
		_MongoDbEditors._AddHint(roles, "mongodb:role.inheritshint".LookUp("The role has all privileges of the roles it inherits from."));
		roles.AddFill(_ListRoles);

		CatalogEditorPage restrictions = new("mongodb:user.page.restrictions".LookUp("Restrictions"));
		_MongoDbEditors._AddHint(restrictions, "mongodb:user.restrictionshint".LookUp("Addresses the user may sign in from, for example [{ clientSource: [\"10.0.0.0/8\"], serverAddress: [\"10.0.0.5\"] }]; empty for any."));
		restrictions.AddFill(_Restrictions);

		List<Control> pages = [general, privileges, roles, restrictions];
		if(!isNew)
		{
			_GridEffective.ReadOnly = true;
			_GridEffective.Columns.AddRange([_MongoDbEditors._TextColumn("mongodb:role.col.resource".LookUp("Resource"), 60F),
											 _MongoDbEditors._TextColumn("mongodb:role.col.actions".LookUp("Actions"), 160F)]);
			foreach(MongoDbPrivilege i in template.InheritedPrivileges) { _GridEffective.Rows.Add(i.ResourceText, string.Join(", ", i.Actions)); }

			CatalogEditorPage effective = new("mongodb:role.page.effective".LookUp("Effective Privileges"));
			_MongoDbEditors._AddHint(effective, "mongodb:role.effectivehint".LookUp("Privileges of the role and of the roles it inherits from, as the server has read them."));
			effective.AddFill(_GridEffective);
			pages.Add(effective);
		}
		Pages = pages;

		if(isNew)
		{
			MongoDbRoleDefinition definition = template.Clone();
			definition.Name = _MongoDbEditors._GetNewName("newRole", template.RoleNames);
			_Show(definition);
		}
		else
		{
			_Show(template);
			_TextName.ReadOnly = true;
		}

		if(IsReadOnly)
		{
			_GridPrivileges.ReadOnly = true;
			_ButtonAdd.Enabled = _ButtonRemove.Enabled = _ListActions.Enabled = _ListRoles.Enabled = false;
			_Restrictions.ReadOnly = true;
		}

		_Watch(_TextName, _Restrictions);
		_MongoDbEditors._WatchGrid(_GridPrivileges, _OnInputChanged);
		_MongoDbEditors._WatchList(_ListRoles, _OnInputChanged);
		_GridPrivileges.SelectionChanged += (s, e) => _ShowActions();
		_GridPrivileges.CellValueChanged += _GridPrivileges_CellValueChanged;
		_GridPrivileges.CurrentCellDirtyStateChanged += _GridPrivileges_CurrentCellDirtyStateChanged;
		_ListActions.ItemCheck += _ListActions_ItemCheck;
		_ButtonAdd.Click += (s, e) => _AddPrivilege();
		_ButtonRemove.Click += (s, e) => _RemovePrivilege();
		_ShowActions();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new role.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the command.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MongoDbDatabaseItem database, CatalogCommandContext context)
	{
		MongoDbRoleDefinition template = (await MongoDbRoleDefinition.LoadAsync(database.Catalog, database.Name, null, context.CancellationToken))!;
		CatalogFolder? folder = await _MongoDbEditors._GetFolderAsync(database, CatalogKind.Role, context.CancellationToken);

		using _RoleEditor editor = new(database.Catalog, folder, template, true, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an existing role.</summary>
	/// <param name="role">Role.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the command.</returns>
	internal static async Task<CatalogCommandResult> _EditAsync(MongoDbRoleItem role, CatalogCommandContext context)
	{
		MongoDbRoleDefinition original = (await MongoDbRoleDefinition.LoadAsync(role.Catalog, role.Database, role.Name, context.CancellationToken) ??
										  throw new InvalidOperationException("mongodb:editor.missing".LookUp("The object $name no longer exists.", ("name", role.QualifiedName))));

		using _RoleEditor editor = new(role.Catalog, (role.Parent as CatalogFolder), original, false, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the grid of the privileges, for tests.</summary>
	internal DataGridView _Privileges
	{
		get { return _GridPrivileges; }
	}


	/// <summary>Gets the list of the actions of the selected privilege, for tests.</summary>
	internal CheckedListBox _Actions
	{
		get { return _ListActions; }
	}


	/// <summary>Gets the list of inherited roles, for tests.</summary>
	internal CheckedListBox _RolesList
	{
		get { return _ListRoles; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a privilege on all collections of the database, without actions, and selects it.</summary>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddPrivilege()
	{
		_GridPrivileges.EndEdit();
		int n = _GridPrivileges.Rows.Add(_Types[0], _Database, string.Empty, string.Empty);
		DataGridViewRow rval = _GridPrivileges.Rows[n];
		_MongoDbEditors._Edit(_GridPrivileges, rval, _COL_COLLECTION);
		_ShowActions();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected privilege row, NULL if none is selected.</summary>
	private DataGridViewRow? _SelectedRow
	{
		get { return ((_GridPrivileges.SelectedRows.Count > 0) ? _GridPrivileges.SelectedRows[0] : _GridPrivileges.CurrentRow); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the resource of a row.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the type.</returns>
	private MongoDbResourceType _GetType(DataGridViewRow row)
	{
		int n = Array.IndexOf(_Types, _MongoDbEditors._GetText(row, _COL_TYPE));
		return ((n < 0) ? MongoDbResourceType.COLLECTION : (MongoDbResourceType) n);
	}


	/// <summary>Gets the actions of a row.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the actions.</returns>
	private static List<string> _GetActions(DataGridViewRow row)
	{
		return _MongoDbEditors._GetText(row, _COL_ACTIONS).Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToList();
	}


	/// <summary>Shows the actions of the selected privilege in the list.</summary>
	private void _ShowActions()
	{
		_FillingActions = true;
		try
		{
			DataGridViewRow? row = _SelectedRow;
			IReadOnlyList<string> known = (((row is not null) && (_GetType(row) != MongoDbResourceType.COLLECTION)) ? MongoDbPrivilege.ClusterActions : MongoDbPrivilege.CollectionActions);
			List<string> actions = ((row is null) ? [] : _GetActions(row));

			_ListActions.BeginUpdate();
			_ListActions.Items.Clear();
			_ListActions.Items.AddRange(known.Union(actions, StringComparer.Ordinal).ToArray<object>());
			_MongoDbEditors._SetChecked(_ListActions, actions);
			_ListActions.EndUpdate();
			_ListActions.Enabled = ((row is not null) && (!IsReadOnly));
			_ButtonRemove.Enabled = ((row is not null) && (!IsReadOnly));
		}
		finally { _FillingActions = false; }
	}


	/// <summary>Removes the selected privilege.</summary>
	private void _RemovePrivilege()
	{
		if(_SelectedRow is not DataGridViewRow row) { return; }

		_GridPrivileges.EndEdit();
		_GridPrivileges.Rows.Remove(row);
		_ShowActions();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(MongoDbRoleDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextDatabase.Text = definition.Database;

		DataGridViewComboBoxColumn collection = (DataGridViewComboBoxColumn) _GridPrivileges.Columns[_COL_COLLECTION];
		_GridPrivileges.Rows.Clear();
		foreach(MongoDbPrivilege i in definition.Privileges)
		{
			_MongoDbEditors._AddItem(collection, i.Collection);
			_GridPrivileges.Rows.Add(_Types[(int) i.ResourceType], i.Database, i.Collection, string.Join(", ", i.Actions));
		}
		_MongoDbEditors._SetChecked(_ListRoles, definition.Roles.Select(m => m.ToString()));
		_Restrictions.Text = (definition.AuthenticationRestrictions ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
		_ShowActions();
	}


	/// <inheritdoc/>
	protected override MongoDbRoleDefinition _GetDefinition(out string? error)
	{
		error = null;
		MongoDbRoleDefinition rval = (_Original ?? _Template).Clone();
		rval.Name = _TextName.Text.Trim();
		rval.Privileges = _GridPrivileges.Rows.Cast<DataGridViewRow>()
										 .Select(m => new MongoDbPrivilege(_GetType(m), _MongoDbEditors._GetText(m, _COL_DATABASE), _MongoDbEditors._GetText(m, _COL_COLLECTION), _GetActions(m)))
										 .ToList();
		rval.Roles = MongoDbRoleReference._Sort(_MongoDbEditors._GetChecked(_ListRoles).Select(m => MongoDbRoleReference.Parse(m, rval.Database)).OfType<MongoDbRoleReference>());
		rval.AuthenticationRestrictions = _MongoDbEditors._NullIfEmpty(_Restrictions.Text.ReplaceLineEndings("\n"));
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(MongoDbRoleDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(MongoDbRoleDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override async Task<MongoDbRoleDefinition?> _LoadAsync(MongoDbRoleDefinition definition, CancellationToken cancellationToken)
	{
		return await MongoDbRoleDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(MongoDbRoleDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(MongoDbRoleDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the actions again when the type or the actions of the selected privilege have changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridPrivileges_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_FillingActions || (e.RowIndex < 0) || (_SelectedRow?.Index != e.RowIndex)) { return; }
		if((e.ColumnIndex == _COL_TYPE) || (e.ColumnIndex == _COL_ACTIONS)) { _ShowActions(); }
	}


	/// <summary>Commits a new type of resource at once, so the list shows its actions.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridPrivileges_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if(_GridPrivileges.IsCurrentCellDirty && (_GridPrivileges.CurrentCell?.ColumnIndex == _COL_TYPE)) { _GridPrivileges.CommitEdit(DataGridViewDataErrorContexts.Commit); }
	}


	/// <summary>Writes the actions of the list to the selected privilege.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ListActions_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_FillingActions || (_SelectedRow is not DataGridViewRow row)) { return; }

		string action = (string) _ListActions.Items[e.Index];
		List<string> actions = _GetActions(row);
		actions.Remove(action);
		if(e.NewValue == CheckState.Checked) { actions.Add(action); }

		_FillingActions = true;
		try
		{
			_GridPrivileges.EndEdit();
			row.Cells[_COL_ACTIONS].Value = string.Join(", ", actions.Order(StringComparer.Ordinal));
		}
		finally { _FillingActions = false; }
	}
}
