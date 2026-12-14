namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Localization;



/// <summary>This class implements a tree with check boxes that selects catalog items, for example the tables and views of an
///          export.</summary>
/// <remarks><para>Items are added in groups (<see cref="AddGroup"/>), usually a folder of the catalog and its items. Checking a group
///          checks all its items; a group is checked when all its items are checked. The buttons below the tree check all or
///          none of the items.</para>
///          <para>The tree shows the images of the items (<see cref="CatalogImageList"/>).</para></remarks>
[SupportedOSPlatform("windows")]
public sealed class CatalogObjectSelector: UserControl
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tree.</summary>
	private readonly TreeView _Tree = new() { Dock = DockStyle.Fill, CheckBoxes = true, HideSelection = false, ShowLines = true, ShowRootLines = true };

	/// <summary>Images.</summary>
	private readonly CatalogImageList _Images;

	/// <summary>"Select All" button.</summary>
	private readonly Button _ButtonAll = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"Select None" button.</summary>
	private readonly Button _ButtonNone = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>Determines if check boxes are being changed by the control, so the changes are not handled.</summary>
	private bool _Updating = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public CatalogObjectSelector(): base()
	{
		_Images = new(_Tree);
		_Tree.ImageList = _Images.ImageList;

		_ButtonAll.Text = "dbclient:selector.all".LookUp("Select A&ll");
		_ButtonNone.Text = "dbclient:selector.none".LookUp("Select &None");
		_ButtonAll.Margin = new Padding(0, 0, 8, 0);
		_ButtonNone.Margin = new Padding(0);

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false,
										  Padding = new Padding(0, 8, 0, 0) };
		buttons.Controls.Add(_ButtonAll);
		buttons.Controls.Add(_ButtonNone);

		Controls.Add(_Tree);
		Controls.Add(buttons);

		_Tree.AfterCheck += _Tree_AfterCheck;
		_ButtonAll.Click += _ButtonAll_Click;
		_ButtonNone.Click += _ButtonNone_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the nodes of the items.</summary>
	/// <returns>Returns the nodes.</returns>
	private IEnumerable<TreeNode> _ItemNodes()
	{
		return _Tree.Nodes.Cast<TreeNode>().SelectMany(m => m.Nodes.Cast<TreeNode>());
	}


	/// <summary>Checks a group when all its items are checked.</summary>
	/// <param name="group">Group node.</param>
	private void _UpdateGroup(TreeNode group)
	{
		bool value = ((group.Nodes.Count > 0) && group.Nodes.Cast<TreeNode>().All(m => m.Checked));
		if(group.Checked != value) { group.Checked = value; }
	}


	/// <summary>Raises the <see cref="CheckedChanged"/> event.</summary>
	private void _OnCheckedChanged()
	{
		CheckedChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Images.Dispose(); }
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tree, for tests.</summary>
	internal TreeView _TreeView
	{
		get { return _Tree; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when items have been checked or unchecked, once for each change of the user or of a method.</summary>
	public event EventHandler? CheckedChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the checked items of all groups, in the order of the tree.</summary>
	public IReadOnlyList<ICatalogItem> CheckedItems
	{
		get { return _ItemNodes().Where(m => m.Checked).Select(m => (ICatalogItem) m.Tag!).ToList(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a group of items.</summary>
	/// <param name="group">Group, usually the folder of the items.</param>
	/// <param name="items">Items.</param>
	/// <param name="check">Determines if the items are checked.</param>
	/// <param name="expand">Determines if the group is expanded.</param>
	public void AddGroup(ICatalogItem group, IEnumerable<ICatalogItem> items, bool check = false, bool expand = true)
	{
		ArgumentNullException.ThrowIfNull(group);
		ArgumentNullException.ThrowIfNull(items);

		_Updating = true;
		try
		{
			TreeNode node = new(group.DisplayName) { Tag = group };
			node.ImageKey = node.SelectedImageKey = _Images.GetImageKey(group);
			foreach(ICatalogItem i in items)
			{
				TreeNode child = new(i.DisplayName) { Tag = i, Checked = check };
				child.ImageKey = child.SelectedImageKey = _Images.GetImageKey(i);
				node.Nodes.Add(child);
			}
			_Tree.Nodes.Add(node);
			_UpdateGroup(node);
			if(expand) { node.Expand(); }
		}
		finally { _Updating = false; }
		_OnCheckedChanged();
	}


	/// <summary>Removes all groups.</summary>
	public void Clear()
	{
		_Tree.Nodes.Clear();
		_OnCheckedChanged();
	}


	/// <summary>Gets the checked items of a group.</summary>
	/// <param name="group">Group as passed to <see cref="AddGroup"/>.</param>
	/// <returns>Returns the checked items, in the order of the tree; empty if there is no such group.</returns>
	public IReadOnlyList<ICatalogItem> GetChecked(ICatalogItem group)
	{
		TreeNode? node = _Tree.Nodes.Cast<TreeNode>().FirstOrDefault(m => ReferenceEquals(m.Tag, group));
		if(node is null) { return []; }

		return node.Nodes.Cast<TreeNode>().Where(m => m.Checked).Select(m => (ICatalogItem) m.Tag!).ToList();
	}


	/// <summary>Checks or unchecks an item.</summary>
	/// <param name="item">Item; items are compared by reference, then by qualified name and kind.</param>
	/// <param name="value">Determines if the item is checked.</param>
	/// <returns>Returns TRUE if the item is in the tree.</returns>
	/// <remarks>The node of a checked item becomes the selected node.</remarks>
	public bool SetChecked(ICatalogItem item, bool value = true)
	{
		ArgumentNullException.ThrowIfNull(item);

		TreeNode? node = (_ItemNodes().FirstOrDefault(m => ReferenceEquals(m.Tag, item)) ??
						  _ItemNodes().FirstOrDefault(m => (((ICatalogItem) m.Tag!).Kind == item.Kind) &&
														   string.Equals(((ICatalogItem) m.Tag!).QualifiedName, item.QualifiedName, StringComparison.Ordinal)));
		if(node is null) { return false; }

		node.Checked = value;
		if(value) { _Tree.SelectedNode = node; }
		return true;
	}


	/// <summary>Checks or unchecks all items.</summary>
	/// <param name="value">Determines if the items are checked.</param>
	public void CheckAll(bool value)
	{
		_Updating = true;
		try
		{
			foreach(TreeNode i in _Tree.Nodes)
			{
				foreach(TreeNode j in i.Nodes) { j.Checked = value; }
				_UpdateGroup(i);
			}
		}
		finally { _Updating = false; }
		_OnCheckedChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the AfterCheck event of the tree: a group checks its items, an item updates its group.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Tree_AfterCheck(object? sender, TreeViewEventArgs e)
	{
		if(_Updating || (e.Node is null)) { return; }

		_Updating = true;
		try
		{
			if(e.Node.Parent is null)
			{
				foreach(TreeNode i in e.Node.Nodes) { i.Checked = e.Node.Checked; }
			}
			else { _UpdateGroup(e.Node.Parent); }
		}
		finally { _Updating = false; }
		_OnCheckedChanged();
	}


	/// <summary>Handles the Click event of the "Select All" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAll_Click(object? sender, EventArgs e)
	{
		CheckAll(true);
	}


	/// <summary>Handles the Click event of the "Select None" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonNone_Click(object? sender, EventArgs e)
	{
		CheckAll(false);
	}
}
