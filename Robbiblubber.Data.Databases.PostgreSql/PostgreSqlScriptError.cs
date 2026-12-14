namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class describes a statement of a script that has failed (<see cref="PostgreSqlImporter.ExecuteScriptAsync"/>).</summary>
/// <param name="number">Number of the statement, from 1.</param>
/// <param name="line">Line of the statement in the script, from 1.</param>
/// <param name="statement">Statement.</param>
/// <param name="message">Error message.</param>
public sealed class PostgreSqlScriptError(int number, int line, string statement, string message)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of the statement, from 1.</summary>
	public int Number
	{
		get;
	} = number;


	/// <summary>Gets the line of the statement in the script, from 1.</summary>
	public int Line
	{
		get;
	} = line;


	/// <summary>Gets the statement.</summary>
	public string Statement
	{
		get;
	} = statement;


	/// <summary>Gets the error message.</summary>
	public string Message
	{
		get;
	} = message;
}
