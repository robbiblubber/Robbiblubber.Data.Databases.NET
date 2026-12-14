namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the tab of a script in a SQL window: the SQL editor, the results of its last execution, its
///          file and its session.</summary>
/// <remarks><para>The result view is not a child of the tab; the window shows the result view of the selected tab below the
///          tabs.</para>
///          <para>Every tab works with its own clone of the connection of the window (<see cref="IDbProvider.Clone"/>): it has its
///          own connection, transaction and transaction mode, and can run a script while scripts run in other tabs. The window
///          opens the clone when a script is executed in the tab.</para>
///          <para>The tab keeps a transaction log (<see cref="_TransactionLog"/>) that its interpreters record to, also across
///          connections; the result view shows it.</para>
///          <para>The script has unsaved changes while its text differs from the text saved last; a script without a file has unsaved
///          changes while it is not empty. The text of the tab is the file name, or "Script n" for a script without a file, followed
///          by <c>*</c> while the script has unsaved changes.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ScriptPage: TabPage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Editor text when the script has been opened or saved.</summary>
	private string _SavedText = string.Empty;

	/// <summary>Bind variables of the window, NULL if none have been set.</summary>
	private SqlBindVariables? _BindVariablesValue = null;

	/// <summary>Transaction mode chosen for the tab.</summary>
	private SqlTransactionMode _ChosenMode = SqlTransactionMode.AUTO_COMMIT;

	/// <summary>Determines if statements that have changed the catalog have been executed that have not been taken yet, 1 if so.</summary>
	private int _Ddl = 0;

	/// <summary>Determines if executed statements are recorded in the history.</summary>
	private bool _RecordValue = true;

	/// <summary>Synchronization context of the user interface, for the messages of the connection; NULL before
	///          <see cref="_Use"/>.</summary>
	private SynchronizationContext? _Context = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="number">Number of the tab among the tabs of the window, starting at 1.</param>
	internal _ScriptPage(int number): base()
	{
		_Number = number;
		_Editor = new SqlEditor() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None };
		_Results = new SqlResultView() { Dock = DockStyle.Fill, Visible = false };
		_Results.TransactionLog = _TransactionLog;
		_Editor.TextChanged += _Editor_TextChanged;
		_Info = new _ScriptInfoBar(this);

		Controls.Add(_Editor);
		Controls.Add(_Info);
		_UpdateText();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the script has got or lost unsaved changes, or its file has changed.</summary>
	internal event EventHandler? _StateChanged;

	/// <summary>Occurs when the state of the connection of the tab or its transaction has changed.</summary>
	/// <remarks>The event can be raised on any thread.</remarks>
	internal event EventHandler? _SessionChanged;

	/// <summary>Occurs when a statement has been executed that is recorded in the history (see <see cref="_Record"/>).</summary>
	/// <remarks>The event is raised on the thread that executes the script.</remarks>
	internal event EventHandler<SqlExecutedEventArgs>? _Executed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the SQL editor.</summary>
	internal SqlEditor _Editor
	{
		get;
	}


	/// <summary>Gets the result view.</summary>
	internal SqlResultView _Results
	{
		get;
	}


	/// <summary>Gets the transaction log of the tab.</summary>
	internal SqlTransactionLog _TransactionLog
	{
		get;
	} = new();


	/// <summary>Gets the info bar below the editor.</summary>
	internal _ScriptInfoBar _Info
	{
		get;
	}


	/// <summary>Gets the number of the tab among the tabs of the window, starting at 1.</summary>
	internal int _Number
	{
		get;
	}


	/// <summary>Gets the script file, NULL if the script has no file.</summary>
	internal _ScriptFile? _File
	{
		get; private set;
	}


	/// <summary>Gets if the script has unsaved changes.</summary>
	internal bool _Modified
	{
		get; private set;
	}


	/// <summary>Gets if the script is empty and has no file, so that it can be replaced by a script that is opened.</summary>
	internal bool _IsBlank
	{
		get { return ((_File is null) && string.IsNullOrWhiteSpace(_Editor.Text)); }
	}


	/// <summary>Gets the name of the script: the file name, or "Script n".</summary>
	internal string _Title
	{
		get { return (_File?._Name ?? "rqoon:script.untitled".LookUp("Script $N", ("N", _Number))); }
	}


	/// <summary>Gets the name of the script, followed by <c>*</c> while it has unsaved changes.</summary>
	internal string _Caption
	{
		get { return (_Title + (_Modified ? "*" : string.Empty)); }
	}


	/// <summary>Gets the version of the editor text; it changes with every change.</summary>
	internal int _Version
	{
		get; private set;
	}


	/// <summary>Gets or sets the position of the last script executed in the editor, -1 if it was not executed from the editor.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _RunOffset
	{
		get; set;
	} = -1;


	/// <summary>Gets or sets the version of the editor text when the last script was executed.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _RunVersion
	{
		get; set;
	} = -1;


	/// <summary>Gets the clone of the connection the tab works with, NULL if the window has no connection.</summary>
	internal IDbProvider? _Provider
	{
		get; private set;
	}


	/// <summary>Gets the interpreter of the clone, NULL if the window has no connection.</summary>
	internal ISqlInterpreter? _Interpreter
	{
		get; private set;
	}


	/// <summary>Gets or sets the bind variables the interpreter works with, the variables of the window; NULL for own variables
	///          of the interpreter.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal SqlBindVariables? _BindVariables
	{
		get { return _BindVariablesValue; }
		set
		{
			_BindVariablesValue = value;
			if((value is not null) && (_Interpreter is not null)) { _Interpreter.BindVariables = value; }
		}
	}


	/// <summary>Gets the transaction mode of the tab; it is kept when the window is connected to another connection.</summary>
	/// <remarks>With a connection that does not support transactions (<see cref="ISqlLanguage.SupportsTransactions"/>), the mode is
	///          always <see cref="SqlTransactionMode.AUTO_COMMIT"/>; the chosen mode applies again with the next connection.</remarks>
	internal SqlTransactionMode _Mode
	{
		get { return ((_Interpreter?.Language.SupportsTransactions == false) ? SqlTransactionMode.AUTO_COMMIT : _ChosenMode); }
	}


	/// <summary>Gets or sets the cancellation source of the running script, NULL if no script is running.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal CancellationTokenSource? _Running
	{
		get; set;
	}


	/// <summary>Gets or sets the task of the running script, NULL if no script is running.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Task? _RunTask
	{
		get; set;
	}


	/// <summary>Gets or sets the run that is executing, NULL if none.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal SqlRun? _Run
	{
		get; set;
	}


	/// <summary>Gets or sets if the statements executed in the tab are recorded in the history; the window turns it off while it
	///          executes statements from the explorer.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _Record
	{
		get { return Volatile.Read(ref _RecordValue); }
		set { Volatile.Write(ref _RecordValue, value); }
	}


	/// <summary>Gets if a transaction is open.</summary>
	internal bool _HasTransaction
	{
		get { return (_Provider?.Transaction is not null); }
	}


	/// <summary>Gets if the open transaction has changes that have not been committed.</summary>
	/// <remarks>The changes are the open entries of the transaction log (<see cref="_ChangeCount"/>).</remarks>
	internal bool _HasChanges
	{
		get { return (_HasTransaction && (_TransactionLog.OpenCount > 0)); }
	}


	/// <summary>Gets the number of changes of the open transaction that have not been committed: the open entries of the
	///          transaction log; changes undone by a rollback to a savepoint are not counted.</summary>
	internal int _ChangeCount
	{
		get { return (_HasTransaction ? _TransactionLog.OpenCount : 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets if statements that have changed the catalog have been executed whose changes other connections can see, and
	///          resets it.</summary>
	/// <returns>Returns TRUE if statements that have changed the catalog (DDL, or writes that have created a collection) have been
	///          executed since the last call and no transaction is open, otherwise returns FALSE.</returns>
	/// <remarks>Such statements in a transaction are kept until the transaction has ended.</remarks>
	internal bool _TakeDdl()
	{
		if(_HasTransaction) { return false; }
		return (Interlocked.Exchange(ref _Ddl, 0) != 0);
	}


	/// <summary>Shows a script that has been read.</summary>
	/// <param name="file">Script file.</param>
	/// <param name="text">Text.</param>
	internal void _Load(_ScriptFile file, string text)
	{
		_Editor.Text = text;
		_Editor.Select(0, 0);
		_SetFile(file, _Editor.Text);
	}


	/// <summary>Saves the script.</summary>
	/// <param name="file">Script file.</param>
	/// <exception cref="IOException">Thrown when the file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be accessed.</exception>
	internal void _Save(_ScriptFile file)
	{
		string text = _Editor.Text;

		file._Write(text);
		_SetFile(file, text);
	}


	/// <summary>Makes the tab work with a clone of a connection; the clone is not opened.</summary>
	/// <param name="connection">Connection.</param>
	/// <remarks>A previous clone must have been released with <see cref="_ReleaseAsync"/>.</remarks>
	internal void _Use(IDbProvider connection)
	{
		_Provider = connection.Clone();
		_Provider.StateChanged += _Provider_StateChanged;
		_Provider.TransactionChanged += _Provider_TransactionChanged;
		_Provider.MessageReceived += _Provider_MessageReceived;
		if(_Provider is IDbHostProvider host) { host.GuestChanged += _Provider_GuestChanged; }
		_Context = SynchronizationContext.Current;

		_CreateInterpreter();
	}


	/// <summary>Creates the interpreter for the connection of the tab and sets the language of editor and results.</summary>
	/// <remarks>A previous interpreter is replaced; its transaction mode is kept.</remarks>
	private void _CreateInterpreter()
	{
		if(_Provider is null) { return; }

		if(_Interpreter is not null) { _Interpreter.Executed -= _Interpreter_Executed; }

		_Interpreter = _Provider.CreateInterpreter();
		_Interpreter.TransactionMode = _Mode;
		_Interpreter.Executed += _Interpreter_Executed;
		if(_BindVariablesValue is not null) { _Interpreter.BindVariables = _BindVariablesValue; }
		_Interpreter.TransactionLog = _TransactionLog;

		_Editor.Language = _Provider.Language;
		_Results.Language = _Provider.Language;
		_Editor.ClientCommands = _Interpreter.ClientCommands;
		_Info._Update();
	}


	/// <summary>Releases the clone of the connection: it is closed and disposed.</summary>
	/// <returns>Returns a task that completes when the clone has been released.</returns>
	internal async Task _ReleaseAsync()
	{
		IDbProvider? p = _Provider;
		ISqlInterpreter? interpreter = _Interpreter;
		_Provider = null;
		_Interpreter = null;
		if(p is null) return;

		p.StateChanged -= _Provider_StateChanged;
		p.TransactionChanged -= _Provider_TransactionChanged;
		p.MessageReceived -= _Provider_MessageReceived;
		if(p is IDbHostProvider host) { host.GuestChanged -= _Provider_GuestChanged; }
		if(interpreter is not null) { interpreter.Executed -= _Interpreter_Executed; }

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


	/// <summary>Sets the transaction mode of the tab.</summary>
	/// <param name="mode">Transaction mode.</param>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open while switching to
	///                                             <see cref="SqlTransactionMode.AUTO_COMMIT"/>, or a script is running.</exception>
	internal void _SetMode(SqlTransactionMode mode)
	{
		if(_Interpreter is not null) { _Interpreter.TransactionMode = mode; }
		_ChosenMode = mode;
	}


	/// <summary>Updates the text of the tab, for example after the language has changed.</summary>
	internal void _UpdateText()
	{
		Text = _Caption + _ScriptTabControl._BUTTON_SPACE;
		ToolTipText = (_File?._Path ?? string.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the file and the saved text.</summary>
	/// <param name="file">Script file.</param>
	/// <param name="text">Saved text.</param>
	private void _SetFile(_ScriptFile file, string text)
	{
		_File = file;
		_SavedText = text;
		_UpdateModified(true);
		_Info._Update();
	}


	/// <summary>Updates if the script has unsaved changes.</summary>
	/// <param name="changed">Determines if the state is reported as changed in any case, for example because the file has
	///                       changed.</param>
	private void _UpdateModified(bool changed = false)
	{
		string text = _Editor.Text;
		bool modified = ((_File is null) ? (!string.IsNullOrWhiteSpace(text)) : (text != _SavedText));

		if((modified == _Modified) && (!changed)) return;
		_Modified = modified;
		_UpdateText();
		_StateChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] TabPage                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	/// <remarks>The result view is disposed as well.</remarks>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Results.Dispose(); }
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Editor text changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_TextChanged(object? sender, EventArgs e)
	{
		_Version++;
		_UpdateModified();
	}


	/// <summary>State of the connection changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Provider_StateChanged(object? sender, DbProviderStateEventArgs e)
	{
		_SessionChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Guest of the connection changed, for example ODBC has recognized MariaDB: the tab gets the interpreter and the
	///          language of the new guest.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread. The guest changes while the connection is opened, before a script runs.</remarks>
	private void _Provider_GuestChanged(object? sender, EventArgs e)
	{
		void change()
		{
			if((_Provider is null) || (!ReferenceEquals(sender, _Provider)) || _Editor.IsDisposed) { return; }

			_CreateInterpreter();
			_SessionChanged?.Invoke(this, EventArgs.Empty);
		}

		if(_Context is null) { change(); }
		else { _Context.Post(m => change(), null); }
	}


	/// <summary>Transaction of the connection begun, committed or rolled back.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Provider_TransactionChanged(object? sender, DbTransactionEventArgs e)
	{
		_SessionChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Message of the connection outside a statement, for example a notification of <c>LISTEN</c>: it is shown in the
	///          results.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event can be raised on any thread.</remarks>
	private void _Provider_MessageReceived(object? sender, DbMessageEventArgs e)
	{
		_Context?.Post(m =>
		{
			if(!_Results.IsDisposed) { _Results.ShowMessage(e.Message); }
		}, null);
	}


	/// <summary>Statement executed: it is passed on for the history; a statement that has changed the catalog (DDL, or a write
	///          that has created a collection, <see cref="SqlExecutedEventArgs.ChangesCatalog"/>) is remembered for
	///          <see cref="_TakeDdl"/>. Changes in a transaction are recorded by the interpreter in the transaction log.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event is raised on the thread that executes the script.</remarks>
	private void _Interpreter_Executed(object? sender, SqlExecutedEventArgs e)
	{
		if(_Record) { _Executed?.Invoke(this, e); }

		if(e.Succeeded && e.ChangesCatalog) { Volatile.Write(ref _Ddl, 1); }
	}
}
