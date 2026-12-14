namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the editor of indexes of the MySQL family (New › Index… of a table, Properties… of an
///          index).</summary>
/// <remarks><para>Pages: "General" (name, table, kind, method, invisible or ignored, comment) and "Columns" (column or expression,
///          prefix length, order).</para>
///          <para>Renaming and hiding an index change it in place; other changes drop the index and add it again in one ALTER
///          TABLE (<see cref="MySqlBaseIndexDefinition.GetStatements"/>). The primary key is shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _IndexEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the column or expression column of the grid.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Index of the length column of the grid.</summary>
	private const int _COL_LENGTH = 1;

	/// <summary>Index of the order column of the grid.</summary>
	private const int _COL_ORDER = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kinds of indexes.</summary>
	private static readonly string[] _Kinds = [MySqlBaseIndexDefinition.INDEX, MySqlBaseIndexDefinition.UNIQUE, MySqlBaseIndexDefinition.FULLTEXT, MySqlBaseIndexDefinition.SPATIAL];

	/// <summary>Methods; the empty entry is the default of the storage engine.</summary>
	private static readonly string[] _Methods = [string.Empty, "BTREE", "HASH"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Database of the table, unquoted.</summary>
	private readonly string _Database;

	/// <summary>Table, unquoted.</summary>
	private readonly string _TableName;

	/// <summary>Folder that holds the index, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Quoted, qualified name of the table.</summary>
	private readonly string _QualifiedTable;

	/// <summary>Definition of the index in the database, NULL for a new index.</summary>
	private MySqlBaseIndexDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseIndexDefinition? _Loaded = null;

	/// <summary>Determines if the server indexes expressions.</summary>
	private readonly bool _Expressions;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Columns" page.</summary>
	private readonly CatalogEditorPage _PageColumns;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Kind.</summary>
	private readonly ComboBox _ComboKind = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Method.</summary>
	private readonly ComboBox _ComboMethod = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"Invisible" or "Ignored" check box.</summary>
	private readonly CheckBox _CheckInvisible = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Note on the "General" page.</summary>
	private readonly Label _LabelNote = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Key parts.</summary>
	private readonly DataGridView _Grid = _MySqlBaseEditors._CreateGrid();

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = _MySqlBaseEditors._CreateButton();

	/// <summary>"Add Expression" button.</summary>
	private readonly Button _ButtonExpression = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = _MySqlBaseEditors._CreateButton();

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = _MySqlBaseEditors._CreateButton();

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = _MySqlBaseEditors._CreateButton();

	/// <summary>Menu of the columns of the table.</summary>
	private readonly ContextMenuStrip _MenuAdd = new();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the connection.</param>
	/// <param name="database">Database of the table, unquoted.</param>
	/// <param name="table">Table, unquoted.</param>
	/// <param name="columnNames">Columns of the table.</param>
	/// <param name="folder">Folder that holds the index, NULL if unknown.</param>
	/// <param name="usedNames">Names of the indexes of the table; a new index gets another name.</param>
	/// <param name="original">Definition of the existing index, NULL for a new index.</param>
	/// <param name="context">Context of the command, NULL for none; without it the cells have no auto completion.</param>
	internal _IndexEditor(MySqlBaseCatalog catalog, string database, string table, string[] columnNames, CatalogFolder? folder, IEnumerable<string> usedNames,
						  MySqlBaseIndexDefinition? original, CatalogCommandContext? context = null)
	{
		_Catalog = catalog;
		_Database = database;
		_TableName = table;
		_Folder = folder;
		_QualifiedTable = (catalog.Provider.Language.QuoteIdentifier(database) + "." + catalog.Provider.Language.QuoteIdentifier(table));
		_Original = original;
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);

		Title = ((original is null) ? "mysqlbase:index.title.new".LookUp("New Index on $table", ("table", table))
									: "mysqlbase:index.title.properties".LookUp("Index Properties: $name", ("name", original.Name)));

		_PageGeneral = new("mysqlbase:index.page.general".LookUp("General"));
		_PageGeneral.AddField("mysqlbase:index.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("mysqlbase:index.table".LookUp("Table:"), _TextTable);
		_ComboKind.Items.AddRange(_Kinds);
		_PageGeneral.AddField("mysqlbase:index.kind".LookUp("&Kind:"), _ComboKind);
		_ComboMethod.Items.AddRange(_Methods);
		_PageGeneral.AddField("mysqlbase:index.method".LookUp("&Method:"), _ComboMethod);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "mysqlbase:index.methodhint".LookUp("Empty for the default of the storage engine; InnoDB only has B-tree indexes.") });
		_CheckInvisible.Text = (maria ? "mysqlbase:index.ignored".LookUp("&Ignored: the optimizer does not use the index")
									  : "mysqlbase:index.invisible".LookUp("&Invisible: the optimizer does not use the index"));
		_PageGeneral.AddField(string.Empty, _CheckInvisible);
		_PageGeneral.AddField("mysqlbase:index.comment".LookUp("C&omment:"), _TextComment);
		_PageGeneral.AddFooter(_LabelNote);

		_PageColumns = new("mysqlbase:index.page.columns".LookUp("Columns"));
		_Grid.Columns.Add(_MySqlBaseEditors._SqlColumn("mysqlbase:index.column.name".LookUp("Column / Expression"), 60F, context, m => SqlCompletionPrefix.Condition(_QualifiedTable)));
		_Grid.Columns.Add(_MySqlBaseEditors._TextColumn("mysqlbase:index.column.length".LookUp("Length"), 15F));
		_Grid.Columns.Add(_MySqlBaseEditors._ComboColumn("mysqlbase:index.column.order".LookUp("Order"), 15F, ["ASC", "DESC"]));
		_ButtonAdd.Text = "mysqlbase:index.addcolumn".LookUp("Add &Column") + " ▾";
		_ButtonExpression.Text = "mysqlbase:index.addexpression".LookUp("Add E&xpression");
		_ButtonRemove.Text = "mysqlbase:index.remove".LookUp("&Remove");
		_ButtonUp.Text = "mysqlbase:index.up".LookUp("&Up");
		_ButtonDown.Text = "mysqlbase:index.down".LookUp("&Down");
		_Expressions = catalog.Features.SupportsFunctionalIndexes;
		_ButtonExpression.Visible = _Expressions;

		foreach(string i in columnNames)
		{
			ToolStripMenuItem m = new(i.Replace("&", "&&"));
			m.Click += (s, e) => _AddColumn(new MySqlBaseIndexColumn(i), true);
			_MenuAdd.Items.Add(m);
		}
		_PageColumns.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
										Text = "mysqlbase:index.lengthhint".LookUp("Length: the number of characters of a text column that are indexed (prefix); empty for the whole column.") });
		_PageColumns.AddFill(_MySqlBaseEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonExpression, _ButtonRemove, _ButtonUp, _ButtonDown));

		Pages = [_PageGeneral, _PageColumns];

		_Fill(original ?? new MySqlBaseIndexDefinition(catalog, database, table, _MySqlBaseEditors._GetNewName("ix_" + table, usedNames)));
		_SetReadOnly();

		_TextName.TextChanged += _Input_Changed;
		_ComboKind.SelectedIndexChanged += _Input_Changed;
		_ComboMethod.SelectedIndexChanged += _Input_Changed;
		_CheckInvisible.CheckedChanged += _Input_Changed;
		_TextComment.TextChanged += _Input_Changed;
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

	/// <summary>Shows the editor for a new index of a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _MySqlBaseEditors._GetFolderAsync(table, CatalogKind.Index, context.CancellationToken);
		IReadOnlyList<string> names = await _MySqlBaseEditors._GetNamesAsync(folder, context.CancellationToken);
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();

		using _IndexEditor editor = new((MySqlBaseCatalog) table.Catalog, table.Database, table.Name, columns, folder, names, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an index.</summary>
	/// <param name="index">Index.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the index has no table or no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseObjectItem index, CatalogCommandContext context)
	{
		MySqlBaseTableItem table = (_MySqlBaseEditors._GetOwner(index) ?? throw new InvalidOperationException("The index has no table."));
		MySqlBaseIndexDefinition original = (await MySqlBaseIndexDefinition.LoadAsync(index.Catalog, table.Database, table.Name, index.Name, context.CancellationToken)
											 ?? throw new InvalidOperationException("mysqlbase:index.missing".LookUp("The index $name no longer exists.", ("name", index.QualifiedName))));
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();

		using _IndexEditor editor = new((MySqlBaseCatalog) table.Catalog, table.Database, table.Name, columns, (index.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(MySqlBaseIndexDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = definition.QualifiedTable;
			_ComboKind.SelectedIndex = Math.Max(0, Array.IndexOf(_Kinds, definition.Kind));
			_ComboMethod.SelectedIndex = Math.Max(0, Array.IndexOf(_Methods, (definition.Method ?? string.Empty).ToUpperInvariant()));
			_CheckInvisible.Checked = definition.IsInvisible;
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);

			_Grid.Rows.Clear();
			foreach(MySqlBaseIndexColumn i in definition.Columns) { _AddColumn(i, false); }

			_LabelNote.Text = ((_Original?.ReadOnlyReason is string reason) ? reason
							   : (_Original is null) ? string.Empty
							   : "mysqlbase:index.rebuildhint".LookUp("Changes other than the name and the visibility drop the index and add it again."));
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a key part to the grid.</summary>
	/// <param name="column">Key part.</param>
	/// <param name="select">Determines if the row is selected and the change reported.</param>
	private void _AddColumn(MySqlBaseIndexColumn column, bool select)
	{
		int n = _Grid.Rows.Add(column.Name, ((column.Length is int length) ? length.ToString(CultureInfo.InvariantCulture) : string.Empty), (column.IsDescending ? "DESC" : "ASC"));
		DataGridViewRow row = _Grid.Rows[n];
		row.Tag = column.IsExpression;
		if(column.IsExpression)
		{
			row.Cells[_COL_LENGTH].ReadOnly = true;
			row.Cells[_COL_LENGTH].Style.ForeColor = SystemColors.GrayText;
		}
		if(!select) { return; }

		_MySqlBaseEditors._Edit(_Grid, row, -1);
		_OnInputChanged();
	}


	/// <summary>Moves the selected key part.</summary>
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

		_TextName.ReadOnly = _TextComment.ReadOnly = _Grid.ReadOnly = true;
		_MySqlBaseEditors._Lock(_ComboKind, _ComboKind.Text);
		_MySqlBaseEditors._Lock(_ComboMethod, _ComboMethod.Text);
		_CheckInvisible.Enabled = false;
	}


	/// <summary>Gets the definition that the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private MySqlBaseIndexDefinition _GetDefinition()
	{
		MySqlBaseIndexDefinition rval = new(_Catalog, _Database, _TableName, _TextName.Text.Trim())
		{
			Kind = ((_ComboKind.SelectedItem as string) ?? MySqlBaseIndexDefinition.INDEX),
			Method = _MySqlBaseEditors._NullIfEmpty((_ComboMethod.SelectedItem as string) ?? string.Empty),
			IsInvisible = _CheckInvisible.Checked,
			Comment = _MySqlBaseEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"))
		};
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			string length = _MySqlBaseEditors._GetText(i, _COL_LENGTH);
			rval.Columns.Add(new MySqlBaseIndexColumn(_MySqlBaseEditors._GetText(i, _COL_NAME), (i.Tag is true))
			{
				Length = ((length.Length == 0) ? null : (int.TryParse(length, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0)),
				IsDescending = (_MySqlBaseEditors._GetText(i, _COL_ORDER) == "DESC")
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


	/// <summary>Gets the box of the kind, for tests.</summary>
	internal ComboBox _KindBox
	{
		get { return _ComboKind; }
	}


	/// <summary>Gets the box of the method, for tests.</summary>
	internal ComboBox _MethodBox
	{
		get { return _ComboMethod; }
	}


	/// <summary>Gets the "Invisible" or "Ignored" check box, for tests.</summary>
	internal CheckBox _InvisibleBox
	{
		get { return _CheckInvisible; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the grid of the key parts, for tests.</summary>
	internal DataGridView _ColumnsGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets if "Add Expression" is offered, for tests.</summary>
	internal bool _CanAddExpressions
	{
		get { return _Expressions; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a column as the menu of "Add Column" does, for tests.</summary>
	/// <param name="name">Name of the column.</param>
	internal void _AddColumnForTest(string name)
	{
		_AddColumn(new MySqlBaseIndexColumn(name), true);
	}


	/// <summary>Adds an expression as "Add Expression" does, for tests.</summary>
	/// <param name="expression">Expression.</param>
	internal void _AddExpressionForTest(string expression)
	{
		_AddColumn(new MySqlBaseIndexColumn(expression, true), true);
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
		MySqlBaseIndexDefinition definition = _GetDefinition();
		await _Catalog.ExecuteInDatabaseAsync(_Database, statements, cancellationToken);
		_Loaded = await MySqlBaseIndexDefinition.LoadAsync(_Catalog, definition.Database, definition.Table, definition.Name, cancellationToken);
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

	/// <summary>Handles the changes of the fields.</summary>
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


	/// <summary>Handles the Click event of the "Add Expression" button: an empty expression is added and edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonExpression_Click(object? sender, EventArgs e)
	{
		_AddColumn(new MySqlBaseIndexColumn(string.Empty, true), true);
		if(_Grid.Rows.Count > 0) { _MySqlBaseEditors._Edit(_Grid, _Grid.Rows[^1], _COL_NAME); }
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
