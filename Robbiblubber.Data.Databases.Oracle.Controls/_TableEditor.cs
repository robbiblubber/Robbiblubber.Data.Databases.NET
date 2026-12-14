namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle tables (New › Table… of a schema, Properties… of a table, a column or a
///          constraint, and New › Column…, Unique Constraint…, Check Constraint… and Foreign Key… of a table).</summary>
/// <remarks><para>The page "General" has the name, the schema, the tablespace (only for new tables), the name of the primary key
///          and the comment. The page "Columns" has the columns with their data type, primary key, NOT NULL, default, identity,
///          expression of virtual columns and comment; the page "Constraints" has the UNIQUE and CHECK constraints, the page
///          "Foreign Keys" the foreign keys.</para>
///          <para>Each row remembers the column or constraint in the database, so changes alter it instead of creating a new one.
///          Renaming a column also renames it in the UNIQUE constraints and the foreign keys of the editor. New columns can only
///          be added at the end.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TableEditor: _DefinitionEditor<OracleTableDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Page "General".</summary>
	internal const int _PAGE_GENERAL = 0;

	/// <summary>Page "Columns".</summary>
	internal const int _PAGE_COLUMNS = 1;

	/// <summary>Page "Constraints".</summary>
	internal const int _PAGE_CONSTRAINTS = 2;

	/// <summary>Page "Foreign Keys".</summary>
	internal const int _PAGE_KEYS = 3;

	/// <summary>Column of the column names.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Column of the data types.</summary>
	private const int _COL_TYPE = 1;

	/// <summary>Column of the primary key.</summary>
	private const int _COL_KEY = 2;

	/// <summary>Column of NOT NULL.</summary>
	private const int _COL_NOTNULL = 3;

	/// <summary>Column of the defaults.</summary>
	private const int _COL_DEFAULT = 4;

	/// <summary>Column of the identities.</summary>
	private const int _COL_IDENTITY = 5;

	/// <summary>Column of the expressions of virtual columns.</summary>
	private const int _COL_EXPRESSION = 6;

	/// <summary>Column of the column comments.</summary>
	private const int _COL_COMMENT = 7;

	/// <summary>Column of the constraint types.</summary>
	private const int _CON_TYPE = 0;

	/// <summary>Column of the constraint names.</summary>
	private const int _CON_NAME = 1;

	/// <summary>Column of the constraint definitions: columns or condition.</summary>
	private const int _CON_DEFINITION = 2;

	/// <summary>Column of the constraint states.</summary>
	private const int _CON_ENABLED = 3;

	/// <summary>Column of the foreign key names.</summary>
	private const int _FK_NAME = 0;

	/// <summary>Column of the foreign key columns.</summary>
	private const int _FK_COLUMNS = 1;

	/// <summary>Column of the referenced tables.</summary>
	private const int _FK_TABLE = 2;

	/// <summary>Column of the referenced columns.</summary>
	private const int _FK_REFERENCED = 3;

	/// <summary>Column of the delete actions.</summary>
	private const int _FK_DELETE = 4;

	/// <summary>Column of the foreign key states.</summary>
	private const int _FK_ENABLED = 5;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Owner of the table.</summary>
	private readonly string _Owner;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Tablespace.</summary>
	private readonly TextBox _TextTablespace = new();

	/// <summary>Name of the primary key.</summary>
	private readonly TextBox _TextKeyName = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _OracleEditors._CreateComment();

	/// <summary>Grid of the columns.</summary>
	private readonly DataGridView _GridColumns = _OracleEditors._CreateGrid();

	/// <summary>Grid of the UNIQUE and CHECK constraints.</summary>
	private readonly DataGridView _GridConstraints = _OracleEditors._CreateGrid();

	/// <summary>Grid of the foreign keys.</summary>
	private readonly DataGridView _GridKeys = _OracleEditors._CreateGrid();

	/// <summary>"Add" button of the columns.</summary>
	private readonly Button _ButtonAdd;

	/// <summary>"Remove" button of the columns.</summary>
	private readonly Button _ButtonRemove;

	/// <summary>"Up" button of the columns.</summary>
	private readonly Button _ButtonUp;

	/// <summary>"Down" button of the columns.</summary>
	private readonly Button _ButtonDown;

	/// <summary>"Add Unique" button.</summary>
	private readonly Button _ButtonAddUnique;

	/// <summary>"Add Check" button.</summary>
	private readonly Button _ButtonAddCheck;

	/// <summary>"Remove" button of the constraints.</summary>
	private readonly Button _ButtonRemoveConstraint;

	/// <summary>"Add" button of the foreign keys.</summary>
	private readonly Button _ButtonAddKey;

	/// <summary>"Remove" button of the foreign keys.</summary>
	private readonly Button _ButtonRemoveKey;

	/// <summary>Determines if the rows refer to a definition that has been replaced after a failed change.</summary>
	private bool _Rebase = false;

	/// <summary>Name of the column whose name is being edited, NULL if none.</summary>
	private string? _EditedName = null;

	/// <summary>Row that is selected when its grid is shown first, NULL for none.</summary>
	private DataGridViewRow? _PendingRow = null;

	/// <summary>Index of the cell of <see cref="_PendingRow"/> that is edited when the grid is shown first, -1 to select the row
	///          only.</summary>
	private int _PendingCell = -1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="owner">Owner of the table.</param>
	/// <param name="folder">Folder that holds the table, NULL if unknown.</param>
	/// <param name="usedNames">Names of the tables of the folder; a new table gets another name.</param>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="column">Column that is selected, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added.</param>
	/// <param name="constraint">Name of the constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of the constraint that is added: UNIQUE, CHECK or FOREIGN KEY; NULL for none.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion of the cells.</param>
	/// <exception cref="ArgumentException">Thrown when a primary key is to be added.</exception>
	internal _TableEditor(ICatalog catalog, string owner, CatalogFolder? folder, IEnumerable<string> usedNames, OracleTableDefinition? original, string? column = null,
						  bool newColumn = false, string? constraint = null, CatalogConstraintType? newConstraint = null, CatalogCommandContext? context = null):
						  base(catalog, folder, CatalogKind.Table, original)
	{
		_Owner = owner;
		Title = ((original is null) ? "oracle:table.title.new".LookUp("New Table")
									: "oracle:table.title.properties".LookUp("Table Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:editor.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("oracle:editor.tablespace".LookUp("&Tablespace:"), _TextTablespace);
		general.AddField("oracle:table.keyname".LookUp("&Primary key name:"), _TextKeyName);
		general.AddField("oracle:editor.comment".LookUp("&Comment:"), _TextComment);
		_OracleEditors._AddFooter(general, original?.ReadOnlyReason ?? ((original is null) ? "oracle:table.newhint".LookUp("The primary key is set on the page Columns; an empty name lets Oracle choose one.")
																						  : "oracle:table.hint".LookUp("Oracle cannot change the order of columns: new columns are added at the end. The tablespace of an existing table is changed in the SQL window (ALTER TABLE … MOVE).")));

		CatalogEditorPage columns = new("oracle:table.page.columns".LookUp("Columns"));
		_GridColumns.Columns.Add(_OracleEditors._TextColumn("oracle:table.column.name".LookUp("Name"), 18F));
		_GridColumns.Columns.Add(_OracleEditors._SqlColumn("oracle:table.column.type".LookUp("Data type"), 16F, context, m => SqlCompletionPrefix.DATA_TYPE));
		_GridColumns.Columns.Add(_OracleEditors._CheckColumn("oracle:table.column.key".LookUp("Key"), 6F));
		_GridColumns.Columns.Add(_OracleEditors._CheckColumn("oracle:table.column.notnull".LookUp("Not null"), 7F));
		_GridColumns.Columns.Add(_OracleEditors._SqlColumn("oracle:table.column.default".LookUp("Default"), 13F, context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_ComboColumn("oracle:table.column.identity".LookUp("Identity"), 13F, string.Empty, OracleColumnDefinition.ALWAYS, OracleColumnDefinition.BY_DEFAULT,
											  OracleColumnDefinition.BY_DEFAULT_ON_NULL));
		_GridColumns.Columns.Add(_OracleEditors._SqlColumn("oracle:table.column.expression".LookUp("Virtual (expression)"), 13F, context, m => _GetColumnsPrefix()));
		_GridColumns.Columns.Add(_OracleEditors._TextColumn("oracle:table.column.comment".LookUp("Comment"), 14F));
		_ButtonAdd = _OracleEditors._CreateButton("oracle:editor.add".LookUp("&Add"));
		_ButtonRemove = _OracleEditors._CreateButton("oracle:editor.remove".LookUp("&Remove"));
		_ButtonUp = _OracleEditors._CreateButton("oracle:editor.up".LookUp("&Up"));
		_ButtonDown = _OracleEditors._CreateButton("oracle:editor.down".LookUp("&Down"));
		columns.AddFill(_OracleEditors._CreateGridPanel(_GridColumns, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));
		_OracleEditors._AddHint(columns, "oracle:table.columnshint".LookUp("Data types, defaults and expressions are written as in SQL. A default starting with ON NULL also applies to NULL; a virtual column needs no data type."));

		CatalogEditorPage constraints = new("oracle:table.page.constraints".LookUp("Constraints"));
		_GridConstraints.Columns.Add(_OracleEditors._TextColumn("oracle:table.constraint.type".LookUp("Type"), 12F));
		_GridConstraints.Columns[_CON_TYPE].ReadOnly = true;
		_GridConstraints.Columns.Add(_OracleEditors._TextColumn("oracle:table.constraint.name".LookUp("Name"), 25F));
		_GridConstraints.Columns.Add(_OracleEditors._SqlColumn("oracle:table.constraint.definition".LookUp("Columns or condition"), 53F, context, m => _GetColumnsPrefix()));
		_GridConstraints.Columns.Add(_OracleEditors._CheckColumn("oracle:table.constraint.enabled".LookUp("Enabled"), 10F));
		_ButtonAddUnique = _OracleEditors._CreateButton("oracle:table.addunique".LookUp("Add &Unique"));
		_ButtonAddCheck = _OracleEditors._CreateButton("oracle:table.addcheck".LookUp("Add C&heck"));
		_ButtonRemoveConstraint = _OracleEditors._CreateButton("oracle:editor.remove".LookUp("&Remove"));
		constraints.AddFill(_OracleEditors._CreateGridPanel(_GridConstraints, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint));
		_OracleEditors._AddHint(constraints, "oracle:table.constraintshint".LookUp("UNIQUE constraints list their columns separated by commas; CHECK constraints have a condition. An empty name lets Oracle choose one."));

		CatalogEditorPage keys = new("oracle:table.page.keys".LookUp("Foreign Keys"));
		_GridKeys.Columns.Add(_OracleEditors._TextColumn("oracle:table.key.name".LookUp("Name"), 18F));
		_GridKeys.Columns.Add(_OracleEditors._SqlColumn("oracle:table.key.columns".LookUp("Columns"), 18F, context, m => _GetColumnsPrefix()));
		_GridKeys.Columns.Add(_OracleEditors._SqlColumn("oracle:table.key.table".LookUp("References"), 20F, context, m => SqlCompletionPrefix.TABLE));
		_GridKeys.Columns.Add(_OracleEditors._SqlColumn("oracle:table.key.referenced".LookUp("Referenced columns"), 18F, context,
														m => ((_OracleEditors._GetText(m, _FK_TABLE) is string t && (t.Length > 0)) ? SqlCompletionPrefix.Condition(t) : SqlCompletionPrefix.EXPRESSION)));
		_GridKeys.Columns.Add(_ComboColumn("oracle:table.key.ondelete".LookUp("On delete"), 14F, string.Empty, OracleForeignKey.CASCADE, OracleForeignKey.SET_NULL));
		_GridKeys.Columns.Add(_OracleEditors._CheckColumn("oracle:table.constraint.enabled".LookUp("Enabled"), 10F));
		_ButtonAddKey = _OracleEditors._CreateButton("oracle:editor.add".LookUp("&Add"));
		_ButtonRemoveKey = _OracleEditors._CreateButton("oracle:editor.remove".LookUp("&Remove"));
		keys.AddFill(_OracleEditors._CreateGridPanel(_GridKeys, _ButtonAddKey, _ButtonRemoveKey));
		_OracleEditors._AddHint(keys, "oracle:table.keyshint".LookUp("The referenced table is written as in SQL, for example HR.DEPARTMENTS; without referenced columns the key refers to its primary key."));
		Pages = [general, columns, constraints, keys];

		OracleTableDefinition definition = (original ?? _CreateTemplate(owner, _OracleEditors._GetNewName("NEW_TABLE", usedNames)));
		_Show(definition);

		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextTablespace.ReadOnly = _TextKeyName.ReadOnly = _TextComment.ReadOnly = true;
			_GridColumns.ReadOnly = _GridConstraints.ReadOnly = _GridKeys.ReadOnly = true;
			_ButtonAdd.Enabled = _ButtonRemove.Enabled = _ButtonUp.Enabled = _ButtonDown.Enabled = false;
			_ButtonAddUnique.Enabled = _ButtonAddCheck.Enabled = _ButtonRemoveConstraint.Enabled = _ButtonAddKey.Enabled = _ButtonRemoveKey.Enabled = false;
		}
		else
		{
			if(newColumn)
			{
				_PendingRow = _AddColumn(new OracleColumnDefinition(_GetNewColumnName(), "VARCHAR2(100)"));
				_PendingCell = _COL_NAME;
			}
			else if(newConstraint is CatalogConstraintType type)
			{
				(_PendingRow, _PendingCell) = type switch
				{
					CatalogConstraintType.UNIQUE => (_AddConstraint(new OracleUniqueConstraint([])), _CON_DEFINITION),
					CatalogConstraintType.CHECK => (_AddConstraint(new OracleCheckConstraint(string.Empty)), _CON_DEFINITION),
					CatalogConstraintType.FOREIGN_KEY => (_AddKey(new OracleForeignKey([], string.Empty)), _FK_COLUMNS),
					_ => throw new ArgumentException("A primary key is set on the Columns page.", nameof(newConstraint))
				};
			}
		}
		if((_PendingRow is null) && (column is not null)) { _PendingRow = _FindRow(_GridColumns, column); }
		if((_PendingRow is null) && (constraint is not null))
		{
			if(definition.PrimaryKey?.OriginalName == constraint) { _PendingRow = ((definition.PrimaryKey.Columns.Count > 0) ? _FindRow(_GridColumns, definition.PrimaryKey.Columns[0]) : null); }
			else { _PendingRow = (_FindRow(_GridConstraints, constraint) ?? _FindRow(_GridKeys, constraint)); }
		}

		_Watch(_TextName, _TextTablespace, _TextKeyName, _TextComment);
		foreach(DataGridView i in new[] { _GridColumns, _GridConstraints, _GridKeys })
		{
			i.CellValueChanged += (s, e) => _OnInputChanged();
			i.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
			i.VisibleChanged += _Grid_VisibleChanged;
			i.DataError += (s, e) => { e.ThrowException = false; };
		}
		_GridColumns.CellBeginEdit += _GridColumns_CellBeginEdit;
		_GridColumns.CellEndEdit += _GridColumns_CellEndEdit;

		_ButtonAdd.Click += (s, e) => _Added(_GridColumns, _AddColumn(new OracleColumnDefinition(_GetNewColumnName(), "VARCHAR2(100)")), _COL_NAME);
		_ButtonRemove.Click += (s, e) => _Remove(_GridColumns);
		_ButtonUp.Click += (s, e) => { if(_OracleEditors._Move(_GridColumns, -1)) { _OnInputChanged(); } };
		_ButtonDown.Click += (s, e) => { if(_OracleEditors._Move(_GridColumns, 1)) { _OnInputChanged(); } };
		_ButtonAddUnique.Click += (s, e) => _Added(_GridConstraints, _AddConstraint(new OracleUniqueConstraint([])), _CON_DEFINITION);
		_ButtonAddCheck.Click += (s, e) => _Added(_GridConstraints, _AddConstraint(new OracleCheckConstraint(string.Empty)), _CON_DEFINITION);
		_ButtonRemoveConstraint.Click += (s, e) => _Remove(_GridConstraints);
		_ButtonAddKey.Click += (s, e) => _Added(_GridKeys, _AddKey(new OracleForeignKey([], string.Empty)), _FK_COLUMNS);
		_ButtonRemoveKey.Click += (s, e) => _Remove(_GridKeys);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new table.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, CatalogKind.Table, context.CancellationToken);

		using _TableEditor editor = new(schema.Catalog, schema.Name, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null, context: context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="context">Context of the command.</param>
	/// <param name="column">Column that is selected, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added.</param>
	/// <param name="constraint">Name of the constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of the constraint that is added, NULL for none.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the table no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleTableItem table, CatalogCommandContext context, string? column = null, bool newColumn = false,
																string? constraint = null, CatalogConstraintType? newConstraint = null)
	{
		OracleTableDefinition original = (await OracleTableDefinition.LoadAsync(table.Catalog, table.Schema.Name, table.Name, context.CancellationToken) ??
										  throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", table.QualifiedName))));

		using _TableEditor editor = new(table.Catalog, table.Schema.Name, (table.Parent as CatalogFolder), [], original, column, newColumn, constraint, newConstraint, context);
		return CatalogObjectDialog.Show(editor, context, editor._GetPage(column, newColumn, constraint, newConstraint));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the field of the primary key name, for tests.</summary>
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
	internal DataGridView _ColumnGrid
	{
		get { return _GridColumns; }
	}


	/// <summary>Gets the grid of the constraints, for tests.</summary>
	internal DataGridView _ConstraintGrid
	{
		get { return _GridConstraints; }
	}


	/// <summary>Gets the grid of the foreign keys, for tests.</summary>
	internal DataGridView _KeyGrid
	{
		get { return _GridKeys; }
	}


	/// <summary>Gets the row that is selected when its grid is shown first, for tests.</summary>
	internal DataGridViewRow? _SelectedRow
	{
		get { return _PendingRow; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a row for a column.</summary>
	/// <param name="column">Column.</param>
	/// <param name="key">Determines if the column belongs to the primary key.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddColumn(OracleColumnDefinition column, bool key = false)
	{
		int n = _GridColumns.Rows.Add(_OracleEditors._GetTypedName(column.Name), column.Type, key, column.NotNull, (column.Default ?? string.Empty), (column.Identity ?? string.Empty),
									  (column.Expression ?? string.Empty), (column.Comment ?? string.Empty));
		_GridColumns.Rows[n].Tag = column;
		return _GridColumns.Rows[n];
	}


	/// <summary>Adds a row for a UNIQUE or CHECK constraint.</summary>
	/// <param name="constraint">Constraint.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddConstraint(OracleTableConstraint constraint)
	{
		string type = ((constraint is OracleCheckConstraint) ? "CHECK" : "UNIQUE");
		string definition = constraint switch
		{
			OracleCheckConstraint c => c.Expression,
			OracleUniqueConstraint u => _OracleEditors._JoinNames(u.Columns),
			_ => string.Empty
		};
		int n = _GridConstraints.Rows.Add(type, ((constraint.Name is null) ? string.Empty : _OracleEditors._GetTypedName(constraint.Name)), definition, constraint.Enabled);
		_GridConstraints.Rows[n].Tag = constraint;
		return _GridConstraints.Rows[n];
	}


	/// <summary>Adds a row for a foreign key.</summary>
	/// <param name="key">Foreign key.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddKey(OracleForeignKey key)
	{
		int n = _GridKeys.Rows.Add(((key.Name is null) ? string.Empty : _OracleEditors._GetTypedName(key.Name)), _OracleEditors._JoinNames(key.Columns), key.Table,
								   _OracleEditors._JoinNames(key.ReferencedColumns), (key.OnDelete ?? string.Empty), key.Enabled);
		_GridKeys.Rows[n].Tag = key;
		return _GridKeys.Rows[n];
	}


	/// <summary>Gets the page that is shown first.</summary>
	/// <param name="column">Column that is selected, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added.</param>
	/// <param name="constraint">Name of the constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of the constraint that is added, NULL for none.</param>
	/// <returns>Returns the index of the page.</returns>
	internal int _GetPage(string? column, bool newColumn, string? constraint, CatalogConstraintType? newConstraint)
	{
		if(newConstraint is not null) { return ((newConstraint == CatalogConstraintType.FOREIGN_KEY) ? _PAGE_KEYS : _PAGE_CONSTRAINTS); }
		if((column is not null) || newColumn) { return _PAGE_COLUMNS; }
		if(constraint is null) { return _PAGE_GENERAL; }

		return (_PendingRow?.DataGridView == _GridKeys) ? _PAGE_KEYS : ((_PendingRow?.DataGridView == _GridColumns) ? _PAGE_COLUMNS : _PAGE_CONSTRAINTS);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the template of a new table: a primary key column ID.</summary>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the definition.</returns>
	private static OracleTableDefinition _CreateTemplate(string owner, string name)
	{
		OracleTableDefinition rval = new(owner, name);
		rval.Columns.Add(new OracleColumnDefinition("ID", "NUMBER(10)") { NotNull = true });
		rval.PrimaryKey = new OraclePrimaryKey(["ID"]);
		return rval;
	}


	/// <summary>Creates a combo box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="items">Entries.</param>
	/// <returns>Returns the column.</returns>
	private static DataGridViewComboBoxColumn _ComboColumn(string header, float weight, params string[] items)
	{
		DataGridViewComboBoxColumn rval = new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable, FlatStyle = FlatStyle.Flat,
												  DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox };
		rval.Items.AddRange(items);
		return rval;
	}


	/// <summary>Finds the row of a column or constraint by its name.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <returns>Returns the row, NULL if there is none.</returns>
	private static DataGridViewRow? _FindRow(DataGridView grid, string name)
	{
		return grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => m.Tag switch
		{
			OracleColumnDefinition c => (c.Name == name),
			OracleTableConstraint c => (c.OriginalName == name),
			_ => false
		});
	}


	/// <summary>Replaces a name in a list of names.</summary>
	/// <param name="row">Row.</param>
	/// <param name="cell">Cell of the list.</param>
	/// <param name="from">Old name as the data dictionary stores it.</param>
	/// <param name="to">New name as the data dictionary stores it.</param>
	private static void _Replace(DataGridViewRow row, int cell, string from, string to)
	{
		List<string> names = _OracleEditors._SplitNames(_OracleEditors._GetText(row, cell));
		if(!names.Contains(from)) { return; }

		row.Cells[cell].Value = _OracleEditors._JoinNames(names.Select(m => ((m == from) ? to : m)));
	}


	/// <summary>Gets the text of a cell, NULL if it is empty.</summary>
	/// <param name="row">Row.</param>
	/// <param name="cell">Cell.</param>
	/// <returns>Returns the text.</returns>
	private static string? _GetOptional(DataGridViewRow row, int cell)
	{
		return _OracleEditors._NullIfEmpty(_OracleEditors._GetText(row, cell));
	}


	/// <summary>Gets a constraint name of a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="cell">Cell.</param>
	/// <returns>Returns the name as the data dictionary stores it, NULL if the cell is empty.</returns>
	private static string? _GetConstraintName(DataGridViewRow row, int cell)
	{
		return ((_GetOptional(row, cell) is string text) ? _OracleEditors._GetStoredName(text) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the part of a query before an expression on the columns of the editor, for auto completion.</summary>
	/// <returns>Returns a query on a common table expression with the name of the table and the columns of the grid, so new and
	///          renamed columns are suggested as well.</returns>
	private string _GetColumnsPrefix()
	{
		return SqlCompletionPrefix.Columns(OracleLanguage.Instance, _OracleEditors._GetStoredName(_TextName.Text.Trim()),
										   _GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _OracleEditors._GetText(m, _COL_NAME)).Where(m => m.Length > 0).Select(_OracleEditors._GetStoredName), "DUAL");
	}


	/// <summary>Gets a name for a new column.</summary>
	/// <returns>Returns a name that no column has.</returns>
	private string _GetNewColumnName()
	{
		return _OracleEditors._GetNewName("COLUMN1", _GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _OracleEditors._GetStoredName(_OracleEditors._GetText(m, _COL_NAME))));
	}


	/// <summary>Selects and edits a row that has been added.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="row">Row.</param>
	/// <param name="cell">Cell that is edited.</param>
	private void _Added(DataGridView grid, DataGridViewRow row, int cell)
	{
		_OracleEditors._Edit(grid, row, cell);
		_OnInputChanged();
	}


	/// <summary>Removes the selected row of a grid.</summary>
	/// <param name="grid">Grid.</param>
	private void _Remove(DataGridView grid)
	{
		if(grid.SelectedRows.Count == 0) { return; }

		grid.Rows.Remove(grid.SelectedRows[0]);
		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleTableDefinition definition)
	{
		_Rebase = false;
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_TextSchema.Text = definition.Owner;
		_TextTablespace.Text = ((definition.Tablespace is null) ? string.Empty : _OracleEditors._GetTypedName(definition.Tablespace));
		_TextKeyName.Text = ((definition.PrimaryKey?.Name is string key) ? _OracleEditors._GetTypedName(key) : string.Empty);
		_TextComment.Text = (definition.Comment ?? string.Empty);

		_GridColumns.Rows.Clear();
		foreach(OracleColumnDefinition i in definition.Columns) { _AddColumn(i, (definition.PrimaryKey?.Columns.Contains(i.Name) == true)); }
		_GridConstraints.Rows.Clear();
		foreach(OracleUniqueConstraint i in definition.Uniques) { _AddConstraint(i); }
		foreach(OracleCheckConstraint i in definition.Checks) { _AddConstraint(i); }
		_GridKeys.Rows.Clear();
		foreach(OracleForeignKey i in definition.ForeignKeys) { _AddKey(i); }

		// an object that has just been created is locked like an existing one
		if(_Original is not null) { _TextTablespace.ReadOnly = true; }
	}


	/// <inheritdoc/>
	protected override OracleTableDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleTableDefinition rval = new(_Owner, _OracleEditors._GetStoredName(_TextName.Text))
		{
			Tablespace = ((_Original is null) ? _OracleEditors._NullIfEmpty(_OracleEditors._GetStoredName(_TextTablespace.Text)) : _Original.Tablespace),
			Comment = _OracleEditors._NullIfEmpty(_TextComment.Text)
		};

		List<string> key = [];
		Dictionary<string, string> renamed = new(StringComparer.Ordinal);
		foreach(DataGridViewRow i in _GridColumns.Rows)
		{
			OracleColumnDefinition column = ((OracleColumnDefinition) i.Tag!).Clone();
			string old = column.Name;
			column.Name = _OracleEditors._GetStoredName(_OracleEditors._GetText(i, _COL_NAME));
			column.Type = _OracleEditors._GetText(i, _COL_TYPE);
			column.NotNull = (i.Cells[_COL_NOTNULL].Value is true);
			column.Default = _GetOptional(i, _COL_DEFAULT);
			column.Identity = _GetOptional(i, _COL_IDENTITY);
			column.Expression = _GetOptional(i, _COL_EXPRESSION);
			column.Comment = _GetOptional(i, _COL_COMMENT);
			rval.Columns.Add(column);

			if(column.IsExisting) { renamed[old] = column.Name; }
			if(i.Cells[_COL_KEY].Value is true) { key.Add(column.Name); }
		}

		if(key.Count > 0)
		{
			OraclePrimaryKey pk = ((_Original?.PrimaryKey?.Clone() as OraclePrimaryKey) ?? new OraclePrimaryKey([]));
			List<string> order = pk.Columns.Select(m => renamed.TryGetValue(m, out string? n) ? n : m).Where(key.Contains).ToList();
			pk.Columns = [.. order, .. key.Where(m => !order.Contains(m))];
			pk.Name = _OracleEditors._NullIfEmpty(_OracleEditors._GetStoredName(_TextKeyName.Text));
			rval.PrimaryKey = pk;
		}

		foreach(DataGridViewRow i in _GridConstraints.Rows)
		{
			OracleTableConstraint constraint = ((OracleTableConstraint) i.Tag!).Clone();
			constraint.Name = _GetConstraintName(i, _CON_NAME);
			constraint.Enabled = (i.Cells[_CON_ENABLED].Value is true);
			switch(constraint)
			{
				case OracleUniqueConstraint u:
					u.Columns = _OracleEditors._SplitNames(_OracleEditors._GetText(i, _CON_DEFINITION));
					rval.Uniques.Add(u);
					break;
				case OracleCheckConstraint c:
					c.Expression = _OracleEditors._GetText(i, _CON_DEFINITION);
					rval.Checks.Add(c);
					break;
			}
		}

		foreach(DataGridViewRow i in _GridKeys.Rows)
		{
			OracleForeignKey fk = (OracleForeignKey) ((OracleForeignKey) i.Tag!).Clone();
			fk.Name = _GetConstraintName(i, _FK_NAME);
			fk.Columns = _OracleEditors._SplitNames(_OracleEditors._GetText(i, _FK_COLUMNS));
			fk.Table = _OracleEditors._GetText(i, _FK_TABLE);
			fk.ReferencedColumns = _OracleEditors._SplitNames(_OracleEditors._GetText(i, _FK_REFERENCED));
			fk.OnDelete = _GetOptional(i, _FK_DELETE);
			fk.Enabled = (i.Cells[_FK_ENABLED].Value is true);
			rval.ForeignKeys.Add(fk);
		}

		if(_Rebase && (_Original is not null)) { rval.Rebase(_Original); }
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleTableDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleTableDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleTableDefinition?> _LoadAsync(OracleTableDefinition definition, CancellationToken cancellationToken)
	{
		return OracleTableDefinition.LoadAsync(_Catalog, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleTableDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	/// <remarks>The rows still refer to the definition before the change; <see cref="OracleTableDefinition.Rebase"/> makes them
	///          refer to the definition read again.</remarks>
	protected override void _OnReloaded()
	{
		_Rebase = true;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleTableDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the CurrentCellDirtyStateChanged event of the grids: check boxes and combo boxes are committed at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if((sender is DataGridView grid) && grid.IsCurrentCellDirty && (grid.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell))
		{
			grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
		}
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
		grid.BeginInvoke(() => _OracleEditors._Edit(grid, row, cell));
	}


	/// <summary>Handles the CellBeginEdit event of the column grid: remembers the name of a column that is renamed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridColumns_CellBeginEdit(object? sender, DataGridViewCellCancelEventArgs e)
	{
		_EditedName = ((e.ColumnIndex == _COL_NAME) && (e.RowIndex >= 0)) ? _OracleEditors._GetStoredName(_OracleEditors._GetText(_GridColumns.Rows[e.RowIndex], _COL_NAME)) : null;
	}


	/// <summary>Handles the CellEndEdit event of the column grid: a renamed column is renamed in the constraints and the foreign
	///          keys.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridColumns_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
	{
		string? old = _EditedName;
		_EditedName = null;
		if((old is null) || (e.ColumnIndex != _COL_NAME) || (e.RowIndex < 0) || (old.Length == 0)) { return; }

		string name = _OracleEditors._GetStoredName(_OracleEditors._GetText(_GridColumns.Rows[e.RowIndex], _COL_NAME));
		if((name == old) || (name.Length == 0)) { return; }

		foreach(DataGridViewRow i in _GridConstraints.Rows) { if(i.Tag is OracleUniqueConstraint) { _Replace(i, _CON_DEFINITION, old, name); } }
		foreach(DataGridViewRow i in _GridKeys.Rows) { _Replace(i, _FK_COLUMNS, old, name); }
	}
}
