namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 indexes (New › Index… of a table, Properties… of an index).</summary>
/// <remarks>Pages: "General" (name, table, unique, hash, comment) and "Columns" (column and order). Changes other than the name
///          and the comment drop the index and create it again. Indexes that belong to constraints are shown read-only.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _IndexEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the column column of the grid.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Index of the order column of the grid.</summary>
	private const int _COL_ORDER = 1;

	/// <summary>Entry of the order column for descending order.</summary>
	private const string _DESC = "DESC";

	/// <summary>Entry of the order column for ascending order.</summary>
	private const string _ASC = "ASC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Table, unquoted.</summary>
	private readonly string _TableName;

	/// <summary>Columns of the table.</summary>
	private readonly string[] _ColumnNames;

	/// <summary>Folder that holds the index, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the index in the database, NULL for a new index.</summary>
	private H2IndexDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2IndexDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Columns" page.</summary>
	private readonly CatalogEditorPage _PageColumns;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>"Unique" check box.</summary>
	private readonly CheckBox _CheckUnique = new() { AutoSize = true };

	/// <summary>"Hash index" check box.</summary>
	private readonly CheckBox _CheckHash = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _H2Editors._CreateCommentBox();

	/// <summary>Note at the bottom of the "General" page.</summary>
	private readonly Label _LabelNote = _H2Editors._CreateFooter(string.Empty);

	/// <summary>Columns.</summary>
	private readonly DataGridView _Grid = _H2Editors._CreateGrid();

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = _H2Editors._CreateButton();

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = _H2Editors._CreateButton();

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp = _H2Editors._CreateButton();

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown = _H2Editors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="table">Table, unquoted.</param>
	/// <param name="columnNames">Columns of the table.</param>
	/// <param name="folder">Folder that holds the index, NULL if unknown.</param>
	/// <param name="usedNames">Names of the indexes of the table; a new index gets another name.</param>
	/// <param name="original">Definition of the existing index, NULL for a new index.</param>
	internal _IndexEditor(ICatalog catalog, string schema, string table, string[] columnNames, CatalogFolder? folder, IEnumerable<string> usedNames, H2IndexDefinition? original)
	{
		_Catalog = catalog;
		_Schema = schema;
		_TableName = table;
		_ColumnNames = columnNames;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "h2:index.title.new".LookUp("New Index on $table", ("table", table))
									: "h2:index.title.properties".LookUp("Index Properties: $name", ("name", original.Name)));

		_PageGeneral = new("h2:index.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:index.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:index.table".LookUp("Table:"), _TextTable);
		_CheckUnique.Text = "h2:index.unique".LookUp("&Unique");
		_PageGeneral.AddField(string.Empty, _CheckUnique);
		_CheckHash.Text = "h2:index.hash".LookUp("&Hash index (only for comparisons with =)");
		_PageGeneral.AddField(string.Empty, _CheckHash);
		_PageGeneral.AddField("h2:index.comment".LookUp("C&omment:"), _TextComment);
		_PageGeneral.AddFooter(_LabelNote);

		_PageColumns = new("h2:index.page.columns".LookUp("Columns"));
		_Grid.Columns.Add(_H2Editors._ComboColumn("h2:index.column.name".LookUp("Column"), 70F, columnNames));
		_Grid.Columns.Add(_H2Editors._ComboColumn("h2:index.column.order".LookUp("Order"), 30F, [_ASC, _DESC]));
		_ButtonAdd.Text = "h2:index.addcolumn".LookUp("Add &Column");
		_ButtonRemove.Text = "h2:index.remove".LookUp("&Remove");
		_ButtonUp.Text = "h2:index.up".LookUp("&Up");
		_ButtonDown.Text = "h2:index.down".LookUp("&Down");
		_PageColumns.AddFill(_H2Editors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));

		Pages = [_PageGeneral, _PageColumns];

		_Fill(original ?? new H2IndexDefinition(schema, table, _H2Editors._GetNewName("IDX_" + table, usedNames)));
		_SetReadOnly();

		_TextName.TextChanged += _Input_Changed;
		_CheckUnique.CheckedChanged += _Input_Changed;
		_CheckHash.CheckedChanged += _Input_Changed;
		_TextComment.TextChanged += _Input_Changed;
		_Grid.CellValueChanged += (s, e) => _OnInputChanged();
		_Grid.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
		_Grid.DataError += (s, e) => e.ThrowException = false;
		_Grid.SelectionChanged += (s, e) => _UpdateButtons();
		_ButtonAdd.Click += _ButtonAdd_Click;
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
	internal static async Task<CatalogCommandResult> _CreateAsync(H2TableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _H2Editors._GetFolderAsync(table, CatalogKind.Index, context.CancellationToken);
		IReadOnlyList<string> names = await _H2Editors._GetNamesAsync(folder, context.CancellationToken);
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();

		using _IndexEditor editor = new(table.Catalog, table.SchemaName, table.Name, columns, folder, names, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an index.</summary>
	/// <param name="index">Index.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the index no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(H2IndexItem index, CatalogCommandContext context)
	{
		H2TableItem table = index.Table;
		H2IndexDefinition original = (await H2IndexDefinition.LoadAsync(index.Catalog, table.SchemaName, index.Name, context.CancellationToken)
									  ?? throw new InvalidOperationException("h2:index.missing".LookUp("The index $name no longer exists.", ("name", index.QualifiedName))));
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();

		using _IndexEditor editor = new(index.Catalog, original.Schema, original.Table, columns, (index.Parent as CatalogFolder), [], original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(H2IndexDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = definition.QualifiedTable;
			_CheckUnique.Checked = definition.IsUnique;
			_CheckHash.Checked = definition.IsHash;
			_TextComment.Text = _H2Editors._ShowComment(definition.Comment);

			_Grid.Rows.Clear();
			foreach(H2IndexColumn i in definition.Columns) { _AddColumn(i, false); }

			_LabelNote.Text = ((_Original?.ReadOnlyReason is string reason) ? reason
							   : (_Original is null) ? string.Empty
							   : "h2:index.rebuildhint".LookUp("Changes other than the name and the comment drop the index and create it again."));
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a row for a column.</summary>
	/// <param name="column">Column.</param>
	/// <param name="select">Determines if the row is selected and the change is reported.</param>
	private void _AddColumn(H2IndexColumn column, bool select)
	{
		int n = _Grid.Rows.Add(_H2Editors._GetItem(_Grid.Columns[_COL_NAME], column.Name), (column.IsDescending ? _DESC : _ASC));
		if(!select) { return; }

		_H2Editors._Edit(_Grid, _Grid.Rows[n], -1);
		_OnInputChanged();
	}


	/// <summary>Moves the selected column.</summary>
	/// <param name="offset">-1 moves up, 1 moves down.</param>
	private void _Move(int offset)
	{
		if(_Grid.CurrentRow is not DataGridViewRow row) { return; }

		int n = (row.Index + offset);
		if((n < 0) || (n >= _Grid.Rows.Count)) { return; }

		_Grid.EndEdit();
		_Grid.Rows.Remove(row);
		_Grid.Rows.Insert(n, row);
		_H2Editors._Edit(_Grid, row, -1);
		_OnInputChanged();
	}


	/// <summary>Enables or disables the buttons.</summary>
	private void _UpdateButtons()
	{
		int n = (_Grid.CurrentRow?.Index ?? -1);
		_ButtonAdd.Enabled = ((!IsReadOnly) && (_ColumnNames.Length > 0));
		_ButtonRemove.Enabled = ((!IsReadOnly) && (n >= 0));
		_ButtonUp.Enabled = ((!IsReadOnly) && (n > 0));
		_ButtonDown.Enabled = ((!IsReadOnly) && (n >= 0) && (n < (_Grid.Rows.Count - 1)));
	}


	/// <summary>Makes the controls read-only if the index cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		_TextName.ReadOnly = _TextComment.ReadOnly = _Grid.ReadOnly = true;
		_CheckUnique.Enabled = _CheckHash.Enabled = false;
	}


	/// <summary>Gets the definition the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private H2IndexDefinition _GetDefinition()
	{
		H2IndexDefinition rval = new(_Schema, _TableName, _TextName.Text.Trim())
		{
			IsUnique = _CheckUnique.Checked,
			IsHash = _CheckHash.Checked,
			Comment = _H2Editors._GetComment(_TextComment)
		};
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			rval.Columns.Add(new H2IndexColumn(_H2Editors._GetText(i, _COL_NAME), (_H2Editors._GetText(i, _COL_ORDER) == _DESC)));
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


	/// <summary>Gets the "Unique" check box, for tests.</summary>
	internal CheckBox _UniqueBox
	{
		get { return _CheckUnique; }
	}


	/// <summary>Gets the "Hash index" check box, for tests.</summary>
	internal CheckBox _HashBox
	{
		get { return _CheckHash; }
	}


	/// <summary>Gets the columns grid, for tests.</summary>
	internal DataGridView _ColumnsGrid
	{
		get { return _Grid; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a column as "Add Column" does, for tests.</summary>
	/// <param name="name">Column name.</param>
	/// <param name="descending">Determines if the column is sorted in descending order.</param>
	internal void _AddColumnForTest(string name, bool descending = false)
	{
		_AddColumn(new H2IndexColumn(name, descending), true);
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
		H2IndexDefinition definition = _GetDefinition();
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2IndexDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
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


	/// <summary>Handles the Click event of the "Add Column" button: the first column that is not in the index yet is added.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		HashSet<string> used = _Grid.Rows.Cast<DataGridViewRow>().Select(m => _H2Editors._GetText(m, _COL_NAME)).ToHashSet(StringComparer.Ordinal);
		string name = (_ColumnNames.FirstOrDefault(m => !used.Contains(m)) ?? _ColumnNames[0]);
		_AddColumn(new H2IndexColumn(name), true);
		if(_Grid.Rows.Count > 0) { _H2Editors._Edit(_Grid, _Grid.Rows[^1], _COL_NAME); }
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
