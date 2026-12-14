namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface execute SQL scripts and client commands on the connection of a provider.</summary>
/// <remarks><para>Every connection window and every shell session has its own interpreter (see
///          <see cref="IDbProvider.CreateInterpreter"/>). An interpreter executes one script at a time.</para>
///          <para>Results are returned as an asynchronous stream of <see cref="SqlResult"/> objects; the text view, the table view
///          and the shell are different presentations of the same stream. Whether a statement returns rows is decided by its
///          result, not by its kind.</para>
///          <para><c>COMMIT</c> and <c>ROLLBACK</c> in a script are executed through the provider, so
///          <see cref="IDbProvider.TransactionChanged"/> is raised.</para>
///          <para>Implementations derive from <see cref="SqlInterpreter"/>.</para></remarks>
public interface ISqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a statement has been executed, successfully or not.</summary>
	/// <remarks>The event can be raised on any thread. The statement history attaches to this event.</remarks>
	public event EventHandler<SqlExecutedEventArgs>? Executed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider.</summary>
	public IDbProvider Provider { get; }


	/// <summary>Gets the SQL language.</summary>
	public ISqlLanguage Language { get; }


	/// <summary>Gets or sets the transaction mode.</summary>
	/// <remarks>After switching to <see cref="SqlTransactionMode.MANUAL"/>, a transaction is begun before the next statement.
	///          Switching to <see cref="SqlTransactionMode.AUTO_COMMIT"/> while a transaction is open is refused, so no changes are
	///          lost silently; the transaction has to be committed or rolled back first.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open while switching to
	///                                             <see cref="SqlTransactionMode.AUTO_COMMIT"/>, or a script is running.</exception>
	/// <exception cref="NotSupportedException">Thrown when switching to <see cref="SqlTransactionMode.MANUAL"/> and the DBMS does not
	///                                         support transactions (<see cref="ISqlLanguage.SupportsTransactions"/>).</exception>
	public SqlTransactionMode TransactionMode { get; set; }


	/// <summary>Gets if a script is running.</summary>
	public bool IsBusy { get; }


	/// <summary>Gets if the interpreter can explain statements (<see cref="SqlExecutionOptions.Explain"/>).</summary>
	/// <remarks>The default implementation returns FALSE.</remarks>
	public bool CanExplain
	{
		get { return false; }
	}


	/// <summary>Gets the client commands.</summary>
	public IReadOnlyList<ISqlClientCommand> ClientCommands { get; }


	/// <summary>Gets or sets the bind variables.</summary>
	/// <remarks><para>Statements refer to the variables with the prefixes of <see cref="SqlBindVariables.GetPrefixes"/>, for
	///          example <c>:id</c>; the values are bound as parameters. <c>/set</c> and <c>/unset</c> change the variables.</para>
	///          <para>Every interpreter has its own empty set at first. Interpreters can share a set, for example all tabs of a
	///          SQL window.</para></remarks>
	/// <exception cref="ArgumentNullException">Thrown when the value is NULL.</exception>
	public SqlBindVariables BindVariables { get; set; }


	/// <summary>Gets or sets the transaction log: the changes the interpreter has executed in transactions, the savepoints and
	///          how the transactions have ended.</summary>
	/// <remarks>Every interpreter has its own empty log at first. A client that creates a new interpreter for the same session,
	///          for example after reconnecting, can pass the log on.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the value is NULL.</exception>
	public SqlTransactionLog TransactionLog { get; set; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script.</summary>
	/// <remarks><para>The script is split into statements with <see cref="Language"/> and executed statement by statement on the
	///          thread pool. Results are produced as the execution proceeds.</para>
	///          <para>Only one reader can be open on a connection: the next result is produced after the rows of a
	///          <see cref="SqlResultSet"/> have been read; if the consumer moves on without reading them, the reader is closed.</para>
	///          <para>Cancelling the token cancels the running command where the driver supports it and ends the execution.</para></remarks>
	/// <param name="script">Script.</param>
	/// <param name="options">Options, NULL for the defaults.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a script is already running, the provider is not open or the
	///                                             script refers to bind variables that are not defined (see
	///                                             <see cref="GetUndefinedBindVariables"/>); nothing is executed then.</exception>
	public IAsyncEnumerable<SqlResult> ExecuteAsync(string script, SqlExecutionOptions? options = null, CancellationToken cancellationToken = default);


	/// <summary>Begins a bulk insert into a table.</summary>
	/// <remarks><para>The rows are inserted on the connection of the provider, in the way that is fastest for the DBMS (see
	///          <see cref="SqlBulkInsert"/>). Until the bulk insert is disposed, the interpreter is busy (<see cref="IsBusy"/>).</para>
	///          <para>If a transaction is open, the rows are inserted in it. Otherwise a transaction is begun: in
	///          <see cref="SqlTransactionMode.AUTO_COMMIT"/> it belongs to the bulk insert, which commits it (see
	///          <see cref="ISqlBulkInsert.OwnsTransaction"/>); in <see cref="SqlTransactionMode.MANUAL"/> it stays open, as it
	///          would for a statement of a script.</para></remarks>
	/// <param name="table">Qualified name of the table, quoted as required, for example <see cref="ICatalogItem.QualifiedName"/>.</param>
	/// <param name="columns">Names of the columns, not quoted.</param>
	/// <param name="options">Options, NULL for the defaults.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the bulk insert; the caller disposes it.</returns>
	/// <exception cref="ArgumentException">Thrown when no column is given.</exception>
	/// <exception cref="InvalidOperationException">Thrown when a script is running or the provider is not open.</exception>
	public Task<ISqlBulkInsert> BeginBulkInsertAsync(string table, IReadOnlyList<string> columns, SqlBulkOptions? options = null, CancellationToken cancellationToken = default);


	/// <summary>Executes a query and opens a reader for its rows.</summary>
	/// <remarks>The query is executed on the connection and in the transaction of the provider, without bind variables and
	///          without the history; the values are those of the results of a script. Until the reader is disposed, the interpreter
	///          is busy (<see cref="IsBusy"/>).</remarks>
	/// <param name="query">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the reader; the caller disposes it. A statement without rows returns a reader without columns.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a script is running or the provider is not open.</exception>
	public Task<ISqlRowReader> OpenReaderAsync(string query, CancellationToken cancellationToken = default);


	/// <summary>Gets the bind variables that a script refers to and that it does not set itself.</summary>
	/// <remarks>Variables that a <c>/set</c> in the script sets before they are used are not listed; these are the variables a
	///          client asks for before executing the script.</remarks>
	/// <param name="script">Script.</param>
	/// <returns>Returns the names of the variables, without prefix, in the order of their first use.</returns>
	public IReadOnlyList<string> GetBindVariableNames(string script);


	/// <summary>Gets the bind variables that a script refers to but that are not defined.</summary>
	/// <remarks>The statements are checked in order: variables that a <c>/set</c> in the script sets count as defined for the
	///          statements after it, variables that <c>/unset</c> removes as undefined.</remarks>
	/// <param name="script">Script.</param>
	/// <returns>Returns the names of the variables, without prefix, in the order of their first use; an empty list if all
	///          variables are defined.</returns>
	public IReadOnlyList<string> GetUndefinedBindVariables(string script);


	/// <summary>Determines if and how a result can be edited.</summary>
	/// <remarks>See <see cref="SqlInterpreter.GetEditTargetAsync"/>.</remarks>
	/// <param name="table">Result.</param>
	/// <param name="catalog">Catalog cache of the connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the target.</returns>
	public Task<SqlEditTarget> GetEditTargetAsync(SqlTable table, SqlCatalogCache catalog, CancellationToken cancellationToken = default);


	/// <summary>Gets the query that reads the rows of a table for editing them.</summary>
	/// <remarks>See <see cref="SqlInterpreter.GetTableQueryAsync"/>.</remarks>
	/// <param name="table">Table.</param>
	/// <param name="filter">Condition of the <c>WHERE</c> clause, NULL or empty for all rows.</param>
	/// <param name="order">Expressions of the <c>ORDER BY</c> clause, NULL or empty for no order.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the query.</returns>
	public Task<string> GetTableQueryAsync(ITableItem table, string? filter = null, string? order = null, CancellationToken cancellationToken = default);


	/// <summary>Applies the changes of an edited result.</summary>
	/// <remarks>See <see cref="SqlInterpreter.ApplyChangesAsync"/>.</remarks>
	/// <param name="changes">Changes.</param>
	/// <param name="cancellationToken">Cancellation token; cancelling rolls the changes back.</param>
	/// <returns>Returns the results.</returns>
	public IAsyncEnumerable<SqlResult> ApplyChangesAsync(SqlTableChanges changes, CancellationToken cancellationToken = default);


	/// <summary>Resolves the conflicts of an apply: the rows that have been changed or deleted since they have been read (see
	///          <see cref="SqlEditRow.IsConflict"/>) are read again.</summary>
	/// <remarks>See <see cref="SqlInterpreter.ResolveConflictsAsync"/>.</remarks>
	/// <param name="changes">Changes.</param>
	/// <param name="keepChanges">Determines if the changes are kept, so that the next apply overwrites the rows; otherwise they
	///                           are discarded.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows that have been read again.</returns>
	public Task<int> ResolveConflictsAsync(SqlTableChanges changes, bool keepChanges, CancellationToken cancellationToken = default);
}
