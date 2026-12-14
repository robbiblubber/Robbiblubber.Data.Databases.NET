namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes the result of a script (<see cref="H2Importer.ExecuteScriptAsync"/>).</summary>
public sealed class H2ScriptResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of statements of the script.</summary>
	public int Statements
	{
		get; internal set;
	}


	/// <summary>Gets the number of statements that have been executed without error.</summary>
	public int Executed
	{
		get; internal set;
	}


	/// <summary>Gets the number of statements that have been skipped: client commands.</summary>
	public int Skipped
	{
		get; internal set;
	}


	/// <summary>Gets the statements that have failed.</summary>
	public List<H2ScriptError> Errors
	{
		get;
	} = [];


	/// <summary>Gets if the script has stopped at an error before its end.</summary>
	public bool Stopped
	{
		get; internal set;
	}
}
