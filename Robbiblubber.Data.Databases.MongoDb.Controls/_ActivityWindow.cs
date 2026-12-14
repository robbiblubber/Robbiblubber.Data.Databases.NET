namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Current Operations…" of a MongoDB server (<see cref="MongoDbActivity"/>).</summary>
/// <remarks><para>The window is not modal, so statements can be run in the shell windows while it is open; it closes with the window
///          that has opened it. It reads the operations again in the chosen interval (off, 1 to 30 seconds) and with Refresh (F5);
///          the selection and the sorting are kept.</para>
///          <para>The list shows the running operations, the longest first; with "Idle connections" also connections and sessions
///          that do nothing. Operations that wait for a lock are shown in the error color. The document of the selected operation
///          is shown below the list. "Kill Operation…" ends it (<c>killOp</c>) after a confirmation; "Copy Command to Editor"
///          inserts its command as <c>runCommand</c> into the editor of the shell window. The filter is a document in the shell
///          syntax for the documents of <c>$currentOp</c>.</para>
///          <para>Reading the operations of other users needs the action <c>inprog</c>, killing them <c>killop</c>; without
///          them, "Only mine" shows the own operations.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ActivityWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if idle connections are shown; kept for the session of the application.</summary>
	private static bool _LastIdle = false;

	/// <summary>Determines if only the own operations are shown; kept for the session of the application.</summary>
	private static bool _LastOwn = false;

	/// <summary>Determines if internal operations are shown; kept for the session of the application.</summary>
	private static bool _LastSystem = false;

	/// <summary>Filter; kept for the session of the application.</summary>
	private static string _LastFilter = string.Empty;

	/// <summary>Index of the interval; kept for the session of the application.</summary>
	private static int _LastInterval = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Show idle connections.</summary>
	private readonly CheckBox _CheckIdle = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Show only the own operations.</summary>
	private readonly CheckBox _CheckOwn = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Show internal operations.</summary>
	private readonly CheckBox _CheckSystem = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Label of the filter.</summary>
	private readonly Label _LabelFilter = new() { AutoSize = true, Margin = new Padding(0, 7, 4, 0) };

	/// <summary>Filter.</summary>
	private readonly TextBox _TextFilter = new() { Width = 240, Margin = new Padding(0, 3, 8, 0) };

	/// <summary>Label of the interval.</summary>
	private readonly Label _LabelInterval = new() { AutoSize = true, Margin = new Padding(4, 7, 4, 0) };

	/// <summary>Interval of the automatic refresh.</summary>
	private readonly ComboBox _ComboInterval;

	/// <summary>"Refresh" button.</summary>
	private readonly Button _ButtonRefresh;

	/// <summary>Splits the operations and the document.</summary>
	private readonly SplitContainer _Split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };

	/// <summary>Operations.</summary>
	private readonly DataGridView _GridOperations = _MongoDbWindows._CreateGrid();

	/// <summary>Details of the selected operation.</summary>
	private readonly Label _LabelDetails = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 4, 0, 4) };

	/// <summary>Document of the selected operation.</summary>
	private readonly SqlEditor _Document = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true, WordWrap = false, AutoCompletion = false,
												   ParameterHelp = false, HighlightCurrentStatement = false, DetectUrls = false };

	/// <summary>Status line: the numbers of operations and the time of the snapshot, or an error.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Kill Operation" button.</summary>
	private readonly Button _ButtonKill;

	/// <summary>"Copy Command to Editor" button.</summary>
	private readonly Button _ButtonEditor;

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose;

	/// <summary>Timer of the automatic refresh.</summary>
	private readonly System.Windows.Forms.Timer _Timer = new();

	/// <summary>Cancels reading when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Current snapshot, NULL before the first one has been read.</summary>
	private MongoDbActivity? _Activity;

	/// <summary>Determines if the operations are being read.</summary>
	private bool _Reading;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="server">Name of the server.</param>
	/// <param name="context">Context of the command.</param>
	internal _ActivityWindow(ICatalog catalog, string server, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Context = context;

		Name = "MongoDbActivity";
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
		Text = "mongodb:activity.title".LookUp("Current Operations: $name", ("name", server));

		_ComboInterval = _MongoDbWindows._CreateIntervals(_LastInterval);
		_ButtonRefresh = _MongoDbWindows._CreateButton("mongodb:activity.refresh".LookUp("&Refresh"));
		_ButtonRefresh.Margin = new Padding(0);
		_ButtonKill = _MongoDbWindows._CreateButton("mongodb:activity.kill".LookUp("&Kill Operation…"));
		_ButtonEditor = _MongoDbWindows._CreateButton("mongodb:activity.editor".LookUp("Copy Command to &Editor"));
		_ButtonClose = _MongoDbWindows._CreateButton("mongodb:activity.close".LookUp("Close"));
		_ButtonClose.DialogResult = DialogResult.Cancel;

		_CheckIdle.Text = "mongodb:activity.idle".LookUp("&Idle connections");
		_CheckOwn.Text = "mongodb:activity.own".LookUp("Only &mine");
		_CheckSystem.Text = "mongodb:activity.system".LookUp("&System operations");
		_LabelFilter.Text = "mongodb:activity.filter".LookUp("&Filter:");
		_LabelInterval.Text = "mongodb:activity.interval".LookUp("Refresh e&very:");
		_CheckIdle.Checked = _LastIdle;
		_CheckOwn.Checked = _LastOwn;
		_CheckSystem.Checked = _LastSystem;
		_TextFilter.Text = _LastFilter;
		_TextFilter.PlaceholderText = "{ secs_running: { $gte: 5 } }";

		_MongoDbWindows._AddColumn(_GridOperations, "opid", "mongodb:activity.col.opid", "ID", typeof(string), 90);
		_MongoDbWindows._AddColumn(_GridOperations, "op", "mongodb:activity.col.op", "Operation", typeof(string), 75);
		_MongoDbWindows._AddColumn(_GridOperations, "ns", "mongodb:activity.col.ns", "Namespace", typeof(string), 150);
		_MongoDbWindows._AddColumn(_GridOperations, "duration", "mongodb:activity.col.duration", "Running", typeof(TimeSpan), 65);
		_MongoDbWindows._AddColumn(_GridOperations, "transaction", "mongodb:activity.col.transaction", "Transaction", typeof(TimeSpan), 75);
		_MongoDbWindows._AddColumn(_GridOperations, "lock", "mongodb:activity.col.lock", "Waits", typeof(string), 50);
		_MongoDbWindows._AddColumn(_GridOperations, "client", "mongodb:activity.col.client", "Client", typeof(string), 120);
		_MongoDbWindows._AddColumn(_GridOperations, "app", "mongodb:activity.col.app", "Application", typeof(string), 110);
		_MongoDbWindows._AddColumn(_GridOperations, "user", "mongodb:activity.col.user", "User", typeof(string), 100);
		_MongoDbWindows._AddColumn(_GridOperations, "shard", "mongodb:activity.col.shard", "Shard", typeof(string), 70);
		_MongoDbWindows._AddColumn(_GridOperations, "plan", "mongodb:activity.col.plan", "Plan", typeof(string), 90);
		_MongoDbWindows._FillColumn(_MongoDbWindows._AddColumn(_GridOperations, "command", "mongodb:activity.col.command", "Command", typeof(string), 260));

		_Document.Language = MongoDbLanguage.Instance;
		context.Configure(_Document);
		_Document.ReadOnly = true;

		_CheckIdle.CheckedChanged += _Option_Changed;
		_CheckOwn.CheckedChanged += _Option_Changed;
		_CheckSystem.CheckedChanged += _Option_Changed;
		_TextFilter.KeyDown += _TextFilter_KeyDown;
		_TextFilter.Leave += _Option_Changed;
		_ComboInterval.SelectedIndexChanged += (s, e) => _UpdateTimer();
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridOperations.SelectionChanged += (s, e) => _ShowSelected();
		_GridOperations.CellFormatting += _MongoDbWindows._Grid_CellFormatting;
		_ButtonKill.Click += async (s, e) => await _KillAsync();
		_ButtonEditor.Click += _ButtonEditor_Click;
		_ButtonClose.Click += (s, e) => Close();
		_Timer.Tick += async (s, e) => await _RefreshAsync();

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
		options.Controls.AddRange([_CheckIdle, _CheckOwn, _CheckSystem, _LabelFilter, _TextFilter, _LabelInterval, _ComboInterval, _ButtonRefresh]);

		Panel details = new() { Dock = DockStyle.Fill };
		details.Controls.Add(_Document);
		details.Controls.Add(_LabelDetails);
		_Split.Panel1.Controls.Add(_GridOperations);
		_Split.Panel2.Controls.Add(details);
		_Split.Margin = new Padding(0, 8, 0, 0);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 3; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonKill, 1, 0);
		buttons.Controls.Add(_ButtonEditor, 2, 0);
		buttons.Controls.Add(_ButtonClose, 3, 0);
		ListCommands.Attach(_GridOperations, _ButtonKill, _ButtonEditor, _ButtonRefresh);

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
	/// <param name="item">Server.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window.</returns>
	internal static _ActivityWindow _Show(ICatalogItem item, CatalogCommandContext context)
	{
		_ActivityWindow rval = new(item.Catalog, item.Name, context);
		if(context.Owner is Form owner) { rval.Show(owner); } else { rval.Show(); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current snapshot, for tests.</summary>
	internal MongoDbActivity? _Snapshot
	{
		get { return _Activity; }
	}


	/// <summary>Gets the grid of the operations, for tests.</summary>
	internal DataGridView _Operations
	{
		get { return _GridOperations; }
	}


	/// <summary>Gets the filter, for tests.</summary>
	internal TextBox _Filter
	{
		get { return _TextFilter; }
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


	/// <summary>Gets the selected operation, NULL if none is selected.</summary>
	internal MongoDbOperation? _SelectedOperation
	{
		get { return (_GridOperations.CurrentRow?.Tag as MongoDbOperation); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the operations again.</summary>
	/// <returns>Returns TRUE if they have been read, FALSE if reading has failed or is running.</returns>
	internal async Task<bool> _RefreshAsync()
	{
		if(_Reading || IsDisposed) { return false; }

		if(MongoDbActivity.GetFilterError(_TextFilter.Text) is string error)
		{
			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = error;
			return false;
		}

		_Reading = true;
		_Timer.Stop();
		try
		{
			MongoDbActivity activity = await MongoDbActivity.LoadAsync(_Catalog, _CheckIdle.Checked, _CheckOwn.Checked, _CheckSystem.Checked, _TextFilter.Text, _Closing.Token);
			if(IsDisposed) { return false; }

			_Activity = activity;
			_Fill();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = "mongodb:activity.status".LookUp("$count operations, $active running, $waiting waiting for locks · $time",
																("count", activity.Operations.Count.ToString(CultureInfo.CurrentCulture)),
																("active", activity.ActiveCount.ToString(CultureInfo.CurrentCulture)),
																("waiting", activity.WaitingCount.ToString(CultureInfo.CurrentCulture)),
																("time", activity.Time.ToString("T", CultureInfo.CurrentCulture)));
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = "mongodb:activity.failed".LookUp("The operations could not be read: $message", ("message", ex.Message));
			if(ex is ObjectDisposedException or UnauthorizedAccessException) { _ComboInterval.SelectedIndex = 0; }
			return false;
		}
		finally
		{
			_Reading = false;
			if(!IsDisposed)
			{
				_UpdateTimer();
				_UpdateButtons();
			}
		}
	}


	/// <summary>Selects an operation.</summary>
	/// <param name="opid">Operation ID as a text.</param>
	/// <returns>Returns TRUE if it has been selected, FALSE if it is not in the list.</returns>
	internal bool _SelectOperation(string opid)
	{
		foreach(DataGridViewRow i in _GridOperations.Rows)
		{
			if((i.Tag is not MongoDbOperation op) || (op.Opid is null) || (op.OpidText != opid)) { continue; }

			_GridOperations.CurrentCell = i.Cells[0];
			return true;
		}
		return false;
	}


	/// <summary>Kills the selected operation after a confirmation.</summary>
	/// <returns>Returns TRUE if it has been killed, otherwise FALSE.</returns>
	internal async Task<bool> _KillAsync()
	{
		if(_SelectedOperation is not { CanKill: true } op) { return false; }

		if(_ShowMessages)
		{
			string text = "mongodb:activity.killask".LookUp("Kill the operation $id ($ns)? The server ends it at the next point where it can be interrupted; a write that has started may be done in part.",
															("id", op.OpidText), ("ns", (op.Namespace ?? op.Description ?? string.Empty)));
			if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { return false; }
		}

		string? error = null;
		try
		{
			await MongoDbActivity.KillAsync(_Catalog, op.Opid!, _Closing.Token);
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex) { error = ex.Message; }
		if(IsDisposed) { return (error is null); }

		if((error is not null) && _ShowMessages) { ThemedMessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }

		await Task.Delay(200);
		if(!IsDisposed) { await _RefreshAsync(); }
		if((error is not null) && (!IsDisposed))
		{
			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = error;
		}
		return (error is null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the list of operations from the snapshot.</summary>
	private void _Fill()
	{
		string? opid = _SelectedOperation?.OpidText;
		int first = Math.Max(0, _GridOperations.FirstDisplayedScrollingRowIndex);
		string yes = "mongodb:activity.yes".LookUp("yes");

		_GridOperations.SuspendLayout();
		_GridOperations.Rows.Clear();
		foreach(MongoDbOperation i in _Activity!.Operations)
		{
			string op = (i.IsActive ? (i.Operation ?? string.Empty) : i.Type);
			object?[] values = [i.OpidText, op, (i.Namespace ?? string.Empty), i.Duration, i.TransactionDuration, (i.IsWaitingForLock ? yes : string.Empty), (i.Client ?? i.Description ?? string.Empty),
								(i.AppName ?? string.Empty), (i.User ?? string.Empty), (i.Shard ?? string.Empty), (i.PlanSummary ?? string.Empty), _MongoDbWindows._OneLine(i.Command)];
			int n = _GridOperations.Rows.Add(values!);
			DataGridViewRow row = _GridOperations.Rows[n];
			row.Tag = i;
			if(i.IsWaitingForLock) { row.DefaultCellStyle.ForeColor = _ErrorColor; }
			else if(!i.IsActive) { row.DefaultCellStyle.ForeColor = SystemColors.GrayText; }
		}
		_GridOperations.Columns["shard"]!.Visible = _Activity.Operations.Any(m => m.Shard is not null);
		_MongoDbWindows._Sort(_GridOperations);
		_GridOperations.ResumeLayout();

		if(string.IsNullOrEmpty(opid) || (!_SelectOperation(opid)))
		{
			if(_GridOperations.Rows.Count > 0) { _GridOperations.CurrentCell = _GridOperations.Rows[0].Cells[0]; }
		}
		if(_GridOperations.Rows.Count > 0) { _GridOperations.FirstDisplayedScrollingRowIndex = Math.Min(first, (_GridOperations.Rows.Count - 1)); }
		_ShowSelected();
	}


	/// <summary>Shows the details and the document of the selected operation.</summary>
	private void _ShowSelected()
	{
		if(_SelectedOperation is not MongoDbOperation op)
		{
			_LabelDetails.Text = string.Empty;
			_Document.Text = string.Empty;
		}
		else
		{
			List<string> parts = [];
			if(op.Description is string desc) { parts.Add(desc); }
			if(op.Host is string host) { parts.Add("mongodb:activity.host".LookUp("host $name", ("name", host))); }
			if(op.ConnectionId is long cn) { parts.Add("mongodb:activity.connection".LookUp("connection $id", ("id", cn.ToString(CultureInfo.CurrentCulture)))); }
			if(op.IsKillPending) { parts.Add("mongodb:activity.killpending".LookUp("being killed")); }
			_LabelDetails.Text = (((op.Opid is null) ? string.Empty : (op.OpidText + ": ")) + string.Join(" · ", parts));

			string text = (_GetDocumentText(op) ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
			if(_Document.Text != text) { _Document.Text = text; }
		}
		_UpdateButtons();
	}


	/// <summary>Gets the document of an operation in the shell syntax.</summary>
	/// <param name="op">Operation.</param>
	/// <returns>Returns the indented document.</returns>
	private static string? _GetDocumentText(MongoDbOperation op)
	{
		return _MongoDbShellWriter.Write(op.Document, true);
	}


	/// <summary>Enables the buttons for the selected operation.</summary>
	private void _UpdateButtons()
	{
		MongoDbOperation? op = _SelectedOperation;
		_ButtonKill.Enabled = (op is { CanKill: true });
		_ButtonEditor.Enabled = (op?.CommandStatement is not null);
		_ButtonRefresh.Enabled = (!_Reading);
	}


	/// <summary>Starts the timer of the automatic refresh.</summary>
	private void _UpdateTimer()
	{
		int seconds = _MongoDbWindows._Intervals[Math.Max(0, _ComboInterval.SelectedIndex)];
		_Timer.Stop();
		if((seconds > 0) && (!_Reading) && Visible)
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
		_LastIdle = _CheckIdle.Checked;
		_LastOwn = _CheckOwn.Checked;
		_LastSystem = _CheckSystem.Checked;
		_LastFilter = _TextFilter.Text;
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

	/// <summary>Reads the operations again when an option has changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Option_Changed(object? sender, EventArgs e)
	{
		await _RefreshAsync();
	}


	/// <summary>Applies the filter with Enter.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _TextFilter_KeyDown(object? sender, KeyEventArgs e)
	{
		if(e.KeyCode != Keys.Enter) { return; }

		e.Handled = e.SuppressKeyPress = true;
		await _RefreshAsync();
	}


	/// <summary>Copies the command of the selected operation into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonEditor_Click(object? sender, EventArgs e)
	{
		if(_SelectedOperation?.CommandStatement is not string statement) { return; }

		_Context.CopyToEditor?.Invoke(statement + "\n");
	}
}
