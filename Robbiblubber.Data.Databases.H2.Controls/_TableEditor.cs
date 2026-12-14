namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 tables (New › Table…, Properties… of a table, a column or a constraint,
///          New › Column…, Unique Constraint…, Check Constraint… and Foreign Key…).</summary>
/// <remarks><para>Pages: "General" (name, schema, storage of a new table, name of the primary key, comment), "Columns" (name,
///          type, primary key, NOT NULL, default, identity, generated expression, ON UPDATE, invisible, comment), "Constraints"
///          (UNIQUE and CHECK) and "Foreign Keys".</para>
///          <para>The pages edit an <see cref="H2TableDefinition"/>; <see cref="H2TableDefinition.GetStatements"/> makes the
///          changes of an existing table with ALTER TABLE, so the rows stay. Renaming a column renames it in the constraints as
///          well. New columns can be placed anywhere, existing columns keep their order.</para></remarks>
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

	/// <summary>Index of the identity column of the columns grid.</summary>
	private const int _COL_IDENTITY = 5;

	/// <summary>Index of the generated expression column of the columns grid.</summary>
	private const int _COL_GENERATED = 6;

	/// <summary>Index of the ON UPDATE column of the columns grid.</summary>
	private const int _COL_ONUPDATE = 7;

	/// <summary>Index of the invisible column of the columns grid.</summary>
	private const int _COL_INVISIBLE = 8;

	/// <summary>Index of the comment column of the columns grid.</summary>
	private const int _COL_COMMENT = 9;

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

	/// <summary>Identity entry ALWAYS.</summary>
	private const string _ALWAYS = "ALWAYS";

	/// <summary>Identity entry BY DEFAULT.</summary>
	private const string _BY_DEFAULT = "BY DEFAULT";

	/// <summary>Type of new columns.</summary>
	private const string _NEW_COLUMN_TYPE = "CHARACTER VARYING(255)";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Types offered for columns; any other type can be entered.</summary>
	private static readonly string[] _Types = ["INTEGER", "BIGINT", "SMALLINT", "TINYINT", "NUMERIC(10, 2)", "DECFLOAT", "REAL", "DOUBLE PRECISION", "BOOLEAN",
											   "CHARACTER VARYING(255)", "VARCHAR_IGNORECASE(255)", "CHARACTER(10)", "CHARACTER LARGE OBJECT", "BINARY VARYING(255)",
											   "BINARY LARGE OBJECT", "DATE", "TIME", "TIMESTAMP", "TIMESTAMP WITH TIME ZONE", "INTERVAL DAY TO SECOND", "UUID", "JSON",
											   "INTEGER ARRAY", "CHARACTER VARYING ARRAY"];

	/// <summary>Entries of the identity column; the empty entry is none.</summary>
	private static readonly string[] _Identities = [string.Empty, _ALWAYS, _BY_DEFAULT];

	/// <summary>Actions of foreign keys; the empty entry is RESTRICT, the default of H2.</summary>
	private static readonly string[] _Actions = [string.Empty, "CASCADE", "SET NULL", "SET DEFAULT"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Folder that holds the table, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Names of the tables of the schema.</summary>
	private readonly string[] _TableNames;

	/// <summary>Definition of the table in the database, NULL for a new table.</summary>
	private H2TableDefinition? _Original;

	/// <summary>Definition that the pages edit.</summary>
	private H2TableDefinition _Target;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2TableDefinition? _Loaded = null;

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

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Storage: CACHED or MEMORY.</summary>
	private readonly ComboBox _ComboStorage = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Storage of an existing table, which cannot be changed.</summary>
	private readonly TextBox _TextStorage = new() { ReadOnly = true };

	/// <summary>Name of the primary key.</summary>
	private readonly TextBox _TextKeyName = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _H2Editors._CreateCommentBox(72);

	/// <summary>Note on the "General" page why the table is read-only.</summary>
	private readonly Label _LabelReadOnly = _H2Editors._CreateFooter(string.Empty);

	/// <summary>Note on the "Columns" page.</summary>
	private readonly Label _LabelColumns = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Context of the command, NULL for none; it configures the auto completion.</summary>
	private readonly CatalogCommandContext? _Context;

	/// <summary>Columns.</summary>
	private readonly DataGridView _GridColumns = _H2Editors._CreateGrid();

	/// <summary>UNIQUE and CHECK constraints.</summary>
	private readonly DataGridView _GridConstraints = _H2Editors._CreateGrid();

	/// <summary>Foreign keys.</summary>
	private readonly DataGridView _GridKeys = _H2Editors._CreateGrid();

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = _H2Editors._CreateButton();

	/// <summary>"Remove" button of the columns.</summary>
	private readonly Button _ButtonRemove = _H2Editors._CreateButton();

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = _H2Editors._CreateButton();

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = _H2Editors._CreateButton();

	/// <summary>"Add UNIQUE" button.</summary>
	private readonly Button _ButtonAddUnique = _H2Editors._CreateButton();

	/// <summary>"Add CHECK" button.</summary>
	private readonly Button _ButtonAddCheck = _H2Editors._CreateButton();

	/// <summary>"Remove" button of the constraints.</summary>
	private readonly Button _ButtonRemoveConstraint = _H2Editors._CreateButton();

	/// <summary>"Add Foreign Key" button.</summary>
	private readonly Button _ButtonAddKey = _H2Editors._CreateButton();

	/// <summary>"Remove" button of the foreign keys.</summary>
	private readonly Button _ButtonRemoveKey = _H2Editors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema of the table, unquoted.</param>
	/// <param name="folder">Folder that holds the table, NULL if unknown.</param>
	/// <param name="tableNames">Names of the tables of the schema; a new table gets another name.</param>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added and edited.</param>
	/// <param name="constraint">Name of the UNIQUE or CHECK constraint or foreign key that is selected on its page; NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added and edited on its page: UNIQUE, CHECK or FOREIGN_KEY; NULL for
	///                             none.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion of the cells.</param>
	internal _TableEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> tableNames, H2TableDefinition? original,
						  string? column = null, bool newColumn = false, string? constraint = null, CatalogConstraintType? newConstraint = null,
						  CatalogCommandContext? context = null)
	{
		_Catalog = catalog;
		_Context = context;
		_Folder = folder;
		_TableNames = tableNames.ToArray();
		_Original = original;
		_Target = (original?.Clone() ?? _CreateTable(schema));

		Title = ((original is not null) ? "h2:table.title.properties".LookUp("Table Properties: $name", ("name", original.Name)) : "h2:table.title.new".LookUp("New Table"));

		_ComboStorage.Items.AddRange([H2TableDefinition.CACHED, H2TableDefinition.MEMORY]);

		_PageGeneral = new("h2:table.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:table.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:table.schema".LookUp("Schema:"), _TextSchema);
		_PageGeneral.AddField("h2:table.storage".LookUp("&Storage:"), _ComboStorage);
		_PageGeneral.AddField(string.Empty, _H2Editors._CreateNote("h2:table.storagehint".LookUp("CACHED tables are stored on disk, MEMORY tables are kept in memory and saved. The storage cannot be changed later.")));
		_PageGeneral.AddField("h2:table.keyname".LookUp("&Primary key name:"), _TextKeyName);
		_PageGeneral.AddField("h2:table.comment".LookUp("&Comment:"), _TextComment);
		_PageGeneral.AddFooter(_LabelReadOnly);

		_PageColumns = new("h2:table.page.columns".LookUp("Columns"));
		_BuildColumnsGrid();
		_ButtonAdd.Text = "h2:table.addcolumn".LookUp("Add &Column");
		_ButtonRemove.Text = "h2:table.remove".LookUp("&Remove");
		_ButtonUp.Text = "h2:table.up".LookUp("&Up");
		_ButtonDown.Text = "h2:table.down".LookUp("&Down");
		_PageColumns.AddFill(_H2Editors._CreateGridPanel(_GridColumns, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));
		_PageColumns.AddRow(_LabelColumns);

		_PageConstraints = new("h2:table.page.constraints".LookUp("Constraints"));
		_BuildConstraintsGrid();
		_ButtonAddUnique.Text = "h2:table.addunique".LookUp("Add &UNIQUE");
		_ButtonAddCheck.Text = "h2:table.addcheck".LookUp("Add C&HECK");
		_ButtonRemoveConstraint.Text = "h2:table.remove".LookUp("&Remove");
		_PageConstraints.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
											Text = "h2:table.constrainthint".LookUp("UNIQUE: the columns, separated by commas. CHECK: the condition. The primary key is set on the Columns page.") });
		_PageConstraints.AddFill(_H2Editors._CreateGridPanel(_GridConstraints, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint));

		_PageKeys = new("h2:table.page.foreignkeys".LookUp("Foreign Keys"));
		_BuildKeysGrid();
		_ButtonAddKey.Text = "h2:table.addforeignkey".LookUp("Add &Foreign Key");
		_ButtonRemoveKey.Text = "h2:table.remove".LookUp("&Remove");
		_PageKeys.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									 Text = "h2:table.foreignkeyhint".LookUp("Columns are separated by commas. Leave the referenced columns empty to reference the primary key. An empty action is RESTRICT.") });
		_PageKeys.AddFill(_H2Editors._CreateGridPanel(_GridKeys, _ButtonAddKey, _ButtonRemoveKey));

		Pages = [_PageGeneral, _PageColumns, _PageConstraints, _PageKeys];

		_Fill();
		_SetReadOnly();
		if(IsReadOnly)
		{
			if(column is not null) { _PendingRow = _FindColumnRow(column); }
		}
		else if(newColumn)
		{
			_PendingRow = _AddColumn(new H2ColumnDefinition(_GetNewColumnName(), _NEW_COLUMN_TYPE));
			_PendingCell = _COL_NAME;
		}
		else if(newConstraint is CatalogConstraintType type)
		{
			(_PendingRow, _PendingCell) = type switch
			{
				CatalogConstraintType.UNIQUE => (_AddConstraint(new H2UniqueConstraint([]), true), _CON_DEFINITION),
				CatalogConstraintType.CHECK => (_AddConstraint(new H2CheckConstraint(string.Empty), true), _CON_DEFINITION),
				CatalogConstraintType.FOREIGN_KEY => (_AddKey(new H2ForeignKey([], string.Empty), true), _FK_COLUMNS),
				_ => throw new ArgumentException("A primary key is set on the Columns page.", nameof(newConstraint))
			};
		}
		else if(column is not null) { _PendingRow = _FindColumnRow(column); }
		if((constraint is not null) && (_PendingRow is null)) { _PendingRow = _FindConstraintRow(constraint); }

		_TextName.TextChanged += _TextGeneral_TextChanged;
		_TextKeyName.TextChanged += _TextGeneral_TextChanged;
		_TextComment.TextChanged += _TextGeneral_TextChanged;
		_ComboStorage.SelectedIndexChanged += _ComboStorage_SelectedIndexChanged;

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
		_ButtonAddUnique.Click += (s, e) => _H2Editors._Edit(_GridConstraints, _AddConstraint(new H2UniqueConstraint([]), true), _CON_DEFINITION);
		_ButtonAddCheck.Click += (s, e) => _H2Editors._Edit(_GridConstraints, _AddConstraint(new H2CheckConstraint(string.Empty), true), _CON_DEFINITION);
		_ButtonRemoveConstraint.Click += (s, e) => _RemoveRow(_GridConstraints, _GridConstraints.CurrentRow);
		_ButtonAddKey.Click += (s, e) => _H2Editors._Edit(_GridKeys, _AddKey(new H2ForeignKey([], string.Empty), true), _FK_COLUMNS);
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
	internal static async Task<CatalogCommandResult> _EditAsync(H2TableItem table, CatalogCommandContext context, string? column = null, bool newColumn = false,
																string? constraint = null, CatalogConstraintType? newConstraint = null)
	{
		H2TableDefinition original = (await table.GetTableDefinitionAsync(context.CancellationToken)
									  ?? throw new InvalidOperationException("h2:table.missing".LookUp("The table $name no longer exists.", ("name", table.QualifiedName))));
		CatalogFolder? folder = (table.Parent as CatalogFolder);

		using _TableEditor editor = new(table.Catalog, table.SchemaName, folder, await _H2Editors._GetNamesAsync(folder, context.CancellationToken), original, column, newColumn,
										constraint, newConstraint, context);
		return CatalogObjectDialog.Show(editor, context, _GetPage(column, newColumn, constraint, newConstraint, editor));
	}


	/// <summary>Shows the editor for a new table.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">"Tables" folder of the schema, NULL if unknown.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(H2SchemaItem schema, CatalogFolder? folder, CatalogCommandContext context)
	{
		using _TableEditor editor = new(schema.Catalog, schema.Name, folder, await _H2Editors._GetNamesAsync(folder, context.CancellationToken), null, context: context);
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

		return ((editor._PendingRow?.DataGridView == editor._GridKeys) ? _PAGE_KEYS : _PAGE_CONSTRAINTS);
	}


	/// <summary>Gets the entry of the identity column for an identity.</summary>
	/// <param name="identity">Identity.</param>
	/// <returns>Returns the entry.</returns>
	private static string _GetIdentityText(H2Identity identity)
	{
		return identity switch { H2Identity.ALWAYS => _ALWAYS, H2Identity.BY_DEFAULT => _BY_DEFAULT, _ => string.Empty };
	}


	/// <summary>Gets the identity of an entry of the identity column.</summary>
	/// <param name="text">Entry.</param>
	/// <returns>Returns the identity.</returns>
	private static H2Identity _GetIdentity(string text)
	{
		return text switch { _ALWAYS => H2Identity.ALWAYS, _BY_DEFAULT => H2Identity.BY_DEFAULT, _ => H2Identity.NONE };
	}


	/// <summary>Gets the entry of the action columns for a referential action.</summary>
	/// <param name="action">Action, NULL for none.</param>
	/// <returns>Returns the action in upper case, empty for none, <c>RESTRICT</c> and <c>NO ACTION</c>.</returns>
	private static string _GetActionText(string? action)
	{
		string rval = (action?.Trim().ToUpperInvariant() ?? string.Empty);
		return ((rval is "NO ACTION" or "RESTRICT") ? string.Empty : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new table.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <returns>Returns a table with a column ID as identity and primary key.</returns>
	private H2TableDefinition _CreateTable(string schema)
	{
		H2TableDefinition rval = new(schema, _H2Editors._GetNewName("NEW_TABLE", _TableNames));
		rval.Columns.Add(new H2ColumnDefinition("ID", "BIGINT") { Identity = H2Identity.ALWAYS });
		rval.PrimaryKey.Add("ID");

		return rval;
	}


	/// <summary>Gets the part of a query before an expression on the columns of the editor, for auto completion.</summary>
	/// <returns>Returns a query on a common table expression with the name of the table and the columns of the grid, so new and
	///          renamed columns are suggested as well.</returns>
	private string _GetColumnsPrefix()
	{
		return SqlCompletionPrefix.Columns(H2Language.Instance, _TextName.Text.Trim(), _GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _H2Editors._GetText(m, _COL_NAME)));
	}


	/// <summary>Creates the columns of the columns grid.</summary>
	private void _BuildColumnsGrid()
	{
		_GridColumns.Columns.Add(_H2Editors._TextColumn("h2:table.column.name".LookUp("Name"), 14F));
		_GridColumns.Columns.Add(_H2Editors._SqlColumn("h2:table.column.type".LookUp("Type"), 15F, _Context, m => SqlCompletionPrefix.DATA_TYPE));
		_GridColumns.Columns.Add(_H2Editors._CheckColumn("h2:table.column.key".LookUp("Key"), 5F));
		_GridColumns.Columns.Add(_H2Editors._CheckColumn("h2:table.column.notnull".LookUp("Not Null"), 6F));
		_GridColumns.Columns.Add(_H2Editors._SqlColumn("h2:table.column.default".LookUp("Default"), 11F, _Context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_H2Editors._ComboColumn("h2:table.column.identity".LookUp("Identity"), 10F, _Identities));
		_GridColumns.Columns.Add(_H2Editors._SqlColumn("h2:table.column.generated".LookUp("Generated As"), 12F, _Context, m => _GetColumnsPrefix()));
		_GridColumns.Columns.Add(_H2Editors._SqlColumn("h2:table.column.onupdate".LookUp("On Update"), 10F, _Context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_H2Editors._CheckColumn("h2:table.column.invisible".LookUp("Invisible"), 6F));
		_GridColumns.Columns.Add(_H2Editors._TextColumn("h2:table.column.comment".LookUp("Comment"), 11F));
	}


	/// <summary>Creates the columns of the constraints grid.</summary>
	private void _BuildConstraintsGrid()
	{
		DataGridViewTextBoxColumn kind = _H2Editors._TextColumn("h2:table.constraint.kind".LookUp("Kind"), 12F);
		kind.ReadOnly = true;
		_GridConstraints.Columns.Add(kind);
		_GridConstraints.Columns.Add(_H2Editors._TextColumn("h2:table.constraint.name".LookUp("Name"), 22F));
		_GridConstraints.Columns.Add(_H2Editors._SqlColumn("h2:table.constraint.definition".LookUp("Columns / Condition"), 66F, _Context, m => _GetColumnsPrefix()));
	}


	/// <summary>Creates the columns of the foreign keys grid.</summary>
	private void _BuildKeysGrid()
	{
		_GridKeys.Columns.Add(_H2Editors._TextColumn("h2:table.foreignkey.name".LookUp("Name"), 15F));
		_GridKeys.Columns.Add(_H2Editors._SqlColumn("h2:table.foreignkey.columns".LookUp("Columns"), 18F, _Context, m => _GetColumnsPrefix()));
		_GridKeys.Columns.Add(_H2Editors._SqlColumn("h2:table.foreignkey.table".LookUp("References Table"), 18F, _Context, m => SqlCompletionPrefix.TABLE));
		_GridKeys.Columns.Add(_H2Editors._SqlColumn("h2:table.foreignkey.references".LookUp("Referenced Columns"), 18F, _Context,
													m => ((_H2Editors._GetText(m, _FK_TABLE) is string t && (t.Length > 0)) ? SqlCompletionPrefix.Condition(t) : SqlCompletionPrefix.EXPRESSION)));
		_GridKeys.Columns.Add(_H2Editors._ComboColumn("h2:table.foreignkey.ondelete".LookUp("On Delete"), 15F, _Actions));
		_GridKeys.Columns.Add(_H2Editors._ComboColumn("h2:table.foreignkey.onupdate".LookUp("On Update"), 15F, _Actions));
	}


	/// <summary>Shows the definition that the pages edit.</summary>
	private void _Fill()
	{
		_Filling = true;
		try
		{
			_TextName.Text = _Target.Name;
			_TextSchema.Text = _Target.Schema;
			_ComboStorage.SelectedItem = ((_Target.StorageType == H2TableDefinition.MEMORY) ? H2TableDefinition.MEMORY : H2TableDefinition.CACHED);
			if(_Original is not null) { _H2Editors._Lock(_ComboStorage, _TextStorage, _Target.StorageType); }
			_TextKeyName.Text = (_Target.PrimaryKeyName ?? string.Empty);
			_TextComment.Text = _H2Editors._ShowComment(_Target.Comment);

			_GridColumns.Rows.Clear();
			foreach(H2ColumnDefinition i in _Target.Columns) { _AddColumnRow(i); }
			_FillConstraints();
			_FillKeys();

			_LabelReadOnly.Text = (_Original?.ReadOnlyReason ?? string.Empty);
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
			foreach(H2UniqueConstraint i in _Target.Uniques) { _AddConstraint(i, false); }
			foreach(H2CheckConstraint i in _Target.Checks) { _AddConstraint(i, false); }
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
			foreach(H2ForeignKey i in _Target.ForeignKeys) { _AddKey(i, false); }
		}
		finally { _Filling = filling; }
	}


	/// <summary>Makes the controls read-only if the table cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		_TextName.ReadOnly = _TextKeyName.ReadOnly = _TextComment.ReadOnly = true;
		_H2Editors._Lock(_ComboStorage, _TextStorage, _Target.StorageType);
		foreach(DataGridView i in new[] { _GridColumns, _GridConstraints, _GridKeys }) { i.ReadOnly = true; }
		foreach(Button i in new[] { _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint, _ButtonAddKey, _ButtonRemoveKey })
		{
			i.Visible = false;
		}
	}


	/// <summary>Adds a row for a column to the columns grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumnRow(H2ColumnDefinition column)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _GridColumns.Rows.Add(column.Name, column.Type, _Target.PrimaryKey.Contains(column.Name), column.IsNotNull, (column.Default ?? string.Empty),
										  _GetIdentityText(column.Identity), (column.Generated ?? string.Empty), (column.OnUpdate ?? string.Empty), column.IsInvisible,
										  (column.Comment ?? string.Empty));
			_GridColumns.Rows[n].Tag = column;

			return _GridColumns.Rows[n];
		}
		finally { _Filling = filling; }
	}


	/// <summary>Adds a column to the definition and the grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumn(H2ColumnDefinition column)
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
		return _GridColumns.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => ((H2ColumnDefinition) m.Tag!).Name == name);
	}


	/// <summary>Finds the row of a UNIQUE or CHECK constraint or a foreign key.</summary>
	/// <param name="name">Name of the constraint.</param>
	/// <returns>Returns the row of the constraints grid or the foreign keys grid, NULL if there is none.</returns>
	private DataGridViewRow? _FindConstraintRow(string name)
	{
		return _GridConstraints.Rows.Cast<DataGridViewRow>().Concat(_GridKeys.Rows.Cast<DataGridViewRow>())
							   .FirstOrDefault(m => (m.Tag is H2TableConstraint c) && (c.Name == name));
	}


	/// <summary>Adds a row for a constraint to the constraints grid.</summary>
	/// <param name="constraint">An <see cref="H2UniqueConstraint"/> or an <see cref="H2CheckConstraint"/>.</param>
	/// <param name="add">Determines if the constraint is added to the definition.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddConstraint(H2TableConstraint constraint, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = constraint switch
			{
				H2UniqueConstraint u => _GridConstraints.Rows.Add("UNIQUE", (u.Name ?? string.Empty), _H2Editors._JoinNames(u.Columns)),
				H2CheckConstraint c => _GridConstraints.Rows.Add("CHECK", (c.Name ?? string.Empty), c.Expression),
				_ => throw new ArgumentException("The constraint is no UNIQUE or CHECK constraint.", nameof(constraint))
			};
			_GridConstraints.Rows[n].Tag = constraint;

			if(add)
			{
				if(constraint is H2UniqueConstraint u) { _Target.Uniques.Add(u); } else { _Target.Checks.Add((H2CheckConstraint) constraint); }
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
	private DataGridViewRow _AddKey(H2ForeignKey key, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _GridKeys.Rows.Add((key.Name ?? string.Empty), _H2Editors._JoinNames(key.Columns), key.Table, _H2Editors._JoinNames(key.ReferencedColumns),
									   _H2Editors._GetItem(_GridKeys.Columns[_FK_DELETE], _GetActionText(key.OnDelete)),
									   _H2Editors._GetItem(_GridKeys.Columns[_FK_UPDATE], _GetActionText(key.OnUpdate)));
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
	/// <returns>Returns "COLUMN1", "COLUMN2" and so on.</returns>
	private string _GetNewColumnName()
	{
		string rval = "COLUMN1";
		for(int i = 2; _Target.Columns.Any(m => m.Name == rval); i++) { rval = ("COLUMN" + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Sets the columns of the definition in the order of the grid.</summary>
	private void _SyncColumns()
	{
		_Target.Columns.Clear();
		_Target.Columns.AddRange(_GridColumns.Rows.Cast<DataGridViewRow>().Select(m => (H2ColumnDefinition) m.Tag!));
	}


	/// <summary>Sets the constraints and foreign keys of the definition in the order of the grids.</summary>
	private void _SyncConstraints()
	{
		List<object> constraints = _GridConstraints.Rows.Cast<DataGridViewRow>().Select(m => m.Tag!).ToList();
		_Target.Uniques.Clear();
		_Target.Uniques.AddRange(constraints.OfType<H2UniqueConstraint>());
		_Target.Checks.Clear();
		_Target.Checks.AddRange(constraints.OfType<H2CheckConstraint>());
		_Target.ForeignKeys.Clear();
		_Target.ForeignKeys.AddRange(_GridKeys.Rows.Cast<DataGridViewRow>().Select(m => (H2ForeignKey) m.Tag!));
	}


	/// <summary>Removes a column.</summary>
	/// <param name="row">Row of the column.</param>
	private void _RemoveColumn(DataGridViewRow? row)
	{
		if(row is null) { return; }

		H2ColumnDefinition column = (H2ColumnDefinition) row.Tag!;
		_GridColumns.EndEdit();
		_GridColumns.Rows.Remove(row);
		_Target.PrimaryKey.Remove(column.Name);
		_SyncColumns();
		_OnInputChanged();
	}


	/// <summary>Gets if a column can be moved.</summary>
	/// <param name="row">Row of the column, NULL for none.</param>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	/// <returns>Returns TRUE for columns of new tables and new columns of existing tables, if the row is not at the end.</returns>
	private bool _CanMove(DataGridViewRow? row, int offset)
	{
		if((row is null) || IsReadOnly) { return false; }

		int n = (row.Index + offset);
		if((n < 0) || (n >= _GridColumns.Rows.Count)) { return false; }

		return ((_Original is null) || (!((H2ColumnDefinition) row.Tag!).IsExisting));
	}


	/// <summary>Moves a column.</summary>
	/// <param name="row">Row of the column.</param>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	private void _MoveColumn(DataGridViewRow? row, int offset)
	{
		if(!_CanMove(row, offset)) { return; }

		int n = (row!.Index + offset);
		_GridColumns.EndEdit();
		_GridColumns.Rows.Remove(row);
		_GridColumns.Rows.Insert(n, row);
		_H2Editors._Edit(_GridColumns, row, -1);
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
	private void _SetKey(H2ColumnDefinition column, bool key)
	{
		_Target.PrimaryKey.Remove(column.Name);
		if(key) { _Target.PrimaryKey.Add(column.Name); }
	}


	/// <summary>Enables or disables the buttons.</summary>
	private void _UpdateButtons()
	{
		_ButtonRemove.Enabled = (_GridColumns.CurrentRow is not null);
		_ButtonUp.Enabled = _CanMove(_GridColumns.CurrentRow, -1);
		_ButtonDown.Enabled = _CanMove(_GridColumns.CurrentRow, 1);
		_ButtonRemoveConstraint.Enabled = (_GridConstraints.CurrentRow is not null);
		_ButtonRemoveKey.Enabled = (_GridKeys.CurrentRow is not null);
	}


	/// <summary>Updates the notes and raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		_LabelColumns.Text = ((IsReadOnly || (_Original is null)) ? string.Empty
							  : "h2:table.columnhint".LookUp("New columns can be placed anywhere with Up and Down; existing columns keep their order. Changing a type converts the values."));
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


	/// <summary>Gets the storage box, for tests.</summary>
	internal ComboBox _StorageBox
	{
		get { return _ComboStorage; }
	}


	/// <summary>Gets the field for the name of the primary key, for tests.</summary>
	internal TextBox _KeyNameBox
	{
		get { return _TextKeyName; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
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
	internal H2TableDefinition _Definition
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
		return _AddColumn(new H2ColumnDefinition(name, type));
	}


	/// <summary>Adds a constraint as "Add UNIQUE" and "Add CHECK" do, for tests.</summary>
	/// <param name="constraint">An <see cref="H2UniqueConstraint"/> or an <see cref="H2CheckConstraint"/>.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddConstraintForTest(H2TableConstraint constraint)
	{
		return _AddConstraint(constraint, true);
	}


	/// <summary>Adds a foreign key as "Add Foreign Key" does, for tests.</summary>
	/// <param name="key">Foreign key.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddKeyForTest(H2ForeignKey key)
	{
		return _AddKey(key, true);
	}


	/// <summary>Removes a column as "Remove" does, for tests.</summary>
	/// <param name="index">Row index.</param>
	internal void _RemoveColumnForTest(int index)
	{
		_RemoveColumn(_GridColumns.Rows[index]);
	}


	/// <summary>Gets if a column can be moved, for tests.</summary>
	/// <param name="index">Row index.</param>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	/// <returns>Returns TRUE if "Up" or "Down" moves the column.</returns>
	internal bool _CanMoveForTest(int index, int offset)
	{
		return _CanMove(_GridColumns.Rows[index], offset);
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
	/// <remarks>H2 commits each statement on its own, so the statements before a failing one stay done; then the table is read
	///          again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2TableDefinition.LoadAsync(_Catalog, _Target.Schema, _Target.Name, cancellationToken);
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
		_ComboStorage.Dispose();
		_TextStorage.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the SelectedIndexChanged event of the storage box.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboStorage_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.StorageType = (Convert.ToString(_ComboStorage.SelectedItem, CultureInfo.InvariantCulture) ?? H2TableDefinition.CACHED);
		_OnInputChanged();
	}


	/// <summary>Handles the TextChanged event of the fields of the "General" page.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextGeneral_TextChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		if(sender == _TextName)
		{
			string old = _Target.Name;
			_Target.Name = _TextName.Text.Trim();
			if(_Original is null)
			{
				foreach(H2ForeignKey i in _Target.ForeignKeys.Where(m => m.Table.Trim() == old)) { i.Table = _Target.Name; }
				_FillKeys();
			}
		}
		else if(sender == _TextKeyName) { _Target.PrimaryKeyName = _H2Editors._NullIfEmpty(_TextKeyName.Text.Trim()); }
		else { _Target.Comment = _H2Editors._GetComment(_TextComment); }
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the columns grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridColumns_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridColumns.Rows[e.RowIndex];
		H2ColumnDefinition column = (H2ColumnDefinition) row.Tag!;
		string text = _H2Editors._GetText(row, e.ColumnIndex);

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
			case _COL_DEFAULT: column.Default = _H2Editors._NullIfEmpty(text); break;
			case _COL_IDENTITY: column.Identity = _GetIdentity(text); break;
			case _COL_GENERATED: column.Generated = _H2Editors._NullIfEmpty(text); break;
			case _COL_ONUPDATE: column.OnUpdate = _H2Editors._NullIfEmpty(text); break;
			case _COL_INVISIBLE: column.IsInvisible = (row.Cells[_COL_INVISIBLE].Value is true); break;
			case _COL_COMMENT: column.Comment = _H2Editors._NullIfEmpty(Convert.ToString(row.Cells[_COL_COMMENT].Value, CultureInfo.InvariantCulture) ?? string.Empty); break;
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
		string? name = _H2Editors._NullIfEmpty(_H2Editors._GetText(row, _CON_NAME));
		string definition = _H2Editors._GetText(row, _CON_DEFINITION);

		if(row.Tag is H2UniqueConstraint u)
		{
			u.Name = name;
			u.Columns.Clear();
			u.Columns.AddRange(_H2Editors._SplitNames(definition));
		}
		else if(row.Tag is H2CheckConstraint c)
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
		H2ForeignKey key = (H2ForeignKey) row.Tag!;

		key.Name = _H2Editors._NullIfEmpty(_H2Editors._GetText(row, _FK_NAME));
		key.Columns.Clear();
		key.Columns.AddRange(_H2Editors._SplitNames(_H2Editors._GetText(row, _FK_COLUMNS)));
		key.Table = _H2Editors._GetText(row, _FK_TABLE);
		key.ReferencedColumns.Clear();
		key.ReferencedColumns.AddRange(_H2Editors._SplitNames(_H2Editors._GetText(row, _FK_REFERENCES)));
		key.OnDelete = _H2Editors._NullIfEmpty(_H2Editors._GetText(row, _FK_DELETE));
		key.OnUpdate = _H2Editors._NullIfEmpty(_H2Editors._GetText(row, _FK_UPDATE));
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
		string[]? items = ((sender == _GridColumns) && (column == _COL_TYPE)) ? _Types : ((sender == _GridKeys) && (column == _FK_TABLE)) ? _TableNames : null;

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
		grid.BeginInvoke(() => _H2Editors._Edit(grid, row, cell));
	}


	/// <summary>Handles the Click event of the "Add Column" button: a column is added at the end and its name is edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		_H2Editors._Edit(_GridColumns, _AddColumn(new H2ColumnDefinition(_GetNewColumnName(), _NEW_COLUMN_TYPE)), _COL_NAME);
	}
}
