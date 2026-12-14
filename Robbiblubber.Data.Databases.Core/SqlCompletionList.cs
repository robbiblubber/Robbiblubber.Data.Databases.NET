namespace Robbiblubber.Data.Databases;



/// <summary>This class holds the auto completion items of a language for a position (<see cref="ISqlCompletionSource"/>).</summary>
public sealed class SqlCompletionList
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="replaceStart">Start of the text that an item replaces: the start of the word at the position.</param>
	/// <param name="replaceLength">Length of the text that an item replaces.</param>
	/// <param name="items">Items.</param>
	/// <exception cref="ArgumentNullException">Thrown when the items are NULL.</exception>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the start or the length is negative.</exception>
	public SqlCompletionList(int replaceStart, int replaceLength, IReadOnlyList<SqlCompletionItem> items)
	{
		ArgumentNullException.ThrowIfNull(items);
		ArgumentOutOfRangeException.ThrowIfNegative(replaceStart);
		ArgumentOutOfRangeException.ThrowIfNegative(replaceLength);

		ReplaceStart = replaceStart;
		ReplaceLength = replaceLength;
		Items = items;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the start of the text that an item replaces.</summary>
	public int ReplaceStart
	{
		get;
	}


	/// <summary>Gets the length of the text that an item replaces.</summary>
	public int ReplaceLength
	{
		get;
	}


	/// <summary>Gets the items.</summary>
	public IReadOnlyList<SqlCompletionItem> Items
	{
		get;
	}
}
