namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a change of an <see cref="SqlDocument"/>.</summary>
/// <remarks>A change replaces <see cref="RemovedLength"/> characters at <see cref="Position"/> with <see cref="InsertedLength"/>
///          characters. The tokens between <see cref="Start"/> and <see cref="End"/> (positions in the new text) have been
///          determined again; all other tokens are unchanged apart from their position.</remarks>
public sealed class SqlDocumentChange
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="position">Position of the change.</param>
	/// <param name="removedLength">Number of characters removed.</param>
	/// <param name="insertedLength">Number of characters inserted.</param>
	/// <param name="start">Start of the tokens that have been determined again, in the new text.</param>
	/// <param name="end">End of the tokens that have been determined again, in the new text.</param>
	public SqlDocumentChange(int position, int removedLength, int insertedLength, int start, int end)
	{
		Position = position;
		RemovedLength = removedLength;
		InsertedLength = insertedLength;
		Start = start;
		End = end;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position of the change.</summary>
	public int Position
	{
		get;
	}


	/// <summary>Gets the number of characters that have been removed.</summary>
	public int RemovedLength
	{
		get;
	}


	/// <summary>Gets the number of characters that have been inserted.</summary>
	public int InsertedLength
	{
		get;
	}


	/// <summary>Gets the difference of the text length.</summary>
	public int Delta
	{
		get { return (InsertedLength - RemovedLength); }
	}


	/// <summary>Gets the start of the tokens that have been determined again, in the new text.</summary>
	public int Start
	{
		get;
	}


	/// <summary>Gets the end of the tokens that have been determined again, in the new text.</summary>
	public int End
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maps a position of the old text to the new text.</summary>
	/// <param name="position">Position in the old text.</param>
	/// <returns>Returns the position in the new text; positions in the removed part are mapped to <see cref="Position"/>.</returns>
	public int Map(int position)
	{
		if(position <= Position) { return position; }
		if(position >= (Position + RemovedLength)) { return (position + Delta); }

		return Position;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns the change, for example <c>12: -0 +1 [10..14)</c>.</returns>
	public override string ToString()
	{
		return $"{Position}: -{RemovedLength} +{InsertedLength} [{Start}..{End})";
	}
}
