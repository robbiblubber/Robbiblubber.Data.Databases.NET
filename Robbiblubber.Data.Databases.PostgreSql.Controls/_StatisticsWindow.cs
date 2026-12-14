namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Statistics…" of a PostgreSQL database or schema: the sizes and the use of the tables
///          and indexes (<see cref="PostgreSqlStatistics"/>).</summary>
/// <remarks><para>The window is not modal, so queries can be run in the SQL windows while it is open; it closes with the window
///          that has opened it. It reads the statistics when it is shown and with Refresh (F5); the selection and the sorting are
///          kept.</para>
///          <para>The page "Tables" shows the tables, the largest first; tables with more dead rows than autovacuum allows are
///          shown in the error color, and "Vacuum Analyze" vacuums the selected table. The page "Indexes" shows the indexes;
///          indexes that have never been scanned and do not enforce uniqueness are shown in the error color, and "Copy DROP to
///          Editor" inserts the statement that drops the selected index into the editor. "Only problems" shows only those tables
///          and indexes.</para></remarks>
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

	/// <summary>Schema, NULL for all user schemas.</summary>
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

	/// <summary>"Vacuum Analyze" button.</summary>
	private readonly Button _ButtonVacuum = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Copy DROP to Editor" button.</summary>
	private readonly Button _ButtonDrop = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true,
												   Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Cancels reading when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Current snapshot, NULL before the first one has been read.</summary>
	private PostgreSqlStatistics? _Statistics;

	/// <summary>Determines if the statistics are being read or a table is being vacuumed.</summary>
	private bool _Busy;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="name">Name of the database or schema.</param>
	/// <param name="schema">Schema, NULL for all user schemas.</param>
	/// <param name="context">Context of the command.</param>
	internal _StatisticsWindow(ICatalog catalog, string name, string? schema, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Schema = schema;
		_Context = context;

		Name = "PostgreSqlStatistics";
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(1040, 600);
		MinimumSize = new Size(640, 400);
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		KeyPreview = true;
		Text = "postgresql:statistics.title".LookUp("Statistics: $name", ("name", name));

		_CheckProblems.Text = "postgresql:statistics.problems".LookUp("Only &problems");
		_ButtonRefresh.Text = "postgresql:statistics.refresh".LookUp("&Refresh");
		_PageTables.Text = "postgresql:statistics.tables".LookUp("Tables");
		_PageIndexes.Text = "postgresql:statistics.indexes".LookUp("Indexes");
		_ButtonVacuum.Text = "postgresql:statistics.vacuum".LookUp("&Vacuum Analyze");
		_ButtonDrop.Text = "postgresql:statistics.drop".LookUp("Copy &DROP to Editor");
		_ButtonClose.Text = "postgresql:statistics.close".LookUp("Close");
		_CheckProblems.Checked = _LastProblems;

		_AddColumn(_GridTables, "schema", "postgresql:statistics.col.schema", "Schema", typeof(string), 100);
		_FillColumn(_AddColumn(_GridTables, "table", "postgresql:statistics.col.table", "Table", typeof(string), 160));
		_AddColumn(_GridTables, "total", "postgresql:statistics.col.total", "Total size", typeof(long), 80, true);
		_AddColumn(_GridTables, "size", "postgresql:statistics.col.tablesize", "Table size", typeof(long), 80, true);
		_AddColumn(_GridTables, "indexsize", "postgresql:statistics.col.indexsize", "Index size", typeof(long), 80, true);
		_AddColumn(_GridTables, "rows", "postgresql:statistics.col.rows", "Rows", typeof(long), 80);
		_AddColumn(_GridTables, "dead", "postgresql:statistics.col.dead", "Dead rows", typeof(long), 80);
		_AddColumn(_GridTables, "deadratio", "postgresql:statistics.col.deadratio", "Dead %", typeof(double), 60);
		_AddColumn(_GridTables, "seqscans", "postgresql:statistics.col.seqscans", "Seq. scans", typeof(long), 80);
		_AddColumn(_GridTables, "idxscans", "postgresql:statistics.col.idxscans", "Index scans", typeof(long), 80);
		_AddColumn(_GridTables, "modified", "postgresql:statistics.col.modified", "Changed since analyze", typeof(long), 90);
		_AddColumn(_GridTables, "vacuum", "postgresql:statistics.col.vacuum", "Last vacuum", typeof(DateTime), 120);
		_AddColumn(_GridTables, "analyze", "postgresql:statistics.col.analyze", "Last analyze", typeof(DateTime), 120);

		_AddColumn(_GridIndexes, "schema", "postgresql:statistics.col.schema", "Schema", typeof(string), 100);
		_AddColumn(_GridIndexes, "table", "postgresql:statistics.col.table", "Table", typeof(string), 140);
		_FillColumn(_AddColumn(_GridIndexes, "index", "postgresql:statistics.col.index", "Index", typeof(string), 180));
		_AddColumn(_GridIndexes, "size", "postgresql:statistics.col.size", "Size", typeof(long), 80, true);
		_AddColumn(_GridIndexes, "scans", "postgresql:statistics.col.scans", "Scans", typeof(long), 80);
		_AddColumn(_GridIndexes, "read", "postgresql:statistics.col.read", "Entries read", typeof(long), 90);
		_AddColumn(_GridIndexes, "note", "postgresql:statistics.col.note", "Note", typeof(string), 160);

		_CheckProblems.CheckedChanged += (s, e) => _Fill();
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridTables.CellFormatting += _Grid_CellFormatting;
		_GridIndexes.CellFormatting += _Grid_CellFormatting;
		_GridTables.SelectionChanged += (s, e) => _UpdateButtons();
		_GridIndexes.SelectionChanged += (s, e) => _UpdateButtons();
		_Tabs.SelectedIndexChanged += (s, e) => _UpdateButtons();
		_ButtonVacuum.Click += async (s, e) => await _VacuumAsync();
		_ButtonDrop.Click += _ButtonDrop_Click;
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
		buttons.Controls.Add(_ButtonVacuum, 1, 0);
		buttons.Controls.Add(_ButtonDrop, 2, 0);
		buttons.Controls.Add(_ButtonClose, 3, 0);
		ListCommands.Attach(_GridTables, _ButtonVacuum, _ButtonDrop, _ButtonRefresh);
		ListCommands.Attach(_GridIndexes, _ButtonVacuum, _ButtonDrop, _ButtonRefresh);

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

	/// <summary>Opens the window for a database or schema.</summary>
	/// <param name="item">Database or schema item.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window; it is shown and reads the statistics.</returns>
	internal static _StatisticsWindow _Show(ICatalogItem item, CatalogCommandContext context)
	{
		_StatisticsWindow rval = new(item.Catalog, item.Name, ((item is PostgreSqlSchemaItem) ? item.Name : null), context);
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
		if((type == typeof(long)) || (type == typeof(double))) { rval.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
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


	/// <summary>Gets the note of an index.</summary>
	/// <param name="index">Index.</param>
	/// <returns>Returns the note: primary key, unique, unused or invalid, empty for none.</returns>
	private static string _GetNote(PostgreSqlIndexStatistics index)
	{
		List<string> rval = [];
		if(index.IsPrimary) { rval.Add("postgresql:statistics.note.primary".LookUp("primary key")); }
		else if(index.IsConstraint) { rval.Add("postgresql:statistics.note.constraint".LookUp("constraint")); }
		else if(index.IsUnique) { rval.Add("postgresql:statistics.note.unique".LookUp("unique")); }
		if(index.IsUnused) { rval.Add("postgresql:statistics.note.unused".LookUp("never used")); }
		if(!index.IsValid) { rval.Add("postgresql:statistics.note.invalid".LookUp("invalid")); }
		return string.Join(", ", rval);
	}


	/// <summary>Selects a row of a grid by the object identifier of its table or index.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="oid">Object identifier, 0 for the first row.</param>
	private static void _Select(DataGridView grid, long oid)
	{
		foreach(DataGridViewRow i in grid.Rows)
		{
			long n = ((i.Tag as PostgreSqlTableStatistics)?.Oid ?? (i.Tag as PostgreSqlIndexStatistics)?.Oid ?? 0);
			if((oid != 0) && (n == oid))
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
	internal PostgreSqlStatistics? _Snapshot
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
			PostgreSqlStatistics statistics = await PostgreSqlStatistics.LoadAsync(_Catalog, _Schema, _Closing.Token);
			if(IsDisposed) { return false; }

			_Statistics = statistics;
			_Fill();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = "postgresql:statistics.status".LookUp("Database $size · $vacuum tables need a vacuum, $unused indexes never used · $time",
																	  ("size", PostgreSqlStatistics.FormatSize(statistics.DatabaseSize)),
																	  ("vacuum", statistics.VacuumCount.ToString(CultureInfo.CurrentCulture)),
																	  ("unused", statistics.UnusedCount.ToString(CultureInfo.CurrentCulture)),
																	  ("time", statistics.Time.ToString("T", CultureInfo.CurrentCulture)));
			if(statistics.StatsReset is DateTime reset)
			{
				_LabelStatus.Text += (" · " + "postgresql:statistics.reset".LookUp("counted since $time", ("time", reset.ToString("g", CultureInfo.CurrentCulture))));
			}
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = "postgresql:statistics.failed".LookUp("The statistics could not be read: $message", ("message", ex.Message));
			return false;
		}
		finally
		{
			_Busy = false;
			if(!IsDisposed) { _UpdateButtons(); }
		}
	}


	/// <summary>Vacuums and analyzes the selected table and reads the statistics again.</summary>
	/// <returns>Returns TRUE if the table has been vacuumed, FALSE if none is selected or vacuuming has failed.</returns>
	internal async Task<bool> _VacuumAsync()
	{
		if(_Busy || (_GridTables.CurrentRow?.Tag is not PostgreSqlTableStatistics table)) { return false; }

		string? error = null;
		_Busy = true;
		_UpdateButtons();
		try
		{
			await PostgreSqlStatistics.VacuumAsync(_Catalog, table, _Closing.Token);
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


	/// <summary>Gets the statement that drops the selected index.</summary>
	/// <returns>Returns the statement, NULL if no index is selected or the index belongs to a constraint.</returns>
	internal string? _GetDropStatement()
	{
		if((_GridIndexes.CurrentRow?.Tag is not PostgreSqlIndexStatistics index) || index.IsConstraint) { return null; }
		return ("DROP INDEX CONCURRENTLY " + index.QualifiedName + ";\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the lists; the selection, the sorting and the position are kept.</summary>
	private void _Fill()
	{
		if(_Statistics is null) { return; }

		bool problems = _CheckProblems.Checked;
		long table = ((_GridTables.CurrentRow?.Tag as PostgreSqlTableStatistics)?.Oid ?? 0), index = ((_GridIndexes.CurrentRow?.Tag as PostgreSqlIndexStatistics)?.Oid ?? 0);

		_GridTables.Rows.Clear();
		foreach(PostgreSqlTableStatistics i in _Statistics.Tables.Where(m => (!problems) || m.NeedsVacuum))
		{
			object?[] values = [i.Schema, i.Name, i.TotalSize, i.TableSize, i.IndexSize, i.LiveRows, i.DeadRows, i.DeadRatio, i.SeqScans, i.IndexScans, i.ModifiedSinceAnalyze,
								i.LastVacuum, i.LastAnalyze];
			int n = _GridTables.Rows.Add(values!);
			_GridTables.Rows[n].Tag = i;
			if(i.NeedsVacuum) { _GridTables.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_Sort(_GridTables);
		_Select(_GridTables, table);

		_GridIndexes.Rows.Clear();
		foreach(PostgreSqlIndexStatistics i in _Statistics.Indexes.Where(m => (!problems) || m.IsUnused || (!m.IsValid)))
		{
			int n = _GridIndexes.Rows.Add(i.Schema, i.Table, i.Name, i.Size, i.Scans, i.RowsRead, _GetNote(i));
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
		_ButtonRefresh.Enabled = (!_Busy);
		_ButtonVacuum.Visible = tables;
		_ButtonVacuum.Enabled = ((!_Busy) && (_GridTables.CurrentRow?.Tag is PostgreSqlTableStatistics { RelationKind: not "p" }));
		_ButtonDrop.Visible = ((!tables) && (_Context.CopyToEditor is not null));
		_ButtonDrop.Enabled = (_GetDropStatement() is not null);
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Cell formatting: sizes, shares and times are formatted.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
	{
		if((sender is not DataGridView grid) || (e.ColumnIndex < 0)) { return; }

		if((e.Value is long size) && ((grid.Columns[e.ColumnIndex].Tag as string) == "size"))
		{
			e.Value = PostgreSqlStatistics.FormatSize(size);
			e.FormattingApplied = true;
		}
		else if(e.Value is double ratio)
		{
			e.Value = ratio.ToString("P0", CultureInfo.CurrentCulture);
			e.FormattingApplied = true;
		}
		else if(e.Value is DateTime time)
		{
			e.Value = time.ToString("g", CultureInfo.CurrentCulture);
			e.FormattingApplied = true;
		}
	}


	/// <summary>"Copy DROP to Editor" clicked: the statement that drops the selected index is inserted into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonDrop_Click(object? sender, EventArgs e)
	{
		if(_GetDropStatement() is string statement) { _Context.CopyToEditor?.Invoke(statement); }
	}
}
