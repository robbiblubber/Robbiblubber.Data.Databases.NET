namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines where an item is dropped in a <see cref="ConnectionTreeView"/>.</summary>
internal enum _DropPosition
{
	/// <summary>The item cannot be dropped.</summary>
	NONE = 0,

	/// <summary>Before the target.</summary>
	BEFORE = 1,

	/// <summary>After the target.</summary>
	AFTER = 2,

	/// <summary>Into the target, at the end.</summary>
	INTO = 3
}
