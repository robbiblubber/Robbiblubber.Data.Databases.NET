namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class defines how <see cref="MySqlBaseImporter.ExecuteScriptAsync"/> executes a script.</summary>
public sealed class MySqlBaseScriptOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the database that is selected before the script runs, NULL or empty to keep the database of the
	///          connection.</summary>
	/// <remarks>A <c>USE</c> statement of the script selects another database.</remarks>
	public string? Database
	{
		get; set;
	}


	/// <summary>Gets or sets if the script stops at the first error; FALSE executes the other statements.</summary>
	/// <remarks>MySQL and MariaDB commit each DDL statement at once, so statements before the error stay executed; a
	///          transaction that the script has started is rolled back.</remarks>
	public bool StopOnError
	{
		get; set;
	} = true;
}
