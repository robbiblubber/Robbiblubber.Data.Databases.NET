namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface read the rows of a query one by one.</summary>
/// <remarks><para>A reader is opened with <see cref="ISqlInterpreter.OpenReaderAsync"/>. While it is open, the interpreter is busy
///          and executes no scripts; disposing the reader closes the query.</para>
///          <para>The values are the same as in the results of a script: <see cref="DBNull"/> is returned as NULL.</para></remarks>
public interface ISqlRowReader: IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns of the query.</summary>
	public IReadOnlyList<SqlColumn> Columns { get; }


	/// <summary>Gets the number of rows that have been read.</summary>
	public long RowCount { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the next row.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the values of the row, one per column; NULL if there are no more rows. Every call returns a new array.</returns>
	public ValueTask<object?[]?> ReadAsync(CancellationToken cancellationToken = default);
}
