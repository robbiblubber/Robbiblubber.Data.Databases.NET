namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Globalization;
using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server tables, with the pages General, Columns, Constraints and Foreign Keys.</summary>
/// <remarks>The rows of the grids keep the columns and constraints they show, so renamed columns and constraints are told from
///          new ones; the definition is read from the grids each time it is needed.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TableEditor: _DefinitionEditor<SqlServerTableDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the name.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Column of the data type.</summary>
	private const int _COL_TYPE = 1;

	/// <summary>Column of the primary key.</summary>
	private const int _COL_KEY = 2;

	/// <summary>Column of NOT NULL.</summary>
	private const int _COL_NOTNULL = 3;

	/// <summary>Column of the default.</summary>
	private const int _COL_DEFAULT = 4;

	/// <summary>Column of the identity.</summary>
	private const int _COL_IDENTITY = 5;

	/// <summary>Column of the expression of computed columns.</summary>
	private const int _COL_COMPUTED = 6;

	/// <summary>Column of PERSISTED.</summary>
	private const int _COL_PERSISTED = 7;

	/// <summary>Column of the collation.</summary>
	private const int _COL_COLLATION = 8;

	/// <summary>Column of the comment.</summary>
	private const int _COL_COMMENT = 9;

	/// <summary>Column of the kind of a constraint.</summary>
	private const int _CON_KIND = 0;

	/// <summary>Column of the name of a constraint.</summary>
	private const int _CON_NAME = 1;

	/// <summary>Column of the columns or condition of a constraint.</summary>
	private const int _CON_DEFINITION = 2;

	/// <summary>Column of the name of a foreign key.</summary>
	private const int _FK_NAME = 0;

	/// <summary>Column of the columns of a foreign key.</summary>
	private const int _FK_COLUMNS = 1;

	/// <summary>Column of the referenced table of a foreign key.</summary>
	private const int _FK_TABLE = 2;

	/// <summary>Column of the referenced columns of a foreign key.</summary>
	private const int _FK_REFERENCES = 3;

	/// <summary>Column of the action on delete.</summary>
	private const int _FK_DELETE = 4;

	/// <summary>Column of the action on update.</summary>
	private const int _FK_UPDATE = 5;

	/// <summary>Index of the page Columns.</summary>
	private const int _PAGE_COLUMNS = 1;

	/// <summary>Index of the page Constraints.</summary>
	private const int _PAGE_CONSTRAINTS = 2;

	/// <summary>Index of the page Foreign Keys.</summary>
	private const int _PAGE_KEYS = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition of a new table, NULL for an existing table.</summary>
	private readonly SqlServerTableDefinition? _New;

	/// <summary>Columns of the primary key in their order, as the rows of the column grid hold them.</summary>
	private readonly List<SqlServerColumnDefinition> _KeyOrder = [];

	/// <summary>Name field.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema field.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Field of the name of the primary key.</summary>
	private readonly TextBox _TextKeyName = new();

	/// <summary>Check box of a clustered primary key.</summary>
	private readonly CheckBox _CheckClustered = new() { AutoSize = true };

	/// <summary>Comment field.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 72, AcceptsReturn = true };

	/// <summary>Grid of the columns.</summary>
	private readonly DataGridView _GridColumns = _SqlServerEditors._CreateGrid();

	/// <summary>Grid of the UNIQUE and CHECK constraints.</summary>
	private readonly DataGridView _GridConstraints = _SqlServerEditors._CreateGrid();

	/// <summary>Grid of the foreign keys.</summary>
	private readonly DataGridView _GridKeys = _SqlServerEditors._CreateGrid();

	/// <summary>Buttons of the columns: add, remove, up, down.</summary>
	private readonly Button[] _ColumnButtons;

	/// <summary>Buttons of the constraints: add UNIQUE, add CHECK, remove.</summary>
	private readonly Button[] _ConstraintButtons;

	/// <summary>Buttons of the foreign keys: add, remove.</summary>
	private readonly Button[] _KeyButtons;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the table, NULL if unknown.</param>
	/// <param name="usedNames">Names of the tables of the folder; a new table gets another name.</param>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the SQL fields.</param>
	internal _TableEditor(ICatalog catalog, string? database, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, SqlServerTableDefinition? original,
						  CatalogCommandContext? context = null): base(catalog, database, folder, CatalogKind.Table, original)
	{
		Title = ((original is null) ? "sqlserver:table.title.new".LookUp("New Table") : "sqlserver:table.title.properties".LookUp("Table Properties: $name", ("name", original.Name)));

		// general
		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("sqlserver:editor.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("sqlserver:table.keyname".LookUp("&Primary key name:"), _TextKeyName);
		_SqlServerEditors._AddHint(general, "sqlserver:table.keynamehint".LookUp("Empty to let SQL Server choose a name. The columns of the key are checked on the Columns page."));
		_CheckClustered.Text = "sqlserver:table.clustered".LookUp("Primary key is c&lustered (the table is stored in the order of the key)");
		general.AddField(string.Empty, _CheckClustered);
		general.AddField("sqlserver:table.comment".LookUp("&Comment:"), _TextComment);
		_SqlServerEditors._AddFooter(general, original?.ReadOnlyReason ?? ((original is null) ? null :
											  "sqlserver:table.alterhint".LookUp("Changes are written with ALTER TABLE in one transaction; if a statement fails, nothing is changed.")));

		// columns
		CatalogEditorPage columns = new("sqlserver:table.page.columns".LookUp("Columns"));
		_GridColumns.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:table.column.name".LookUp("Name"), 14F));
		_GridColumns.Columns.Add(_SqlServerEditors._SqlColumn("sqlserver:table.column.type".LookUp("Data type"), 13F, context, m => SqlCompletionPrefix.DATA_TYPE));
		_GridColumns.Columns.Add(_SqlServerEditors._CheckColumn("sqlserver:table.column.key".LookUp("Key"), 5F));
		_GridColumns.Columns.Add(_SqlServerEditors._CheckColumn("sqlserver:table.column.notnull".LookUp("Not Null"), 6F));
		_GridColumns.Columns.Add(_SqlServerEditors._SqlColumn("sqlserver:table.column.default".LookUp("Default"), 11F, context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:table.column.identity".LookUp("Identity"), 7F));
		_GridColumns.Columns.Add(_SqlServerEditors._SqlColumn("sqlserver:table.column.computed".LookUp("Computed As"), 13F, context, m => _GetColumnsPrefix()));
		_GridColumns.Columns.Add(_SqlServerEditors._CheckColumn("sqlserver:table.column.persisted".LookUp("Persisted"), 6F));
		_GridColumns.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:table.column.collation".LookUp("Collation"), 10F));
		_GridColumns.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:table.column.comment".LookUp("Comment"), 15F));
		_ColumnButtons = [_SqlServerEditors._CreateButton("sqlserver:table.addcolumn".LookUp("Add &Column")), _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove")),
						  _SqlServerEditors._CreateButton("sqlserver:editor.up".LookUp("&Up")), _SqlServerEditors._CreateButton("sqlserver:editor.down".LookUp("&Down"))];
		_ColumnButtons[2].Visible = _ColumnButtons[3].Visible = (original is null);
		columns.AddFill(_SqlServerEditors._CreateGridPanel(_GridColumns, _ColumnButtons));
		_SqlServerEditors._AddHint(columns, (original is null)
											? "sqlserver:table.columnhint.new".LookUp("Identity: seed and increment, for example 1, 1. A computed column has no data type. Collation: empty for that of the database.")
											: "sqlserver:table.columnhint".LookUp("New columns are added at the end; SQL Server cannot change the order of columns. Identity: seed and increment, for example 1, 1. A computed column that changes is dropped and added again."));

		// constraints
		CatalogEditorPage constraints = new("sqlserver:table.page.constraints".LookUp("Constraints"));
		DataGridViewTextBoxColumn kind = _SqlServerEditors._TextColumn("sqlserver:table.constraint.kind".LookUp("Kind"), 12F);
		kind.ReadOnly = true;
		_GridConstraints.Columns.Add(kind);
		_GridConstraints.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:table.constraint.name".LookUp("Name"), 25F));
		_GridConstraints.Columns.Add(_SqlServerEditors._SqlColumn("sqlserver:table.constraint.definition".LookUp("Columns / Condition"), 63F, context, m => _GetColumnsPrefix()));
		_ConstraintButtons = [_SqlServerEditors._CreateButton("sqlserver:table.addunique".LookUp("Add &UNIQUE")), _SqlServerEditors._CreateButton("sqlserver:table.addcheck".LookUp("Add C&HECK")),
							  _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove"))];
		constraints.AddFill(_SqlServerEditors._CreateGridPanel(_GridConstraints, _ConstraintButtons));
		_SqlServerEditors._AddHint(constraints, "sqlserver:table.constrainthint".LookUp("UNIQUE: the columns, separated by commas. CHECK: the condition. Empty names let SQL Server choose one. The primary key is set on the Columns page."));

		// foreign keys
		CatalogEditorPage keys = new("sqlserver:table.page.foreignkeys".LookUp("Foreign Keys"));
		_GridKeys.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:table.foreignkey.name".LookUp("Name"), 16F));
		_GridKeys.Columns.Add(_SqlServerEditors._SqlColumn("sqlserver:table.foreignkey.columns".LookUp("Columns"), 18F, context, m => _GetColumnsPrefix()));
		_GridKeys.Columns.Add(_SqlServerEditors._SqlColumn("sqlserver:table.foreignkey.table".LookUp("References Table"), 18F, context, m => SqlCompletionPrefix.TABLE));
		_GridKeys.Columns.Add(_SqlServerEditors._SqlColumn("sqlserver:table.foreignkey.references".LookUp("Referenced Columns"), 18F, context,
														   m => ((_SqlServerEditors._GetText(m, _FK_TABLE) is string t && (t.Length > 0)) ? SqlCompletionPrefix.Condition(t) : SqlCompletionPrefix.EXPRESSION)));
		_GridKeys.Columns.Add(_SqlServerEditors._ComboColumn("sqlserver:table.foreignkey.ondelete".LookUp("On Delete"), 15F, ["", .. SqlServerForeignKey.Actions]));
		_GridKeys.Columns.Add(_SqlServerEditors._ComboColumn("sqlserver:table.foreignkey.onupdate".LookUp("On Update"), 15F, ["", .. SqlServerForeignKey.Actions]));
		_KeyButtons = [_SqlServerEditors._CreateButton("sqlserver:table.addforeignkey".LookUp("Add &Foreign Key")), _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove"))];
		keys.AddFill(_SqlServerEditors._CreateGridPanel(_GridKeys, _KeyButtons));
		_SqlServerEditors._AddHint(keys, "sqlserver:table.foreignkeyhint".LookUp("Columns are separated by commas. Leave the referenced columns empty to reference the primary key. Empty actions are NO ACTION."));
		Pages = [general, columns, constraints, keys];

		if(original is null) { _New = SqlServerTableDefinition.CreateNew(database, schema, _SqlServerEditors._GetNewName("NewTable", usedNames)); }
		_Show(original ?? _New!);
		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextKeyName.ReadOnly = _TextComment.ReadOnly = true;
			_CheckClustered.Enabled = false;
			_GridColumns.ReadOnly = _GridConstraints.ReadOnly = _GridKeys.ReadOnly = true;
			foreach(Button i in _ColumnButtons.Concat(_ConstraintButtons).Concat(_KeyButtons)) { i.Enabled = false; }
		}

		_Watch(_TextName, _TextKeyName, _CheckClustered, _TextComment);
		_GridColumns.CellValueChanged += _GridColumns_CellValueChanged;
		_SqlServerEditors._WatchGrid(_GridColumns, _OnInputChanged);
		_SqlServerEditors._WatchGrid(_GridConstraints, _OnInputChanged);
		_SqlServerEditors._WatchGrid(_GridKeys, _OnInputChanged);
		_ColumnButtons[0].Click += (s, e) => _SqlServerEditors._Edit(_GridColumns, _AddColumn(new SqlServerColumnDefinition(_GetNewColumnName(), "nvarchar(50)")), _COL_NAME);
		_ColumnButtons[1].Click += (s, e) => _RemoveRow(_GridColumns);
		_ColumnButtons[2].Click += (s, e) => { if(_SqlServerEditors._Move(_GridColumns, -1)) { _OnInputChanged(); } };
		_ColumnButtons[3].Click += (s, e) => { if(_SqlServerEditors._Move(_GridColumns, 1)) { _OnInputChanged(); } };
		_ConstraintButtons[0].Click += (s, e) => _SqlServerEditors._Edit(_GridConstraints, _AddConstraint(new SqlServerUniqueConstraint([])), _CON_DEFINITION);
		_ConstraintButtons[1].Click += (s, e) => _SqlServerEditors._Edit(_GridConstraints, _AddConstraint(new SqlServerCheckConstraint(string.Empty)), _CON_DEFINITION);
		_ConstraintButtons[2].Click += (s, e) => _RemoveRow(_GridConstraints);
		_KeyButtons[0].Click += (s, e) => _SqlServerEditors._Edit(_GridKeys, _AddKey(new SqlServerForeignKey([], string.Empty)), _FK_COLUMNS);
		_KeyButtons[1].Click += (s, e) => _RemoveRow(_GridKeys);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new table.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _SqlServerEditors._GetFolderAsync(context.Item, CatalogKind.Table, context.CancellationToken);
		using _TableEditor editor = new(schema.Catalog, _SqlServerEditors._Database(schema.Database), schema.Name, folder,
										await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an existing table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="context">Context of the command.</param>
	/// <param name="column">Column that is selected, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added.</param>
	/// <param name="constraint">Constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added, NULL for none.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the table no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerTableItem table, CatalogCommandContext context, string? column = null, bool newColumn = false,
																string? constraint = null, CatalogConstraintType? newConstraint = null)
	{
		string? database = _SqlServerEditors._Database(table.Database);
		SqlServerTableDefinition original = (await SqlServerTableDefinition.LoadAsync(table.Catalog, database, table.Schema.Name, table.Name, context.CancellationToken) ??
											 throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", table.QualifiedName))));
		using _TableEditor editor = new(table.Catalog, database, table.Schema.Name, (table.Parent as CatalogFolder), [], original, context);
		int page = editor._Select(column, newColumn, constraint, newConstraint);
		return CatalogObjectDialog.Show(editor, context, page);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the field of the name of the primary key, for tests.</summary>
	internal TextBox _KeyNameBox
	{
		get { return _TextKeyName; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the grid of the columns, for tests.</summary>
	internal DataGridView _ColumnsGrid
	{
		get { return _GridColumns; }
	}


	/// <summary>Gets the grid of the constraints, for tests.</summary>
	internal DataGridView _ConstraintsGrid
	{
		get { return _GridConstraints; }
	}


	/// <summary>Gets the grid of the foreign keys, for tests.</summary>
	internal DataGridView _KeysGrid
	{
		get { return _GridKeys; }
	}


	/// <summary>Gets the selected row of the page that was opened, for tests.</summary>
	internal DataGridViewRow? _SelectedRow
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a column, for tests and the command New › Column….</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row of the column.</returns>
	internal DataGridViewRow _AddColumn(SqlServerColumnDefinition column)
	{
		DataGridViewRow rval = _AddColumnRow(column, false);
		_OnInputChanged();
		return rval;
	}


	/// <summary>Adds a UNIQUE or CHECK constraint, for tests and the commands New › UNIQUE… and CHECK….</summary>
	/// <param name="constraint">Constraint.</param>
	/// <returns>Returns the row of the constraint.</returns>
	internal DataGridViewRow _AddConstraint(SqlServerTableConstraint constraint)
	{
		int n = constraint switch
		{
			SqlServerUniqueConstraint u => _AddRow(_GridConstraints, constraint, "UNIQUE", (u.Name ?? string.Empty), string.Join(", ", u.Columns)),
			SqlServerCheckConstraint c => _AddRow(_GridConstraints, constraint, "CHECK", (c.Name ?? string.Empty), c.Expression),
			_ => throw new ArgumentException("The constraint is no UNIQUE or CHECK constraint.", nameof(constraint))
		};
		_OnInputChanged();
		return _GridConstraints.Rows[n];
	}


	/// <summary>Adds a foreign key, for tests and the command New › Foreign Key….</summary>
	/// <param name="key">Foreign key.</param>
	/// <returns>Returns the row of the foreign key.</returns>
	internal DataGridViewRow _AddKey(SqlServerForeignKey key)
	{
		int n = _AddRow(_GridKeys, key, (key.Name ?? string.Empty), string.Join(", ", key.Columns), key.Table, string.Join(", ", key.ReferencedColumns), (key.OnDelete ?? string.Empty), (key.OnUpdate ?? string.Empty));
		_OnInputChanged();
		return _GridKeys.Rows[n];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits a list of column names separated by commas.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the names without brackets.</returns>
	private static List<string> _SplitNames(string text)
	{
		return text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(m => (m.StartsWith('[') && m.EndsWith(']')) ? m[1..^1].Replace("]]", "]", StringComparison.Ordinal) : m).ToList();
	}


	/// <summary>Gets the text of a cell, NULL for an empty cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column.</param>
	/// <returns>Returns the text.</returns>
	private static string? _GetValue(DataGridViewRow row, int column)
	{
		return _SqlServerEditors._NullIfEmpty(_SqlServerEditors._GetText(row, column));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Selects the row that a command opened the editor for, or adds a column or constraint.</summary>
	/// <param name="column">Column that is selected, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added.</param>
	/// <param name="constraint">Constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added, NULL for none.</param>
	/// <returns>Returns the index of the page to show.</returns>
	private int _Select(string? column, bool newColumn, string? constraint, CatalogConstraintType? newConstraint)
	{
		if((!IsReadOnly) && newColumn)
		{
			_SelectedRow = _AddColumn(new SqlServerColumnDefinition(_GetNewColumnName(), "nvarchar(50)"));
			return _PAGE_COLUMNS;
		}
		if((!IsReadOnly) && (newConstraint is CatalogConstraintType type) && (type != CatalogConstraintType.PRIMARY_KEY))
		{
			_SelectedRow = type switch
			{
				CatalogConstraintType.UNIQUE => _AddConstraint(new SqlServerUniqueConstraint([])),
				CatalogConstraintType.CHECK => _AddConstraint(new SqlServerCheckConstraint(string.Empty)),
				_ => _AddKey(new SqlServerForeignKey([], string.Empty))
			};
			return ((type == CatalogConstraintType.FOREIGN_KEY) ? _PAGE_KEYS : _PAGE_CONSTRAINTS);
		}
		if(column is not null)
		{
			_SelectedRow = _GridColumns.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => string.Equals(_SqlServerEditors._GetText(m, _COL_NAME), column, StringComparison.OrdinalIgnoreCase));
			return _PAGE_COLUMNS;
		}
		if(constraint is not null)
		{
			_SelectedRow = _GridConstraints.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => ((SqlServerTableConstraint) m.Tag!).OriginalName == constraint);
			if(_SelectedRow is not null) { return _PAGE_CONSTRAINTS; }
			_SelectedRow = _GridKeys.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => ((SqlServerTableConstraint) m.Tag!).OriginalName == constraint);
			return ((_SelectedRow is null) ? 0 : _PAGE_KEYS);
		}
		return 0;
	}


	/// <summary>Gets the prefix for the completion of column names of the table.</summary>
	/// <returns>Returns the prefix.</returns>
	private string _GetColumnsPrefix()
	{
		return SqlCompletionPrefix.Columns(SqlServerLanguage.Instance, _TextName.Text.Trim(), _GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _SqlServerEditors._GetText(m, _COL_NAME)));
	}


	/// <summary>Gets a name for a new column that the table does not have.</summary>
	/// <returns>Returns the name.</returns>
	private string _GetNewColumnName()
	{
		HashSet<string> names = new(_GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _SqlServerEditors._GetText(m, _COL_NAME)), StringComparer.OrdinalIgnoreCase);
		string rval = "column1";
		for(int i = 2; names.Contains(rval); i++) { rval = ("column" + i.ToString(CultureInfo.InvariantCulture)); }
		return rval;
	}


	/// <summary>Adds the row of a column.</summary>
	/// <param name="column">Column.</param>
	/// <param name="key">Determines if the column belongs to the primary key.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumnRow(SqlServerColumnDefinition column, bool key)
	{
		int n = _AddRow(_GridColumns, column, column.Name, column.DataType, key, column.IsNotNull, (column.Default ?? string.Empty), (column.Identity ?? string.Empty), (column.Computed ?? string.Empty),
									  column.IsPersisted, (column.Collation ?? string.Empty), (column.Comment ?? string.Empty));
		DataGridViewRow rval = _GridColumns.Rows[n];
		if(column.IsFixed)
		{
			rval.ReadOnly = true;
			rval.DefaultCellStyle.ForeColor = SystemColors.GrayText;
		}
		return rval;
	}


	/// <summary>Adds a row to a grid with the column or constraint it shows. The grid reports no change while the row has no
	///          column or constraint yet; the caller reports the change.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="tag">Column or constraint of the row.</param>
	/// <param name="values">Values of the cells.</param>
	/// <returns>Returns the index of the row.</returns>
	private int _AddRow(DataGridView grid, object tag, params object[] values)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int rval = grid.Rows.Add(values);
			grid.Rows[rval].Tag = tag;
			return rval;
		}
		finally { _Filling = filling; }
	}


	/// <summary>Removes the selected row of a grid.</summary>
	/// <param name="grid">Grid.</param>
	private void _RemoveRow(DataGridView grid)
	{
		if(grid.SelectedRows.Count == 0) { return; }

		grid.EndEdit();
		if(grid.SelectedRows[0].Tag is SqlServerColumnDefinition column) { _KeyOrder.Remove(column); }
		grid.Rows.Remove(grid.SelectedRows[0]);
		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerTableDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextSchema.Text = definition.Schema;
		_TextKeyName.Text = (definition.PrimaryKeyName ?? string.Empty);
		_CheckClustered.Checked = definition.PrimaryKeyClustered;
		_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);

		_GridColumns.Rows.Clear();
		_KeyOrder.Clear();
		foreach(SqlServerColumnDefinition i in definition.Columns)
		{
			SqlServerColumnDefinition column = i.Clone();
			_AddColumnRow(column, definition.PrimaryKey.Contains(i.Name, StringComparer.OrdinalIgnoreCase));
		}
		foreach(string i in definition.PrimaryKey)
		{
			if(_GridColumns.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => string.Equals(((SqlServerColumnDefinition) m.Tag!).Name, i, StringComparison.OrdinalIgnoreCase)) is DataGridViewRow row)
			{
				_KeyOrder.Add((SqlServerColumnDefinition) row.Tag!);
			}
		}

		_GridConstraints.Rows.Clear();
		foreach(SqlServerTableConstraint i in definition.Uniques.Cast<SqlServerTableConstraint>().Concat(definition.Checks)) { _AddConstraint(i.Clone()); }
		_GridKeys.Rows.Clear();
		foreach(SqlServerForeignKey i in definition.ForeignKeys)
		{
			foreach(int j in new[] { _FK_DELETE, _FK_UPDATE })
			{
				if(i.OnDelete is string d) { _SqlServerEditors._AddItem((DataGridViewComboBoxColumn) _GridKeys.Columns[j], d); }
				if(i.OnUpdate is string u) { _SqlServerEditors._AddItem((DataGridViewComboBoxColumn) _GridKeys.Columns[j], u); }
			}
			_AddKey((SqlServerForeignKey) i.Clone());
		}
	}


	/// <inheritdoc/>
	protected override SqlServerTableDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerTableDefinition rval = (_Original ?? _New!).Clone();
		rval.Name = _TextName.Text.Trim();
		rval.PrimaryKeyName = _SqlServerEditors._NullIfEmpty(_TextKeyName.Text.Trim());
		rval.PrimaryKeyClustered = _CheckClustered.Checked;
		rval.Comment = _SqlServerEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n").Trim());

		rval.Columns = [];
		List<SqlServerColumnDefinition> keys = [];
		Dictionary<SqlServerColumnDefinition, SqlServerColumnDefinition> copies = [];
		foreach(DataGridViewRow i in _GridColumns.Rows)
		{
			SqlServerColumnDefinition tag = (SqlServerColumnDefinition) i.Tag!, column = tag.Clone();
			copies[tag] = column;
			if(!tag.IsFixed)
			{
				column.Name = _SqlServerEditors._GetText(i, _COL_NAME);
				column.DataType = _SqlServerEditors._GetText(i, _COL_TYPE);
				column.IsNotNull = (i.Cells[_COL_NOTNULL].Value is true);
				column.Default = _GetValue(i, _COL_DEFAULT);
				column.Identity = _GetValue(i, _COL_IDENTITY);
				column.Computed = _GetValue(i, _COL_COMPUTED);
				column.IsPersisted = (i.Cells[_COL_PERSISTED].Value is true);
				column.Collation = _GetValue(i, _COL_COLLATION);
				column.Comment = _GetValue(i, _COL_COMMENT);
			}
			rval.Columns.Add(column);
			if(i.Cells[_COL_KEY].Value is true) { keys.Add(tag); }
		}
		rval.PrimaryKey = _KeyOrder.Where(keys.Contains).Concat(keys.Where(m => !_KeyOrder.Contains(m))).Select(m => copies[m].Name).ToList();

		rval.Uniques = [];
		rval.Checks = [];
		foreach(DataGridViewRow i in _GridConstraints.Rows)
		{
			SqlServerTableConstraint constraint = ((SqlServerTableConstraint) i.Tag!).Clone();
			constraint.Name = _GetValue(i, _CON_NAME);
			switch(constraint)
			{
				case SqlServerUniqueConstraint u:
					u.Columns.Clear();
					u.Columns.AddRange(_SplitNames(_SqlServerEditors._GetText(i, _CON_DEFINITION)));
					rval.Uniques.Add(u);
					break;
				case SqlServerCheckConstraint c:
					c.Expression = _SqlServerEditors._GetText(i, _CON_DEFINITION);
					rval.Checks.Add(c);
					break;
			}
		}

		rval.ForeignKeys = [];
		foreach(DataGridViewRow i in _GridKeys.Rows)
		{
			SqlServerForeignKey key = (SqlServerForeignKey) ((SqlServerForeignKey) i.Tag!).Clone();
			key.Name = _GetValue(i, _FK_NAME);
			key.Columns.Clear();
			key.Columns.AddRange(_SplitNames(_SqlServerEditors._GetText(i, _FK_COLUMNS)));
			key.Table = _SqlServerEditors._GetText(i, _FK_TABLE);
			key.ReferencedColumns.Clear();
			key.ReferencedColumns.AddRange(_SplitNames(_SqlServerEditors._GetText(i, _FK_REFERENCES)));
			key.OnDelete = _GetValue(i, _FK_DELETE);
			key.OnUpdate = _GetValue(i, _FK_UPDATE);
			rval.ForeignKeys.Add(key);
		}
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerTableDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerTableDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerTableDefinition?> _LoadAsync(SqlServerTableDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerTableDefinition.LoadAsync(_Catalog, definition.Database, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerTableDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerTableDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the CellValueChanged event of the column grid: a key column becomes NOT NULL and keeps its place in the
	///          key, a computed column loses its data type.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridColumns_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridColumns.Rows[e.RowIndex];
		if(row.Tag is not SqlServerColumnDefinition column) { return; }
		if(e.ColumnIndex == _COL_KEY)
		{
			_KeyOrder.Remove(column);
			if(row.Cells[_COL_KEY].Value is true)
			{
				_KeyOrder.Add(column);
				row.Cells[_COL_NOTNULL].Value = true;
			}
		}
		else if((e.ColumnIndex == _COL_COMPUTED) && (_GetValue(row, _COL_COMPUTED) is not null)) { row.Cells[_COL_TYPE].Value = string.Empty; }
	}
}
