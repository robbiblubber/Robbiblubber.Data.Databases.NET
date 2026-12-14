namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class defines how <see cref="SqliteImporter.ExecuteScriptAsync"/> executes a script.</summary>
public sealed class SqliteScriptOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the script runs in one transaction; FALSE commits each statement, as the script does it.</summary>
	/// <remarks>In one transaction, BEGIN, COMMIT and other transaction statements of the script are skipped. PRAGMA statements at
	///          the start and at the end of the script run before and after the transaction, because some of them, for example
	///          <c>foreign_keys</c>, do nothing in a transaction.</remarks>
	public bool Transaction
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the script stops at the first error; FALSE executes the other statements.</summary>
	/// <remarks>In one transaction, a stop rolls back the whole script.</remarks>
	public bool StopOnError
	{
		get; set;
	} = true;
}
