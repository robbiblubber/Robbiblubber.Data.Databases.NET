namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of stored functions and procedures of the MySQL family (New › Function… and
///          Procedure… of a database, Properties… of a routine).</summary>
/// <remarks><para>Pages: "General" (name, database, result type, DETERMINISTIC, data access, security, definer, comment),
///          "Parameters" and "Body".</para>
///          <para>The comment, the data access and the security are changed with ALTER; other changes create the routine again,
///          which the page "General" says (<see cref="MySqlBaseRoutineDefinition.GetStatements"/>). Routines whose definition
///          the user may not see are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RoutineEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the mode.</summary>
	private const int _COL_MODE = 0;

	/// <summary>Column of the name.</summary>
	private const int _COL_NAME = 1;

	/// <summary>Column of the type.</summary>
	private const int _COL_TYPE = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Database, unquoted.</summary>
	private readonly string _Database;

	/// <summary>Determines if the routine is a function.</summary>
	private readonly bool _Function;

	/// <summary>Folder that holds the routine, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the routine in the database, NULL for a new routine.</summary>
	private MySqlBaseRoutineDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseRoutineDefinition? _Loaded = null;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Result type.</summary>
	private readonly TextBox _TextReturns = new();

	/// <summary>"Deterministic" check box.</summary>
	private readonly CheckBox _CheckDeterministic = new() { AutoSize = true };

	/// <summary>Data access.</summary>
	private readonly ComboBox _ComboAccess = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Security.</summary>
	private readonly ComboBox _ComboSecurity = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Definer.</summary>
	private readonly TextBox _TextDefiner = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Note whether the changes create the routine again.</summary>
	private readonly Label _LabelRecreate = new() { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Parameters.</summary>
	private readonly DataGridView _Grid = _MySqlBaseEditors._CreateGrid();

	/// <summary>"Add".</summary>
	private readonly Button _ButtonAdd = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove".</summary>
	private readonly Button _ButtonRemove = _MySqlBaseEditors._CreateButton();

	/// <summary>"Up".</summary>
	private readonly Button _ButtonUp = _MySqlBaseEditors._CreateButton();

	/// <summary>"Down".</summary>
	private readonly Button _ButtonDown = _MySqlBaseEditors._CreateButton();

	/// <summary>Body.</summary>
	private readonly SqlEditor _Body = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the connection.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="function">Determines if the routine is a function; otherwise it is a procedure.</param>
	/// <param name="folder">Folder that holds the routine, NULL if unknown.</param>
	/// <param name="usedNames">Names of the routines of the folder; a new routine gets another name.</param>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _RoutineEditor(MySqlBaseCatalog catalog, string database, bool function, CatalogFolder? folder, IEnumerable<string> usedNames, MySqlBaseRoutineDefinition? original,
							CatalogCommandContext? context)
	{
		_Catalog = catalog;
		_Database = database;
		_Function = function;
		_Folder = folder;
		_Original = original;

		if(function)
		{
			Title = ((original is null) ? "mysqlbase:routine.title.newfunction".LookUp("New Function")
										: "mysqlbase:routine.title.function".LookUp("Function Properties: $name", ("name", original.Name)));
		}
		else
		{
			Title = ((original is null) ? "mysqlbase:routine.title.newprocedure".LookUp("New Procedure")
										: "mysqlbase:routine.title.procedure".LookUp("Procedure Properties: $name", ("name", original.Name)));
		}

		CatalogEditorPage general = new("mysqlbase:routine.page.general".LookUp("General"));
		general.AddField("mysqlbase:routine.name".LookUp("&Name:"), _TextName);
		general.AddField("mysqlbase:routine.database".LookUp("Database:"), _TextDatabase);
		if(function)
		{
			general.AddField("mysqlbase:routine.returns".LookUp("&Returns:"), _TextReturns);
			general.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
													   Text = "mysqlbase:routine.returnshint".LookUp("For example INT, DECIMAL(10,2) or VARCHAR(100) CHARSET utf8mb4.") });
		}
		_CheckDeterministic.Text = "mysqlbase:routine.deterministic".LookUp("De&terministic: the same arguments always give the same result");
		general.AddField(string.Empty, _CheckDeterministic);
		_ComboAccess.Items.AddRange(MySqlBaseRoutineDefinition.DATA_ACCESS.ToArray<object>());
		general.AddField("mysqlbase:routine.access".LookUp("Data &access:"), _ComboAccess);
		_ComboSecurity.Items.AddRange([MySqlBaseRoutineDefinition.DEFINER, MySqlBaseRoutineDefinition.INVOKER]);
		general.AddField("mysqlbase:routine.security".LookUp("&Security:"), _ComboSecurity);
		general.AddField("mysqlbase:routine.definer".LookUp("&Definer:"), _TextDefiner);
		general.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
												   Text = "mysqlbase:definer.hint".LookUp("user@host, for example app@localhost; empty for the current user.") });
		general.AddField("mysqlbase:routine.comment".LookUp("C&omment:"), _TextComment);
		general.AddFooter(_LabelRecreate);
		if(original?.ReadOnlyReason is string reason) { general.AddFooter(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 4), Text = reason }); }

		CatalogEditorPage parameters = new("mysqlbase:routine.page.parameters".LookUp("Parameters"));
		_Grid.Columns.Add(_MySqlBaseEditors._ComboColumn("mysqlbase:routine.column.mode".LookUp("Mode"), 16F,
														 [MySqlBaseRoutineParameter.IN, MySqlBaseRoutineParameter.OUT, MySqlBaseRoutineParameter.INOUT]));
		_Grid.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:routine.column.name".LookUp("Name"), 34F));
		_Grid.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:routine.column.type".LookUp("Type"), 50F));
		_Grid.Columns[_COL_MODE].Visible = (!function);
		_ButtonAdd.Text = "mysqlbase:routine.add".LookUp("&Add");
		_ButtonRemove.Text = "mysqlbase:routine.remove".LookUp("&Remove");
		_ButtonUp.Text = "mysqlbase:routine.up".LookUp("&Up");
		_ButtonDown.Text = "mysqlbase:routine.down".LookUp("&Down");
		parameters.AddFill(_MySqlBaseEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));

		CatalogEditorPage body = new("mysqlbase:routine.page.body".LookUp("Body"));
		body.AddFill(_Body);
		context?.Configure(_Body);

		Pages = [general, parameters, body];

		_Fill(original ?? _CreateNew(usedNames));
		_SetReadOnly();
		_UpdateButtons();

		foreach(Control i in new Control[] { _TextName, _TextReturns, _TextDefiner, _TextComment, _Body }) { i.TextChanged += _Input_Changed; }
		foreach(ComboBox i in new[] { _ComboAccess, _ComboSecurity }) { i.SelectedIndexChanged += _Input_Changed; }
		_CheckDeterministic.CheckedChanged += _Input_Changed;
		_Grid.CellValueChanged += _Input_Changed;
		_Grid.RowsRemoved += _Input_Changed;
		_Grid.CurrentCellDirtyStateChanged += (s, e) =>
		{
			if(_Grid.IsCurrentCellDirty && (_Grid.CurrentCell is DataGridViewComboBoxCell)) { _Grid.CommitEdit(DataGridViewDataErrorContexts.Commit); }
		};
		_Grid.DataError += (s, e) => e.ThrowException = false;
		_Grid.SelectionChanged += (s, e) => _UpdateButtons();
		_ButtonAdd.Click += (s, e) => _AddParameter(new MySqlBaseRoutineParameter(_NewParameterName(), "INT", (_Function ? null : MySqlBaseRoutineParameter.IN)), true);
		_ButtonRemove.Click += (s, e) =>
		{
			if(_Grid.CurrentRow is DataGridViewRow row) { _Grid.Rows.Remove(row); }
		};
		_ButtonUp.Click += (s, e) => _Move(-1);
		_ButtonDown.Click += (s, e) => _Move(1);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new function or procedure.</summary>
	/// <param name="database">Database.</param>
	/// <param name="function">Determines if a function is created; otherwise a procedure is created.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseDatabaseItem database, bool function, CatalogCommandContext context)
	{
		CatalogKind kind = (function ? CatalogKind.Function : CatalogKind.Procedure);
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _MySqlBaseEditors._GetFolderAsync(database, kind, context.CancellationToken));
		IReadOnlyList<string> names = await _MySqlBaseEditors._GetNamesAsync(folder, context.CancellationToken);

		using _RoutineEditor editor = new(database.Catalog, database.Name, function, folder, names, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a function or procedure.</summary>
	/// <param name="item">Function or procedure.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the routine no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseObjectItem item, CatalogCommandContext context)
	{
		bool function = (item.Kind == CatalogKind.Function);
		MySqlBaseRoutineDefinition original = (await MySqlBaseRoutineDefinition.LoadAsync(item.Catalog, item.Database, item.Name, function, context.CancellationToken)
											   ?? throw new InvalidOperationException("mysqlbase:routine.missing".LookUp("The routine $name no longer exists.", ("name", item.QualifiedName))));

		using _RoutineEditor editor = new((MySqlBaseCatalog) item.Catalog, item.Database, function, (item.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new routine.</summary>
	/// <param name="usedNames">Names of the routines of the folder.</param>
	/// <returns>Returns the definition.</returns>
	private MySqlBaseRoutineDefinition _CreateNew(IEnumerable<string> usedNames)
	{
		MySqlBaseRoutineDefinition rval = new(_Catalog, _Database, _MySqlBaseEditors._GetNewName((_Function ? "new_function" : "new_procedure"), usedNames), _Function);
		if(_Function)
		{
			rval.Returns = "INT";
			rval.IsDeterministic = true;
			rval.DataAccess = MySqlBaseRoutineDefinition.NO_SQL;
			rval.Parameters.Add(new MySqlBaseRoutineParameter("value", "INT"));
			rval.Body = "BEGIN\n    RETURN value * 2;\nEND";
		}
		else
		{
			rval.Parameters.Add(new MySqlBaseRoutineParameter("value", "INT", MySqlBaseRoutineParameter.IN));
			rval.Body = "BEGIN\n    SELECT value;\nEND";
		}
		return rval;
	}


	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(MySqlBaseRoutineDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextDatabase.Text = definition.Database;
			_TextReturns.Text = definition.Returns;
			_CheckDeterministic.Checked = definition.IsDeterministic;
			_ComboAccess.SelectedItem = (MySqlBaseRoutineDefinition.DATA_ACCESS.Contains(definition.DataAccess) ? definition.DataAccess : MySqlBaseRoutineDefinition.CONTAINS_SQL);
			_ComboSecurity.SelectedItem = ((definition.Security == MySqlBaseRoutineDefinition.INVOKER) ? MySqlBaseRoutineDefinition.INVOKER : MySqlBaseRoutineDefinition.DEFINER);
			_TextDefiner.Text = (definition.Definer ?? string.Empty);
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_Body.Text = definition.Body.ReplaceLineEndings("\r\n");

			_Grid.Rows.Clear();
			foreach(MySqlBaseRoutineParameter i in definition.Parameters) { _AddParameter(i, false); }
		}
		finally { _Filling = false; }
		_UpdateRecreate();
	}


	/// <summary>Adds a parameter to the grid.</summary>
	/// <param name="parameter">Parameter.</param>
	/// <param name="select">Determines if the name is edited and the change reported.</param>
	private void _AddParameter(MySqlBaseRoutineParameter parameter, bool select)
	{
		string mode = _MySqlBaseEditors._GetItem(_Grid.Columns[_COL_MODE], (parameter.Mode ?? MySqlBaseRoutineParameter.IN).ToUpperInvariant());
		int n = _Grid.Rows.Add(mode, parameter.Name, parameter.Type);
		if(!select) { return; }

		_MySqlBaseEditors._Edit(_Grid, _Grid.Rows[n], _COL_NAME);
		_OnInputChanged();
	}


	/// <summary>Gets a name for a new parameter.</summary>
	/// <returns>Returns the name.</returns>
	private string _NewParameterName()
	{
		return _MySqlBaseEditors._GetNewName("p", _Grid.Rows.Cast<DataGridViewRow>().Select(m => _MySqlBaseEditors._GetText(m, _COL_NAME)));
	}


	/// <summary>Moves the selected parameter.</summary>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	private void _Move(int offset)
	{
		if(_Grid.CurrentRow is not DataGridViewRow row) { return; }

		int n = (row.Index + offset);
		if((n < 0) || (n >= _Grid.Rows.Count)) { return; }

		_Grid.EndEdit();
		_Grid.Rows.Remove(row);
		_Grid.Rows.Insert(n, row);
		_MySqlBaseEditors._Edit(_Grid, row, -1);
		_OnInputChanged();
	}


	/// <summary>Enables the buttons of the parameters.</summary>
	private void _UpdateButtons()
	{
		int n = (_Grid.CurrentRow?.Index ?? -1);
		_ButtonAdd.Enabled = (!IsReadOnly);
		_ButtonRemove.Enabled = ((!IsReadOnly) && (n >= 0));
		_ButtonUp.Enabled = ((!IsReadOnly) && (n > 0));
		_ButtonDown.Enabled = ((!IsReadOnly) && (n >= 0) && (n < (_Grid.Rows.Count - 1)));
	}


	/// <summary>Shows whether the changes create the routine again.</summary>
	private void _UpdateRecreate()
	{
		bool maria = (_Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);
		_LabelRecreate.Text = (((_Original is null) || IsReadOnly || (!_GetDefinition().IsRecreated(_Original))) ? string.Empty
							   : maria ? "mysqlbase:routine.replacehint".LookUp("The changes replace the routine with CREATE OR REPLACE.")
							   : "mysqlbase:routine.recreatehint".LookUp("The changes drop the routine and create it again; privileges that were granted on it are lost."));
	}


	/// <summary>Makes the controls read-only if the routine cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		foreach(TextBox i in new[] { _TextName, _TextReturns, _TextDefiner, _TextComment }) { i.ReadOnly = true; }
		_Body.ReadOnly = _Grid.ReadOnly = true;
		foreach(ComboBox i in new[] { _ComboAccess, _ComboSecurity }) { _MySqlBaseEditors._Lock(i, i.Text); }
		_CheckDeterministic.Enabled = false;
	}


	/// <summary>Gets the definition that the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private MySqlBaseRoutineDefinition _GetDefinition()
	{
		MySqlBaseRoutineDefinition rval = new(_Catalog, _Database, _TextName.Text.Trim(), _Function)
		{
			Returns = (_Function ? _TextReturns.Text.Trim() : string.Empty),
			IsDeterministic = _CheckDeterministic.Checked,
			DataAccess = ((_ComboAccess.SelectedItem as string) ?? MySqlBaseRoutineDefinition.CONTAINS_SQL),
			Security = ((_ComboSecurity.SelectedItem as string) ?? MySqlBaseRoutineDefinition.DEFINER),
			Definer = _MySqlBaseEditors._NullIfEmpty(_TextDefiner.Text),
			Comment = _MySqlBaseEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n")),
			Body = _Body.Text.ReplaceLineEndings("\n").Trim()
		};
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			if(i.IsNewRow) { continue; }
			rval.Parameters.Add(new MySqlBaseRoutineParameter(_MySqlBaseEditors._GetText(i, _COL_NAME), _MySqlBaseEditors._GetText(i, _COL_TYPE),
															  (_Function ? null : _MySqlBaseEditors._GetText(i, _COL_MODE))));
		}
		return rval;
	}


	/// <summary>Updates the note and the buttons and raises the <see cref="InputChanged"/> event, unless the controls are being
	///          filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		_UpdateRecreate();
		_UpdateButtons();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the field of the result type, for tests.</summary>
	internal TextBox _ReturnsBox
	{
		get { return _TextReturns; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the grid of the parameters, for tests.</summary>
	internal DataGridView _ParametersGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the body, for tests.</summary>
	internal SqlEditor _BodyBox
	{
		get { return _Body; }
	}


	/// <summary>Gets the note whether the changes create the routine again, for tests.</summary>
	internal string _RecreateText
	{
		get { return _LabelRecreate.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a parameter as "Add" does, for tests.</summary>
	/// <param name="name">Name.</param>
	/// <param name="type">Type.</param>
	/// <param name="mode">Mode, NULL for functions.</param>
	internal void _AddParameterForTest(string name, string type, string? mode = null)
	{
		_AddParameter(new MySqlBaseRoutineParameter(name, type, mode), true);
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
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _GetDefinition().GetError(_Original); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return (IsReadOnly ? [] : _GetDefinition().GetStatements(_Original));
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		MySqlBaseRoutineDefinition definition = _GetDefinition();
		await _Catalog.ExecuteInDatabaseAsync(_Database, statements, cancellationToken);
		_Loaded = await MySqlBaseRoutineDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, _Function, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, (_Function ? CatalogKind.Function : CatalogKind.Procedure), _Original?.Name);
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
		_OnInputChanged();
	}
}
