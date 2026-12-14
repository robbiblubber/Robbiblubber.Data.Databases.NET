namespace Robbiblubber.Data.Databases;



/// <summary>This class represents a message from the server or the interpreter.</summary>
public sealed class SqlMessage: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement, NULL if the message does not belong to a statement.</param>
	/// <param name="severity">Severity.</param>
	/// <param name="text">Text.</param>
	public SqlMessage(SqlStatement? statement, SqlMessageSeverity severity, string text): base(statement)
	{
		Severity = severity;
		Text = text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the severity.</summary>
	public SqlMessageSeverity Severity
	{
		get;
	}


	/// <summary>Gets the text.</summary>
	public string Text
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Text;
	}
}
