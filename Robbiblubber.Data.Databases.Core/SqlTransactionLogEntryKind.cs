namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the kinds of entries of a <see cref="SqlTransactionLog"/>.</summary>
public enum SqlTransactionLogEntryKind
{
	/// <summary>A statement that may have changed the database, for example <c>INSERT</c> or <c>CREATE TABLE</c>.</summary>
	CHANGE = 0,

	/// <summary>A savepoint (<c>SAVEPOINT name</c>).</summary>
	SAVEPOINT = 1,

	/// <summary>The end of a transaction: committed or rolled back (<see cref="SqlTransactionLogEntry.End"/>).</summary>
	END = 2
}
