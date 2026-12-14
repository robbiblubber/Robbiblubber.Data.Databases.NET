namespace Robbiblubber.Data.Databases;



/// <summary>This class represents an error of a statement.</summary>
public sealed class SqlError: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement, NULL if the error does not belong to a statement.</param>
	/// <param name="exception">Exception.</param>
	/// <param name="position">Position of the error in the statement, NULL if unknown.</param>
	public SqlError(SqlStatement? statement, Exception exception, int? position = null): base(statement)
	{
		Exception = exception;
		Position = position;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the exception.</summary>
	public Exception Exception
	{
		get;
	}


	/// <summary>Gets the error message.</summary>
	public string Message
	{
		get { return Exception.Message; }
	}


	/// <summary>Gets the position of the error in the statement, NULL if unknown.</summary>
	/// <remarks>Add <see cref="SqlStatement.Start"/> to get the position in the script, for example to mark it in the editor.</remarks>
	public int? Position
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Message;
	}
}
