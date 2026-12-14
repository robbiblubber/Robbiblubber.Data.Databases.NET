namespace Robbiblubber.Data.Databases;

using System.Data.Common;
using System.Globalization;
using System.Text;



/// <summary>This class provides the base implementation of a bulk insert.</summary>
/// <remarks><para>The base implementation works with any driver: it collects the rows in batches and inserts each batch with one
///          <c>INSERT</c> statement with several rows (<c>VALUES (...), (...)</c>) and parameters. The command for full batches is
///          created once and prepared. A batch has at most <see cref="_MaxParameters"/> parameters.</para>
///          <para>DBMS implementations derive from this class and override <see cref="SqlInterpreter._CreateBulkInsert"/>: they
///          change the batch size, the parameter limit or the statement, or send the rows in a way of their own by overriding
///          <see cref="_ExecuteBatchAsync"/>, for example with <c>COPY</c> or array binding.</para>
///          <para>The commands are executed on the connection and in the transaction of the provider of the interpreter. Drivers
///          that execute synchronously block the calling thread; callers that must not block run the bulk insert on the thread
///          pool.</para></remarks>
public class SqlBulkInsert: ISqlBulkInsert
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rows that have not been sent yet.</summary>
	private readonly List<object?[]> _Buffer = [];

	/// <summary>Prepared command for full batches, NULL if it has not been created yet.</summary>
	private DbCommand? _BatchCommand = null;

	/// <summary>Batch size, 0 if it has not been determined yet.</summary>
	private int _BatchSizeValue = 0;

	/// <summary>Number of rows sent in the current transaction that have not been recorded in the transaction log.</summary>
	private long _Unrecorded = 0;

	/// <summary>Time the first unrecorded row has been sent.</summary>
	private DateTimeOffset _UnrecordedTime = DateTimeOffset.Now;

	/// <summary>Number of rows sent since the last commit.</summary>
	private long _SinceCommit = 0;

	/// <summary>Determines if the bulk insert has been completed.</summary>
	private bool _Completed = false;

	/// <summary>Determines if a batch has failed or has been cancelled.</summary>
	private bool _Failed = false;

	/// <summary>Determines if the bulk insert has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>The interpreter creates bulk inserts in <see cref="SqlInterpreter._CreateBulkInsert"/>, after it has become busy
	///          and the transaction has been begun.</remarks>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="options">Options.</param>
	/// <param name="ownsTransaction">Determines if the bulk insert has begun the transaction itself.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	protected internal SqlBulkInsert(SqlInterpreter interpreter, string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(columns);
		ArgumentNullException.ThrowIfNull(options);

		_Interpreter = interpreter;
		Table = table;
		Columns = columns;
		_Options = options;
		OwnsTransaction = ownsTransaction;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the interpreter.</summary>
	protected SqlInterpreter _Interpreter
	{
		get;
	}


	/// <summary>Gets the options.</summary>
	protected SqlBulkOptions _Options
	{
		get;
	}


	/// <summary>Gets the number of rows of a batch if the options do not set one.</summary>
	/// <remarks>The default implementation returns 100.</remarks>
	protected virtual int _DefaultBatchSize
	{
		get { return 100; }
	}


	/// <summary>Gets the maximum number of parameters of a statement.</summary>
	/// <remarks>The default implementation returns 999, a limit most drivers accept.</remarks>
	protected virtual int _MaxParameters
	{
		get { return 999; }
	}


	/// <summary>Gets the number of rows of a batch: the batch size of the options or <see cref="_DefaultBatchSize"/>, limited by
	///          <see cref="_MaxParameters"/> and by <see cref="SqlBulkOptions.CommitInterval"/>.</summary>
	protected int _BatchSize
	{
		get
		{
			if(_BatchSizeValue == 0)
			{
				int rval = ((_Options.BatchSize > 0) ? _Options.BatchSize : _DefaultBatchSize);
				rval = Math.Min(rval, Math.Max(1, _MaxParameters / Math.Max(1, Columns.Count)));
				if(OwnsTransaction && (_Options.CommitInterval > 0)) { rval = Math.Min(rval, _Options.CommitInterval); }
				_BatchSizeValue = Math.Max(1, rval);
			}
			return _BatchSizeValue;
		}
	}


	/// <summary>Gets the provider of the interpreter.</summary>
	protected IDbProvider _Provider
	{
		get { return _Interpreter.Provider; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Throws an exception if rows cannot be written.</summary>
	/// <exception cref="ObjectDisposedException">Thrown when the bulk insert has been disposed.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the bulk insert has been completed or has failed.</exception>
	private void _CheckOpen()
	{
		ObjectDisposedException.ThrowIf(_Disposed, this);
		if(_Completed) { throw new InvalidOperationException("The bulk insert has been completed."); }
		if(_Failed) { throw new InvalidOperationException("The bulk insert has failed."); }
	}


	/// <summary>Sends the buffered rows.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been sent; a transaction of its own is committed if the commit
	///          interval has been reached.</returns>
	/// <exception cref="SqlBulkInsertException">Thrown when the batch fails.</exception>
	private async Task _FlushAsync(CancellationToken cancellationToken)
	{
		if(_Buffer.Count == 0) return;

		try
		{
			cancellationToken.ThrowIfCancellationRequested();
			await _ExecuteBatchAsync(_Buffer, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex)
		{
			_Failed = true;
			if((ex is OperationCanceledException) || (ex is SqlBulkInsertException)) { throw; }
			if(cancellationToken.IsCancellationRequested) { throw new OperationCanceledException(ex.Message, ex, cancellationToken); }
			throw new SqlBulkInsertException(RowCount, _Buffer.Count, ex);
		}

		if(_Unrecorded == 0) { _UnrecordedTime = DateTimeOffset.Now; }
		RowCount += _Buffer.Count;
		_Unrecorded += _Buffer.Count;
		_SinceCommit += _Buffer.Count;
		_Buffer.Clear();

		if(OwnsTransaction && (_Options.CommitInterval > 0) && (_SinceCommit >= _Options.CommitInterval))
		{
			try
			{
				_Record();
				await _Provider.CommitAsync(cancellationToken).ConfigureAwait(false);
				CommittedCount = RowCount;
				_SinceCommit = 0;
				await _Provider.BeginTransactionAsync(null, cancellationToken).ConfigureAwait(false);
			}
			catch(Exception)
			{
				_Failed = true;
				throw;
			}
		}
	}


	/// <summary>Records the rows that have not been recorded yet in the transaction log, if a transaction is open.</summary>
	private void _Record()
	{
		if((_Unrecorded == 0) || (_Provider.Transaction is null)) return;

		string text = _GetRecordText();
		_Interpreter._RecordBulkInsert(new SqlStatement(text, 0, text.Length, SqlStatementKind.DML, "INSERT"), _UnrecordedTime, _Unrecorded);
		_Unrecorded = 0;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text that the transaction log records for the rows of the bulk insert.</summary>
	/// <remarks>The default implementation returns <c>INSERT INTO</c> with the table and the columns and <c>VALUES (...)</c>.</remarks>
	/// <returns>Returns the text.</returns>
	protected virtual string _GetRecordText()
	{
		return ("INSERT INTO " + Table + " (" + string.Join(", ", Columns.Select(m => _Interpreter.Language.QuoteIdentifier(m.Name))) + ") VALUES (...)");
	}


	/// <summary>Gets the name of a parameter as it is used in the statement and in <see cref="DbParameter.ParameterName"/>.</summary>
	/// <remarks>The default implementation returns the first prefix of <see cref="ISqlLanguage.DefaultBindPrefixes"/> (<c>@</c> if
	///          there is none), followed by <c>p</c> and the index.</remarks>
	/// <param name="index">Index of the parameter in the statement.</param>
	/// <returns>Returns the name.</returns>
	protected virtual string _GetParameterName(int index)
	{
		string prefixes = _Interpreter.Language.DefaultBindPrefixes;
		return (string.IsNullOrEmpty(prefixes) ? "@" : prefixes[..1]) + "p" + index.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Creates the text of the statement for a number of rows.</summary>
	/// <remarks>The default implementation creates <c>INSERT INTO table (columns) VALUES (...), (...)</c> with the parameters of
	///          <see cref="_GetParameterName"/>, numbered row by row.</remarks>
	/// <param name="rows">Number of rows.</param>
	/// <returns>Returns the text.</returns>
	protected virtual string _CreateInsertText(int rows)
	{
		StringBuilder rval = new();

		rval.Append("INSERT INTO ").Append(Table).Append(" (")
			.Append(string.Join(", ", Columns.Select(m => _Interpreter.Language.QuoteIdentifier(m.Name)))).Append(") VALUES ");
		for(int i = 0; i < rows; i++)
		{
			if(i > 0) { rval.Append(", "); }
			rval.Append('(');
			for(int j = 0; j < Columns.Count; j++)
			{
				if(j > 0) { rval.Append(", "); }
				rval.Append(_GetParameterName((i * Columns.Count) + j));
			}
			rval.Append(')');
		}
		return rval.ToString();
	}


	/// <summary>Creates the command for a number of rows, with its parameters.</summary>
	/// <param name="rows">Number of rows.</param>
	/// <returns>Returns the command.</returns>
	protected virtual DbCommand _CreateCommand(int rows)
	{
		DbCommand rval = _Provider.Connection.CreateCommand();

		rval.CommandText = _CreateInsertText(rows);
		rval.Transaction = _Provider.Transaction;
		for(int i = 0; i < (rows * Columns.Count); i++)
		{
			DbParameter p = rval.CreateParameter();
			p.ParameterName = _GetParameterName(i);
			p.Value = DBNull.Value;
			rval.Parameters.Add(p);
		}
		return rval;
	}


	/// <summary>Sends a batch of rows to the database.</summary>
	/// <remarks>The default implementation binds the values to the parameters of <see cref="_CreateCommand"/> and executes it.
	///          The command for full batches is created and prepared once; other batches get a command of their own. Cancelling
	///          the token cancels the command with the interpreter.</remarks>
	/// <param name="rows">Rows; at most <see cref="_BatchSize"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been inserted.</returns>
	protected virtual async Task _ExecuteBatchAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		bool full = (rows.Count == _BatchSize);
		DbCommand cmd;

		if(full && (_BatchCommand is not null)) { cmd = _BatchCommand; }
		else
		{
			cmd = _CreateCommand(rows.Count);
			if(full)
			{
				try
				{
					cmd.Prepare();
				}
				catch(Exception ex) when (ex is NotSupportedException or InvalidOperationException) {}
				_BatchCommand = cmd;
			}
		}

		try
		{
			cmd.Transaction = _Provider.Transaction;
			int n = 0;
			foreach(object?[] i in rows)
			{
				foreach(object? j in i) { cmd.Parameters[n++].Value = (j ?? DBNull.Value); }
			}

			using CancellationTokenRegistration reg = cancellationToken.Register(() =>
			{
				try { _Interpreter._Cancel(cmd); } catch(Exception) {}
			});
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			if(!ReferenceEquals(cmd, _BatchCommand)) { await cmd.DisposeAsync().ConfigureAwait(false); }
		}
	}


	/// <summary>Releases the resources of the implementation.</summary>
	/// <remarks>Called once when the bulk insert is disposed, after the transaction has been ended or recorded and before the
	///          interpreter is released. The default implementation disposes the prepared command.</remarks>
	/// <returns>Returns a task that completes when the resources have been released.</returns>
	protected virtual async ValueTask _DisposeCoreAsync()
	{
		if(_BatchCommand is not null)
		{
			await _BatchCommand.DisposeAsync().ConfigureAwait(false);
			_BatchCommand = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlBulkInsert                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Table
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<SqlColumn> Columns
	{
		get;
	}


	/// <inheritdoc/>
	public bool OwnsTransaction
	{
		get;
	}


	/// <inheritdoc/>
	public long RowCount
	{
		get; private set;
	}


	/// <inheritdoc/>
	public long CommittedCount
	{
		get; private set;
	}


	/// <inheritdoc/>
	public async ValueTask WriteAsync(IReadOnlyList<object?> values, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(values);
		_CheckOpen();
		if(values.Count != Columns.Count) { throw new ArgumentException($"The row has {values.Count} values, the bulk insert {Columns.Count} columns.", nameof(values)); }

		object?[] row = new object?[values.Count];
		for(int i = 0; i < row.Length; i++) { row[i] = values[i]; }
		_Buffer.Add(row);

		if(_Buffer.Count >= _BatchSize) { await _FlushAsync(cancellationToken).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	public async Task<long> FlushAsync(CancellationToken cancellationToken = default)
	{
		_CheckOpen();

		await _FlushAsync(cancellationToken).ConfigureAwait(false);
		return RowCount;
	}


	/// <inheritdoc/>
	public async Task<long> CompleteAsync(CancellationToken cancellationToken = default)
	{
		_CheckOpen();

		await _FlushAsync(cancellationToken).ConfigureAwait(false);
		_Record();
		if(OwnsTransaction && (_Provider.Transaction is not null))
		{
			try
			{
				await _Provider.CommitAsync(cancellationToken).ConfigureAwait(false);
			}
			catch(Exception)
			{
				_Failed = true;
				throw;
			}
			CommittedCount = RowCount;
		}
		_Completed = true;

		return RowCount;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>A bulk insert that has not been completed rolls back a transaction of its own; in a transaction of the caller,
	///          the rows sent so far stay in the transaction and are recorded in the transaction log.</remarks>
	public async ValueTask DisposeAsync()
	{
		if(_Disposed) return;
		_Disposed = true;

		try
		{
			if(!_Completed)
			{
				_Buffer.Clear();
				_Record();
				if(OwnsTransaction && (_Provider.Transaction is not null))
				{
					try
					{
						await _Provider.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
					}
					catch(Exception) {}
				}
			}
			await _DisposeCoreAsync().ConfigureAwait(false);
		}
		finally { _Interpreter._Release(); }

		GC.SuppressFinalize(this);
	}
}
