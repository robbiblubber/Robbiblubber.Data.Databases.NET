namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the load states of the children of a <see cref="_CatalogNode"/>.</summary>
internal enum _CatalogNodeState
{
	/// <summary>The children have not been loaded; the node has a placeholder if the item can have children.</summary>
	NONE = 0,

	/// <summary>The children are being loaded; the placeholder shows a loading text.</summary>
	LOADING = 1,

	/// <summary>The children have been loaded.</summary>
	LOADED = 2,

	/// <summary>Loading the children has failed; the placeholder shows the error.</summary>
	FAILED = 3
}
