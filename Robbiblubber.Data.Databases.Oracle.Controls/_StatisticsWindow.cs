namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Statistics…" of an Oracle database or schema: the optimizer statistics and the
///          sizes of the tables and indexes (<see cref="OracleStatistics"/>).</summary>
/// <remarks><para>The window is not modal, so queries can be run in the SQL windows while it is open; it closes with the window
///          that has opened it. It reads the statistics when it is shown and with Refresh (F5); the selection and the sorting are
///          kept.</para>
///          <para>The page "Tables" shows the tables, the largest first; tables without statistics or with stale ones are shown
///          in the error color, and "Gather Statistics" gathers those of the selected table and its indexes. The page "Indexes"
///          shows the indexes; indexes that Oracle has recorded no use of and that do not belong to a constraint, and unusable
///          indexes are shown in the error color. "Copy DROP to Editor" inserts the statement that drops the selected unused
///          index into the editor, "Copy REBUILD to Editor" the one that rebuilds an unusable index. "Only problems" shows only
///          those tables and indexes.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _StatisticsWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if only problems are shown; kept for the session of the application.</summary>
	private static bool _LastProblems = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, NULL for all schemas of users.</summary>
	private readonly string? _Schema;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Show only problems.</summary>
	private readonly CheckBox _CheckProblems = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>"Refresh" button.</summary>
	private readonly Button _ButtonRefresh = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };

	/// <summary>Pages.</summary>
	private readonly TabControl _Tabs = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Page of the tables.</summary>
	private readonly TabPage _PageTables = new() { Padding = new Padding(6) };

	/// <summary>Page of the indexes.</summary>
	private readonly TabPage _PageIndexes = new() { Padding = new Padding(6) };

	/// <summary>Tables.</summary>
	private readonly DataGridView _GridTables = _CreateGrid();

	/// <summary>Indexes.</summary>
	private readonly DataGridView _GridIndexes = _CreateGrid();

	/// <summary>Status line: the size of the database, the numbers of problems and the time of the snapshot, or an error.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Gather Statistics" button.</summary>
	private readonly Button _ButtonGather = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Copy DROP to Editor" or "Copy REBUILD to Editor" button.</summary>
	private readonly Button _ButtonStatement = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true,
												   Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Cancels reading when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Current snapshot, NULL before the first one has been read.</summary>
	private OracleStatistics? _Statistics;

	/// <summary>Determines if the statistics are being read or gathered.</summary>
	private bool _Busy;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="name">Name of the database or schema.</param>
	/// <param name="schema">Schema, NULL for all schemas of users.</param>
	/// <param name="context">Context of the command.</param>
	internal _StatisticsWindow(ICatalog catalog, string name, string? schema, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Schema = schema;
		_Context = context;

		Name = "OracleStatistics";
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(1100, 600);
		MinimumSize = new Size(640, 400);
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		KeyPreview = true;
		Text = "oracle:statistics.title".LookUp("Statistics: $name", ("name", name));

		_CheckProblems.Text = "oracle:statistics.problems".LookUp("Only &problems");
		_ButtonRefresh.Text = "oracle:statistics.refresh".LookUp("&Refresh");
		_PageTables.Text = "oracle:statistics.tables".LookUp("Tables");
		_PageIndexes.Text = "oracle:statistics.indexes".LookUp("Indexes");
		_ButtonGather.Text = "oracle:statistics.gather".LookUp("&Gather Statistics");
		_ButtonStatement.Text = "oracle:statistics.drop".LookUp("Copy &DROP to Editor");
		_ButtonClose.Text = "oracle:statistics.close".LookUp("Close");
		_CheckProblems.Checked = _LastProblems;

		_AddColumn(_GridTables, "owner", "oracle:statistics.col.owner", "Owner", typeof(string), 100);
		_FillColumn(_AddColumn(_GridTables, "table", "oracle:statistics.col.table", "Table", typeof(string), 160));
		_AddColumn(_GridTables, "total", "oracle:statistics.col.total", "Total size", typeof(long), 80, true);
		_AddColumn(_GridTables, "size", "oracle:statistics.col.tablesize", "Table size", typeof(long), 80, true);
		_AddColumn(_GridTables, "lobsize", "oracle:statistics.col.lobsize", "LOB size", typeof(long), 80, true);
		_AddColumn(_GridTables, "indexsize", "oracle:statistics.col.indexsize", "Index size", typeof(long), 80, true);
		_AddColumn(_GridTables, "rows", "oracle:statistics.col.rows", "Rows", typeof(long), 80);
		_AddColumn(_GridTables, "blocks", "oracle:statistics.col.blocks", "Blocks", typeof(long), 70);
		_AddColumn(_GridTables, "rowlength", "oracle:statistics.col.rowlength", "Avg. row length", typeof(long), 80);
		_AddColumn(_GridTables, "modified", "oracle:statistics.col.modified", "Changed since analyze", typeof(long), 90);
		_AddColumn(_GridTables, "analyzed", "oracle:statistics.col.analyzed", "Last analyzed", typeof(DateTime), 120);
		_AddColumn(_GridTables, "note", "oracle:statistics.col.note", "Note", typeof(string), 140);

		_AddColumn(_GridIndexes, "owner", "oracle:statistics.col.owner", "Owner", typeof(string), 100);
		_AddColumn(_GridIndexes, "table", "oracle:statistics.col.table", "Table", typeof(string), 140);
		_FillColumn(_AddColumn(_GridIndexes, "index", "oracle:statistics.col.index", "Index", typeof(string), 180));
		_AddColumn(_GridIndexes, "type", "oracle:statistics.col.type", "Type", typeof(string), 100);
		_AddColumn(_GridIndexes, "size", "oracle:statistics.col.size", "Size", typeof(long), 80, true);
		_AddColumn(_GridIndexes, "height", "oracle:statistics.col.height", "Height", typeof(long), 55);
		_AddColumn(_GridIndexes, "leafblocks", "oracle:statistics.col.leafblocks", "Leaf blocks", typeof(long), 75);
		_AddColumn(_GridIndexes, "distinct", "oracle:statistics.col.distinct", "Distinct keys", typeof(long), 85);
		_AddColumn(_GridIndexes, "clustering", "oracle:statistics.col.clustering", "Clustering factor", typeof(long), 95);
		_AddColumn(_GridIndexes, "accesses", "oracle:statistics.col.accesses", "Accesses", typeof(long), 75);
		_AddColumn(_GridIndexes, "lastused", "oracle:statistics.col.lastused", "Last used", typeof(DateTime), 120);
		_AddColumn(_GridIndexes, "note", "oracle:statistics.col.note", "Note", typeof(string), 160);

		_CheckProblems.CheckedChanged += (s, e) => _Fill();
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridTables.CellFormatting += _Grid_CellFormatting;
		_GridIndexes.CellFormatting += _Grid_CellFormatting;
		_GridTables.SelectionChanged += (s, e) => _UpdateButtons();
		_GridIndexes.SelectionChanged += (s, e) => _UpdateButtons();
		_Tabs.SelectedIndexChanged += (s, e) => _UpdateButtons();
		_ButtonGather.Click += async (s, e) => await _GatherAsync();
		_ButtonStatement.Click += _ButtonStatement_Click;
		_ButtonClose.Click += (s, e) => Close();

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		options.Controls.AddRange([_CheckProblems, _ButtonRefresh]);

		_PageTables.Controls.Add(_GridTables);
		_PageIndexes.Controls.Add(_GridIndexes);
		_Tabs.TabPages.AddRange([_PageTables, _PageIndexes]);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 3; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonGather, 1, 0);
		buttons.Controls.Add(_ButtonStatement, 2, 0);
		buttons.Controls.Add(_ButtonClose, 3, 0);
		ListCommands.Attach(_GridTables, _ButtonGather, _ButtonStatement, _ButtonRefresh);
		ListCommands.Attach(_GridIndexes, _ButtonGather, _ButtonStatement, _ButtonRefresh);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(options, 0, 0);
		layout.Controls.Add(_Tabs, 0, 1);
		layout.Controls.Add(buttons, 0, 2);
		Controls.Add(layout);

		CancelButton = _ButtonClose;
		_UpdateButtons();

		context.ConfigureDialog?.Invoke(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens the window for the database or a schema.</summary>
	/// <param name="item">Database or schema item.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window; it is shown and reads the statistics.</returns>
	internal static _StatisticsWindow _Show(ICatalogItem item, CatalogCommandContext context)
	{
		_StatisticsWindow rval = new(item.Catalog, item.Name, ((item is OracleSchemaItem) ? item.Name : null), context);
		if(context.Owner is Form owner) { rval.Show(owner); } else { rval.Show(); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a grid.</summary>
	/// <returns>Returns the grid.</returns>
	private static DataGridView _CreateGrid()
	{
		DataGridView rval = new()
		{
			Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
			AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, BorderStyle = BorderStyle.FixedSingle
		};
		ListCommands.Attach(rval);
		return rval;
	}


	/// <summary>Lets a column fill the free width of its grid, but not get narrower than it is: when the other columns do not fit,
	///          the grid scrolls instead.</summary>
	/// <param name="column">Column.</param>
	private static void _FillColumn(DataGridViewColumn column)
	{
		column.MinimumWidth = column.Width;
		column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
	}


	/// <summary>Adds a column to a grid.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="name">Name of the column.</param>
	/// <param name="key">Locale key of the header.</param>
	/// <param name="text">Default text of the header.</param>
	/// <param name="type">Type of the values.</param>
	/// <param name="width">Width.</param>
	/// <param name="size">Determines if the values are sizes in bytes, which are formatted.</param>
	/// <returns>Returns the column.</returns>
	private static DataGridViewColumn _AddColumn(DataGridView grid, string name, string key, string text, Type type, int width, bool size = false)
	{
		DataGridViewTextBoxColumn rval = new() { Name = name, HeaderText = key.LookUp(text), ValueType = type, Width = width, SortMode = DataGridViewColumnSortMode.Automatic,
												 Tag = (size ? "size" : null) };
		if(type == typeof(long)) { rval.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
		grid.Columns.Add(rval);
		return rval;
	}


	/// <summary>Sorts a grid again by the column the user has chosen.</summary>
	/// <param name="grid">Grid.</param>
	private static void _Sort(DataGridView grid)
	{
		if(grid.SortedColumn is DataGridViewColumn column)
		{
			grid.Sort(column, ((grid.SortOrder == SortOrder.Descending) ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending));
		}
	}


	/// <summary>Gets the note of a table.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the note: no statistics, stale, locked, truncated, partitioned or temporary; empty for none.</returns>
	internal static string _GetNote(OracleTableStatistics table)
	{
		List<string> rval = [];
		if(table.IsTemporary) { rval.Add("oracle:statistics.note.temporary".LookUp("temporary")); }
		else if(table.LastAnalyzed is null) { rval.Add("oracle:statistics.note.nostatistics".LookUp("no statistics")); }
		else if(table.IsStale) { rval.Add("oracle:statistics.note.stale".LookUp("stale")); }
		if(table.IsTruncated) { rval.Add("oracle:statistics.note.truncated".LookUp("truncated")); }
		if(table.IsLocked) { rval.Add("oracle:statistics.note.locked".LookUp("locked")); }
		if(table.IsPartitioned) { rval.Add("oracle:statistics.note.partitioned".LookUp("partitioned")); }
		return string.Join(", ", rval);
	}


	/// <summary>Gets the note of an index.</summary>
	/// <param name="index">Index.</param>
	/// <returns>Returns the note: primary key, constraint, unique, unused, unusable or invisible; empty for none.</returns>
	internal static string _GetNote(OracleIndexStatistics index)
	{
		List<string> rval = [];
		if(index.IsPrimary) { rval.Add("oracle:statistics.note.primary".LookUp("primary key")); }
		else if(index.IsConstraint) { rval.Add("oracle:statistics.note.constraint".LookUp("constraint")); }
		else if(index.IsUnique) { rval.Add("oracle:statistics.note.unique".LookUp("unique")); }
		if(index.IsUnused) { rval.Add("oracle:statistics.note.unused".LookUp("no use recorded")); }
		if(!index.IsValid) { rval.Add("oracle:statistics.note.unusable".LookUp("unusable")); }
		if(!index.IsVisible) { rval.Add("oracle:statistics.note.invisible".LookUp("invisible")); }
		return string.Join(", ", rval);
	}


	/// <summary>Gets the key of a table or index, by which it is selected again.</summary>
	/// <param name="value">Table or index statistics.</param>
	/// <returns>Returns the qualified name, NULL for none.</returns>
	private static string? _Key(object? value)
	{
		return ((value as OracleTableStatistics)?.QualifiedName ?? (value as OracleIndexStatistics)?.QualifiedName);
	}


	/// <summary>Selects a row of a grid by its key.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="key">Key, NULL for the first row.</param>
	private static void _Select(DataGridView grid, string? key)
	{
		foreach(DataGridViewRow i in grid.Rows)
		{
			if((key is not null) && (_Key(i.Tag) == key))
			{
				grid.CurrentCell = i.Cells[0];
				return;
			}
		}
		if(grid.Rows.Count > 0) { grid.CurrentCell = grid.Rows[0].Cells[0]; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current snapshot, NULL before the first one has been read.</summary>
	internal OracleStatistics? _Snapshot
	{
		get { return _Statistics; }
	}


	/// <summary>Gets the grid of the tables.</summary>
	internal DataGridView _Tables
	{
		get { return _GridTables; }
	}


	/// <summary>Gets the grid of the indexes.</summary>
	internal DataGridView _Indexes
	{
		get { return _GridIndexes; }
	}


	/// <summary>Gets the check box "Only problems".</summary>
	internal CheckBox _Problems
	{
		get { return _CheckProblems; }
	}


	/// <summary>Gets the text of the status line.</summary>
	internal string _Status
	{
		get { return _LabelStatus.Text; }
	}


	/// <summary>Gets or sets if messages are shown; tests turn them off.</summary>
	[System.ComponentModel.Browsable(false)]
	[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
	internal bool _ShowMessages
	{
		get; set;
	} = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics and shows them.</summary>
	/// <returns>Returns TRUE if they have been read, FALSE if they are already being read or reading has failed.</returns>
	internal async Task<bool> _RefreshAsync()
	{
		if(_Busy || IsDisposed) { return false; }

		_Busy = true;
		_UpdateButtons();
		try
		{
			OracleStatistics statistics = await OracleStatistics.LoadAsync(_Catalog, _Schema, _Closing.Token);
			if(IsDisposed) { return false; }

			_Statistics = statistics;
			_Fill();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = "oracle:statistics.status".LookUp("$size · $stale tables need statistics, $unused indexes without recorded use, $unusable unusable · $time",
																  ("size", (statistics.DatabaseSize is long db) ? "oracle:statistics.database".LookUp("Database $size", ("size", OracleStatistics.FormatSize(db)))
																												   : "oracle:statistics.objects".LookUp("Objects $size", ("size", OracleStatistics.FormatSize(statistics.TotalSize)))),
																  ("stale", statistics.StaleCount.ToString(CultureInfo.CurrentCulture)),
																  ("unused", statistics.UnusedCount.ToString(CultureInfo.CurrentCulture)),
																  ("unusable", statistics.UnusableCount.ToString(CultureInfo.CurrentCulture)),
																  ("time", statistics.Time.ToString("T", CultureInfo.CurrentCulture)));
			if(!statistics.AreSizesComplete)
			{
				_LabelStatus.Text += (" · " + "oracle:statistics.ownsizes".LookUp("sizes only of the own objects"));
			}
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = "oracle:statistics.failed".LookUp("The statistics could not be read: $message", ("message", ex.Message));
			return false;
		}
		finally
		{
			_Busy = false;
			if(!IsDisposed) { _UpdateButtons(); }
		}
	}


	/// <summary>Gathers the statistics of the selected table and its indexes and reads the statistics again.</summary>
	/// <returns>Returns TRUE if the statistics have been gathered, FALSE if no table is selected or gathering has failed.</returns>
	internal async Task<bool> _GatherAsync()
	{
		if(_Busy || (_GridTables.CurrentRow?.Tag is not OracleTableStatistics { IsLocked: false, IsTemporary: false } table)) { return false; }

		string? error = null;
		_Busy = true;
		_UpdateButtons();
		_LabelStatus.ForeColor = ForeColor;
		_LabelStatus.Text = "oracle:statistics.gathering".LookUp("Gathering the statistics of $name…", ("name", table.QualifiedName));
		try
		{
			await OracleStatistics.GatherAsync(_Catalog, table, _Closing.Token);
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex) { error = ex.Message; }
		finally
		{
			_Busy = false;
		}
		if(IsDisposed) { return (error is null); }

		if(error is null) { return await _RefreshAsync(); }

		_LabelStatus.ForeColor = _ErrorColor;
		_LabelStatus.Text = error;
		_UpdateButtons();
		if(_ShowMessages) { ThemedMessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
		return false;
	}


	/// <summary>Gets the statement for the selected index: one that rebuilds an unusable index, or one that drops an index that
	///          does not belong to a constraint.</summary>
	/// <returns>Returns the statement, NULL if no index is selected or the index belongs to a constraint and is usable.</returns>
	internal string? _GetIndexStatement()
	{
		if(_GridIndexes.CurrentRow?.Tag is not OracleIndexStatistics index) { return null; }

		if(!index.IsValid) { return ("ALTER INDEX " + index.QualifiedName + " REBUILD;\n"); }
		if(index.IsConstraint) { return null; }
		return ("DROP INDEX " + index.QualifiedName + ";\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the lists; the selection, the sorting and the position are kept.</summary>
	private void _Fill()
	{
		if(_Statistics is null) { return; }

		bool problems = _CheckProblems.Checked;
		string? table = _Key(_GridTables.CurrentRow?.Tag), index = _Key(_GridIndexes.CurrentRow?.Tag);

		_GridTables.Rows.Clear();
		foreach(OracleTableStatistics i in _Statistics.Tables.Where(m => (!problems) || m.NeedsStatistics))
		{
			object?[] values = [i.Owner, i.Name, i.TotalSize, i.TableSize, i.LobSize, i.IndexSize, i.Rows, i.Blocks, i.AverageRowLength, i.Modified, i.LastAnalyzed, _GetNote(i)];
			int n = _GridTables.Rows.Add(values!);
			_GridTables.Rows[n].Tag = i;
			if(i.NeedsStatistics) { _GridTables.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_Sort(_GridTables);
		_Select(_GridTables, table);

		_GridIndexes.Rows.Clear();
		foreach(OracleIndexStatistics i in _Statistics.Indexes.Where(m => (!problems) || m.IsUnused || (!m.IsValid)))
		{
			object?[] values = [i.Owner, i.Table, i.Name, i.IndexType, i.Size, i.Height, i.LeafBlocks, i.DistinctKeys, i.ClusteringFactor, i.Accesses, i.LastUsed, _GetNote(i)];
			int n = _GridIndexes.Rows.Add(values!);
			_GridIndexes.Rows[n].Tag = i;
			if(i.IsUnused || (!i.IsValid)) { _GridIndexes.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_Sort(_GridIndexes);
		_Select(_GridIndexes, index);
		_UpdateButtons();
	}


	/// <summary>Updates the buttons.</summary>
	private void _UpdateButtons()
	{
		bool tables = (_Tabs.SelectedTab == _PageTables);
		string? statement = _GetIndexStatement();

		_ButtonRefresh.Enabled = (!_Busy);
		_ButtonGather.Visible = tables;
		_ButtonGather.Enabled = ((!_Busy) && (_GridTables.CurrentRow?.Tag is OracleTableStatistics { IsLocked: false, IsTemporary: false }));
		_ButtonStatement.Visible = ((!tables) && (_Context.CopyToEditor is not null));
		_ButtonStatement.Enabled = (statement is not null);
		_ButtonStatement.Text = ((statement?.StartsWith("ALTER", StringComparison.Ordinal) ?? false) ? "oracle:statistics.rebuild".LookUp("Copy &REBUILD to Editor")
																									: "oracle:statistics.drop".LookUp("Copy &DROP to Editor"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
		_ErrorColor = (ThemeManager.GetTheme(this).IsDark ? Color.LightCoral : Color.Firebrick);
	}


	/// <inheritdoc/>
	protected override async void OnShown(EventArgs e)
	{
		base.OnShown(e);
		await _RefreshAsync();
	}


	/// <inheritdoc/>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if(keyData == Keys.F5)
		{
			_RefreshAsync().Forget();
			return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <inheritdoc/>
	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		_Closing.Cancel();
		_LastProblems = _CheckProblems.Checked;
		base.OnFormClosed(e);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Closing.Dispose(); }
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Cell formatting: sizes and times are formatted.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
	{
		if((sender is not DataGridView grid) || (e.ColumnIndex < 0)) { return; }

		if((e.Value is long size) && ((grid.Columns[e.ColumnIndex].Tag as string) == "size"))
		{
			e.Value = OracleStatistics.FormatSize(size);
			e.FormattingApplied = true;
		}
		else if(e.Value is DateTime time)
		{
			e.Value = time.ToString("g", CultureInfo.CurrentCulture);
			e.FormattingApplied = true;
		}
	}


	/// <summary>"Copy DROP to Editor" or "Copy REBUILD to Editor" clicked: the statement for the selected index is inserted into
	///          the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonStatement_Click(object? sender, EventArgs e)
	{
		if(_GetIndexStatement() is string statement) { _Context.CopyToEditor?.Invoke(statement); }
	}
}
