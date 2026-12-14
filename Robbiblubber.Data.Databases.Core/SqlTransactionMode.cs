namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the transaction modes of an interpreter.</summary>
public enum SqlTransactionMode: int
{
	/// <summary>Every statement is committed on its own.</summary>
	AUTO_COMMIT = 0,

	/// <summary>Statements always run in a transaction; it ends with <c>COMMIT</c> or <c>ROLLBACK</c>, and a new one begins
	///          before the next statement.</summary>
	MANUAL = 1
}
