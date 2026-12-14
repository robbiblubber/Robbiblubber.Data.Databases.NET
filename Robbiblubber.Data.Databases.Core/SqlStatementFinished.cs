namespace Robbiblubber.Data.Databases;



/// <summary>This class represents the end of a statement.</summary>
public sealed class SqlStatementFinished: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="elapsed">Execution time.</param>
	/// <param name="succeeded">Determines if the statement has succeeded.</param>
	public SqlStatementFinished(SqlStatement statement, TimeSpan elapsed, bool succeeded): base(statement)
	{
		Elapsed = elapsed;
		Succeeded = succeeded;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the execution time.</summary>
	public TimeSpan Elapsed
	{
		get;
	}


	/// <summary>Gets if the statement has succeeded.</summary>
	public bool Succeeded
	{
		get;
	}


	/// <summary>Gets if the statement has changed the catalog (see <see cref="SqlExecutedEventArgs.ChangesCatalog"/>).</summary>
	public bool ChangesCatalog
	{
		get; init;
	}
}
