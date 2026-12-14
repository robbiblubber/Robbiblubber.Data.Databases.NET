namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="ConnectionTreeView"/>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class ConnectionTreeTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Form that shows the tree.</summary>
	private Form _Form = null!;

	/// <summary>Tree.</summary>
	private ConnectionTreeView _Tree = null!;

	/// <summary>Connection manager.</summary>
	private ConnectionManager _Manager = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates a temporary directory and the tree.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Manager = new(new DdnConnectionListStore(Path.Combine(_Dir, "connection.files")));

		_Form = new() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), Size = new(400, 600), ShowInTaskbar = false };
		_Tree = new() { Dock = DockStyle.Fill, Manager = _Manager };
		_Form.Controls.Add(_Tree);
		_Form.Show();
	}


	/// <summary>Closes the form and deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Form.Close();
		_Form.Dispose();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Processes pending messages.</summary>
	private static void _Pump()
	{
		for(int i = 0; i < 3; i++) { Application.DoEvents(); }
	}


	/// <summary>Saves a file and processes the pending messages.</summary>
	/// <param name="file">Connection file.</param>
	private static void _Save(ConnectionFile file)
	{
		file.SaveAsync().GetAwaiter().GetResult();
		_Pump();
	}


	/// <summary>Creates a connection file with a single connection.</summary>
	/// <param name="name">File name without extension.</param>
	/// <returns>Returns the file.</returns>
	private ConnectionFile _CreateSingle(string name)
	{
		ConnectionFile rval = ConnectionFile.Create(Path.Combine(_Dir, name + ConnectionFile.FILE_EXTENSION));
		rval.Root.Add(new SqliteProvider() { Name = name + " DB", File = name + ".db" });
		_Save(rval);
		return rval;
	}


	/// <summary>Creates a connection file with a folder and two connections: Folder/A and B.</summary>
	/// <param name="name">File name without extension.</param>
	/// <returns>Returns the file.</returns>
	private ConnectionFile _CreateMulti(string name)
	{
		ConnectionFile rval = ConnectionFile.Create(Path.Combine(_Dir, name + ConnectionFile.FILE_EXTENSION));
		ConnectionFolder folder = rval.Root.AddFolder("Folder");

		folder.Add(new SqliteProvider() { Name = "A", File = "a.db" });
		rval.Root.Add(new SqliteProvider() { Name = "B", File = "b.db" });
		_Save(rval);
		return rval;
	}


	/// <summary>Gets the commands of the default context menu for the selected item.</summary>
	/// <returns>Returns the commands, separated by blanks; separators are shown as <c>|</c>, the submenu New as
	///          <c>New(...)</c>.</returns>
	private string _MenuCommands()
	{
		return _Format(_Tree._FillMenu());

		static string _Format(ToolStripItemCollection items)
		{
			return string.Join(" ", items.Cast<ToolStripItem>().Select(m => m switch
			{
				ToolStripSeparator => "|",
				ToolStripMenuItem { Tag: ConnectionTreeCommand c } => c.ToString(),
				ToolStripMenuItem { DropDownItems.Count: 0 } x => "'" + x.Text + "'",
				ToolStripMenuItem d => "New(" + _Format(d.DropDownItems) + ")",
				_ => "?"
			}));
		}
	}


	/// <summary>Gets the node of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the node.</returns>
	private _ConnectionNode _Node(object item)
	{
		TreeNode? rval = _Tree.FindNode(item);

		Assert.That(rval, Is.InstanceOf<_ConnectionNode>(), item.ToString());
		return (_ConnectionNode) rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the nodes of single, multiple and locked files.</summary>
	[Test]
	public void Tree_ShowsFiles()
	{
		ConnectionFile single = _CreateSingle("Single");
		ConnectionFile multi = _CreateMulti("Multi");

		ConnectionFile secret = _CreateSingle("Secret");
		secret.SetSecret("geheim");
		_Save(secret);
		ConnectionFile locked = ConnectionFile.LoadAsync(secret.Path).GetAwaiter().GetResult();

		_Manager.Add(single);
		_Manager.Add(multi);
		_Manager.Add(locked);
		_Pump();

		Assert.That(_Tree.Nodes.Count, Is.EqualTo(3));
		Assert.That(_Tree.Nodes.Cast<TreeNode>().Select(m => m.Text), Is.EqualTo(new[] { "Single DB", "Multi", "Secret" }));

		_ConnectionNode n = (_ConnectionNode) _Tree.Nodes[0];
		Assert.That(n.Item, Is.SameAs(single.Root.Items[0]));
		Assert.That(n.Nodes.Count, Is.Zero);
		Assert.That(n.ToolTipText, Is.EqualTo(single.Path));

		n = (_ConnectionNode) _Tree.Nodes[1];
		Assert.That(n.Item, Is.SameAs(multi));
		Assert.That(n.Nodes.Cast<TreeNode>().Select(m => m.Text), Is.EqualTo(new[] { "Folder", "B" }));
		Assert.That(n.Nodes[0].Nodes.Cast<TreeNode>().Select(m => m.Text), Is.EqualTo(new[] { "A" }));
		Assert.That(n.ImageKey, Is.EqualTo(_Tree.Images.GetImageKey(DefaultProviderVisuals.FILE_ICON)));
		Assert.That(n.Nodes[0].ImageKey, Is.EqualTo(_Tree.Images.GetImageKey(DefaultProviderVisuals.FOLDER_ICON)));
		Assert.That(n.Nodes[1].ImageKey, Is.EqualTo(_Tree.Images.GetImageKey(multi.Root.Find("B")!)));

		n = (_ConnectionNode) _Tree.Nodes[2];
		Assert.That(n.Item, Is.SameAs(locked));
		Assert.That(n.Nodes.Count, Is.EqualTo(1));
		Assert.That(n.Nodes[0], Is.Not.InstanceOf<_ConnectionNode>());
		Assert.That(n.ImageKey, Is.EqualTo(_Tree.Images.GetImageKey(DefaultProviderVisuals.FILE_ICON, CatalogImages.OVERLAY_LOCKED)));

		Assert.That(locked.UnlockAsync("geheim").GetAwaiter().GetResult(), Is.True);
		_Pump();

		n = (_ConnectionNode) _Tree.Nodes[2];
		Assert.That(n.Item, Is.SameAs(locked.Root.Items[0]));
		Assert.That(n.Text, Is.EqualTo("Secret DB"));
	}


	/// <summary>Tests that the tree follows changes of the files and keeps expanded nodes.</summary>
	[Test]
	public void Tree_FollowsChanges()
	{
		ConnectionFile multi = _CreateMulti("Multi");
		_Manager.Add(multi);
		_Pump();

		_ConnectionNode file = _Node(multi);
		ConnectionFolder folder = (ConnectionFolder) multi.Root.Items[0];
		file.Expand();
		_Node(folder).Expand();

		ConnectionFolder sub = folder.AddFolder("Sub");
		Assert.That(_Node(folder).Nodes.Cast<TreeNode>().Select(m => m.Text), Is.EqualTo(new[] { "A", "Sub" }));
		Assert.That(_Node(folder).IsExpanded, Is.True);
		Assert.That(file.IsExpanded, Is.True);

		sub.Name = "Renamed";
		Assert.That(_Node(sub).Text, Is.EqualTo("Renamed"));

		IDbProvider b = multi.Root.Find("B")!;
		b.Name = "B2";
		Assert.That(_Node(b).Text, Is.EqualTo("B"));
		_Tree.RefreshItems();
		Assert.That(_Node(b).Text, Is.EqualTo("B2"));

		multi.Root.Remove(folder);
		Assert.That(_Tree.Nodes.Count, Is.EqualTo(1));
		Assert.That(((_ConnectionNode) _Tree.Nodes[0]).Item, Is.SameAs(b));
		Assert.That(_Tree.FindNode(folder), Is.Null);
		Assert.That(_Tree.FindNode(multi), Is.SameAs(_Tree.Nodes[0]));

		_Manager.Remove(multi);
		Assert.That(_Tree.Nodes.Count, Is.Zero);
	}


	/// <summary>Tests that AfterSelect is raised when the item of the selected node changes: a connection is added to an empty
	///          file, then a second one.</summary>
	[Test]
	public void Selection_ItemChanged()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "Empty" + ConnectionFile.FILE_EXTENSION));
		_Save(file);
		_Manager.Add(file);
		_Pump();

		Assert.That(_Tree.SelectItem(file), Is.True);
		List<object?> selected = [];
		_Tree.AfterSelect += (s, e) => selected.Add(_Tree.SelectedItem);

		SqliteProvider a = new() { Name = "A", File = "a.db" };
		file.Root.Add(a);
		Assert.That(_Tree.Nodes.Count, Is.EqualTo(1));
		Assert.That(selected, Is.EqualTo(new object?[] { a }));
		Assert.That(_Tree.SelectedProvider, Is.SameAs(a));
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CONNECT), Is.True);

		_Tree.RefreshItems();
		Assert.That(selected.Count, Is.EqualTo(1));

		file.Root.Add(new SqliteProvider() { Name = "B", File = "b.db" });
		Assert.That(selected, Is.EqualTo(new object?[] { a, file }));
		Assert.That(_Tree.SelectedProvider, Is.Null);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CONNECT), Is.False);
	}


	/// <summary>Tests the drop targets.</summary>
	[Test]
	public void Drop_Targets()
	{
		ConnectionFile one = _CreateMulti("One");
		ConnectionFile two = _CreateSingle("Two");
		ConnectionFile secret = _CreateSingle("Secret");
		secret.SetSecret("geheim");
		_Save(secret);
		ConnectionFile locked = ConnectionFile.LoadAsync(secret.Path).GetAwaiter().GetResult();

		_Manager.Add(one);
		_Manager.Add(two);
		_Manager.Add(locked);
		_Pump();

		_ConnectionNode fileOne = _Node(one), fileTwo = _Node(two), fileLocked = _Node(locked);
		ConnectionFolder folder = (ConnectionFolder) one.Root.Items[0];
		_ConnectionNode nodeFolder = _Node(folder), nodeA = _Node(folder.Items[0]), nodeB = _Node(one.Root.Find("B")!);

		Assert.That(_Tree._GetDropTarget(fileOne, fileTwo, 0.2), Is.EqualTo((fileTwo, _DropPosition.BEFORE)));
		Assert.That(_Tree._GetDropTarget(fileOne, fileTwo, 0.8), Is.EqualTo((fileTwo, _DropPosition.AFTER)));
		Assert.That(_Tree._GetDropTarget(fileTwo, nodeA, 0.8), Is.EqualTo((fileOne, _DropPosition.AFTER)));
		Assert.That(_Tree._GetDropTarget(fileOne, nodeA, 0.5).Position, Is.EqualTo(_DropPosition.NONE));

		Assert.That(_Tree._GetDropTarget(nodeB, nodeFolder, 0.1), Is.EqualTo((nodeFolder, _DropPosition.BEFORE)));
		Assert.That(_Tree._GetDropTarget(nodeB, nodeFolder, 0.5), Is.EqualTo((nodeFolder, _DropPosition.INTO)));
		Assert.That(_Tree._GetDropTarget(nodeB, nodeFolder, 0.9), Is.EqualTo((nodeFolder, _DropPosition.AFTER)));
		Assert.That(_Tree._GetDropTarget(nodeB, nodeA, 0.4), Is.EqualTo((nodeA, _DropPosition.BEFORE)));
		Assert.That(_Tree._GetDropTarget(nodeB, nodeB, 0.4).Position, Is.EqualTo(_DropPosition.NONE));
		Assert.That(_Tree._GetDropTarget(nodeFolder, nodeA, 0.4).Position, Is.EqualTo(_DropPosition.NONE));
		Assert.That(_Tree._GetDropTarget(nodeB, fileTwo, 0.1), Is.EqualTo((fileTwo, _DropPosition.INTO)));
		Assert.That(_Tree._GetDropTarget(nodeB, fileOne, 0.1), Is.EqualTo((fileOne, _DropPosition.INTO)));
		Assert.That(_Tree._GetDropTarget(nodeB, fileLocked, 0.5).Position, Is.EqualTo(_DropPosition.NONE));
	}


	/// <summary>Tests moving items within a file and between files.</summary>
	[Test]
	public void Move_Items()
	{
		ConnectionFile one = _CreateMulti("One");
		ConnectionFile plain = _CreateSingle("Plain");
		_Manager.Add(one);
		_Manager.Add(plain);
		_Pump();

		ConnectionFolder folder = (ConnectionFolder) one.Root.Items[0];
		IDbProvider a = folder.Items.OfType<IDbProvider>().Single();
		IDbProvider b = one.Root.Find("B")!;

		IReadOnlyList<ConnectionFile> files = _Tree._Move(_Node(b), _Node(folder), _DropPosition.BEFORE);
		Assert.That(files, Is.EqualTo(new[] { one }));
		Assert.That(one.Root.Items, Is.EqualTo(new IConnectionItem[] { b, folder }));

		_Tree._Move(_Node(b), _Node(folder), _DropPosition.AFTER);
		Assert.That(one.Root.Items, Is.EqualTo(new IConnectionItem[] { folder, b }));

		_Tree._Move(_Node(b), _Node(folder), _DropPosition.INTO);
		Assert.That(folder.Items, Is.EqualTo(new IConnectionItem[] { a, b }));
		_Tree._Move(_Node(b), _Node(a), _DropPosition.BEFORE);
		Assert.That(folder.Items, Is.EqualTo(new IConnectionItem[] { b, a }));

		ConnectionFile secret = _CreateMulti("Secret");
		secret.SetSecret("geheim");
		IDbProvider s = secret.Root.Find("B")!;
		s.SaveSecrets = true;
		s.HistoryMode = DbHistoryMode.ENCRYPTED;
		_Save(secret);
		_Manager.Add(secret);
		_Pump();

		files = _Tree._Move(_Node(s), _Node(plain), _DropPosition.INTO);
		Assert.That(files, Is.EqualTo(new[] { secret, plain }));
		Assert.That(s.Parent, Is.SameAs(plain.Root));
		Assert.That(plain.Root.Items.Count, Is.EqualTo(2));
		Assert.That(s.SaveSecrets, Is.False);
		Assert.That(s.HistoryMode, Is.EqualTo(DbHistoryMode.PLAIN));
		Assert.That(_Node(plain).Nodes.Count, Is.EqualTo(2));
	}


	/// <summary>Tests reordering files.</summary>
	[Test]
	public void Move_Files()
	{
		ConnectionFile a = _CreateSingle("A"), b = _CreateSingle("B"), c = _CreateSingle("C");
		_Manager.Add(a);
		_Manager.Add(b);
		_Manager.Add(c);
		_Pump();

		Assert.That(_Tree._Move(_Node(a), _Node(c), _DropPosition.AFTER), Is.Empty);
		Assert.That(_Manager.Files, Is.EqualTo(new[] { b, c, a }));
		Assert.That(_Tree.Nodes.Cast<TreeNode>().Select(m => m.Text), Is.EqualTo(new[] { "B DB", "C DB", "A DB" }));

		_Tree._Move(_Node(a), _Node(b), _DropPosition.BEFORE);
		Assert.That(_Manager.Files, Is.EqualTo(new[] { a, b, c }));

		_Tree._Move(_Node(c), _Node(b), _DropPosition.BEFORE);
		Assert.That(_Manager.Files, Is.EqualTo(new[] { a, c, b }));
	}


	/// <summary>Tests which commands can be executed for a selection.</summary>
	[Test]
	public void Commands_CanExecute()
	{
		ConnectionFile multi = _CreateMulti("Multi");
		ConnectionFile secret = _CreateSingle("Secret");
		secret.SetSecret("geheim");
		_Save(secret);
		_Manager.Add(multi);
		_Manager.Add(secret);
		_Pump();

		_Tree.SelectedNode = null;
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.NEW_CONNECTION), Is.False);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.NEW_FILE), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.NEW_FOLDER), Is.False);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CONNECT), Is.False);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CLOSE_FILE), Is.False);

		Assert.That(_Tree.SelectItem(multi), Is.True);
		Assert.That(_Tree.SelectedFile, Is.SameAs(multi));
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.NEW_FOLDER), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.RENAME), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CONNECT_NEW_WINDOW), Is.False);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.DELETE), Is.False);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CLOSE_FILE), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.SET_SECRET), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.REMOVE_SECRET), Is.False);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.LOCK), Is.False);

		IDbProvider b = multi.Root.Find("B")!;
		_Tree.SelectItem(b);
		Assert.That(_Tree.SelectedProvider, Is.SameAs(b));
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CONNECT), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.CONNECT_NEW_WINDOW), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.EDIT), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.RENAME), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.DELETE), Is.True);

		_Tree.SelectItem(secret.Root.Items[0]);
		Assert.That(_Tree.SelectedFile, Is.SameAs(secret));
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.REMOVE_SECRET), Is.True);
		Assert.That(_Tree.CanExecute(ConnectionTreeCommand.LOCK), Is.True);

		IDbProvider? activated = null;
		bool newWindow = true;
		_Tree.ProviderActivated += (s, e) => { activated = e.Provider; newWindow = e.NewWindow; };
		_Tree.ExecuteAsync(ConnectionTreeCommand.CONNECT).GetAwaiter().GetResult();
		Assert.That(activated, Is.SameAs(secret.Root.Items[0]));
		Assert.That(newWindow, Is.False);

		activated = null;
		_Tree.ExecuteAsync(ConnectionTreeCommand.CONNECT_NEW_WINDOW).GetAwaiter().GetResult();
		Assert.That(activated, Is.SameAs(secret.Root.Items[0]));
		Assert.That(newWindow, Is.True);
	}


	/// <summary>Tests the items of the default context menu for the kinds of items.</summary>
	[Test]
	public void Menu_ItemsPerKind()
	{
		ConnectionFile multi = _CreateMulti("Multi");
		ConnectionFile secret = _CreateSingle("Secret");
		secret.SetSecret("geheim");
		_Save(secret);
		_Manager.Add(multi);
		_Manager.Add(secret);
		_Pump();

		_Tree.SelectedNode = null;
		Assert.That(_MenuCommands(), Is.EqualTo("NEW_FILE OPEN_FILE"));

		_Tree.SelectItem(multi);
		Assert.That(_MenuCommands(), Is.EqualTo("New(NEW_CONNECTION NEW_FOLDER) RENAME CLOSE_FILE | SET_SECRET"));

		_Tree.SelectItem(secret.Root.Items[0]);
		Assert.That(_MenuCommands(), Is.EqualTo("CONNECT CONNECT_NEW_WINDOW | New(NEW_CONNECTION NEW_FOLDER) RENAME CLOSE_FILE | " +
												"REMOVE_SECRET LOCK | EDIT"));

		_Tree.SelectItem(multi.Root.Items[0]);
		Assert.That(_MenuCommands(), Is.EqualTo("New(NEW_CONNECTION NEW_FOLDER) RENAME DELETE"));

		_Tree.SelectItem(multi.Root.Find("B")!);
		Assert.That(_MenuCommands(), Is.EqualTo("CONNECT CONNECT_NEW_WINDOW | RENAME DELETE | EDIT"));

		secret.Lock();
		_Pump();
		_Tree.SelectItem(secret);
		Assert.That(_MenuCommands(), Is.EqualTo("New(NEW_CONNECTION NEW_FOLDER) RENAME CLOSE_FILE | REMOVE_SECRET"));
		ToolStripMenuItem remove = _Tree._FillMenu().OfType<ToolStripMenuItem>().Single(m => m.Tag is ConnectionTreeCommand.REMOVE_SECRET);
		Assert.That(remove.Enabled, Is.False);
	}


	/// <summary>Tests entries the application adds to the default context menu.</summary>
	[Test]
	public void Menu_Opening()
	{
		ConnectionFile multi = _CreateMulti("Multi");
		_Manager.Add(multi);
		_Pump();

		int opened = 0;
		object? item = null;
		_Tree.MenuOpening += (s, e) =>
		{
			opened++;
			item = e.Item;
			if(e.Provider is not null)
			{
				ToolStripItem after = e.Items.Cast<ToolStripItem>().First(m => m.Tag is ConnectionTreeCommand.CONNECT_NEW_WINDOW);
				e.Items.Insert(e.Items.IndexOf(after) + 1, new ToolStripMenuItem("Shell"));
			}
			e.Items.Add(new ToolStripMenuItem("App"));
		};

		_Tree.SelectItem(multi.Root.Find("B")!);
		Assert.That(_MenuCommands(), Is.EqualTo("CONNECT CONNECT_NEW_WINDOW 'Shell' | RENAME DELETE | EDIT | 'App'"));
		Assert.That(_MenuCommands(), Is.EqualTo("CONNECT CONNECT_NEW_WINDOW 'Shell' | RENAME DELETE | EDIT | 'App'"));
		Assert.That(item, Is.SameAs(multi.Root.Find("B")));
		Assert.That(opened, Is.EqualTo(2));

		_Tree.SelectItem(multi.Root.Items[0]);
		Assert.That(_MenuCommands(), Is.EqualTo("New(NEW_CONNECTION NEW_FOLDER) RENAME DELETE | 'App'"));

		_Tree.SelectedNode = null;
		Assert.That(_MenuCommands(), Is.EqualTo("NEW_FILE OPEN_FILE | 'App'"));
		Assert.That(item, Is.Null);
	}


	/// <summary>Tests renaming a file in the tree.</summary>
	[Test]
	public void Rename_File()
	{
		ConnectionFile multi = _CreateMulti("Multi");
		_Manager.Add(multi);
		_Pump();

		Assert.That(_Tree._RenameFile(multi, "Other.rqoon"), Is.True);
		_Pump();
		Assert.That(multi.Name, Is.EqualTo("Other"));
		Assert.That(_Node(multi).Text, Is.EqualTo("Other"));
		Assert.That(File.Exists(Path.Combine(_Dir, "Other" + ConnectionFile.FILE_EXTENSION)), Is.True);
	}


	/// <summary>Tests that closing and locking raise <see cref="ConnectionTreeView.ItemRemoving"/> and can be cancelled.</summary>
	[Test]
	public void Commands_ItemRemoving()
	{
		ConnectionFile secret = _CreateMulti("Secret");
		secret.SetSecret("geheim");
		_Save(secret);
		_Manager.Add(secret);
		_Pump();

		List<ConnectionTreeRemovingEventArgs> events = new();
		bool cancel = true;
		_Tree.ItemRemoving += (s, e) =>
		{
			events.Add(e);
			e.Cancel = cancel;
		};

		_Tree.SelectItem(secret);
		_Tree.ExecuteAsync(ConnectionTreeCommand.LOCK).GetAwaiter().GetResult();
		Assert.That(secret.IsLocked, Is.False);
		Assert.That(events.Single().Reason, Is.EqualTo(ConnectionTreeRemoveReason.LOCK));
		Assert.That(events.Single().Providers.Select(m => m.Name), Is.EqualTo(new[] { "A", "B" }));

		cancel = false;
		_Tree.ExecuteAsync(ConnectionTreeCommand.LOCK).GetAwaiter().GetResult();
		_Pump();
		Assert.That(secret.IsLocked, Is.True);
		Assert.That(_Node(secret).Nodes[0], Is.Not.InstanceOf<_ConnectionNode>());

		_Tree.SelectItem(secret);
		_Tree.ExecuteAsync(ConnectionTreeCommand.CLOSE_FILE).GetAwaiter().GetResult();
		Assert.That(events[^1].Reason, Is.EqualTo(ConnectionTreeRemoveReason.CLOSE));
		Assert.That(events[^1].Providers, Is.Empty);
		Assert.That(_Manager.Files, Is.Empty);
		Assert.That(_Tree.Nodes.Count, Is.Zero);
	}


	/// <summary>Tests the keys of expanded files and folders: they are restored, and the keys of locked files are kept until the
	///          file has been unlocked.</summary>
	[Test]
	public void Tree_ExpandedKeys()
	{
		ConnectionFile multi = _CreateMulti("Multi");
		ConnectionFile secret = _CreateMulti("Secret");
		secret.SetSecret("geheim");
		_Save(secret);
		ConnectionFile locked = ConnectionFile.LoadAsync(secret.Path).GetAwaiter().GetResult();

		string[] keys = [multi.Path, multi.Path + "|Folder", locked.Path, locked.Path + "|Folder", Path.Combine(_Dir, "gone" + ConnectionFile.FILE_EXTENSION)];
		_Tree.ExpandedKeys = keys;
		_Manager.Add(multi);
		_Manager.Add(locked);
		_Pump();

		ConnectionFolder folder = multi.Root.Items.OfType<ConnectionFolder>().Single();
		Assert.That(_Node(multi).IsExpanded, Is.True);
		Assert.That(_Node(folder).IsExpanded, Is.True);
		Assert.That(_Node(locked).IsExpanded, Is.False);
		Assert.That(_Tree.ExpandedKeys, Is.EquivalentTo(keys[..4]));

		Assert.That(locked.UnlockAsync("geheim").GetAwaiter().GetResult(), Is.True);
		_Pump();
		Assert.That(_Node(locked).IsExpanded, Is.True);
		Assert.That(_Node(locked.Root.Items.OfType<ConnectionFolder>().Single()).IsExpanded, Is.True);
		Assert.That(_Tree.ExpandedKeys, Is.EquivalentTo(keys[..4]));

		_Node(folder).Collapse();
		_Node(locked).Collapse();
		Assert.That(_Tree.ExpandedKeys, Is.EquivalentTo(new[] { multi.Path }));

		locked.Lock();
		_Pump();
		Assert.That(_Node(locked).IsExpanded, Is.False);
		Assert.That(_Tree.ExpandedKeys, Is.EquivalentTo(new[] { multi.Path }));
	}
}
