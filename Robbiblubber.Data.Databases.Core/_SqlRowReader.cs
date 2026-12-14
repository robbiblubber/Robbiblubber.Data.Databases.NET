namespace Robbiblubber.Data.Databases;

using System.Data.Common;



/// <summary>This class implements a reader for the rows of a query of an interpreter.</summary>
internal sealed class _SqlRowReader: ISqlRowReader
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Interpreter.</summary>
	private readonly SqlInterpreter _Interpreter;

	/// <summary>Command.</summary>
	private readonly DbCommand _Command;

	/// <summary>Reader of the driver.</summary>
	private readonly DbDataReader _Reader;

	/// <summary>Determines if the reader has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interpreter">Interpreter; it is released when the reader is disposed.</param>
	/// <param name="command">Command; it is disposed with the reader.</param>
	/// <param name="reader">Reader of the driver; it is disposed with the reader.</param>
	/// <param name="columns">Columns.</param>
	internal _SqlRowReader(SqlInterpreter interpreter, DbCommand command, DbDataReader reader, IReadOnlyList<SqlColumn> columns)
	{
		_Interpreter = interpreter;
		_Command = command;
		_Reader = reader;
		Columns = columns;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlRowReader                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public IReadOnlyList<SqlColumn> Columns
	{
		get;
	}


	/// <inheritdoc/>
	public long RowCount
	{
		get; private set;
	}


	/// <inheritdoc/>
	/// <remarks>Cancelling the token cancels the command with the interpreter; the error of the driver is thrown as
	///          <see cref="OperationCanceledException"/>.</remarks>
	public async ValueTask<object?[]?> ReadAsync(CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(_Disposed, this);
		if(Columns.Count == 0) { return null; }
		cancellationToken.ThrowIfCancellationRequested();

		using(CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _Interpreter._Cancel(_Command); } catch(Exception) {}
		}))
		{
			try
			{
				if(!await _Reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { return null; }
			}
			catch(Exception ex) when ((ex is not OperationCanceledException) && cancellationToken.IsCancellationRequested)
			{
				throw new OperationCanceledException(ex.Message, ex, cancellationToken);
			}
		}

		object?[] rval = new object?[_Reader.FieldCount];
		_Reader.GetValues(rval!);
		for(int i = 0; i < rval.Length; i++)
		{
			if(rval[i] is DBNull) { rval[i] = null; }
		}
		RowCount++;

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if(_Disposed) return;
		_Disposed = true;

		try
		{
			await _Reader.DisposeAsync().ConfigureAwait(false);
			await _Command.DisposeAsync().ConfigureAwait(false);
		}
		finally { _Interpreter._Release(); }
	}
}
