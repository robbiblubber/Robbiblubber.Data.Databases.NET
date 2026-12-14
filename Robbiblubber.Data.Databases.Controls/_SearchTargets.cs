namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the parts of a SQL window that are searched.</summary>
/// <remarks>The values can be combined.</remarks>
[Flags]
internal enum _SearchTargets
{
	/// <summary>Nothing is searched.</summary>
	NONE = 0,

	/// <summary>The editor of the selected script tab.</summary>
	EDITOR = 1,

	/// <summary>The output tab of the results.</summary>
	OUTPUT = 2,

	/// <summary>The table tabs of the results, pinned tables as well.</summary>
	TABLES = 4,

	/// <summary>The run log tab of the results.</summary>
	LOG = 8,

	/// <summary>The definition tab of the results and the pinned definitions.</summary>
	DEFINITIONS = 16,

	/// <summary>The catalog tree (explorer): the whole catalog, as if all nodes were expanded.</summary>
	EXPLORER = 32,

	/// <summary>Everything.</summary>
	ALL = 63
}
