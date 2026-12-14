namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL functions, trigger functions and procedures (New › Function…, Trigger
///          Function…, Procedure… and Properties… of a routine).</summary>
/// <remarks><para>Pages: "General" with the name, the owner, the language, the result type, the volatility, the parallel mode,
///          STRICT, SECURITY DEFINER and the comment; "Parameters"; "Body" with the source code; "Privileges".</para>
///          <para>Changes are made with <c>CREATE OR REPLACE</c>. If the parameters or the result type change, the routine is
///          dropped and created again; the page "General" says so. Routines in C, internal routines and routines in standard SQL
///          (<c>BEGIN ATOMIC</c>) are shown read-only.</para></remarks>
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

	/// <summary>Column of the default.</summary>
	private const int _COL_DEFAULT = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Kind of the routine: function, trigger function or procedure.</summary>
	private readonly CatalogKind _Kind;

	/// <summary>Folder that holds the routine, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the routine on the server, NULL for a new routine.</summary>
	private PostgreSqlRoutineDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlRoutineDefinition? _Loaded = null;

	/// <summary>"Privileges" page, NULL if it is not shown.</summary>
	private _PrivilegesPage? _Privileges = null;

	/// <summary>Signature before the last changes, for the privileges.</summary>
	private string? _AppliedSignature = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Parameters" page.</summary>
	private readonly CatalogEditorPage _PageParameters;

	/// <summary>"Body" page.</summary>
	private readonly CatalogEditorPage _PageBody;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Owner.</summary>
	private readonly ComboBox _ComboOwner = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Language.</summary>
	private readonly ComboBox _ComboLanguage = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Result type.</summary>
	private readonly ComboBox _ComboReturns = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Volatility.</summary>
	private readonly ComboBox _ComboVolatility = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Parallel mode.</summary>
	private readonly ComboBox _ComboParallel = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>STRICT.</summary>
	private readonly CheckBox _CheckStrict = new() { AutoSize = true };

	/// <summary>SECURITY DEFINER.</summary>
	private readonly CheckBox _CheckSecurity = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Note that the routine is dropped and created again.</summary>
	private readonly Label _LabelRecreate = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4), MaximumSize = new Size(440, 0), Visible = false };

	/// <summary>Parameters.</summary>
	private readonly DataGridView _Grid = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Add".</summary>
	private readonly Button _ButtonAdd = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove".</summary>
	private readonly Button _ButtonRemove = _PostgreSqlEditors._CreateButton();

	/// <summary>"Up".</summary>
	private readonly Button _ButtonUp = _PostgreSqlEditors._CreateButton();

	/// <summary>"Down".</summary>
	private readonly Button _ButtonDown = _PostgreSqlEditors._CreateButton();

	/// <summary>Body.</summary>
	private readonly SqlEditor _Body = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Function"/>, <see cref="PostgreSqlKinds.TriggerFunction"/> or
	///                    <see cref="CatalogKind.Procedure"/>.</param>
	/// <param name="folder">Folder that holds the routine, NULL if unknown.</param>
	/// <param name="usedNames">Names of the routines of the folder; a new routine gets another name.</param>
	/// <param name="roles">Names of the roles.</param>
	/// <param name="languages">Languages.</param>
	/// <param name="types">Data types for the result.</param>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _RoutineEditor(ICatalog catalog, string schema, CatalogKind kind, CatalogFolder? folder, IEnumerable<string> usedNames, IReadOnlyList<string> roles,
							IReadOnlyList<string> languages, IReadOnlyList<string> types, PostgreSqlRoutineDefinition? original, CatalogCommandContext? context)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Kind = kind;
		_Folder = folder;
		_Original = original;
		bool procedure = (kind == CatalogKind.Procedure);

		if(procedure)
		{
			Title = ((original is null) ? "postgresql:routine.title.newprocedure".LookUp("New Procedure")
										: "postgresql:routine.title.procedure".LookUp("Procedure Properties: $name", ("name", original.Name)));
		}
		else
		{
			Title = ((original is null) ? "postgresql:routine.title.newfunction".LookUp("New Function")
										: "postgresql:routine.title.function".LookUp("Function Properties: $name", ("name", original.Name)));
		}

		_ComboOwner.Items.AddRange(roles.Where(m => !m.StartsWith("pg_", StringComparison.Ordinal)).ToArray<object>());
		_ComboLanguage.Items.AddRange(languages.ToArray<object>());
		_ComboReturns.Items.AddRange(types.ToArray<object>());
		_ComboVolatility.Items.AddRange([PostgreSqlRoutineDefinition.VOLATILE, PostgreSqlRoutineDefinition.STABLE, PostgreSqlRoutineDefinition.IMMUTABLE]);
		_ComboParallel.Items.AddRange([PostgreSqlRoutineDefinition.UNSAFE, PostgreSqlRoutineDefinition.RESTRICTED, PostgreSqlRoutineDefinition.SAFE]);

		_PageGeneral = new("postgresql:routine.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:routine.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:routine.schema".LookUp("Schema:"), _TextSchema);
		_PageGeneral.AddField("postgresql:routine.owner".LookUp("&Owner:"), _ComboOwner);
		_PageGeneral.AddField("postgresql:routine.language".LookUp("&Language:"), _ComboLanguage);
		if(!procedure)
		{
			_PageGeneral.AddField("postgresql:routine.returns".LookUp("&Returns:"), _ComboReturns);
			_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
															Text = "postgresql:routine.returnshint".LookUp("For example integer, SETOF text or TABLE(id integer, name text).") });
			_PageGeneral.AddField("postgresql:routine.volatility".LookUp("&Volatility:"), _ComboVolatility);
			_PageGeneral.AddField("postgresql:routine.parallel".LookUp("&Parallel:"), _ComboParallel);
			_CheckStrict.Text = "postgresql:routine.strict".LookUp("S&trict (returns NULL if an argument is NULL)");
			_PageGeneral.AddField(string.Empty, _CheckStrict);
		}
		_CheckSecurity.Text = "postgresql:routine.securitydefiner".LookUp("Runs with the privileges of the o&wner (SECURITY DEFINER)");
		_PageGeneral.AddField(string.Empty, _CheckSecurity);
		_PageGeneral.AddField("postgresql:routine.comment".LookUp("C&omment:"), _TextComment);
		_PageGeneral.AddFooter(_LabelRecreate);
		if(original?.ReadOnlyReason is string reason) { _PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = reason }); }

		_PageParameters = new("postgresql:routine.page.parameters".LookUp("Parameters"));
		_Grid.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:routine.column.mode".LookUp("Mode"), 14F,
														  [PostgreSqlRoutineParameter.IN, PostgreSqlRoutineParameter.OUT, PostgreSqlRoutineParameter.INOUT,
														   PostgreSqlRoutineParameter.VARIADIC]));
		_Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:routine.column.name".LookUp("Name"), 26F));
		_Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:routine.column.type".LookUp("Type"), 30F));
		_Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:routine.column.default".LookUp("Default"), 30F));
		_ButtonAdd.Text = "postgresql:routine.add".LookUp("&Add");
		_ButtonRemove.Text = "postgresql:routine.remove".LookUp("&Remove");
		_ButtonUp.Text = "postgresql:routine.up".LookUp("&Up");
		_ButtonDown.Text = "postgresql:routine.down".LookUp("&Down");
		_PageParameters.AddFill(_PostgreSqlEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));

		_PageBody = new("postgresql:routine.page.body".LookUp("Body"));
		_PageBody.AddFill(_Body);
		context?.Configure(_Body);

		Pages = [_PageGeneral, _PageParameters, _PageBody];

		_Fill(original ?? _CreateNew(schema, kind, usedNames));
		_SetReadOnly();
		_UpdateButtons();

		foreach(Control i in new Control[] { _TextName, _TextComment, _ComboOwner, _ComboLanguage, _ComboReturns, _Body }) { i.TextChanged += _Input_Changed; }
		foreach(ComboBox i in new[] { _ComboOwner, _ComboLanguage, _ComboReturns, _ComboVolatility, _ComboParallel }) { i.SelectedIndexChanged += _Input_Changed; }
		foreach(CheckBox i in new[] { _CheckStrict, _CheckSecurity }) { i.CheckedChanged += _Input_Changed; }
		_Grid.CellValueChanged += _Input_Changed;
		_Grid.RowsRemoved += _Input_Changed;
		_Grid.CurrentCellDirtyStateChanged += (s, e) =>
		{
			if(_Grid.IsCurrentCellDirty && (_Grid.CurrentCell is DataGridViewComboBoxCell)) { _Grid.CommitEdit(DataGridViewDataErrorContexts.Commit); }
		};
		_Grid.DataError += (s, e) => e.ThrowException = false;
		_Grid.SelectionChanged += (s, e) => _UpdateButtons();
		_ButtonAdd.Click += (s, e) =>
		{
			int n = _Grid.Rows.Add(PostgreSqlRoutineParameter.IN, _NewParameterName(), "integer", string.Empty);
			_PostgreSqlEditors._Edit(_Grid, _Grid.Rows[n], _COL_NAME);
			_OnInputChanged();
		};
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

	/// <summary>Shows the editor for a new routine.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Function"/>, <see cref="PostgreSqlKinds.TriggerFunction"/> or
	///                    <see cref="CatalogKind.Procedure"/>.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlSchemaItem schema, CatalogKind kind, CatalogCommandContext context)
	{
		using _RoutineEditor editor = await _CreateNewAsync(schema, kind, context.Item, context, context.CancellationToken);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a routine.</summary>
	/// <param name="routine">Function, trigger function or procedure.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the routine no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlObjectItem routine, CatalogCommandContext context)
	{
		using _RoutineEditor editor = await _LoadAsync(routine, context, context.CancellationToken);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Creates the editor for a new routine with the page "Privileges".</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="kind">Kind of the routine.</param>
	/// <param name="item">Item the command was called for, the schema or the folder of the routines.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the editor.</returns>
	internal static async Task<_RoutineEditor> _CreateNewAsync(PostgreSqlSchemaItem schema, CatalogKind kind, ICatalogItem? item, CatalogCommandContext? context,
															   CancellationToken cancellationToken)
	{
		CatalogFolder? folder = ((item as CatalogFolder) ?? await _PostgreSqlEditors._GetFolderAsync(schema, kind, cancellationToken));
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, cancellationToken);

		_RoutineEditor rval = await _CreateEditorAsync(schema.Catalog, schema.Name, kind, folder, names, null, context, cancellationToken);
		PostgreSqlPrivileges privileges = await PostgreSqlPrivileges.CreateAsync(schema.Catalog, ((kind == CatalogKind.Procedure) ? "PROCEDURE" : "FUNCTION"), cancellationToken);
		rval._SetPrivileges(new _PrivilegesPage(privileges.GetDefault(), await PostgreSqlRoleDefinition.GetRoleNamesAsync(schema.Catalog, cancellationToken), true));
		return rval;
	}


	/// <summary>Creates the editor for a routine with the page "Privileges".</summary>
	/// <param name="routine">Function, trigger function or procedure.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the editor.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the routine no longer exists.</exception>
	internal static async Task<_RoutineEditor> _LoadAsync(PostgreSqlObjectItem routine, CatalogCommandContext? context, CancellationToken cancellationToken)
	{
		PostgreSqlRoutineDefinition original = (await PostgreSqlRoutineDefinition.LoadAsync(routine.Catalog, routine.Oid, cancellationToken)
												?? throw new InvalidOperationException("postgresql:routine.missing".LookUp("The routine $name no longer exists.", ("name", routine.DisplayName))));

		_RoutineEditor rval = await _CreateEditorAsync(routine.Catalog, original.Schema, routine.Kind, (routine.Parent as CatalogFolder), [], original, context, cancellationToken);
		rval._SetPrivileges(await _PrivilegesPage._CreateAsync(routine.Catalog, string.Empty, routine, cancellationToken));
		return rval;
	}


	/// <summary>Creates an editor with the roles, languages and types of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="kind">Kind of the routine.</param>
	/// <param name="folder">Folder that holds the routine, NULL if unknown.</param>
	/// <param name="usedNames">Names of the routines of the folder.</param>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the editor.</returns>
	internal static async Task<_RoutineEditor> _CreateEditorAsync(ICatalog catalog, string schema, CatalogKind kind, CatalogFolder? folder, IEnumerable<string> usedNames,
																  PostgreSqlRoutineDefinition? original, CatalogCommandContext? context, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(catalog, cancellationToken);
		IReadOnlyList<string> languages = await PostgreSqlRoutineDefinition.GetLanguagesAsync(catalog, cancellationToken);
		IReadOnlyList<string> types = await PostgreSqlRoutineDefinition.GetTypeNamesAsync(catalog, cancellationToken);

		return new _RoutineEditor(catalog, schema, kind, folder, usedNames, roles, languages, types, original, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new routine with a body to start from.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="usedNames">Names of the routines of the folder.</param>
	/// <returns>Returns the definition.</returns>
	private static PostgreSqlRoutineDefinition _CreateNew(string schema, CatalogKind kind, IEnumerable<string> usedNames)
	{
		if(kind == CatalogKind.Procedure)
		{
			return new(schema, _PostgreSqlEditors._GetNewName("new_procedure", usedNames), true)
			{
				Parameters = { new("id", "integer") },
				Body = "BEGIN\n    -- UPDATE ... WHERE ... = id;\n    COMMIT;\nEND;"
			};
		}
		if(kind == PostgreSqlKinds.TriggerFunction)
		{
			return new(schema, _PostgreSqlEditors._GetNewName("new_trigger_function", usedNames))
			{
				ReturnType = "trigger",
				Body = "BEGIN\n    NEW.changed_at := now();\n    RETURN NEW;\nEND;"
			};
		}
		return new(schema, _PostgreSqlEditors._GetNewName("new_function", usedNames))
		{
			Parameters = { new("a", "integer"), new("b", "integer") },
			ReturnType = "integer",
			Body = "BEGIN\n    RETURN a + b;\nEND;"
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a parameter name that is not used yet.</summary>
	/// <returns>Returns the name.</returns>
	private string _NewParameterName()
	{
		return _PostgreSqlEditors._GetNewName("p", _Grid.Rows.Cast<DataGridViewRow>().Select(m => _PostgreSqlEditors._GetText(m, _COL_NAME)));
	}


	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlRoutineDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			_ComboOwner.Text = (definition.Owner ?? string.Empty);
			_ComboLanguage.Text = definition.Language;
			_ComboReturns.Text = (definition.ReturnType ?? string.Empty);
			_ComboVolatility.SelectedItem = definition.Volatility;
			_ComboParallel.SelectedItem = definition.Parallel;
			_CheckStrict.Checked = definition.IsStrict;
			_CheckSecurity.Checked = definition.SecurityDefiner;
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_Body.Text = definition.Body.ReplaceLineEndings(Environment.NewLine);
			_Grid.Rows.Clear();
			foreach(PostgreSqlRoutineParameter i in definition.Parameters)
			{
				_Grid.Rows.Add(_PostgreSqlEditors._GetItem(_Grid.Columns[_COL_MODE], i.Mode), i.Name, i.Type, (i.Default ?? string.Empty));
			}
		}
		finally { _Filling = false; }
		_UpdateRecreate();
	}


	/// <summary>Makes the controls read-only if the routine cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		foreach(TextBox i in new[] { _TextName, _TextComment }) { i.ReadOnly = true; }
		_Body.ReadOnly = _Grid.ReadOnly = true;
		foreach(ComboBox i in new[] { _ComboOwner, _ComboLanguage, _ComboReturns }) { _PostgreSqlEditors._Lock(i, i.Text); }
		foreach(Control i in new Control[] { _ComboVolatility, _ComboParallel, _CheckStrict, _CheckSecurity }) { i.Enabled = false; }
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


	/// <summary>Moves the current parameter.</summary>
	/// <param name="offset">-1 to move it up, 1 to move it down.</param>
	private void _Move(int offset)
	{
		if(_Grid.CurrentRow is not DataGridViewRow row) { return; }

		int n = (row.Index + offset);
		if((n < 0) || (n >= _Grid.Rows.Count)) { return; }

		_Grid.EndEdit();
		_Grid.Rows.Remove(row);
		_Grid.Rows.Insert(n, row);
		_PostgreSqlEditors._Edit(_Grid, row, -1);
		_OnInputChanged();
	}


	/// <summary>Shows the note if the routine is dropped and created again.</summary>
	private void _UpdateRecreate()
	{
		bool recreate = ((_Original is not null) && (!IsReadOnly) && _GetDefinition().IsRecreated(_Original));
		_LabelRecreate.Text = "postgresql:routine.recreatehint".LookUp("The parameters or the result type change: the routine is dropped and created again. " +
																		"This fails if other objects depend on it; its privileges are granted again.");
		_LabelRecreate.Visible = recreate;
		_LabelRecreate.Tag = recreate;
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private PostgreSqlRoutineDefinition _GetDefinition()
	{
		PostgreSqlRoutineDefinition rval = (_Original?.Clone() ?? new PostgreSqlRoutineDefinition(_Schema, string.Empty, (_Kind == CatalogKind.Procedure)));
		rval.Name = _TextName.Text.Trim();
		rval.Owner = (_PostgreSqlEditors._NullIfEmpty(_ComboOwner.Text.Trim()) ?? _Original?.Owner);
		rval.Language = _ComboLanguage.Text.Trim();
		rval.ReturnType = (rval.IsProcedure ? null : _ComboReturns.Text.Trim());
		rval.Volatility = ((_ComboVolatility.SelectedItem as string) ?? PostgreSqlRoutineDefinition.VOLATILE);
		rval.Parallel = ((_ComboParallel.SelectedItem as string) ?? PostgreSqlRoutineDefinition.UNSAFE);
		rval.IsStrict = _CheckStrict.Checked;
		rval.SecurityDefiner = _CheckSecurity.Checked;
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		rval.Body = _Body.Text.ReplaceLineEndings("\n");
		rval.Parameters.Clear();
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			string mode = _PostgreSqlEditors._GetText(i, _COL_MODE);
			rval.Parameters.Add(new(_PostgreSqlEditors._GetText(i, _COL_NAME), _PostgreSqlEditors._GetText(i, _COL_TYPE),
									((mode.Length == 0) ? PostgreSqlRoutineParameter.IN : mode.ToUpperInvariant()), _PostgreSqlEditors._NullIfEmpty(_PostgreSqlEditors._GetText(i, _COL_DEFAULT))));
		}
		return rval;
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		_UpdateRecreate();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the signature of the routine as it is on the server, or of the input for a new routine.</summary>
	internal string _Signature
	{
		get { return (_AppliedSignature ?? _Original?.Signature ?? _GetDefinition().Signature); }
	}


	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the language box, for tests.</summary>
	internal ComboBox _LanguageBox
	{
		get { return _ComboLanguage; }
	}


	/// <summary>Gets the result type box, for tests.</summary>
	internal ComboBox _ReturnsBox
	{
		get { return _ComboReturns; }
	}


	/// <summary>Gets the volatility box, for tests.</summary>
	internal ComboBox _VolatilityBox
	{
		get { return _ComboVolatility; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the parameter grid, for tests.</summary>
	internal DataGridView _ParameterGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the body, for tests.</summary>
	internal SqlEditor _BodyBox
	{
		get { return _Body; }
	}


	/// <summary>Gets if the note that the routine is dropped and created again is shown, for tests.</summary>
	internal bool _RecreateNote
	{
		get { return (_LabelRecreate.Tag is true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the page "Privileges".</summary>
	/// <param name="page">Page, NULL if the privileges cannot be read; then nothing is added.</param>
	internal void _SetPrivileges(_PrivilegesPage? page)
	{
		if(page is null) { return; }

		_Privileges = page;
		Pages = [.. Pages, page.Page];
		page.ReadOnly = IsReadOnly;
		page.Changed += (s, e) => _OnInputChanged();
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
		get; private set;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return (IsReadOnly ? null : (_GetDefinition().GetError(_Original) ?? _Privileges?.Error)); }
	}


	/// <inheritdoc/>
	/// <remarks>A new routine, or one that is created again, has the default privileges, for example EXECUTE for <c>PUBLIC</c>;
	///          the statements change them to those shown.</remarks>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlRoutineDefinition definition = _GetDefinition();
		if(IsReadOnly || (definition.GetError(_Original) is not null)) { return []; }

		bool defaults = ((_Original is null) || definition.IsRecreated(_Original));
		IReadOnlyList<string> privileges = (_Privileges?.GetStatements(definition.Signature, defaults) ?? []);
		return [.. definition.GetStatements(_Original), .. privileges];
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the routine is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlRoutineDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);

		_Loaded = await PostgreSqlRoutineDefinition.LoadBySignatureAsync(_Catalog, definition.Signature, cancellationToken);
		_AppliedSignature = definition.Signature;
		if(_Privileges is not null) { await _Privileges.ReloadAsync(_Catalog, definition.Signature, cancellationToken); }
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_AppliedSignature = null;
		_Fill(_Original);
		_Privileges?.Applied();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, _Kind, _Original?.Name);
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
