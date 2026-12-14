namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "Process List…" of the servers of the MySQL family: the connections of the server
///          with their transactions and lock waits (<see cref="MySqlBaseProcessList"/>).</summary>
/// <remarks><para>The window is not modal, so queries can be run in the SQL windows while it is open; it closes with the window
///          that has opened it. It reads the process list again in the chosen interval (off, 1 to 30 seconds) and with Refresh
///          (F5); the selection, the sorting and the position in the list are kept.</para>
///          <para>Processes that wait for a lock are shown in the error color, processes that block others in bold. The statement of
///          the selected process is shown below the list. "Kill Query" stops its statement, "Kill Connection…" closes its
///          connection after a confirmation, "Copy Query to Editor" inserts the statement into the editor of the SQL window.</para>
///          <para>The connection of the explorer, which reads the list, is not shown.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ProcessListWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Intervals of the automatic refresh in seconds, 0 for off.</summary>
	private static readonly int[] _Intervals = [0, 1, 2, 5, 10, 30];

	/// <summary>Determines if idle connections are shown; kept for the session of the application.</summary>
	private static bool _LastIdle = true;

	/// <summary>Determines if only the connections of the database are shown; kept for the session of the application.</summary>
	private static bool _LastDatabase = false;

	/// <summary>Determines if the processes of the server are shown; kept for the session of the application.</summary>
	private static bool _LastSystem = false;

	/// <summary>Index of the interval; kept for the session of the application.</summary>
	private static int _LastInterval = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Database whose connections can be shown alone, NULL if the window has been opened for the server.</summary>
	private readonly string? _Database;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Show idle connections.</summary>
	private readonly CheckBox _CheckIdle = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Show only the connections of the database.</summary>
	private readonly CheckBox _CheckDatabase = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Show the processes of the server.</summary>
	private readonly CheckBox _CheckSystem = new() { AutoSize = true, Margin = new Padding(0, 4, 12, 0) };

	/// <summary>Label of the interval.</summary>
	private readonly Label _LabelInterval = new() { AutoSize = true, Margin = new Padding(12, 7, 4, 0) };

	/// <summary>Interval of the automatic refresh.</summary>
	private readonly ComboBox _ComboInterval = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80, Margin = new Padding(0, 2, 8, 0) };

	/// <summary>"Refresh" button.</summary>
	private readonly Button _ButtonRefresh = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };

	/// <summary>Splits the processes and the statement.</summary>
	private readonly SplitContainer _Split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Processes.</summary>
	private readonly DataGridView _GridProcesses = new()
	{
		Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
		SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
		AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, BorderStyle = BorderStyle.FixedSingle
	};

	/// <summary>Details of the selected process.</summary>
	private readonly Label _LabelDetails = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 4, 0, 4) };

	/// <summary>Statement of the selected process.</summary>
	private readonly SqlEditor _Query = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true, WordWrap = true, AutoCompletion = false,
												ParameterHelp = false, HighlightCurrentStatement = false, DetectUrls = false };

	/// <summary>Status line: the numbers of processes and the time of the snapshot, or an error.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Kill Query" button.</summary>
	private readonly Button _ButtonKillQuery = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Kill Connection" button.</summary>
	private readonly Button _ButtonKillConnection = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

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
	private MySqlBaseProcessList? _List;

	/// <summary>Determines if the process list is being read.</summary>
	private bool _Reading;

	/// <summary>Lock that lets one read of the process list run at a time; further reads wait for it.</summary>
	private readonly SemaphoreSlim _ReadLock = new(1, 1);

	/// <summary>Font of processes that block others, NULL before it is needed.</summary>
	private Font? _BoldFont;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database whose connections can be shown alone, NULL for the server.</param>
	/// <param name="context">Context of the command.</param>
	internal _ProcessListWindow(MySqlBaseCatalog catalog, string? database, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Database = database;
		_Context = context;
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);

		Name = "MySqlBaseProcessList";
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
		Text = "mysqlbase:processes.title".LookUp("Process List: $name", ("name", (database ?? catalog.Features.ProductName)));

		_CheckIdle.Text = "mysqlbase:processes.idle".LookUp("Show &idle connections");
		_CheckDatabase.Text = "mysqlbase:processes.database".LookUp("Only &database $name", ("name", (database ?? string.Empty)));
		_CheckSystem.Text = "mysqlbase:processes.system".LookUp("&Server processes");
		_LabelInterval.Text = "mysqlbase:processes.interval".LookUp("Refresh e&very:");
		_ButtonRefresh.Text = "mysqlbase:processes.refresh".LookUp("&Refresh");
		_ButtonKillQuery.Text = "mysqlbase:processes.killquery".LookUp("Kill &Query");
		_ButtonKillConnection.Text = "mysqlbase:processes.killconnection".LookUp("&Kill Connection…");
		_ButtonEditor.Text = "mysqlbase:processes.editor".LookUp("Copy Query to &Editor");
		_ButtonClose.Text = "mysqlbase:processes.close".LookUp("Close");
		foreach(int i in _Intervals)
		{
			_ComboInterval.Items.Add((i == 0) ? "mysqlbase:processes.off".LookUp("Off") : "mysqlbase:processes.seconds".LookUp("$count s", ("count", i.ToString(CultureInfo.CurrentCulture))));
		}

		_CheckIdle.Checked = _LastIdle;
		_CheckDatabase.Checked = (_LastDatabase && (database is not null));
		_CheckDatabase.Visible = (database is not null);
		_CheckSystem.Checked = _LastSystem;
		_ComboInterval.SelectedIndex = Math.Clamp(_LastInterval, 0, (_Intervals.Length - 1));

		_AddColumn("id", "mysqlbase:processes.col.id", "ID", typeof(long), 60);
		_AddColumn("user", "mysqlbase:processes.col.user", "User", typeof(string), 100);
		_AddColumn("host", "mysqlbase:processes.col.host", "Host", typeof(string), 130);
		_AddColumn("database", "mysqlbase:processes.col.database", "Database", typeof(string), 100);
		_AddColumn("command", "mysqlbase:processes.col.command", "Command", typeof(string), 80);
		_AddColumn("state", "mysqlbase:processes.col.state", "State", typeof(string), 150);
		_AddColumn("time", "mysqlbase:processes.col.time", "Time", typeof(TimeSpan), 70);
		_AddColumn("transaction", "mysqlbase:processes.col.transaction", "Transaction", typeof(TimeSpan), 80);
		_AddColumn("rows", "mysqlbase:processes.col.rows", "Locked rows", typeof(long), 70);
		_AddColumn("blockedby", "mysqlbase:processes.col.blockedby", "Blocked by", typeof(string), 80);
		_AddColumn("progress", "mysqlbase:processes.col.progress", "Progress", typeof(string), 70).Visible = maria;
		_FillColumn(_AddColumn("query", "mysqlbase:processes.col.query", "Query", typeof(string), 300));

		_Query.Language = catalog.Provider.Language;
		context.Configure(_Query);
		_Query.ReadOnly = true;

		_CheckIdle.CheckedChanged += _Option_Changed;
		_CheckDatabase.CheckedChanged += _Option_Changed;
		_CheckSystem.CheckedChanged += _Option_Changed;
		_ComboInterval.SelectedIndexChanged += _ComboInterval_SelectedIndexChanged;
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_GridProcesses.SelectionChanged += (s, e) => _ShowSelected();
		_GridProcesses.CellFormatting += _GridProcesses_CellFormatting;
		_ButtonKillQuery.Click += async (s, e) => await _KillQueryAsync();
		_ButtonKillConnection.Click += async (s, e) => await _KillConnectionAsync();
		_ButtonEditor.Click += _ButtonEditor_Click;
		_ButtonClose.Click += (s, e) => Close();
		_Timer.Tick += async (s, e) => await _RefreshAsync();

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		options.Controls.AddRange([_CheckIdle, _CheckDatabase, _CheckSystem, _LabelInterval, _ComboInterval, _ButtonRefresh]);

		Panel details = new() { Dock = DockStyle.Fill };
		details.Controls.Add(_Query);
		details.Controls.Add(_LabelDetails);
		_Split.Panel1.Controls.Add(_GridProcesses);
		_Split.Panel2.Controls.Add(details);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 4; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonKillQuery, 1, 0);
		buttons.Controls.Add(_ButtonKillConnection, 2, 0);
		buttons.Controls.Add(_ButtonEditor, 3, 0);
		buttons.Controls.Add(_ButtonClose, 4, 0);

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

	/// <summary>Opens the window for the server or a database.</summary>
	/// <param name="item">Server or database item.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window; it is shown and reads the process list.</returns>
	internal static _ProcessListWindow _Show(ICatalogItem item, CatalogCommandContext context)
	{
		_ProcessListWindow rval = new((MySqlBaseCatalog) item.Catalog, ((item is MySqlBaseDatabaseItem) ? item.Name : null), context);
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

	/// <summary>Gets a statement on one line: runs of white space, also line breaks, become one space.</summary>
	/// <param name="query">Statement.</param>
	/// <returns>Returns the text, at most 300 characters.</returns>
	private static string _OneLine(string query)
	{
		string rval = string.Join(' ', query.Split((char[]) null!, StringSplitOptions.RemoveEmptyEntries));
		return ((rval.Length > 300) ? (rval[..300] + "…") : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current snapshot, NULL before the first one has been read.</summary>
	internal MySqlBaseProcessList? _Snapshot
	{
		get { return _List; }
	}


	/// <summary>Gets the grid of the processes.</summary>
	internal DataGridView _Processes
	{
		get { return _GridProcesses; }
	}


	/// <summary>Gets the check box "Only database".</summary>
	internal CheckBox _DatabaseBox
	{
		get { return _CheckDatabase; }
	}


	/// <summary>Gets the check box "Show idle connections".</summary>
	internal CheckBox _IdleBox
	{
		get { return _CheckIdle; }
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


	/// <summary>Gets the ID of the selected process, 0 if none is selected.</summary>
	internal long _SelectedId
	{
		get { return ((_GridProcesses.CurrentRow?.Tag as MySqlBaseProcess)?.Id ?? 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the process list and shows it.</summary>
	/// <returns>Returns TRUE if it has been read, FALSE if it has failed or the window has been closed.</returns>
	/// <remarks>A read that is requested while the list is being read, for example because an option has been changed, waits
	///          for that read and then reads the list again with the current options.</remarks>
	internal async Task<bool> _RefreshAsync()
	{
		if(IsDisposed) { return false; }

		await _ReadLock.WaitAsync();
		if(IsDisposed)
		{
			_ReadLock.Release();
			return false;
		}

		_Reading = true;
		_Timer.Stop();
		try
		{
			MySqlBaseProcessList list = await MySqlBaseProcessList.LoadAsync(_Catalog, _CheckIdle.Checked, (_CheckDatabase.Checked ? _Database : null), _CheckSystem.Checked, _Closing.Token);
			if(IsDisposed) { return false; }

			_List = list;
			_Fill();
			_LabelStatus.ForeColor = ForeColor;
			_LabelStatus.Text = "mysqlbase:processes.status".LookUp("$count connections, $active active, $blocked waiting for locks · $time",
																   ("count", list.Processes.Count.ToString(CultureInfo.CurrentCulture)),
																   ("active", list.ActiveCount.ToString(CultureInfo.CurrentCulture)),
																   ("blocked", list.BlockedCount.ToString(CultureInfo.CurrentCulture)),
																   ("time", list.Time.ToString("T", CultureInfo.CurrentCulture)));
			if(!list.LocksAvailable)
			{
				_LabelStatus.Text += (" · " + "mysqlbase:processes.nolocks".LookUp("transactions and locks need the PROCESS privilege"));
			}
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_LabelStatus.ForeColor = _ErrorColor;
			_LabelStatus.Text = "mysqlbase:processes.failed".LookUp("The process list could not be read: $message", ("message", ex.Message));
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
			_ReadLock.Release();
		}
	}


	/// <summary>Selects a process.</summary>
	/// <param name="id">ID.</param>
	/// <returns>Returns TRUE if the process has been selected, FALSE if it is not shown.</returns>
	internal bool _SelectProcess(long id)
	{
		foreach(DataGridViewRow i in _GridProcesses.Rows)
		{
			if((i.Tag as MySqlBaseProcess)?.Id != id) { continue; }

			_GridProcesses.CurrentCell = i.Cells[0];
			return true;
		}
		return false;
	}


	/// <summary>Kills the statement of the selected process.</summary>
	/// <returns>Returns TRUE if the statement has been killed, FALSE if the process is idle or killing has failed.</returns>
	internal async Task<bool> _KillQueryAsync()
	{
		if((_GridProcesses.CurrentRow?.Tag is not MySqlBaseProcess process) || process.IsIdle) { return false; }

		long id = process.Id;
		return await _KillAsync(() => MySqlBaseProcessList.KillQueryAsync(_Catalog, id, _Closing.Token), id);
	}


	/// <summary>Kills the connection of the selected process after a confirmation.</summary>
	/// <returns>Returns TRUE if the connection has been killed, FALSE if it has been cancelled or has failed.</returns>
	internal async Task<bool> _KillConnectionAsync()
	{
		if(_GridProcesses.CurrentRow?.Tag is not MySqlBaseProcess process) { return false; }

		if(_ShowMessages)
		{
			string text = "mysqlbase:processes.killask".LookUp("Kill the connection $id of $user? It is closed and its open transaction is rolled back.",
															  ("id", process.Id.ToString(CultureInfo.CurrentCulture)), ("user", process.User));
			if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { return false; }
		}
		return await _KillAsync(() => MySqlBaseProcessList.KillConnectionAsync(_Catalog, process.Id, _Closing.Token), process.Id);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lets a column fill the free width of its grid, but not get narrower than it is: when the other columns do not fit,
	///          the grid scrolls instead.</summary>
	/// <param name="column">Column.</param>
	private static void _FillColumn(DataGridViewColumn column)
	{
		column.MinimumWidth = column.Width;
		column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
	}


	/// <summary>Adds a column to the grid.</summary>
	/// <param name="name">Name of the column.</param>
	/// <param name="key">Locale key of the header.</param>
	/// <param name="text">Default text of the header.</param>
	/// <param name="type">Type of the values.</param>
	/// <param name="width">Width.</param>
	/// <returns>Returns the column.</returns>
	private DataGridViewColumn _AddColumn(string name, string key, string text, Type type, int width)
	{
		DataGridViewTextBoxColumn rval = new() { Name = name, HeaderText = key.LookUp(text), ValueType = type, Width = width, SortMode = DataGridViewColumnSortMode.Automatic };
		if((type == typeof(long)) || (type == typeof(TimeSpan))) { rval.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
		_GridProcesses.Columns.Add(rval);
		return rval;
	}


	/// <summary>Kills a statement or connection and reads the process list again.</summary>
	/// <param name="kill">Function that kills.</param>
	/// <param name="id">ID of the process.</param>
	/// <returns>Returns TRUE if it has been killed, otherwise returns FALSE.</returns>
	private async Task<bool> _KillAsync(Func<Task<bool>> kill, long id)
	{
		string? error = null;
		bool rval = false;
		try
		{
			rval = await kill();
			if(!rval) { error = "mysqlbase:processes.gone".LookUp("The connection $id no longer exists.", ("id", id.ToString(CultureInfo.CurrentCulture))); }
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


	/// <summary>Fills the list of the processes; the selection, the sorting and the position are kept.</summary>
	private void _Fill()
	{
		long id = _SelectedId;
		int first = Math.Max(0, _GridProcesses.FirstDisplayedScrollingRowIndex);
		HashSet<long> blocking = _List!.Processes.SelectMany(m => m.BlockedBy).ToHashSet();

		_GridProcesses.SuspendLayout();
		_GridProcesses.Rows.Clear();
		foreach(MySqlBaseProcess i in _List.Processes)
		{
			object?[] values = [i.Id, i.User, i.Host, (i.Database ?? string.Empty), i.Command, (i.State ?? string.Empty), i.Time, i.TransactionDuration, i.RowsLocked,
								string.Join(", ", i.BlockedBy), ((i.Progress is double p) ? (p.ToString("0.0", CultureInfo.CurrentCulture) + " %") : string.Empty), _OneLine(i.Query)];
			int n = _GridProcesses.Rows.Add(values!);
			DataGridViewRow row = _GridProcesses.Rows[n];
			row.Tag = i;
			if(i.BlockedBy.Count > 0) { row.DefaultCellStyle.ForeColor = _ErrorColor; }
			if(blocking.Contains(i.Id)) { row.DefaultCellStyle.Font = (_BoldFont ??= new Font(_GridProcesses.Font, FontStyle.Bold)); }
		}
		if(_GridProcesses.SortedColumn is DataGridViewColumn column)
		{
			_GridProcesses.Sort(column, ((_GridProcesses.SortOrder == SortOrder.Descending) ? System.ComponentModel.ListSortDirection.Descending
																						  : System.ComponentModel.ListSortDirection.Ascending));
		}
		_GridProcesses.ResumeLayout();

		if((id == 0) || (!_SelectProcess(id)))
		{
			if(_GridProcesses.Rows.Count > 0) { _GridProcesses.CurrentCell = _GridProcesses.Rows[0].Cells[0]; }
		}
		if(_GridProcesses.Rows.Count > 0) { _GridProcesses.FirstDisplayedScrollingRowIndex = Math.Min(first, (_GridProcesses.Rows.Count - 1)); }
		_ShowSelected();
	}


	/// <summary>Shows the details and the statement of the selected process.</summary>
	private void _ShowSelected()
	{
		if(_GridProcesses.CurrentRow?.Tag is not MySqlBaseProcess process)
		{
			_LabelDetails.Text = string.Empty;
			_Query.Text = string.Empty;
		}
		else
		{
			List<string> parts = [process.User + "@" + process.Host];
			if(process.TransactionStart is DateTime start)
			{
				parts.Add("mysqlbase:processes.transaction".LookUp("transaction $state since $time", ("state", (process.TransactionState ?? string.Empty)),
																   ("time", start.ToString("T", CultureInfo.CurrentCulture))));
			}
			if(process.RowsModified is long modified)
			{
				parts.Add("mysqlbase:processes.modified".LookUp("$count rows modified", ("count", modified.ToString("N0", CultureInfo.CurrentCulture))));
			}
			if((process.BlockedBy.Count > 0) && (_List is not null))
			{
				parts.Add("mysqlbase:processes.chain".LookUp("blocked by $ids", ("ids", string.Join(" → ", _List.GetBlockingChain(process.Id)))));
			}
			_LabelDetails.Text = (process.Id.ToString(CultureInfo.CurrentCulture) + ": " + string.Join(" · ", parts));
			if(_Query.Text != process.Query) { _Query.Text = process.Query; }
		}
		_UpdateButtons();
	}


	/// <summary>Updates the buttons.</summary>
	private void _UpdateButtons()
	{
		MySqlBaseProcess? process = (_GridProcesses.CurrentRow?.Tag as MySqlBaseProcess);
		_ButtonKillQuery.Enabled = ((process is not null) && (!process.IsIdle) && (!process.IsSystem));
		_ButtonKillConnection.Enabled = (process is not null);
		_ButtonEditor.Enabled = ((process is not null) && (process.Query.Trim().Length > 0));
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
		if(_Database is not null) { _LastDatabase = _CheckDatabase.Checked; }
		_LastSystem = _CheckSystem.Checked;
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

	/// <summary>Option changed: the process list is read again.</summary>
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
	private void _GridProcesses_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
	{
		if(e.Value is TimeSpan t)
		{
			e.Value = _FormatDuration(t);
			e.FormattingApplied = true;
		}
	}


	/// <summary>"Copy Query to Editor" clicked: the statement of the selected process is inserted into the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonEditor_Click(object? sender, EventArgs e)
	{
		if(_GridProcesses.CurrentRow?.Tag is not MySqlBaseProcess process) { return; }

		_Context.CopyToEditor?.Invoke(process.Query.ReplaceLineEndings("\n").TrimEnd() + "\n");
	}
}
