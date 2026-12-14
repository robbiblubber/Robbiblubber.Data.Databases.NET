namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements a node of a <see cref="ConnectionTreeView"/>.</summary>
/// <remarks>A top-level node represents a connection file: its item is the file, or the provider of a single connection. Other nodes
///          represent folders and providers.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ConnectionNode: TreeNode
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="item">Item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an <see cref="IDbProvider"/>.</param>
	public _ConnectionNode(ConnectionFile file, object item): base()
	{
		File = file;
		Item = item;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the connection file.</summary>
	public ConnectionFile File
	{
		get; set;
	}


	/// <summary>Gets or sets the item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an
	///          <see cref="IDbProvider"/>.</summary>
	public object Item
	{
		get; set;
	}


	/// <summary>Gets if the node represents a connection file.</summary>
	public bool IsFileNode
	{
		get { return (Parent is null); }
	}


	/// <summary>Gets the folder that the node shows or contains its item, NULL for a locked file.</summary>
	public ConnectionFolder? Folder
	{
		get
		{
			return Item switch
			{
				ConnectionFile f => (f.IsLocked ? null : f.Root),
				ConnectionFolder d => d,
				IDbProvider p => p.Parent,
				_ => null
			};
		}
	}
}
