namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the cells of a table that text is replaced in.</summary>
internal enum _ReplaceScope
{
	/// <summary>The current cell.</summary>
	CURRENT = 0,

	/// <summary>The selected cells.</summary>
	SELECTION = 1,

	/// <summary>All cells.</summary>
	ALL = 2
}
