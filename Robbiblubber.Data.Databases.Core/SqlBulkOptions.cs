namespace Robbiblubber.Data.Databases;



/// <summary>This class provides options for a bulk insert (see <see cref="ISqlInterpreter.BeginBulkInsertAsync"/>).</summary>
public sealed class SqlBulkOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Batch size.</summary>
	private int _BatchSize = 0;

	/// <summary>Commit interval.</summary>
	private int _CommitInterval = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the default options.</summary>
	public static SqlBulkOptions Default
	{
		get { return new(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the number of rows sent to the database at once, 0 for the default of the DBMS implementation.</summary>
	/// <remarks>The implementation can send fewer rows, for example if the database limits the number of parameters of a
	///          statement. If a batch fails, <see cref="SqlBulkInsertException"/> names its rows, so smaller batches locate errors
	///          more precisely.</remarks>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the value is negative.</exception>
	public int BatchSize
	{
		get { return _BatchSize; }
		set
		{
			ArgumentOutOfRangeException.ThrowIfNegative(value);
			_BatchSize = value;
		}
	}


	/// <summary>Gets or sets the number of rows after which the transaction is committed, 0 to insert all rows in one
	///          transaction.</summary>
	/// <remarks>The value is only used if the bulk insert has begun the transaction itself (see
	///          <see cref="ISqlBulkInsert.OwnsTransaction"/>); in a transaction of the caller nothing is committed. Rows that have
	///          been committed are kept if the bulk insert fails or is cancelled later.</remarks>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the value is negative.</exception>
	public int CommitInterval
	{
		get { return _CommitInterval; }
		set
		{
			ArgumentOutOfRangeException.ThrowIfNegative(value);
			_CommitInterval = value;
		}
	}
}
