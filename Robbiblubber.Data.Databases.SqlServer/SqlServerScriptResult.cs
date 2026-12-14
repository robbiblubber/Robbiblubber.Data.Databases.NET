namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes the result of a script (<see cref="SqlServerImporter.ExecuteScriptAsync"/>).</summary>
public sealed class SqlServerScriptResult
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


	/// <summary>Gets the number of statements that have been skipped: client commands, sqlcmd commands, and transaction statements
	///          in one transaction.</summary>
	public int Skipped
	{
		get; internal set;
	}


	/// <summary>Gets the statements that have failed.</summary>
	public List<SqlServerScriptError> Errors
	{
		get;
	} = [];


	/// <summary>Gets if the script has stopped at an error before its end.</summary>
	public bool Stopped
	{
		get; internal set;
	}


	/// <summary>Gets if the changes of the script have been rolled back.</summary>
	public bool RolledBack
	{
		get; internal set;
	}


	/// <summary>Gets if a transaction that the script has left open has been committed at its end.</summary>
	public bool CommittedOpenTransaction
	{
		get; internal set;
	}
}
