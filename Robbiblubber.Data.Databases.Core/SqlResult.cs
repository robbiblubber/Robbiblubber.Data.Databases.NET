namespace Robbiblubber.Data.Databases;



/// <summary>This class is the base class for the results of an interpreter.</summary>
/// <remarks>The results of a script are, for each statement: <see cref="SqlStatementStarted"/>, then any number of
///          <see cref="SqlResultSet"/>, <see cref="SqlRowsAffected"/>, <see cref="SqlMessage"/> and <see cref="SqlError"/>, and
///          finally <see cref="SqlStatementFinished"/>. <see cref="SqlRun"/> turns result sets into <see cref="SqlTable"/>
///          objects.</remarks>
public abstract class SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement, NULL if the result does not belong to a statement.</param>
	protected SqlResult(SqlStatement? statement)
	{
		Statement = statement;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement, NULL if the result does not belong to a statement.</summary>
	public SqlStatement? Statement
	{
		get;
	}
}
