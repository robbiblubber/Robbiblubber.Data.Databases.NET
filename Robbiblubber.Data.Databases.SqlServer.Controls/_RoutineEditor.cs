namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server procedures and functions (New › Procedure…, New › Function… and
///          Properties… of a procedure or function).</summary>
/// <remarks><para>Pages: "General" with the name, the schema, the type and result of a function, EXECUTE AS, the options and
///          the other options after WITH; "Parameters"; "Body" with the statements after AS; "Permissions" with the
///          permissions of users and roles on the routine.</para>
///          <para>Changes are written with CREATE OR ALTER, which keeps the permissions. A renamed routine is created under the
///          new name with its permissions and the old one is dropped; a function that changes between scalar, inline and
///          table function is dropped and created again. CLR routines, encrypted routines, routines of SQL Server and
///          statements that cannot be read into parts are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RoutineEditor: _DefinitionEditor<SqlServerRoutineDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the parameter names.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Column of the data types.</summary>
	private const int _COL_TYPE = 1;

	/// <summary>Column of the defaults.</summary>
	private const int _COL_DEFAULT = 2;

	/// <summary>Column of OUTPUT.</summary>
	private const int _COL_OUTPUT = 3;

	/// <summary>Column of READONLY.</summary>
	private const int _COL_READONLY = 4;

	/// <summary>Column of the principals.</summary>
	private const int _COL_PRINCIPAL = 0;

	/// <summary>Column of the permissions.</summary>
	private const int _COL_PERMISSION = 1;

	/// <summary>Column of the states.</summary>
	private const int _COL_STATE = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Function types in the order of the list.</summary>
	private static readonly string[] _FUNCTION_TYPES = [SqlServerRoutineDefinition.SCALAR, SqlServerRoutineDefinition.INLINE, SqlServerRoutineDefinition.TABLE];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition of a new routine, NULL for an existing routine.</summary>
	private readonly SqlServerRoutineDefinition? _New;

	/// <summary>Kind: <see cref="SqlServerRoutineDefinition.PROCEDURE"/> or <see cref="SqlServerRoutineDefinition.FUNCTION"/>.</summary>
	private readonly string _Kind;

	/// <summary>Function type that is shown, NULL for procedures.</summary>
	private string? _ShownType = null;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Function type.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Result type of a scalar function.</summary>
	private readonly ComboBox _ComboReturns = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Table variable of a table function.</summary>
	private readonly TextBox _TextVariable = new();

	/// <summary>Columns of the table of a table function.</summary>
	private readonly TextBox _TextTable = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Security context.</summary>
	private readonly ComboBox _ComboExecuteAs = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>"Schema binding" check box.</summary>
	private readonly CheckBox _CheckSchemaBinding = new() { AutoSize = true };

	/// <summary>"Returns NULL on NULL input" check box.</summary>
	private readonly CheckBox _CheckNullInput = new() { AutoSize = true };

	/// <summary>"Recompile" check box.</summary>
	private readonly CheckBox _CheckRecompile = new() { AutoSize = true };

	/// <summary>Other options.</summary>
	private readonly TextBox _TextOptions = new();

	/// <summary>Grid of the parameters.</summary>
	private readonly DataGridView _GridParameters = _SqlServerEditors._CreateGrid();

	/// <summary>Buttons of the parameters: add, remove, up, down.</summary>
	private readonly Button[] _ParameterButtons;

	/// <summary>Body.</summary>
	private readonly SqlEditor _Body;

	/// <summary>Grid of the permissions.</summary>
	private readonly DataGridView _GridPermissions = _SqlServerEditors._CreateGrid();

	/// <summary>Column of the permissions.</summary>
	private readonly DataGridViewComboBoxColumn _PermissionColumn;

	/// <summary>Buttons of the permissions: add, remove.</summary>
	private readonly Button[] _PermissionButtons;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="kind">Kind: <see cref="SqlServerRoutineDefinition.PROCEDURE"/> or <see cref="SqlServerRoutineDefinition.FUNCTION"/>.</param>
	/// <param name="folder">Folder that holds the routine, NULL if unknown.</param>
	/// <param name="usedNames">Names of the routines of the folder; a new routine gets another name.</param>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	/// <param name="principals">Users and roles that permissions can be granted to; for an existing routine those of
	///                          <paramref name="original"/> are used.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the editor of the body.</param>
	internal _RoutineEditor(ICatalog catalog, string? database, string schema, string kind, CatalogFolder? folder, IEnumerable<string> usedNames,
							SqlServerRoutineDefinition? original, IReadOnlyList<string> principals, CatalogCommandContext? context):
							base(catalog, database, folder, ((kind == SqlServerRoutineDefinition.FUNCTION) ? CatalogKind.Function : CatalogKind.Procedure), original)
	{
		_Kind = kind;
		_Body = _SqlServerEditors._CreateSqlEditor(context);

		bool function = (kind == SqlServerRoutineDefinition.FUNCTION);
		string type = (function ? "sqlserver:routine.type.function".LookUp("Function") : "sqlserver:routine.type.procedure".LookUp("Procedure"));
		Title = ((original is null) ? "sqlserver:routine.title.new".LookUp("New $type", ("type", type))
									: "sqlserver:routine.title.properties".LookUp("$type Properties: $name", ("type", type), ("name", original.Name)));

		// general
		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("sqlserver:editor.schema".LookUp("Schema:"), _TextSchema);
		if(function)
		{
			_ComboType.Items.AddRange(["sqlserver:routine.functiontype.scalar".LookUp("Scalar function"),
									   "sqlserver:routine.functiontype.inline".LookUp("Inline table function (RETURN SELECT …)"),
									   "sqlserver:routine.functiontype.table".LookUp("Table function with statements")]);
			general.AddField("sqlserver:routine.functiontype".LookUp("&Type:"), _ComboType);
			_ComboReturns.Items.AddRange(_DataTypes());
			general.AddField("sqlserver:routine.returns".LookUp("&Returns:"), _ComboReturns);
			general.AddField("sqlserver:routine.variable".LookUp("Table &variable:"), _TextVariable);
			general.AddField("sqlserver:routine.table".LookUp("Table co&lumns:"), _TextTable);
			_SqlServerEditors._AddHint(general, "sqlserver:routine.tablehint".LookUp("Columns as in CREATE TABLE, for example id int NOT NULL, name nvarchar(50)."));
		}
		_ComboExecuteAs.Items.AddRange(["", .. SqlServerRoutineDefinition.ExecuteAsValues]);
		general.AddField("sqlserver:routine.executeas".LookUp("E&xecute as:"), _ComboExecuteAs);
		_SqlServerEditors._AddHint(general, "sqlserver:routine.executeashint".LookUp("Empty for the caller; a user name in single quotes, for example 'app'."));
		if(function)
		{
			_CheckSchemaBinding.Text = "sqlserver:routine.schemabinding".LookUp("&Bind to the schema of the objects it uses (SCHEMABINDING)");
			general.AddField(string.Empty, _CheckSchemaBinding);
			_CheckNullInput.Text = "sqlserver:routine.nullinput".LookUp("Return NULL &when an argument is NULL (RETURNS NULL ON NULL INPUT)");
			general.AddField(string.Empty, _CheckNullInput);
		}
		else
		{
			_CheckRecompile.Text = "sqlserver:routine.recompile".LookUp("&Compile at each call (RECOMPILE)");
			general.AddField(string.Empty, _CheckRecompile);
		}
		general.AddField("sqlserver:routine.options".LookUp("Other &options:"), _TextOptions);
		_SqlServerEditors._AddHint(general, "sqlserver:routine.optionshint".LookUp("Further options after WITH, separated by commas, for example INLINE = OFF."));
		_SqlServerEditors._AddFooter(general, original?.ReadOnlyReason ?? ((original is null) ? null :
											  "sqlserver:routine.alterhint".LookUp("Changes are written with CREATE OR ALTER, so the permissions stay. A renamed routine is created again under the new name; a function that changes its type is dropped and created again.")));

		// parameters
		CatalogEditorPage parameters = new("sqlserver:routine.page.parameters".LookUp("Parameters"));
		_GridParameters.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:routine.parameter.name".LookUp("Name"), 25F));
		_GridParameters.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:routine.parameter.type".LookUp("Data type"), 30F));
		_GridParameters.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:routine.parameter.default".LookUp("Default"), 25F));
		_GridParameters.Columns.Add(_SqlServerEditors._CheckColumn("OUTPUT", 12F));
		_GridParameters.Columns.Add(_SqlServerEditors._CheckColumn("READONLY", 12F));
		_GridParameters.Columns[_COL_OUTPUT].Visible = (!function);
		_ParameterButtons = [_SqlServerEditors._CreateButton("sqlserver:editor.add".LookUp("&Add")), _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove")),
							 _SqlServerEditors._CreateButton("sqlserver:editor.up".LookUp("&Up")), _SqlServerEditors._CreateButton("sqlserver:editor.down".LookUp("&Down"))];
		parameters.AddFill(_SqlServerEditors._CreateGridPanel(_GridParameters, _ParameterButtons));
		_SqlServerEditors._AddHint(parameters, "sqlserver:routine.parametershint".LookUp("Names start with @; the default is an expression, for example 0 or N'x'. Table types need READONLY."));

		// body
		CatalogEditorPage body = new("sqlserver:routine.page.body".LookUp("Body"));
		body.AddFill(_Body);
		_SqlServerEditors._AddHint(body, function ? "sqlserver:routine.bodyhint.function".LookUp("The statements after AS: BEGIN … RETURN … END, for an inline table function RETURN SELECT …. One batch, without GO.")
												  : "sqlserver:routine.bodyhint.procedure".LookUp("The statements after AS. One batch, without GO."));

		// permissions
		SqlServerRoutineDefinition shown = (original ?? SqlServerRoutineDefinition.CreateNew(database, schema, string.Empty, kind, principals));
		CatalogEditorPage permissions = new("sqlserver:routine.page.permissions".LookUp("Permissions"));
		_GridPermissions.Columns.Add(_SqlServerEditors._ComboColumn("sqlserver:routine.permission.principal".LookUp("User or role"), 40F, shown.Principals));
		_PermissionColumn = _SqlServerEditors._ComboColumn("sqlserver:routine.permission.permission".LookUp("Permission"), 30F,
														   SqlServerRoutineDefinition.RoutinePermissions.Concat(SqlServerRoutineDefinition.TablePermissions));
		_GridPermissions.Columns.Add(_PermissionColumn);
		_GridPermissions.Columns.Add(_SqlServerEditors._ComboColumn("sqlserver:routine.permission.state".LookUp("State"), 30F, SqlServerPermission.States));
		_PermissionButtons = [_SqlServerEditors._CreateButton("sqlserver:editor.add".LookUp("&Add")), _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove"))];
		permissions.AddFill(_SqlServerEditors._CreateGridPanel(_GridPermissions, _PermissionButtons));
		_SqlServerEditors._AddHint(permissions, "sqlserver:routine.permissionshint".LookUp("The owner of the schema and members of db_owner have all permissions without them."));
		Pages = [general, parameters, body, permissions];

		if(original is null)
		{
			_New = SqlServerRoutineDefinition.CreateNew(database, schema, _SqlServerEditors._GetNewName(function ? "NewFunction" : "NewProcedure", usedNames), kind, principals);
		}
		_Show(original ?? _New!);
		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextVariable.ReadOnly = _TextTable.ReadOnly = _TextOptions.ReadOnly = _Body.ReadOnly = true;
			_GridParameters.ReadOnly = _GridPermissions.ReadOnly = true;
			_ComboType.Enabled = _ComboReturns.Enabled = _ComboExecuteAs.Enabled = _CheckSchemaBinding.Enabled = _CheckNullInput.Enabled = _CheckRecompile.Enabled = false;
			foreach(Button i in _ParameterButtons.Concat(_PermissionButtons)) { i.Enabled = false; }
		}

		_Watch(_TextName, _ComboReturns, _TextVariable, _TextTable, _ComboExecuteAs, _CheckSchemaBinding, _CheckNullInput, _CheckRecompile, _TextOptions, _Body);
		_ComboType.SelectedIndexChanged += _ComboType_SelectedIndexChanged;
		_SqlServerEditors._WatchGrid(_GridParameters, _OnInputChanged);
		_SqlServerEditors._WatchGrid(_GridPermissions, _OnInputChanged);
		_ParameterButtons[0].Click += (s, e) => _AddRow(_GridParameters, ["@p" + (_GridParameters.Rows.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "int", string.Empty, false, false]);
		_ParameterButtons[1].Click += (s, e) => _RemoveRow(_GridParameters);
		_ParameterButtons[2].Click += (s, e) => { if(_SqlServerEditors._Move(_GridParameters, -1)) { _OnInputChanged(); } };
		_ParameterButtons[3].Click += (s, e) => { if(_SqlServerEditors._Move(_GridParameters, 1)) { _OnInputChanged(); } };
		_PermissionButtons[0].Click += (s, e) => _AddRow(_GridPermissions, [(shown.Principals.FirstOrDefault() ?? "public"), _GetDefinition(out _).AvailablePermissions[0], SqlServerPermission.GRANT]);
		_PermissionButtons[1].Click += (s, e) => _RemoveRow(_GridPermissions);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new routine.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="kind">Kind: <see cref="SqlServerRoutineDefinition.PROCEDURE"/> or <see cref="SqlServerRoutineDefinition.FUNCTION"/>.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerSchemaItem schema, string kind, CatalogCommandContext context)
	{
		string? database = _SqlServerEditors._Database(schema.Database);
		CatalogFolder? folder = await _SqlServerEditors._GetFolderAsync(context.Item, ((kind == SqlServerRoutineDefinition.FUNCTION) ? CatalogKind.Function : CatalogKind.Procedure),
																		context.CancellationToken);
		IReadOnlyList<string> principals = await SqlServerRoutineDefinition.LoadPrincipalsAsync(schema.Catalog, database, context.CancellationToken);

		using _RoutineEditor editor = new(schema.Catalog, database, schema.Name, kind, folder, await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), null,
										  principals, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a routine.</summary>
	/// <param name="routine">Procedure or function.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the routine no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerObjectItem routine, CatalogCommandContext context)
	{
		string? database = _SqlServerEditors._Database(routine.Database);
		SqlServerRoutineDefinition original = (await SqlServerRoutineDefinition.LoadAsync(routine.Catalog, database, routine.Schema!, routine.Name, context.CancellationToken) ??
											   throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", routine.QualifiedName))));

		using _RoutineEditor editor = new(routine.Catalog, database, original.Schema, original.Kind, (routine.Parent as CatalogFolder), [], original, original.Principals, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the data types that the list of the result type offers.</summary>
	/// <returns>Returns the data types.</returns>
	private static object[] _DataTypes()
	{
		return ["int", "bigint", "smallint", "tinyint", "bit", "decimal(18, 2)", "money", "float", "date", "datetime2", "datetimeoffset", "time",
				"nvarchar(50)", "nvarchar(max)", "varchar(50)", "uniqueidentifier", "varbinary(max)", "xml"];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the function type list, for tests.</summary>
	internal ComboBox _TypeBox
	{
		get { return _ComboType; }
	}


	/// <summary>Gets the result type field, for tests.</summary>
	internal ComboBox _ReturnsBox
	{
		get { return _ComboReturns; }
	}


	/// <summary>Gets the EXECUTE AS field, for tests.</summary>
	internal ComboBox _ExecuteAsBox
	{
		get { return _ComboExecuteAs; }
	}


	/// <summary>Gets the "Recompile" check box, for tests.</summary>
	internal CheckBox _RecompileBox
	{
		get { return _CheckRecompile; }
	}


	/// <summary>Gets the grid of the parameters, for tests.</summary>
	internal DataGridView _ParameterGrid
	{
		get { return _GridParameters; }
	}


	/// <summary>Gets the editor of the body, for tests.</summary>
	internal SqlEditor _BodyBox
	{
		get { return _Body; }
	}


	/// <summary>Gets the grid of the permissions, for tests.</summary>
	internal DataGridView _PermissionGrid
	{
		get { return _GridPermissions; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerRoutineDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextSchema.Text = definition.Schema;
		_ShownType = definition.FunctionType;
		if(definition.FunctionType is string type) { _ComboType.SelectedIndex = Math.Max(0, Array.IndexOf(_FUNCTION_TYPES, type)); }
		_ComboReturns.Text = definition.ReturnType;
		_TextVariable.Text = definition.ReturnVariable;
		_TextTable.Text = definition.ReturnTable.ReplaceLineEndings(Environment.NewLine);
		_ComboExecuteAs.Text = (definition.ExecuteAs ?? string.Empty);
		_CheckSchemaBinding.Checked = definition.SchemaBinding;
		_CheckNullInput.Checked = definition.ReturnsNullOnNullInput;
		_CheckRecompile.Checked = definition.Recompile;
		_TextOptions.Text = (definition.OtherOptions ?? string.Empty);
		_Body.Text = definition.Body.ReplaceLineEndings(Environment.NewLine);

		_GridParameters.Rows.Clear();
		foreach(SqlServerRoutineParameter i in definition.Parameters) { _GridParameters.Rows.Add(i.Name, i.DataType, (i.Default ?? string.Empty), i.Output, i.ReadOnly); }

		_GridPermissions.Rows.Clear();
		foreach(SqlServerPermission i in definition.Permissions)
		{
			_SqlServerEditors._AddItem((DataGridViewComboBoxColumn) _GridPermissions.Columns[_COL_PRINCIPAL], i.Principal);
			_SqlServerEditors._AddItem(_PermissionColumn, i.Permission);
			_GridPermissions.Rows.Add(i.Principal, i.Permission, i.State);
		}
		_UpdateControls();
	}


	/// <inheritdoc/>
	protected override SqlServerRoutineDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerRoutineDefinition rval = (_Original ?? _New!).Clone();
		rval.Name = _TextName.Text.Trim();
		if(_Kind == SqlServerRoutineDefinition.FUNCTION) { rval.FunctionType = _FUNCTION_TYPES[Math.Max(0, _ComboType.SelectedIndex)]; }
		rval.ReturnType = _ComboReturns.Text.Trim();
		rval.ReturnVariable = _TextVariable.Text.Trim();
		rval.ReturnTable = _TextTable.Text.ReplaceLineEndings("\n").Trim();
		rval.ExecuteAs = _SqlServerEditors._NullIfEmpty(_ComboExecuteAs.Text.Trim());
		rval.SchemaBinding = _CheckSchemaBinding.Checked;
		rval.ReturnsNullOnNullInput = _CheckNullInput.Checked;
		rval.Recompile = _CheckRecompile.Checked;
		rval.OtherOptions = _SqlServerEditors._NullIfEmpty(_TextOptions.Text.Trim());
		rval.Body = _Body.Text.ReplaceLineEndings("\n").Trim();
		rval.Parameters = _GridParameters.Rows.Cast<DataGridViewRow>()
										 .Select(m => new SqlServerRoutineParameter(_SqlServerEditors._GetText(m, _COL_NAME), _SqlServerEditors._GetText(m, _COL_TYPE))
										 {
											 Default = _SqlServerEditors._NullIfEmpty(_SqlServerEditors._GetText(m, _COL_DEFAULT)),
											 Output = (m.Cells[_COL_OUTPUT].Value is true),
											 ReadOnly = (m.Cells[_COL_READONLY].Value is true)
										 }).ToList();
		rval.Permissions = _GridPermissions.Rows.Cast<DataGridViewRow>()
										  .Select(m => new SqlServerPermission(_SqlServerEditors._GetText(m, _COL_PRINCIPAL), _SqlServerEditors._GetText(m, _COL_PERMISSION),
																			   _SqlServerEditors._GetText(m, _COL_STATE) is { Length: > 0 } state ? state : SqlServerPermission.GRANT))
										  .ToList();
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerRoutineDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerRoutineDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerRoutineDefinition?> _LoadAsync(SqlServerRoutineDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerRoutineDefinition.LoadAsync(_Catalog, definition.Database, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerRoutineDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerRoutineDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the fields of the result and the options that fit the function type.</summary>
	private void _UpdateControls()
	{
		if((_Kind != SqlServerRoutineDefinition.FUNCTION) || IsReadOnly) { return; }

		string type = _FUNCTION_TYPES[Math.Max(0, _ComboType.SelectedIndex)];
		_ComboReturns.Enabled = (type == SqlServerRoutineDefinition.SCALAR);
		_TextVariable.Enabled = _TextTable.Enabled = (type == SqlServerRoutineDefinition.TABLE);
		_CheckNullInput.Enabled = (type == SqlServerRoutineDefinition.SCALAR);
	}


	/// <summary>Adds a row to a grid and starts editing it.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="values">Values of the row.</param>
	private void _AddRow(DataGridView grid, object[] values)
	{
		int n = grid.Rows.Add(values);
		_SqlServerEditors._Edit(grid, grid.Rows[n], 0);
		_OnInputChanged();
	}


	/// <summary>Removes the selected row of a grid.</summary>
	/// <param name="grid">Grid.</param>
	private void _RemoveRow(DataGridView grid)
	{
		if(grid.SelectedRows.Count == 0) { return; }

		grid.Rows.Remove(grid.SelectedRows[0]);
		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the SelectedIndexChanged event of the function type: enables the fields of the type and, if the body is
	///          still the template of the previous type, puts in the template of the new type.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboType_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		string type = _FUNCTION_TYPES[Math.Max(0, _ComboType.SelectedIndex)];
		if((_ShownType is not null) && (_Body.Text.ReplaceLineEndings("\n").Trim() == SqlServerRoutineDefinition.GetTemplateBody(_ShownType)))
		{
			_Body.Text = SqlServerRoutineDefinition.GetTemplateBody(type).ReplaceLineEndings(Environment.NewLine);
		}
		_ShownType = type;
		_UpdateControls();
		_OnInputChanged();
	}
}
