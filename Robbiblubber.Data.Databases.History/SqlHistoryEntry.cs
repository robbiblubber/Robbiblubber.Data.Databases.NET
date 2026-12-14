namespace Robbiblubber.Data.Databases.History;



/// <summary>This class represents an entry of the statement history.</summary>
public sealed class SqlHistoryEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="time">Execution time.</param>
	/// <param name="elapsed">Duration.</param>
	/// <param name="rowCount">Number of rows read or affected, NULL if unknown.</param>
	/// <param name="error">Error message, NULL if the statement has succeeded.</param>
	public SqlHistoryEntry(string text, DateTimeOffset time, TimeSpan elapsed, long? rowCount, string? error): this(0, text, time, elapsed, rowCount, error)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="e">Event arguments of <see cref="ISqlInterpreter.Executed"/>.</param>
	public SqlHistoryEntry(SqlExecutedEventArgs e): this(e.Statement.Text, e.Time, e.Elapsed, e.RowCount, e.Error?.Message)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="id">Identifier in the store.</param>
	/// <param name="text">Statement text.</param>
	/// <param name="time">Execution time.</param>
	/// <param name="elapsed">Duration.</param>
	/// <param name="rowCount">Number of rows read or affected, NULL if unknown.</param>
	/// <param name="error">Error message, NULL if the statement has succeeded.</param>
	internal SqlHistoryEntry(long id, string text, DateTimeOffset time, TimeSpan elapsed, long? rowCount, string? error)
	{
		Id = id;
		Text = text;
		Time = time;
		Elapsed = elapsed;
		RowCount = rowCount;
		Error = error;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the identifier of the entry in the store, 0 for an entry that has not been read from a store.</summary>
	public long Id
	{
		get;
	}


	/// <summary>Gets the statement text.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the execution time.</summary>
	public DateTimeOffset Time
	{
		get;
	}


	/// <summary>Gets the duration.</summary>
	public TimeSpan Elapsed
	{
		get;
	}


	/// <summary>Gets the number of rows read or affected, NULL if unknown.</summary>
	public long? RowCount
	{
		get;
	}


	/// <summary>Gets the error message, NULL if the statement has succeeded.</summary>
	public string? Error
	{
		get;
	}


	/// <summary>Gets if the statement has succeeded.</summary>
	public bool Succeeded
	{
		get { return (Error is null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Text;
	}
}
