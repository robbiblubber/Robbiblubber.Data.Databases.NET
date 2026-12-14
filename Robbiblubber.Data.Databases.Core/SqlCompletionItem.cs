namespace Robbiblubber.Data.Databases;



/// <summary>This class describes an auto completion item of a language (<see cref="ISqlCompletionSource"/>).</summary>
/// <param name="Text">Text that is shown and matched against the typed text.</param>
/// <param name="Kind">Kind; it decides the image, the order and which typed characters accept the item.</param>
public sealed record class SqlCompletionItem(string Text, SqlCompletionItemKind Kind)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text that is inserted, NULL for <see cref="Text"/>.</summary>
	public string? InsertText
	{
		get; init;
	}


	/// <summary>Gets the position of the cursor in the inserted text, NULL for its end.</summary>
	public int? CaretPosition
	{
		get; init;
	}


	/// <summary>Gets a short detail that is shown next to the text, for example a data type; NULL for none.</summary>
	public string? Detail
	{
		get; init;
	}


	/// <summary>Gets the description that is shown for the selected item, NULL for none.</summary>
	public string? Description
	{
		get; init;
	}


	/// <summary>Gets the catalog item the item stands for, NULL if none; its image is shown.</summary>
	public ICatalogItem? CatalogItem
	{
		get; init;
	}


	/// <summary>Gets the rank; items with lower ranks are listed first, items of the same rank by their text.</summary>
	public int Rank
	{
		get; init;
	}
}
