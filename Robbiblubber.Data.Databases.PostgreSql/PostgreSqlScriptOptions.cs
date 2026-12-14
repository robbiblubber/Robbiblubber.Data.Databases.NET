namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class defines how <see cref="PostgreSqlImporter.ExecuteScriptAsync"/> executes a script.</summary>
public sealed class PostgreSqlScriptOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the script runs in one transaction; FALSE commits each statement, as the script does it.</summary>
	/// <remarks>In one transaction, BEGIN, COMMIT and other transaction statements of the script are skipped.</remarks>
	public bool Transaction
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the script stops at the first error; FALSE executes the other statements.</summary>
	/// <remarks>In one transaction, a stop rolls back the whole script; without a stop, each statement runs in a savepoint that is
	///          rolled back when it fails, so the transaction goes on.</remarks>
	public bool StopOnError
	{
		get; set;
	} = true;
}
