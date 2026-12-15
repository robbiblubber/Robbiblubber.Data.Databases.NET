namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the table editor: a window that shows the rows of one table for editing (Explorer &gt; Edit
///          Data…, Data &gt; Edit Table…).</summary>
/// <remarks><para>The window belongs to an SQL window and works with a session of its own, like a script tab: a clone of the
///          connection, an interpreter, a transaction and a transaction mode. It neither blocks scripts of the SQL window nor is
///          it blocked by them.</para>
///          <para>The rows are read with <see cref="ISqlInterpreter.GetTableQueryAsync"/>, with the filter, the order and the
///          limit at the top; a click on a column header sorts by the column. The table is edited at once. Apply, Discard,
///          Commit and Rollback are at the bottom, the status bar shows the transaction, the rows and the pending changes.</para>
///          <para>Closing asks to apply pending changes, then to commit uncommitted changes. Refresh asks to apply pending
///          changes.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TableEditorWindow: Form, _ISearchWindow
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>SQL window.</summary>
	private readonly _SqlWindow _Owner;

	/// <summary>Saves and restores the position and size of the window; all editors share them.</summary>
	private readonly WindowLayoutProvider _Layout;

	/// <summary>Clone of the connection, the session of the window; NULL after it has been released.</summary>
	private IDbProvider? _Provider;

	/// <summary>Interpreter of the session.</summary>
	private readonly ISqlInterpreter _Interpreter;

	/// <summary>Transaction log of the session.</summary>
	private readonly SqlTransactionLog _TransactionLog = new();

	/// <summary>Transaction mode.</summary>
	private SqlTransactionMode _Mode = SqlTransactionMode.AUTO_COMMIT;

	/// <summary>Cancellation of the statement that is running, NULL if none.</summary>
	private CancellationTokenSource? _Running = null;

	/// <summary>Task of the statement that is running, NULL if none.</summary>
	private Task? _RunTask = null;

	/// <summary>Determines if the window is being closed.</summary>
	private bool _Closing = false;

	/// <summary>Determines if the session has been released and the window can close.</summary>
	private bool _Released = false;

	/// <summary>Column the rows are sorted by with a click on its header, NULL if the order has been typed.</summary>
	private string? _SortColumn = null;

	/// <summary>Determines if the rows are sorted descending by <see cref="_SortColumn"/>.</summary>
	private bool _SortDescending = false;

	/// <summary>Order the column header has set.</summary>
	private string? _SortText = null;

	/// <summary>Filter label.</summary>
	private readonly Label _LabelFilter = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 4, 0) };

	/// <summary>Filter (<c>WHERE</c>).</summary>
	private readonly TextBox _TextFilter = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0) };

	/// <summary>Order label.</summary>
	private readonly Label _LabelOrder = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 4, 0) };

	/// <summary>Order (<c>ORDER BY</c>), with the columns as suggestions.</summary>
	private readonly ComboBox _TextOrder = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), DropDownStyle = ComboBoxStyle.DropDown,
												   AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems,
												   MaxDropDownItems = 16 };

	/// <summary>Limit label.</summary>
	private readonly Label _LabelLimit = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 4, 0) };

	/// <summary>Limit: the maximum number of rows, 0 for all.</summary>
	private readonly NumericUpDown _NumberLimit = new() { Minimum = 0, Maximum = 10000000, Width = 80, ThousandsSeparator = true, Anchor = AnchorStyles.Left,
														  Margin = new Padding(0, 0, 12, 0) };

	/// <summary>"Execute" button.</summary>
	private readonly Button _ButtonExecute = new() { AutoSize = true, MinimumSize = new Size(84, 25), UseVisualStyleBackColor = true, Margin = new Padding(0) };

	/// <summary>Rows.</summary>
	private readonly SqlResultView _Results = new() { Dock = DockStyle.Fill, OutputVisible = false, LogVisible = false, TransactionLogVisible = false };

	/// <summary>"Auto-commit" check box.</summary>
	private readonly CheckBox _CheckAutoCommit = new() { AutoSize = true, Checked = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 12, 0) };

	/// <summary>"Apply" button.</summary>
	private readonly Button _ButtonApply = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Discard" button.</summary>
	private readonly Button _ButtonDiscard = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Commit" button.</summary>
	private readonly Button _ButtonCommit = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(24, 0, 0, 0) };

	/// <summary>"Rollback" button.</summary>
	private readonly Button _ButtonRollback = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Status bar.</summary>
	private readonly StatusStrip _Status = new() { SizingGrip = true, ShowItemToolTips = true };

	/// <summary>Transaction state.</summary>
	private readonly ToolStripStatusLabel _LabelTransaction = new() { ImageAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText };

	/// <summary>Rows and pending changes.</summary>
	private readonly ToolStripStatusLabel _LabelEdits = new() { Margin = new Padding(8, 3, 0, 2) };

	/// <summary>Message.</summary>
	private readonly ToolStripStatusLabel _LabelMessage = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(8, 3, 0, 2) };

	/// <summary>Tool tips of the filter, the order and the limit.</summary>
	private readonly ToolTip _Tip = new();

	/// <summary>Context menu of the rows.</summary>
	private readonly ContextMenuStrip _TableMenu = new() { ShowItemToolTips = true };

	/// <summary>Apply Changes.</summary>
	private readonly ToolStripMenuItem _TableMenuApply = new() { ShortcutKeyDisplayString = "Ctrl+S" };

	/// <summary>Discard Changes.</summary>
	private readonly ToolStripMenuItem _TableMenuDiscard = new();

	/// <summary>Show SQL.</summary>
	private readonly ToolStripMenuItem _TableMenuShowSql = new();

	/// <summary>Add Row.</summary>
	private readonly ToolStripMenuItem _TableMenuAddRow = new() { ShortcutKeyDisplayString = "Ins" };

	/// <summary>Delete Rows.</summary>
	private readonly ToolStripMenuItem _TableMenuDeleteRows = new() { ShortcutKeyDisplayString = "Del" };

	/// <summary>Set NULL.</summary>
	private readonly ToolStripMenuItem _TableMenuSetNull = new() { ShortcutKeyDisplayString = "Ctrl+0" };

	/// <summary>Revert.</summary>
	private readonly ToolStripMenuItem _TableMenuRevert = new();

	/// <summary>Edit Value.</summary>
	private readonly ToolStripMenuItem _TableMenuEditValue = new() { ShortcutKeyDisplayString = "Shift+F2" };

	/// <summary>Load from File.</summary>
	private readonly ToolStripMenuItem _TableMenuLoadValue = new();

	/// <summary>Save to File.</summary>
	private readonly ToolStripMenuItem _TableMenuSaveValue = new();

	/// <summary>Execute in the context menu.</summary>
	private readonly ToolStripMenuItem _TableMenuExecute = new() { ShortcutKeyDisplayString = "F5" };

	/// <summary>Main menu.</summary>
	private readonly MenuStrip _Menu = new();

	/// <summary>Edit commands of the Edit menu.</summary>
	private readonly EditCommandProvider _Edit = new();

	/// <summary>Menu items and the locale keys and default texts of their texts.</summary>
	private readonly List<(ToolStripItem Item, string Key, string Text)> _MenuTexts = [];

	/// <summary>Query &gt; Execute.</summary>
	private ToolStripMenuItem _MenuQueryExecute = null!;

	/// <summary>Query &gt; Commit.</summary>
	private ToolStripMenuItem _MenuQueryCommit = null!;

	/// <summary>Query &gt; Rollback.</summary>
	private ToolStripMenuItem _MenuQueryRollback = null!;

	/// <summary>Query &gt; Auto-Commit.</summary>
	private ToolStripMenuItem _MenuQueryAutoCommit = null!;

	/// <summary>Separator before Query &gt; Commit.</summary>
	private readonly ToolStripSeparator _MenuQuerySep1 = new();

	/// <summary>Separator before Query &gt; Auto-Commit.</summary>
	private readonly ToolStripSeparator _MenuQuerySep2 = new();

	/// <summary>Data &gt; Apply Changes.</summary>
	private ToolStripMenuItem _MenuDataApply = null!;

	/// <summary>Data &gt; Discard Changes.</summary>
	private ToolStripMenuItem _MenuDataDiscard = null!;

	/// <summary>Data &gt; Show SQL.</summary>
	private ToolStripMenuItem _MenuDataShowSql = null!;

	/// <summary>Data &gt; Add Row.</summary>
	private ToolStripMenuItem _MenuDataAddRow = null!;

	/// <summary>Data &gt; Delete Rows.</summary>
	private ToolStripMenuItem _MenuDataDeleteRows = null!;

	/// <summary>Data &gt; Set NULL.</summary>
	private ToolStripMenuItem _MenuDataSetNull = null!;

	/// <summary>Data &gt; Revert.</summary>
	private ToolStripMenuItem _MenuDataRevert = null!;

	/// <summary>Data &gt; Edit Value.</summary>
	private ToolStripMenuItem _MenuDataEditValue = null!;

	/// <summary>Data &gt; Load from File.</summary>
	private ToolStripMenuItem _MenuDataLoadValue = null!;

	/// <summary>Data &gt; Save to File.</summary>
	private ToolStripMenuItem _MenuDataSaveValue = null!;

	/// <summary>View &gt; Run Log.</summary>
	private ToolStripMenuItem _MenuViewLog = null!;

	/// <summary>Edit &gt; Find Previous; it is hidden while the menu is open.</summary>
	private ToolStripMenuItem _MenuEditFindPrevious = null!;

	/// <summary>Search target the last match has been found in, NULL if none.</summary>
	private object? _FindKey = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">SQL window; it must have a connection.</param>
	/// <param name="table">Table.</param>
	internal _TableEditorWindow(_SqlWindow owner, ITableItem table): base()
	{
		_Owner = owner;
		_Table = table;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(900, 560);
		MinimumSize = new Size(480, 300);
		ShowInTaskbar = true;
		StartPosition = FormStartPosition.Manual;
		KeyPreview = true;
		Icon = _Program._Icon;

		Rectangle area = Screen.FromControl(owner).WorkingArea;
		Location = new Point(Math.Max(area.Left, owner.Left + ((owner.Width - Width) / 2)), Math.Max(area.Top, owner.Top + ((owner.Height - Height) / 2)));
		_Layout = new WindowLayoutProvider(this) { ConfigFile = _Settings._LayoutFileName, LayoutName = nameof(_TableEditorWindow), AutoRestore = owner._LayoutEnabled,
												   AutoSave = owner._LayoutEnabled };
		Shown += _TableEditorWindow_Shown;
		Disposed += (s, e) => _Layout.Dispose();

		_Provider = owner._Connection!.Clone();
		_Provider.StateChanged += _Provider_StateChanged;
		_Provider.TransactionChanged += _Provider_TransactionChanged;
		_Interpreter = _Provider.CreateInterpreter();
		if(!_Interpreter.Language.SupportsTransactions) { _Mode = SqlTransactionMode.AUTO_COMMIT; }
		_Interpreter.TransactionMode = _Mode;
		_Interpreter.TransactionLog = _TransactionLog;

		_Results.Language = _Provider.Language;
		_Results.EditTargetFactory = _GetEditTargetAsync;
		_Results.RowCommandInterpreter = () => _Interpreter;
		_Results.ConfigureRowCommand = owner._ConfigureRowCommand;
		_Results.FixedTables = true;
		_Results.EditImmediately = true;
		_Results.TableContextMenuStrip = _TableMenu;
		_Results.SyntaxHighlighting = _Settings._SyntaxHighlighting;
		_Results.BoldKeywords = _Settings._BoldKeywords;
		_Results.AlternatingRowColors = _Settings._AlternatingRows;
		_Results.OutputZoom = _Settings._OutputZoom;
		_Results.TableZoom = _Settings._TableZoom;
		_Results.OutputZoomChanged += (s, e) => _Settings._SetZoom(output: _Results.OutputZoom);
		_Results.TableZoomChanged += (s, e) => _Settings._SetZoom(tables: _Results.TableZoom);
		_Settings._ApplyColors(_Results.SyntaxColors);
		_Results.EditStateChanged += _Results_EditStateChanged;
		_Results.ApplyRequested += _Results_ApplyRequested;
		_Results.ColumnHeaderClicked += _Results_ColumnHeaderClicked;
		_Results.Activation = SqlResultActivation.TABLE;

		_NumberLimit.Value = Math.Min(_NumberLimit.Maximum, _Settings._MaxRows);
		_TextFilter.KeyDown += _Text_KeyDown;
		_TextOrder.KeyDown += _Text_KeyDown;
		_NumberLimit.KeyDown += _Text_KeyDown;
		_ButtonExecute.Click += _ButtonExecute_Click;
		_ButtonClose.Click += _ButtonClose_Click;
		_CheckAutoCommit.Click += _CheckAutoCommit_Click;
		_CheckAutoCommit.AutoCheck = false;
		_ButtonApply.Click += _ButtonApply_Click;
		_ButtonDiscard.Click += _ButtonDiscard_Click;
		_ButtonCommit.Click += _ButtonCommit_Click;
		_ButtonRollback.Click += _ButtonRollback_Click;

		_TableMenuApply.Click += _ButtonApply_Click;
		_TableMenuDiscard.Click += _ButtonDiscard_Click;
		_TableMenuShowSql.Click += _TableMenuShowSql_Click;
		_TableMenuAddRow.Click += (s, e) => _Results.AddRowSelected();
		_TableMenuDeleteRows.Click += (s, e) => _Results.DeleteSelectedRows();
		_TableMenuSetNull.Click += (s, e) => _Results.SetNullSelected();
		_TableMenuRevert.Click += (s, e) => _Results.RevertSelected();
		_TableMenuEditValue.Click += (s, e) => _Results.EditValueSelected();
		_TableMenuLoadValue.Click += (s, e) => _ValueFiles._Load(this, _Results, _ShowMessage);
		_TableMenuSaveValue.Click += (s, e) => _ValueFiles._Save(this, _Results, _ShowMessage);
		_TableMenuExecute.Click += _ButtonExecute_Click;
		(ToolStripItem Item, string Image)[] images = [(_TableMenuApply, "_MenuDataApply"), (_TableMenuDiscard, "_MenuDataDiscard"),
													   (_TableMenuShowSql, "_MenuDataShowSql"), (_TableMenuAddRow, "_MenuDataAddRow"),
													   (_TableMenuDeleteRows, "_MenuDataDeleteRows"), (_TableMenuSetNull, "_MenuDataSetNull"),
													   (_TableMenuRevert, "_MenuEditUndo"), (_TableMenuEditValue, "_MenuDataEditValue"),
													   (_TableMenuLoadValue, "_MenuFileOpenFile"), (_TableMenuSaveValue, "_MenuFileSave"),
													   (_TableMenuExecute, "_MenuQueryExecute")];
		foreach((ToolStripItem item, string image) in images) { _DarkImages._Set(item, image); }
		_TableMenu.Items.AddRange([_TableMenuApply, _TableMenuDiscard, _TableMenuShowSql, new ToolStripSeparator(), _TableMenuAddRow,
								   _TableMenuDeleteRows, _TableMenuSetNull, _TableMenuRevert, new ToolStripSeparator(), _TableMenuEditValue, _TableMenuLoadValue,
								   _TableMenuSaveValue, new ToolStripSeparator(), _TableMenuExecute]);
		_TableMenu.Opening += _TableMenu_Opening;

		TableLayoutPanel top = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 7, RowCount = 1, Padding = new Padding(8, 8, 8, 6) };
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.Controls.Add(_LabelFilter, 0, 0);
		top.Controls.Add(_TextFilter, 1, 0);
		top.Controls.Add(_LabelOrder, 2, 0);
		top.Controls.Add(_TextOrder, 3, 0);
		top.Controls.Add(_LabelLimit, 4, 0);
		top.Controls.Add(_NumberLimit, 5, 0);
		top.Controls.Add(_ButtonExecute, 6, 0);

		TableLayoutPanel bottom = new() { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2, RowCount = 1, Padding = new Padding(8, 6, 8, 8) };
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Right };
		buttons.Controls.AddRange([_ButtonApply, _ButtonDiscard, _ButtonCommit, _ButtonRollback, _ButtonClose]);
		bottom.Controls.Add(_CheckAutoCommit, 0, 0);
		bottom.Controls.Add(buttons, 1, 0);

		Panel middle = new() { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 8, 0) };
		middle.Controls.Add(_Results);

		_Status.Items.AddRange([_LabelTransaction, _LabelEdits, _LabelMessage]);

		Controls.Add(middle);
		Controls.Add(bottom);
		Controls.Add(top);
		Controls.Add(_Status);
		_CreateMenu();
		Controls.Add(_Menu);
		MainMenuStrip = _Menu;
		_Edit.ContainerControl = this;

		Locale.LocaleChanged += _Locale_LocaleChanged;
		_Settings._ZoomChanged += _Settings_ZoomChanged;
		_UpdateTexts();
		_UpdateState();
		ActiveControl = _Results;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	internal ITableItem _Table
	{
		get;
	}


	/// <summary>Gets the SQL window the editor belongs to.</summary>
	internal _SqlWindow _SqlWindow
	{
		get { return _Owner; }
	}


	/// <summary>Gets the rows.</summary>
	internal SqlResultView _ResultView
	{
		get { return _Results; }
	}


	/// <summary>Gets the clone of the connection the window works with, NULL after it has been released.</summary>
	internal IDbProvider? _Session
	{
		get { return _Provider; }
	}


	/// <summary>Gets the transaction mode.</summary>
	internal SqlTransactionMode _TransactionMode
	{
		get { return _Mode; }
	}


	/// <summary>Gets if a statement is running.</summary>
	internal bool _IsRunning
	{
		get { return (_Running is not null); }
	}


	/// <summary>Gets if the session has an open transaction.</summary>
	internal bool _HasTransaction
	{
		get { return (_Provider?.Transaction is not null); }
	}


	/// <summary>Gets if the open transaction has uncommitted changes.</summary>
	internal bool _HasChanges
	{
		get { return (_HasTransaction && (_TransactionLog.OpenCount > 0)); }
	}


	/// <summary>Gets the number of uncommitted changes.</summary>
	internal int _ChangeCount
	{
		get { return (_HasTransaction ? _TransactionLog.OpenCount : 0); }
	}


	/// <summary>Gets the text of the status bar.</summary>
	internal string _StatusText
	{
		get { return _LabelMessage.Text ?? string.Empty; }
	}


	/// <summary>Gets the text of the rows and the pending changes in the status bar.</summary>
	internal string _StatusEditsText
	{
		get { return _LabelEdits.Text ?? string.Empty; }
	}


	/// <summary>Gets or sets the filter.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _Filter
	{
		get { return _TextFilter.Text; }
		set { _TextFilter.Text = value; }
	}


	/// <summary>Gets or sets the order.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _Order
	{
		get { return _TextOrder.Text; }
		set { _TextOrder.Text = value; }
	}


	/// <summary>Gets the suggestions of the order.</summary>
	internal IReadOnlyList<string> _OrderSuggestions
	{
		get { return _TextOrder.Items.Cast<object>().Select(m => m.ToString() ?? string.Empty).ToList(); }
	}


	/// <summary>Gets or sets the limit, 0 for all rows.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _Limit
	{
		get { return (int) _NumberLimit.Value; }
		set { _NumberLimit.Value = Math.Clamp(value, 0, (int) _NumberLimit.Maximum); }
	}


	/// <summary>Gets or sets the answer to the questions about pending changes and uncommitted changes, for tests; NULL to
	///          ask.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal DialogResult? _AnswerForTest
	{
		get; set;
	}


	/// <summary>Gets or sets the function that replaces the error message box, for tests; NULL to show it.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Action<string>? _ErrorForTest
	{
		get; set;
	}


	/// <summary>Gets the task of the last refresh, for tests.</summary>
	internal Task<bool>? _LoadTask
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key that identifies the table of an editor window among the editors of an SQL window.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the key.</returns>
	internal static string _GetKey(ITableItem table)
	{
		return (string.IsNullOrEmpty(table.QualifiedName) ? table.Name : table.QualifiedName);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the rows of the table again, with the filter, the order and the limit; pending changes are applied first,
	///          or discarded, on request.</summary>
	/// <returns>Returns TRUE if the rows have been read, otherwise returns FALSE; the error has been shown.</returns>
	internal async Task<bool> _RefreshAsync()
	{
		if((_Running is not null) || (_Provider is null) || _Closing) { return false; }
		if(!_Results.EndCellEdit())
		{
			_ShowMessage("rqoon:editor.invalid".LookUp("Not refreshed: the cell that is edited has no valid value."));
			return false;
		}
		if(!await _ConfirmPendingAsync("rqoon:editor.replace".LookUp("The table has pending changes. Apply them before the rows are read again?"))) { return false; }

		string query;
		try
		{
			query = await _Interpreter.GetTableQueryAsync(_Table, _TextFilter.Text, _TextOrder.Text);
		}
		catch(Exception ex)
		{
			_ShowError("rqoon:editor.queryfailed".LookUp("The rows could not be read: $MESSAGE", ("MESSAGE", ex.Message)));
			return false;
		}
		if(IsDisposed || (_Running is not null)) { return false; }

		CancellationTokenSource cts = new();
		_Running = cts;
		try
		{
			if(!await _OpenAsync()) { return false; }

			SqlRun run = new(query);
			_Results.SetSortGlyph(((_SortColumn is not null) && (_TextOrder.Text.Trim() == _SortText)) ? _SortColumn : null, _SortDescending);
			_Results.Show(run);
			_ShowMessage("rqoon:editor.reading".LookUp("Reading rows…"));
			_UpdateState();

			Exception? failure = null;
			try
			{
				SqlExecutionOptions options = new() { MaxRows = ((_Limit > 0) ? _Limit : null), StopOnError = true };
				_RunTask = run.CollectAsync(_Interpreter.ExecuteAsync(query, options, cts.Token), cts.Token);
				await _RunTask;
			}
			catch(Exception ex) { failure = ex; }

			await new _ControlThreadAwaiter(this);
			if(IsDisposed) { return false; }

			string? error = (failure?.Message ?? run.Results.OfType<SqlError>().FirstOrDefault()?.Message);
			if(run.IsCancelled)
			{
				_ShowMessage("rqoon:editor.cancelled".LookUp("Reading the rows has been cancelled."));
				return false;
			}
			if(error is not null)
			{
				_ShowError("rqoon:editor.queryfailed".LookUp("The rows could not be read: $MESSAGE", ("MESSAGE", error)));
				return false;
			}

			string time = run.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture);
			_ShowMessage("rqoon:editor.read".LookUp("Rows read, time: $TIME s.", ("TIME", time)));
			return true;
		}
		finally
		{
			_Running = null;
			_RunTask = null;
			cts.Dispose();
			if(!IsDisposed) { _UpdateState(); }
		}
	}


	/// <summary>Applies the pending changes with the session of the window; the transaction mode decides how they are committed
	///          (see <see cref="ISqlInterpreter.ApplyChangesAsync"/>).</summary>
	/// <returns>Returns TRUE if there are no pending changes anymore, FALSE if applying has failed or is not possible; the error
	///          has been shown.</returns>
	/// <remarks>Rows that have failed keep their changes and show the error. The table stays edited.</remarks>
	internal async Task<bool> _ApplyAsync()
	{
		bool rval = await _ApplyOnceAsync();
		for(int i = 0; (i < _ConflictPrompt._MAX_ROUNDS) && (!rval) && (!IsDisposed) && (_Results.SelectedChanges is SqlTableChanges changes) &&
					   changes.Rows.Any(m => m.IsConflict); i++)
		{
			DialogResult answer = _ConflictPrompt._Ask(this, changes);
			if((answer is not (DialogResult.Yes or DialogResult.No)) || (_Running is not null)) { break; }

			try
			{
				await _Interpreter.ResolveConflictsAsync(changes, (answer == DialogResult.Yes));
			}
			catch(Exception ex)
			{
				await new _ControlThreadAwaiter(this);
				_ShowError("rqoon:data.conflict.failed".LookUp("The rows could not be read again: $MESSAGE", ("MESSAGE", ex.Message)));
				break;
			}
			await new _ControlThreadAwaiter(this);
			if(IsDisposed) { break; }
			if(!changes.HasChanges)
			{
				_ShowMessage("rqoon:data.conflict.reloaded".LookUp("The current values have been read; there are no changes left to apply."));
				return true;
			}
			rval = await _ApplyOnceAsync();
		}
		return rval;
	}


	/// <summary>Applies the pending changes once (see <see cref="_ApplyAsync"/>).</summary>
	/// <returns>Returns TRUE if there are no pending changes anymore, otherwise returns FALSE.</returns>
	private async Task<bool> _ApplyOnceAsync()
	{
		if((_Running is not null) || (_Provider is null)) { return false; }
		if(!_Results.EndCellEdit())
		{
			_ShowMessage("rqoon:data.invalid".LookUp("Not applied: the cell that is edited has no valid value."));
			return false;
		}
		if((_Results.SelectedChanges is not SqlTableChanges changes) || (!changes.HasChanges)) { return true; }

		CancellationTokenSource cts = new();
		_Running = cts;
		_Results.EditingSuspended = true;
		try
		{
			if(!await _OpenAsync()) { return false; }

			SqlRun run = new(changes.GetScript(_Interpreter.Language));
			_Results.Append(run);
			_ShowMessage("rqoon:data.applying".LookUp("Applying changes…"));
			_UpdateState();

			Exception? failure = null;
			try
			{
				_RunTask = run.CollectAsync(_Interpreter.ApplyChangesAsync(changes, cts.Token), cts.Token);
				await _RunTask;
			}
			catch(Exception ex) { failure = ex; }

			await new _ControlThreadAwaiter(this);
			if(IsDisposed) { return false; }

			string time = run.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture);
			int count = run.Results.OfType<SqlStatementFinished>().Count();
			if(failure is not null)
			{
				_ShowMessage("rqoon:data.applyfailed".LookUp("The changes have not been applied: $MESSAGE", ("MESSAGE", failure.Message)));
				return false;
			}
			if(run.IsCancelled)
			{
				_ShowMessage("rqoon:data.applycancelled".LookUp("Applying the changes has been cancelled; they have not been applied."));
				return false;
			}
			if((run.ErrorCount > 0) || changes.HasChanges)
			{
				string message = (run.Results.OfType<SqlError>().FirstOrDefault()?.Message ?? string.Empty);
				_ShowMessage("rqoon:data.applyerror".LookUp("The changes have not been applied: $MESSAGE", ("MESSAGE", message)));
				return false;
			}

			_ShowMessage((count == 1) ? "rqoon:data.applied1".LookUp("Changes applied: 1 statement, time: $TIME s.", ("TIME", time))
									  : "rqoon:data.applied".LookUp("Changes applied: $COUNT statements, time: $TIME s.", ("COUNT", count), ("TIME", time)));
			return true;
		}
		finally
		{
			_Running = null;
			_RunTask = null;
			_Results.EditingSuspended = false;
			cts.Dispose();
			if(!IsDisposed) { _UpdateState(); }
		}
	}


	/// <summary>Commits or rolls back the open transaction; after a rollback the rows are read again.</summary>
	/// <param name="commit">Determines if the transaction is committed; otherwise it is rolled back.</param>
	/// <returns>Returns TRUE if the transaction has been ended, otherwise returns FALSE; an error has been shown.</returns>
	internal async Task<bool> _EndTransactionAsync(bool commit)
	{
		IDbProvider? p = _Provider;
		if((p?.Transaction is null) || (_Running is not null)) { return false; }

		try
		{
			if(commit)
			{
				await p.CommitAsync();
			}
			else { await p.RollbackAsync(); }
			if(IsDisposed) { return true; }

			_ShowMessage(commit ? "rqoon:sql.committed".LookUp("Committed.") : "rqoon:sql.rolledback".LookUp("Rolled back."));
		}
		catch(Exception ex)
		{
			if(IsDisposed) { return false; }

			_ShowError(commit ? "rqoon:sql.commitfailed".LookUp("Commit failed: $MESSAGE", ("MESSAGE", ex.Message))
							  : "rqoon:sql.rollbackfailed".LookUp("Rollback failed: $MESSAGE", ("MESSAGE", ex.Message)));
			return false;
		}
		finally
		{
			if(!IsDisposed) { _UpdateState(); }
		}

		if((!commit) && (!_Closing))
		{
			// the rows show values that have been rolled back
			await _RefreshAsync();
		}
		return true;
	}


	/// <summary>Switches between auto-commit and manual commit; an open transaction is committed or rolled back first, on
	///          request.</summary>
	/// <returns>Returns TRUE if the mode has been switched, otherwise returns FALSE.</returns>
	internal async Task<bool> _ToggleModeAsync()
	{
		if(!_Interpreter.Language.SupportsTransactions) { return false; }
		if(_Running is not null) { return false; }

		if(_Mode == SqlTransactionMode.MANUAL)
		{
			if(_HasTransaction)
			{
				switch(_Ask("rqoon:sql.endtransaction".LookUp("A transaction is open. Commit it before switching to auto-commit?\n\nNo rolls it back."),
							"rqoon:sql.transaction".LookUp("Transaction"), MessageBoxIcon.Question))
				{
					case DialogResult.Yes:
						if(!await _EndTransactionAsync(true)) { return false; }
						break;
					case DialogResult.No:
						if(!await _EndTransactionAsync(false)) { return false; }
						break;
					default:
						return false;
				}
			}
			_Mode = SqlTransactionMode.AUTO_COMMIT;
		}
		else { _Mode = SqlTransactionMode.MANUAL; }

		_Interpreter.TransactionMode = _Mode;
		_ShowMessage((_Mode == SqlTransactionMode.MANUAL) ? "rqoon:sql.manualon".LookUp("Manual commit.") : "rqoon:sql.autocommiton".LookUp("Auto-commit."));
		_UpdateState();
		return true;
	}


	/// <summary>Asks before the window is closed, releases its session and closes it.</summary>
	/// <returns>Returns TRUE if the window has been closed, FALSE if the user has cancelled or committing has failed.</returns>
	/// <remarks>Cells that are edited are ended first. A running statement is cancelled, pending changes are applied and
	///          uncommitted changes are committed or rolled back, on request.</remarks>
	internal async Task<bool> _CloseAsync()
	{
		if(_Released || IsDisposed) { return true; }
		if(_Closing) { return false; }

		_Closing = true;
		try
		{
			_Results.EndCellEdits();
			if(!await _ConfirmCloseAsync()) { return false; }

			_ShowMessage("rqoon:sql.closing".LookUp("Disconnecting…"));
			await _ReleaseAsync();
		}
		finally { _Closing = false; }

		_Released = true;
		if(!IsDisposed) { Close(); }
		return true;
	}


	/// <summary>Closes the connection of the session, for example when the SQL window disconnects; an open transaction is rolled
	///          back. The rows are read again with a new connection.</summary>
	/// <returns>Returns a task that completes when the connection is closed.</returns>
	internal async Task _DisconnectAsync()
	{
		if(_Provider is null) return;

		try
		{
			await _Provider.CloseAsync();
		}
		catch(Exception ex) { _ShowMessage(ex.Message); }
	}


	/// <summary>Asks before the SQL window disconnects: to cancel the running statement, to apply pending changes, then to commit
	///          uncommitted changes.</summary>
	/// <returns>Returns TRUE if the session can be disconnected, otherwise returns FALSE.</returns>
	internal Task<bool> _PrepareDisconnectAsync()
	{
		if(_Released || IsDisposed) { return Task.FromResult(true); }

		_Results.EndCellEdits();
		return _ConfirmCloseAsync();
	}


	/// <summary>Updates the title, for example after the connection has been renamed.</summary>
	internal void _UpdateTitle()
	{
		string title = $"{_Table.Name} - {_Owner._Caption} - " + "rqoon:app.name".LookUp("rqoon");
		if(Text != title) { Text = title; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a menu item; its text follows the language.</summary>
	/// <param name="key">Locale key of the text.</param>
	/// <param name="text">Default text.</param>
	/// <param name="click">Action of the item, NULL for a menu.</param>
	/// <param name="keys">Shortcut keys, <see cref="Keys.None"/> for none.</param>
	/// <param name="display">Text of the shortcut keys that are processed elsewhere, NULL for none.</param>
	/// <param name="image">Name of the image resource, NULL for none.</param>
	/// <returns>Returns the item.</returns>
	private ToolStripMenuItem _NewItem(string key, string text, EventHandler? click = null, Keys keys = Keys.None, string? display = null, string? image = null)
	{
		ToolStripMenuItem rval = new(key.LookUp(text)) { ShortcutKeys = keys, ShortcutKeyDisplayString = display };
		if(image is not null) { _DarkImages._Set(rval, image); }
		if(click is not null) { rval.Click += click; }
		_MenuTexts.Add((rval, key, text));
		return rval;
	}


	/// <summary>Creates an item of the Edit menu that the edit command provider executes on the control with the focus.</summary>
	/// <param name="key">Locale key of the text.</param>
	/// <param name="text">Default text.</param>
	/// <param name="command">Command.</param>
	/// <param name="keys">Shortcut keys.</param>
	/// <param name="image">Name of the image resource.</param>
	/// <returns>Returns the item.</returns>
	private ToolStripMenuItem _NewEditItem(string key, string text, EditCommand command, Keys keys, string image)
	{
		ToolStripMenuItem rval = _NewItem(key, text, null, keys, null, image);
		_Edit.SetEditCommand(rval, command);
		return rval;
	}


	/// <summary>Creates the main menu: File, Edit, Query, Data, View and Help.</summary>
	private void _CreateMenu()
	{
		ToolStripMenuItem file = _NewItem("rqoon:menu.file", "&File");
		file.DropDownItems.Add(_NewItem("rqoon:menu.file.closefile", "&Close", _ButtonClose_Click, Keys.Alt | Keys.F4, null, "_MenuCloseWindow"));

		_MenuEditFindPrevious = _NewItem("rqoon:menu.edit.findprevious", "Find Pre&vious", (s, e) => _ = _FindWindow._FindNextAsync(this, true), Keys.Shift | Keys.F3, null, "_MenuEditFindPrevious");
		_MenuEditFindPrevious.ShowShortcutKeys = false;
		ToolStripMenuItem edit = _NewItem("rqoon:menu.edit", "&Edit");
		edit.DropDownItems.AddRange([_NewEditItem("rqoon:menu.edit.undo", "&Undo", EditCommand.UNDO, Keys.Control | Keys.Z, "_MenuEditUndo"),
									 _NewEditItem("rqoon:menu.edit.redo", "&Redo", EditCommand.REDO, Keys.Control | Keys.Y, "_MenuEditRedo"),
									 new ToolStripSeparator(),
									 _NewEditItem("rqoon:menu.edit.cut", "Cu&t", EditCommand.CUT, Keys.Control | Keys.X, "_MenuEditCut"),
									 _NewEditItem("rqoon:menu.edit.copy", "&Copy", EditCommand.COPY, Keys.Control | Keys.C, "_MenuEditCopy"),
									 _NewEditItem("rqoon:menu.edit.paste", "&Paste", EditCommand.PASTE, Keys.Control | Keys.V, "_MenuEditPaste"),
									 _NewEditItem("rqoon:menu.edit.delete", "&Delete", EditCommand.DELETE, Keys.Delete, "_MenuEditDelete"),
									 new ToolStripSeparator(),
									 _NewEditItem("rqoon:menu.edit.selectall", "Select &All", EditCommand.SELECT_ALL, Keys.Control | Keys.A, "_MenuEditSelectAll"),
									 new ToolStripSeparator(),
									 _NewItem("rqoon:menu.edit.find", "&Find…", (s, e) => _FindWindow._Show(this), Keys.Control | Keys.F, null, "_MenuEditFind"),
									 _NewItem("rqoon:menu.edit.findnext", "Find Ne&xt", (s, e) => _ = _FindWindow._FindNextAsync(this, false), Keys.F3, null, "_MenuEditFindNext"),
									 _MenuEditFindPrevious,
									 _NewItem("rqoon:menu.edit.replace", "R&eplace…", (s, e) => _FindWindow._Show(this, true), Keys.Control | Keys.H, null, "_MenuEditReplace")]);
		edit.DropDownOpening += (s, e) => _MenuEditFindPrevious.Visible = false;
		edit.DropDownClosed += (s, e) => _MenuEditFindPrevious.Visible = true;

		_MenuQueryExecute = _NewItem("rqoon:menu.query.execute", "&Execute", _ButtonExecute_Click, Keys.F5, null, "_MenuQueryExecute");
		_MenuQueryCommit = _NewItem("rqoon:menu.query.commit", "C&ommit", _ButtonCommit_Click, Keys.None, null, "_MenuQueryCommit");
		_MenuQueryRollback = _NewItem("rqoon:menu.query.rollback", "&Rollback", _ButtonRollback_Click, Keys.None, null, "_MenuQueryRollback");
		_MenuQueryAutoCommit = _NewItem("rqoon:menu.query.autocommit", "&Auto-Commit", _CheckAutoCommit_Click);
		ToolStripMenuItem query = _NewItem("rqoon:menu.query", "&Query");
		query.DropDownItems.AddRange([_MenuQueryExecute, _MenuQuerySep1, _MenuQueryCommit, _MenuQueryRollback, _MenuQuerySep2, _MenuQueryAutoCommit]);
		query.DropDownOpening += _MenuQuery_DropDownOpening;

		_MenuDataApply = _NewItem("rqoon:menu.data.apply", "&Apply Changes", _ButtonApply_Click, Keys.Control | Keys.S, null, "_MenuDataApply");
		_MenuDataDiscard = _NewItem("rqoon:menu.data.discard", "&Discard Changes", _ButtonDiscard_Click, Keys.None, null, "_MenuDataDiscard");
		_MenuDataShowSql = _NewItem("rqoon:menu.data.showsql", "Show &SQL…", _TableMenuShowSql_Click, Keys.None, null, "_MenuDataShowSql");
		_MenuDataAddRow = _NewItem("rqoon:menu.data.addrow", "Add &Row", (s, e) => _Results.AddRowSelected(), Keys.None, "Ins", "_MenuDataAddRow");
		_MenuDataDeleteRows = _NewItem("rqoon:menu.data.deleterows", "De&lete Rows", (s, e) => _Results.DeleteSelectedRows(), Keys.None, "Del", "_MenuDataDeleteRows");
		_MenuDataSetNull = _NewItem("rqoon:menu.data.setnull", "Set &NULL", (s, e) => _Results.SetNullSelected(), Keys.None, "Ctrl+0", "_MenuDataSetNull");
		_MenuDataRevert = _NewItem("rqoon:menu.data.revert", "Re&vert", (s, e) => _Results.RevertSelected(), Keys.None, null, "_MenuEditUndo");
		_MenuDataEditValue = _NewItem("rqoon:menu.data.editvalue", "Edit Val&ue…", (s, e) => _Results.EditValueSelected(), Keys.None, "Shift+F2", "_MenuDataEditValue");
		_MenuDataLoadValue = _NewItem("rqoon:menu.data.loadvalue", "Load from &File…", (s, e) => _ValueFiles._Load(this, _Results, _ShowMessage), Keys.None, null, "_MenuFileOpenFile");
		_MenuDataSaveValue = _NewItem("rqoon:menu.data.savevalue", "Save t&o File…", (s, e) => _ValueFiles._Save(this, _Results, _ShowMessage), Keys.None, null, "_MenuFileSave");
		ToolStripMenuItem data = _NewItem("rqoon:menu.data", "&Data");
		data.DropDownItems.AddRange([_MenuDataApply, _MenuDataDiscard, _MenuDataShowSql, new ToolStripSeparator(), _MenuDataAddRow, _MenuDataDeleteRows, _MenuDataSetNull,
									 _MenuDataRevert, new ToolStripSeparator(), _MenuDataEditValue, _MenuDataLoadValue, _MenuDataSaveValue]);
		data.DropDownOpening += _MenuData_DropDownOpening;

		_MenuViewLog = _NewItem("rqoon:menu.view.log", "Run &Log", _MenuViewLog_Click, Keys.None, null, "_MenuViewRunLog");
		ToolStripMenuItem view = _NewItem("rqoon:menu.view", "&View");
		view.DropDownItems.Add(_MenuViewLog);
		view.DropDownOpening += (s, e) => _MenuViewLog.Checked = _Results.LogVisible;

		ToolStripMenuItem help = _NewItem("rqoon:menu.help", "&Help");
		help.DropDownItems.Add(_NewItem("rqoon:menu.help.showhelp", "Show &Help", (s, e) => _Help._Show(this, _Help._START_PAGE), Keys.F1, null,
										"_MenuHelpShowHelp"));
		ToolStripMenuItem helpOn = _NewItem("rqoon:menu.help.on", "Help &On");
		help.DropDownItems.Add(helpOn);
		help.DropDownOpening += (s, e) => _Help._FillHelpOn(helpOn, this);

		_Menu.Items.AddRange([file, edit, query, data, view, help]);
	}


	/// <summary>Fills the suggestions of the order with the columns of the table, ascending and descending.</summary>
	/// <returns>Returns a task that completes when the suggestions have been filled.</returns>
	private async Task _FillOrderAsync()
	{
		IReadOnlyList<IColumnItem> columns;
		try
		{
			columns = await _Table.GetColumnsAsync();
		}
		catch(Exception) { return; }

		await new _ControlThreadAwaiter(this);
		if(IsDisposed) return;

		string text = _TextOrder.Text;
		_TextOrder.BeginUpdate();
		try
		{
			_TextOrder.Items.Clear();
			foreach(IColumnItem i in columns) { _TextOrder.Items.Add(_Interpreter.Language.QuoteIdentifier(i.Name)); }
			foreach(IColumnItem i in columns) { _TextOrder.Items.Add(_Interpreter.Language.QuoteIdentifier(i.Name) + " DESC"); }
		}
		finally { _TextOrder.EndUpdate(); }
		if(_TextOrder.Text != text) { _TextOrder.Text = text; }
	}


	/// <summary>Gets the control that has the focus in the window, also while another window is active.</summary>
	/// <returns>Returns the control, NULL if none.</returns>
	private Control? _GetFocusedControl()
	{
		Control? rval = ActiveControl;
		while(rval is ContainerControl { ActiveControl: Control inner }) { rval = inner; }
		return rval;
	}


	/// <summary>Gets the replacement of all matches of a search in a text.</summary>
	/// <param name="search">Search.</param>
	/// <param name="text">Text.</param>
	/// <param name="replacement">Replacement.</param>
	/// <returns>Returns the new text, NULL if the text has no match.</returns>
	private static string? _Replace(_TextSearch search, string text, string replacement)
	{
		if(search._ReplaceAll(text, 0, text.Length, replacement) is not { } r) { return null; }
		return (text[..r.Start] + r.Text + text[r.End..]);
	}


	/// <summary>Computes the edit target of the rows, with the interpreter of the window and the catalog of the SQL window.</summary>
	/// <param name="table">Result.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the target.</returns>
	private Task<SqlEditTarget> _GetEditTargetAsync(SqlTable table, CancellationToken cancellationToken)
	{
		if(_Owner._EditorCatalogCache is SqlCatalogCache cache) { return _Interpreter.GetEditTargetAsync(table, cache, cancellationToken); }
		return Task.FromResult(SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.UNKNOWN_TABLE));
	}


	/// <summary>Opens the connection of the session if it is not open.</summary>
	/// <returns>Returns TRUE if the connection is open, otherwise returns FALSE; the error has been shown.</returns>
	private async Task<bool> _OpenAsync()
	{
		IDbProvider? p = _Provider;
		if(p is null) { return false; }
		if(p.State == DbProviderState.OPEN)
		{
			await _Owner._ApplyConnectionChangesAsync(p);
			return true;
		}

		try
		{
			if(p.State == DbProviderState.BROKEN) { await p.CloseAsync(); }
			await p.OpenAsync();
			await new _ControlThreadAwaiter(this);
			if(!IsDisposed) { await _Owner._ApplyConnectionChangesAsync(p); }
			return (!IsDisposed);
		}
		catch(Exception ex)
		{
			await new _ControlThreadAwaiter(this);
			if(IsDisposed) { return false; }

			if(await ConnectionSignInDialog.SignInAsync(this, p, ex)) { return await _OpenAsync(); }
			ErrorLog.Write(ex, "connect: " + p.Name);
			_ShowError("rqoon:sql.connectfailed.long".LookUp("$NAME could not be connected.\n\n$MESSAGE", ("NAME", p.Name),
															 ("MESSAGE", DbErrors.GetMessage(ex))));
			return false;
		}
	}


	/// <summary>Releases the session: the connection is closed and disposed.</summary>
	/// <returns>Returns a task that completes when the session has been released.</returns>
	private async Task _ReleaseAsync()
	{
		IDbProvider? p = _Provider;
		_Provider = null;
		if(p is null) return;

		p.StateChanged -= _Provider_StateChanged;
		p.TransactionChanged -= _Provider_TransactionChanged;
		try
		{
			await p.CloseAsync();
		}
		catch(Exception) {}

		try
		{
			await p.DisposeAsync();
		}
		catch(Exception) {}
	}


	/// <summary>Asks to apply the pending changes; they are applied on request, otherwise discarded.</summary>
	/// <param name="text">Question.</param>
	/// <returns>Returns TRUE if there are no pending changes anymore, FALSE if the user has cancelled or applying has failed.</returns>
	private async Task<bool> _ConfirmPendingAsync(string text)
	{
		if(!_Results.HasPendingChanges) { return true; }

		switch(_Ask(text, "rqoon:data.caption".LookUp("Edit Data"), MessageBoxIcon.Warning))
		{
			case DialogResult.Yes:
				return await _ApplyAsync();
			case DialogResult.No:
				_Results.DiscardSelected();
				return true;
			default:
				return false;
		}
	}


	/// <summary>Asks before the window is closed: to cancel the running statement, to apply pending changes, then to commit
	///          uncommitted changes.</summary>
	/// <returns>Returns TRUE if the window can be closed, otherwise returns FALSE.</returns>
	private async Task<bool> _ConfirmCloseAsync()
	{
		if(_Running is not null)
		{
			if(_Ask("rqoon:editor.stoprunning".LookUp("A statement is running in $NAME. Cancel it?", ("NAME", Text)), "rqoon:sql.execute".LookUp("Execute"),
					MessageBoxIcon.Question, MessageBoxButtons.OKCancel) != DialogResult.OK)
			{
				return false;
			}
			Task? task = _RunTask;
			try
			{
				_Running?.Cancel();
			}
			catch(ObjectDisposedException) {}
			if(task is not null)
			{
				try
				{
					await task;
				}
				catch(Exception) {}
			}
			await new _ControlThreadAwaiter(this);
			if(IsDisposed) { return true; }
		}

		if(!await _ConfirmPendingAsync("rqoon:editor.pending".LookUp("$NAME has pending changes.\n\nApply them?", ("NAME", _Table.Name)))) { return false; }
		if(!_HasChanges) { return true; }

		int count = _ChangeCount;
		string changes = ((count == 1) ? "rqoon:sql.changes1".LookUp("(1 change)") : "rqoon:sql.changes".LookUp("($COUNT changes)", ("COUNT", count)));
		switch(_Ask("rqoon:editor.uncommitted".LookUp("The transaction of $NAME has uncommitted changes $CHANGES.\n\nCommit them?", ("NAME", _Table.Name), ("CHANGES", changes)),
					"rqoon:sql.transaction".LookUp("Transaction"), MessageBoxIcon.Warning))
		{
			case DialogResult.Yes:
				return await _EndTransactionAsync(true);
			case DialogResult.No:
				return await _EndTransactionAsync(false);
			default:
				return false;
		}
	}


	/// <summary>Asks a question; <see cref="_AnswerForTest"/> answers it if it is set.</summary>
	/// <param name="text">Question.</param>
	/// <param name="caption">Caption.</param>
	/// <param name="icon">Icon.</param>
	/// <param name="buttons">Buttons.</param>
	/// <returns>Returns the answer.</returns>
	private DialogResult _Ask(string text, string caption, MessageBoxIcon icon, MessageBoxButtons buttons = MessageBoxButtons.YesNoCancel)
	{
		if(_AnswerForTest is DialogResult answer)
		{
			if((buttons == MessageBoxButtons.OKCancel) && (answer == DialogResult.Yes)) { return DialogResult.OK; }
			return answer;
		}
		if(WindowState == FormWindowState.Minimized) { WindowState = FormWindowState.Normal; }
		Activate();
		return ThemedMessageBox.Show(this, text, caption, buttons, icon);
	}


	/// <summary>Shows an error in the status bar and in a message box.</summary>
	/// <param name="text">Text.</param>
	private void _ShowError(string text)
	{
		_ShowMessage(text.Replace("\n\n", " ").Replace('\n', ' '));
		if(_ErrorForTest is not null)
		{
			_ErrorForTest(text);
		}
		else { ThemedMessageBox.Show(this, text, "rqoon:editor.caption".LookUp("Table Editor"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
	}


	/// <summary>Shows a message in the status bar.</summary>
	/// <param name="text">Text.</param>
	private void _ShowMessage(string text)
	{
		if(IsDisposed) return;
		_LabelMessage.Text = text;
		_LabelMessage.ToolTipText = text;
	}


	/// <summary>Updates the texts of the controls.</summary>
	private void _UpdateTexts()
	{
		_LabelFilter.Text = (_Interpreter.Language.TableFilterLabel ?? "rqoon:editor.filter".LookUp("F&ilter:"));
		_LabelOrder.Text = (_Interpreter.Language.TableOrderLabel ?? "rqoon:editor.order".LookUp("&Order by:"));
		_LabelLimit.Text = "rqoon:editor.limit".LookUp("&Limit:");
		_ButtonExecute.Text = "rqoon:editor.execute".LookUp("E&xecute");
		_ButtonClose.Text = "rqoon:editor.close".LookUp("Close");
		_CheckAutoCommit.Text = "rqoon:editor.autocommit".LookUp("A&uto-commit");
		_ButtonApply.Text = "rqoon:editor.apply".LookUp("&Apply");
		_ButtonDiscard.Text = "rqoon:editor.discard".LookUp("Di&scard");
		_ButtonCommit.Text = "rqoon:editor.commit".LookUp("&Commit");
		_ButtonRollback.Text = "rqoon:editor.rollback".LookUp("Roll&back");
		_TableMenuApply.Text = "rqoon:menu.data.apply".LookUp("&Apply Changes");
		_TableMenuDiscard.Text = "rqoon:menu.data.discard".LookUp("&Discard Changes");
		_TableMenuShowSql.Text = _SqlWindow._GetShowSqlText(_Interpreter.Language);
		_TableMenuAddRow.Text = "rqoon:menu.data.addrow".LookUp("Add &Row");
		_TableMenuDeleteRows.Text = "rqoon:menu.data.deleterows".LookUp("De&lete Rows");
		_TableMenuSetNull.Text = "rqoon:menu.data.setnull".LookUp("Set &NULL");
		_TableMenuRevert.Text = "rqoon:menu.data.revert".LookUp("Re&vert");
		_TableMenuEditValue.Text = "rqoon:menu.data.editvalue".LookUp("Edit Val&ue…");
		_TableMenuLoadValue.Text = "rqoon:menu.data.loadvalue".LookUp("Load from &File…");
		_TableMenuSaveValue.Text = "rqoon:menu.data.savevalue".LookUp("Save t&o File…");
		_TableMenuExecute.Text = "rqoon:menu.query.execute".LookUp("&Execute");
		foreach((ToolStripItem Item, string Key, string Text) i in _MenuTexts) { i.Item.Text = i.Key.LookUp(i.Text); }
		_MenuDataShowSql.Text = _SqlWindow._GetShowSqlText(_Interpreter.Language);

		_Tip.SetToolTip(_TextFilter, (_Interpreter.Language.TableFilterHint ??
									  "rqoon:editor.filter.tip".LookUp("Condition of the WHERE clause, for example: name LIKE 'A%'. Enter reads the rows.")));
		_Tip.SetToolTip(_TextOrder, (_Interpreter.Language.TableOrderHint ??
									 "rqoon:editor.order.tip".LookUp("Expressions of the ORDER BY clause; a click on a column header sorts by the column. Enter reads the rows.")));
		_Tip.SetToolTip(_NumberLimit, "rqoon:editor.limit.tip".LookUp("Maximum number of rows that are read, 0 for all rows. Enter reads the rows."));
		_UpdateTitle();
	}



	/// <summary>Updates the buttons and the status bar.</summary>
	private void _UpdateState()
	{
		if(IsDisposed) return;

		bool idle = ((_Running is null) && (_Provider is not null));
		bool pending = _Results.HasPendingChanges;
		bool transaction = _HasTransaction;

		_ButtonExecute.Enabled = idle;
		_ButtonApply.Enabled = (idle && pending);
		_ButtonDiscard.Enabled = (idle && pending);
		_ButtonCommit.Visible = _ButtonRollback.Visible = ((_Mode == SqlTransactionMode.MANUAL) || transaction);
		_ButtonCommit.Enabled = _ButtonRollback.Enabled = (idle && transaction);
		_CheckAutoCommit.Checked = (_Mode == SqlTransactionMode.AUTO_COMMIT);
		_CheckAutoCommit.Enabled = (idle && _Interpreter.Language.SupportsTransactions);
		_CheckAutoCommit.Visible = _Interpreter.Language.SupportsTransactions;

		if(_HasChanges)
		{
			_SetTransaction(Properties.Resources._StateChanges, "rqoon:state.changecount".LookUp("Uncommitted changes: $COUNT", ("COUNT", _ChangeCount)));
		}
		else if(transaction)
		{
			_SetTransaction(Properties.Resources._StateManual, "rqoon:state.transaction".LookUp("Transaction open"));
		}
		else if(_Mode == SqlTransactionMode.MANUAL)
		{
			_SetTransaction(Properties.Resources._StateManual, "rqoon:state.manual".LookUp("Manual commit"));
		}
		else { _SetTransaction(Properties.Resources._StateAutoCommit, "rqoon:state.autocommit".LookUp("Auto-commit")); }

		(string text, string tip) = _SqlWindow._GetEditStateText(_Results);
		if(_LabelEdits.Text != text) { _LabelEdits.Text = text; }
		if(_LabelEdits.ToolTipText != tip) { _LabelEdits.ToolTipText = tip; }
	}


	/// <summary>Sets the transaction state in the status bar.</summary>
	/// <param name="image">Image.</param>
	/// <param name="text">Text.</param>
	private void _SetTransaction(Image image, string text)
	{
		if(_LabelTransaction.Image != image) { _LabelTransaction.Image = image; }
		_LabelTransaction.Text = _LabelTransaction.ToolTipText = text;
	}


	/// <summary>Updates the state on the thread of the window.</summary>
	/// <remarks>The method can be called on any thread.</remarks>
	private void _InvokeUpdateState()
	{
		if(IsDisposed || (!IsHandleCreated)) return;

		if(InvokeRequired)
		{
			BeginInvoke(_UpdateState);
		}
		else { _UpdateState(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] _ISearchWindow                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	Form _ISearchWindow._Form
	{
		get { return this; }
	}


	/// <inheritdoc/>
	/// <remarks>The data and the run log can be searched.</remarks>
	_SearchTargets _ISearchWindow._SearchableTargets
	{
		get { return (_SearchTargets.TABLES | _SearchTargets.LOG); }
	}


	/// <inheritdoc/>
	/// <remarks>Replacing works in the data.</remarks>
	_SearchTargets _ISearchWindow._ReplaceTargets
	{
		get { return _SearchTargets.TABLES; }
	}


	/// <inheritdoc/>
	bool _ISearchWindow._HasReplaceSelection
	{
		get { return _Results._HasSelectedCells; }
	}


	/// <inheritdoc/>
	/// <remarks>The data tab and the run log are searched in the order of their tabs. The search continues after the last match,
	///          or starts at the current cell of the part that has the focus.</remarks>
	Task<_SearchMatch?> _ISearchWindow._FindAsync(_TextSearch search, _SearchTargets kinds, bool backward, Action<int>? progress, CancellationToken cancellationToken)
	{
		IReadOnlyList<_SearchTarget> targets = _Results._GetSearchTargets(kinds);
		Control? focused = _GetFocusedControl();

		int start = -1;
		if(_FindKey is not null) { start = targets.ToList().FindIndex(m => m._Key == _FindKey); }
		if((start < 0) && (focused is not null)) { start = targets.ToList().FindIndex(m => (m._Key is Control c) && ((c == focused) || c.Contains(focused))); }
		if(start < 0) { start = targets.ToList().FindIndex(m => m._Kind == _SearchTargets.TABLES); }

		_SearchMatch? rval = search._Find(targets, start, backward);
		if(rval is null) { return Task.FromResult<_SearchMatch?>(null); }

		rval._Target._SelectMatch(rval);
		if((ActiveForm == this) && (rval._Target._Key is Control target) && target.CanFocus) { target.Focus(); }
		_FindKey = rval._Target._Key;
		return Task.FromResult<_SearchMatch?>(rval);
	}


	/// <inheritdoc/>
	/// <remarks>The matches in the current cell are replaced; the new text becomes a pending change.</remarks>
	bool _ISearchWindow._ReplaceCurrent(_TextSearch search, string replacement)
	{
		int count = _Results._ReplaceInSelected(m => _Replace(search, m, replacement), _ReplaceScope.CURRENT, out string? error);
		if(error is not null) { _ShowMessage(error); }
		return (count > 0);
	}


	/// <inheritdoc/>
	/// <remarks>The matches in all cells, or in the selected cells, are replaced; the new texts become pending changes. Cells whose
	///          new text is no value of the column are skipped, the error is shown in the status bar.</remarks>
	int _ISearchWindow._ReplaceAll(_TextSearch search, string replacement, bool inSelection)
	{
		int rval = _Results._ReplaceInSelected(m => _Replace(search, m, replacement), (inSelection ? _ReplaceScope.SELECTION : _ReplaceScope.ALL), out string? error);
		if(error is not null) { _ShowMessage(error); }
		return rval;
	}


	/// <inheritdoc/>
	string? _ISearchWindow._GetSearchSuggestion()
	{
		string? rval = _GetFocusedControl() switch
		{
			TextBoxBase box => box.SelectedText,
			ComboBox combo => combo.SelectedText,
			_ => null
		};
		return ((string.IsNullOrEmpty(rval) || (rval.IndexOfAny(['\r', '\n']) >= 0)) ? null : rval);
	}


	/// <inheritdoc/>
	void _ISearchWindow._ShowMessage(string text)
	{
		_ShowMessage(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
	}


	/// <inheritdoc/>
	/// <remarks>The window is placed next to the SQL window and reads the rows.</remarks>
	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		if(DesignMode) return;

		_Program._Cascade(this, _Owner);
		_FillOrderAsync().Forget();
		_LoadTask = _RefreshAsync();
	}


	/// <inheritdoc/>
	/// <remarks>The find window works on the window.</remarks>
	protected override void OnActivated(EventArgs e)
	{
		base.OnActivated(e);
		if(DesignMode) return;

		_UpdateTitle();
		_FindWindow._Attach(this);
	}


	/// <inheritdoc/>
	/// <remarks>Closing asks first (see <see cref="_CloseAsync"/>); the window closes when the session has been released.</remarks>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		base.OnFormClosing(e);
		if(DesignMode) return;
		if(_Released)
		{
			// a cell with an invalid value would fail the validation of the window and cancel closing
			e.Cancel = false;
			return;
		}

		e.Cancel = true;
		if(!_Closing) { BeginInvoke(async () => await _CloseAsync()); }
	}


	/// <inheritdoc/>
	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		Locale.LocaleChanged -= _Locale_LocaleChanged;
		_Settings._ZoomChanged -= _Settings_ZoomChanged;
		_Owner._RemoveTableEditor(this);
		_TableMenu.Dispose();
		_Edit.Dispose();
		_Tip.Dispose();
		if(_Provider is not null) { _ReleaseAsync().Forget("table editor: closing the connection"); }
		base.OnFormClosed(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Window shown: a window at the same place as another editor is moved down and to the right, so that both can be
	///          seen.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TableEditorWindow_Shown(object? sender, EventArgs e)
	{
		if(WindowState != FormWindowState.Normal) return;

		int step = LogicalToDeviceUnits(24);
		Rectangle area = Screen.FromControl(this).WorkingArea;
		Form[] others = Application.OpenForms.OfType<_TableEditorWindow>().Where(m => (m != this) && (!m.IsDisposed)).ToArray<Form>();
		for(int i = 0; (i < 20) && others.Any(m => m.Location == Location); i++)
		{
			Point next = new(Location.X + step, Location.Y + step);
			if((next.X + Width > area.Right) || (next.Y + Height > area.Bottom)) { next = area.Location; }
			Location = next;
		}
	}


	/// <summary>Language changed: the texts are updated.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_LocaleChanged(object? sender, EventArgs e)
	{
		if(IsDisposed || InvokeRequired) return;
		_UpdateTexts();
	}


	/// <summary>State of the connection changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Provider_StateChanged(object? sender, DbProviderStateEventArgs e)
	{
		_InvokeUpdateState();
	}


	/// <summary>Transaction of the connection changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Provider_TransactionChanged(object? sender, DbTransactionEventArgs e)
	{
		_InvokeUpdateState();
	}


	/// <summary>Edit state of the rows changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Results_EditStateChanged(object? sender, EventArgs e)
	{
		_UpdateState();
	}


	/// <summary>Zoom factors changed, here or in another window: the results apply them.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Settings_ZoomChanged(object? sender, EventArgs e)
	{
		if(IsDisposed) return;

		_Results.OutputZoom = _Settings._OutputZoom;
		_Results.TableZoom = _Settings._TableZoom;
	}


	/// <summary>Ctrl+S in the rows: the changes are applied.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Results_ApplyRequested(object? sender, EventArgs e)
	{
		await _ApplyAsync();
	}


	/// <summary>Column header clicked: the rows are sorted by the column, a second click sorts them descending.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Results_ColumnHeaderClicked(object? sender, SqlColumnEventArgs e)
	{
		if((_Running is not null) || (_Provider is null)) return;

		bool descending = ((_SortColumn == e.Column.Name) && (_TextOrder.Text.Trim() == _SortText) && (!_SortDescending));
		string name = _Interpreter.Language.QuoteIdentifier(e.Column.Name);
		_SortColumn = e.Column.Name;
		_SortDescending = descending;
		_SortText = (descending ? (name + " DESC") : name);
		_TextOrder.Text = _SortText;
		await _RefreshAsync();
	}


	/// <summary>Enter in the filter or the order: the rows are read again.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Text_KeyDown(object? sender, KeyEventArgs e)
	{
		if(e.KeyCode != Keys.Enter) return;

		e.Handled = e.SuppressKeyPress = true;
		_ButtonExecute_Click(sender, EventArgs.Empty);
	}


	/// <summary>"Execute" clicked (also Query &gt; Execute, F5): the rows are read again.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonExecute_Click(object? sender, EventArgs e)
	{
		_LoadTask = _RefreshAsync();
		await _LoadTask;
	}


	/// <summary>"Close" clicked (also File &gt; Close): the window is closed after the questions.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonClose_Click(object? sender, EventArgs e)
	{
		Close();
	}


	/// <summary>Query menu opening: the items are enabled for the state of the session.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuQuery_DropDownOpening(object? sender, EventArgs e)
	{
		bool idle = ((_Running is null) && (_Provider is not null));

		_MenuQueryExecute.Enabled = idle;
		bool transactions = _Interpreter.Language.SupportsTransactions;

		_MenuQueryCommit.Enabled = _MenuQueryRollback.Enabled = (idle && _HasTransaction);
		_MenuQueryCommit.Visible = _MenuQueryRollback.Visible = _MenuQuerySep1.Visible = _MenuQuerySep2.Visible = _MenuQueryAutoCommit.Visible = transactions;
		_MenuQueryAutoCommit.Enabled = (idle && transactions);
		_MenuQueryAutoCommit.Checked = (_Mode == SqlTransactionMode.AUTO_COMMIT);
	}


	/// <summary>Data menu opening: the items are enabled for the state of the table; the text of a cell that is edited is taken
	///          over first.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuData_DropDownOpening(object? sender, EventArgs e)
	{
		_TableMenu_Opening(sender, new CancelEventArgs());
		_MenuDataApply.Enabled = _TableMenuApply.Enabled;
		_MenuDataDiscard.Enabled = _TableMenuDiscard.Enabled;
		_MenuDataShowSql.Enabled = _TableMenuShowSql.Enabled;
		_MenuDataAddRow.Enabled = _TableMenuAddRow.Enabled;
		_MenuDataDeleteRows.Enabled = _TableMenuDeleteRows.Enabled;
		_MenuDataSetNull.Enabled = _TableMenuSetNull.Enabled;
		_MenuDataRevert.Enabled = _TableMenuRevert.Enabled;
		_MenuDataEditValue.Enabled = _TableMenuEditValue.Enabled;
		_MenuDataEditValue.Text = _TableMenuEditValue.Text;
		_MenuDataLoadValue.Enabled = _TableMenuLoadValue.Enabled;
		_MenuDataSaveValue.Enabled = _TableMenuSaveValue.Enabled;
	}


	/// <summary>View &gt; Run Log: the run log is shown or hidden.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuViewLog_Click(object? sender, EventArgs e)
	{
		_Results.LogVisible = (!_Results.LogVisible);
		if(_Results.LogVisible) { _Results.ShowLog(); }
	}


	/// <summary>"Auto-commit" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _CheckAutoCommit_Click(object? sender, EventArgs e)
	{
		await _ToggleModeAsync();
	}


	/// <summary>"Apply" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonApply_Click(object? sender, EventArgs e)
	{
		await _ApplyAsync();
	}


	/// <summary>"Discard" clicked: the changes are discarded; the table stays edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonDiscard_Click(object? sender, EventArgs e)
	{
		if(_Running is not null) return;

		_Results.EndCellEdits();
		if(_Results.DiscardSelected()) { _Results.EditImmediately = true; }
	}


	/// <summary>"Commit" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonCommit_Click(object? sender, EventArgs e)
	{
		await _EndTransactionAsync(true);
	}


	/// <summary>"Rollback" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonRollback_Click(object? sender, EventArgs e)
	{
		await _EndTransactionAsync(false);
	}


	/// <summary>Context menu of the rows opening: the items are enabled for the state of the table.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TableMenu_Opening(object? sender, CancelEventArgs e)
	{
		_Results.EndCellEdit();
		bool idle = ((_Running is null) && (_Provider is not null));
		bool editing = _Results.IsEditingSelected;
		SqlTableChanges? changes = _Results.SelectedChanges;
		bool pending = (changes?.HasChanges ?? false);

		_TableMenuApply.Enabled = (idle && pending);
		_TableMenuDiscard.Enabled = (idle && pending);
		_TableMenuShowSql.Enabled = pending;
		_TableMenuAddRow.Enabled = (idle && editing && (changes?.Target.CanInsert ?? false));
		_TableMenuDeleteRows.Enabled = _TableMenuSetNull.Enabled = _TableMenuRevert.Enabled = (idle && editing);
		_TableMenuEditValue.Enabled = ((_Running is null) && _Results.HasCurrentCellSelected);
		_TableMenuEditValue.Text = _SqlWindow._GetValueItemText(_Results);
		_TableMenuLoadValue.Enabled = (idle && _Results.CanChangeValueSelected);
		_TableMenuSaveValue.Enabled = _Results.HasValueSelected;
		_TableMenuExecute.Enabled = idle;
	}


	/// <summary>Show SQL clicked: the statements that apply the pending changes are shown; "Copy to Editor" inserts them into the
	///          editor of the SQL window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TableMenuShowSql_Click(object? sender, EventArgs e)
	{
		if((_Results.SelectedChanges is not SqlTableChanges changes) || (!_Results.EndCellEdit()) || (!changes.HasChanges)) return;

		string script = changes.GetScript(_Interpreter.Language);
		if(_ChangesSqlDialog._Show(this, script, _Interpreter.Language)) { _Owner._InsertIntoEditor(script); }
	}
}
