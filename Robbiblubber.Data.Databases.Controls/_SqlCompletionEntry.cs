namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class describes an auto completion item before its image is known.</summary>
/// <remarks>Entries are collected in the background; the items are created from them on the UI thread.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SqlCompletionEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="rank">Rank; lower ranks are listed first.</param>
	/// <param name="text">Text that is shown.</param>
	/// <param name="insert">Text that is inserted.</param>
	/// <param name="caret">Position of the cursor in the inserted text, NULL for its end.</param>
	/// <param name="detail">Detail, NULL if none.</param>
	/// <param name="description">Description, NULL if none.</param>
	/// <param name="image">Catalog item or icon key of the image, NULL if none.</param>
	internal _SqlCompletionEntry(int rank, string text, string insert, int? caret, string? detail, string? description, object? image)
	{
		Rank = rank;
		Text = text;
		Insert = insert;
		Caret = caret;
		Detail = detail;
		Description = description;
		Image = image;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the rank.</summary>
	internal int Rank
	{
		get;
	}


	/// <summary>Gets the text that is shown.</summary>
	internal string Text
	{
		get;
	}


	/// <summary>Gets the text that is inserted.</summary>
	internal string Insert
	{
		get;
	}


	/// <summary>Gets the position of the cursor in the inserted text, NULL for its end.</summary>
	internal int? Caret
	{
		get;
	}


	/// <summary>Gets the detail.</summary>
	internal string? Detail
	{
		get;
	}


	/// <summary>Gets the description.</summary>
	internal string? Description
	{
		get;
	}


	/// <summary>Gets the catalog item or icon key of the image.</summary>
	internal object? Image
	{
		get;
	}


	/// <summary>Gets the text that is matched against the typed text, NULL for <see cref="Text"/>.</summary>
	internal string? FilterText
	{
		get; init;
	}


	/// <summary>Gets if the entry is a function that is inserted with parentheses.</summary>
	internal bool IsFunction
	{
		get; init;
	}
}
