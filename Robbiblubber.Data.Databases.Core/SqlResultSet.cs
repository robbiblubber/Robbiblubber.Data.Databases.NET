namespace Robbiblubber.Data.Databases;

using System.Runtime.CompilerServices;



/// <summary>This class represents a result set whose rows are read while they are enumerated.</summary>
/// <remarks><para>The rows can be enumerated once. A row is an array of values in column order; database NULL values are
///          NULL.</para>
///          <para>The interpreter produces the next result only after the rows have been enumerated or skipped. Rows that have
///          not been enumerated when the consumer moves on are discarded.</para></remarks>
public sealed class SqlResultSet: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rows.</summary>
	private readonly IAsyncEnumerable<object?[]> _Rows;

	/// <summary>Maximum number of rows, NULL for all rows.</summary>
	private readonly int? _MaxRows;

	/// <summary>Determines if the rows have been enumerated, 1 if they have.</summary>
	private int _Enumerated = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="rows">Rows.</param>
	/// <param name="maxRows">Maximum number of rows, NULL for all rows. If the source has more rows, <see cref="HasMoreRows"/> is
	///                       set.</param>
	public SqlResultSet(SqlStatement statement, IReadOnlyList<SqlColumn> columns, IAsyncEnumerable<object?[]> rows, int? maxRows = null): base(statement)
	{
		ArgumentNullException.ThrowIfNull(columns);
		ArgumentNullException.ThrowIfNull(rows);
		if(maxRows < 0) { throw new ArgumentOutOfRangeException(nameof(maxRows)); }

		Columns = columns;
		_Rows = rows;
		_MaxRows = maxRows;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enumerates the rows up to the maximum number of rows.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	private async IAsyncEnumerable<object?[]> _EnumerateAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		if(Interlocked.Exchange(ref _Enumerated, 1) != 0) { throw new InvalidOperationException("The rows have already been enumerated."); }

		await foreach(object?[] i in _Rows.WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if(RowCount == _MaxRows)
			{
				HasMoreRows = true;
				yield break;
			}

			RowCount++;
			yield return i;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns.</summary>
	public IReadOnlyList<SqlColumn> Columns
	{
		get;
	}


	/// <summary>Gets the rows.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the rows are enumerated a second time.</exception>
	public IAsyncEnumerable<object?[]> Rows
	{
		get { return _EnumerateAsync(); }
	}


	/// <summary>Gets the number of rows enumerated so far.</summary>
	public long RowCount
	{
		get; private set;
	}


	/// <summary>Gets if rows have been discarded because of <see cref="SqlExecutionOptions.MaxRows"/>.</summary>
	/// <remarks>The value is known after the rows have been enumerated.</remarks>
	public bool HasMoreRows
	{
		get; private set;
	}
}
