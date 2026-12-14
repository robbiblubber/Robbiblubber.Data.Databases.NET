namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class implements the reader of a query for the columns of a table (<see cref="_MongoDbProbe"/>): it has the
///          columns of the reader it wraps and returns no rows.</summary>
internal sealed class _MongoDbEmptyReader: ISqlRowReader
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reader of the sample.</summary>
	private readonly ISqlRowReader _Reader;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="reader">Reader of the sample; it is disposed with this reader.</param>
	internal _MongoDbEmptyReader(ISqlRowReader reader)
	{
		_Reader = reader;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlRowReader                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public IReadOnlyList<SqlColumn> Columns
	{
		get { return _Reader.Columns; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns 0.</remarks>
	public long RowCount
	{
		get { return 0; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns NULL: the reader has no rows.</remarks>
	public ValueTask<object?[]?> ReadAsync(CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return ValueTask.FromResult<object?[]?>(null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
	{
		return _Reader.DisposeAsync();
	}
}
