namespace Robbiblubber.Data.Databases;



/// <summary>This class represents the start of a statement.</summary>
public sealed class SqlStatementStarted: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="time">Start time.</param>
	/// <param name="bindValues">Bind variables the statement is executed with, NULL for none.</param>
	public SqlStatementStarted(SqlStatement statement, DateTimeOffset time, IReadOnlyList<SqlBindVariable>? bindValues = null): base(statement)
	{
		Time = time;
		BindValues = (bindValues ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the start time.</summary>
	public DateTimeOffset Time
	{
		get;
	}


	/// <summary>Gets the bind variables the statement is executed with, as they were when it started.</summary>
	/// <remarks>Every variable the statement refers to is listed once, whatever prefixes it is used with. The list is empty for
	///          statements without bind variables and for client commands.</remarks>
	public IReadOnlyList<SqlBindVariable> BindValues
	{
		get;
	}
}
