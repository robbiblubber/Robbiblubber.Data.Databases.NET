namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the editor of PostgreSQL indexes (New › Index… and Properties… of an index).</summary>
/// <remarks><para>Pages: "General" (name, table, method, UNIQUE, included columns, comment), "Columns" (column or expression,
///          order, NULL values, collation, operator class) and "Filter" (condition of a partial index).</para>
///          <para>The name and the comment are changed with ALTER INDEX and COMMENT; any other change drops the index and creates
///          it again. Indexes of constraints are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _IndexEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the expression column of the grid.</summary>
	private const int _COL_EXPRESSION = 0;

	/// <summary>Index of the order column of the grid.</summary>
	private const int _COL_ORDER = 1;

	/// <summary>Index of the NULL values column of the grid.</summary>
	private const int _COL_NULLS = 2;

	/// <summary>Index of the collation column of the grid.</summary>
	private const int _COL_COLLATION = 3;

	/// <summary>Index of the operator class column of the grid.</summary>
	private const int _COL_OPCLASS = 4;

	/// <summary>Entry of the NULL values column for NULLS FIRST.</summary>
	private const string _FIRST = "NULLS FIRST";

	/// <summary>Entry of the NULL values column for NULLS LAST.</summary>
	private const string _LAST = "NULLS LAST";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Access methods offered; any other method can be entered.</summary>
	private static readonly string[] _Methods = [PostgreSqlIndexDefinition.BTREE, "hash", "gist", "spgist", "gin", "brin"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema of the table, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Name of the table, unquoted.</summary>
	private readonly string _TableName;

	/// <summary>Quoted, qualified name of the table.</summary>
	private readonly string _QualifiedTable;

	/// <summary>Context of the command, NULL for none.</summary>
	private readonly CatalogCommandContext? _Context;

	/// <summary>Folder that holds the index, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the index in the database, NULL for a new index.</summary>
	private PostgreSqlIndexDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlIndexDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Columns" page.</summary>
	private readonly CatalogEditorPage _PageColumns;

	/// <summary>"Filter" page.</summary>
	private readonly CatalogEditorPage _PageFilter;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Access method.</summary>
	private readonly ComboBox _ComboMethod = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>"Unique" check box.</summary>
	private readonly CheckBox _CheckUnique = new() { AutoSize = true };

	/// <summary>Included columns.</summary>
	private readonly SqlTextField _TextInclude = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Note on the "General" page.</summary>
	private readonly Label _LabelNote = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Columns.</summary>
	private readonly DataGridView _Grid = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = _PostgreSqlEditors._CreateButton();

	/// <summary>"Add Expression" button.</summary>
	private readonly Button _ButtonExpression = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = _PostgreSqlEditors._CreateButton();

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = _PostgreSqlEditors._CreateButton();

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = _PostgreSqlEditors._CreateButton();

	/// <summary>Menu of the "Add Column" button.</summary>
	private readonly ContextMenuStrip _MenuAdd = new();

	/// <summary>Condition.</summary>
	private readonly SqlEditor _Where = new() { Multiline = true, WordWrap = true, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema of the table, unquoted.</param>
	/// <param name="table">Table or materialized view, unquoted.</param>
	/// <param name="columnNames">Columns of the table, unquoted.</param>
	/// <param name="folder">Folder that holds the index, NULL if unknown.</param>
	/// <param name="usedNames">Names of the indexes of the table; a new index gets another name.</param>
	/// <param name="original">Definition of the existing index, NULL for a new index.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _IndexEditor(ICatalog catalog, string schema, string table, string[] columnNames, CatalogFolder? folder, IEnumerable<string> usedNames, PostgreSqlIndexDefinition? original,
						  CatalogCommandContext? context)
	{
		_Catalog = catalog;
		_Schema = schema;
		_TableName = table;
		_QualifiedTable = (PostgreSqlLanguage.Instance.QuoteIdentifier(schema) + "." + PostgreSqlLanguage.Instance.QuoteIdentifier(table));
		_Context = context;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "postgresql:index.title.new".LookUp("New Index on $table", ("table", table))
									: "postgresql:index.title.properties".LookUp("Index Properties: $name", ("name", original.Name)));

		_PageGeneral = new("postgresql:index.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:index.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:index.table".LookUp("Table:"), _TextTable);
		_ComboMethod.Items.AddRange(_Methods);
		_PageGeneral.AddField("postgresql:index.method".LookUp("&Method:"), _ComboMethod);
		_CheckUnique.Text = "postgresql:index.unique".LookUp("&Unique");
		_PageGeneral.AddField(string.Empty, _CheckUnique);
		_PageGeneral.AddField("postgresql:index.include".LookUp("&Include:"), _TextInclude);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:index.includehint".LookUp("Columns stored in the index without being part of the key, separated by commas.") });
		_PageGeneral.AddField("postgresql:index.comment".LookUp("C&omment:"), _TextComment);
		_PageGeneral.AddFooter(_LabelNote);

		_PageColumns = new("postgresql:index.page.columns".LookUp("Columns"));
		_BuildGrid();
		_ButtonAdd.Text = "postgresql:index.addcolumn".LookUp("Add &Column") + " ▾";
		_ButtonExpression.Text = "postgresql:index.addexpression".LookUp("Add E&xpression");
		_ButtonRemove.Text = "postgresql:index.remove".LookUp("&Remove");
		_ButtonUp.Text = "postgresql:index.up".LookUp("&Up");
		_ButtonDown.Text = "postgresql:index.down".LookUp("&Down");
		foreach(string i in columnNames)
		{
			ToolStripMenuItem m = new(i.Replace("&", "&&"));
			m.Click += (s, e) => _AddColumn(PostgreSqlIndexColumn.FromColumn(i), true);
			_MenuAdd.Items.Add(m);
		}
		_PageColumns.AddFill(_PostgreSqlEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonExpression, _ButtonRemove, _ButtonUp, _ButtonDown));

		_PageFilter = new("postgresql:index.page.filter".LookUp("Filter"));
		_PageFilter.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									   Text = "postgresql:index.wherehint".LookUp("Only rows that meet this condition are indexed (partial index). Leave it empty to index all rows.") });
		_PageFilter.AddFill(_Where);
		context?.Configure(_Where);
		_Where.CompletionPrefix = SqlCompletionPrefix.Condition(_QualifiedTable);
		_PostgreSqlEditors._Configure(_TextInclude, context, () => SqlCompletionPrefix.Condition(_QualifiedTable));

		Pages = [_PageGeneral, _PageColumns, _PageFilter];

		_Fill(original ?? new PostgreSqlIndexDefinition(schema, table, _PostgreSqlEditors._GetNewName(table + "_idx", usedNames)));
		_SetReadOnly();

		_TextName.TextChanged += _Input_Changed;
		_ComboMethod.TextChanged += _Input_Changed;
		_CheckUnique.CheckedChanged += _Input_Changed;
		_TextInclude.TextChanged += _Input_Changed;
		_TextComment.TextChanged += _Input_Changed;
		_Where.TextChanged += _Input_Changed;
		_Grid.CellValueChanged += (s, e) => _OnInputChanged();
		_Grid.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
		_Grid.DataError += (s, e) => e.ThrowException = false;
		_Grid.SelectionChanged += (s, e) => _UpdateButtons();
		_ButtonAdd.Click += (s, e) =>
		{
			ThemeManager.Apply(_MenuAdd, ThemeManager.GetTheme(_ButtonAdd));
			_MenuAdd.Show(_ButtonAdd, new Point(0, _ButtonAdd.Height));
		};
		_ButtonExpression.Click += _ButtonExpression_Click;
		_ButtonRemove.Click += _ButtonRemove_Click;
		_ButtonUp.Click += (s, e) => _Move(-1);
		_ButtonDown.Click += (s, e) => _Move(1);

		_UpdateButtons();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new index of a table or materialized view.</summary>
	/// <param name="table">Table or materialized view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _PostgreSqlEditors._GetFolderAsync(table, CatalogKind.Index, context.CancellationToken);
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, context.CancellationToken);
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();

		using _IndexEditor editor = new(table.Catalog, table.Schema, table.Name, columns, folder, names, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an index.</summary>
	/// <param name="index">Index.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the index no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlObjectItem index, CatalogCommandContext context)
	{
		PostgreSqlTableItem table = (_PostgreSqlEditors._GetOwner(index) ?? throw new InvalidOperationException("The index has no table."));
		PostgreSqlIndexDefinition original = (await PostgreSqlIndexDefinition.LoadAsync(index.Catalog, (index.Schema ?? table.Schema), index.Name, context.CancellationToken)
											  ?? throw new InvalidOperationException("postgresql:index.missing".LookUp("The index $name no longer exists.", ("name", index.QualifiedName))));
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();

		using _IndexEditor editor = new(index.Catalog, original.Schema, original.Table, columns, (index.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the columns of the grid.</summary>
	private void _BuildGrid()
	{
		_Grid.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:index.column.expression".LookUp("Column / Expression"), 40F, _Context, m => SqlCompletionPrefix.Condition(_QualifiedTable)));
		_Grid.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:index.column.order".LookUp("Order"), 12F, ["ASC", "DESC"]));
		_Grid.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:index.column.nulls".LookUp("NULL Values"), 16F, [string.Empty, _FIRST, _LAST]));
		_Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:index.column.collation".LookUp("Collation"), 14F));
		_Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:index.column.opclass".LookUp("Operator Class"), 18F));
	}


	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlIndexDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = definition.QualifiedTable;
			_ComboMethod.Text = definition.Method;
			_CheckUnique.Checked = definition.IsUnique;
			_TextInclude.Text = _PostgreSqlEditors._JoinNames(definition.Include);
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_Where.Text = (definition.Where ?? string.Empty);
			_Grid.Rows.Clear();
			foreach(PostgreSqlIndexColumn i in definition.Columns) { _AddColumn(i, false); }

			_LabelNote.Text = ((_Original?.ReadOnlyReason is string reason) ? reason
							   : (_Original is null) ? string.Empty
							   : "postgresql:index.rebuildhint".LookUp("Changes other than the name and the comment drop the index and create it again."));
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a column to the grid.</summary>
	/// <param name="column">Column.</param>
	/// <param name="select">Determines if the row is selected and the change is reported.</param>
	private void _AddColumn(PostgreSqlIndexColumn column, bool select)
	{
		string nulls = column.NullsFirst switch { true => _FIRST, false => _LAST, _ => string.Empty };
		int n = _Grid.Rows.Add(column.Expression, (column.IsDescending ? "DESC" : "ASC"), nulls, (column.Collation ?? string.Empty), (column.OperatorClass ?? string.Empty));
		if(!select) { return; }

		_PostgreSqlEditors._Edit(_Grid, _Grid.Rows[n], -1);
		_OnInputChanged();
	}


	/// <summary>Moves the current column.</summary>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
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


	/// <summary>Enables or disables the buttons.</summary>
	private void _UpdateButtons()
	{
		int n = (_Grid.CurrentRow?.Index ?? -1);
		_ButtonAdd.Enabled = ((!IsReadOnly) && (_MenuAdd.Items.Count > 0));
		_ButtonExpression.Enabled = (!IsReadOnly);
		_ButtonRemove.Enabled = ((!IsReadOnly) && (n >= 0));
		_ButtonUp.Enabled = ((!IsReadOnly) && (n > 0));
		_ButtonDown.Enabled = ((!IsReadOnly) && (n >= 0) && (n < (_Grid.Rows.Count - 1)));
	}


	/// <summary>Makes the controls read-only if the index cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		_TextName.ReadOnly = _TextInclude.ReadOnly = _TextComment.ReadOnly = _Where.ReadOnly = _Grid.ReadOnly = true;
		_PostgreSqlEditors._Lock(_ComboMethod, _ComboMethod.Text);
		_CheckUnique.Enabled = false;
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private PostgreSqlIndexDefinition _GetDefinition()
	{
		PostgreSqlIndexDefinition rval = new(_Schema, _TableName, _TextName.Text.Trim())
		{
			Method = _ComboMethod.Text.Trim(),
			IsUnique = _CheckUnique.Checked,
			Where = _PostgreSqlEditors._NullIfEmpty(_Where.Text.Trim()),
			Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"))
		};
		rval.Include.AddRange(_PostgreSqlEditors._SplitNames(_TextInclude.Text));
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			string nulls = _PostgreSqlEditors._GetText(i, _COL_NULLS);
			rval.Columns.Add(new PostgreSqlIndexColumn(_PostgreSqlEditors._GetText(i, _COL_EXPRESSION))
			{
				IsDescending = (_PostgreSqlEditors._GetText(i, _COL_ORDER) == "DESC"),
				NullsFirst = nulls switch { _FIRST => true, _LAST => false, _ => null },
				Collation = _PostgreSqlEditors._NullIfEmpty(_PostgreSqlEditors._GetText(i, _COL_COLLATION)),
				OperatorClass = _PostgreSqlEditors._NullIfEmpty(_PostgreSqlEditors._GetText(i, _COL_OPCLASS))
			});
		}
		return rval;
	}


	/// <summary>Updates the buttons and raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		_UpdateButtons();
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the method field, for tests.</summary>
	internal ComboBox _MethodBox
	{
		get { return _ComboMethod; }
	}


	/// <summary>Gets the "Unique" check box, for tests.</summary>
	internal CheckBox _UniqueBox
	{
		get { return _CheckUnique; }
	}


	/// <summary>Gets the field of the included columns, for tests.</summary>
	internal TextBoxBase _IncludeBox
	{
		get { return _TextInclude; }
	}


	/// <summary>Gets the condition, for tests.</summary>
	internal SqlEditor _WhereBox
	{
		get { return _Where; }
	}


	/// <summary>Gets the grid, for tests.</summary>
	internal DataGridView _ColumnsGrid
	{
		get { return _Grid; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a column as the menu of "Add Column" does, for tests.</summary>
	/// <param name="name">Name, unquoted.</param>
	internal void _AddColumnForTest(string name)
	{
		_AddColumn(PostgreSqlIndexColumn.FromColumn(name), true);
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
	/// <remarks>The statements are executed in one transaction; then the index is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlIndexDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlIndexDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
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
		return new(true, _Folder, CatalogKind.Index, _Original?.Name);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		_MenuAdd.Dispose();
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


	/// <summary>Handles the CurrentCellDirtyStateChanged event of the grid: combo box cells are committed at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if(_Grid.IsCurrentCellDirty && (_Grid.CurrentCell is DataGridViewComboBoxCell)) { _Grid.CommitEdit(DataGridViewDataErrorContexts.Commit); }
	}


	/// <summary>Handles the Click event of the "Add Expression" button: an empty row is added and edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonExpression_Click(object? sender, EventArgs e)
	{
		_AddColumn(new PostgreSqlIndexColumn(string.Empty), true);
		if(_Grid.Rows.Count > 0) { _PostgreSqlEditors._Edit(_Grid, _Grid.Rows[^1], _COL_EXPRESSION); }
	}


	/// <summary>Handles the Click event of the "Remove" button: the current column is removed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonRemove_Click(object? sender, EventArgs e)
	{
		if(_Grid.CurrentRow is not DataGridViewRow row) { return; }

		_Grid.EndEdit();
		_Grid.Rows.Remove(row);
		_OnInputChanged();
	}
}
