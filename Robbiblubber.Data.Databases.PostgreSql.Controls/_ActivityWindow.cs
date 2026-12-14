namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Server Activity…" of a PostgreSQL database: the sessions of the server and their
///          locks (<see cref="PostgreSqlActivity"/>).</summary>
/// <remarks><para>The window is not modal, so queries can be run in the SQL windows while it is open; it closes with the window
///          that has opened it. It reads the activity again in the chosen interval (off, 1 to 30 seconds) and with Refresh (F5);
///          the selection, the sorting and the position in the lists are kept.</para>
///          <para>The page "Sessions" shows the sessions; sessions that wait for a lock are shown in the error color, sessions that
///          block others in bold. The query of the selected session is shown below the list. "Cancel Query" cancels its query,
///          "Terminate Session…" ends it after a confirmation, "Copy Query to Editor" inserts the query into the editor of the SQL
///          window. The page "Locks" shows the locks of the sessions, waiting ones first.</para>
///          <para>The connection of the explorer, which reads the activity, is not shown.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ActivityWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Intervals of the automatic refresh in seconds, 0 for off.</summary>
	private static readonly int[] _Intervals = [0, 1, 2, 5, 10, 30];

	/// <summary>Determines if idle sessions are shown; kept for the session of the application.</summary>
	private static bool _LastIdle = true;

	/// <summary>Determines if only the sessions of the database are shown; kept for the session of the application.</summary>
	private static bool _LastCurrentDatabase = false;

	/// <summary>Determines if background processes are shown; kept for the session of the application.</summary>
	private static bool _LastBackground = false;

	/// <summary>Index of the interval; kept for the session of the application.</summary>
	private static int _LastInterval = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Show idle sessions.</summary>
	private readonly CheckBox _CheckIdle = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Show only the sessions of the database.</summary>
	private readonly CheckBox _CheckDatabase = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Show background processes.</summary>
	private readonly CheckBox _CheckBackground = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Label of the interval.</summary>
	private readonly Label _LabelInterval = new() { AutoSize = true, Margin = new Padding(12, 7, 4, 0) };

	/// <summary>Interval of the automatic refresh.</summary>
	private readonly ComboBox _ComboInterval = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80, Margin = new Padding(0, 2, 8, 0) };

	/// <summary>"Refresh" button.</summary>
	private readonly Button _ButtonRefresh = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };

	/// <summary>Pages.</summary>
	private readonly TabControl _Tabs = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Page of the sessions.</summary>
	private readonly TabPage _PageSessions = new() { Padding = new Padding(6) };

	/// <summary>Page of the locks.</summary>
	private readonly TabPage _PageLocks = new() { Padding = new Padding(6) };

	/// <summary>Splits the sessions and the query.</summary>
	private readonly SplitContainer _Split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };

	/// <summary>Sessions.</summary>
	private readonly DataGridView _GridSessions = _CreateGrid();

	/// <summary>Details of the selected session.</summary>
	private readonly Label _LabelDetails = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 4, 0, 4) };

	/// <summary>Query of the selected session.</summary>
	private readonly SqlEditor _Query = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true, WordWrap = true, AutoCompletion = false,
												ParameterHelp = false, HighlightCurrentStatement = false, DetectUrls = false };

	/// <summary>Locks.</summary>
	private readonly DataGridView _GridLocks = _CreateGrid();

	/// <summary>Status line: the numbers of sessions and the time of the snapshot, or an error.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Cancel Query" button.</summary>
	private readonly Button _ButtonCancelQuery = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Terminate Session" button.</summary>
	private readonly Button _ButtonTerminate = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Copy Query to Editor" button.</summary>
	private readonly Button _ButtonEditor = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true,
												   Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Timer of the automatic refresh.</summary>
	private readonly System.Windows.Forms.Timer _Timer = new();

	/// <summary>Cancels reading when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Current snapshot, NULL before the first one has been read.</summary>
	private PostgreSqlActivity? _Activity;

	/// <summary>Determines if the activity is being read.</summary>
	private bool _Reading;

	/// <summary>Font of sessions that block others, NULL before it is needed.</summary>
	private Font? _BoldFont;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Name of the database.</param>
	/// <param name="context">Context of the command.</param>
	internal _ActivityWindow(ICatalog catalog, string database, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Context = context;

		Name = "PostgreSqlActivity";
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(980, 600);
		MinimumSize = new Size(640, 400);
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		KeyPreview = true;
		Text = "postgresql:activity.title".LookUp("Server Activity: $name", ("name", database));

		_CheckIdle.Text = "postgresql:activity.idle".LookUp("Show &idle sessions");
		_CheckDatabase.Text = "postgresql:activity.database".LookUp("Only this &database");
		_CheckBackground.Text = "postgresql:activity.background".LookUp("&Background processes");
		_LabelInterval.Text = "postgresql:activity.interval".LookUp("Refresh e&very:");
		_ButtonRefresh.Text = "postgresql:activity.refresh".LookUp("&Refresh");
		_PageSessions.Text = "postgresql:activity.sessions".LookUp("Sessions");
		_PageLocks.Text = "postgresql:activity.locks".LookUp("Locks");
		_ButtonCancelQuery.Text = "postgresql:activity.cancelquery".LookUp("Cancel &Query");
		_ButtonTerminate.Text = "postgresql:activity.terminate".LookUp("&Terminate Session…");
		_ButtonEditor.Text = "postgresql:activity.editor".LookUp("Copy Query to &Editor");
		_ButtonClose.Text = "postgresql:activity.close".LookUp("Close");
		foreach(int i in _Intervals)
		{
			_ComboInterval.Items.Add((i == 0) ? "postgresql:activity.off".LookUp("Off") : "postgresql:activity.seconds".LookUp("$count s", ("count", i.ToString(CultureInfo.CurrentCulture))));
		}

		_CheckIdle.Checked = _LastIdle;
		_CheckDatabase.Checked = _LastCurrentDatabase;
		_CheckBackground.Checked = _LastBackground;
		_ComboInterval.SelectedIndex = Math.Clamp(_LastInterval, 0, (_Intervals.Length - 1));

		_AddColumn(_GridSessions, "pid", "postgresql:activity.col.pid", "PID", typeof(int), 60);
		_AddColumn(_GridSessions, "user", "postgresql:activity.col.user", "User", typeof(string), 100);
		_AddColumn(_GridSessions, "database", "postgresql:activity.col.database", "Database", typeof(string), 100);
		_AddColumn(_GridSessions, "application", "postgresql:activity.col.application", "Application", typeof(string), 110);
		_AddColumn(_GridSessions, "client", "postgresql:activity.col.client", "Client", typeof(string), 120);
		_AddColumn(_GridSessions, "state", "postgresql:activity.col.state", "State", typeof(string), 110);
		_AddColumn(_GridSessions, "since", "postgresql:activity.col.since", "Since", typeof(TimeSpan), 70);
		_AddColumn(_GridSessions, "transaction", "postgresql:activity.col.transaction", "Transaction", typeof(TimeSpan), 80);
		_AddColumn(_GridSessions, "wait", "postgresql:activity.col.wait", "Waits for", typeof(string), 120);
		_AddColumn(_GridSessions, "blockedby", "postgresql:activity.col.blockedby", "Blocked by", typeof(string), 80);
		_AddColumn(_GridSessions, "locks", "postgresql:activity.col.locks", "Locks", typeof(int), 50);
		_FillColumn(_AddColumn(_GridSessions, "query", "postgresql:activity.col.query", "Query", typeof(string), 300));

		_AddColumn(_GridLocks, "pid", "postgresql:activity.col.pid", "PID", typeof(int), 60);
		_AddColumn(_GridLocks, "granted", "postgresql:activity.col.granted", "Granted", typeof(string), 70);
		_AddColumn(_GridLocks, "type", "postgresql:activity.col.type", "Type", typeof(string), 100);
		_FillColumn(_AddColumn(_GridLocks, "object", "postgresql:activity.col.object", "Object", typeof(string), 220));
		_AddColumn(_GridLocks, "mode", "postgresql:activity.col.mode", "Mode", typeof(string), 150);
		_AddColumn(_GridLocks, "database", "postgresql:activity.col.database", "Database", typeof(string), 100);
		_AddColumn(_GridLocks, "user", "postgresql:activity.col.user", "User", typeof(string), 100);

		_Query.Language = PostgreSqlLanguage.Instance;
		context.Configure(_Query);
		_Query.ReadOnly = true;

		_CheckIdle.CheckedChanged += _Option_Changed;
		_CheckDatabase.CheckedChanged += _Option_Changed;
		_CheckBackground.CheckedChanged += _Option_Changed;
		_ComboInterval.SelectedIndexChanged += _ComboInterval_SelectedIndexChanged;
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridSessions.SelectionChanged += (s, e) => _ShowSelected();
		_GridSessions.CellFormatting += _Grid_CellFormatting;
		_GridSessions.CellDoubleClick += _GridSessions_CellDoubleClick;
		_GridLocks.CellFormatting += _Grid_CellFormatting;
		_ButtonCancelQuery.Click += async (s, e) => await _CancelQueryAsync();
		_ButtonTerminate.Click += async (s, e) => await _TerminateAsync();
		_ButtonEditor.Click += _ButtonEditor_Click;
		_ButtonClose.Click += (s, e) => Close();
		_Timer.Tick += async (s, e) => await _RefreshAsync();

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		options.Controls.AddRange([_CheckIdle, _CheckDatabase, _CheckBackground, _LabelInterval, _ComboInterval, _ButtonRefresh]);

		Panel details = new() { Dock = DockStyle.Fill };
		details.Controls.Add(_Query);
		details.Controls.Add(_LabelDetails);
		_Split.Panel1.Controls.Add(_GridSessions);
		_Split.Panel2.Controls.Add(details);
		_PageSessions.Controls.Add(_Split);
		_PageLocks.Controls.Add(_GridLocks);
		_Tabs.TabPages.AddRange([_PageSessions, _PageLocks]);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 4; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonCancelQuery, 1, 0);
		buttons.Controls.Add(_ButtonTerminate, 2, 0);
		buttons.Controls.Add(_ButtonEditor, 3, 0);
		buttons.Controls.Add(_ButtonClose, 4, 0);
		ListCommands.Attach(_GridSessions, _ButtonCancelQuery, _ButtonTerminate, _ButtonEditor, _ButtonRefresh);
		ListCommands.Attach(_GridLocks, _ButtonRefresh);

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
		_ButtonEditor.Visible = (context.CopyToEditor is not null);
		_UpdateButtons();

		context.ConfigureDialog?.Invoke(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens the window for a database.</summary>
	/// <param name="item">Database item.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window; it is shown and reads the activity.</returns>
	internal static _ActivityWindow _Show(ICatalogItem item, CatalogCommandContext context)
	{
		_ActivityWindow rval = new(item.Catalog, item.Name, context);
		if(context.Owner is Form owner) { rval.Show(owner); } else { rval.Show(); }
		return rval;
	}


	/// <summary>Formats a duration.</summary>
	/// <param name="value">Duration.</param>
	/// <returns>Returns the duration as <c>12 s</c>, <c>3:05</c> (minutes) or <c>2:03:05</c> (hours); <c>5 d 2:03:05</c> for days.</returns>
	internal static string _FormatDuration(TimeSpan value)
	{
		if(value.TotalSeconds < 60) { return ((int) value.TotalSeconds).ToString(CultureInfo.CurrentCulture) + " s"; }
		if(value.TotalHours < 1) { return value.Minutes.ToString(CultureInfo.CurrentCulture) + ":" + value.Seconds.ToString("00", CultureInfo.CurrentCulture); }

		string rval = (value.Hours.ToString(CultureInfo.CurrentCulture) + ":" + value.Minutes.ToString("00", CultureInfo.CurrentCulture) + ":" +
					   value.Seconds.ToString("00", CultureInfo.CurrentCulture));
		return ((value.Days > 0) ? (value.Days.ToString(CultureInfo.CurrentCulture) + " d " + rval) : rval);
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
	/// <returns>Returns the column.</returns>
	private static DataGridViewColumn _AddColumn(DataGridView grid, string name, string key, string text, Type type, int width)
	{
		DataGridViewTextBoxColumn rval = new() { Name = name, HeaderText = key.LookUp(text), ValueType = type, Width = width, SortMode = DataGridViewColumnSortMode.Automatic };
		if((type == typeof(int)) || (type == typeof(TimeSpan))) { rval.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
		grid.Columns.Add(rval);
		return rval;
	}


	/// <summary>Gets a query on one line: runs of white space, also line breaks, become one space.</summary>
	/// <param name="query">Query.</param>
	/// <returns>Returns the text, at most 300 characters.</returns>
	private static string _OneLine(string query)
	{
		string rval = string.Join(' ', query.Split((char[]) null!, StringSplitOptions.RemoveEmptyEntries));
		return ((rval.Length > 300) ? (rval[..300] + "…") : rval);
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current snapshot, NULL before the first one has been read.</summary>
	internal PostgreSqlActivity? _Snapshot
	{
		get { return _Activity; }
	}


	/// <summary>Gets the grid of the sessions.</summary>
	internal DataGridView _Sessions
	{
		get { return _GridSessions; }
	}


	/// <summary>Gets the grid of the locks.</summary>
	internal DataGridView _Locks
	{
		get { return _GridLocks; }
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


	/// <summary>Gets the process ID of the selected session, 0 if none is selected.</summary>
	internal int _SelectedPid
	{
		get { return ((_GridSessions.CurrentRow?.Tag as PostgreSqlSession)?.Pid ?? 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the activity and shows it.</summary>
	/// <returns>Returns TRUE if it has been read, FALSE if it is already being read or has failed.</returns>
	internal async Task<bool> _RefreshAsync()
	{
		if(_Reading || IsDisposed) { return false; }

		_Reading = true;
		_Timer.Stop();
		try
		{
			PostgreSqlActivity activity = await PostgreSqlActivity.LoadAsync(_Catalog, _CheckIdle.Checked, _CheckDatabase.Checked, _CheckBackground.Checked, _Closing.Token);
			if(IsDisposed) { return false; }

			_Activity = activity;
			_FillSessions();
			_FillLocks();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = "postgresql:activity.status".LookUp("$count sessions, $active active, $blocked waiting for locks · $time",
																	("count", activity.Sessions.Count.ToString(CultureInfo.CurrentCulture)),
																	("active", activity.ActiveCount.ToString(CultureInfo.CurrentCulture)),
																	("blocked", activity.BlockedCount.ToString(CultureInfo.CurrentCulture)),
																	("time", activity.Time.ToString("T", CultureInfo.CurrentCulture)));
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = "postgresql:activity.failed".LookUp("The activity could not be read: $message", ("message", ex.Message));
			if(ex is ObjectDisposedException) { _ComboInterval.SelectedIndex = 0; }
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


	/// <summary>Selects a session.</summary>
	/// <param name="pid">Process ID.</param>
	/// <returns>Returns TRUE if the session has been selected, FALSE if it is not shown.</returns>
	internal bool _SelectSession(int pid)
	{
		foreach(DataGridViewRow i in _GridSessions.Rows)
		{
			if((i.Tag as PostgreSqlSession)?.Pid != pid) { continue; }

			_GridSessions.CurrentCell = i.Cells[0];
			return true;
		}
		return false;
	}


	/// <summary>Cancels the query of the selected session.</summary>
	/// <returns>Returns TRUE if the query has been cancelled, FALSE if the session is not active or cancelling has failed.</returns>
	internal async Task<bool> _CancelQueryAsync()
	{
		if(_GridSessions.CurrentRow?.Tag is not PostgreSqlSession { State: "active" } session) { return false; }

		int pid = session.Pid;

		return await _SignalAsync(() => PostgreSqlActivity.CancelQueryAsync(_Catalog, pid, _Closing.Token), pid);
	}


	/// <summary>Terminates the selected session after a confirmation.</summary>
	/// <returns>Returns TRUE if the session has been terminated, FALSE if it has been cancelled or has failed.</returns>
	internal async Task<bool> _TerminateAsync()
	{
		if(_GridSessions.CurrentRow?.Tag is not PostgreSqlSession session) { return false; }

		if(_ShowMessages)
		{
			string text = "postgresql:activity.terminateask".LookUp("Terminate the session $pid of $user? Its connection is closed and its open transaction is rolled back.",
																	("pid", session.Pid.ToString(CultureInfo.CurrentCulture)), ("user", session.User ?? session.BackendType));
			if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { return false; }
		}
		return await _SignalAsync(() => PostgreSqlActivity.TerminateAsync(_Catalog, session.Pid, _Closing.Token), session.Pid);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends a signal to a session and reads the activity again.</summary>
	/// <param name="signal">Function that sends the signal.</param>
	/// <param name="pid">Process ID.</param>
	/// <returns>Returns TRUE if the signal has been sent, otherwise returns FALSE.</returns>
	private async Task<bool> _SignalAsync(Func<Task<bool>> signal, int pid)
	{
		string? error = null;
		bool rval = false;
		try
		{
			rval = await signal();
			if(!rval) { error = "postgresql:activity.gone".LookUp("The session $pid no longer exists.", ("pid", pid.ToString(CultureInfo.CurrentCulture))); }
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex) { error = ex.Message; }
		if(IsDisposed) { return rval; }

		if(error is not null)
		{
			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = error;
			if(_ShowMessages) { ThemedMessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
		}

		await Task.Delay(200);
		if(!IsDisposed) { await _RefreshAsync(); }
		if((error is not null) && (!IsDisposed))
		{
			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = error;
		}
		return rval;
	}


	/// <summary>Fills the list of the sessions; the selection, the sorting and the position are kept.</summary>
	private void _FillSessions()
	{
		int pid = _SelectedPid, first = Math.Max(0, _GridSessions.FirstDisplayedScrollingRowIndex);
		HashSet<int> blocking = _Activity!.Sessions.SelectMany(m => m.BlockedBy).ToHashSet();

		_GridSessions.SuspendLayout();
		_GridSessions.Rows.Clear();
		foreach(PostgreSqlSession i in _Activity.Sessions)
		{
			object?[] values = [i.Pid, (i.User ?? string.Empty), (i.Database ?? string.Empty), (i.IsClient ? i.ApplicationName : i.BackendType), i.Client,
								(i.State ?? string.Empty), i.StateDuration, i.TransactionDuration, i.Wait, string.Join(", ", i.BlockedBy), i.LockCount, _OneLine(i.Query)];
			int n = _GridSessions.Rows.Add(values!);
			DataGridViewRow row = _GridSessions.Rows[n];
			row.Tag = i;
			if(i.BlockedBy.Count > 0) { row.DefaultCellStyle.ForeColor = _ErrorColor; }
			if(blocking.Contains(i.Pid)) { row.DefaultCellStyle.Font = (_BoldFont ??= new Font(_GridSessions.Font, FontStyle.Bold)); }
		}
		_Sort(_GridSessions);
		_GridSessions.ResumeLayout();

		if((pid == 0) || (!_SelectSession(pid)))
		{
			if(_GridSessions.Rows.Count > 0) { _GridSessions.CurrentCell = _GridSessions.Rows[0].Cells[0]; }
		}
		if(_GridSessions.Rows.Count > 0) { _GridSessions.FirstDisplayedScrollingRowIndex = Math.Min(first, (_GridSessions.Rows.Count - 1)); }
		_ShowSelected();
	}


	/// <summary>Fills the list of the locks; the sorting and the position are kept.</summary>
	private void _FillLocks()
	{
		int first = Math.Max(0, _GridLocks.FirstDisplayedScrollingRowIndex);

		_GridLocks.Rows.Clear();
		foreach(PostgreSqlLock i in _Activity!.Locks.OrderBy(m => m.Granted).ThenBy(m => m.Pid))
		{
			int n = _GridLocks.Rows.Add(i.Pid, (i.Granted ? "postgresql:activity.yes".LookUp("yes") : "postgresql:activity.waiting".LookUp("waiting")), i.LockType, i.Target,
										i.Mode, (i.Database ?? string.Empty), (_Activity.GetSession(i.Pid)?.User ?? string.Empty));
			_GridLocks.Rows[n].Tag = i;
			if(!i.Granted) { _GridLocks.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_Sort(_GridLocks);
		if(_GridLocks.Rows.Count > 0) { _GridLocks.FirstDisplayedScrollingRowIndex = Math.Min(first, (_GridLocks.Rows.Count - 1)); }
		_GridLocks.ClearSelection();
	}


	/// <summary>Selects the locks of a session on the page "Locks".</summary>
	/// <param name="pid">Process ID.</param>
	private void _SelectLocks(int pid)
	{
		_GridLocks.ClearSelection();
		foreach(DataGridViewRow i in _GridLocks.Rows)
		{
			if((i.Tag as PostgreSqlLock)?.Pid == pid) { i.Selected = true; }
		}
	}


	/// <summary>Shows the details and the query of the selected session.</summary>
	private void _ShowSelected()
	{
		if(_GridSessions.CurrentRow?.Tag is not PostgreSqlSession session)
		{
			_LabelDetails.Text = string.Empty;
			_Query.Text = string.Empty;
		}
		else
		{
			List<string> parts = [session.BackendType];
			if(session.BackendStart is DateTime started)
			{
				parts.Add("postgresql:activity.started".LookUp("connected $time", ("time", started.ToString("g", CultureInfo.CurrentCulture))));
			}
			if(session.TransactionStart is DateTime xact)
			{
				parts.Add("postgresql:activity.xact".LookUp("transaction since $time", ("time", xact.ToString("T", CultureInfo.CurrentCulture))));
			}
			if(session.QueryStart is DateTime query)
			{
				parts.Add("postgresql:activity.query".LookUp("query since $time", ("time", query.ToString("T", CultureInfo.CurrentCulture))));
			}
			if(session.TransactionId is string xid) { parts.Add("xid " + xid); }
			if(session.BlockedBy.Count > 0 && (_Activity is not null))
			{
				parts.Add("postgresql:activity.chain".LookUp("blocked by $pids", ("pids", string.Join(" → ", _Activity.GetBlockingChain(session.Pid)))));
			}
			_LabelDetails.Text = (session.Pid.ToString(CultureInfo.CurrentCulture) + ": " + string.Join(" · ", parts));
			if(_Query.Text != session.Query) { _Query.Text = session.Query; }
		}
		_UpdateButtons();
	}


	/// <summary>Updates the buttons.</summary>
	private void _UpdateButtons()
	{
		PostgreSqlSession? session = (_GridSessions.CurrentRow?.Tag as PostgreSqlSession);
		_ButtonCancelQuery.Enabled = (session?.State == "active");
		_ButtonTerminate.Enabled = (session is not null);
		_ButtonEditor.Enabled = ((session is not null) && (session.Query.Trim().Length > 0) && (!session.Query.StartsWith('<')));
		_ButtonRefresh.Enabled = (!_Reading);
	}


	/// <summary>Starts or stops the timer of the automatic refresh.</summary>
	private void _UpdateTimer()
	{
		int seconds = _Intervals[Math.Max(0, _ComboInterval.SelectedIndex)];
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
		_Split.SplitterDistance = Math.Max(100, (int) (_Split.Height * 0.65));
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
		_LastCurrentDatabase = _CheckDatabase.Checked;
		_LastBackground = _CheckBackground.Checked;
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
			_BoldFont?.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Option changed: the activity is read again.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Option_Changed(object? sender, EventArgs e)
	{
		await _RefreshAsync();
	}


	/// <summary>Interval changed: the timer is started or stopped.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboInterval_SelectedIndexChanged(object? sender, EventArgs e)
	{
		_UpdateTimer();
	}


	/// <summary>Cell formatting: durations are formatted.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
	{
		if(e.Value is TimeSpan t)
		{
			e.Value = _FormatDuration(t);
			e.FormattingApplied = true;
		}
	}


	/// <summary>Session double-clicked: the page "Locks" is shown with the locks of the session selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridSessions_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
	{
		if(e.RowIndex < 0) { return; }

		_Tabs.SelectedTab = _PageLocks;
		_SelectLocks(_SelectedPid);
	}


	/// <summary>"Copy Query to Editor" clicked: the query of the selected session is inserted into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonEditor_Click(object? sender, EventArgs e)
	{
		if(_GridSessions.CurrentRow?.Tag is not PostgreSqlSession session) { return; }

		_Context.CopyToEditor?.Invoke(session.Query.ReplaceLineEndings("\n").TrimEnd() + "\n");
	}
}
