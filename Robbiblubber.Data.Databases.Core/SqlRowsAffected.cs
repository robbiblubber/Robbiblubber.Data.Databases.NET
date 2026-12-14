namespace Robbiblubber.Data.Databases;



/// <summary>This class represents the number of rows affected by a statement that returns no rows.</summary>
public sealed class SqlRowsAffected: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="count">Number of affected rows, -1 if unknown or not applicable.</param>
	public SqlRowsAffected(SqlStatement statement, int count): base(statement)
	{
		Count = count;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of affected rows, -1 if unknown or not applicable (for example for DDL).</summary>
	public int Count
	{
		get;
	}
}
