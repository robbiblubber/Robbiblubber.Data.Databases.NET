namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class defines how <see cref="OracleImporter.ExecuteScriptAsync"/> executes a script.</summary>
public sealed class OracleScriptOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the script stops at the first error; FALSE executes the other statements.</summary>
	/// <remarks>Oracle rolls back a failed statement alone, so without a stop the transaction goes on. A stop rolls back the
	///          changes that have not been committed; DDL statements commit, so the statements before the last DDL statement
	///          stay executed.</remarks>
	public bool StopOnError
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the schema in which the script starts (<c>ALTER SESSION SET CURRENT_SCHEMA</c>), NULL for the
	///          current schema.</summary>
	/// <remarks>Names without schema in the script refer to objects of this schema; the objects are created in it, which needs
	///          the privileges for the schema (for example <c>CREATE ANY TABLE</c>).</remarks>
	public string? Schema
	{
		get; set;
	}
}
