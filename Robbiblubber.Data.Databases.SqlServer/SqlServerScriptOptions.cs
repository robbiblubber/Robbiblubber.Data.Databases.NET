namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class defines how <see cref="SqlServerImporter.ExecuteScriptAsync"/> executes a script.</summary>
public sealed class SqlServerScriptOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the script runs in one transaction; FALSE commits each statement, as the script does it.</summary>
	/// <remarks>In one transaction, <c>BEGIN TRANSACTION</c>, <c>COMMIT</c> and the other transaction statements of the script are
	///          skipped.</remarks>
	public bool Transaction
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the script stops at the first error; FALSE executes the other statements.</summary>
	/// <remarks>In one transaction, a stop rolls back the whole script; without a stop, each statement runs after a savepoint that
	///          is rolled back when it fails, so the transaction goes on. An error that ends the transaction (for example with
	///          <c>SET XACT_ABORT ON</c>) rolls back the script and stops it in any case.</remarks>
	public bool StopOnError
	{
		get; set;
	} = true;
}
