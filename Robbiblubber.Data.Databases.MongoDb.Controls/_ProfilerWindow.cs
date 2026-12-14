namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Profiler…" of a MongoDB database (<see cref="MongoDbProfiler"/>).</summary>
/// <remarks><para>The upper line holds the settings: the level (off, slow operations, all operations), the time from which an
///          operation is slow and the sample rate; Apply sets them. The list shows the newest entries of <c>system.profile</c>,
///          optionally only those slower than a time; operations that have read without an index (<c>COLLSCAN</c>) are shown in
///          the error color. The document of the selected entry is shown below the list.</para>
///          <para>"Clear…" removes the entries, "Copy Command to Editor" inserts the command of the selected entry as
///          <c>runCommand</c> into the editor. The window is not modal and reads the entries again in the chosen interval and with
///          Refresh (F5). On a <c>mongos</c>, which has no profiler, the window only says so.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ProfilerWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the interval; kept for the session of the application.</summary>
	private static int _LastInterval = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Database.</summary>
	private readonly string _Database;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Level.</summary>
	private readonly ComboBox _ComboLevel = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 2, 12, 0) };

	/// <summary>Time from which an operation is slow.</summary>
	private readonly TextBox _TextSlow = new() { Width = 60, Margin = new Padding(0, 3, 4, 0) };

	/// <summary>Sample rate.</summary>
	private readonly TextBox _TextRate = new() { Width = 50, Margin = new Padding(0, 3, 8, 0) };

	/// <summary>"Apply" button.</summary>
	private readonly Button _ButtonApply;

	/// <summary>Shortest duration of the entries that are shown.</summary>
	private readonly TextBox _TextMin = new() { Width = 60, Margin = new Padding(0, 3, 4, 0) };

	/// <summary>Interval of the automatic refresh.</summary>
	private readonly ComboBox _ComboInterval;

	/// <summary>"Refresh" button.</summary>
	private readonly Button _ButtonRefresh;

	/// <summary>Splits the entries and the document.</summary>
	private readonly SplitContainer _Split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };

	/// <summary>Entries.</summary>
	private readonly DataGridView _GridEntries = _MongoDbWindows._CreateGrid();

	/// <summary>Document of the selected entry.</summary>
	private readonly SqlEditor _Document = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true, WordWrap = false, AutoCompletion = false,
												   ParameterHelp = false, HighlightCurrentStatement = false, DetectUrls = false };

	/// <summary>Status line.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Clear" button.</summary>
	private readonly Button _ButtonClear;

	/// <summary>"Copy Command to Editor" button.</summary>
	private readonly Button _ButtonEditor;

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose;

	/// <summary>Timer of the automatic refresh.</summary>
	private readonly System.Windows.Forms.Timer _Timer = new();

	/// <summary>Cancels reading when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Settings as they have been read, NULL before.</summary>
	private MongoDbProfiler? _Profiler;

	/// <summary>Entries.</summary>
	private IReadOnlyList<MongoDbProfileEntry> _Entries = [];

	/// <summary>Determines if the window is reading or writing.</summary>
	private bool _Busy;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	internal _ProfilerWindow(ICatalog catalog, string database, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Database = database;
		_Context = context;

		Name = "MongoDbProfiler";
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(1080, 620);
		MinimumSize = new Size(640, 400);
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		KeyPreview = true;
		Text = "mongodb:profiler.title".LookUp("Profiler: $name", ("name", database));

		_ComboLevel.Items.AddRange(["mongodb:profiler.level0".LookUp("Off"), "mongodb:profiler.level1".LookUp("Slow operations"), "mongodb:profiler.level2".LookUp("All operations")]);
		_ComboInterval = _MongoDbWindows._CreateIntervals(_LastInterval);
		_ButtonApply = _MongoDbWindows._CreateButton("mongodb:profiler.apply".LookUp("&Apply"));
		_ButtonApply.Margin = new Padding(0, 0, 16, 0);
		_ButtonRefresh = _MongoDbWindows._CreateButton("mongodb:profiler.refresh".LookUp("&Refresh"));
		_ButtonRefresh.Margin = new Padding(0);
		_ButtonClear = _MongoDbWindows._CreateButton("mongodb:profiler.clear".LookUp("&Clear…"));
		_ButtonEditor = _MongoDbWindows._CreateButton("mongodb:activity.editor".LookUp("Copy Command to &Editor"));
		_ButtonClose = _MongoDbWindows._CreateButton("mongodb:activity.close".LookUp("Close"));
		_ButtonClose.DialogResult = DialogResult.Cancel;
		_TextMin.PlaceholderText = "0";

		_MongoDbWindows._AddColumn(_GridEntries, "time", "mongodb:profiler.col.time", "Time", typeof(DateTime), 130);
		_MongoDbWindows._AddColumn(_GridEntries, "op", "mongodb:activity.col.op", "Operation", typeof(string), 75);
		_MongoDbWindows._AddColumn(_GridEntries, "ns", "mongodb:activity.col.ns", "Namespace", typeof(string), 150);
		_MongoDbWindows._AddColumn(_GridEntries, "millis", "mongodb:profiler.col.millis", "ms", typeof(long), 55);
		_MongoDbWindows._AddColumn(_GridEntries, "docs", "mongodb:profiler.col.docs", "Docs examined", typeof(long), 90);
		_MongoDbWindows._AddColumn(_GridEntries, "keys", "mongodb:profiler.col.keys", "Keys examined", typeof(long), 90);
		_MongoDbWindows._AddColumn(_GridEntries, "returned", "mongodb:profiler.col.returned", "Returned", typeof(long), 70);
		_MongoDbWindows._AddColumn(_GridEntries, "plan", "mongodb:activity.col.plan", "Plan", typeof(string), 110);
		_MongoDbWindows._AddColumn(_GridEntries, "user", "mongodb:activity.col.user", "User", typeof(string), 100);
		_MongoDbWindows._AddColumn(_GridEntries, "app", "mongodb:activity.col.app", "Application", typeof(string), 100);
		_MongoDbWindows._FillColumn(_MongoDbWindows._AddColumn(_GridEntries, "command", "mongodb:activity.col.command", "Command", typeof(string), 240));
		_GridEntries.Columns["time"]!.DefaultCellStyle.Format = "G";

		_Document.Language = MongoDbLanguage.Instance;
		context.Configure(_Document);
		_Document.ReadOnly = true;

		_ButtonApply.Click += async (s, e) => await _ApplyAsync();
		_TextMin.KeyDown += _TextMin_KeyDown;
		_ComboInterval.SelectedIndexChanged += (s, e) => _UpdateTimer();
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridEntries.SelectionChanged += (s, e) => _ShowSelected();
		_GridEntries.CellFormatting += _MongoDbWindows._Grid_CellFormatting;
		_ButtonClear.Click += async (s, e) => await _ClearAsync();
		_ButtonEditor.Click += _ButtonEditor_Click;
		_ButtonClose.Click += (s, e) => Close();
		_Timer.Tick += async (s, e) => await _RefreshAsync();
		_ComboLevel.SelectedIndexChanged += (s, e) => _UpdateButtons();

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
		options.Controls.AddRange([_Label("mongodb:profiler.level".LookUp("&Level:")), _ComboLevel, _Label("mongodb:profiler.slowms".LookUp("&Slow from:")), _TextSlow,
								   _Label("ms", 12), _Label("mongodb:profiler.samplerate".LookUp("Sample &rate:")), _TextRate, _ButtonApply,
								   _Label("mongodb:profiler.min".LookUp("Show from:")), _TextMin, _Label("ms", 12),
								   _Label("mongodb:activity.interval".LookUp("Refresh e&very:")), _ComboInterval, _ButtonRefresh]);

		_Split.Panel1.Controls.Add(_GridEntries);
		_Split.Panel2.Controls.Add(_Document);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 3; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonClear, 1, 0);
		buttons.Controls.Add(_ButtonEditor, 2, 0);
		buttons.Controls.Add(_ButtonClose, 3, 0);
		ListCommands.Attach(_GridEntries, _ButtonEditor, _ButtonClear, _ButtonRefresh);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(options, 0, 0);
		layout.Controls.Add(_Split, 0, 1);
		layout.Controls.Add(buttons, 0, 2);
		Controls.Add(layout);

		CancelButton = _ButtonClose;
		_ButtonEditor.Visible = (context.CopyToEditor is not null);
		_UpdateButtons();

		context.ConfigureDialog?.Invoke(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the window.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window.</returns>
	internal static _ProfilerWindow _Show(MongoDbDatabaseItem database, CatalogCommandContext context)
	{
		_ProfilerWindow rval = new(database.Catalog, database.Name, context);
		if(context.Owner is Form owner) { rval.Show(owner); } else { rval.Show(); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a label of the options.</summary>
	/// <param name="text">Text.</param>
	/// <param name="right">Right margin.</param>
	/// <returns>Returns the label.</returns>
	private static Label _Label(string text, int right = 4)
	{
		return new() { Text = text, AutoSize = true, Margin = new Padding(0, 7, right, 0) };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings as they have been read, for tests.</summary>
	internal MongoDbProfiler? _Settings
	{
		get { return _Profiler; }
	}


	/// <summary>Gets the level, for tests.</summary>
	internal ComboBox _Level
	{
		get { return _ComboLevel; }
	}


	/// <summary>Gets the field of the slow time, for tests.</summary>
	internal TextBox _SlowBox
	{
		get { return _TextSlow; }
	}


	/// <summary>Gets the grid of the entries, for tests.</summary>
	internal DataGridView _Grid
	{
		get { return _GridEntries; }
	}


	/// <summary>Gets the status line, for tests.</summary>
	internal string _Status
	{
		get { return _LabelStatus.Text; }
	}


	/// <summary>Gets or sets if messages are shown; FALSE for tests.</summary>
	[System.ComponentModel.Browsable(false)]
	[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
	internal bool _ShowMessages
	{
		get; set;
	} = true;


	/// <summary>Gets the selected entry, NULL if none is selected.</summary>
	internal MongoDbProfileEntry? _SelectedEntry
	{
		get { return (_GridEntries.CurrentRow?.Tag as MongoDbProfileEntry); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the settings and the entries again.</summary>
	/// <returns>Returns TRUE if they have been read, otherwise FALSE.</returns>
	internal async Task<bool> _RefreshAsync()
	{
		if(_Busy || IsDisposed) { return false; }

		long min = 0;
		if((_TextMin.Text.Trim().Length > 0) && (!long.TryParse(_TextMin.Text.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out min)))
		{
			_ShowError("mongodb:profiler.error.min".LookUp("Show from is no whole number of milliseconds."));
			return false;
		}

		_Busy = true;
		_Timer.Stop();
		try
		{
			bool first = (_Profiler is null);
			MongoDbProfiler profiler = await MongoDbProfiler.LoadAsync(_Catalog, _Database, _Closing.Token);
			IReadOnlyList<MongoDbProfileEntry> entries = await profiler.ReadAsync(_Catalog, MongoDbProfiler.DEFAULT_LIMIT, min, _Closing.Token);
			if(IsDisposed) { return false; }

			_Profiler = profiler;
			_Entries = entries;
			if(first) { _ShowSettings(); }
			_Fill();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = (profiler.IsRouter ? "mongodb:profiler.router".LookUp("A mongos has no profiler; profile the database on the servers of the shards.")
												   : "mongodb:profiler.status".LookUp("$count entries, the newest first · $level · $time",
																					 ("count", entries.Count.ToString(CultureInfo.CurrentCulture)),
																					 ("level", _ComboLevel.Items[Math.Clamp(profiler.Level, 0, 2)]!.ToString()!),
																					 ("time", DateTime.Now.ToString("T", CultureInfo.CurrentCulture))));
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_ShowError("mongodb:profiler.failed".LookUp("The profiler could not be read: $message", ("message", ex.Message)));
			if(ex is ObjectDisposedException or UnauthorizedAccessException) { _ComboInterval.SelectedIndex = 0; }
			return false;
		}
		finally
		{
			_Busy = false;
			if(!IsDisposed)
			{
				_UpdateTimer();
				_UpdateButtons();
			}
		}
	}


	/// <summary>Applies the settings.</summary>
	/// <returns>Returns TRUE if they have been applied, otherwise FALSE.</returns>
	internal async Task<bool> _ApplyAsync()
	{
		if(_Busy || (_Profiler is null) || IsDisposed) { return false; }

		MongoDbProfiler settings = _Profiler.Clone();
		settings.Level = _ComboLevel.SelectedIndex;
		if(!long.TryParse(_TextSlow.Text.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out long slow))
		{
			_ShowError("mongodb:profiler.error.slownumber".LookUp("Slow from is no whole number of milliseconds."));
			return false;
		}
		if(!double.TryParse(_TextRate.Text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out double rate) &&
		   !double.TryParse(_TextRate.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out rate))
		{
			rate = double.NaN;
		}
		settings.SlowMs = slow;
		settings.SampleRate = rate;
		if(settings.GetError() is string error)
		{
			_ShowError(error);
			return false;
		}

		_Busy = true;
		try
		{
			await settings.ApplyAsync(_Catalog, _Closing.Token);
			_Profiler = null;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(!IsDisposed)
			{
				_ShowError(ex.Message);
				if(_ShowMessages) { ThemedMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
			}
			return false;
		}
		finally { _Busy = false; }

		return ((!IsDisposed) && await _RefreshAsync());
	}


	/// <summary>Removes the entries after a confirmation.</summary>
	/// <returns>Returns TRUE if they have been removed, otherwise FALSE.</returns>
	internal async Task<bool> _ClearAsync()
	{
		if(_Busy || (_Profiler is null) || _Profiler.IsRouter || IsDisposed) { return false; }

		if(_ShowMessages)
		{
			string text = "mongodb:profiler.clearask".LookUp("Remove all entries of the profiler of $name? The profiler is turned off for a moment and system.profile is dropped.",
															 ("name", _Database));
			if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { return false; }
		}

		_Busy = true;
		try
		{
			await _Profiler.ClearAsync(_Catalog, _Closing.Token);
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(!IsDisposed)
			{
				_ShowError(ex.Message);
				if(_ShowMessages) { ThemedMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
			}
			return false;
		}
		finally { _Busy = false; }

		return ((!IsDisposed) && await _RefreshAsync());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows an error in the status line.</summary>
	/// <param name="text">Text.</param>
	private void _ShowError(string text)
	{
		_LabelStatus.ForeColor = _ErrorColor;
		_LabelStatus.Text = text;
	}


	/// <summary>Shows the settings that have been read.</summary>
	private void _ShowSettings()
	{
		_ComboLevel.SelectedIndex = Math.Clamp(_Profiler!.Level, 0, 2);
		_TextSlow.Text = _Profiler.SlowMs.ToString(CultureInfo.CurrentCulture);
		_TextRate.Text = _Profiler.SampleRate.ToString("0.###", CultureInfo.CurrentCulture);
	}


	/// <summary>Fills the list of entries.</summary>
	private void _Fill()
	{
		DateTime? selected = _SelectedEntry?.Time;
		int first = Math.Max(0, _GridEntries.FirstDisplayedScrollingRowIndex);

		_GridEntries.SuspendLayout();
		_GridEntries.Rows.Clear();
		foreach(MongoDbProfileEntry i in _Entries)
		{
			object?[] values = [i.Time, (i.Operation ?? string.Empty), (i.Namespace ?? string.Empty), i.Milliseconds, i.DocumentsExamined, i.KeysExamined, i.Returned,
								(i.PlanSummary ?? string.Empty), (i.User ?? string.Empty), (i.AppName ?? string.Empty), _MongoDbWindows._OneLine(i.Command)];
			int n = _GridEntries.Rows.Add(values!);
			_GridEntries.Rows[n].Tag = i;
			if(i.IsCollectionScan) { _GridEntries.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_MongoDbWindows._Sort(_GridEntries);
		_GridEntries.ResumeLayout();

		DataGridViewRow? row = _GridEntries.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => (selected is not null) && ((m.Tag as MongoDbProfileEntry)?.Time == selected));
		if(row is not null) { _GridEntries.CurrentCell = row.Cells[0]; }
		else if(_GridEntries.Rows.Count > 0) { _GridEntries.CurrentCell = _GridEntries.Rows[0].Cells[0]; }
		if(_GridEntries.Rows.Count > 0) { _GridEntries.FirstDisplayedScrollingRowIndex = Math.Min(first, (_GridEntries.Rows.Count - 1)); }
		_ShowSelected();
	}


	/// <summary>Shows the document of the selected entry.</summary>
	private void _ShowSelected()
	{
		string text = ((_SelectedEntry is MongoDbProfileEntry e) ? _MongoDbShellWriter.Write(e.Document, true).ReplaceLineEndings(Environment.NewLine) : string.Empty);
		if(_Document.Text != text) { _Document.Text = text; }
		_UpdateButtons();
	}


	/// <summary>Enables the controls.</summary>
	private void _UpdateButtons()
	{
		bool profiler = ((_Profiler is not null) && (!_Profiler.IsRouter));
		_ComboLevel.Enabled = _TextSlow.Enabled = _TextRate.Enabled = (_Profiler is not null);
		_ButtonApply.Enabled = ((_Profiler is not null) && (!_Busy));
		_ButtonClear.Enabled = (profiler && (!_Busy));
		_ButtonEditor.Enabled = (_SelectedEntry?.CommandStatement is not null);
		_ButtonRefresh.Enabled = (!_Busy);
	}


	/// <summary>Starts the timer of the automatic refresh.</summary>
	private void _UpdateTimer()
	{
		int seconds = _MongoDbWindows._Intervals[Math.Max(0, _ComboInterval.SelectedIndex)];
		_Timer.Stop();
		if((seconds > 0) && (!_Busy) && Visible)
		{
			_Timer.Interval = (seconds * 1000);
			_Timer.Start();
		}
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
		_Split.SplitterDistance = Math.Max(100, (int) (_Split.Height * 0.6));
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
		_Timer.Stop();
		_Closing.Cancel();
		_LastInterval = _ComboInterval.SelectedIndex;
		base.OnFormClosed(e);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_Timer.Dispose();
			_Closing.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the entries with Enter.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _TextMin_KeyDown(object? sender, KeyEventArgs e)
	{
		if(e.KeyCode != Keys.Enter) { return; }

		e.Handled = e.SuppressKeyPress = true;
		await _RefreshAsync();
	}


	/// <summary>Copies the command of the selected entry into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonEditor_Click(object? sender, EventArgs e)
	{
		if(_SelectedEntry?.CommandStatement is not string statement) { return; }

		_Context.CopyToEditor?.Invoke(statement + "\n");
	}
}
