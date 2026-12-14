namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the editor of SQLite indexes (New › Index…, Properties… of an index).</summary>
/// <remarks><para>Pages: "General" (name, table, unique), "Columns" (columns or expressions with sort order and collation) and
///          "Filter" (WHERE of a partial index).</para>
///          <para>SQLite cannot change indexes: a changed index is dropped and created again in one transaction. Indexes that
///          SQLite has created for constraints are only shown.</para></remarks>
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

	/// <summary>Index of the collation column of the grid.</summary>
	private const int _COL_COLLATION = 2;

	/// <summary>Collation entry for columns without a collation.</summary>
	private const string _NO_COLLATION = "(NONE)";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collations of SQLite.</summary>
	private static readonly string[] _Collations = [_NO_COLLATION, "BINARY", "NOCASE", "RTRIM"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Table.</summary>
	private readonly SqliteTableItem _Table;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Column names of the table.</summary>
	private readonly string[] _ColumnNames;

	/// <summary>Folder that holds the indexes of the table, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Names of the existing indexes of the table.</summary>
	private readonly HashSet<string> _UsedNames;

	/// <summary>Definition of the index in the database, NULL for a new index.</summary>
	private SqliteIndexDefinition? _Original;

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

	/// <summary>"Unique" check box.</summary>
	private readonly CheckBox _CheckUnique = new() { AutoSize = true };

	/// <summary>Columns.</summary>
	private readonly DataGridView _Grid = new() { AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
												  SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
												  EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>"Add Expression" button.</summary>
	private readonly Button _ButtonExpression = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>Menu of the "Add Column" button.</summary>
	private readonly ContextMenuStrip _MenuAdd = new();

	/// <summary>Condition of a partial index.</summary>
	private readonly SqlEditor _Where = new() { Multiline = true, WordWrap = true, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="table">Table.</param>
	/// <param name="columnNames">Column names of the table.</param>
	/// <param name="folder">Folder that holds the indexes of the table, NULL if unknown.</param>
	/// <param name="usedNames">Names of the existing indexes of the table; a new index gets another name.</param>
	/// <param name="original">Definition of the existing index, NULL for a new index.</param>
	/// <param name="readOnly">Determines if the index cannot be changed.</param>
	/// <param name="context">Context of the command.</param>
	internal _IndexEditor(SqliteTableItem table, string[] columnNames, CatalogFolder? folder, IEnumerable<string> usedNames, SqliteIndexDefinition? original, bool readOnly,
						  CatalogCommandContext context)
	{
		ListCommands.Attach(_Grid, _ButtonAdd, _ButtonExpression, _ButtonRemove, _ButtonUp, _ButtonDown);
		_Table = table;
		_Context = context;
		_ColumnNames = columnNames;
		_Folder = folder;
		_UsedNames = new(usedNames, StringComparer.OrdinalIgnoreCase);
		_Original = original;
		IsReadOnly = readOnly;

		Title = ((original is null) ? "sqlite:index.title.new".LookUp("New Index on $TABLE", ("TABLE", table.Name))
									: "sqlite:index.title.properties".LookUp("Index Properties: $NAME", ("NAME", original.Name)));

		_PageGeneral = new("sqlite:index.page.general".LookUp("General"));
		_PageGeneral.AddField("sqlite:index.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("sqlite:index.table".LookUp("Table:"), _TextTable);
		_CheckUnique.Text = "sqlite:index.unique".LookUp("&Unique");
		_PageGeneral.AddField(string.Empty, _CheckUnique);
		if(readOnly)
		{
			_PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
											Text = "sqlite:index.automatic".LookUp("SQLite has created this index for a constraint of the table. It cannot be changed here.") });
		}

		_PageColumns = new("sqlite:index.page.columns".LookUp("Columns"));
		_BuildGrid();
		_ButtonAdd.Text = "sqlite:index.addcolumn".LookUp("Add &Column") + " ▾";
		_ButtonExpression.Text = "sqlite:index.addexpression".LookUp("Add E&xpression");
		_ButtonRemove.Text = "sqlite:index.remove".LookUp("&Remove");
		_ButtonUp.Text = "sqlite:index.up".LookUp("&Up");
		_ButtonDown.Text = "sqlite:index.down".LookUp("&Down");
		foreach(string i in columnNames)
		{
			ToolStripMenuItem m = new(i.Replace("&", "&&"));
			m.Click += (s, e) => _AddColumn(SqliteIndexColumn.FromColumn(i), true);
			_MenuAdd.Items.Add(m);
		}

		FlowLayoutPanel buttons = new() { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
		foreach(Button i in new[] { _ButtonAdd, _ButtonExpression, _ButtonRemove, _ButtonUp, _ButtonDown })
		{
			i.Margin = new Padding(0, 0, 0, 6);
			buttons.Controls.Add(i);
		}
		TableLayoutPanel columns = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
		columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		columns.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		_Grid.Dock = DockStyle.Fill;
		columns.Controls.Add(_Grid, 0, 0);
		columns.Controls.Add(buttons, 1, 0);
		_PageColumns.AddFill(columns);

		_PageFilter = new("sqlite:index.page.filter".LookUp("Filter"));
		_PageFilter.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									   Text = "sqlite:index.wherehint".LookUp("Only rows that meet this condition are indexed (partial index). Leave it empty to index all rows.") });
		_PageFilter.AddFill(_Where);
		context.Configure(_Where);
		_Where.CompletionPrefix = ("SELECT * FROM " + table.QualifiedName + " WHERE ");

		Pages = [_PageGeneral, _PageColumns, _PageFilter];

		_Fill(original ?? new SqliteIndexDefinition(_SqliteObjects._GetSchema(table), table.Name) { Name = _GetNewName() });

		_TextName.TextChanged += _Input_Changed;
		_CheckUnique.CheckedChanged += _Input_Changed;
		_Where.TextChanged += _Input_Changed;
		_Grid.CellValueChanged += _Grid_CellValueChanged;
		_Grid.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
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

		_SetReadOnly(readOnly);
		_UpdateButtons();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the columns of the grid.</summary>
	private void _BuildGrid()
	{
		_Grid.Columns.Add(_TableEditor._SqlColumn("sqlite:index.column.expression".LookUp("Column / Expression"), 60F, _Context,
												  m => SqlCompletionPrefix.Condition(_Table.QualifiedName)));

		DataGridViewComboBoxColumn order = new() { HeaderText = "sqlite:index.column.order".LookUp("Order"), FillWeight = 20F, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
												   FlatStyle = FlatStyle.Flat };
		order.Items.AddRange("ASC", "DESC");
		_Grid.Columns.Add(order);

		DataGridViewComboBoxColumn collation = new() { HeaderText = "sqlite:index.column.collation".LookUp("Collation"), FillWeight = 20F,
													   DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox, FlatStyle = FlatStyle.Flat };
		collation.Items.AddRange(_Collations);
		_Grid.Columns.Add(collation);
	}


	/// <summary>Gets a name for a new index that is not used by the table.</summary>
	/// <returns>Returns "ix_table", with a number if the table has such an index.</returns>
	private string _GetNewName()
	{
		string rval = ("ix_" + _Table.Name);
		for(int i = 2; _UsedNames.Contains(rval); i++) { rval = ("ix_" + _Table.Name + "_" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(SqliteIndexDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = _Table.Name;
			_CheckUnique.Checked = definition.IsUnique;
			_Where.Text = (definition.Where ?? string.Empty);

			_Grid.Rows.Clear();
			foreach(SqliteIndexColumn i in definition.Columns) { _AddColumn(i, false); }
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a column to the grid.</summary>
	/// <param name="column">Column.</param>
	/// <param name="select">Determines if the row is selected and the change is reported.</param>
	private void _AddColumn(SqliteIndexColumn column, bool select)
	{
		string collation = (string.IsNullOrEmpty(column.Collation) ? _NO_COLLATION : column.Collation);
		if((_Grid.Columns[_COL_COLLATION] is DataGridViewComboBoxColumn c) && (!c.Items.Cast<object>().Any(m => string.Equals((string) m, collation, StringComparison.OrdinalIgnoreCase))))
		{
			c.Items.Add(collation);
		}
		collation = (_Grid.Columns[_COL_COLLATION] as DataGridViewComboBoxColumn)!.Items.Cast<string>().First(m => string.Equals(m, collation, StringComparison.OrdinalIgnoreCase));

		int n = _Grid.Rows.Add(column.Expression, (column.IsDescending ? "DESC" : "ASC"), collation);
		if(!select) { return; }

		_Grid.ClearSelection();
		_Grid.Rows[n].Selected = true;
		_Grid.CurrentCell = _Grid.Rows[n].Cells[_COL_EXPRESSION];
		_OnInputChanged();
	}


	/// <summary>Moves the selected row.</summary>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	private void _Move(int offset)
	{
		if(_Grid.CurrentRow is not DataGridViewRow row) { return; }

		int n = (row.Index + offset);
		if((n < 0) || (n >= _Grid.Rows.Count)) { return; }

		_Grid.EndEdit();
		_Grid.Rows.Remove(row);
		_Grid.Rows.Insert(n, row);
		_Grid.ClearSelection();
		row.Selected = true;
		_Grid.CurrentCell = row.Cells[_COL_EXPRESSION];
		_OnInputChanged();
	}


	/// <summary>Enables or disables the buttons of the columns page.</summary>
	private void _UpdateButtons()
	{
		int n = (_Grid.CurrentRow?.Index ?? -1);
		_ButtonAdd.Enabled = ((!IsReadOnly) && (_ColumnNames.Length > 0));
		_ButtonExpression.Enabled = (!IsReadOnly);
		_ButtonRemove.Enabled = ((!IsReadOnly) && (n >= 0));
		_ButtonUp.Enabled = ((!IsReadOnly) && (n > 0));
		_ButtonDown.Enabled = ((!IsReadOnly) && (n >= 0) && (n < (_Grid.Rows.Count - 1)));
	}


	/// <summary>Makes the controls read-only.</summary>
	/// <param name="readOnly">Determines if the controls are read-only.</param>
	private void _SetReadOnly(bool readOnly)
	{
		_TextName.ReadOnly = readOnly;
		_CheckUnique.Enabled = (!readOnly);
		_Grid.ReadOnly = readOnly;
		_Where.ReadOnly = readOnly;
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private SqliteIndexDefinition _GetDefinition()
	{
		SqliteIndexDefinition rval = new(_SqliteObjects._GetSchema(_Table), _Table.Name)
		{
			Name = _TextName.Text.Trim(),
			IsUnique = _CheckUnique.Checked,
			Where = (string.IsNullOrWhiteSpace(_Where.Text) ? null : _Where.Text.Trim())
		};
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			string? collation = Convert.ToString(i.Cells[_COL_COLLATION].Value);
			if(string.IsNullOrWhiteSpace(collation) || (collation == _NO_COLLATION)) { collation = null; }

			rval.Columns.Add(new((Convert.ToString(i.Cells[_COL_EXPRESSION].Value) ?? string.Empty).Trim(), collation, (Convert.ToString(i.Cells[_COL_ORDER].Value) == "DESC")));
		}
		return rval;
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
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


	/// <summary>Gets the "Unique" check box, for tests.</summary>
	internal CheckBox _UniqueBox
	{
		get { return _CheckUnique; }
	}


	/// <summary>Gets the condition editor, for tests.</summary>
	internal SqlEditor _WhereBox
	{
		get { return _Where; }
	}


	/// <summary>Gets the grid of the columns, for tests.</summary>
	internal DataGridView _ColumnsGrid
	{
		get { return _Grid; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a table column as "Add Column" does, for tests.</summary>
	/// <param name="name">Column name.</param>
	internal void _AddColumnForTest(string name)
	{
		_AddColumn(SqliteIndexColumn.FromColumn(name), true);
	}


	/// <summary>Gets the column expressions of the grid, for tests.</summary>
	/// <returns>Returns the expressions with order and collation, as in CREATE INDEX.</returns>
	internal string[] _GetColumnsForTest()
	{
		return _GetDefinition().Columns.Select(m => m.ToSql()).ToArray();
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
		get;
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return (IsReadOnly ? null : _GetDefinition().Error); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		if(IsReadOnly) { return []; }
		return _GetDefinition().GetStatements(_Original);
	}


	/// <inheritdoc/>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return _Table.Catalog.ExecuteScriptAsync(statements, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		SqliteIndexDefinition d = _GetDefinition();
		_Original = SqliteIndexDefinition.Parse(d.GetCreateStatement(), d.Schema);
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

	/// <summary>Handles the changes of the input fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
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


	/// <summary>Handles the Click event of the "Add Expression" button: a row is added and edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonExpression_Click(object? sender, EventArgs e)
	{
		_AddColumn(new SqliteIndexColumn(string.Empty), true);
		_Grid.Focus();
		_Grid.BeginEdit(true);
	}


	/// <summary>Handles the Click event of the "Remove" button.</summary>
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
