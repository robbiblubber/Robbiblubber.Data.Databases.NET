namespace Robbiblubber.Data.Databases;



/// <summary>This exception is thrown when a batch of a bulk insert fails.</summary>
/// <remarks>The rows are counted from 0 in the order they have been written. <see cref="Exception.InnerException"/> is the
///          exception of the driver.</remarks>
public sealed class SqlBulkInsertException: Exception
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="firstRow">Index of the first row of the batch.</param>
	/// <param name="count">Number of rows of the batch.</param>
	/// <param name="innerException">Exception of the driver.</param>
	public SqlBulkInsertException(long firstRow, int count, Exception innerException): base(innerException.Message, innerException)
	{
		FirstRow = firstRow;
		Count = count;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the index of the first row of the batch that failed.</summary>
	public long FirstRow
	{
		get;
	}


	/// <summary>Gets the number of rows of the batch that failed; 1 if the failing row is known exactly.</summary>
	public int Count
	{
		get;
	}
}
