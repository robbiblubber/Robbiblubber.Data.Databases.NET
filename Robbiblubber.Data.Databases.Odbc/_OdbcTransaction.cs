namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Data.Common;
using System.Data.Odbc;



/// <summary>This class wraps an ODBC transaction, so that it belongs to the wrapping connection and ends asynchronously.</summary>
internal sealed class _OdbcTransaction: DbTransaction
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection.</summary>
	private readonly _OdbcConnection _Connection;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Wrapped transaction.</param>
	public _OdbcTransaction(_OdbcConnection connection, OdbcTransaction transaction)
	{
		_Connection = connection;
		_Inner = transaction;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Ends the transaction as the open transaction of the connection.</summary>
	private void _End()
	{
		if(ReferenceEquals(_Connection._Current, this)) { _Connection._Current = null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the wrapped transaction.</summary>
	internal OdbcTransaction _Inner
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbTransaction                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override DbConnection DbConnection
	{
		get { return _Connection; }
	}


	/// <inheritdoc/>
	public override IsolationLevel IsolationLevel
	{
		get { return _Inner.IsolationLevel; }
	}


	/// <inheritdoc/>
	public override void Commit()
	{
		_End();
		_Inner.Commit();
	}


	/// <inheritdoc/>
	public override Task CommitAsync(CancellationToken cancellationToken = default)
	{
		return Task.Run(Commit, cancellationToken);
	}


	/// <inheritdoc/>
	public override void Rollback()
	{
		_End();
		_Inner.Rollback();
	}


	/// <inheritdoc/>
	public override Task RollbackAsync(CancellationToken cancellationToken = default)
	{
		return Task.Run(Rollback, cancellationToken);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_End();
			_Inner.Dispose();
		}
		base.Dispose(disposing);
	}
}
