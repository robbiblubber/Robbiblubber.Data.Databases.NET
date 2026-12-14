namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Statistics…" of a MongoDB database (<see cref="MongoDbStatistics"/>).</summary>
/// <remarks><para>The upper line sums up <c>dbStats</c>. The page "Collections" lists the collections, the largest first, with
///          their documents and sizes; "Indexes" lists the indexes with their sizes and how often they have been used. Indexes
///          that have not been used are shown in the error color, and so are collections whose statistics could not be read.
///          Double-clicking a collection shows its indexes.</para>
///          <para>The window is not modal; Refresh (F5) reads the statistics again.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _StatisticsWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Database.</summary>
	private readonly string _Database;

	/// <summary>Summary of the database.</summary>
	private readonly Label _LabelSummary = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };

	/// <summary>Pages.</summary>
	private readonly TabControl _Tabs = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Page of the collections.</summary>
	private readonly TabPage _PageCollections = new() { Padding = new Padding(6) };

	/// <summary>Page of the indexes.</summary>
	private readonly TabPage _PageIndexes = new() { Padding = new Padding(6) };

	/// <summary>Collections.</summary>
	private readonly DataGridView _GridCollections = _MongoDbWindows._CreateGrid();

	/// <summary>Indexes.</summary>
	private readonly DataGridView _GridIndexes = _MongoDbWindows._CreateGrid();

	/// <summary>Status line.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Refresh" button.</summary>
	private readonly Button _ButtonRefresh;

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose;

	/// <summary>Cancels reading when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Current snapshot, NULL before the first one has been read.</summary>
	private MongoDbStatistics? _Statistics;

	/// <summary>Determines if the statistics are being read.</summary>
	private bool _Reading;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	internal _StatisticsWindow(ICatalog catalog, string database, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Database = database;

		Name = "MongoDbStatistics";
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(1000, 560);
		MinimumSize = new Size(600, 360);
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		KeyPreview = true;
		Text = "mongodb:statistics.title".LookUp("Statistics: $name", ("name", database));

		_PageCollections.Text = "mongodb:statistics.collections".LookUp("Collections");
		_PageIndexes.Text = "mongodb:statistics.indexes".LookUp("Indexes");
		_ButtonRefresh = _MongoDbWindows._CreateButton("mongodb:activity.refresh".LookUp("&Refresh"));
		_ButtonClose = _MongoDbWindows._CreateButton("mongodb:activity.close".LookUp("Close"));
		_ButtonClose.DialogResult = DialogResult.Cancel;

		_MongoDbWindows._FillColumn(_MongoDbWindows._AddColumn(_GridCollections, "name", "mongodb:statistics.col.name", "Name", typeof(string), 160));
		_MongoDbWindows._AddColumn(_GridCollections, "kind", "mongodb:statistics.col.kind", "Type", typeof(string), 110);
		_MongoDbWindows._AddColumn(_GridCollections, "count", "mongodb:statistics.col.count", "Documents", typeof(long), 85);
		_MongoDbWindows._AddColumn(_GridCollections, "size", "mongodb:statistics.col.data", "Data", typeof(_MongoDbWindows._Size), 80);
		_MongoDbWindows._AddColumn(_GridCollections, "average", "mongodb:statistics.col.average", "Per document", typeof(_MongoDbWindows._Size), 85);
		_MongoDbWindows._AddColumn(_GridCollections, "storage", "mongodb:statistics.col.storage", "Storage", typeof(_MongoDbWindows._Size), 80);
		_MongoDbWindows._AddColumn(_GridCollections, "free", "mongodb:statistics.col.free", "Free", typeof(_MongoDbWindows._Size), 70);
		_MongoDbWindows._AddColumn(_GridCollections, "indexes", "mongodb:statistics.col.indexes", "Indexes", typeof(int), 60);
		_MongoDbWindows._AddColumn(_GridCollections, "indexsize", "mongodb:statistics.col.indexsize", "Index size", typeof(_MongoDbWindows._Size), 80);
		_MongoDbWindows._AddColumn(_GridCollections, "total", "mongodb:statistics.col.total", "Total", typeof(_MongoDbWindows._Size), 80);
		_MongoDbWindows._AddColumn(_GridCollections, "shards", "mongodb:statistics.col.shards", "Shards", typeof(string), 80);

		_MongoDbWindows._AddColumn(_GridIndexes, "collection", "mongodb:statistics.col.collection", "Collection", typeof(string), 140);
		_MongoDbWindows._AddColumn(_GridIndexes, "name", "mongodb:statistics.col.name", "Name", typeof(string), 140);
		_MongoDbWindows._FillColumn(_MongoDbWindows._AddColumn(_GridIndexes, "keys", "mongodb:statistics.col.keys", "Keys", typeof(string), 180));
		_MongoDbWindows._AddColumn(_GridIndexes, "size", "mongodb:statistics.col.size", "Size", typeof(_MongoDbWindows._Size), 80);
		_MongoDbWindows._AddColumn(_GridIndexes, "accesses", "mongodb:statistics.col.accesses", "Used", typeof(long), 70);
		_MongoDbWindows._AddColumn(_GridIndexes, "since", "mongodb:statistics.col.since", "Since", typeof(DateTime), 130);
		_GridIndexes.Columns["since"]!.DefaultCellStyle.Format = "g";
		_GridIndexes.MultiSelect = true;

		_GridCollections.CellFormatting += _MongoDbWindows._Grid_CellFormatting;
		_GridIndexes.CellFormatting += _MongoDbWindows._Grid_CellFormatting;
		_GridCollections.CellDoubleClick += _GridCollections_CellDoubleClick;
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_ButtonClose.Click += (s, e) => Close();

		_PageCollections.Controls.Add(_GridCollections);
		_PageIndexes.Controls.Add(_GridIndexes);
		_Tabs.TabPages.AddRange([_PageCollections, _PageIndexes]);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 2; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonRefresh, 1, 0);
		buttons.Controls.Add(_ButtonClose, 2, 0);
		ListCommands.Attach(_GridCollections, _ButtonRefresh);
		ListCommands.Attach(_GridIndexes, _ButtonRefresh);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(_LabelSummary, 0, 0);
		layout.Controls.Add(_Tabs, 0, 1);
		layout.Controls.Add(buttons, 0, 2);
		Controls.Add(layout);

		CancelButton = _ButtonClose;
		context.ConfigureDialog?.Invoke(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the window.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window.</returns>
	internal static _StatisticsWindow _Show(MongoDbDatabaseItem database, CatalogCommandContext context)
	{
		_StatisticsWindow rval = new(database.Catalog, database.Name, context);
		if(context.Owner is Form owner) { rval.Show(owner); } else { rval.Show(); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current snapshot, for tests.</summary>
	internal MongoDbStatistics? _Snapshot
	{
		get { return _Statistics; }
	}


	/// <summary>Gets the grid of the collections, for tests.</summary>
	internal DataGridView _Collections
	{
		get { return _GridCollections; }
	}


	/// <summary>Gets the grid of the indexes, for tests.</summary>
	internal DataGridView _Indexes
	{
		get { return _GridIndexes; }
	}


	/// <summary>Gets the summary, for tests.</summary>
	internal string _Summary
	{
		get { return _LabelSummary.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics again.</summary>
	/// <returns>Returns TRUE if they have been read, otherwise FALSE.</returns>
	internal async Task<bool> _RefreshAsync()
	{
		if(_Reading || IsDisposed) { return false; }

		_Reading = true;
		_ButtonRefresh.Enabled = false;
		try
		{
			MongoDbStatistics statistics = await MongoDbStatistics.LoadAsync(_Catalog, _Database, _Closing.Token);
			if(IsDisposed) { return false; }

			_Statistics = statistics;
			_Fill();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = "mongodb:statistics.status".LookUp("$collections collections, $indexes indexes, $unused unused · $time",
																   ("collections", statistics.Collections.Count.ToString(CultureInfo.CurrentCulture)),
																   ("indexes", statistics.Indexes.Count.ToString(CultureInfo.CurrentCulture)),
																   ("unused", statistics.UnusedCount.ToString(CultureInfo.CurrentCulture)),
																   ("time", statistics.Time.ToString("T", CultureInfo.CurrentCulture)));
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = "mongodb:statistics.failed".LookUp("The statistics could not be read: $message", ("message", ex.Message));
			return false;
		}
		finally
		{
			_Reading = false;
			if(!IsDisposed) { _ButtonRefresh.Enabled = true; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the summary and the lists from the snapshot.</summary>
	private void _Fill()
	{
		MongoDbStatistics s = _Statistics!;
		List<string> parts =
		[
			"mongodb:statistics.documents".LookUp("$count documents", ("count", s.DocumentCount.ToString("N0", CultureInfo.CurrentCulture))),
			"mongodb:statistics.data".LookUp("data $size", ("size", MongoDbStatistics.FormatSize(s.DataSize))),
			"mongodb:statistics.storagesum".LookUp("storage $size", ("size", MongoDbStatistics.FormatSize(s.StorageSize))),
			"mongodb:statistics.indexsum".LookUp("indexes $size", ("size", MongoDbStatistics.FormatSize(s.IndexSize))),
			"mongodb:statistics.totalsum".LookUp("total $size", ("size", MongoDbStatistics.FormatSize(s.TotalSize)))
		];
		if((s.FileSystemUsed is long used) && (s.FileSystemTotal is long total) && (total > 0))
		{
			parts.Add("mongodb:statistics.disk".LookUp("disk $used of $total", ("used", MongoDbStatistics.FormatSize(used)), ("total", MongoDbStatistics.FormatSize(total))));
		}
		_LabelSummary.Text = string.Join(" · ", parts);

		_GridCollections.Rows.Clear();
		foreach(MongoDbCollectionStatistics i in s.Collections)
		{
			object?[] values = [i.Name, i.Kind.Text, i.Count, new _MongoDbWindows._Size(i.Size), new _MongoDbWindows._Size(i.AverageSize), new _MongoDbWindows._Size(i.StorageSize),
								new _MongoDbWindows._Size(i.FreeStorageSize), i.IndexCount, new _MongoDbWindows._Size(i.IndexSize), new _MongoDbWindows._Size(i.TotalSize),
								string.Join(", ", i.Shards)];
			int n = _GridCollections.Rows.Add(values!);
			DataGridViewRow row = _GridCollections.Rows[n];
			row.Tag = i;
			if(i.Error is not null)
			{
				row.DefaultCellStyle.ForeColor = _ErrorColor;
				row.Cells[0].ToolTipText = i.Error;
			}
		}
		_MongoDbWindows._Sort(_GridCollections);

		_GridIndexes.Rows.Clear();
		foreach(MongoDbIndexStatistics i in s.Indexes)
		{
			object?[] values = [i.Collection, i.Name, i.Keys, ((i.Size is long size) ? new _MongoDbWindows._Size(size) : null), i.Accesses, i.Since];
			int n = _GridIndexes.Rows.Add(values!);
			_GridIndexes.Rows[n].Tag = i;
			if(i.IsUnused) { _GridIndexes.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_MongoDbWindows._Sort(_GridIndexes);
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

	/// <summary>Shows the indexes of a collection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridCollections_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
	{
		if((e.RowIndex < 0) || (_GridCollections.Rows[e.RowIndex].Tag is not MongoDbCollectionStatistics c)) { return; }

		_Tabs.SelectedTab = _PageIndexes;
		_GridIndexes.ClearSelection();
		DataGridViewRow? first = null;
		foreach(DataGridViewRow i in _GridIndexes.Rows)
		{
			if((i.Tag as MongoDbIndexStatistics)?.Collection != c.Name) { continue; }

			i.Selected = true;
			first ??= i;
		}
		if(first is not null) { _GridIndexes.FirstDisplayedScrollingRowIndex = first.Index; }
	}
}
