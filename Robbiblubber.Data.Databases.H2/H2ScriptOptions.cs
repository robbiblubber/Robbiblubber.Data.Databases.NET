namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class defines how <see cref="H2Importer.ExecuteScriptAsync"/> executes a script.</summary>
public sealed class H2ScriptOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the script stops at the first error; FALSE executes the other statements.</summary>
	/// <remarks>H2 commits each DDL statement, so the statements before an error stay executed.</remarks>
	public bool StopOnError
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the schema of the names without schema, NULL for the schema of the connection.</summary>
	/// <remarks>The schema of the connection is restored at the end, also when the script changes it with <c>SET SCHEMA</c>.</remarks>
	public string? Schema
	{
		get; set;
	}
}
