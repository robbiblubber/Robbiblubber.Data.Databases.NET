namespace Robbiblubber.Data.Databases;



/// <summary>This class provides data for the <see cref="ISqlInterpreter.Executed"/> event.</summary>
public class SqlExecutedEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="time">Start time.</param>
	/// <param name="elapsed">Execution time.</param>
	/// <param name="rowCount">Number of rows read or affected, NULL if unknown.</param>
	/// <param name="error">Error, NULL if the statement has succeeded.</param>
	public SqlExecutedEventArgs(SqlStatement statement, DateTimeOffset time, TimeSpan elapsed, long? rowCount, Exception? error): base()
	{
		Statement = statement;
		Time = time;
		Elapsed = elapsed;
		RowCount = rowCount;
		Error = error;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement.</summary>
	public SqlStatement Statement
	{
		get;
	}


	/// <summary>Gets the start time.</summary>
	public DateTimeOffset Time
	{
		get;
	}


	/// <summary>Gets the execution time.</summary>
	public TimeSpan Elapsed
	{
		get;
	}


	/// <summary>Gets the number of rows read or affected, NULL if unknown.</summary>
	public long? RowCount
	{
		get;
	}


	/// <summary>Gets the error, NULL if the statement has succeeded.</summary>
	public Exception? Error
	{
		get;
	}


	/// <summary>Gets if the statement has succeeded.</summary>
	public bool Succeeded
	{
		get { return (Error is null); }
	}


	/// <summary>Gets if the statement has changed the catalog: a successful DDL statement, or a write that has created a database or
	///          a collection implicitly (see <see cref="SqlInterpreter._ChangesCatalog"/>).</summary>
	/// <remarks>Clients refresh their catalog views after such statements.</remarks>
	public bool ChangesCatalog
	{
		get; init;
	}
}
