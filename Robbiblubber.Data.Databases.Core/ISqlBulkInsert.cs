namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface insert many rows into a table in the way that is fastest for the DBMS.</summary>
/// <remarks><para>A bulk insert is begun with <see cref="ISqlInterpreter.BeginBulkInsertAsync"/>. The rows are written with
///          <see cref="WriteAsync"/> and sent to the database in batches; <see cref="CompleteAsync"/> sends the remaining rows and
///          ends the bulk insert. While it is open, the interpreter is busy and executes no scripts.</para>
///          <para>If no transaction was open when the bulk insert was begun and the interpreter is in
///          <see cref="SqlTransactionMode.AUTO_COMMIT"/>, the bulk insert begins a transaction of its own
///          (<see cref="OwnsTransaction"/>): <see cref="CompleteAsync"/> commits it, disposing the bulk insert without completing it
///          rolls it back. Otherwise the rows are inserted in the transaction of the interpreter, which stays open; nothing is
///          committed or rolled back, and rows inserted before an error stay in the transaction.</para>
///          <para>The inserted rows are recorded in the transaction log of the interpreter as one change per transaction.</para>
///          <para>Values are passed to the driver as they are; <see cref="Columns"/> tells which .NET types the columns have. NULL
///          inserts NULL.</para></remarks>
public interface ISqlBulkInsert: IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the qualified name of the table.</summary>
	public string Table { get; }


	/// <summary>Gets the columns that are inserted, in the order of the values of a row.</summary>
	/// <remarks><see cref="SqlColumn.Type"/> is the .NET type the driver expects for the column.</remarks>
	public IReadOnlyList<SqlColumn> Columns { get; }


	/// <summary>Gets if the bulk insert has begun the transaction itself and commits it.</summary>
	public bool OwnsTransaction { get; }


	/// <summary>Gets the number of rows that have been sent to the database successfully.</summary>
	public long RowCount { get; }


	/// <summary>Gets the number of rows that have been committed; always 0 if the bulk insert does not own the transaction.</summary>
	public long CommittedCount { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes a row.</summary>
	/// <remarks>The values are copied. The row is sent with the next batch; an error of the batch is thrown by the call that
	///          sends it.</remarks>
	/// <param name="values">Values, one per column of <see cref="Columns"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the row has been taken over.</returns>
	/// <exception cref="ArgumentException">Thrown when the number of values does not match the number of columns.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the bulk insert has been completed or has failed.</exception>
	/// <exception cref="SqlBulkInsertException">Thrown when a batch fails; the bulk insert cannot be continued.</exception>
	public ValueTask WriteAsync(IReadOnlyList<object?> values, CancellationToken cancellationToken = default);


	/// <summary>Sends the rows that have been written but not sent yet, without committing.</summary>
	/// <remarks>Afterwards <see cref="RowCount"/> includes all rows written. The bulk insert stays open: a caller can, for example,
	///          let the user decide whether to complete it (commit) or dispose it (roll back).</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows sent.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the bulk insert has been completed or has failed.</exception>
	/// <exception cref="SqlBulkInsertException">Thrown when the batch fails.</exception>
	public Task<long> FlushAsync(CancellationToken cancellationToken = default);


	/// <summary>Sends the remaining rows and ends the bulk insert; a transaction of its own is committed.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows inserted.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the bulk insert has been completed or has failed.</exception>
	/// <exception cref="SqlBulkInsertException">Thrown when the last batch fails.</exception>
	public Task<long> CompleteAsync(CancellationToken cancellationToken = default);
}
