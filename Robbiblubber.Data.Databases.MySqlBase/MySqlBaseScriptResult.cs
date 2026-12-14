namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class describes the result of a script (<see cref="MySqlBaseImporter.ExecuteScriptAsync"/>).</summary>
public sealed class MySqlBaseScriptResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of statements of the script, with the <c>DELIMITER</c> lines.</summary>
	public int Statements
	{
		get; internal set;
	}


	/// <summary>Gets the number of statements that have been executed without error.</summary>
	public int Executed
	{
		get; internal set;
	}


	/// <summary>Gets the number of statements that have been skipped: <c>DELIMITER</c> lines and client commands.</summary>
	public int Skipped
	{
		get; internal set;
	}


	/// <summary>Gets the statements that have failed.</summary>
	public List<MySqlBaseScriptError> Errors
	{
		get;
	} = [];


	/// <summary>Gets if the script has stopped at an error before its end.</summary>
	public bool Stopped
	{
		get; internal set;
	}
}
