namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data.Common;
using System.Text;

using Npgsql;



/// <summary>This class implements the bulk insert for PostgreSQL with <c>COPY … FROM STDIN</c>.</summary>
/// <remarks><para>Each batch is sent as one <c>COPY</c> in text format: the values are written as their input text
///          (<see cref="_PostgreSqlValues"/>), and the server converts them to the types of the columns, as it does with literals. So
///          types without a .NET type, for example <c>numeric</c> with many digits, intervals, arrays, ranges or enums, can be
///          inserted from text.</para>
///          <para>The default batch size is 1,000 rows; there is no parameter limit. An error ends the whole batch. In a transaction
///          of the caller, each batch is protected by a savepoint, so a failed batch does not abort the transaction: the rows of
///          the batches before stay inserted.</para>
///          <para>Without an Npgsql connection, for example with an ODBC driver, each batch is sent as one <c>INSERT</c> of the same
///          values as literals.</para></remarks>
public class PostgreSqlBulkInsert: SqlBulkInsert
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the savepoint before a batch.</summary>
	private const string _BATCH_SAVEPOINT = "databases_bulk";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="options">Options.</param>
	/// <param name="ownsTransaction">Determines if the bulk insert has begun the transaction itself.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	protected internal PostgreSqlBulkInsert(PostgreSqlInterpreter interpreter, string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction):
		base(interpreter, table, columns, options, ownsTransaction)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement without results in the transaction of the provider.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private async Task _ExecuteAsync(string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _Provider.Connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = _Provider.Transaction;
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the <c>COPY</c> statement for the rows.</summary>
	/// <returns>Returns the statement.</returns>
	private string _GetCopyCommand()
	{
		return ("COPY " + Table + " (" + string.Join(", ", Columns.Select(m => _Interpreter.Language.QuoteIdentifier(m.Name))) + ") FROM STDIN");
	}


	/// <summary>Gets the lines of the rows in the text format of <c>COPY</c>.</summary>
	/// <param name="rows">Rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lines, each ending with a line feed.</returns>
	/// <remarks>Times without time zone for columns of <c>timestamp with time zone</c> are UTC times, as the values of these columns
	///          are read; local times are converted to UTC. ODBC drivers name the type <c>timestamptz</c>.</remarks>
	private IEnumerable<StringBuilder> _GetCopyLines(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		bool[] utc = Columns.Select(m => m.DataTypeName.StartsWith("timestamp with time zone", StringComparison.OrdinalIgnoreCase) ||
										 m.DataTypeName.Equals("timestamptz", StringComparison.OrdinalIgnoreCase)).ToArray();
		StringBuilder line = new();

		foreach(object?[] i in rows)
		{
			cancellationToken.ThrowIfCancellationRequested();

			line.Clear();
			for(int j = 0; j < i.Length; j++)
			{
				if(j > 0) { line.Append('\t'); }
				object? v = i[j];
				if(utc[j] && (v is DateTime dt)) { v = ((dt.Kind == DateTimeKind.Local) ? dt.ToUniversalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc)); }
				_PostgreSqlValues._AppendCopy(line, v);
			}
			line.Append('\n');
			yield return line;
		}
	}


	/// <summary>Sends rows with <c>COPY</c>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="rows">Rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been inserted.</returns>
	/// <remarks>If writing fails or is cancelled, the <c>COPY</c> is cancelled, so no row of the batch is inserted.</remarks>
	private async Task _CopyAsync(NpgsqlConnection connection, IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		NpgsqlCopyTextWriter writer = (NpgsqlCopyTextWriter) await connection.BeginTextImportAsync(_GetCopyCommand(), cancellationToken).ConfigureAwait(false);
		bool done = false;
		try
		{
			foreach(StringBuilder i in _GetCopyLines(rows, cancellationToken)) { await writer.WriteAsync(i, cancellationToken).ConfigureAwait(false); }

			cancellationToken.ThrowIfCancellationRequested();
			done = true;
			await writer.DisposeAsync().ConfigureAwait(false);
		}
		finally
		{
			if(!done)
			{
				try { await writer.CancelAsync().ConfigureAwait(false); } catch(Exception) {}
				try { await writer.DisposeAsync().ConfigureAwait(false); } catch(Exception) {}
			}
		}
	}


	/// <summary>Sends rows with one <c>INSERT</c> statement of literals.</summary>
	/// <param name="rows">Rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been inserted.</returns>
	/// <remarks>Used without an Npgsql connection. The values are written as for <c>COPY</c> and inserted as literals, so they are
	///          converted by the database as with <c>COPY</c>; drivers that bind parameters as literals with casts fail for
	///          large batches, and arrays have no parameter type there.</remarks>
	private async Task _InsertAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		StringBuilder data = new();
		foreach(StringBuilder i in _GetCopyLines(rows, cancellationToken)) { data.Append(i); }

		foreach(string i in _PostgreSqlCopy._ToInserts(_GetCopyCommand(), data.ToString(), int.MaxValue).Statements)
		{
			await using DbCommand cmd = _Provider.Connection.CreateCommand();
			cmd.CommandText = i;
			cmd.Transaction = _Provider.Transaction;

			using CancellationTokenRegistration reg = cancellationToken.Register(() =>
			{
				try { cmd.Cancel(); } catch(Exception) {}
			});
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlBulkInsert                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns 1,000.</remarks>
	protected override int _DefaultBatchSize
	{
		get { return 1000; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="int.MaxValue"/>: <c>COPY</c> and the <c>INSERT</c> of literals have no parameters.</remarks>
	protected override int _MaxParameters
	{
		get { return int.MaxValue; }
	}


	/// <inheritdoc/>
	/// <remarks>Sends the rows with <c>COPY … FROM STDIN</c> in text format; in a transaction of the caller, in a savepoint that is
	///          rolled back if the batch fails. Without an Npgsql connection, the rows are inserted with one <c>INSERT</c> of
	///          literals per batch.</remarks>
	protected override async Task _ExecuteBatchAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		bool savepoint = ((!OwnsTransaction) && (_Provider.Transaction is not null));
		if(savepoint) { await _ExecuteAsync("SAVEPOINT " + _BATCH_SAVEPOINT, cancellationToken).ConfigureAwait(false); }
		try
		{
			if(_Provider.Connection is NpgsqlConnection connection) { await _CopyAsync(connection, rows, cancellationToken).ConfigureAwait(false); }
			else { await _InsertAsync(rows, cancellationToken).ConfigureAwait(false); }
		}
		catch(Exception)
		{
			if(savepoint)
			{
				try
				{
					await _ExecuteAsync("ROLLBACK TO SAVEPOINT " + _BATCH_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
					await _ExecuteAsync("RELEASE SAVEPOINT " + _BATCH_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
				}
				catch(Exception) {}
			}
			throw;
		}
		if(savepoint) { await _ExecuteAsync("RELEASE SAVEPOINT " + _BATCH_SAVEPOINT, cancellationToken).ConfigureAwait(false); }
	}
}
