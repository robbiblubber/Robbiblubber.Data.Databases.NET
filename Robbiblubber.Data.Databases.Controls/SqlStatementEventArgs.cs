namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for events that concern a statement.</summary>
public sealed class SqlStatementEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <exception cref="ArgumentNullException">Thrown when the statement is NULL.</exception>
	public SqlStatementEventArgs(SqlStatement statement)
	{
		ArgumentNullException.ThrowIfNull(statement);
		Statement = statement;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement.</summary>
	public SqlStatement Statement
	{
		get;
	}
}
