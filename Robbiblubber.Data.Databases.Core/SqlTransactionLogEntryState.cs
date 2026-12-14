namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the states of changes and savepoints in a <see cref="SqlTransactionLog"/>.</summary>
public enum SqlTransactionLogEntryState
{
	/// <summary>The entry belongs to the open transaction; a change has not been committed yet.</summary>
	OPEN = 0,

	/// <summary>The entry has been undone by <c>ROLLBACK TO</c> a savepoint before it; the transaction is still open.</summary>
	UNDONE = 1,

	/// <summary>The transaction of the entry has been committed.</summary>
	COMMITTED = 2,

	/// <summary>The transaction of the entry has been rolled back.</summary>
	ROLLED_BACK = 3
}
