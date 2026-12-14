namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements a node of a <see cref="CatalogTreeView"/> that shows a catalog item.</summary>
/// <remarks>Nodes of items that can have children get a placeholder node (a plain <see cref="TreeNode"/>) until the children are
///          loaded; the placeholder shows the loading text or the error.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _CatalogNode: TreeNode
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item.</param>
	public _CatalogNode(ICatalogItem item): base()
	{
		Item = item;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item.</summary>
	public ICatalogItem Item
	{
		get;
	}


	/// <summary>Gets or sets the load state of the children.</summary>
	public _CatalogNodeState State
	{
		get; set;
	} = _CatalogNodeState.NONE;


	/// <summary>Gets or sets the running or last load of the children, NULL if none has been started.</summary>
	public Task? Load
	{
		get; set;
	}


	/// <summary>Gets or sets the version of the load; a load that finds another version has been superseded.</summary>
	public int Version
	{
		get; set;
	}


	/// <summary>Gets or sets the error of the last load, NULL if there is none.</summary>
	public Exception? Error
	{
		get; set;
	}


	/// <summary>Gets the placeholder node, NULL if the node has none.</summary>
	public TreeNode? Placeholder
	{
		get { return (((Nodes.Count == 1) && (Nodes[0] is not _CatalogNode)) ? Nodes[0] : null); }
	}
}
