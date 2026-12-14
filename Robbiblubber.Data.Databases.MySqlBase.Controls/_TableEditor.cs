namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of tables of the MySQL family (New › Table…, Properties… of a table, a column or a
///          constraint, New › Column…, Unique Key…, Check Constraint… and Foreign Key…).</summary>
/// <remarks><para>Pages: "General" (name, database, storage engine, collation, comment and, on MariaDB, system versioning),
///          "Columns" (name, type, primary key, NOT NULL, default, AUTO_INCREMENT, generated expression, stored, ON UPDATE,
///          collation, invisible, comment), "Constraints" (UNIQUE keys and CHECK constraints) and "Foreign Keys".</para>
///          <para>The pages edit a <see cref="MySqlBaseTableDefinition"/>; <see cref="MySqlBaseTableDefinition.GetStatements"/>
///          makes the changes of an existing table with ALTER TABLE, so the rows stay. Columns can be moved; renaming a column
///          renames it in the keys and constraints as well. Column-level CHECK constraints of MariaDB are kept with their
///          column. Tables with explicit columns for the start and end of row versions are shown read-only.</para></remarks>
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

	/// <summary>Index of the AUTO_INCREMENT column of the columns grid.</summary>
	private const int _COL_AUTO = 5;

	/// <summary>Index of the generated expression column of the columns grid.</summary>
	private const int _COL_GENERATED = 6;

	/// <summary>Index of the stored column of the columns grid.</summary>
	private const int _COL_STORED = 7;

	/// <summary>Index of the ON UPDATE column of the columns grid.</summary>
	private const int _COL_ONUPDATE = 8;

	/// <summary>Index of the collation column of the columns grid.</summary>
	private const int _COL_COLLATION = 9;

	/// <summary>Index of the invisible column of the columns grid.</summary>
	private const int _COL_INVISIBLE = 10;

	/// <summary>Index of the comment column of the columns grid.</summary>
	private const int _COL_COMMENT = 11;

	/// <summary>Index of the kind column of the constraints grid.</summary>
	private const int _CON_KIND = 0;

	/// <summary>Index of the name column of the constraints grid.</summary>
	private const int _CON_NAME = 1;

	/// <summary>Index of the definition column of the constraints grid.</summary>
	private const int _CON_DEFINITION = 2;

	/// <summary>Index of the enforced column of the constraints grid.</summary>
	private const int _CON_ENFORCED = 3;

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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Types offered for columns; any other type can be entered.</summary>
	private static readonly string[] _Types = ["int", "bigint", "smallint", "tinyint", "int unsigned", "bigint unsigned", "decimal(10,2)", "double", "float", "bit(1)", "boolean",
											   "varchar(50)", "varchar(255)", "char(10)", "text", "mediumtext", "longtext", "json", "date", "datetime", "datetime(6)",
											   "timestamp", "time", "year", "binary(16)", "varbinary(255)", "blob", "longblob", "enum('a','b')", "set('a','b')", "uuid", "inet6"];

	/// <summary>Actions of foreign keys; the empty entry is the default (RESTRICT or NO ACTION, which InnoDB treats alike).</summary>
	private static readonly string[] _Actions = [string.Empty, "CASCADE", "SET NULL"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Folder that holds the table, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Context of the command, NULL for none.</summary>
	private readonly CatalogCommandContext? _Context;

	/// <summary>Names of the tables of the database.</summary>
	private readonly string[] _TableNames;

	/// <summary>Collations of the server.</summary>
	private readonly string[] _Collations;

	/// <summary>Definition of the table in the database, NULL for a new table.</summary>
	private MySqlBaseTableDefinition? _Original;

	/// <summary>Definition that the pages edit.</summary>
	private MySqlBaseTableDefinition _Target;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseTableDefinition? _Loaded = null;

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

	/// <summary>Storage engine.</summary>
	private readonly ComboBox _ComboEngine = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Collation.</summary>
	private readonly ComboBox _ComboCollation = new() { DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend,
														AutoCompleteSource = AutoCompleteSource.ListItems };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 72, AcceptsReturn = true };

	/// <summary>"System versioning" check box (MariaDB).</summary>
	private readonly CheckBox _CheckVersioning = new() { AutoSize = true };

	/// <summary>Note about the system versioning.</summary>
	private readonly Label _LabelVersioning = new() { AutoSize = true };

	/// <summary>Note on the "General" page why the table is read-only.</summary>
	private readonly Label _LabelReadOnly = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Note on the "Columns" page.</summary>
	private readonly Label _LabelColumns = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Note on the "Constraints" page about the unique indexes that are kept as they are.</summary>
	private readonly Label _LabelOthers = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Columns.</summary>
	private readonly DataGridView _GridColumns = _MySqlBaseEditors._CreateGrid();

	/// <summary>UNIQUE keys and CHECK constraints.</summary>
	private readonly DataGridView _GridConstraints = _MySqlBaseEditors._CreateGrid();

	/// <summary>Foreign keys.</summary>
	private readonly DataGridView _GridKeys = _MySqlBaseEditors._CreateGrid();

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove" button of the columns.</summary>
	private readonly Button _ButtonRemove = _MySqlBaseEditors._CreateButton();

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = _MySqlBaseEditors._CreateButton();

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = _MySqlBaseEditors._CreateButton();

	/// <summary>"Add UNIQUE" button.</summary>
	private readonly Button _ButtonAddUnique = _MySqlBaseEditors._CreateButton();

	/// <summary>"Add CHECK" button.</summary>
	private readonly Button _ButtonAddCheck = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove" button of the constraints.</summary>
	private readonly Button _ButtonRemoveConstraint = _MySqlBaseEditors._CreateButton();

	/// <summary>"Add Foreign Key" button.</summary>
	private readonly Button _ButtonAddKey = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove" button of the foreign keys.</summary>
	private readonly Button _ButtonRemoveKey = _MySqlBaseEditors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the connection.</param>
	/// <param name="database">Database of the table, unquoted.</param>
	/// <param name="folder">Folder that holds the table, NULL if unknown.</param>
	/// <param name="tableNames">Names of the tables of the database; a new table gets another name.</param>
	/// <param name="engines">Storage engines of the server, the default first.</param>
	/// <param name="collations">Collations of the server.</param>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added and edited.</param>
	/// <param name="constraint">Name of the UNIQUE key, CHECK constraint or foreign key that is selected on its page; NULL for
	///                          none.</param>
	/// <param name="newConstraint">Type of a constraint that is added and edited on its page: UNIQUE, CHECK or FOREIGN_KEY; NULL for
	///                             none.</param>
	/// <param name="context">Context of the command, NULL for none; without it the fields have no auto completion.</param>
	internal _TableEditor(MySqlBaseCatalog catalog, string database, CatalogFolder? folder, IEnumerable<string> tableNames, IReadOnlyList<string> engines,
						  IReadOnlyList<string> collations, MySqlBaseTableDefinition? original, string? column = null, bool newColumn = false, string? constraint = null,
						  CatalogConstraintType? newConstraint = null, CatalogCommandContext? context = null)
	{
		_Catalog = catalog;
		_Folder = folder;
		_Context = context;
		_TableNames = tableNames.ToArray();
		_Collations = collations.ToArray();
		_Original = original;
		_Target = (original?.Clone() ?? _CreateTable(database, engines.FirstOrDefault()));

		Title = ((original is not null) ? "mysqlbase:table.title.properties".LookUp("Table Properties: $name", ("name", original.Name))
										: "mysqlbase:table.title.new".LookUp("New Table"));

		_ComboEngine.Items.AddRange(engines.ToArray<object>());
		_ComboCollation.Items.AddRange(_Collations.ToArray<object>());

		_PageGeneral = new("mysqlbase:table.page.general".LookUp("General"));
		_PageGeneral.AddField("mysqlbase:table.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("mysqlbase:table.database".LookUp("Database:"), _TextDatabase);
		_PageGeneral.AddField("mysqlbase:table.engine".LookUp("&Engine:"), _ComboEngine);
		_PageGeneral.AddField("mysqlbase:table.collation".LookUp("C&ollation:"), _ComboCollation);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "mysqlbase:table.collationhint".LookUp("Empty for the collation of the database. Existing columns keep their collation.") });
		_PageGeneral.AddField("mysqlbase:table.comment".LookUp("&Comment:"), _TextComment);
		_CheckVersioning.Text = "mysqlbase:table.versioning".LookUp("&System versioning: the server keeps the old versions of the rows");
		_LabelVersioning.Text = "mysqlbase:table.versioninghint".LookUp("Removing the versioning deletes the history of the rows.");
		_PageGeneral.AddField(string.Empty, _CheckVersioning);
		_PageGeneral.AddField(string.Empty, _LabelVersioning);
		_PageGeneral.AddFooter(_LabelReadOnly);

		_PageColumns = new("mysqlbase:table.page.columns".LookUp("Columns"));
		_BuildColumnsGrid();
		_ButtonAdd.Text = "mysqlbase:table.addcolumn".LookUp("Add &Column");
		_ButtonRemove.Text = "mysqlbase:table.remove".LookUp("&Remove");
		_ButtonUp.Text = "mysqlbase:table.up".LookUp("&Up");
		_ButtonDown.Text = "mysqlbase:table.down".LookUp("&Down");
		_PageColumns.AddFill(_MySqlBaseEditors._CreateGridPanel(_GridColumns, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));
		_PageColumns.AddRow(_LabelColumns);

		_PageConstraints = new("mysqlbase:table.page.constraints".LookUp("Constraints"));
		_BuildConstraintsGrid();
		_ButtonAddUnique.Text = "mysqlbase:table.addunique".LookUp("Add &UNIQUE");
		_ButtonAddCheck.Text = "mysqlbase:table.addcheck".LookUp("Add C&HECK");
		_ButtonRemoveConstraint.Text = "mysqlbase:table.remove".LookUp("&Remove");
		_PageConstraints.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
											Text = "mysqlbase:table.constrainthint".LookUp("UNIQUE: the columns, separated by commas. CHECK: the condition. The primary key is set on the Columns page.") });
		_PageConstraints.AddFill(_MySqlBaseEditors._CreateGridPanel(_GridConstraints, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint));
		_PageConstraints.AddRow(_LabelOthers);

		_PageKeys = new("mysqlbase:table.page.foreignkeys".LookUp("Foreign Keys"));
		_BuildKeysGrid();
		_ButtonAddKey.Text = "mysqlbase:table.addforeignkey".LookUp("Add &Foreign Key");
		_ButtonRemoveKey.Text = "mysqlbase:table.remove".LookUp("&Remove");
		_PageKeys.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									 Text = "mysqlbase:table.foreignkeyhint".LookUp("Columns are separated by commas; the referenced columns are needed, as many as columns.") });
		_PageKeys.AddFill(_MySqlBaseEditors._CreateGridPanel(_GridKeys, _ButtonAddKey, _ButtonRemoveKey));

		Pages = [_PageGeneral, _PageColumns, _PageConstraints, _PageKeys];

		_Fill();
		_SetReadOnly();
		if(IsReadOnly)
		{
			if(column is not null) { _PendingRow = _FindColumnRow(column); }
		}
		else if(newColumn)
		{
			_PendingRow = _AddColumn(new MySqlBaseColumnDefinition(_GetNewColumnName(), "int"));
			_PendingCell = _COL_NAME;
		}
		else if(newConstraint is CatalogConstraintType type)
		{
			(_PendingRow, _PendingCell) = type switch
			{
				CatalogConstraintType.UNIQUE => (_AddConstraint(new MySqlBaseUniqueConstraint([]), true), _CON_DEFINITION),
				CatalogConstraintType.CHECK => (_AddConstraint(new MySqlBaseCheckConstraint(string.Empty), true), _CON_DEFINITION),
				CatalogConstraintType.FOREIGN_KEY => (_AddKey(new MySqlBaseForeignKey([], string.Empty), true), _FK_COLUMNS),
				_ => throw new ArgumentException("A primary key is set on the Columns page.", nameof(newConstraint))
			};
		}
		else if(column is not null) { _PendingRow = _FindColumnRow(column); }
		if((constraint is not null) && (_PendingRow is null)) { _PendingRow = (_FindConstraintRow(constraint) ?? _FindColumnRow(constraint)); }

		_TextName.TextChanged += _TextGeneral_TextChanged;
		_TextComment.TextChanged += _TextGeneral_TextChanged;
		_ComboEngine.TextChanged += _TextGeneral_TextChanged;
		_ComboCollation.TextChanged += _TextGeneral_TextChanged;
		_CheckVersioning.CheckedChanged += _CheckVersioning_CheckedChanged;

		foreach(DataGridView i in new[] { _GridColumns, _GridConstraints, _GridKeys })
		{
			i.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
			i.EditingControlShowing += _Grid_EditingControlShowing;
			i.DataError += (s, e) => e.ThrowException = false;
			i.SelectionChanged += (s, e) => _UpdateButtons();
			i.VisibleChanged += _Grid_VisibleChanged;
		}
		_GridColumns.CellValueChanged += _GridColumns_CellValueChanged;
		_GridConstraints.CellValueChanged += _GridConstraints_CellValueChanged;
		_GridKeys.CellValueChanged += _GridKeys_CellValueChanged;

		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += (s, e) => _RemoveColumn(_GridColumns.CurrentRow);
		_ButtonUp.Click += (s, e) => _MoveColumn(_GridColumns.CurrentRow, -1);
		_ButtonDown.Click += (s, e) => _MoveColumn(_GridColumns.CurrentRow, 1);
		_ButtonAddUnique.Click += (s, e) => _MySqlBaseEditors._Edit(_GridConstraints, _AddConstraint(new MySqlBaseUniqueConstraint([]), true), _CON_DEFINITION);
		_ButtonAddCheck.Click += (s, e) => _MySqlBaseEditors._Edit(_GridConstraints, _AddConstraint(new MySqlBaseCheckConstraint(string.Empty), true), _CON_DEFINITION);
		_ButtonRemoveConstraint.Click += (s, e) => _RemoveRow(_GridConstraints, _GridConstraints.CurrentRow);
		_ButtonAddKey.Click += (s, e) => _MySqlBaseEditors._Edit(_GridKeys, _AddKey(new MySqlBaseForeignKey([], string.Empty), true), _FK_COLUMNS);
		_ButtonRemoveKey.Click += (s, e) => _RemoveRow(_GridKeys, _GridKeys.CurrentRow);

		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="context">Context of the command.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added and edited on the "Columns" page.</param>
	/// <param name="constraint">Name of the constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added and edited: UNIQUE or CHECK on the "Constraints" page,
	///                             FOREIGN_KEY on the "Foreign Keys" page; NULL for none.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the table no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseTableItem table, CatalogCommandContext context, string? column = null, bool newColumn = false,
																string? constraint = null, CatalogConstraintType? newConstraint = null)
	{
		MySqlBaseTableDefinition original = (await MySqlBaseTableDefinition.LoadAsync(table.Catalog, table.Database, table.Name, context.CancellationToken)
											 ?? throw new InvalidOperationException("mysqlbase:table.missing".LookUp("The table $name no longer exists.", ("name", table.QualifiedName))));
		CatalogFolder? folder = (table.Parent as CatalogFolder);
		IReadOnlyList<ICatalogItem> tables = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));
		IReadOnlyList<string> engines = await MySqlBaseTableDefinition.GetEnginesAsync(table.Catalog, context.CancellationToken);
		IReadOnlyList<string> collations = await MySqlBaseTableDefinition.GetCollationsAsync(table.Catalog, context.CancellationToken);

		using _TableEditor editor = new((MySqlBaseCatalog) table.Catalog, table.Database, folder, tables.Select(m => m.Name), engines, collations, original, column, newColumn,
										constraint, newConstraint, context);
		return CatalogObjectDialog.Show(editor, context, _GetPage(column, newColumn, constraint, newConstraint, editor));
	}


	/// <summary>Shows the editor for a new table.</summary>
	/// <param name="database">Database.</param>
	/// <param name="folder">"Tables" folder of the database, NULL if unknown.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseDatabaseItem database, CatalogFolder? folder, CatalogCommandContext context)
	{
		IReadOnlyList<ICatalogItem> tables = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));
		IReadOnlyList<string> engines = await MySqlBaseTableDefinition.GetEnginesAsync(database.Catalog, context.CancellationToken);
		IReadOnlyList<string> collations = await MySqlBaseTableDefinition.GetCollationsAsync(database.Catalog, context.CancellationToken);

		using _TableEditor editor = new(database.Catalog, database.Name, folder, tables.Select(m => m.Name), engines, collations, null, context: context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the page that is shown first.</summary>
	/// <param name="column">Column that is selected, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added.</param>
	/// <param name="constraint">Name of the constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added, NULL for none.</param>
	/// <param name="editor">Editor.</param>
	/// <returns>Returns the index of the page.</returns>
	private static int _GetPage(string? column, bool newColumn, string? constraint, CatalogConstraintType? newConstraint, _TableEditor editor)
	{
		if(newConstraint is not null) { return ((newConstraint == CatalogConstraintType.FOREIGN_KEY) ? _PAGE_KEYS : _PAGE_CONSTRAINTS); }
		if((column is not null) || newColumn) { return _PAGE_COLUMNS; }
		if(constraint is null) { return 0; }

		DataGridView? grid = editor._PendingRow?.DataGridView;
		return ((grid == editor._GridKeys) ? _PAGE_KEYS : (grid == editor._GridColumns) ? _PAGE_COLUMNS : _PAGE_CONSTRAINTS);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new table.</summary>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="engine">Default engine, NULL if unknown.</param>
	/// <returns>Returns a table with a column "id" as AUTO_INCREMENT and primary key.</returns>
	private MySqlBaseTableDefinition _CreateTable(string database, string? engine)
	{
		MySqlBaseTableDefinition rval = new(_Catalog, database, _MySqlBaseEditors._GetNewName("new_table", _TableNames)) { Engine = engine };
		rval.Columns.Add(new MySqlBaseColumnDefinition("id", "int") { IsNotNull = true, IsAutoIncrement = true });
		rval.PrimaryKey.Add("id");

		return rval;
	}


	/// <summary>Gets the text that auto completion analyzes before a field that refers to the columns of the table: the columns
	///          on the "Columns" page, also new and renamed ones, are suggested.</summary>
	/// <returns>Returns the prefix.</returns>
	private string _GetColumnsPrefix()
	{
		return SqlCompletionPrefix.Columns(_Catalog.Provider.Language, _TextName.Text.Trim(),
										   _GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _MySqlBaseEditors._GetText(m, _COL_NAME)));
	}


	/// <summary>Creates the columns of the columns grid.</summary>
	private void _BuildColumnsGrid()
	{
		_GridColumns.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:table.column.name".LookUp("Name"), 14F));
		_GridColumns.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.column.type".LookUp("Type"), 13F, _Context, m => SqlCompletionPrefix.DATA_TYPE));
		_GridColumns.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:table.column.key".LookUp("Key"), 5F));
		_GridColumns.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:table.column.notnull".LookUp("Not Null"), 6F));
		_GridColumns.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.column.default".LookUp("Default"), 11F, _Context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:table.column.autoincrement".LookUp("Auto Inc."), 6F));
		_GridColumns.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.column.generated".LookUp("Generated As"), 11F, _Context, m => _GetColumnsPrefix()));
		_GridColumns.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:table.column.stored".LookUp("Stored"), 5F));
		_GridColumns.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.column.onupdate".LookUp("On Update"), 9F, _Context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:table.column.collation".LookUp("Collation"), 9F));
		_GridColumns.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:table.column.invisible".LookUp("Invisible"), 6F));
		_GridColumns.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:table.column.comment".LookUp("Comment"), 11F));
	}


	/// <summary>Creates the columns of the constraints grid.</summary>
	private void _BuildConstraintsGrid()
	{
		DataGridViewTextBoxColumn kind = _MySqlBaseEditors._TextColumn("mysqlbase:table.constraint.kind".LookUp("Kind"), 12F);
		kind.ReadOnly = true;
		_GridConstraints.Columns.Add(kind);
		_GridConstraints.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:table.constraint.name".LookUp("Name"), 22F));
		_GridConstraints.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.constraint.definition".LookUp("Columns / Condition"), 56F, _Context, m => _GetColumnsPrefix()));
		DataGridViewCheckBoxColumn enforced = _MySqlBaseEditors._CheckColumn("mysqlbase:table.constraint.enforced".LookUp("Enforced"), 10F);
		enforced.Visible = _Target.SupportsNotEnforcedChecks;
		_GridConstraints.Columns.Add(enforced);
	}


	/// <summary>Creates the columns of the foreign keys grid.</summary>
	private void _BuildKeysGrid()
	{
		_GridKeys.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:table.foreignkey.name".LookUp("Name"), 15F));
		_GridKeys.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.foreignkey.columns".LookUp("Columns"), 18F, _Context, m => _GetColumnsPrefix()));
		_GridKeys.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.foreignkey.table".LookUp("References Table"), 18F, _Context, m => SqlCompletionPrefix.TABLE));
		_GridKeys.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:table.foreignkey.references".LookUp("Referenced Columns"), 18F, _Context,
															m => SqlCompletionPrefix.Condition(_MySqlBaseEditors._GetText(m, _FK_TABLE).Trim())));
		_GridKeys.Columns.Add(_MySqlBaseEditors._ComboColumn("mysqlbase:table.foreignkey.ondelete".LookUp("On Delete"), 15F, _Actions));
		_GridKeys.Columns.Add(_MySqlBaseEditors._ComboColumn("mysqlbase:table.foreignkey.onupdate".LookUp("On Update"), 15F, _Actions));
	}


	/// <summary>Shows the definition that the pages edit.</summary>
	private void _Fill()
	{
		_Filling = true;
		try
		{
			_TextName.Text = _Target.Name;
			_TextDatabase.Text = _Target.Database;
			_ComboEngine.Text = (_Target.Engine ?? string.Empty);
			_ComboCollation.Text = (_Target.Collation ?? string.Empty);
			_TextComment.Text = (_Target.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_CheckVersioning.Checked = _Target.IsSystemVersioned;
			_CheckVersioning.Visible = _LabelVersioning.Visible = _Target.SupportsSystemVersioning;

			_GridColumns.Rows.Clear();
			foreach(MySqlBaseColumnDefinition i in _Target.Columns) { _AddColumnRow(i); }
			_FillConstraints();
			_FillKeys();

			_LabelReadOnly.Text = (_Original?.ReadOnlyReason ?? string.Empty);
			_LabelOthers.Text = ((_Target.OtherUniqueIndexes.Count == 0) ? string.Empty
								 : ("mysqlbase:table.others".LookUp("These unique indexes are kept as they are; change them in the index editor:") + " " +
									string.Join(", ", _Target.OtherUniqueIndexes)));
		}
		finally { _Filling = false; }
	}


	/// <summary>Shows the UNIQUE keys and CHECK constraints.</summary>
	private void _FillConstraints()
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			_GridConstraints.Rows.Clear();
			foreach(MySqlBaseUniqueConstraint i in _Target.Uniques) { _AddConstraint(i, false); }
			foreach(MySqlBaseCheckConstraint i in _Target.Checks) { _AddConstraint(i, false); }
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
			foreach(MySqlBaseForeignKey i in _Target.ForeignKeys) { _AddKey(i, false); }
		}
		finally { _Filling = filling; }
	}


	/// <summary>Makes the controls read-only if the table cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		_TextName.ReadOnly = _TextComment.ReadOnly = true;
		_MySqlBaseEditors._Lock(_ComboEngine, _ComboEngine.Text);
		_MySqlBaseEditors._Lock(_ComboCollation, _ComboCollation.Text);
		_CheckVersioning.Enabled = false;
		foreach(DataGridView i in new[] { _GridColumns, _GridConstraints, _GridKeys }) { i.ReadOnly = true; }
		foreach(Button i in new[] { _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint, _ButtonAddKey, _ButtonRemoveKey })
		{
			i.Visible = false;
		}
	}


	/// <summary>Adds a row for a column to the columns grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumnRow(MySqlBaseColumnDefinition column)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _GridColumns.Rows.Add(column.Name, column.Type, _Target.PrimaryKey.Contains(column.Name, StringComparer.OrdinalIgnoreCase), column.IsNotNull,
										  (column.Default ?? string.Empty), column.IsAutoIncrement, (column.Generated ?? string.Empty), column.IsStored,
										  (column.OnUpdate ?? string.Empty), (column.Collation ?? string.Empty), column.IsInvisible, (column.Comment ?? string.Empty));
			_GridColumns.Rows[n].Tag = column;

			return _GridColumns.Rows[n];
		}
		finally { _Filling = filling; }
	}


	/// <summary>Adds a column to the definition and the grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumn(MySqlBaseColumnDefinition column)
	{
		_Target.Columns.Add(column);
		DataGridViewRow rval = _AddColumnRow(column);
		_OnInputChanged();

		return rval;
	}


	/// <summary>Finds the row of a column.</summary>
	/// <param name="name">Name of the column.</param>
	/// <returns>Returns the row, NULL if there is none.</returns>
	private DataGridViewRow? _FindColumnRow(string name)
	{
		return _GridColumns.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => string.Equals(((MySqlBaseColumnDefinition) m.Tag!).Name, name, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Finds the row of a UNIQUE key, CHECK constraint or foreign key.</summary>
	/// <param name="name">Name of the constraint.</param>
	/// <returns>Returns the row of the constraints grid or the foreign keys grid, NULL if there is none.</returns>
	private DataGridViewRow? _FindConstraintRow(string name)
	{
		return _GridConstraints.Rows.Cast<DataGridViewRow>().Concat(_GridKeys.Rows.Cast<DataGridViewRow>())
							   .FirstOrDefault(m => (m.Tag is MySqlBaseTableConstraint c) && (c.Name == name));
	}


	/// <summary>Adds a row for a constraint to the constraints grid.</summary>
	/// <param name="constraint">A <see cref="MySqlBaseUniqueConstraint"/> or a <see cref="MySqlBaseCheckConstraint"/>.</param>
	/// <param name="add">Determines if the constraint is added to the definition.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddConstraint(MySqlBaseTableConstraint constraint, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = constraint switch
			{
				MySqlBaseUniqueConstraint u => _GridConstraints.Rows.Add("UNIQUE", (u.Name ?? string.Empty), _MySqlBaseEditors._JoinNames(u.Columns), true),
				MySqlBaseCheckConstraint c => _GridConstraints.Rows.Add("CHECK", (c.Name ?? string.Empty), c.Expression, c.IsEnforced),
				_ => throw new ArgumentException("The constraint is no UNIQUE key or CHECK constraint.", nameof(constraint))
			};
			DataGridViewRow row = _GridConstraints.Rows[n];
			row.Tag = constraint;
			if(constraint is MySqlBaseUniqueConstraint)
			{
				row.Cells[_CON_ENFORCED].ReadOnly = true;
				row.Cells[_CON_ENFORCED].Style.ForeColor = SystemColors.GrayText;
			}

			if(add)
			{
				if(constraint is MySqlBaseUniqueConstraint u) { _Target.Uniques.Add(u); } else { _Target.Checks.Add((MySqlBaseCheckConstraint) constraint); }
			}
			return row;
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
	private DataGridViewRow _AddKey(MySqlBaseForeignKey key, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _GridKeys.Rows.Add((key.Name ?? string.Empty), _MySqlBaseEditors._JoinNames(key.Columns), key.Table, _MySqlBaseEditors._JoinNames(key.ReferencedColumns),
									   _MySqlBaseEditors._GetItem(_GridKeys.Columns[_FK_DELETE], (key.OnDelete ?? string.Empty)),
									   _MySqlBaseEditors._GetItem(_GridKeys.Columns[_FK_UPDATE], (key.OnUpdate ?? string.Empty)));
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
		for(int i = 2; _Target.Columns.Any(m => string.Equals(m.Name, rval, StringComparison.OrdinalIgnoreCase)); i++) { rval = ("column" + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Sets the columns of the definition in the order of the grid.</summary>
	private void _SyncColumns()
	{
		_Target.Columns.Clear();
		_Target.Columns.AddRange(_GridColumns.Rows.Cast<DataGridViewRow>().Select(m => (MySqlBaseColumnDefinition) m.Tag!));
	}


	/// <summary>Sets the constraints and foreign keys of the definition in the order of the grids.</summary>
	private void _SyncConstraints()
	{
		List<object> constraints = _GridConstraints.Rows.Cast<DataGridViewRow>().Select(m => m.Tag!).ToList();
		_Target.Uniques.Clear();
		_Target.Uniques.AddRange(constraints.OfType<MySqlBaseUniqueConstraint>());
		_Target.Checks.Clear();
		_Target.Checks.AddRange(constraints.OfType<MySqlBaseCheckConstraint>());
		_Target.ForeignKeys.Clear();
		_Target.ForeignKeys.AddRange(_GridKeys.Rows.Cast<DataGridViewRow>().Select(m => (MySqlBaseForeignKey) m.Tag!));
	}


	/// <summary>Removes a column.</summary>
	/// <param name="row">Row of the column.</param>
	private void _RemoveColumn(DataGridViewRow? row)
	{
		if(row is null) { return; }

		MySqlBaseColumnDefinition column = (MySqlBaseColumnDefinition) row.Tag!;
		_GridColumns.EndEdit();
		_GridColumns.Rows.Remove(row);
		_Target.PrimaryKey.RemoveAll(m => string.Equals(m, column.Name, StringComparison.OrdinalIgnoreCase));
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
		_MySqlBaseEditors._Edit(_GridColumns, row, -1);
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
	private void _SetKey(MySqlBaseColumnDefinition column, bool key)
	{
		_Target.PrimaryKey.RemoveAll(m => string.Equals(m, column.Name, StringComparison.OrdinalIgnoreCase));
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

		_LabelColumns.Text = (IsReadOnly || (_Original is null)) ? string.Empty
							 : "mysqlbase:table.columnhint".LookUp("Changed and moved columns are written anew with CHANGE COLUMN; changing a type converts the values.");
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


	/// <summary>Gets the box of the storage engine, for tests.</summary>
	internal ComboBox _EngineBox
	{
		get { return _ComboEngine; }
	}


	/// <summary>Gets the box of the collation, for tests.</summary>
	internal ComboBox _CollationBox
	{
		get { return _ComboCollation; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the "System versioning" check box, for tests.</summary>
	internal CheckBox _VersioningBox
	{
		get { return _CheckVersioning; }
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


	/// <summary>Gets the row that is selected when its grid is shown first, for tests.</summary>
	internal DataGridViewRow? _SelectedRow
	{
		get { return _PendingRow; }
	}


	/// <summary>Gets the definition that the pages edit, for tests.</summary>
	internal MySqlBaseTableDefinition _Definition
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
		return _AddColumn(new MySqlBaseColumnDefinition(name, type));
	}


	/// <summary>Adds a constraint as "Add UNIQUE" and "Add CHECK" do, for tests.</summary>
	/// <param name="constraint">A <see cref="MySqlBaseUniqueConstraint"/> or a <see cref="MySqlBaseCheckConstraint"/>.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddConstraintForTest(MySqlBaseTableConstraint constraint)
	{
		return _AddConstraint(constraint, true);
	}


	/// <summary>Adds a foreign key as "Add Foreign Key" does, for tests.</summary>
	/// <param name="key">Foreign key.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddKeyForTest(MySqlBaseForeignKey key)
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
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _Target.GetError(_Original); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return (IsReadOnly ? [] : _Target.GetStatements(_Original));
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed one by one; the servers commit each change of the structure at once. Then the table is
	///          read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await _Catalog.ExecuteInDatabaseAsync(_Target.Database, statements, cancellationToken);
		_Loaded = await MySqlBaseTableDefinition.LoadAsync(_Catalog, _Target.Database, _Target.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _Target.Clone());
		_Target = _Original.Clone();
		_Loaded = null;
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

	/// <summary>Handles the CheckedChanged event of the "System versioning" check box.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _CheckVersioning_CheckedChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.IsSystemVersioned = _CheckVersioning.Checked;
		_OnInputChanged();
	}


	/// <summary>Handles the TextChanged event of the fields of the "General" page.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextGeneral_TextChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		if(sender == _TextName) { _Target.Name = _TextName.Text.Trim(); }
		else if(sender == _ComboEngine) { _Target.Engine = _MySqlBaseEditors._NullIfEmpty(_ComboEngine.Text.Trim()); }
		else if(sender == _ComboCollation) { _Target.Collation = _MySqlBaseEditors._NullIfEmpty(_ComboCollation.Text.Trim()); }
		else { _Target.Comment = _MySqlBaseEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n")); }
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the columns grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridColumns_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridColumns.Rows[e.RowIndex];
		MySqlBaseColumnDefinition column = (MySqlBaseColumnDefinition) row.Tag!;
		string text = _MySqlBaseEditors._GetText(row, e.ColumnIndex);
		bool check = (row.Cells[e.ColumnIndex].Value is true);

		switch(e.ColumnIndex)
		{
			case _COL_NAME:
				_Target.RenameColumn(column, text);
				_FillConstraints();
				_FillKeys();
				_Filling = true;
				try
				{
					foreach(DataGridViewRow i in _GridColumns.Rows)
					{
						i.Cells[_COL_GENERATED].Value = (((MySqlBaseColumnDefinition) i.Tag!).Generated ?? string.Empty);
					}
				}
				finally { _Filling = false; }
				break;
			case _COL_TYPE: column.Type = text; break;
			case _COL_KEY: _SetKey(column, check); break;
			case _COL_NOTNULL: column.IsNotNull = check; break;
			case _COL_DEFAULT: column.Default = _MySqlBaseEditors._NullIfEmpty(text); break;
			case _COL_AUTO: column.IsAutoIncrement = check; break;
			case _COL_GENERATED: column.Generated = _MySqlBaseEditors._NullIfEmpty(text); break;
			case _COL_STORED: column.IsStored = check; break;
			case _COL_ONUPDATE: column.OnUpdate = _MySqlBaseEditors._NullIfEmpty(text); break;
			case _COL_COLLATION: column.Collation = _MySqlBaseEditors._NullIfEmpty(text); break;
			case _COL_INVISIBLE: column.IsInvisible = check; break;
			case _COL_COMMENT: column.Comment = _MySqlBaseEditors._NullIfEmpty(Convert.ToString(row.Cells[_COL_COMMENT].Value, CultureInfo.InvariantCulture) ?? string.Empty); break;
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
		string? name = _MySqlBaseEditors._NullIfEmpty(_MySqlBaseEditors._GetText(row, _CON_NAME));
		string definition = _MySqlBaseEditors._GetText(row, _CON_DEFINITION);

		if(row.Tag is MySqlBaseUniqueConstraint u)
		{
			u.Name = name;
			u.Columns.Clear();
			u.Columns.AddRange(_MySqlBaseEditors._SplitNames(definition));
		}
		else if(row.Tag is MySqlBaseCheckConstraint c)
		{
			c.Name = name;
			c.Expression = definition;
			c.IsEnforced = (row.Cells[_CON_ENFORCED].Value is true);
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
		MySqlBaseForeignKey key = (MySqlBaseForeignKey) row.Tag!;

		key.Name = _MySqlBaseEditors._NullIfEmpty(_MySqlBaseEditors._GetText(row, _FK_NAME));
		key.Columns.Clear();
		key.Columns.AddRange(_MySqlBaseEditors._SplitNames(_MySqlBaseEditors._GetText(row, _FK_COLUMNS)));
		key.Table = _MySqlBaseEditors._GetText(row, _FK_TABLE);
		key.ReferencedColumns.Clear();
		key.ReferencedColumns.AddRange(_MySqlBaseEditors._SplitNames(_MySqlBaseEditors._GetText(row, _FK_REFERENCES)));
		key.OnDelete = _MySqlBaseEditors._NullIfEmpty(_MySqlBaseEditors._GetText(row, _FK_DELETE));
		key.OnUpdate = _MySqlBaseEditors._NullIfEmpty(_MySqlBaseEditors._GetText(row, _FK_UPDATE));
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


	/// <summary>Handles the EditingControlShowing event of the grids: types, collations and table names are completed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
	{
		if(e.Control is not TextBox box) { return; }

		int column = (((DataGridView) sender!).CurrentCell?.ColumnIndex ?? -1);
		string[]? items = (sender == _GridColumns) ? column switch { _COL_TYPE => _Types, _COL_COLLATION => _Collations, _ => null }
						  : ((sender == _GridKeys) && (column == _FK_TABLE)) ? _TableNames.Select(_Target.GetTableReference).ToArray() : null;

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
		grid.BeginInvoke(() => _MySqlBaseEditors._Edit(grid, row, cell));
	}


	/// <summary>Handles the Click event of the "Add Column" button: a column is added and its name is edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		_MySqlBaseEditors._Edit(_GridColumns, _AddColumn(new MySqlBaseColumnDefinition(_GetNewColumnName(), "int")), _COL_NAME);
	}
}
