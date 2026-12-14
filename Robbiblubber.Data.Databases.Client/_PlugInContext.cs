namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.CompilerServices;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class implements the context of plug-in commands for a SQL window.</summary>
/// <remarks>The context describes the window at the time it is created: the connection, the selected script tab, its selected
///          result table and the catalog item the command refers to.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PlugInContext: IPlugInContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Window.</summary>
	private readonly _SqlWindow _Window;

	/// <summary>Connection of the explorer, NULL if the window has no connection.</summary>
	private readonly IDbProvider? _Provider;

	/// <summary>Selected script tab, NULL if there is none.</summary>
	private readonly _ScriptPage? _Page;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class for the main menu: the catalog item is the item selected in the explorer while
	///          the explorer has the focus.</summary>
	/// <param name="window">Window.</param>
	internal _PlugInContext(_SqlWindow window): this(window, window._GetFocusedCatalogItem())
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="window">Window.</param>
	/// <param name="item">Catalog item the command refers to, NULL for none.</param>
	internal _PlugInContext(_SqlWindow window, ICatalogItem? item): this(window, item, null)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="window">Window.</param>
	/// <param name="item">Catalog item the command refers to, NULL for none.</param>
	/// <param name="logEntry">Entry of the run log the command refers to, NULL for none.</param>
	internal _PlugInContext(_SqlWindow window, ICatalogItem? item, PlugInLogEntry? logEntry)
	{
		_Window = window;
		_Provider = window._Provider;
		CatalogItem = item;
		LogEntry = logEntry;

		IDbProvider? connection = window._Connection;
		ConnectionName = connection?.Name;
		IsConnected = (window._Provider?.State == DbProviderState.OPEN);
		Language = connection?.Language;
		ProviderName = connection?.Descriptor.DisplayName;
		_ScriptPage? page = window._SelectedScriptPage;
		_Page = page;
		Editor = ((page is null) ? null : new _Editor(page._Editor));
		Table = page?._Results.SelectedTable;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the interpreter for a connection.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the interpreter and the provider that has been opened for it, NULL for the provider of the script tab.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the window is not connected, there is no script tab, or a script is
	///                                             running in it.</exception>
	private async Task<(ISqlInterpreter Interpreter, IDbProvider? Separate)> _GetInterpreterAsync(PlugInConnection connection, CancellationToken cancellationToken)
	{
		if((_Provider is null) || (_Provider.State != DbProviderState.OPEN)) { throw new InvalidOperationException("The window is not connected."); }

		if(connection == PlugInConnection.SCRIPT_TAB)
		{
			_ScriptPage page = (_Page ?? throw new InvalidOperationException("There is no script tab."));
			IDbProvider p = (page._Provider ?? throw new InvalidOperationException("The script tab has no connection."));
			if(page._Running is not null) { throw new InvalidOperationException("A script is running in the script tab."); }

			if(p.State == DbProviderState.BROKEN) { await p.CloseAsync().ConfigureAwait(false); }
			if(p.State != DbProviderState.OPEN) { await p.OpenAsync(cancellationToken).ConfigureAwait(false); }

			return ((page._Interpreter ?? throw new InvalidOperationException("The script tab has no connection.")), null);
		}

		IDbProvider separate = _Provider.Clone();
		try
		{
			await separate.OpenAsync(cancellationToken).ConfigureAwait(false);
			return (separate.CreateInterpreter(), separate);
		}
		catch(Exception)
		{
			await separate.DisposeAsync().ConfigureAwait(false);
			throw;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugInContext                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	public string? ConnectionName
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsConnected
	{
		get;
	}


	/// <inheritdoc/>
	public ISqlLanguage? Language
	{
		get;
	}


	/// <inheritdoc/>
	public string? ProviderName
	{
		get;
	}


	/// <inheritdoc/>
	public string? ServerVersion
	{
		get
		{
			if((_Provider is null) || (_Provider.State != DbProviderState.OPEN)) { return null; }
			try
			{
				string? rval = _Provider.Connection?.ServerVersion;
				return (string.IsNullOrWhiteSpace(rval) ? null : rval);
			}
			catch(Exception) { return null; }
		}
	}


	/// <inheritdoc/>
	public ICatalog? Catalog
	{
		get
		{
			if((_Provider is null) || (_Provider.State != DbProviderState.OPEN)) { return null; }
			try
			{
				return _Provider.Catalog;
			}
			catch(Exception) { return null; }
		}
	}


	/// <inheritdoc/>
	public IPlugInWindow? Window
	{
		get { return _Window._PlugInWindow; }
	}


	/// <inheritdoc/>
	public IPlugInEditor? Editor
	{
		get;
	}


	/// <inheritdoc/>
	public SqlTable? Table
	{
		get;
	}


	/// <inheritdoc/>
	public ICatalogItem? CatalogItem
	{
		get;
	}


	/// <inheritdoc/>
	public PlugInLogEntry? LogEntry
	{
		get;
	}


	/// <inheritdoc/>
	public object? Owner
	{
		get { return _Window; }
	}


	/// <inheritdoc/>
	public void ShowMessage(string text)
	{
		_Window._ShowMessage(text ?? string.Empty);
	}


	/// <inheritdoc/>
	public void ShowError(string text)
	{
		_Program._ShowError(_Window, text ?? string.Empty);
	}


	/// <inheritdoc/>
	public void SetClipboardText(string text)
	{
		if(string.IsNullOrEmpty(text)) { Clipboard.Clear(); }
		else { Clipboard.SetText(text); }
	}


	/// <inheritdoc/>
	/// <remarks>The method can be called on any thread; the tab is opened on the thread of the window.</remarks>
	public void OpenScriptTab(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if(_Window.IsDisposed) return;
		if(_Window.InvokeRequired)
		{
			_Window.BeginInvoke(() => OpenScriptTab(text));
			return;
		}
		_Window._OpenScriptTab(text);
	}


	/// <inheritdoc/>
	public bool HasScriptTab
	{
		get { return (_Page?._Provider is not null); }
	}


	/// <inheritdoc/>
	public async Task<ISqlRowReader> OpenReaderAsync(string query, PlugInConnection connection = PlugInConnection.SEPARATE, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(query);

		(ISqlInterpreter interpreter, IDbProvider? separate) = await _GetInterpreterAsync(connection, cancellationToken).ConfigureAwait(false);
		try
		{
			ISqlRowReader rval = await interpreter.OpenReaderAsync(query, cancellationToken).ConfigureAwait(false);
			return ((separate is null) ? rval : new _SeparateReader(rval, separate));
		}
		catch(Exception)
		{
			if(separate is not null) { await separate.DisposeAsync().ConfigureAwait(false); }
			throw;
		}
	}


	/// <inheritdoc/>
	public async Task<ISqlBulkInsert> BeginBulkInsertAsync(string table, IReadOnlyList<string> columns, SqlBulkOptions? options = null,
														   PlugInConnection connection = PlugInConnection.SEPARATE, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(table);
		ArgumentNullException.ThrowIfNull(columns);

		(ISqlInterpreter interpreter, IDbProvider? separate) = await _GetInterpreterAsync(connection, cancellationToken).ConfigureAwait(false);
		try
		{
			ISqlBulkInsert rval = await interpreter.BeginBulkInsertAsync(table, columns, options, cancellationToken).ConfigureAwait(false);
			return ((separate is null) ? rval : new _SeparateBulkInsert(rval, separate));
		}
		catch(Exception)
		{
			if(separate is not null) { await separate.DisposeAsync().ConfigureAwait(false); }
			throw;
		}
	}



	/// <inheritdoc/>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(string script, PlugInConnection connection = PlugInConnection.SEPARATE, SqlExecutionOptions? options = null,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(script);

		(ISqlInterpreter interpreter, IDbProvider? separate) = await _GetInterpreterAsync(connection, cancellationToken).ConfigureAwait(false);
		_ScriptPage? page = ((separate is null) ? _Page : null);
		bool ddl = false;

		if(page is not null) { page._Record = false; }
		try
		{
			await foreach(SqlResult i in interpreter.ExecuteAsync(script, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
			{
				if((i is SqlStatementFinished f) && f.Succeeded && f.ChangesCatalog) { ddl = true; }
				yield return i;
			}
		}
		finally
		{
			if(page is not null)
			{
				page._Record = true;
				_Window._RefreshAfterDdl(page);
			}
			else
			{
				if(separate is not null) { await separate.DisposeAsync().ConfigureAwait(false); }
				if(ddl) { _Window._RefreshExplorers(true); }
			}
		}
	}


	/// <inheritdoc/>
	public Task<SqlRun?> RunInScriptTabAsync(string script)
	{
		ArgumentNullException.ThrowIfNull(script);

		if(_Window.IsDisposed) { return Task.FromResult<SqlRun?>(null); }
		if(_Window.InvokeRequired) { return (Task<SqlRun?>) _Window.Invoke(new Func<Task<SqlRun?>>(() => _Window._RunAsync(script))); }
		return _Window._RunAsync(script);
	}


	/// <inheritdoc/>
	public void RefreshCatalog()
	{
		_Window._RefreshExplorers(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SeparateReader                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements a reader on a connection of its own, which it closes when it is disposed.</summary>
	private sealed class _SeparateReader: ISqlRowReader
	{
		/// <summary>Reader.</summary>
		private readonly ISqlRowReader _Reader;

		/// <summary>Connection.</summary>
		private readonly IDbProvider _Connection;


		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="reader">Reader.</param>
		/// <param name="connection">Connection.</param>
		internal _SeparateReader(ISqlRowReader reader, IDbProvider connection)
		{
			_Reader = reader;
			_Connection = connection;
		}


		/// <inheritdoc/>
		public IReadOnlyList<SqlColumn> Columns
		{
			get { return _Reader.Columns; }
		}


		/// <inheritdoc/>
		public long RowCount
		{
			get { return _Reader.RowCount; }
		}


		/// <inheritdoc/>
		public ValueTask<object?[]?> ReadAsync(CancellationToken cancellationToken = default)
		{
			return _Reader.ReadAsync(cancellationToken);
		}


		/// <inheritdoc/>
		public async ValueTask DisposeAsync()
		{
			try
			{
				await _Reader.DisposeAsync().ConfigureAwait(false);
			}
			finally { await _Connection.DisposeAsync().ConfigureAwait(false); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SeparateBulkInsert                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements a bulk insert on a connection of its own, which it closes when it is disposed.</summary>
	private sealed class _SeparateBulkInsert: ISqlBulkInsert
	{
		/// <summary>Bulk insert.</summary>
		private readonly ISqlBulkInsert _Insert;

		/// <summary>Connection.</summary>
		private readonly IDbProvider _Connection;


		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="insert">Bulk insert.</param>
		/// <param name="connection">Connection.</param>
		internal _SeparateBulkInsert(ISqlBulkInsert insert, IDbProvider connection)
		{
			_Insert = insert;
			_Connection = connection;
		}


		/// <inheritdoc/>
		public string Table
		{
			get { return _Insert.Table; }
		}


		/// <inheritdoc/>
		public IReadOnlyList<SqlColumn> Columns
		{
			get { return _Insert.Columns; }
		}


		/// <inheritdoc/>
		public bool OwnsTransaction
		{
			get { return _Insert.OwnsTransaction; }
		}


		/// <inheritdoc/>
		public long RowCount
		{
			get { return _Insert.RowCount; }
		}


		/// <inheritdoc/>
		public long CommittedCount
		{
			get { return _Insert.CommittedCount; }
		}


		/// <inheritdoc/>
		public ValueTask WriteAsync(IReadOnlyList<object?> values, CancellationToken cancellationToken = default)
		{
			return _Insert.WriteAsync(values, cancellationToken);
		}


		/// <inheritdoc/>
		public Task<long> FlushAsync(CancellationToken cancellationToken = default)
		{
			return _Insert.FlushAsync(cancellationToken);
		}


		/// <inheritdoc/>
		public Task<long> CompleteAsync(CancellationToken cancellationToken = default)
		{
			return _Insert.CompleteAsync(cancellationToken);
		}


		/// <inheritdoc/>
		public async ValueTask DisposeAsync()
		{
			try
			{
				await _Insert.DisposeAsync().ConfigureAwait(false);
			}
			finally { await _Connection.DisposeAsync().ConfigureAwait(false); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Editor                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class gives plug-ins access to a SQL editor.</summary>
	[SupportedOSPlatform("windows")]
	private sealed class _Editor: IPlugInEditor
	{
		/// <summary>Editor.</summary>
		private readonly SqlEditor _Control;


		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="control">Editor.</param>
		internal _Editor(SqlEditor control)
		{
			_Control = control;
		}


		/// <inheritdoc/>
		public string Text
		{
			get { return _Control.Text; }
		}


		/// <inheritdoc/>
		public string SelectedText
		{
			get { return (_Control.SelectedText ?? string.Empty); }
		}


		/// <inheritdoc/>
		public bool IsReadOnly
		{
			get { return (_Control.ReadOnly || _Control.IsDisposed); }
		}


		/// <inheritdoc/>
		public int SelectionStart
		{
			get { return _Control.SelectionStart; }
		}


		/// <inheritdoc/>
		public int SelectionLength
		{
			get { return _Control.SelectionLength; }
		}


		/// <inheritdoc/>
		public SqlStatement? CurrentStatement
		{
			get { return (_Control.IsDisposed ? null : _Control.GetCurrentStatement()); }
		}


		/// <inheritdoc/>
		public void Insert(string text)
		{
			ArgumentNullException.ThrowIfNull(text);
			if(IsReadOnly) { throw new InvalidOperationException("The editor is read-only."); }

			_Control.InsertText(text);
			_Control.Focus();
		}


		/// <inheritdoc/>
		public void Replace(int start, int length, string text)
		{
			ArgumentNullException.ThrowIfNull(text);
			_CheckRange(start, length);
			if(IsReadOnly) { throw new InvalidOperationException("The editor is read-only."); }

			_Control.Select(start, length);
			_Control.InsertText(text);
			_Control.Select(start, text.Length);
			_Control.ScrollToCaret();
			_Control.Focus();
		}


		/// <inheritdoc/>
		public void Select(int start, int length)
		{
			_CheckRange(start, length);

			_Control.Select(start, length);
			_Control.ScrollToCaret();
		}


		/// <inheritdoc/>
		public string GetExecutionText(out int offset)
		{
			return _Control.GetExecutionText(out offset);
		}


		/// <summary>Checks that a part is within the text.</summary>
		/// <param name="start">Start.</param>
		/// <param name="length">Length.</param>
		/// <exception cref="ArgumentOutOfRangeException">Thrown when the part is not within the text.</exception>
		private void _CheckRange(int start, int length)
		{
			int n = _Control.TextLength;
			if((start < 0) || (start > n)) { throw new ArgumentOutOfRangeException(nameof(start)); }
			if((length < 0) || (length > (n - start))) { throw new ArgumentOutOfRangeException(nameof(length)); }
		}
	}
}
