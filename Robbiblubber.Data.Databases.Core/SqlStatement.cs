namespace Robbiblubber.Data.Databases;



/// <summary>This class represents a statement of an SQL script.</summary>
public sealed class SqlStatement
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Statement text, without the delimiter.</param>
	/// <param name="start">Start position in the script.</param>
	/// <param name="length">Length in the script.</param>
	/// <param name="kind">Statement kind.</param>
	/// <param name="verb">First keyword in upper case, for example <c>INSERT</c>; for client commands the command name.</param>
	/// <exception cref="ArgumentNullException">Thrown when the text or the verb is NULL.</exception>
	public SqlStatement(string text, int start, int length, SqlStatementKind kind, string verb)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(verb);

		Text = text;
		Start = start;
		Length = length;
		Kind = kind;
		Verb = verb;
		SqlOffset = ((kind == SqlStatementKind.CLIENT_COMMAND) ? -1 : 0);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement text, without the delimiter.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the start position in the script.</summary>
	public int Start
	{
		get;
	}


	/// <summary>Gets the length in the script.</summary>
	public int Length
	{
		get;
	}


	/// <summary>Gets the statement kind.</summary>
	public SqlStatementKind Kind
	{
		get;
	}


	/// <summary>Gets the first keyword in upper case, for example <c>INSERT</c>; for client commands the command name.</summary>
	public string Verb
	{
		get;
	}


	/// <summary>Gets the position in the statement text where its SQL begins: 0 for SQL statements; for client commands the
	///          position of the SQL part, for example the expression of <c>/set x = …</c>, or -1 if the command has none.</summary>
	/// <remarks>Editors color and complete the text from this position on as SQL.</remarks>
	public int SqlOffset
	{
		get; init;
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
