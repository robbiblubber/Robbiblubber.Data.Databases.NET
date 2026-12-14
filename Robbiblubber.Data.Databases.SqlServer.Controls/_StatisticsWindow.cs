namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Statistics…" of a SQL Server database or schema: the sizes of the tables and
///          indexes, the statistics of the query optimizer, the use and the fragmentation of the indexes
///          (<see cref="SqlServerStatistics"/>).</summary>
/// <remarks><para>The window is not modal, so queries can be run in the SQL windows while it is open; it closes with the window
///          that has opened it. It reads the statistics when it is shown and with Refresh (F5); the selection and the sorting are
///          kept.</para>
///          <para>The page "Tables" shows the tables, the largest first; tables with outdated statistics are shown in the error
///          color, and "Update Statistics" updates those of the selected table. The page "Indexes" shows the indexes; indexes
///          that have not been read since the start of the server and that do not belong to a constraint, disabled indexes and
///          fragmented ones are shown in the error color. "Reorganize" reorganizes the selected index, "Rebuild…" rebuilds it
///          after a confirmation, since that may lock the table; "Copy DROP to Editor" inserts the statement that drops it into
///          the editor. "Only problems" shows only those tables and indexes; "Fragmentation" reads the fragmentation of the
///          indexes, which reads the upper levels of all indexes of the database.</para>
///          <para>The use of the indexes needs the permission <c>VIEW SERVER STATE</c>, the fragmentation
///          <c>VIEW DATABASE STATE</c>; without them, the window leaves them out and says so.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _StatisticsWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if only problems are shown; kept for the session of the application.</summary>
	private static bool _LastProblems = false;

	/// <summary>Determines if the fragmentation is read; kept for the session of the application.</summary>
	private static bool _LastFragmentation = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Database, NULL for the database of the connection.</summary>
	private readonly string? _Database;

	/// <summary>Schema, NULL for all schemas.</summary>
	private readonly string? _Schema;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Show only problems.</summary>
	private readonly CheckBox _CheckProblems = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Read the fragmentation.</summary>
	private readonly CheckBox _CheckFragmentation = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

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

	/// <summary>"Update Statistics" button.</summary>
	private readonly Button _ButtonUpdate = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Reorganize" button.</summary>
	private readonly Button _ButtonReorganize = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Rebuild" button.</summary>
	private readonly Button _ButtonRebuild = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Copy DROP to Editor" button.</summary>
	private readonly Button _ButtonStatement = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true,
												   Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Cancels reading when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Current snapshot, NULL before the first one has been read.</summary>
	private SqlServerStatistics? _Statistics;

	/// <summary>Determines if the statistics are being read, or if tables or indexes are being maintained.</summary>
	private bool _Busy;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="name">Name of the database or schema.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema, NULL for all schemas.</param>
	/// <param name="context">Context of the command.</param>
	internal _StatisticsWindow(ICatalog catalog, string name, string? database, string? schema, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Database = database;
		_Schema = schema;
		_Context = context;

		Name = "SqlServerStatistics";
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
		Text = "sqlserver:statistics.title".LookUp("Statistics: $name", ("name", name));

		_CheckProblems.Text = "sqlserver:statistics.problems".LookUp("Only &problems");
		_ButtonRefresh.Text = "sqlserver:statistics.refresh".LookUp("&Refresh");
		_PageTables.Text = "sqlserver:statistics.tables".LookUp("Tables");
		_PageIndexes.Text = "sqlserver:statistics.indexes".LookUp("Indexes");
		_CheckFragmentation.Text = "sqlserver:statistics.fragmentation".LookUp("&Fragmentation");
		_ButtonUpdate.Text = "sqlserver:statistics.update".LookUp("&Update Statistics");
		_ButtonReorganize.Text = "sqlserver:statistics.reorganize".LookUp("Re&organize");
		_ButtonRebuild.Text = "sqlserver:statistics.rebuild".LookUp("Re&build…");
		_ButtonStatement.Text = "sqlserver:statistics.drop".LookUp("Copy &DROP to Editor");
		_ButtonClose.Text = "sqlserver:statistics.close".LookUp("Close");
		_CheckProblems.Checked = _LastProblems;
		_CheckFragmentation.Checked = _LastFragmentation;

		_AddColumn(_GridTables, "schema", "sqlserver:statistics.col.schema", "Schema", typeof(string), 90);
		_FillColumn(_AddColumn(_GridTables, "table", "sqlserver:statistics.col.table", "Table", typeof(string), 160));
		_AddColumn(_GridTables, "total", "sqlserver:statistics.col.total", "Total size", typeof(long), 80, true);
		_AddColumn(_GridTables, "size", "sqlserver:statistics.col.tablesize", "Table size", typeof(long), 80, true);
		_AddColumn(_GridTables, "lobsize", "sqlserver:statistics.col.lobsize", "LOB size", typeof(long), 80, true);
		_AddColumn(_GridTables, "indexsize", "sqlserver:statistics.col.indexsize", "Index size", typeof(long), 80, true);
		_AddColumn(_GridTables, "rows", "sqlserver:statistics.col.rows", "Rows", typeof(long), 80);
		_AddColumn(_GridTables, "statistics", "sqlserver:statistics.col.statistics", "Statistics", typeof(long), 65);
		_AddColumn(_GridTables, "stale", "sqlserver:statistics.col.stale", "Outdated", typeof(long), 65);
		_AddColumn(_GridTables, "modified", "sqlserver:statistics.col.modified", "Changed since update", typeof(long), 90);
		_AddColumn(_GridTables, "updated", "sqlserver:statistics.col.updated", "Oldest update", typeof(DateTime), 120);
		_AddColumn(_GridTables, "note", "sqlserver:statistics.col.note", "Note", typeof(string), 140);

		_AddColumn(_GridIndexes, "schema", "sqlserver:statistics.col.schema", "Schema", typeof(string), 90);
		_AddColumn(_GridIndexes, "table", "sqlserver:statistics.col.table", "Table", typeof(string), 140);
		_FillColumn(_AddColumn(_GridIndexes, "index", "sqlserver:statistics.col.index", "Index", typeof(string), 180));
		_AddColumn(_GridIndexes, "type", "sqlserver:statistics.col.type", "Type", typeof(string), 110);
		_AddColumn(_GridIndexes, "size", "sqlserver:statistics.col.size", "Size", typeof(long), 80, true);
		_AddColumn(_GridIndexes, "rows", "sqlserver:statistics.col.rows", "Rows", typeof(long), 80);
		_AddColumn(_GridIndexes, "fragmentation", "sqlserver:statistics.col.fragmentation", "Fragmentation", typeof(double), 85);
		_AddColumn(_GridIndexes, "pages", "sqlserver:statistics.col.pages", "Pages", typeof(long), 70);
		_AddColumn(_GridIndexes, "seeks", "sqlserver:statistics.col.seeks", "Seeks", typeof(long), 65);
		_AddColumn(_GridIndexes, "scans", "sqlserver:statistics.col.scans", "Scans", typeof(long), 65);
		_AddColumn(_GridIndexes, "lookups", "sqlserver:statistics.col.lookups", "Lookups", typeof(long), 65);
		_AddColumn(_GridIndexes, "updates", "sqlserver:statistics.col.updates", "Updates", typeof(long), 65);
		_AddColumn(_GridIndexes, "lastused", "sqlserver:statistics.col.lastused", "Last used", typeof(DateTime), 120);
		_AddColumn(_GridIndexes, "note", "sqlserver:statistics.col.note", "Note", typeof(string), 160);

		_CheckProblems.CheckedChanged += (s, e) => _Fill();
		_CheckFragmentation.CheckedChanged += async (s, e) => await _RefreshAsync();
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridTables.CellFormatting += _Grid_CellFormatting;
		_GridIndexes.CellFormatting += _Grid_CellFormatting;
		_GridTables.SelectionChanged += (s, e) => _UpdateButtons();
		_GridIndexes.SelectionChanged += (s, e) => _UpdateButtons();
		_Tabs.SelectedIndexChanged += (s, e) => _UpdateButtons();
		_ButtonUpdate.Click += async (s, e) => await _UpdateStatisticsAsync();
		_ButtonReorganize.Click += async (s, e) => await _ReorganizeAsync();
		_ButtonRebuild.Click += async (s, e) => await _RebuildAsync();
		_ButtonStatement.Click += _ButtonStatement_Click;
		_ButtonClose.Click += (s, e) => Close();

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		options.Controls.AddRange([_CheckProblems, _CheckFragmentation, _ButtonRefresh]);

		_PageTables.Controls.Add(_GridTables);
		_PageIndexes.Controls.Add(_GridIndexes);
		_Tabs.TabPages.AddRange([_PageTables, _PageIndexes]);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 6, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 5; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonUpdate, 1, 0);
		buttons.Controls.Add(_ButtonReorganize, 2, 0);
		buttons.Controls.Add(_ButtonRebuild, 3, 0);
		buttons.Controls.Add(_ButtonStatement, 4, 0);
		buttons.Controls.Add(_ButtonClose, 5, 0);
		ListCommands.Attach(_GridTables, _ButtonUpdate, _ButtonReorganize, _ButtonRebuild, _ButtonStatement, _ButtonRefresh);
		ListCommands.Attach(_GridIndexes, _ButtonUpdate, _ButtonReorganize, _ButtonRebuild, _ButtonStatement, _ButtonRefresh);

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
		_StatisticsWindow rval = item switch
		{
			SqlServerSchemaItem schema => new(item.Catalog, (schema.Database.IsHome ? item.Name : (schema.Database.Name + "." + item.Name)), (schema.Database.IsHome ? null : schema.Database.Name), item.Name, context),
			SqlServerDatabaseItem database => new(item.Catalog, item.Name, (database.IsHome ? null : database.Name), null, context),
			_ => throw new ArgumentException("The item is no database or schema of SQL Server.", nameof(item))
		};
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


	/// <summary>Gets the note of a table.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the note: outdated statistics, statistics that are not updated automatically, heap, partitioned,
	///          memory-optimized or temporal; empty for none.</returns>
	internal static string _GetNote(SqlServerTableStatistics table)
	{
		List<string> rval = [];
		if(table.NeedsStatistics) { rval.Add("sqlserver:statistics.note.stale".LookUp("outdated statistics")); }
		if(table.NoRecomputeCount > 0) { rval.Add("sqlserver:statistics.note.norecompute".LookUp("NORECOMPUTE")); }
		if(table.IsMemoryOptimized) { rval.Add("sqlserver:statistics.note.memory".LookUp("memory-optimized")); }
		else if(table.IsHeap) { rval.Add("sqlserver:statistics.note.heap".LookUp("heap")); }
		if(table.IsPartitioned)
		{
			rval.Add("sqlserver:statistics.note.partitioned".LookUp("$count partitions", ("count", table.Partitions.ToString(CultureInfo.CurrentCulture))));
		}
		if(table.IsTemporal) { rval.Add("sqlserver:statistics.note.temporal".LookUp("temporal")); }
		return string.Join(", ", rval);
	}


	/// <summary>Gets the note of an index.</summary>
	/// <param name="index">Index.</param>
	/// <returns>Returns the note: primary key, unique constraint, unique, filtered, disabled, unused, rebuild or reorganize
	///          recommended; empty for none.</returns>
	internal static string _GetNote(SqlServerIndexStatistics index)
	{
		List<string> rval = [];
		if(index.IsPrimary) { rval.Add("sqlserver:statistics.note.primary".LookUp("primary key")); }
		else if(index.IsUniqueConstraint) { rval.Add("sqlserver:statistics.note.constraint".LookUp("unique constraint")); }
		else if(index.IsUnique) { rval.Add("sqlserver:statistics.note.unique".LookUp("unique")); }
		if(index.IsFiltered) { rval.Add("sqlserver:statistics.note.filtered".LookUp("filtered")); }
		if(index.IsDisabled) { rval.Add("sqlserver:statistics.note.disabled".LookUp("disabled")); }
		if(index.IsUnused) { rval.Add("sqlserver:statistics.note.unused".LookUp("not read since the start of the server")); }
		if(index.NeedsRebuild && (!index.IsDisabled)) { rval.Add("sqlserver:statistics.note.rebuild".LookUp("rebuild recommended")); }
		if(index.NeedsReorganize) { rval.Add("sqlserver:statistics.note.reorganize".LookUp("reorganize recommended")); }
		return string.Join(", ", rval);
	}


	/// <summary>Gets the key of a table or index, by which it is selected again.</summary>
	/// <param name="value">Table or index statistics.</param>
	/// <returns>Returns the qualified name, NULL for none.</returns>
	private static string? _Key(object? value)
	{
		return ((value as SqlServerTableStatistics)?.QualifiedName ?? (value as SqlServerIndexStatistics)?.QualifiedName);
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
	internal SqlServerStatistics? _Snapshot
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


	/// <summary>Gets the check box "Fragmentation".</summary>
	internal CheckBox _Fragmentation
	{
		get { return _CheckFragmentation; }
	}


	/// <summary>Gets the text of the status line.</summary>
	internal string _Status
	{
		get { return _LabelStatus.Text; }
	}


	/// <summary>Gets or sets if confirmations and messages are shown; tests turn them off and confirm everything.</summary>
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
			SqlServerStatistics statistics = await SqlServerStatistics.LoadAsync(_Catalog, _Database, _Schema, _CheckFragmentation.Checked, _Closing.Token);
			if(IsDisposed) { return false; }

			_Statistics = statistics;
			_Fill();
			_LabelStatus.ForeColor = ForeColor;
			string size = ((statistics.DataSize is long data)
						   ? "sqlserver:statistics.database".LookUp("Data $data, log $log", ("data", SqlServerStatistics.FormatSize(data)), ("log", SqlServerStatistics.FormatSize(statistics.LogSize ?? 0)))
						   : "sqlserver:statistics.objects".LookUp("Objects $size", ("size", SqlServerStatistics.FormatSize(statistics.TotalSize))));
			_LabelStatus.Text = "sqlserver:statistics.status".LookUp("$size · $stale tables with outdated statistics, $unused unused indexes, $maintain indexes to maintain · $time",
																	 ("size", size), ("stale", statistics.StaleCount.ToString(CultureInfo.CurrentCulture)),
																	 ("unused", statistics.UnusedCount.ToString(CultureInfo.CurrentCulture)),
																	 ("maintain", statistics.MaintenanceCount.ToString(CultureInfo.CurrentCulture)),
																	 ("time", statistics.Time.ToString("T", CultureInfo.CurrentCulture)));
			if(statistics.ServerStart is DateTime start)
			{
				_LabelStatus.Text += (" · " + "sqlserver:statistics.since".LookUp("use since $time", ("time", start.ToString("g", CultureInfo.CurrentCulture))));
			}
			if(!statistics.IsUsageKnown) { _LabelStatus.Text += (" · " + "sqlserver:statistics.nousage".LookUp("the use of the indexes needs VIEW SERVER STATE")); }
			if(_CheckFragmentation.Checked && (!statistics.IsFragmentationKnown))
			{
				_LabelStatus.Text += (" · " + "sqlserver:statistics.nofragmentation".LookUp("the fragmentation needs VIEW DATABASE STATE"));
			}
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = "sqlserver:statistics.failed".LookUp("The statistics could not be read: $message", ("message", ex.Message));
			return false;
		}
		finally
		{
			_Busy = false;
			if(!IsDisposed) { _UpdateButtons(); }
		}
	}


	/// <summary>Updates the statistics of the selected table and reads the statistics again.</summary>
	/// <returns>Returns TRUE if the statistics have been updated, FALSE if no table is selected or updating has failed.</returns>
	internal async Task<bool> _UpdateStatisticsAsync()
	{
		if(_GridTables.CurrentRow?.Tag is not SqlServerTableStatistics table) { return false; }

		return await _MaintainAsync("sqlserver:statistics.updating".LookUp("Updating the statistics of $name…", ("name", table.QualifiedName)),
									() => SqlServerStatistics.UpdateStatisticsAsync(_Catalog, _Database, table, _Closing.Token));
	}


	/// <summary>Reorganizes the selected index and reads the statistics again.</summary>
	/// <returns>Returns TRUE if the index has been reorganized, FALSE if no index that can be reorganized is selected or
	///          reorganizing has failed.</returns>
	internal async Task<bool> _ReorganizeAsync()
	{
		if(_GridIndexes.CurrentRow?.Tag is not SqlServerIndexStatistics { CanMaintain: true, IsDisabled: false } index) { return false; }

		return await _MaintainAsync("sqlserver:statistics.reorganizing".LookUp("Reorganizing $name…", ("name", index.QualifiedName)),
									() => SqlServerStatistics.ReorganizeAsync(_Catalog, _Database, index, _Closing.Token));
	}


	/// <summary>Rebuilds the selected index after a confirmation and reads the statistics again.</summary>
	/// <returns>Returns TRUE if the index has been rebuilt, FALSE if no index that can be rebuilt is selected, if it has been
	///          cancelled or rebuilding has failed.</returns>
	internal async Task<bool> _RebuildAsync()
	{
		if(_GridIndexes.CurrentRow?.Tag is not SqlServerIndexStatistics { CanMaintain: true } index) { return false; }

		if(_ShowMessages)
		{
			string text = "sqlserver:statistics.rebuildask".LookUp("Rebuild the index $name? Without online rebuilds (Enterprise and Developer edition, Azure), the table is locked until it has been rebuilt.",
																   ("name", index.QualifiedName));
			if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { return false; }
		}
		return await _MaintainAsync("sqlserver:statistics.rebuilding".LookUp("Rebuilding $name…", ("name", index.QualifiedName)),
									() => SqlServerStatistics.RebuildAsync(_Catalog, _Database, index, _Closing.Token));
	}


	/// <summary>Gets the statement that drops the selected index.</summary>
	/// <returns>Returns the statement, NULL if no index is selected or the index belongs to a constraint.</returns>
	internal string? _GetIndexStatement()
	{
		if(_GridIndexes.CurrentRow?.Tag is not SqlServerIndexStatistics index) { return null; }

		return ((SqlServerStatistics.GetDropStatement(index) is string drop) ? (drop + ";\n") : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maintains a table or an index and reads the statistics again.</summary>
	/// <param name="status">Text of the status line meanwhile.</param>
	/// <param name="maintain">Function that maintains the table or index.</param>
	/// <returns>Returns TRUE if it has been maintained, otherwise returns FALSE.</returns>
	private async Task<bool> _MaintainAsync(string status, Func<Task> maintain)
	{
		if(_Busy) { return false; }

		string? error = null;
		_Busy = true;
		_UpdateButtons();
		_LabelStatus.ForeColor = ForeColor;
		_LabelStatus.Text = status;
		try
		{
			await maintain();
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
		foreach(SqlServerTableStatistics i in _Statistics.Tables.Where(m => (!problems) || m.NeedsStatistics).OrderByDescending(m => m.TotalSize ?? 0))
		{
			object?[] values = [i.Schema, i.Name, i.TotalSize, i.TableSize, i.LobSize, i.IndexSize, i.Rows, (long) i.StatisticsCount, (long) i.StaleCount, i.Modified, i.LastUpdated, _GetNote(i)];
			int n = _GridTables.Rows.Add(values!);
			_GridTables.Rows[n].Tag = i;
			if(i.NeedsStatistics) { _GridTables.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_Sort(_GridTables);
		_Select(_GridTables, table);

		_GridIndexes.Rows.Clear();
		foreach(SqlServerIndexStatistics i in _Statistics.Indexes.Where(m => (!problems) || m.HasProblem))
		{
			object?[] values = [i.Schema, i.Table, i.Name, i.IndexType, i.Size, i.Rows, i.Fragmentation, i.Pages, i.Seeks, i.Scans, i.Lookups, i.Updates, i.LastUsed, _GetNote(i)];
			int n = _GridIndexes.Rows.Add(values!);
			_GridIndexes.Rows[n].Tag = i;
			if(i.HasProblem) { _GridIndexes.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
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
		_ButtonUpdate.Visible = tables;
		_ButtonUpdate.Enabled = ((!_Busy) && (_GridTables.CurrentRow?.Tag is SqlServerTableStatistics));
		_ButtonReorganize.Visible = (!tables);
		_ButtonReorganize.Enabled = ((!_Busy) && (_GridIndexes.CurrentRow?.Tag is SqlServerIndexStatistics { CanMaintain: true, IsDisabled: false }));
		_ButtonRebuild.Visible = (!tables);
		_ButtonRebuild.Enabled = ((!_Busy) && (_GridIndexes.CurrentRow?.Tag is SqlServerIndexStatistics { CanMaintain: true }));
		_ButtonStatement.Visible = ((!tables) && (_Context.CopyToEditor is not null));
		_ButtonStatement.Enabled = (statement is not null);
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
		_LastFragmentation = _CheckFragmentation.Checked;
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

	/// <summary>Cell formatting: sizes, percentages and times are formatted.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
	{
		if((sender is not DataGridView grid) || (e.ColumnIndex < 0)) { return; }

		if((e.Value is long size) && ((grid.Columns[e.ColumnIndex].Tag as string) == "size"))
		{
			e.Value = SqlServerStatistics.FormatSize(size);
			e.FormattingApplied = true;
		}
		else if(e.Value is double percent)
		{
			e.Value = (percent.ToString("0.0", CultureInfo.CurrentCulture) + " %");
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
	private void _ButtonStatement_Click(object? sender, EventArgs e)
	{
		if(_GetIndexStatement() is string statement) { _Context.CopyToEditor?.Invoke(statement); }
	}
}
