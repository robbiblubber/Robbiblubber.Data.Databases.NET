namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle indexes (New › Index… of tables and materialized views, and
///          Properties… of an index).</summary>
/// <remarks><para>The page "General" has the name, the schema, the table, UNIQUE, BITMAP, REVERSE, COMPRESS, VISIBLE and the
///          tablespace; the page "Columns" has the columns or expressions, each ascending or descending.</para>
///          <para>Changes of the columns, UNIQUE, BITMAP or REVERSE drop the index and create it again; the tablespace and
///          COMPRESS rebuild it (ALTER INDEX … REBUILD), the visibility and the name are changed with ALTER INDEX. Indexes of
///          constraints keep their columns; partitioned indexes and domain indexes are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _IndexEditor: _DefinitionEditor<OracleIndexDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the expressions.</summary>
	private const int _COL_EXPRESSION = 0;

	/// <summary>Column of the sort order.</summary>
	private const int _COL_DESCENDING = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Owner of the table.</summary>
	private readonly string _TableOwner;

	/// <summary>Table.</summary>
	private readonly string _Table;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>"Unique" check box.</summary>
	private readonly CheckBox _CheckUnique = new() { AutoSize = true };

	/// <summary>"Bitmap" check box.</summary>
	private readonly CheckBox _CheckBitmap = new() { AutoSize = true };

	/// <summary>"Reverse" check box.</summary>
	private readonly CheckBox _CheckReverse = new() { AutoSize = true };

	/// <summary>"Compress" check box.</summary>
	private readonly CheckBox _CheckCompress = new() { AutoSize = true };

	/// <summary>"Visible" check box.</summary>
	private readonly CheckBox _CheckVisible = new() { AutoSize = true };

	/// <summary>Tablespace.</summary>
	private readonly TextBox _TextTablespace = new();

	/// <summary>Grid of the columns.</summary>
	private readonly DataGridView _Grid = _OracleEditors._CreateGrid();

	/// <summary>"Add" button.</summary>
	private readonly Button _ButtonAdd;

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove;

	/// <summary>"Up" button.</summary>
	private readonly Button _ButtonUp;

	/// <summary>"Down" button.</summary>
	private readonly Button _ButtonDown;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="tableOwner">Owner of the table; a new index belongs to it.</param>
	/// <param name="table">Table.</param>
	/// <param name="folder">Folder that holds the index, NULL if unknown.</param>
	/// <param name="usedNames">Names of the indexes of the folder; a new index gets another name.</param>
	/// <param name="original">Definition of the existing index, NULL for a new index.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion of the columns.</param>
	internal _IndexEditor(ICatalog catalog, string tableOwner, string table, CatalogFolder? folder, IEnumerable<string> usedNames, OracleIndexDefinition? original,
						  CatalogCommandContext? context = null): base(catalog, folder, CatalogKind.Index, original)
	{
		_TableOwner = tableOwner;
		_Table = table;
		Title = ((original is null) ? "oracle:index.title.new".LookUp("New Index")
									: "oracle:index.title.properties".LookUp("Index Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:editor.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("oracle:index.table".LookUp("Table:"), _TextTable);
		_CheckUnique.Text = "oracle:index.unique".LookUp("&Unique");
		general.AddField(string.Empty, _CheckUnique);
		_CheckBitmap.Text = "oracle:index.bitmap".LookUp("&Bitmap index");
		general.AddField(string.Empty, _CheckBitmap);
		_CheckReverse.Text = "oracle:index.reverse".LookUp("&Reverse key");
		general.AddField(string.Empty, _CheckReverse);
		_CheckCompress.Text = "oracle:index.compress".LookUp("&Compress keys");
		general.AddField(string.Empty, _CheckCompress);
		_CheckVisible.Text = "oracle:index.visible".LookUp("&Visible to the optimizer");
		general.AddField(string.Empty, _CheckVisible);
		general.AddField("oracle:editor.tablespace".LookUp("&Tablespace:"), _TextTablespace);
		if(original is not null)
		{
			_OracleEditors._AddFooter(general, original.ReadOnlyReason ??
											   ((original.Constraint is string constraint) ? "oracle:index.constrainthint".LookUp("The index belongs to the constraint $name; its columns, UNIQUE, BITMAP and REVERSE are changed with the constraint.", ("name", constraint))
																						   : "oracle:index.rebuildhint".LookUp("Changes of the columns, UNIQUE, BITMAP or REVERSE drop the index and create it again.")));
		}

		CatalogEditorPage columns = new("oracle:index.page.columns".LookUp("Columns"));
		string qualified = (_OracleEditors._GetTypedName(tableOwner) + "." + _OracleEditors._GetTypedName(table));
		_Grid.Columns.Add(_OracleEditors._SqlColumn("oracle:index.column.expression".LookUp("Column or expression"), 80F, context, m => SqlCompletionPrefix.Condition(qualified)));
		_Grid.Columns.Add(_OracleEditors._CheckColumn("oracle:index.column.descending".LookUp("Descending"), 20F));
		_ButtonAdd = _OracleEditors._CreateButton("oracle:editor.add".LookUp("&Add"));
		_ButtonRemove = _OracleEditors._CreateButton("oracle:editor.remove".LookUp("&Remove"));
		_ButtonUp = _OracleEditors._CreateButton("oracle:editor.up".LookUp("&Up"));
		_ButtonDown = _OracleEditors._CreateButton("oracle:editor.down".LookUp("&Down"));
		columns.AddFill(_OracleEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));
		_OracleEditors._AddHint(columns, "oracle:index.columnshint".LookUp("Columns are written as in SQL; an expression, for example UPPER(NAME), makes a function-based index."));
		Pages = [general, columns];

		_Show(original ?? new OracleIndexDefinition(tableOwner, _OracleEditors._GetNewName("NEW_INDEX", usedNames), tableOwner, table));
		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextTablespace.ReadOnly = _Grid.ReadOnly = true;
			_CheckUnique.Enabled = _CheckBitmap.Enabled = _CheckReverse.Enabled = _CheckCompress.Enabled = _CheckVisible.Enabled = false;
			_ButtonAdd.Enabled = _ButtonRemove.Enabled = _ButtonUp.Enabled = _ButtonDown.Enabled = false;
		}
		else if(original?.Constraint is not null)
		{
			_Grid.ReadOnly = true;
			_CheckUnique.Enabled = _CheckBitmap.Enabled = _CheckReverse.Enabled = false;
			_ButtonAdd.Enabled = _ButtonRemove.Enabled = _ButtonUp.Enabled = _ButtonDown.Enabled = false;
		}

		_Watch(_TextName, _CheckUnique, _CheckBitmap, _CheckReverse, _CheckCompress, _CheckVisible, _TextTablespace);
		_Grid.CellValueChanged += (s, e) => _OnInputChanged();
		_Grid.CurrentCellDirtyStateChanged += (s, e) => { if(_Grid.IsCurrentCellDirty && (_Grid.CurrentCell is DataGridViewCheckBoxCell)) { _Grid.CommitEdit(DataGridViewDataErrorContexts.Commit); } };
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += _ButtonRemove_Click;
		_ButtonUp.Click += (s, e) => { if(_OracleEditors._Move(_Grid, -1)) { _OnInputChanged(); } };
		_ButtonDown.Click += (s, e) => { if(_OracleEditors._Move(_Grid, 1)) { _OnInputChanged(); } };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new index.</summary>
	/// <param name="table">Table or materialized view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, CatalogKind.Index, context.CancellationToken);

		using _IndexEditor editor = new(table.Catalog, table.Schema.Name, table.Name, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an index.</summary>
	/// <param name="index">Index.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the index no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleObjectItem index, CatalogCommandContext context)
	{
		OracleIndexDefinition original = (await OracleIndexDefinition.LoadAsync(index.Catalog, index.Owner, index.Name, context.CancellationToken) ??
										  throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", index.QualifiedName))));

		using _IndexEditor editor = new(index.Catalog, original.TableOwner, original.Table, (index.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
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


	/// <summary>Gets the "Visible" check box, for tests.</summary>
	internal CheckBox _VisibleBox
	{
		get { return _CheckVisible; }
	}


	/// <summary>Gets the grid of the columns, for tests.</summary>
	internal DataGridView _ColumnGrid
	{
		get { return _Grid; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleIndexDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_TextSchema.Text = definition.Owner;
		_TextTable.Text = definition.QualifiedTable;
		_CheckUnique.Checked = definition.Unique;
		_CheckBitmap.Checked = definition.Bitmap;
		_CheckReverse.Checked = definition.Reverse;
		_CheckCompress.Checked = definition.Compress;
		_CheckVisible.Checked = definition.Visible;
		_TextTablespace.Text = ((definition.Tablespace is null) ? string.Empty : _OracleEditors._GetTypedName(definition.Tablespace));
		_Grid.Rows.Clear();
		foreach(OracleIndexColumn i in definition.Columns) { _Grid.Rows.Add(i.Expression, i.Descending); }
	}


	/// <inheritdoc/>
	protected override OracleIndexDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleIndexDefinition rval = (_Original?.Clone() ?? new OracleIndexDefinition(_TableOwner, string.Empty, _TableOwner, _Table));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.Unique = _CheckUnique.Checked;
		rval.Bitmap = _CheckBitmap.Checked;
		rval.Reverse = _CheckReverse.Checked;
		rval.Compress = _CheckCompress.Checked;
		rval.Visible = _CheckVisible.Checked;
		rval.Tablespace = _OracleEditors._NullIfEmpty(_OracleEditors._GetStoredName(_TextTablespace.Text));
		rval.Columns = _Grid.Rows.Cast<DataGridViewRow>().Select(m => new OracleIndexColumn(_OracleEditors._GetText(m, _COL_EXPRESSION), (m.Cells[_COL_DESCENDING].Value is true))).ToList();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleIndexDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleIndexDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleIndexDefinition?> _LoadAsync(OracleIndexDefinition definition, CancellationToken cancellationToken)
	{
		return OracleIndexDefinition.LoadAsync(_Catalog, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleIndexDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleIndexDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Click event of the "Add" button: adds a column and starts editing it.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		int n = _Grid.Rows.Add(string.Empty, false);
		_OracleEditors._Edit(_Grid, _Grid.Rows[n], _COL_EXPRESSION);
		_OnInputChanged();
	}


	/// <summary>Handles the Click event of the "Remove" button: removes the selected column.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonRemove_Click(object? sender, EventArgs e)
	{
		if(_Grid.SelectedRows.Count == 0) { return; }

		_Grid.Rows.Remove(_Grid.SelectedRows[0]);
		_OnInputChanged();
	}
}
