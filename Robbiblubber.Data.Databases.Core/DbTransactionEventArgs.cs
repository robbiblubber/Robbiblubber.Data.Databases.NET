namespace Robbiblubber.Data.Databases;

using System.Data.Common;



/// <summary>This class provides data for the <see cref="IDbProvider.TransactionChanged"/> event.</summary>
public class DbTransactionEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="change">Change.</param>
	/// <param name="transaction">Transaction.</param>
	public DbTransactionEventArgs(DbTransactionChange change, DbTransaction transaction): base()
	{
		Change = change;
		Transaction = transaction;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the change.</summary>
	public DbTransactionChange Change
	{
		get;
	}


	/// <summary>Gets the transaction.</summary>
	/// <remarks>After <see cref="DbTransactionChange.COMMITTED"/> and <see cref="DbTransactionChange.ROLLED_BACK"/> the transaction
	///          has ended and can no longer be used.</remarks>
	public DbTransaction Transaction
	{
		get;
	}
}
