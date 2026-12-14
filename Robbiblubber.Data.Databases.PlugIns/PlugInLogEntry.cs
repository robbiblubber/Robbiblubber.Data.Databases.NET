namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class represents an entry of the run log: a statement of the last run of a script tab and its results.</summary>
/// <remarks>Commands in the context menu of the run log (<see cref="PlugInMenuPaths.LOG"/>) get the entry the user has clicked
///          (<see cref="IPlugInContext.LogEntry"/>).</remarks>
public sealed class PlugInLogEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="results">Results of the statement.</param>
	public PlugInLogEntry(SqlStatement statement, IEnumerable<SqlResult> results)
	{
		ArgumentNullException.ThrowIfNull(statement);
		ArgumentNullException.ThrowIfNull(results);

		Statement = statement;
		Results = results.ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement; <see cref="SqlStatement.Start"/> is its position in the executed script, not in the
	///          editor.</summary>
	public SqlStatement Statement
	{
		get;
	}


	/// <summary>Gets the results of the statement in the order they have arrived, for example <see cref="SqlTable"/>,
	///          <see cref="SqlRowsAffected"/>, <see cref="SqlMessage"/> or <see cref="SqlError"/>; a statement that has been
	///          explained has a <see cref="SqlPlan"/>.</summary>
	public IReadOnlyList<SqlResult> Results
	{
		get;
	}


	/// <summary>Gets if the statement has failed.</summary>
	public bool HasErrors
	{
		get { return Results.OfType<SqlError>().Any(); }
	}
}
