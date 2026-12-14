namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server indexes (New › Index… of tables and views, and Properties… of an
///          index).</summary>
/// <remarks><para>The page "General" has the name, the schema, the table, UNIQUE, CLUSTERED, the filter and the fill factor;
///          the page "Columns" has the key columns, each ascending or descending; the page "Included Columns" has the columns
///          that a nonclustered index holds in addition.</para>
///          <para>Changes of the columns, UNIQUE or the filter rebuild the index with <c>DROP_EXISTING</c>; a change between
///          clustered and nonclustered drops the index and creates it again; the fill factor alone rebuilds it with
///          <c>ALTER INDEX … REBUILD</c>; the name is changed with <c>sp_rename</c>. Indexes of primary keys and unique
///          constraints keep their structure; indexes other than clustered and nonclustered rowstore indexes are shown
///          read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _IndexEditor: _DefinitionEditor<SqlServerIndexDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the column names.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Column of the sort order.</summary>
	private const int _COL_DESCENDING = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition that a new index starts from: it holds the columns of the table.</summary>
	private readonly SqlServerIndexDefinition _Template;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>"Unique" check box.</summary>
	private readonly CheckBox _CheckUnique = new() { AutoSize = true };

	/// <summary>"Clustered" check box.</summary>
	private readonly CheckBox _CheckClustered = new() { AutoSize = true };

	/// <summary>Filter.</summary>
	private readonly SqlTextField _TextFilter;

	/// <summary>Fill factor.</summary>
	private readonly TextBox _TextFillFactor = new();

	/// <summary>Grid of the key columns.</summary>
	private readonly DataGridView _Grid = _SqlServerEditors._CreateGrid();

	/// <summary>Grid of the included columns.</summary>
	private readonly DataGridView _GridIncluded = _SqlServerEditors._CreateGrid();

	/// <summary>Buttons of the key columns: add, remove, up, down.</summary>
	private readonly Button[] _Buttons;

	/// <summary>Buttons of the included columns: add, remove.</summary>
	private readonly Button[] _ButtonsIncluded;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="folder">Folder that holds the index, NULL if unknown.</param>
	/// <param name="usedNames">Names of the indexes of the folder; a new index gets another name.</param>
	/// <param name="original">Definition of the existing index; for a new index a definition without name that holds the
	///                        columns of the table.</param>
	/// <param name="isNew">Determines if the index is new.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion of the filter.</param>
	internal _IndexEditor(ICatalog catalog, string? database, CatalogFolder? folder, IEnumerable<string> usedNames, SqlServerIndexDefinition original, bool isNew,
						  CatalogCommandContext? context = null): base(catalog, database, folder, CatalogKind.Index, (isNew ? null : original))
	{
		_Template = original;
		string qualified = original.QualifiedTable;
		_TextFilter = _SqlServerEditors._CreateSqlField(context, () => SqlCompletionPrefix.Condition(qualified));
		Title = (isNew ? "sqlserver:index.title.new".LookUp("New Index")
					   : "sqlserver:index.title.properties".LookUp("Index Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("sqlserver:editor.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("sqlserver:index.table".LookUp("Table:"), _TextTable);
		_CheckUnique.Text = "sqlserver:index.unique".LookUp("&Unique");
		general.AddField(string.Empty, _CheckUnique);
		_CheckClustered.Text = "sqlserver:index.clustered".LookUp("&Clustered (the table is stored in the order of the index)");
		general.AddField(string.Empty, _CheckClustered);
		general.AddField("sqlserver:index.filter".LookUp("&Filter (WHERE):"), _TextFilter);
		_SqlServerEditors._AddHint(general, "sqlserver:index.filterhint".LookUp("Only for nonclustered indexes, for example [s] IS NOT NULL; empty for all rows."));
		general.AddField("sqlserver:index.fillfactor".LookUp("Fill f&actor:"), _TextFillFactor);
		_SqlServerEditors._AddHint(general, "sqlserver:index.fillfactorhint".LookUp("Percent of each page that is filled, 1 to 100; empty for the default of the server."));
		if(!isNew)
		{
			_SqlServerEditors._AddFooter(general, original.ReadOnlyReason ??
												  (original.IsConstraint ? "sqlserver:index.constrainthint".LookUp("The index belongs to a primary key or unique constraint; its columns, UNIQUE and CLUSTERED are changed with the constraint.")
																		 : "sqlserver:index.rebuildhint".LookUp("Changes of the columns, UNIQUE or the filter rebuild the index; a change of CLUSTERED drops it and creates it again.")));
		}

		CatalogEditorPage columns = new("sqlserver:index.page.columns".LookUp("Columns"));
		_Grid.Columns.Add(_SqlServerEditors._ComboColumn("sqlserver:index.column.name".LookUp("Column"), 80F, original.TableColumns));
		_Grid.Columns.Add(_SqlServerEditors._CheckColumn("sqlserver:index.column.descending".LookUp("Descending"), 20F));
		_Buttons = [_SqlServerEditors._CreateButton("sqlserver:editor.add".LookUp("&Add")), _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove")),
					_SqlServerEditors._CreateButton("sqlserver:editor.up".LookUp("&Up")), _SqlServerEditors._CreateButton("sqlserver:editor.down".LookUp("&Down"))];
		columns.AddFill(_SqlServerEditors._CreateGridPanel(_Grid, _Buttons));

		CatalogEditorPage included = new("sqlserver:index.page.included".LookUp("Included Columns"));
		_GridIncluded.Columns.Add(_SqlServerEditors._ComboColumn("sqlserver:index.column.name".LookUp("Column"), 100F, original.TableColumns));
		_ButtonsIncluded = [_SqlServerEditors._CreateButton("sqlserver:editor.add".LookUp("&Add")), _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove"))];
		included.AddFill(_SqlServerEditors._CreateGridPanel(_GridIncluded, _ButtonsIncluded));
		_SqlServerEditors._AddHint(included, "sqlserver:index.includedhint".LookUp("Only for nonclustered indexes: the index holds these columns in addition to its key."));
		Pages = [general, columns, included];

		if(isNew)
		{
			SqlServerIndexDefinition definition = original.Clone();
			definition.Name = _SqlServerEditors._GetNewName("IX_" + original.Table, usedNames);
			_Show(definition);
		}
		else { _Show(original); }

		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextFilter.ReadOnly = _TextFillFactor.ReadOnly = _Grid.ReadOnly = _GridIncluded.ReadOnly = true;
			_CheckUnique.Enabled = _CheckClustered.Enabled = false;
			foreach(Button i in _Buttons.Concat(_ButtonsIncluded)) { i.Enabled = false; }
		}
		else if((!isNew) && original.IsConstraint)
		{
			_TextFilter.ReadOnly = _Grid.ReadOnly = _GridIncluded.ReadOnly = true;
			_CheckUnique.Enabled = _CheckClustered.Enabled = false;
			foreach(Button i in _Buttons.Concat(_ButtonsIncluded)) { i.Enabled = false; }
		}

		_Watch(_TextName, _CheckUnique, _CheckClustered, _TextFilter, _TextFillFactor);
		_SqlServerEditors._WatchGrid(_Grid, _OnInputChanged);
		_SqlServerEditors._WatchGrid(_GridIncluded, _OnInputChanged);
		_Buttons[0].Click += (s, e) => _AddRow(_Grid, [string.Empty, false]);
		_Buttons[1].Click += (s, e) => _RemoveRow(_Grid);
		_Buttons[2].Click += (s, e) => { if(_SqlServerEditors._Move(_Grid, -1)) { _OnInputChanged(); } };
		_Buttons[3].Click += (s, e) => { if(_SqlServerEditors._Move(_Grid, 1)) { _OnInputChanged(); } };
		_ButtonsIncluded[0].Click += (s, e) => _AddRow(_GridIncluded, [string.Empty]);
		_ButtonsIncluded[1].Click += (s, e) => _RemoveRow(_GridIncluded);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new index.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the table no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerTableItem table, CatalogCommandContext context)
	{
		string? database = _SqlServerEditors._Database(table.Database);
		SqlServerIndexDefinition columns = (await SqlServerIndexDefinition.LoadAsync(table.Catalog, database, table.Schema.Name, table.Name, null, context.CancellationToken) ??
											throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", table.QualifiedName))));
		CatalogFolder? folder = await _SqlServerEditors._GetFolderAsync(context.Item, CatalogKind.Index, context.CancellationToken);

		using _IndexEditor editor = new(table.Catalog, database, folder, await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), columns, true, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an index.</summary>
	/// <param name="index">Index.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the index no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerObjectItem index, CatalogCommandContext context)
	{
		SqlServerTableItem table = (_SqlServerEditors._GetOwnerTable(index) ?? throw new InvalidOperationException("The index has no table."));
		string? database = _SqlServerEditors._Database(table.Database);
		SqlServerIndexDefinition original = (await SqlServerIndexDefinition.LoadAsync(index.Catalog, database, table.Schema.Name, table.Name, index.Name, context.CancellationToken) ??
											 throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", index.QualifiedName))));

		using _IndexEditor editor = new(index.Catalog, database, (index.Parent as CatalogFolder), [], original, false, context);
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


	/// <summary>Gets the fill factor field, for tests.</summary>
	internal TextBox _FillFactorBox
	{
		get { return _TextFillFactor; }
	}


	/// <summary>Gets the grid of the key columns, for tests.</summary>
	internal DataGridView _ColumnGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the grid of the included columns, for tests.</summary>
	internal DataGridView _IncludedGrid
	{
		get { return _GridIncluded; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerIndexDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextSchema.Text = definition.Schema;
		_TextTable.Text = definition.Table;
		_CheckUnique.Checked = definition.Unique;
		_CheckClustered.Checked = definition.Clustered;
		_TextFilter.Text = (definition.Filter ?? string.Empty);
		_TextFillFactor.Text = _SqlServerEditors._Format(definition.FillFactor);
		_Grid.Rows.Clear();
		foreach((string name, bool descending) in definition.Columns)
		{
			_SqlServerEditors._AddItem((DataGridViewComboBoxColumn) _Grid.Columns[_COL_NAME], name);
			_Grid.Rows.Add(name, descending);
		}
		_GridIncluded.Rows.Clear();
		foreach(string i in definition.Included)
		{
			_SqlServerEditors._AddItem((DataGridViewComboBoxColumn) _GridIncluded.Columns[_COL_NAME], i);
			_GridIncluded.Rows.Add(i);
		}
	}


	/// <inheritdoc/>
	protected override SqlServerIndexDefinition _GetDefinition(out string? error)
	{
		SqlServerIndexDefinition rval = (_Original ?? _Template).Clone();
		rval.Name = _TextName.Text.Trim();
		rval.Unique = _CheckUnique.Checked;
		rval.Clustered = _CheckClustered.Checked;
		rval.Filter = _SqlServerEditors._NullIfEmpty(_TextFilter.Text.Trim());
		error = _SqlServerEditors._Parse(_TextFillFactor, "sqlserver:index.fillfactor".LookUp("Fill f&actor:"), out decimal? fill);
		if((error is null) && (fill is decimal f) && ((f < 1) || (f > 100))) { error = "sqlserver:index.error.fillfactor".LookUp("The fill factor is between 1 and 100 percent."); }
		rval.FillFactor = ((error is null) ? ((fill is decimal n) ? (int) n : null) : _Original?.FillFactor);
		rval.Columns = _Grid.Rows.Cast<DataGridViewRow>().Select(m => (_SqlServerEditors._GetText(m, _COL_NAME), (m.Cells[_COL_DESCENDING].Value is true))).ToList();
		rval.Included = _GridIncluded.Rows.Cast<DataGridViewRow>().Select(m => _SqlServerEditors._GetText(m, _COL_NAME)).ToList();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerIndexDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerIndexDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerIndexDefinition?> _LoadAsync(SqlServerIndexDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerIndexDefinition.LoadAsync(_Catalog, definition.Database, definition.Schema, definition.Table, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerIndexDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerIndexDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a row to a grid and starts editing it.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="values">Values of the row.</param>
	private void _AddRow(DataGridView grid, object[] values)
	{
		int n = grid.Rows.Add(values);
		_SqlServerEditors._Edit(grid, grid.Rows[n], _COL_NAME);
		_OnInputChanged();
	}


	/// <summary>Removes the selected row of a grid.</summary>
	/// <param name="grid">Grid.</param>
	private void _RemoveRow(DataGridView grid)
	{
		if(grid.SelectedRows.Count == 0) { return; }

		grid.Rows.Remove(grid.SelectedRows[0]);
		_OnInputChanged();
	}
}
