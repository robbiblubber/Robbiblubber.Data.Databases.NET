namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the changes of a transaction.</summary>
public enum DbTransactionChange: int
{
	/// <summary>The transaction has been begun.</summary>
	BEGUN = 0,

	/// <summary>The transaction has been committed.</summary>
	COMMITTED = 1,

	/// <summary>The transaction has been rolled back.</summary>
	ROLLED_BACK = 2
}
