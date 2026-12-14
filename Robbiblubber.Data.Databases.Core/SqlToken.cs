namespace Robbiblubber.Data.Databases;



/// <summary>This struct represents a token of an SQL text.</summary>
/// <remarks>A token only refers to a range of the text; it does not copy it.</remarks>
public readonly struct SqlToken
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this struct.</summary>
	/// <param name="kind">Token kind.</param>
	/// <param name="start">Start position in the text.</param>
	/// <param name="length">Length.</param>
	public SqlToken(SqlTokenKind kind, int start, int length)
	{
		Kind = kind;
		Start = start;
		Length = length;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the token kind.</summary>
	public SqlTokenKind Kind
	{
		get;
	}


	/// <summary>Gets the start position in the text.</summary>
	public int Start
	{
		get;
	}


	/// <summary>Gets the length.</summary>
	public int Length
	{
		get;
	}


	/// <summary>Gets the position after the token.</summary>
	public int End
	{
		get { return (Start + Length); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the token.</summary>
	/// <param name="text">Text the token was read from.</param>
	/// <returns>Returns the text of the token.</returns>
	public string GetText(string text)
	{
		return text.Substring(Start, Length);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] ValueType                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return $"{Kind} {Start}+{Length}";
	}
}
