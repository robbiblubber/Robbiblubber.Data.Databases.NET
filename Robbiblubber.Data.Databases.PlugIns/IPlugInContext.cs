namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>The application passes this interface to plug-in commands: it describes the window the command is executed in.</summary>
/// <remarks><para>A context is created when a menu is opened or a command is executed; it is not valid afterwards, except for
///          <see cref="OpenReaderAsync"/> and <see cref="BeginBulkInsertAsync"/>. Connection settings and secrets are not
///          accessible.</para>
///          <para>Plug-ins access the database only through the application: readers, bulk inserts and scripts are executed with
///          the interpreter of the connection, so the DBMS implementation chooses the fastest way, values are read as in the
///          result tables and changes in a script tab are recorded in its transaction log. Transactions are ended by the user,
///          or by a script that a plug-in executes.</para></remarks>
public interface IPlugInContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the connection of the window, NULL if the window has no connection.</summary>
	public string? ConnectionName { get; }


	/// <summary>Gets if the window is connected.</summary>
	public bool IsConnected { get; }


	/// <summary>Gets the SQL language of the connection, NULL if the window has no connection.</summary>
	public ISqlLanguage? Language { get; }


	/// <summary>Gets the display name of the provider type of the connection, for example <c>PostgreSQL</c>; NULL if the window
	///          has no connection.</summary>
	public string? ProviderName { get; }


	/// <summary>Gets the version of the database server, NULL if the window is not connected or the provider does not tell it.</summary>
	public string? ServerVersion { get; }


	/// <summary>Gets the catalog of the connection, as the explorer shows it; NULL if the window is not connected.</summary>
	/// <remarks>Items are loaded when they are accessed (see <see cref="ICatalog.FindAsync"/>); the catalog can be used from any
	///          thread.</remarks>
	public ICatalog? Catalog { get; }


	/// <summary>Gets the window the command is executed in, NULL if the application has no windows (the shell).</summary>
	/// <remarks>Unlike the context, the window stays valid while it is open; panels and windows of the plug-in can keep it.</remarks>
	public IPlugInWindow? Window { get; }


	/// <summary>Gets the SQL editor, NULL if no script tab is selected.</summary>
	public IPlugInEditor? Editor { get; }


	/// <summary>Gets the table of the selected result tab of the selected script tab, NULL if no table is selected.</summary>
	/// <remarks>The table holds the rows that have been read; <see cref="SqlTable.HasMoreRows"/> tells if there are more.</remarks>
	public SqlTable? Table { get; }


	/// <summary>Gets the entry of the run log the command refers to: in the context menu of the run log
	///          (<see cref="PlugInMenuPaths.LOG"/>) the entry that has been clicked, otherwise NULL.</summary>
	public PlugInLogEntry? LogEntry { get; }


	/// <summary>Gets the catalog item the command refers to, NULL if it does not refer to one.</summary>
	/// <remarks><para>In the context menus of the explorer (<see cref="PlugInMenuPaths.EXPLORER_TABLE"/>,
	///          <see cref="PlugInMenuPaths.EXPLORER_VIEW"/>, <see cref="PlugInMenuPaths.EXPLORER_SCHEMA"/>) it is the item of the menu. In the main menu it is the item selected in
	///          the explorer while the explorer has the focus, so that a command can tell whether the user means the explorer or
	///          the result table (<see cref="Table"/>). In the context menu of the result tables it is NULL.</para>
	///          <para><see cref="ICatalogItem.Query"/> selects the data of tables and views.</para></remarks>
	public ICatalogItem? CatalogItem { get; }


	/// <summary>Gets the window the command is executed in, as owner of windows of the plug-in: in rqoon a
	///          <c>System.Windows.Forms.Form</c>.</summary>
	public object? Owner { get; }


	/// <summary>Gets if the window has a selected script tab that a reader or bulk insert can work with
	///          (<see cref="PlugInConnection.SCRIPT_TAB"/>).</summary>
	/// <remarks>Checked when the context is created; the tab can be busy executing a script later.</remarks>
	public bool HasScriptTab { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a message in the status bar.</summary>
	/// <param name="text">Text.</param>
	public void ShowMessage(string text);


	/// <summary>Shows an error message in a message box.</summary>
	/// <param name="text">Text.</param>
	public void ShowError(string text);


	/// <summary>Copies text to the clipboard.</summary>
	/// <param name="text">Text.</param>
	public void SetClipboardText(string text);


	/// <summary>Opens a new script tab with a text and selects it; the text is not executed.</summary>
	/// <param name="text">Text.</param>
	/// <remarks>The shell ignores the call.</remarks>
	public void OpenScriptTab(string text);


	/// <summary>Executes a query and opens a reader for its rows, for example to read all rows of a table.</summary>
	/// <param name="query">Query, for example <see cref="ICatalogItem.Query"/>.</param>
	/// <param name="connection">Connection the query is executed on.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the reader; the plug-in disposes it. It can be used from any thread.</returns>
	/// <remarks>Values are returned as in the result tables; <see cref="DBNull"/> is returned as NULL.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the window is not connected, there is no script tab, or a script
	///                                             is running in it.</exception>
	public Task<ISqlRowReader> OpenReaderAsync(string query, PlugInConnection connection = PlugInConnection.SEPARATE, CancellationToken cancellationToken = default);


	/// <summary>Begins a bulk insert into a table.</summary>
	/// <param name="table">Qualified name of the table, for example <see cref="ICatalogItem.QualifiedName"/>.</param>
	/// <param name="columns">Names of the columns, not quoted.</param>
	/// <param name="options">Options, NULL for the defaults.</param>
	/// <param name="connection">Connection the rows are inserted on.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the bulk insert; the plug-in completes and disposes it. It can be used from any thread, but only from one at
	///          a time.</returns>
	/// <remarks>See <see cref="ISqlBulkInsert"/> for the transaction handling and <see cref="PlugInConnection"/> for the
	///          connections.</remarks>
	/// <exception cref="ArgumentException">Thrown when no column is given.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the window is not connected, there is no script tab, or a script
	///                                             is running in it.</exception>
	public Task<ISqlBulkInsert> BeginBulkInsertAsync(string table, IReadOnlyList<string> columns, SqlBulkOptions? options = null,
													 PlugInConnection connection = PlugInConnection.SEPARATE, CancellationToken cancellationToken = default);


	/// <summary>Executes a script, for example statements that change data or the schema.</summary>
	/// <param name="script">Script; it can contain several statements, client commands and bind variables.</param>
	/// <param name="connection">Connection the script is executed on.</param>
	/// <param name="options">Options, NULL for the defaults (stop on error, all rows).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results as the interpreter produces them; the rows of a <see cref="SqlResultSet"/> have to be read
	///          before the next result. The script runs while the results are enumerated.</returns>
	/// <remarks><para>The script is executed as in a script tab: in its transaction mode, with the bind variables of the window
	///          and recorded in the transaction log, but not in the history and without showing the results.
	///          With <see cref="PlugInConnection.SEPARATE"/>, it runs in auto-commit on a connection that is closed when the
	///          enumeration ends.</para>
	///          <para>After successful DDL statements, the explorers are refreshed if the user has switched that on.</para></remarks>
	/// <exception cref="InvalidOperationException">Thrown when the results are enumerated and the window is not connected, there is
	///                                             no script tab, a script is running in it, or a bind variable is not
	///                                             defined.</exception>
	public IAsyncEnumerable<SqlResult> ExecuteAsync(string script, PlugInConnection connection = PlugInConnection.SEPARATE, SqlExecutionOptions? options = null,
													CancellationToken cancellationToken = default);


	/// <summary>Executes a script in the selected script tab as if the user had executed it: the results are shown in the tab
	///          and the statements are recorded in the history.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run when the script has ended, NULL if nothing has been executed because the script is empty, a script
	///          is running in the tab or the window cannot connect.</returns>
	/// <remarks>The method can be called on any thread; the script is started on the thread of the window.</remarks>
	public Task<SqlRun?> RunInScriptTabAsync(string script);


	/// <summary>Refreshes the explorers of the windows of the connection, for example after a plug-in has changed the schema.</summary>
	/// <remarks>The method can be called on any thread; it returns before the explorers have been loaded again.</remarks>
	public void RefreshCatalog();
}
