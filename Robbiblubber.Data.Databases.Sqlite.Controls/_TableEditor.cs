namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQLite tables (New › Table…, Properties… of a table, New › Column…,
///          Properties… of a column, New › Unique Constraint…, Check Constraint… and Foreign Key… and Properties… of a
///          constraint).</summary>
/// <remarks><para>Pages: "General" (name, STRICT, WITHOUT ROWID, AUTOINCREMENT), "Columns" (name, type, primary key, NOT NULL,
///          default, collation, generated expression), "Constraints" (UNIQUE and CHECK) and "Foreign Keys".</para>
///          <para>The pages edit a <see cref="SqliteTableDefinition"/>; <see cref="SqliteCatalog.ApplyTableAsync"/> makes the
///          changes with ALTER TABLE where possible and rebuilds the table otherwise. Renaming a column renames it in the
///          constraints as well.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TableEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the name column of the columns grid.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Index of the type column of the columns grid.</summary>
	private const int _COL_TYPE = 1;

	/// <summary>Index of the primary key column of the columns grid.</summary>
	private const int _COL_KEY = 2;

	/// <summary>Index of the NOT NULL column of the columns grid.</summary>
	private const int _COL_NOTNULL = 3;

	/// <summary>Index of the default column of the columns grid.</summary>
	private const int _COL_DEFAULT = 4;

	/// <summary>Index of the collation column of the columns grid.</summary>
	private const int _COL_COLLATION = 5;

	/// <summary>Index of the generated expression column of the columns grid.</summary>
	private const int _COL_GENERATED = 6;

	/// <summary>Index of the "Stored" column of the columns grid.</summary>
	private const int _COL_STORED = 7;

	/// <summary>Index of the kind column of the constraints grid.</summary>
	private const int _CON_KIND = 0;

	/// <summary>Index of the name column of the constraints grid.</summary>
	private const int _CON_NAME = 1;

	/// <summary>Index of the definition column of the constraints grid.</summary>
	private const int _CON_DEFINITION = 2;

	/// <summary>Index of the name column of the foreign keys grid.</summary>
	private const int _FK_NAME = 0;

	/// <summary>Index of the columns column of the foreign keys grid.</summary>
	private const int _FK_COLUMNS = 1;

	/// <summary>Index of the table column of the foreign keys grid.</summary>
	private const int _FK_TABLE = 2;

	/// <summary>Index of the referenced columns column of the foreign keys grid.</summary>
	private const int _FK_REFERENCES = 3;

	/// <summary>Index of the ON DELETE column of the foreign keys grid.</summary>
	private const int _FK_DELETE = 4;

	/// <summary>Index of the ON UPDATE column of the foreign keys grid.</summary>
	private const int _FK_UPDATE = 5;

	/// <summary>Index of the "Columns" page.</summary>
	private const int _PAGE_COLUMNS = 1;

	/// <summary>Index of the "Constraints" page.</summary>
	private const int _PAGE_CONSTRAINTS = 2;

	/// <summary>Index of the "Foreign Keys" page.</summary>
	private const int _PAGE_KEYS = 3;

	/// <summary>Collation entry for columns without a collation.</summary>
	private const string _NO_COLLATION = "(NONE)";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collations of SQLite.</summary>
	private static readonly string[] _Collations = [_NO_COLLATION, "BINARY", "NOCASE", "RTRIM"];

	/// <summary>Types offered for columns; any other type can be entered.</summary>
	private static readonly string[] _Types = ["INTEGER", "INT", "TEXT", "REAL", "BLOB", "ANY", "NUMERIC", "BOOLEAN", "DATE", "DATETIME", "TIMESTAMP", "VARCHAR(50)", "DECIMAL(10,2)"];

	/// <summary>Actions of foreign keys; the empty entry is none.</summary>
	private static readonly string[] _Actions = [string.Empty, "NO ACTION", "RESTRICT", "SET NULL", "SET DEFAULT", "CASCADE"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>Folder that holds the tables of the database, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Context of the command, NULL for none.</summary>
	private readonly CatalogCommandContext? _Context;

	/// <summary>Names of the tables of the database.</summary>
	private readonly string[] _TableNames;

	/// <summary>Definition of the table in the database, NULL for a new table.</summary>
	private SqliteTableDefinition? _Original;

	/// <summary>Definition that the pages edit.</summary>
	private SqliteTableDefinition _Target;

	/// <summary>CREATE statements of the indexes and triggers of the table.</summary>
	private IReadOnlyList<string> _Dependents;

	/// <summary>Row that is selected when its grid is shown first, NULL for none.</summary>
	private DataGridViewRow? _PendingRow;

	/// <summary>Index of the column of <see cref="_PendingRow"/> whose cell is edited when the grid is shown first, -1 to select the
	///          row only.</summary>
	private int _PendingCell = -1;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Columns" page.</summary>
	private readonly CatalogEditorPage _PageColumns;

	/// <summary>"Constraints" page.</summary>
	private readonly CatalogEditorPage _PageConstraints;

	/// <summary>"Foreign Keys" page.</summary>
	private readonly CatalogEditorPage _PageKeys;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>"STRICT" check box.</summary>
	private readonly CheckBox _CheckStrict = new() { AutoSize = true };

	/// <summary>"WITHOUT ROWID" check box.</summary>
	private readonly CheckBox _CheckWithoutRowId = new() { AutoSize = true };

	/// <summary>"AUTOINCREMENT" check box.</summary>
	private readonly CheckBox _CheckAutoIncrement = new() { AutoSize = true };

	/// <summary>Note on the "General" page that the table is rebuilt.</summary>
	private readonly Label _LabelRebuild = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Note on the "Columns" page that the table is rebuilt.</summary>
	private readonly Label _LabelRebuildColumns = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Columns.</summary>
	private readonly DataGridView _GridColumns = _CreateGrid();

	/// <summary>UNIQUE and CHECK constraints.</summary>
	private readonly DataGridView _GridConstraints = _CreateGrid();

	/// <summary>Foreign keys.</summary>
	private readonly DataGridView _GridKeys = _CreateGrid();

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = _CreateButton();

	/// <summary>"Remove" button of the columns.</summary>
	private readonly Button _ButtonRemove = _CreateButton();

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = _CreateButton();

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = _CreateButton();

	/// <summary>"Add UNIQUE" button.</summary>
	private readonly Button _ButtonAddUnique = _CreateButton();

	/// <summary>"Add CHECK" button.</summary>
	private readonly Button _ButtonAddCheck = _CreateButton();

	/// <summary>"Remove" button of the constraints.</summary>
	private readonly Button _ButtonRemoveConstraint = _CreateButton();

	/// <summary>"Add Foreign Key" button.</summary>
	private readonly Button _ButtonAddKey = _CreateButton();

	/// <summary>"Remove" button of the foreign keys.</summary>
	private readonly Button _ButtonRemoveKey = _CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="folder">Folder that holds the tables of the database, NULL if unknown.</param>
	/// <param name="tableNames">Names of the tables of the database; a new table gets another name.</param>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="dependents">CREATE statements of the indexes and triggers of the existing table.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added and edited.</param>
	/// <param name="constraint">Definition of the UNIQUE or CHECK constraint or foreign key that is selected on its page, as it is
	///                          written in CREATE TABLE; NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added and edited on its page: UNIQUE, CHECK or FOREIGN_KEY; NULL for
	///                             none.</param>
	/// <param name="context">Context of the command, NULL for none; without it the fields have no auto completion.</param>
	internal _TableEditor(SqliteDatabaseItem database, CatalogFolder? folder, IEnumerable<string> tableNames, SqliteTableDefinition? original, IReadOnlyList<string> dependents,
						  string? column = null, bool newColumn = false, string? constraint = null, CatalogConstraintType? newConstraint = null, CatalogCommandContext? context = null)
	{
		_Database = database;
		_Folder = folder;
		_Context = context;
		_TableNames = tableNames.ToArray();
		_Original = original;
		_Dependents = dependents;
		_Target = (original?.Clone() ?? _CreateTable());

		Title = ((original is null) ? "sqlite:table.title.new".LookUp("New Table")
									: "sqlite:table.title.properties".LookUp("Table Properties: $NAME", ("NAME", original.Name)));

		_PageGeneral = new("sqlite:table.page.general".LookUp("General"));
		_PageGeneral.AddField("sqlite:table.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("sqlite:table.database".LookUp("Database:"), _TextDatabase);
		_CheckStrict.Text = "sqlite:table.strict".LookUp("&STRICT (values must have the declared types)");
		_CheckWithoutRowId.Text = "sqlite:table.withoutrowid".LookUp("&WITHOUT ROWID (rows are stored by the primary key)");
		_CheckAutoIncrement.Text = "sqlite:table.autoincrement".LookUp("AUTO&INCREMENT (row IDs of deleted rows are not used again)");
		_PageGeneral.AddField(string.Empty, _CheckStrict);
		_PageGeneral.AddField(string.Empty, _CheckWithoutRowId);
		_PageGeneral.AddField(string.Empty, _CheckAutoIncrement);
		_PageGeneral.AddFooter(_LabelRebuild);

		_PageColumns = new("sqlite:table.page.columns".LookUp("Columns"));
		_BuildColumnsGrid();
		_ButtonAdd.Text = "sqlite:table.addcolumn".LookUp("Add &Column");
		_ButtonRemove.Text = "sqlite:table.remove".LookUp("&Remove");
		_ButtonUp.Text = "sqlite:table.up".LookUp("&Up");
		_ButtonDown.Text = "sqlite:table.down".LookUp("&Down");
		_PageColumns.AddFill(_CreateGridPanel(_GridColumns, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));
		_PageColumns.AddRow(_LabelRebuildColumns);

		_PageConstraints = new("sqlite:table.page.constraints".LookUp("Constraints"));
		_BuildConstraintsGrid();
		_ButtonAddUnique.Text = "sqlite:table.addunique".LookUp("Add &UNIQUE");
		_ButtonAddCheck.Text = "sqlite:table.addcheck".LookUp("Add C&HECK");
		_ButtonRemoveConstraint.Text = "sqlite:table.remove".LookUp("&Remove");
		_PageConstraints.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
											Text = "sqlite:table.constrainthint".LookUp("UNIQUE: the columns, separated by commas. CHECK: the condition. The primary key is set on the Columns page.") });
		_PageConstraints.AddFill(_CreateGridPanel(_GridConstraints, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint));

		_PageKeys = new("sqlite:table.page.foreignkeys".LookUp("Foreign Keys"));
		_BuildKeysGrid();
		_ButtonAddKey.Text = "sqlite:table.addforeignkey".LookUp("Add &Foreign Key");
		_ButtonRemoveKey.Text = "sqlite:table.remove".LookUp("&Remove");
		_PageKeys.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									 Text = "sqlite:table.foreignkeyhint".LookUp("Columns are separated by commas. Leave the referenced columns empty to reference the primary key.") });
		_PageKeys.AddFill(_CreateGridPanel(_GridKeys, _ButtonAddKey, _ButtonRemoveKey));

		Pages = [_PageGeneral, _PageColumns, _PageConstraints, _PageKeys];

		_Fill();
		if(newColumn)
		{
			_PendingRow = _AddColumn(new SqliteColumnDefinition(_GetNewColumnName(), "TEXT"));
			_PendingCell = _COL_NAME;
		}
		else if(newConstraint is CatalogConstraintType type)
		{
			(_PendingRow, _PendingCell) = type switch
			{
				CatalogConstraintType.UNIQUE => (_AddConstraint(new SqliteUniqueConstraint([]), true), _CON_DEFINITION),
				CatalogConstraintType.CHECK => (_AddConstraint(new SqliteCheckConstraint(string.Empty), true), _CON_DEFINITION),
				CatalogConstraintType.FOREIGN_KEY => (_AddKey(new SqliteForeignKey([], string.Empty), true), _FK_COLUMNS),
				_ => throw new ArgumentException("A primary key is set on the Columns page.", nameof(newConstraint))
			};
		}
		else if(column is not null)
		{
			_PendingRow = _GridColumns.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => string.Equals(((SqliteColumnDefinition) m.Tag!).Name, column, StringComparison.OrdinalIgnoreCase));
		}
		else if(constraint is not null) { _PendingRow = _FindConstraintRow(constraint); }

		_TextName.TextChanged += _TextName_TextChanged;
		_CheckStrict.CheckedChanged += _Check_CheckedChanged;
		_CheckWithoutRowId.CheckedChanged += _Check_CheckedChanged;
		_CheckAutoIncrement.CheckedChanged += _Check_CheckedChanged;

		foreach(DataGridView i in new[] { _GridColumns, _GridConstraints, _GridKeys })
		{
			i.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
			i.EditingControlShowing += _Grid_EditingControlShowing;
			i.DataError += (s, e) => e.ThrowException = false;
			i.SelectionChanged += (s, e) => _UpdateButtons();
		}
		_GridColumns.CellValueChanged += _GridColumns_CellValueChanged;
		_GridConstraints.CellValueChanged += _GridConstraints_CellValueChanged;
		_GridKeys.CellValueChanged += _GridKeys_CellValueChanged;
		_GridColumns.VisibleChanged += _Grid_VisibleChanged;
		_GridConstraints.VisibleChanged += _Grid_VisibleChanged;
		_GridKeys.VisibleChanged += _Grid_VisibleChanged;

		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += (s, e) => _RemoveColumn(_GridColumns.CurrentRow);
		_ButtonUp.Click += (s, e) => _MoveColumn(_GridColumns.CurrentRow, -1);
		_ButtonDown.Click += (s, e) => _MoveColumn(_GridColumns.CurrentRow, 1);
		_ButtonAddUnique.Click += (s, e) => _Edit(_GridConstraints, _AddConstraint(new SqliteUniqueConstraint([]), true), _CON_DEFINITION);
		_ButtonAddCheck.Click += (s, e) => _Edit(_GridConstraints, _AddConstraint(new SqliteCheckConstraint(string.Empty), true), _CON_DEFINITION);
		_ButtonRemoveConstraint.Click += (s, e) => _RemoveRow(_GridConstraints, _GridConstraints.CurrentRow);
		_ButtonAddKey.Click += (s, e) => _Edit(_GridKeys, _AddKey(new SqliteForeignKey([], string.Empty), true), _FK_COLUMNS);
		_ButtonRemoveKey.Click += (s, e) => _RemoveRow(_GridKeys, _GridKeys.CurrentRow);

		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the changes rebuild the table.</summary>
	private bool _IsRebuild
	{
		get { return ((_Original is not null) && (_Target.GetError(_Original, _Dependents) is null) && _Target.RequiresRebuild(_Original)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL to show the "General" page.</param>
	/// <param name="newColumn">Determines if a new column is added and edited on the "Columns" page.</param>
	/// <param name="context">Context of the command.</param>
	/// <param name="newConstraint">Type of a constraint that is added and edited: UNIQUE or CHECK on the "Constraints" page,
	///                             FOREIGN_KEY on the "Foreign Keys" page; NULL for none.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _EditAsync(SqliteTableItem table, string? column, bool newColumn, CatalogCommandContext context,
																CatalogConstraintType? newConstraint = null)
	{
		SqliteTableDefinition original = await table.GetTableDefinitionAsync(context.CancellationToken);
		IReadOnlyList<string> dependents = await table.GetDependentStatementsAsync(context.CancellationToken);
		CatalogFolder? folder = (table.Parent as CatalogFolder);
		IReadOnlyList<ICatalogItem> tables = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _TableEditor editor = new(table.Database, folder, tables.Select(m => m.Name), original, dependents, column, newColumn, newConstraint: newConstraint, context: context);

		int page = newConstraint switch
		{
			CatalogConstraintType.FOREIGN_KEY => _PAGE_KEYS,
			not null => _PAGE_CONSTRAINTS,
			_ => (((column is not null) || newColumn) ? _PAGE_COLUMNS : 0)
		};
		return CatalogObjectDialog.Show(editor, context, page);
	}


	/// <summary>Shows the editor for the table of a constraint, with the constraint selected: the primary key on the "Columns"
	///          page, UNIQUE and CHECK constraints on the "Constraints" page, foreign keys on the "Foreign Keys" page.</summary>
	/// <param name="constraint">Constraint.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _EditAsync(SqliteConstraintItem constraint, CatalogCommandContext context)
	{
		SqliteTableItem table = constraint.Table;
		if(constraint.ConstraintType == CatalogConstraintType.PRIMARY_KEY) { return await _EditAsync(table, constraint.Columns.FirstOrDefault(), false, context); }

		string? sql = await constraint.GetDefinitionAsync(context.CancellationToken);
		SqliteTableDefinition original = await table.GetTableDefinitionAsync(context.CancellationToken);
		IReadOnlyList<string> dependents = await table.GetDependentStatementsAsync(context.CancellationToken);
		CatalogFolder? folder = (table.Parent as CatalogFolder);
		IReadOnlyList<ICatalogItem> tables = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _TableEditor editor = new(table.Database, folder, tables.Select(m => m.Name), original, dependents, constraint: (sql ?? string.Empty), context: context);
		return CatalogObjectDialog.Show(editor, context, ((constraint.ConstraintType == CatalogConstraintType.FOREIGN_KEY) ? _PAGE_KEYS : _PAGE_CONSTRAINTS));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Compares two names as SQLite does.</summary>
	/// <param name="a">Name.</param>
	/// <param name="b">Name.</param>
	/// <returns>Returns TRUE if the names are equal, ignoring the case.</returns>
	private static bool _Same(string? a, string? b)
	{
		return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Creates a grid.</summary>
	/// <returns>Returns the grid.</returns>
	private static DataGridView _CreateGrid()
	{
		DataGridView rval = new() { AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
									SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
									EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill };
		ListCommands.Attach(rval);
		return rval;
	}


	/// <summary>Creates a button of a grid.</summary>
	/// <returns>Returns the button.</returns>
	private static Button _CreateButton()
	{
		return new() { AutoSize = true, MinimumSize = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };
	}


	/// <summary>Creates a panel with a grid and its buttons on the right.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="buttons">Buttons.</param>
	/// <returns>Returns the panel.</returns>
	private static TableLayoutPanel _CreateGridPanel(DataGridView grid, params Button[] buttons)
	{
		FlowLayoutPanel panel = new() { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
		panel.Controls.AddRange(buttons);

		TableLayoutPanel rval = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
		rval.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		rval.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		rval.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		rval.Controls.Add(grid, 0, 0);
		rval.Controls.Add(panel, 1, 0);
		ListCommands.Attach(grid, buttons);

		return rval;
	}


	/// <summary>Creates a text column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	private static DataGridViewTextBoxColumn _TextColumn(string header, float weight)
	{
		return new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Creates a column for names or expressions with auto completion.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="context">Context of the command, NULL for none; without it the cells have no auto completion.</param>
	/// <param name="prefix">Function that gives the part of the statement before the cell of a row
	///                      (<see cref="SqlCompletionPrefix"/>), NULL for none.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewSqlColumn _SqlColumn(string header, float weight, CatalogCommandContext? context, Func<DataGridViewRow, string?>? prefix)
	{
		return new() { HeaderText = header, FillWeight = weight, ConfigureEditor = ((context is null) ? null : m => context.Configure(m)), CompletionPrefix = prefix };
	}


	/// <summary>Creates a check box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	private static DataGridViewCheckBoxColumn _CheckColumn(string header, float weight)
	{
		return new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Creates a combo box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="items">Items.</param>
	/// <returns>Returns the column.</returns>
	private static DataGridViewComboBoxColumn _ComboColumn(string header, float weight, string[] items)
	{
		DataGridViewComboBoxColumn rval = new() { HeaderText = header, FillWeight = weight, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox, FlatStyle = FlatStyle.Flat,
												  SortMode = DataGridViewColumnSortMode.NotSortable };
		rval.Items.AddRange(items);

		return rval;
	}


	/// <summary>Gets the item of a combo box column for a value; a value that is not there is added.</summary>
	/// <param name="column">Column.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the item.</returns>
	private static string _GetItem(DataGridViewColumn column, string value)
	{
		DataGridViewComboBoxColumn combo = (DataGridViewComboBoxColumn) column;

		string? rval = combo.Items.Cast<string>().FirstOrDefault(m => string.Equals(m, value, StringComparison.OrdinalIgnoreCase));
		if(rval is null) { combo.Items.Add(rval = value); }

		return rval;
	}


	/// <summary>Gets the text of a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column index.</param>
	/// <returns>Returns the trimmed text, empty if the cell is empty.</returns>
	private static string _GetText(DataGridViewRow row, int column)
	{
		return (Convert.ToString(row.Cells[column].Value, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
	}


	/// <summary>Gets a text, NULL if it is empty.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, NULL if it is empty.</returns>
	private static string? _NullIfEmpty(string text)
	{
		return ((text.Length == 0) ? null : text);
	}


	/// <summary>Selects a row of a grid and starts editing a cell, if the grid is shown.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="row">Row.</param>
	/// <param name="column">Column index of the cell that is edited, -1 to select only.</param>
	private static void _Edit(DataGridView grid, DataGridViewRow row, int column)
	{
		grid.ClearSelection();
		row.Selected = true;
		if(!(grid.IsHandleCreated && grid.Visible)) { return; }

		grid.CurrentCell = row.Cells[Math.Max(column, 0)];
		if(column < 0) { return; }

		grid.Focus();
		grid.BeginEdit(true);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new table.</summary>
	/// <returns>Returns a table with a column "id" as INTEGER PRIMARY KEY.</returns>
	private SqliteTableDefinition _CreateTable()
	{
		SqliteTableDefinition rval = new(_Database.Name, _SqliteObjects._GetNewName("new_table", _TableNames));
		rval.Columns.Add(new SqliteColumnDefinition("id", "INTEGER"));
		rval.PrimaryKey.Add("id");

		return rval;
	}


	/// <summary>Gets the text that auto completion analyzes before a field that refers to the columns of the table: the columns
	///          on the "Columns" page, also new and renamed ones, are suggested.</summary>
	/// <returns>Returns the prefix.</returns>
	private string _GetColumnsPrefix()
	{
		return SqlCompletionPrefix.Columns(SqliteLanguage.Instance, _TextName.Text.Trim(),
										   _GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _GetText(m, _COL_NAME)));
	}


	/// <summary>Creates the columns of the columns grid.</summary>
	private void _BuildColumnsGrid()
	{
		_GridColumns.Columns.Add(_TextColumn("sqlite:table.column.name".LookUp("Name"), 20F));
		_GridColumns.Columns.Add(_SqlColumn("sqlite:table.column.type".LookUp("Type"), 16F, _Context, m => SqlCompletionPrefix.DATA_TYPE));
		_GridColumns.Columns.Add(_CheckColumn("sqlite:table.column.key".LookUp("Key"), 7F));
		_GridColumns.Columns.Add(_CheckColumn("sqlite:table.column.notnull".LookUp("Not Null"), 9F));
		_GridColumns.Columns.Add(_SqlColumn("sqlite:table.column.default".LookUp("Default"), 14F, _Context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_ComboColumn("sqlite:table.column.collation".LookUp("Collation"), 12F, _Collations));
		_GridColumns.Columns.Add(_SqlColumn("sqlite:table.column.generated".LookUp("Generated As"), 15F, _Context, m => _GetColumnsPrefix()));
		_GridColumns.Columns.Add(_CheckColumn("sqlite:table.column.stored".LookUp("Stored"), 7F));
	}


	/// <summary>Creates the columns of the constraints grid.</summary>
	private void _BuildConstraintsGrid()
	{
		DataGridViewTextBoxColumn kind = _TextColumn("sqlite:table.constraint.kind".LookUp("Kind"), 12F);
		kind.ReadOnly = true;
		_GridConstraints.Columns.Add(kind);
		_GridConstraints.Columns.Add(_TextColumn("sqlite:table.constraint.name".LookUp("Name"), 22F));
		_GridConstraints.Columns.Add(_SqlColumn("sqlite:table.constraint.definition".LookUp("Columns / Condition"), 66F, _Context, m => _GetColumnsPrefix()));
	}


	/// <summary>Creates the columns of the foreign keys grid.</summary>
	private void _BuildKeysGrid()
	{
		_GridKeys.Columns.Add(_TextColumn("sqlite:table.foreignkey.name".LookUp("Name"), 15F));
		_GridKeys.Columns.Add(_SqlColumn("sqlite:table.foreignkey.columns".LookUp("Columns"), 18F, _Context, m => _GetColumnsPrefix()));
		_GridKeys.Columns.Add(_SqlColumn("sqlite:table.foreignkey.table".LookUp("References Table"), 18F, _Context, m => SqlCompletionPrefix.TABLE));
		_GridKeys.Columns.Add(_SqlColumn("sqlite:table.foreignkey.references".LookUp("Referenced Columns"), 18F, _Context,
											 m => SqlCompletionPrefix.Condition(_GetText(m, _FK_TABLE).Trim())));
		_GridKeys.Columns.Add(_ComboColumn("sqlite:table.foreignkey.ondelete".LookUp("On Delete"), 15F, _Actions));
		_GridKeys.Columns.Add(_ComboColumn("sqlite:table.foreignkey.onupdate".LookUp("On Update"), 15F, _Actions));
	}


	/// <summary>Shows the definition that the pages edit.</summary>
	private void _Fill()
	{
		_Filling = true;
		try
		{
			_TextName.Text = _Target.Name;
			_TextDatabase.Text = _Database.Name;
			_CheckStrict.Checked = _Target.IsStrict;
			_CheckWithoutRowId.Checked = _Target.IsWithoutRowId;
			_CheckAutoIncrement.Checked = _Target.IsAutoIncrement;

			_GridColumns.Rows.Clear();
			foreach(SqliteColumnDefinition i in _Target.Columns) { _AddColumnRow(i); }
			_FillConstraints();
			_FillKeys();
		}
		finally { _Filling = false; }
	}


	/// <summary>Shows the UNIQUE and CHECK constraints.</summary>
	private void _FillConstraints()
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			_GridConstraints.Rows.Clear();
			foreach(SqliteUniqueConstraint i in _Target.Uniques) { _AddConstraint(i, false); }
			foreach(SqliteCheckConstraint i in _Target.Checks) { _AddConstraint(i, false); }
		}
		finally { _Filling = filling; }
	}


	/// <summary>Shows the foreign keys.</summary>
	private void _FillKeys()
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			_GridKeys.Rows.Clear();
			foreach(SqliteForeignKey i in _Target.ForeignKeys) { _AddKey(i, false); }
		}
		finally { _Filling = filling; }
	}


	/// <summary>Adds a row for a column to the columns grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumnRow(SqliteColumnDefinition column)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			string collation = _GetItem(_GridColumns.Columns[_COL_COLLATION], (string.IsNullOrWhiteSpace(column.Collation) ? _NO_COLLATION : column.Collation.Trim()));
			int n = _GridColumns.Rows.Add(column.Name, column.Type, _Target.PrimaryKey.Any(m => _Same(m, column.Name)), column.IsNotNull,
										  (column.Default ?? string.Empty), collation, (column.Generated ?? string.Empty), column.IsStored);
			_GridColumns.Rows[n].Tag = column;

			return _GridColumns.Rows[n];
		}
		finally { _Filling = filling; }
	}


	/// <summary>Adds a column to the definition and the grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumn(SqliteColumnDefinition column)
	{
		_Target.Columns.Add(column);
		DataGridViewRow rval = _AddColumnRow(column);
		_OnInputChanged();

		return rval;
	}


	/// <summary>Finds the row of a UNIQUE or CHECK constraint or a foreign key.</summary>
	/// <param name="sql">Constraint as it is written in CREATE TABLE.</param>
	/// <returns>Returns the row of the constraints grid or the foreign keys grid, NULL if there is none.</returns>
	private DataGridViewRow? _FindConstraintRow(string sql)
	{
		static string? text(object? tag) => tag switch
		{
			SqliteUniqueConstraint u => u.ToSql(),
			SqliteCheckConstraint c => c.ToSql(),
			SqliteForeignKey k => k.ToSql(),
			_ => null
		};

		return _GridConstraints.Rows.Cast<DataGridViewRow>().Concat(_GridKeys.Rows.Cast<DataGridViewRow>()).FirstOrDefault(m => text(m.Tag) == sql);
	}


	/// <summary>Adds a row for a constraint to the constraints grid.</summary>
	/// <param name="constraint">A <see cref="SqliteUniqueConstraint"/> or a <see cref="SqliteCheckConstraint"/>.</param>
	/// <param name="add">Determines if the constraint is added to the definition.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddConstraint(object constraint, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = constraint switch
			{
				SqliteUniqueConstraint u => _GridConstraints.Rows.Add("UNIQUE", (u.Name ?? string.Empty), _SqliteObjects._JoinNames(u.Columns)),
				SqliteCheckConstraint c => _GridConstraints.Rows.Add("CHECK", (c.Name ?? string.Empty), c.Expression),
				_ => throw new ArgumentException("The object is no constraint.", nameof(constraint))
			};
			_GridConstraints.Rows[n].Tag = constraint;

			if(add)
			{
				if(constraint is SqliteUniqueConstraint u) { _Target.Uniques.Add(u); } else { _Target.Checks.Add((SqliteCheckConstraint) constraint); }
			}
			return _GridConstraints.Rows[n];
		}
		finally
		{
			_Filling = filling;
			if(add) { _OnInputChanged(); }
		}
	}


	/// <summary>Adds a row for a foreign key to the foreign keys grid.</summary>
	/// <param name="key">Foreign key.</param>
	/// <param name="add">Determines if the foreign key is added to the definition.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddKey(SqliteForeignKey key, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _GridKeys.Rows.Add((key.Name ?? string.Empty), _SqliteObjects._JoinNames(key.Columns), key.Table, _SqliteObjects._JoinNames(key.ReferencedColumns),
									   _GetItem(_GridKeys.Columns[_FK_DELETE], (key.OnDelete?.Trim().ToUpperInvariant() ?? string.Empty)),
									   _GetItem(_GridKeys.Columns[_FK_UPDATE], (key.OnUpdate?.Trim().ToUpperInvariant() ?? string.Empty)));
			_GridKeys.Rows[n].Tag = key;

			if(add) { _Target.ForeignKeys.Add(key); }
			return _GridKeys.Rows[n];
		}
		finally
		{
			_Filling = filling;
			if(add) { _OnInputChanged(); }
		}
	}


	/// <summary>Gets a name for a new column that the table does not have.</summary>
	/// <returns>Returns "column1", "column2" and so on.</returns>
	private string _GetNewColumnName()
	{
		string rval = "column1";
		for(int i = 2; _Target.Columns.Any(m => _Same(m.Name, rval)); i++) { rval = ("column" + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Sets the columns of the definition in the order of the grid.</summary>
	private void _SyncColumns()
	{
		_Target.Columns.Clear();
		_Target.Columns.AddRange(_GridColumns.Rows.Cast<DataGridViewRow>().Select(m => (SqliteColumnDefinition) m.Tag!));
	}


	/// <summary>Sets the constraints and foreign keys of the definition in the order of the grids.</summary>
	private void _SyncConstraints()
	{
		List<object> constraints = _GridConstraints.Rows.Cast<DataGridViewRow>().Select(m => m.Tag!).ToList();
		_Target.Uniques.Clear();
		_Target.Uniques.AddRange(constraints.OfType<SqliteUniqueConstraint>());
		_Target.Checks.Clear();
		_Target.Checks.AddRange(constraints.OfType<SqliteCheckConstraint>());
		_Target.ForeignKeys.Clear();
		_Target.ForeignKeys.AddRange(_GridKeys.Rows.Cast<DataGridViewRow>().Select(m => (SqliteForeignKey) m.Tag!));
	}


	/// <summary>Removes a column.</summary>
	/// <param name="row">Row of the column.</param>
	private void _RemoveColumn(DataGridViewRow? row)
	{
		if(row is null) { return; }

		SqliteColumnDefinition column = (SqliteColumnDefinition) row.Tag!;
		_GridColumns.EndEdit();
		_GridColumns.Rows.Remove(row);
		_Target.PrimaryKey.RemoveAll(m => _Same(m, column.Name));
		_SyncColumns();
		_OnInputChanged();
	}


	/// <summary>Moves a column.</summary>
	/// <param name="row">Row of the column.</param>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	private void _MoveColumn(DataGridViewRow? row, int offset)
	{
		if(row is null) { return; }

		int n = (row.Index + offset);
		if((n < 0) || (n >= _GridColumns.Rows.Count)) { return; }

		_GridColumns.EndEdit();
		_GridColumns.Rows.Remove(row);
		_GridColumns.Rows.Insert(n, row);
		_Edit(_GridColumns, row, -1);
		_SyncColumns();
		_OnInputChanged();
	}


	/// <summary>Removes a constraint or foreign key.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="row">Row.</param>
	private void _RemoveRow(DataGridView grid, DataGridViewRow? row)
	{
		if(row is null) { return; }

		grid.EndEdit();
		grid.Rows.Remove(row);
		_SyncConstraints();
		_OnInputChanged();
	}


	/// <summary>Sets if a column is part of the primary key.</summary>
	/// <param name="column">Column.</param>
	/// <param name="key">Determines if the column is part of the primary key.</param>
	private void _SetKey(SqliteColumnDefinition column, bool key)
	{
		_Target.PrimaryKey.RemoveAll(m => _Same(m, column.Name));
		if(key) { _Target.PrimaryKey.Add(column.Name); }
	}


	/// <summary>Enables or disables the buttons.</summary>
	private void _UpdateButtons()
	{
		int n = (_GridColumns.CurrentRow?.Index ?? -1);
		_ButtonRemove.Enabled = (n >= 0);
		_ButtonUp.Enabled = (n > 0);
		_ButtonDown.Enabled = ((n >= 0) && (n < (_GridColumns.Rows.Count - 1)));
		_ButtonRemoveConstraint.Enabled = (_GridConstraints.CurrentRow is not null);
		_ButtonRemoveKey.Enabled = (_GridKeys.CurrentRow is not null);
	}


	/// <summary>Updates the notes and raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		string text = (_IsRebuild ? "sqlite:table.rebuild".LookUp("ALTER TABLE cannot make these changes: the table is created again, the rows are copied, and its indexes and triggers are created again.")
								  : string.Empty);
		_LabelRebuild.Text = _LabelRebuildColumns.Text = text;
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


	/// <summary>Gets the "STRICT" check box, for tests.</summary>
	internal CheckBox _StrictBox
	{
		get { return _CheckStrict; }
	}


	/// <summary>Gets the "WITHOUT ROWID" check box, for tests.</summary>
	internal CheckBox _WithoutRowIdBox
	{
		get { return _CheckWithoutRowId; }
	}


	/// <summary>Gets the "AUTOINCREMENT" check box, for tests.</summary>
	internal CheckBox _AutoIncrementBox
	{
		get { return _CheckAutoIncrement; }
	}


	/// <summary>Gets the columns grid, for tests.</summary>
	internal DataGridView _ColumnsGrid
	{
		get { return _GridColumns; }
	}


	/// <summary>Gets the constraints grid, for tests.</summary>
	internal DataGridView _ConstraintsGrid
	{
		get { return _GridConstraints; }
	}


	/// <summary>Gets the foreign keys grid, for tests.</summary>
	internal DataGridView _KeysGrid
	{
		get { return _GridKeys; }
	}


	/// <summary>Gets the note that the table is rebuilt, for tests.</summary>
	internal string _RebuildNote
	{
		get { return _LabelRebuild.Text; }
	}


	/// <summary>Gets the row that is selected when its grid is shown first, for tests.</summary>
	internal DataGridViewRow? _SelectedRow
	{
		get { return _PendingRow; }
	}


	/// <summary>Gets the definition that the pages edit, for tests.</summary>
	internal SqliteTableDefinition _Definition
	{
		get { return _Target; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a column as "Add Column" does, for tests.</summary>
	/// <param name="name">Name.</param>
	/// <param name="type">Type.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddColumnForTest(string name, string type)
	{
		return _AddColumn(new SqliteColumnDefinition(name, type));
	}


	/// <summary>Adds a constraint as "Add UNIQUE" and "Add CHECK" do, for tests.</summary>
	/// <param name="constraint">A <see cref="SqliteUniqueConstraint"/> or a <see cref="SqliteCheckConstraint"/>.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddConstraintForTest(object constraint)
	{
		return _AddConstraint(constraint, true);
	}


	/// <summary>Adds a foreign key as "Add Foreign Key" does, for tests.</summary>
	/// <param name="key">Foreign key.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddKeyForTest(SqliteForeignKey key)
	{
		return _AddKey(key, true);
	}


	/// <summary>Removes a column as "Remove" does, for tests.</summary>
	/// <param name="index">Row index.</param>
	internal void _RemoveColumnForTest(int index)
	{
		_RemoveColumn(_GridColumns.Rows[index]);
	}


	/// <summary>Moves a column as "Up" and "Down" do, for tests.</summary>
	/// <param name="index">Row index.</param>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	internal void _MoveColumnForTest(int index, int offset)
	{
		_MoveColumn(_GridColumns.Rows[index], offset);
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
		get { return _Target.GetError(_Original, _Dependents); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _Target.GetStatements(_Original, _Dependents);
	}


	/// <inheritdoc/>
	/// <remarks>The table is changed by <see cref="SqliteCatalog.ApplyTableAsync"/>, which executes the same steps as the
	///          statements and checks the views and foreign keys before the commit.</remarks>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return ((SqliteCatalog) _Database.Catalog).ApplyTableAsync(_Original, _Target.Clone(), cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		if(_Original is not null) { _Dependents = _Target.RenameDependents(_Original, _Dependents); }
		_Original = SqliteTableDefinition.Parse(_Target.GetCreateStatement(), _Database.Name);
		_Target = _Original.Clone();
		_PendingRow = null;
		_PendingCell = -1;

		_Fill();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.Table, _Original?.Name);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the TextChanged event of the name field.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextName_TextChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		string old = _Target.Name;
		_Target.Name = _TextName.Text.Trim();
		foreach(SqliteForeignKey i in _Target.ForeignKeys.Where(m => _Same(m.Table, old))) { i.Table = _Target.Name; }
		_FillKeys();
		_OnInputChanged();
	}


	/// <summary>Handles the CheckedChanged event of the check boxes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Check_CheckedChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.IsStrict = _CheckStrict.Checked;
		_Target.IsWithoutRowId = _CheckWithoutRowId.Checked;
		_Target.IsAutoIncrement = _CheckAutoIncrement.Checked;
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the columns grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridColumns_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridColumns.Rows[e.RowIndex];
		SqliteColumnDefinition column = (SqliteColumnDefinition) row.Tag!;
		string text = _GetText(row, e.ColumnIndex);

		switch(e.ColumnIndex)
		{
			case _COL_NAME:
				_Target.RenameColumn(column, text);
				_FillConstraints();
				_FillKeys();
				break;
			case _COL_TYPE: column.Type = text; break;
			case _COL_KEY: _SetKey(column, (row.Cells[_COL_KEY].Value is true)); break;
			case _COL_NOTNULL: column.IsNotNull = (row.Cells[_COL_NOTNULL].Value is true); break;
			case _COL_DEFAULT: column.Default = _NullIfEmpty(text); break;
			case _COL_COLLATION: column.Collation = ((text == _NO_COLLATION) ? null : _NullIfEmpty(text)); break;
			case _COL_GENERATED: column.Generated = _NullIfEmpty(text); break;
			case _COL_STORED: column.IsStored = (row.Cells[_COL_STORED].Value is true); break;
		}
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the constraints grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridConstraints_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridConstraints.Rows[e.RowIndex];
		string? name = _NullIfEmpty(_GetText(row, _CON_NAME));
		string definition = _GetText(row, _CON_DEFINITION);

		if(row.Tag is SqliteUniqueConstraint u)
		{
			u.Name = name;
			u.Columns.Clear();
			u.Columns.AddRange(_SqliteObjects._SplitNames(definition));
		}
		else if(row.Tag is SqliteCheckConstraint c)
		{
			c.Name = name;
			c.Expression = definition;
		}
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the foreign keys grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridKeys_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridKeys.Rows[e.RowIndex];
		SqliteForeignKey key = (SqliteForeignKey) row.Tag!;

		key.Name = _NullIfEmpty(_GetText(row, _FK_NAME));
		key.Columns.Clear();
		key.Columns.AddRange(_SqliteObjects._SplitNames(_GetText(row, _FK_COLUMNS)));
		key.Table = _GetText(row, _FK_TABLE);
		key.ReferencedColumns.Clear();
		key.ReferencedColumns.AddRange(_SqliteObjects._SplitNames(_GetText(row, _FK_REFERENCES)));
		key.OnDelete = _NullIfEmpty(_GetText(row, _FK_DELETE));
		key.OnUpdate = _NullIfEmpty(_GetText(row, _FK_UPDATE));
		_OnInputChanged();
	}


	/// <summary>Handles the CurrentCellDirtyStateChanged event of the grids: check box and combo box cells are committed at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if((sender is DataGridView grid) && grid.IsCurrentCellDirty && (grid.CurrentCell is DataGridViewComboBoxCell or DataGridViewCheckBoxCell))
		{
			grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
		}
	}


	/// <summary>Handles the EditingControlShowing event of the grids: types and table names are completed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
	{
		if(e.Control is not TextBox box) { return; }

		int column = (((DataGridView) sender!).CurrentCell?.ColumnIndex ?? -1);
		string[]? items = (((sender == _GridColumns) && (column == _COL_TYPE)) ? _Types : ((sender == _GridKeys) && (column == _FK_TABLE)) ? _TableNames : null);

		if(items is null)
		{
			box.AutoCompleteMode = AutoCompleteMode.None;
			return;
		}

		AutoCompleteStringCollection source = [];
		source.AddRange(items);
		box.AutoCompleteCustomSource = source;
		box.AutoCompleteSource = AutoCompleteSource.CustomSource;
		box.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
	}


	/// <summary>Handles the VisibleChanged event of the grids: the column or constraint of the command is selected when its grid is
	///          shown first.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_VisibleChanged(object? sender, EventArgs e)
	{
		if((sender is not DataGridView grid) || (!grid.Visible) || (_PendingRow is null) || (_PendingRow.DataGridView != grid) || (_PendingRow.Index < 0)) { return; }

		DataGridViewRow row = _PendingRow;
		int cell = _PendingCell;
		_PendingRow = null;
		_PendingCell = -1;
		grid.BeginInvoke(() => _Edit(grid, row, cell));
	}


	/// <summary>Handles the Click event of the "Add Column" button: a column is added and its name is edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		_Edit(_GridColumns, _AddColumn(new SqliteColumnDefinition(_GetNewColumnName(), "TEXT")), _COL_NAME);
	}
}
