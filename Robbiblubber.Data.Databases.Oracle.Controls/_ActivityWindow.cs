namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Session Activity…" of an Oracle database: the sessions and their locks
///          (<see cref="OracleActivity"/>).</summary>
/// <remarks><para>The window is not modal, so queries can be run in the SQL windows while it is open; it closes with the window
///          that has opened it. It reads the activity again in the chosen interval (off, 1 to 30 seconds) and with Refresh (F5);
///          the selection, the sorting and the position in the lists are kept.</para>
///          <para>The page "Sessions" shows the sessions; sessions that are blocked are shown in the error color, sessions that
///          block others in bold. The statement of the selected session is shown below the list. "Cancel Query" cancels its
///          statement, "Kill Session…" ends it at once and "Disconnect…" ends it when its transaction has ended, both after a
///          confirmation; "Copy Query to Editor" inserts the statement into the editor of the SQL window. The page "Locks" shows
///          the locks of the sessions, waiting ones first.</para>
///          <para>The connection of the explorer, which reads the activity, is not shown. Reading needs read access to
///          <c>V$SESSION</c> and <c>V$LOCK</c>, cancelling and ending sessions the privilege <c>ALTER SYSTEM</c>.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ActivityWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Intervals of the automatic refresh in seconds, 0 for off.</summary>
	private static readonly int[] _Intervals = [0, 1, 2, 5, 10, 30];

	/// <summary>Determines if inactive sessions are shown; kept for the session of the application.</summary>
	private static bool _LastIdle = true;

	/// <summary>Determines if only the sessions of the user are shown; kept for the session of the application.</summary>
	private static bool _LastCurrentUser = false;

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

	/// <summary>Show inactive sessions.</summary>
	private readonly CheckBox _CheckIdle = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Show only the sessions of the user.</summary>
	private readonly CheckBox _CheckUser = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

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

	/// <summary>Splits the sessions and the statement.</summary>
	private readonly SplitContainer _Split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };

	/// <summary>Sessions.</summary>
	private readonly DataGridView _GridSessions = _CreateGrid();

	/// <summary>Details of the selected session.</summary>
	private readonly Label _LabelDetails = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 4, 0, 4) };

	/// <summary>Statement of the selected session.</summary>
	private readonly SqlEditor _Query = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true, WordWrap = true, AutoCompletion = false,
												ParameterHelp = false, HighlightCurrentStatement = false, DetectUrls = false };

	/// <summary>Locks.</summary>
	private readonly DataGridView _GridLocks = _CreateGrid();

	/// <summary>Status line: the numbers of sessions and the time of the snapshot, or an error.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Cancel Query" button.</summary>
	private readonly Button _ButtonCancelQuery = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Kill Session" button.</summary>
	private readonly Button _ButtonKill = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Disconnect" button.</summary>
	private readonly Button _ButtonDisconnect = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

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
	private OracleActivity? _Activity;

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

		Name = "OracleActivity";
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
		Text = "oracle:activity.title".LookUp("Session Activity: $name", ("name", database));

		_CheckIdle.Text = "oracle:activity.idle".LookUp("Show &inactive sessions");
		_CheckUser.Text = "oracle:activity.user".LookUp("Only my &user");
		_CheckBackground.Text = "oracle:activity.background".LookUp("&Background processes");
		_LabelInterval.Text = "oracle:activity.interval".LookUp("Refresh e&very:");
		_ButtonRefresh.Text = "oracle:activity.refresh".LookUp("&Refresh");
		_PageSessions.Text = "oracle:activity.sessions".LookUp("Sessions");
		_PageLocks.Text = "oracle:activity.locks".LookUp("Locks");
		_ButtonCancelQuery.Text = "oracle:activity.cancelquery".LookUp("Cancel &Query");
		_ButtonKill.Text = "oracle:activity.kill".LookUp("&Kill Session…");
		_ButtonDisconnect.Text = "oracle:activity.disconnect".LookUp("&Disconnect…");
		_ButtonEditor.Text = "oracle:activity.editor".LookUp("Copy Query to &Editor");
		_ButtonClose.Text = "oracle:activity.close".LookUp("Close");
		foreach(int i in _Intervals)
		{
			_ComboInterval.Items.Add((i == 0) ? "oracle:activity.off".LookUp("Off") : "oracle:activity.seconds".LookUp("$count s", ("count", i.ToString(CultureInfo.CurrentCulture))));
		}

		_CheckIdle.Checked = _LastIdle;
		_CheckUser.Checked = _LastCurrentUser;
		_CheckBackground.Checked = _LastBackground;
		_ComboInterval.SelectedIndex = Math.Clamp(_LastInterval, 0, (_Intervals.Length - 1));

		_AddColumn(_GridSessions, "sid", "oracle:activity.col.sid", "SID", typeof(int), 55);
		_AddColumn(_GridSessions, "serial", "oracle:activity.col.serial", "Serial#", typeof(int), 60);
		_AddColumn(_GridSessions, "user", "oracle:activity.col.user", "User", typeof(string), 100);
		_AddColumn(_GridSessions, "application", "oracle:activity.col.application", "Application", typeof(string), 120);
		_AddColumn(_GridSessions, "client", "oracle:activity.col.client", "Client", typeof(string), 120);
		_AddColumn(_GridSessions, "status", "oracle:activity.col.status", "Status", typeof(string), 70);
		_AddColumn(_GridSessions, "since", "oracle:activity.col.since", "Since", typeof(TimeSpan), 65);
		_AddColumn(_GridSessions, "transaction", "oracle:activity.col.transaction", "Transaction", typeof(TimeSpan), 80);
		_AddColumn(_GridSessions, "wait", "oracle:activity.col.wait", "Waits for", typeof(string), 160);
		_AddColumn(_GridSessions, "blockedby", "oracle:activity.col.blockedby", "Blocked by", typeof(string), 75);
		_AddColumn(_GridSessions, "locks", "oracle:activity.col.locks", "Locks", typeof(int), 50);
		_FillColumn(_AddColumn(_GridSessions, "query", "oracle:activity.col.query", "Query", typeof(string), 260));

		_AddColumn(_GridLocks, "sid", "oracle:activity.col.sid", "SID", typeof(int), 55);
		_AddColumn(_GridLocks, "granted", "oracle:activity.col.granted", "Granted", typeof(string), 70);
		_AddColumn(_GridLocks, "type", "oracle:activity.col.type", "Type", typeof(string), 50);
		_FillColumn(_AddColumn(_GridLocks, "object", "oracle:activity.col.object", "Object", typeof(string), 220));
		_AddColumn(_GridLocks, "mode", "oracle:activity.col.mode", "Mode", typeof(string), 120);
		_AddColumn(_GridLocks, "duration", "oracle:activity.col.duration", "Since", typeof(TimeSpan), 65);
		_AddColumn(_GridLocks, "blocking", "oracle:activity.col.blocking", "Blocks others", typeof(string), 90);
		_AddColumn(_GridLocks, "user", "oracle:activity.col.user", "User", typeof(string), 100);

		_Query.Language = OracleLanguage.Instance;
		context.Configure(_Query);
		_Query.ReadOnly = true;

		_CheckIdle.CheckedChanged += _Option_Changed;
		_CheckUser.CheckedChanged += _Option_Changed;
		_CheckBackground.CheckedChanged += _Option_Changed;
		_ComboInterval.SelectedIndexChanged += _ComboInterval_SelectedIndexChanged;
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridSessions.SelectionChanged += (s, e) => _ShowSelected();
		_GridSessions.CellFormatting += _Grid_CellFormatting;
		_GridSessions.CellDoubleClick += _GridSessions_CellDoubleClick;
		_GridLocks.CellFormatting += _Grid_CellFormatting;
		_ButtonCancelQuery.Click += async (s, e) => await _CancelQueryAsync();
		_ButtonKill.Click += async (s, e) => await _KillAsync();
		_ButtonDisconnect.Click += async (s, e) => await _DisconnectAsync();
		_ButtonEditor.Click += _ButtonEditor_Click;
		_ButtonClose.Click += (s, e) => Close();
		_Timer.Tick += async (s, e) => await _RefreshAsync();

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		options.Controls.AddRange([_CheckIdle, _CheckUser, _CheckBackground, _LabelInterval, _ComboInterval, _ButtonRefresh]);

		Panel details = new() { Dock = DockStyle.Fill };
		details.Controls.Add(_Query);
		details.Controls.Add(_LabelDetails);
		_Split.Panel1.Controls.Add(_GridSessions);
		_Split.Panel2.Controls.Add(details);
		_PageSessions.Controls.Add(_Split);
		_PageLocks.Controls.Add(_GridLocks);
		_Tabs.TabPages.AddRange([_PageSessions, _PageLocks]);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 6, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 5; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonCancelQuery, 1, 0);
		buttons.Controls.Add(_ButtonKill, 2, 0);
		buttons.Controls.Add(_ButtonDisconnect, 3, 0);
		buttons.Controls.Add(_ButtonEditor, 4, 0);
		buttons.Controls.Add(_ButtonClose, 5, 0);
		ListCommands.Attach(_GridSessions, _ButtonCancelQuery, _ButtonKill, _ButtonDisconnect, _ButtonEditor, _ButtonRefresh);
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


	/// <summary>Gets a statement on one line: runs of white space, also line breaks, become one space.</summary>
	/// <param name="query">Statement.</param>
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
	internal OracleActivity? _Snapshot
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


	/// <summary>Gets the selected session, NULL if none is selected.</summary>
	internal OracleSession? _SelectedSession
	{
		get { return (_GridSessions.CurrentRow?.Tag as OracleSession); }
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
			OracleActivity activity = await OracleActivity.LoadAsync(_Catalog, _CheckIdle.Checked, _CheckUser.Checked, _CheckBackground.Checked, _Closing.Token);
			if(IsDisposed) { return false; }

			_Activity = activity;
			_FillSessions();
			_FillLocks();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = "oracle:activity.status".LookUp("$count sessions, $active active, $blocked blocked · $time",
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
			_LabelStatus.Text = "oracle:activity.failed".LookUp("The activity could not be read: $message", ("message", ex.Message));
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


	/// <summary>Selects a session.</summary>
	/// <param name="sid">Session ID.</param>
	/// <returns>Returns TRUE if the session has been selected, FALSE if it is not shown.</returns>
	internal bool _SelectSession(int sid)
	{
		foreach(DataGridViewRow i in _GridSessions.Rows)
		{
			if((i.Tag as OracleSession)?.Sid != sid) { continue; }

			_GridSessions.CurrentCell = i.Cells[0];
			return true;
		}
		return false;
	}


	/// <summary>Cancels the statement of the selected session.</summary>
	/// <returns>Returns TRUE if the statement has been cancelled, FALSE if the session is not active or cancelling has failed.</returns>
	internal async Task<bool> _CancelQueryAsync()
	{
		if(_SelectedSession is not { IsActive: true, IsUser: true } session) { return false; }

		return await _SignalAsync(() => OracleActivity.CancelQueryAsync(_Catalog, session, _Closing.Token), session);
	}


	/// <summary>Kills the selected session after a confirmation.</summary>
	/// <returns>Returns TRUE if the session has been killed, FALSE if it has been cancelled or has failed.</returns>
	internal async Task<bool> _KillAsync()
	{
		if(_SelectedSession is not { IsUser: true } session) { return false; }

		if(_ShowMessages)
		{
			string text = "oracle:activity.killask".LookUp("Kill the session $sid of $user at once? Its connection is closed and its open transaction is rolled back.",
														   ("sid", session.Key), ("user", (session.User ?? session.Program)));
			if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { return false; }
		}
		return await _SignalAsync(() => OracleActivity.KillAsync(_Catalog, session, _Closing.Token), session);
	}


	/// <summary>Disconnects the selected session after a confirmation, when its transaction has ended.</summary>
	/// <returns>Returns TRUE if the session will be disconnected, FALSE if it has been cancelled or has failed.</returns>
	internal async Task<bool> _DisconnectAsync()
	{
		if(_SelectedSession is not { IsUser: true } session) { return false; }

		if(_ShowMessages)
		{
			string text = "oracle:activity.disconnectask".LookUp("Disconnect the session $sid of $user? Its connection is closed when its open transaction has ended.",
																 ("sid", session.Key), ("user", (session.User ?? session.Program)));
			if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { return false; }
		}
		return await _SignalAsync(() => OracleActivity.DisconnectAsync(_Catalog, session, _Closing.Token), session);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends a request to a session and reads the activity again.</summary>
	/// <param name="signal">Function that sends the request.</param>
	/// <param name="session">Session.</param>
	/// <returns>Returns TRUE if the request has been sent, otherwise returns FALSE.</returns>
	private async Task<bool> _SignalAsync(Func<Task<bool>> signal, OracleSession session)
	{
		string? error = null;
		bool rval = false;
		try
		{
			rval = await signal();
			if(!rval) { error = "oracle:activity.gone".LookUp("The session $sid no longer exists.", ("sid", session.Key)); }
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
		int sid = (_SelectedSession?.Sid ?? 0), first = Math.Max(0, _GridSessions.FirstDisplayedScrollingRowIndex);
		HashSet<int> blocking = _Activity!.Sessions.Where(m => m.BlockingSession is not null).Select(m => m.BlockingSession!.Value).ToHashSet();

		_GridSessions.SuspendLayout();
		_GridSessions.Rows.Clear();
		foreach(OracleSession i in _Activity.Sessions)
		{
			object?[] values = [i.Sid, i.Serial, (i.User ?? string.Empty), i.Application, i.Client, i.Status, i.StateDuration, i.TransactionDuration, i.Wait,
								(i.BlockingSession?.ToString(CultureInfo.CurrentCulture) ?? string.Empty), i.LockCount, _OneLine(i.Query)];
			int n = _GridSessions.Rows.Add(values!);
			DataGridViewRow row = _GridSessions.Rows[n];
			row.Tag = i;
			if(i.BlockingSession is not null) { row.DefaultCellStyle.ForeColor = _ErrorColor; }
			if(blocking.Contains(i.Sid)) { row.DefaultCellStyle.Font = (_BoldFont ??= new Font(_GridSessions.Font, FontStyle.Bold)); }
		}
		_Sort(_GridSessions);
		_GridSessions.ResumeLayout();

		if((sid == 0) || (!_SelectSession(sid)))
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
		string yes = "oracle:activity.yes".LookUp("yes");

		_GridLocks.Rows.Clear();
		foreach(OracleLock i in _Activity!.Locks.OrderBy(m => m.Granted).ThenBy(m => m.Sid))
		{
			int n = _GridLocks.Rows.Add(i.Sid, (i.Granted ? yes : "oracle:activity.waiting".LookUp("waiting")), i.LockType, i.Target, i.Mode, i.Duration,
										(i.IsBlocking ? yes : string.Empty), (_Activity.GetSession(i.Sid)?.User ?? string.Empty));
			_GridLocks.Rows[n].Tag = i;
			if(!i.Granted) { _GridLocks.Rows[n].DefaultCellStyle.ForeColor = _ErrorColor; }
		}
		_Sort(_GridLocks);
		if(_GridLocks.Rows.Count > 0) { _GridLocks.FirstDisplayedScrollingRowIndex = Math.Min(first, (_GridLocks.Rows.Count - 1)); }
		_GridLocks.ClearSelection();
	}


	/// <summary>Selects the locks of a session on the page "Locks".</summary>
	/// <param name="sid">Session ID.</param>
	private void _SelectLocks(int sid)
	{
		_GridLocks.ClearSelection();
		foreach(DataGridViewRow i in _GridLocks.Rows)
		{
			if((i.Tag as OracleLock)?.Sid == sid) { i.Selected = true; }
		}
	}


	/// <summary>Shows the details and the statement of the selected session.</summary>
	private void _ShowSelected()
	{
		if(_SelectedSession is not OracleSession session)
		{
			_LabelDetails.Text = string.Empty;
			_Query.Text = string.Empty;
		}
		else
		{
			List<string> parts = [session.Program];
			if(session.Service is string service) { parts.Add("oracle:activity.service".LookUp("service $name", ("name", service))); }
			if(session.Container is string container) { parts.Add("oracle:activity.container".LookUp("container $name", ("name", container))); }
			if(session.LogonTime is DateTime logon)
			{
				parts.Add("oracle:activity.started".LookUp("connected $time", ("time", logon.ToString("g", CultureInfo.CurrentCulture))));
			}
			if(session.TransactionStart is DateTime xact)
			{
				parts.Add("oracle:activity.xact".LookUp("transaction since $time", ("time", xact.ToString("T", CultureInfo.CurrentCulture))));
			}
			if(session.SqlId is string sqlId) { parts.Add("SQL_ID " + sqlId); }
			if((session.BlockingSession is not null) && (_Activity is not null))
			{
				parts.Add("oracle:activity.chain".LookUp("blocked by $sids", ("sids", string.Join(" → ", _Activity.GetBlockingChain(session.Sid)))));
			}
			if(session.WaitObject is string table) { parts.Add("oracle:activity.waitobject".LookUp("waits for a row of $name", ("name", table))); }
			_LabelDetails.Text = (session.Key + ": " + string.Join(" · ", parts));
			if(_Query.Text != session.Query) { _Query.Text = session.Query; }
		}
		_UpdateButtons();
	}


	/// <summary>Updates the buttons.</summary>
	private void _UpdateButtons()
	{
		OracleSession? session = _SelectedSession;
		_ButtonCancelQuery.Enabled = (session is { IsActive: true, IsUser: true });
		_ButtonKill.Enabled = (session is { IsUser: true });
		_ButtonDisconnect.Enabled = (session is { IsUser: true });
		_ButtonEditor.Enabled = ((session is not null) && (session.Query.Trim().Length > 0));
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
		_LastCurrentUser = _CheckUser.Checked;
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
		_SelectLocks(_SelectedSession?.Sid ?? 0);
	}


	/// <summary>"Copy Query to Editor" clicked: the statement of the selected session is inserted into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonEditor_Click(object? sender, EventArgs e)
	{
		if(_SelectedSession is not OracleSession session) { return; }

		_Context.CopyToEditor?.Invoke(session.Query.ReplaceLineEndings("\n").TrimEnd() + "\n");
	}
}
