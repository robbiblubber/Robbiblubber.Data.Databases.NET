namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL tables (New › Table…, New › Partition…, Properties… of a table, a
///          column or a constraint, New › Column…, Unique Constraint…, Check Constraint… and Foreign Key…).</summary>
/// <remarks><para>Pages: "General" (name, schema, partitioned table and bound of a partition, partitioning of a new table, name of
///          the primary key, comment), "Columns" (name, type, primary key, NOT NULL,
///          default, identity, generated expression, collation, comment), "Constraints" (UNIQUE and CHECK) and "Foreign Keys".</para>
///          <para>The pages edit a <see cref="PostgreSqlTableDefinition"/>; <see cref="PostgreSqlTableDefinition.GetStatements"/> makes
///          the changes of an existing table with ALTER TABLE, so the rows stay. Renaming a column renames it in the constraints as
///          well. The columns of a partition belong to its partitioned table: only their defaults, NOT NULL and comments can be
///          changed. Tables with inherited columns and foreign tables are shown read-only.</para></remarks>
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

	/// <summary>Index of the collation column of the columns grid.</summary>
	private const int _COL_COLLATION = 7;

	/// <summary>Index of the comment column of the columns grid.</summary>
	private const int _COL_COMMENT = 8;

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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Types offered for columns; any other type can be entered.</summary>
	private static readonly string[] _Types = ["integer", "bigint", "smallint", "numeric(10,2)", "real", "double precision", "boolean", "text", "varchar(50)", "char(10)",
											   "date", "time", "timestamp", "timestamptz", "interval", "uuid", "json", "jsonb", "bytea", "inet", "integer[]", "text[]"];

	/// <summary>Collations offered for columns; any other collation can be entered.</summary>
	private static readonly string[] _Collations = ["\"C\"", "\"POSIX\"", "\"default\"", "\"und-x-icu\""];

	/// <summary>Entries of the identity column; the empty entry is none.</summary>
	private static readonly string[] _Identities = [string.Empty, _ALWAYS, _BY_DEFAULT];

	/// <summary>Actions of foreign keys; the empty entry is NO ACTION.</summary>
	private static readonly string[] _Actions = [string.Empty, "RESTRICT", "CASCADE", "SET NULL", "SET DEFAULT"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Folder that holds the table, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Names of the tables of the schema.</summary>
	private readonly string[] _TableNames;

	/// <summary>Qualified names of the tables of the schema, for the foreign keys.</summary>
	private readonly string[] _QualifiedNames;

	/// <summary>Definition of the table in the database, NULL for a new table.</summary>
	private PostgreSqlTableDefinition? _Original;

	/// <summary>Definition that the pages edit.</summary>
	private PostgreSqlTableDefinition _Target;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlTableDefinition? _Loaded = null;

	/// <summary>Page "Privileges", NULL for none.</summary>
	private _PrivilegesPage? _Privileges = null;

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

	/// <summary>Partitioned table of a partition.</summary>
	private readonly TextBox _TextPartitionOf = new() { ReadOnly = true };

	/// <summary>Bound of a partition.</summary>
	private readonly TextBox _TextBound = new();

	/// <summary>Note about the bound of a partition.</summary>
	private readonly Label _LabelBound = new() { AutoSize = true };

	/// <summary>Partitioning strategy.</summary>
	private readonly ComboBox _ComboStrategy = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Partition key.</summary>
	private readonly SqlTextField _TextPartitionKey = new();

	/// <summary>Name of the primary key.</summary>
	private readonly TextBox _TextKeyName = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 72, AcceptsReturn = true };

	/// <summary>"Row level security" check box.</summary>
	private readonly CheckBox _CheckRowSecurity = new() { AutoSize = true };

	/// <summary>"Also for the owner" check box of row level security.</summary>
	private readonly CheckBox _CheckForceRowSecurity = new() { AutoSize = true };

	/// <summary>Note on the "General" page why the table is read-only.</summary>
	private readonly Label _LabelReadOnly = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Note on the "Columns" page.</summary>
	private readonly Label _LabelColumns = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Note on the "Constraints" page about the constraints that are kept as they are.</summary>
	private readonly Label _LabelOthers = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Context of the command, NULL for none; it configures the auto completion.</summary>
	private readonly CatalogCommandContext? _Context;

	/// <summary>Columns.</summary>
	private readonly DataGridView _GridColumns = _PostgreSqlEditors._CreateGrid();

	/// <summary>UNIQUE and CHECK constraints.</summary>
	private readonly DataGridView _GridConstraints = _PostgreSqlEditors._CreateGrid();

	/// <summary>Foreign keys.</summary>
	private readonly DataGridView _GridKeys = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove" button of the columns.</summary>
	private readonly Button _ButtonRemove = _PostgreSqlEditors._CreateButton();

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = _PostgreSqlEditors._CreateButton();

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = _PostgreSqlEditors._CreateButton();

	/// <summary>"Add UNIQUE" button.</summary>
	private readonly Button _ButtonAddUnique = _PostgreSqlEditors._CreateButton();

	/// <summary>"Add CHECK" button.</summary>
	private readonly Button _ButtonAddCheck = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove" button of the constraints.</summary>
	private readonly Button _ButtonRemoveConstraint = _PostgreSqlEditors._CreateButton();

	/// <summary>"Add Foreign Key" button.</summary>
	private readonly Button _ButtonAddKey = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove" button of the foreign keys.</summary>
	private readonly Button _ButtonRemoveKey = _PostgreSqlEditors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema of the table, unquoted.</param>
	/// <param name="folder">Folder that holds the table, NULL if unknown.</param>
	/// <param name="tableNames">Names of the tables of the schema; a new table gets another name.</param>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added and edited.</param>
	/// <param name="constraint">Name of the UNIQUE or CHECK constraint or foreign key that is selected on its page; NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added and edited on its page: UNIQUE, CHECK or FOREIGN_KEY; NULL for
	///                             none.</param>
	/// <param name="partition">Definition of a new partition (<see cref="PostgreSqlTableDefinition.CreatePartition"/>), NULL for
	///                         none; <paramref name="original"/> is NULL then.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion of the fields and cells.</param>
	internal _TableEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> tableNames, PostgreSqlTableDefinition? original,
						  string? column = null, bool newColumn = false, string? constraint = null, CatalogConstraintType? newConstraint = null,
						  PostgreSqlTableDefinition? partition = null, CatalogCommandContext? context = null)
	{
		_Catalog = catalog;
		_Context = context;
		_PostgreSqlEditors._Configure(_TextPartitionKey, context, _GetColumnsPrefix);
		_Folder = folder;
		_TableNames = tableNames.ToArray();
		_QualifiedNames = _TableNames.Select(m => PostgreSqlLanguage.Instance.QuoteIdentifier(schema) + "." + PostgreSqlLanguage.Instance.QuoteIdentifier(m)).ToArray();
		_Original = original;
		_Target = (original?.Clone() ?? partition ?? _CreateTable(schema));

		Title = ((original is not null) ? "postgresql:table.title.properties".LookUp("Table Properties: $name", ("name", original.Name))
				 : (partition is not null) ? "postgresql:table.title.newpartition".LookUp("New Partition of $name", ("name", partition.PartitionOf ?? string.Empty))
				 : "postgresql:table.title.new".LookUp("New Table"));

		_ComboStrategy.Items.AddRange([ "postgresql:table.strategy.none".LookUp("Not partitioned"), PostgreSqlTableDefinition.RANGE, PostgreSqlTableDefinition.LIST,
										PostgreSqlTableDefinition.HASH ]);
		_LabelBound.Text = "postgresql:table.boundhint".LookUp("RANGE: FROM (…) TO (…), LIST: IN (…), HASH: WITH (MODULUS …, REMAINDER …), or DEFAULT.");

		_PageGeneral = new("postgresql:table.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:table.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:table.schema".LookUp("Schema:"), _TextSchema);
		_PageGeneral.AddField("postgresql:table.partitionof".LookUp("Partition of:"), _TextPartitionOf);
		_PageGeneral.AddField("postgresql:table.bound".LookUp("Partition &bound:"), _TextBound);
		_PageGeneral.AddField(string.Empty, _LabelBound);
		_PageGeneral.AddField("postgresql:table.strategy".LookUp("Partitioned b&y:"), _ComboStrategy);
		_PageGeneral.AddField("postgresql:table.partitionkey".LookUp("Partition &key:"), _TextPartitionKey);
		_PageGeneral.AddField("postgresql:table.keyname".LookUp("&Primary key name:"), _TextKeyName);
		_PageGeneral.AddField("postgresql:table.comment".LookUp("&Comment:"), _TextComment);
		_CheckRowSecurity.Text = "postgresql:table.rowsecurity".LookUp("Row level &security: the policies decide which rows other roles see and change");
		_CheckForceRowSecurity.Text = "postgresql:table.forcerowsecurity".LookUp("Also for the &owner of the table (FORCE)");
		_PageGeneral.AddField(string.Empty, _CheckRowSecurity);
		_PageGeneral.AddField(string.Empty, _CheckForceRowSecurity);
		_PageGeneral.AddFooter(_LabelReadOnly);

		_PageColumns = new("postgresql:table.page.columns".LookUp("Columns"));
		_BuildColumnsGrid();
		_ButtonAdd.Text = "postgresql:table.addcolumn".LookUp("Add &Column");
		_ButtonRemove.Text = "postgresql:table.remove".LookUp("&Remove");
		_ButtonUp.Text = "postgresql:table.up".LookUp("&Up");
		_ButtonDown.Text = "postgresql:table.down".LookUp("&Down");
		_ButtonUp.Visible = _ButtonDown.Visible = (original is null);
		_PageColumns.AddFill(_PostgreSqlEditors._CreateGridPanel(_GridColumns, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));
		_PageColumns.AddRow(_LabelColumns);

		_PageConstraints = new("postgresql:table.page.constraints".LookUp("Constraints"));
		_BuildConstraintsGrid();
		_ButtonAddUnique.Text = "postgresql:table.addunique".LookUp("Add &UNIQUE");
		_ButtonAddCheck.Text = "postgresql:table.addcheck".LookUp("Add C&HECK");
		_ButtonRemoveConstraint.Text = "postgresql:table.remove".LookUp("&Remove");
		_PageConstraints.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
											Text = "postgresql:table.constrainthint".LookUp("UNIQUE: the columns, separated by commas. CHECK: the condition. The primary key is set on the Columns page.") });
		_PageConstraints.AddFill(_PostgreSqlEditors._CreateGridPanel(_GridConstraints, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint));
		_PageConstraints.AddRow(_LabelOthers);

		_PageKeys = new("postgresql:table.page.foreignkeys".LookUp("Foreign Keys"));
		_BuildKeysGrid();
		_ButtonAddKey.Text = "postgresql:table.addforeignkey".LookUp("Add &Foreign Key");
		_ButtonRemoveKey.Text = "postgresql:table.remove".LookUp("&Remove");
		_PageKeys.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									 Text = "postgresql:table.foreignkeyhint".LookUp("Columns are separated by commas. Leave the referenced columns empty to reference the primary key.") });
		_PageKeys.AddFill(_PostgreSqlEditors._CreateGridPanel(_GridKeys, _ButtonAddKey, _ButtonRemoveKey));

		Pages = [_PageGeneral, _PageColumns, _PageConstraints, _PageKeys];

		_Fill();
		_SetReadOnly();
		if(IsReadOnly)
		{
			if(column is not null) { _PendingRow = _FindColumnRow(column); }
		}
		else if(newColumn)
		{
			_PendingRow = _AddColumn(new PostgreSqlColumnDefinition(_GetNewColumnName(), "text"));
			_PendingCell = _COL_NAME;
		}
		else if(newConstraint is CatalogConstraintType type)
		{
			(_PendingRow, _PendingCell) = type switch
			{
				CatalogConstraintType.UNIQUE => (_AddConstraint(new PostgreSqlUniqueConstraint([]), true), _CON_DEFINITION),
				CatalogConstraintType.CHECK => (_AddConstraint(new PostgreSqlCheckConstraint(string.Empty), true), _CON_DEFINITION),
				CatalogConstraintType.FOREIGN_KEY => (_AddKey(new PostgreSqlForeignKey([], string.Empty), true), _FK_COLUMNS),
				_ => throw new ArgumentException("A primary key is set on the Columns page.", nameof(newConstraint))
			};
		}
		else if(column is not null) { _PendingRow = _FindColumnRow(column); }
		if((constraint is not null) && (_PendingRow is null)) { _PendingRow = _FindConstraintRow(constraint); }

		_TextName.TextChanged += _TextGeneral_TextChanged;
		_TextBound.TextChanged += _TextGeneral_TextChanged;
		_TextPartitionKey.TextChanged += _TextGeneral_TextChanged;
		_ComboStrategy.SelectedIndexChanged += _ComboStrategy_SelectedIndexChanged;
		_TextKeyName.TextChanged += _TextGeneral_TextChanged;
		_TextComment.TextChanged += _TextGeneral_TextChanged;
		_CheckRowSecurity.CheckedChanged += _CheckRowSecurity_CheckedChanged;
		_CheckForceRowSecurity.CheckedChanged += _CheckRowSecurity_CheckedChanged;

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
		_ButtonAddUnique.Click += (s, e) => _PostgreSqlEditors._Edit(_GridConstraints, _AddConstraint(new PostgreSqlUniqueConstraint([]), true), _CON_DEFINITION);
		_ButtonAddCheck.Click += (s, e) => _PostgreSqlEditors._Edit(_GridConstraints, _AddConstraint(new PostgreSqlCheckConstraint(string.Empty), true), _CON_DEFINITION);
		_ButtonRemoveConstraint.Click += (s, e) => _RemoveRow(_GridConstraints, _GridConstraints.CurrentRow);
		_ButtonAddKey.Click += (s, e) => _PostgreSqlEditors._Edit(_GridKeys, _AddKey(new PostgreSqlForeignKey([], string.Empty), true), _FK_COLUMNS);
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
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlTableItem table, CatalogCommandContext context, string? column = null, bool newColumn = false,
																string? constraint = null, CatalogConstraintType? newConstraint = null)
	{
		PostgreSqlTableDefinition original = (await table.GetTableDefinitionAsync(context.CancellationToken)
											  ?? throw new InvalidOperationException("postgresql:table.missing".LookUp("The table $name no longer exists.", ("name", table.QualifiedName))));
		CatalogFolder? folder = (table.Parent as CatalogFolder);
		IReadOnlyList<ICatalogItem> tables = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _TableEditor editor = new(table.Catalog, table.Schema, folder, tables.Select(m => m.Name), original, column, newColumn, constraint, newConstraint, context: context);
		editor._SetPrivileges(await _PrivilegesPage._CreateAsync(table.Catalog, "TABLE", table, context.CancellationToken));
		return CatalogObjectDialog.Show(editor, context, _GetPage(column, newColumn, constraint, newConstraint, editor));
	}


	/// <summary>Shows the editor for a new partition of a partitioned table.</summary>
	/// <param name="table">Partitioned table.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the table no longer exists or is not partitioned.</exception>
	internal static async Task<CatalogCommandResult> _CreatePartitionAsync(PostgreSqlTableItem table, CatalogCommandContext context)
	{
		PostgreSqlTableDefinition parent = (await table.GetTableDefinitionAsync(context.CancellationToken)
											?? throw new InvalidOperationException("postgresql:table.missing".LookUp("The table $name no longer exists.", ("name", table.QualifiedName))));
		if(parent.PartitionStrategy is null) { throw new InvalidOperationException("postgresql:table.notpartitioned".LookUp("The table $name is not partitioned.", ("name", table.QualifiedName))); }

		CatalogFolder? folder = await _PostgreSqlEditors._GetFolderAsync(table, CatalogKind.Table, context.CancellationToken);
		List<string> names = [.. await _PostgreSqlEditors._GetNamesAsync(folder, context.CancellationToken),
							  .. await _PostgreSqlEditors._GetNamesAsync((table.Parent as CatalogFolder)?.Parent is PostgreSqlSchemaItem s
																		  ? await _PostgreSqlEditors._GetFolderAsync(s, CatalogKind.Table, context.CancellationToken) : null, context.CancellationToken)];

		PostgreSqlTableDefinition partition = PostgreSqlTableDefinition.CreatePartition(parent, _PostgreSqlEditors._GetNewName(table.Name + "_p1", names));
		using _TableEditor editor = new(table.Catalog, table.Schema, folder, names, null, partition: partition, context: context);
		editor._SetPrivileges(await _PrivilegesPage._CreateAsync(table.Catalog, "TABLE", null, context.CancellationToken));
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a new table.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">"Tables" folder of the schema, NULL if unknown.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlSchemaItem schema, CatalogFolder? folder, CatalogCommandContext context)
	{
		IReadOnlyList<ICatalogItem> tables = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _TableEditor editor = new(schema.Catalog, schema.Name, folder, tables.Select(m => m.Name), null, context: context);
		editor._SetPrivileges(await _PrivilegesPage._CreateAsync(schema.Catalog, "TABLE", null, context.CancellationToken));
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
	private static string _GetIdentityText(PostgreSqlIdentity identity)
	{
		return identity switch { PostgreSqlIdentity.ALWAYS => _ALWAYS, PostgreSqlIdentity.BY_DEFAULT => _BY_DEFAULT, _ => string.Empty };
	}


	/// <summary>Gets the identity of an entry of the identity column.</summary>
	/// <param name="text">Entry.</param>
	/// <returns>Returns the identity.</returns>
	private static PostgreSqlIdentity _GetIdentity(string text)
	{
		return text switch { _ALWAYS => PostgreSqlIdentity.ALWAYS, _BY_DEFAULT => PostgreSqlIdentity.BY_DEFAULT, _ => PostgreSqlIdentity.NONE };
	}


	/// <summary>Gets the entry of the action columns for a referential action.</summary>
	/// <param name="action">Action, NULL for none.</param>
	/// <returns>Returns the action in upper case, empty for none and <c>NO ACTION</c>.</returns>
	private static string _GetActionText(string? action)
	{
		string rval = (action?.Trim().ToUpperInvariant() ?? string.Empty);
		return ((rval == "NO ACTION") ? string.Empty : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Takes the partition key from its field.</summary>
	/// <remarks>The field is a rich edit control, which raises no <see cref="Control.TextChanged"/> as long as it has no handle
	///          (the editor has not been shown yet); so the key is also read before the input is checked.</remarks>
	private void _SyncPartitionKey()
	{
		if((!_Filling) && (_Target.PartitionStrategy is not null)) { _Target.PartitionKey = _TextPartitionKey.Text.Trim(); }
	}


	/// <summary>Creates the definition of a new table.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <returns>Returns a table with a column "id" as identity and primary key.</returns>
	private PostgreSqlTableDefinition _CreateTable(string schema)
	{
		PostgreSqlTableDefinition rval = new(schema, _PostgreSqlEditors._GetNewName("new_table", _TableNames));
		rval.Columns.Add(new PostgreSqlColumnDefinition("id", "bigint") { Identity = PostgreSqlIdentity.ALWAYS });
		rval.PrimaryKey.Add("id");

		return rval;
	}


	/// <summary>Gets the part of a query before an expression on the columns of the editor, for auto completion.</summary>
	/// <returns>Returns a query on a common table expression with the name of the table and the columns of the grid, so new and
	///          renamed columns are suggested as well.</returns>
	private string _GetColumnsPrefix()
	{
		return SqlCompletionPrefix.Columns(PostgreSqlLanguage.Instance, _TextName.Text.Trim(),
										   _GridColumns.Rows.Cast<DataGridViewRow>().Select(m => _PostgreSqlEditors._GetText(m, _COL_NAME)));
	}


	/// <summary>Creates the columns of the columns grid.</summary>
	private void _BuildColumnsGrid()
	{
		_GridColumns.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:table.column.name".LookUp("Name"), 16F));
		_GridColumns.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:table.column.type".LookUp("Type"), 15F, _Context, m => SqlCompletionPrefix.DATA_TYPE));
		_GridColumns.Columns.Add(_PostgreSqlEditors._CheckColumn("postgresql:table.column.key".LookUp("Key"), 6F));
		_GridColumns.Columns.Add(_PostgreSqlEditors._CheckColumn("postgresql:table.column.notnull".LookUp("Not Null"), 7F));
		_GridColumns.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:table.column.default".LookUp("Default"), 13F, _Context, m => SqlCompletionPrefix.EXPRESSION));
		_GridColumns.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:table.column.identity".LookUp("Identity"), 11F, _Identities));
		_GridColumns.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:table.column.generated".LookUp("Generated As"), 13F, _Context, m => _GetColumnsPrefix()));
		_GridColumns.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:table.column.collation".LookUp("Collation"), 9F));
		_GridColumns.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:table.column.comment".LookUp("Comment"), 14F));
	}


	/// <summary>Creates the columns of the constraints grid.</summary>
	private void _BuildConstraintsGrid()
	{
		DataGridViewTextBoxColumn kind = _PostgreSqlEditors._TextColumn("postgresql:table.constraint.kind".LookUp("Kind"), 12F);
		kind.ReadOnly = true;
		_GridConstraints.Columns.Add(kind);
		_GridConstraints.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:table.constraint.name".LookUp("Name"), 22F));
		_GridConstraints.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:table.constraint.definition".LookUp("Columns / Condition"), 66F, _Context, m => _GetColumnsPrefix()));
	}


	/// <summary>Creates the columns of the foreign keys grid.</summary>
	private void _BuildKeysGrid()
	{
		_GridKeys.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:table.foreignkey.name".LookUp("Name"), 15F));
		_GridKeys.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:table.foreignkey.columns".LookUp("Columns"), 18F, _Context, m => _GetColumnsPrefix()));
		_GridKeys.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:table.foreignkey.table".LookUp("References Table"), 18F, _Context, m => SqlCompletionPrefix.TABLE));
		_GridKeys.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:table.foreignkey.references".LookUp("Referenced Columns"), 18F, _Context,
															m => ((_PostgreSqlEditors._GetText(m, _FK_TABLE) is string t && (t.Length > 0)) ? SqlCompletionPrefix.Condition(t) : SqlCompletionPrefix.EXPRESSION)));
		_GridKeys.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:table.foreignkey.ondelete".LookUp("On Delete"), 15F, _Actions));
		_GridKeys.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:table.foreignkey.onupdate".LookUp("On Update"), 15F, _Actions));
	}


	/// <summary>Shows the definition that the pages edit.</summary>
	private void _Fill()
	{
		_Filling = true;
		try
		{
			_TextName.Text = _Target.Name;
			_TextSchema.Text = _Target.Schema;
			_TextPartitionOf.Text = (_Target.PartitionOf ?? string.Empty);
			_TextBound.Text = (_Target.PartitionBound ?? string.Empty);
			_ComboStrategy.SelectedIndex = Math.Max(0, _ComboStrategy.Items.IndexOf(_Target.PartitionStrategy ?? string.Empty));
			_TextPartitionKey.Text = _Target.PartitionKey;
			_TextKeyName.Text = (_Target.PrimaryKeyName ?? string.Empty);
			_TextComment.Text = (_Target.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_CheckRowSecurity.Checked = _Target.RowSecurity;
			_CheckForceRowSecurity.Checked = _Target.ForceRowSecurity;

			_GridColumns.Rows.Clear();
			foreach(PostgreSqlColumnDefinition i in _Target.Columns) { _AddColumnRow(i); }
			_FillConstraints();
			_FillKeys();

			_LabelReadOnly.Text = (_Original?.ReadOnlyReason ?? string.Empty);
			_SetPartitionFields();
			_LabelOthers.Text = ((_Target.OtherConstraints.Count == 0) ? string.Empty
								 : ("postgresql:table.others".LookUp("These constraints are kept as they are; change them with SQL:") + Environment.NewLine +
									string.Join(Environment.NewLine, _Target.OtherConstraints)));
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
			foreach(PostgreSqlUniqueConstraint i in _Target.Uniques) { _AddConstraint(i, false); }
			foreach(PostgreSqlCheckConstraint i in _Target.Checks) { _AddConstraint(i, false); }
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
			foreach(PostgreSqlForeignKey i in _Target.ForeignKeys) { _AddKey(i, false); }
		}
		finally { _Filling = filling; }
	}


	/// <summary>Shows or hides a field of the "General" page with its label.</summary>
	/// <param name="control">Field.</param>
	/// <param name="visible">Determines if the field is shown.</param>
	private void _ShowField(Control control, bool visible)
	{
		control.Visible = visible;
		if(_PageGeneral.GetControlFromPosition(0, _PageGeneral.GetRow(control)) is Control label) { label.Visible = visible; }
	}


	/// <summary>Shows the fields of partitions and partitioned tables that apply and enables them.</summary>
	/// <remarks>The partitioned table and the bound are shown for partitions; the partitioning for new tables, where it can be set,
	///          and for partitioned tables. The columns of partitions cannot be added or moved, nor can they be part of the primary
	///          key.</remarks>
	private void _SetPartitionFields()
	{
		bool partition = (_Target.PartitionOf is not null), editable = (!IsReadOnly);
		_ShowField(_TextPartitionOf, partition);
		_ShowField(_TextBound, partition);
		_ShowField(_LabelBound, partition);
		_ShowField(_ComboStrategy, ((_Original is null) || (_Target.PartitionStrategy is not null)));
		_ShowField(_TextPartitionKey, ((_Original is null) || (_Target.PartitionStrategy is not null)));

		_TextBound.ReadOnly = (!editable);
		_ComboStrategy.Enabled = ((_Original is null) && editable);
		_TextPartitionKey.ReadOnly = ((_Original is not null) || (!editable) || (_Target.PartitionStrategy is null));
		_TextKeyName.ReadOnly = (partition || (!editable));
		if(partition)
		{
			_ButtonAdd.Visible = _ButtonUp.Visible = _ButtonDown.Visible = false;
			_GridColumns.Columns[_COL_KEY].ReadOnly = true;
		}
	}


	/// <summary>Makes the controls read-only if the table cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		_TextName.ReadOnly = _TextKeyName.ReadOnly = _TextComment.ReadOnly = true;
		_CheckRowSecurity.Enabled = _CheckForceRowSecurity.Enabled = false;
		foreach(DataGridView i in new[] { _GridColumns, _GridConstraints, _GridKeys }) { i.ReadOnly = true; }
		foreach(Button i in new[] { _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown, _ButtonAddUnique, _ButtonAddCheck, _ButtonRemoveConstraint, _ButtonAddKey, _ButtonRemoveKey })
		{
			i.Visible = false;
		}
	}


	/// <summary>Adds a row for a column to the columns grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumnRow(PostgreSqlColumnDefinition column)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _GridColumns.Rows.Add(column.Name, column.Type, _Target.PrimaryKey.Contains(column.Name), column.IsNotNull, (column.Default ?? string.Empty),
										  _GetIdentityText(column.Identity), (column.Generated ?? string.Empty), (column.Collation ?? string.Empty), (column.Comment ?? string.Empty));
			_GridColumns.Rows[n].Tag = column;
			if(column.IsInherited)
			{
				foreach(int i in new[] { _COL_NAME, _COL_TYPE, _COL_KEY, _COL_IDENTITY, _COL_GENERATED, _COL_COLLATION })
				{
					_GridColumns.Rows[n].Cells[i].ReadOnly = true;
					_GridColumns.Rows[n].Cells[i].Style.ForeColor = SystemColors.GrayText;
				}
			}

			return _GridColumns.Rows[n];
		}
		finally { _Filling = filling; }
	}


	/// <summary>Adds a column to the definition and the grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumn(PostgreSqlColumnDefinition column)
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
		return _GridColumns.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => ((PostgreSqlColumnDefinition) m.Tag!).Name == name);
	}


	/// <summary>Finds the row of a UNIQUE or CHECK constraint or a foreign key.</summary>
	/// <param name="name">Name of the constraint.</param>
	/// <returns>Returns the row of the constraints grid or the foreign keys grid, NULL if there is none.</returns>
	private DataGridViewRow? _FindConstraintRow(string name)
	{
		return _GridConstraints.Rows.Cast<DataGridViewRow>().Concat(_GridKeys.Rows.Cast<DataGridViewRow>())
							   .FirstOrDefault(m => (m.Tag is PostgreSqlTableConstraint c) && (c.Name == name));
	}


	/// <summary>Adds a row for a constraint to the constraints grid.</summary>
	/// <param name="constraint">A <see cref="PostgreSqlUniqueConstraint"/> or a <see cref="PostgreSqlCheckConstraint"/>.</param>
	/// <param name="add">Determines if the constraint is added to the definition.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddConstraint(PostgreSqlTableConstraint constraint, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = constraint switch
			{
				PostgreSqlUniqueConstraint u => _GridConstraints.Rows.Add("UNIQUE", (u.Name ?? string.Empty), _PostgreSqlEditors._JoinNames(u.Columns)),
				PostgreSqlCheckConstraint c => _GridConstraints.Rows.Add("CHECK", (c.Name ?? string.Empty), c.Expression),
				_ => throw new ArgumentException("The constraint is no UNIQUE or CHECK constraint.", nameof(constraint))
			};
			_GridConstraints.Rows[n].Tag = constraint;

			if(add)
			{
				if(constraint is PostgreSqlUniqueConstraint u) { _Target.Uniques.Add(u); } else { _Target.Checks.Add((PostgreSqlCheckConstraint) constraint); }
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
	private DataGridViewRow _AddKey(PostgreSqlForeignKey key, bool add)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _GridKeys.Rows.Add((key.Name ?? string.Empty), _PostgreSqlEditors._JoinNames(key.Columns), key.Table, _PostgreSqlEditors._JoinNames(key.ReferencedColumns),
									   _PostgreSqlEditors._GetItem(_GridKeys.Columns[_FK_DELETE], _GetActionText(key.OnDelete)),
									   _PostgreSqlEditors._GetItem(_GridKeys.Columns[_FK_UPDATE], _GetActionText(key.OnUpdate)));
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
		for(int i = 2; _Target.Columns.Any(m => m.Name == rval); i++) { rval = ("column" + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Sets the columns of the definition in the order of the grid.</summary>
	private void _SyncColumns()
	{
		_Target.Columns.Clear();
		_Target.Columns.AddRange(_GridColumns.Rows.Cast<DataGridViewRow>().Select(m => (PostgreSqlColumnDefinition) m.Tag!));
	}


	/// <summary>Sets the constraints and foreign keys of the definition in the order of the grids.</summary>
	private void _SyncConstraints()
	{
		List<object> constraints = _GridConstraints.Rows.Cast<DataGridViewRow>().Select(m => m.Tag!).ToList();
		_Target.Uniques.Clear();
		_Target.Uniques.AddRange(constraints.OfType<PostgreSqlUniqueConstraint>());
		_Target.Checks.Clear();
		_Target.Checks.AddRange(constraints.OfType<PostgreSqlCheckConstraint>());
		_Target.ForeignKeys.Clear();
		_Target.ForeignKeys.AddRange(_GridKeys.Rows.Cast<DataGridViewRow>().Select(m => (PostgreSqlForeignKey) m.Tag!));
	}


	/// <summary>Removes a column.</summary>
	/// <param name="row">Row of the column.</param>
	private void _RemoveColumn(DataGridViewRow? row)
	{
		if(row is null) { return; }

		PostgreSqlColumnDefinition column = (PostgreSqlColumnDefinition) row.Tag!;
		_GridColumns.EndEdit();
		_GridColumns.Rows.Remove(row);
		_Target.PrimaryKey.Remove(column.Name);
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
		_PostgreSqlEditors._Edit(_GridColumns, row, -1);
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
	private void _SetKey(PostgreSqlColumnDefinition column, bool key)
	{
		_Target.PrimaryKey.Remove(column.Name);
		if(key) { _Target.PrimaryKey.Add(column.Name); }
	}


	/// <summary>Enables or disables the buttons.</summary>
	private void _UpdateButtons()
	{
		int n = (_GridColumns.CurrentRow?.Index ?? -1);
		_ButtonRemove.Enabled = ((n >= 0) && (_GridColumns.CurrentRow?.Tag is PostgreSqlColumnDefinition { IsInherited: false }));
		_ButtonUp.Enabled = (n > 0);
		_ButtonDown.Enabled = ((n >= 0) && (n < (_GridColumns.Rows.Count - 1)));
		_ButtonRemoveConstraint.Enabled = (_GridConstraints.CurrentRow is not null);
		_ButtonRemoveKey.Enabled = (_GridKeys.CurrentRow is not null);
	}


	/// <summary>Updates the notes and raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		_LabelColumns.Text = IsReadOnly ? string.Empty
							 : (_Target.PartitionOf is not null) ? "postgresql:table.partitioncolumnhint".LookUp("The columns belong to $name; here you can change their defaults, NOT NULL and comments.",
																												("name", _Target.PartitionOf))
							 : (_Original is null) ? string.Empty
							 : "postgresql:table.columnhint".LookUp("New columns are added at the end; PostgreSQL cannot change the order of columns. Changing a type converts the values with USING.");
		_UpdateButtons();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the object in GRANT and REVOKE, as it is after the changes.</summary>
	internal string _SqlName
	{
		get { return (PostgreSqlLanguage.Instance.QuoteIdentifier(_Target.Schema) + "." + PostgreSqlLanguage.Instance.QuoteIdentifier(_Target.Name)); }
	}


	/// <summary>Gets the page "Privileges", NULL if there is none; for tests.</summary>
	internal _PrivilegesPage? _PrivilegesPage
	{
		get { return _Privileges; }
	}


	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the field of the partitioned table, for tests.</summary>
	internal TextBox _PartitionOfBox
	{
		get { return _TextPartitionOf; }
	}


	/// <summary>Gets the field of the bound, for tests.</summary>
	internal TextBox _BoundBox
	{
		get { return _TextBound; }
	}


	/// <summary>Gets the box of the partitioning strategy, for tests.</summary>
	internal ComboBox _StrategyBox
	{
		get { return _ComboStrategy; }
	}


	/// <summary>Gets the field of the partition key, for tests.</summary>
	internal TextBoxBase _PartitionKeyBox
	{
		get { return _TextPartitionKey; }
	}


	/// <summary>Gets the field for the name of the primary key, for tests.</summary>
	internal TextBox _KeyNameBox
	{
		get { return _TextKeyName; }
	}


	/// <summary>Gets the "Row level security" check box, for tests.</summary>
	internal CheckBox _RowSecurityBox
	{
		get { return _CheckRowSecurity; }
	}


	/// <summary>Gets the "Also for the owner" check box, for tests.</summary>
	internal CheckBox _ForceRowSecurityBox
	{
		get { return _CheckForceRowSecurity; }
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


	/// <summary>Gets if columns can be moved with "Up" and "Down", for tests: only the columns of a new table that is no
	///          partition.</summary>
	internal bool _CanMoveColumns
	{
		get { return ((_Original is null) && (!IsReadOnly) && (_Target.PartitionOf is null)); }
	}


	/// <summary>Gets if "Add Column" is shown, for tests: not for partitions.</summary>
	internal bool _CanAddColumns
	{
		get { return ((_Target.PartitionOf is null) && (!IsReadOnly)); }
	}


	/// <summary>Gets the row that is selected when its grid is shown first, for tests.</summary>
	internal DataGridViewRow? _SelectedRow
	{
		get { return _PendingRow; }
	}


	/// <summary>Gets the definition that the pages edit, for tests.</summary>
	internal PostgreSqlTableDefinition _Definition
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
		return _AddColumn(new PostgreSqlColumnDefinition(name, type));
	}


	/// <summary>Adds a constraint as "Add UNIQUE" and "Add CHECK" do, for tests.</summary>
	/// <param name="constraint">A <see cref="PostgreSqlUniqueConstraint"/> or a <see cref="PostgreSqlCheckConstraint"/>.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddConstraintForTest(PostgreSqlTableConstraint constraint)
	{
		return _AddConstraint(constraint, true);
	}


	/// <summary>Adds a foreign key as "Add Foreign Key" does, for tests.</summary>
	/// <param name="key">Foreign key.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddKeyForTest(PostgreSqlForeignKey key)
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
		get
		{
			_SyncPartitionKey();
			return (_Target.GetError(_Original) ?? _Privileges?.Error);
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		_SyncPartitionKey();
		return (IsReadOnly ? [] : [.. _Target.GetStatements(_Original), .. (_Privileges?.GetStatements(_SqlName) ?? [])]);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the table and its privileges are read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlTableDefinition.LoadAsync(_Catalog, _Target.Schema, _Target.Name, cancellationToken);
		if(_Privileges is not null) { await _Privileges.ReloadAsync(_Catalog, _SqlName, cancellationToken); }
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _Target.Clone());
		_Target = _Original.Clone();
		_Loaded = null;
		_PendingRow = null;
		_PendingCell = -1;

		_ButtonUp.Visible = _ButtonDown.Visible = false;
		_Fill();
		_Privileges?.Applied();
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

	/// <summary>Handles the SelectedIndexChanged event of the partitioning strategy.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboStrategy_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.PartitionStrategy = ((_ComboStrategy.SelectedIndex > 0) ? (string) _ComboStrategy.SelectedItem! : null);
		_TextPartitionKey.ReadOnly = (_Target.PartitionStrategy is null);
		_OnInputChanged();
	}


	/// <summary>Handles the CheckedChanged event of the row level security check boxes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _CheckRowSecurity_CheckedChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.RowSecurity = _CheckRowSecurity.Checked;
		_Target.ForceRowSecurity = _CheckForceRowSecurity.Checked;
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
			string old = _Target.QualifiedName;
			_Target.Name = _TextName.Text.Trim();
			if(_Original is null)
			{
				foreach(PostgreSqlForeignKey i in _Target.ForeignKeys.Where(m => m.Table.Trim() == old)) { i.Table = _Target.QualifiedName; }
				_FillKeys();
			}
		}
		else if(sender == _TextKeyName) { _Target.PrimaryKeyName = _PostgreSqlEditors._NullIfEmpty(_TextKeyName.Text.Trim()); }
		else if(sender == _TextBound) { _Target.PartitionBound = _TextBound.Text.Trim(); }
		else if(sender == _TextPartitionKey) { _Target.PartitionKey = _TextPartitionKey.Text.Trim(); }
		else { _Target.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n")); }
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the columns grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridColumns_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridColumns.Rows[e.RowIndex];
		PostgreSqlColumnDefinition column = (PostgreSqlColumnDefinition) row.Tag!;
		string text = _PostgreSqlEditors._GetText(row, e.ColumnIndex);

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
			case _COL_DEFAULT: column.Default = _PostgreSqlEditors._NullIfEmpty(text); break;
			case _COL_IDENTITY: column.Identity = _GetIdentity(text); break;
			case _COL_GENERATED: column.Generated = _PostgreSqlEditors._NullIfEmpty(text); break;
			case _COL_COLLATION: column.Collation = _PostgreSqlEditors._NullIfEmpty(text); break;
			case _COL_COMMENT: column.Comment = _PostgreSqlEditors._NullIfEmpty(Convert.ToString(row.Cells[_COL_COMMENT].Value, CultureInfo.InvariantCulture) ?? string.Empty); break;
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
		string? name = _PostgreSqlEditors._NullIfEmpty(_PostgreSqlEditors._GetText(row, _CON_NAME));
		string definition = _PostgreSqlEditors._GetText(row, _CON_DEFINITION);

		if(row.Tag is PostgreSqlUniqueConstraint u)
		{
			u.Name = name;
			u.Columns.Clear();
			u.Columns.AddRange(_PostgreSqlEditors._SplitNames(definition));
		}
		else if(row.Tag is PostgreSqlCheckConstraint c)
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
		PostgreSqlForeignKey key = (PostgreSqlForeignKey) row.Tag!;

		key.Name = _PostgreSqlEditors._NullIfEmpty(_PostgreSqlEditors._GetText(row, _FK_NAME));
		key.Columns.Clear();
		key.Columns.AddRange(_PostgreSqlEditors._SplitNames(_PostgreSqlEditors._GetText(row, _FK_COLUMNS)));
		key.Table = _PostgreSqlEditors._GetText(row, _FK_TABLE);
		key.ReferencedColumns.Clear();
		key.ReferencedColumns.AddRange(_PostgreSqlEditors._SplitNames(_PostgreSqlEditors._GetText(row, _FK_REFERENCES)));
		key.OnDelete = _PostgreSqlEditors._NullIfEmpty(_PostgreSqlEditors._GetText(row, _FK_DELETE));
		key.OnUpdate = _PostgreSqlEditors._NullIfEmpty(_PostgreSqlEditors._GetText(row, _FK_UPDATE));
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
						  : ((sender == _GridKeys) && (column == _FK_TABLE)) ? _QualifiedNames : null;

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
		grid.BeginInvoke(() => _PostgreSqlEditors._Edit(grid, row, cell));
	}


	/// <summary>Handles the Click event of the "Add Column" button: a column is added and its name is edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		_PostgreSqlEditors._Edit(_GridColumns, _AddColumn(new PostgreSqlColumnDefinition(_GetNewColumnName(), "text")), _COL_NAME);
	}
}
