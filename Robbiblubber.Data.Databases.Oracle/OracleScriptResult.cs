namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes the result of a script (<see cref="OracleImporter.ExecuteScriptAsync"/>).</summary>
public sealed class OracleScriptResult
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


	/// <summary>Gets the number of SQL*Plus commands that have been skipped.</summary>
	public int Skipped
	{
		get; internal set;
	}


	/// <summary>Gets the statements that have failed.</summary>
	public List<OracleScriptError> Errors
	{
		get;
	} = [];


	/// <summary>Gets if the script has stopped at an error before its end.</summary>
	public bool Stopped
	{
		get; internal set;
	}


	/// <summary>Gets if the changes that had not been committed have been rolled back.</summary>
	public bool RolledBack
	{
		get; internal set;
	}
}
