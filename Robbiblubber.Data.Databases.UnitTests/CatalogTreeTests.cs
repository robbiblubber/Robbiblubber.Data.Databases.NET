namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class tests <see cref="CatalogTreeView"/>.</summary>
/// <remarks>The catalog of the tests is: <c>srv</c> (server) with the schemas <c>public</c> and <c>sys</c> (system);
///          <c>public</c> has the folder <c>Tables</c> with the tables <c>customers</c> (columns <c>id</c>, <c>name</c>) and
///          <c>orders</c> (no columns) and the folder <c>Views</c>, which cannot be loaded; <c>sys</c> has the system table
///          <c>sys_tables</c>.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class CatalogTreeTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Form that shows the tree.</summary>
	private Form _Form = null!;

	/// <summary>Tree.</summary>
	private CatalogTreeView _Tree = null!;

	/// <summary>Provider.</summary>
	private TestProvider _Provider = null!;

	/// <summary>Events raised by the tree.</summary>
	private readonly List<string> _Events = new();

	/// <summary>Synchronization context before the test.</summary>
	private SynchronizationContext? _Context = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
	}


	/// <summary>Opens the provider and shows the tree.</summary>
	/// <remarks>Asynchronous calls of the tests continue on the test thread, as they do in an application.</remarks>
	[SetUp]
	public void SetupTest()
	{
		_Events.Clear();
		_Context = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

		_Provider = new() { CatalogFactory = m => new TestCatalog(m, _Build) };

		_Form = new() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), Size = new(400, 600), ShowInTaskbar = false };
		_Tree = new() { Dock = DockStyle.Fill };
		_Tree.ChildrenLoaded += (s, e) => _Events.Add($"loaded {e.Item.Name} {e.Count} {e.Error?.Message}".TrimEnd());
		_Tree.ItemActivated += (s, e) => _Events.Add($"activated {e.Item.Name}");
		_Form.Controls.Add(_Tree);
		_Form.Show();

		_Wait(_Provider.OpenAsync());
		_Tree.Provider = _Provider;
		_Pump();
	}


	/// <summary>Closes the form and the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Form.Close();
		_Form.Dispose();
		_Wait(_Provider.CloseAsync());

		SynchronizationContext.SetSynchronizationContext(_Context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the root items of the test catalog.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the root items.</returns>
	private static IReadOnlyList<ICatalogItem> _Build(TestCatalog catalog)
	{
		return [new TestCatalogItem(catalog, null, "srv", CatalogKind.Server, m =>
			   [
				   new TestCatalogItem(catalog, m, "public", CatalogKind.Schema, n =>
				   [
					   new TestCatalogItem(catalog, n, "Tables", CatalogKind.Folder, o =>
					   [
						   new TestCatalogItem(catalog, o, "customers", CatalogKind.Table, p =>
						   [
							   new TestColumnItem(catalog, p, "id", "INTEGER", (CatalogItemFlag.PRIMARY_KEY | CatalogItemFlag.NOT_NULL)),
							   new TestColumnItem(catalog, p, "name", "VARCHAR(50)")
						   ]) { DataQuery = "SELECT * FROM customers" },
						   new TestCatalogItem(catalog, o, "orders", CatalogKind.Table, p => [])
					   ]),
					   new TestCatalogItem(catalog, n, "Views", CatalogKind.Folder, o => throw new InvalidOperationException("No views"))
				   ]),
				   new TestCatalogItem(catalog, m, "sys", CatalogKind.Schema, n =>
				   [
					   new TestCatalogItem(catalog, n, "sys_tables", CatalogKind.Table, null, CatalogItemFlag.SYSTEM)
				   ], CatalogItemFlag.SYSTEM)
			   ])];
	}


	/// <summary>Processes pending messages.</summary>
	private static void _Pump()
	{
		for(int i = 0; i < 3; i++) { Application.DoEvents(); }
	}


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		_WaitFor(() => task.IsCompleted);
		task.GetAwaiter().GetResult();
		_Pump();
	}


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		_WaitFor(() => task.IsCompleted);
		T rval = task.GetAwaiter().GetResult();
		_Pump();

		return rval;
	}


	/// <summary>Processes messages until a condition is met.</summary>
	/// <param name="condition">Condition.</param>
	/// <returns>Returns TRUE if the condition is met, FALSE after 10 seconds.</returns>
	private static bool _WaitFor(Func<bool> condition)
	{
		DateTime end = DateTime.Now.AddSeconds(10);

		while(!condition())
		{
			if(DateTime.Now > end) { return false; }
			Application.DoEvents();
			Thread.Sleep(5);
		}
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the node at a path of names.</summary>
	/// <param name="names">Names from the root.</param>
	/// <returns>Returns the node, NULL if it is not shown.</returns>
	private _CatalogNode? _Find(params string[] names)
	{
		TreeNodeCollection nodes = _Tree.Nodes;
		_CatalogNode? rval = null;

		foreach(string i in names)
		{
			rval = nodes.OfType<_CatalogNode>().FirstOrDefault(m => (m.Item.Name == i));
			if(rval is null) { return null; }
			nodes = rval.Nodes;
		}
		return rval;
	}


	/// <summary>Gets the node at a path of names.</summary>
	/// <param name="names">Names from the root.</param>
	/// <returns>Returns the node.</returns>
	private _CatalogNode _Node(params string[] names)
	{
		_CatalogNode? rval = _Find(names);

		Assert.That(rval, Is.Not.Null, string.Join("/", names));
		return rval!;
	}


	/// <summary>Expands a node and waits until its children are loaded.</summary>
	/// <param name="names">Names from the root.</param>
	/// <returns>Returns the node.</returns>
	private _CatalogNode _Expand(params string[] names)
	{
		_CatalogNode rval = _Node(names);

		rval.Expand();
		Assert.That(_WaitFor(() => rval.State is _CatalogNodeState.LOADED or _CatalogNodeState.FAILED), Is.True, string.Join("/", names));
		_Pump();

		return rval;
	}


	/// <summary>Gets the root item.</summary>
	/// <returns>Returns the server item.</returns>
	private TestCatalogItem _Server()
	{
		return (TestCatalogItem) _Provider.Catalog.Items[0];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the catalog is shown while the provider is open, with placeholders for items with children.</summary>
	[Test]
	public void Roots_ShownWhileOpen()
	{
		Assert.That(_Tree.Catalog, Is.SameAs(_Provider.Catalog));
		Assert.That(_Tree.Nodes, Has.Count.EqualTo(1));

		_CatalogNode srv = _Node("srv");
		Assert.That(srv.State, Is.EqualTo(_CatalogNodeState.NONE));
		Assert.That(srv.Placeholder, Is.Not.Null);
		Assert.That(_Server().LoadCount, Is.EqualTo(0));
		Assert.That(srv.ImageKey, Is.EqualTo(_Tree.Images.GetImageKey(srv.Item)));

		_Tree.Provider = null;
		Assert.That(_Tree.Nodes, Has.Count.EqualTo(0));
		Assert.That(_Tree.Catalog, Is.Null);

		TestProvider closed = new() { CatalogFactory = m => new TestCatalog(m, _Build) };
		_Tree.Provider = closed;
		Assert.That(_Tree.Nodes, Has.Count.EqualTo(0));
		Assert.That(_Tree.Catalog, Is.Null);
	}


	/// <summary>Tests that children are loaded when a node is expanded, with a loading text meanwhile.</summary>
	[Test]
	public void Expand_LoadsLazily()
	{
		TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
		_Server().Gate = gate.Task;

		_CatalogNode srv = _Node("srv");
		srv.Expand();
		_Pump();

		Assert.That(srv.State, Is.EqualTo(_CatalogNodeState.LOADING));
		Assert.That(srv.Placeholder, Is.Not.Null);
		Assert.That(srv.Placeholder!.Text, Is.Not.Empty);
		Assert.That(_Server().LoadCount, Is.EqualTo(1));

		gate.SetResult();
		Assert.That(_WaitFor(() => srv.State == _CatalogNodeState.LOADED), Is.True);
		_Pump();

		Assert.That(srv.Nodes.Cast<TreeNode>().Select(m => m.Text), Is.EqualTo(new[] { "public", "sys" }));
		Assert.That(srv.IsExpanded, Is.True);
		Assert.That(_Events, Is.EqualTo(new[] { "loaded srv 2" }));

		srv.Collapse();
		srv.Expand();
		_Pump();
		Assert.That(_Server().LoadCount, Is.EqualTo(1));
	}


	/// <summary>Tests that a failed load shows the error and is retried on the next expansion.</summary>
	[Test]
	public void Expand_Failure()
	{
		_Server().Fail = new InvalidOperationException("Boom");

		_CatalogNode srv = _Expand("srv");
		Assert.That(srv.State, Is.EqualTo(_CatalogNodeState.FAILED));
		Assert.That(srv.Placeholder!.Text, Does.Contain("Boom"));
		Assert.That(srv.Placeholder.ImageKey, Is.EqualTo(_Tree.Images.GetImageKey(CatalogImages.NO_ICON, CatalogImages.OVERLAY_INVALID)));
		Assert.That(_Events, Is.EqualTo(new[] { "loaded srv 0 Boom" }));

		_Server().Fail = null;
		srv.Collapse();
		_Expand("srv");

		Assert.That(srv.State, Is.EqualTo(_CatalogNodeState.LOADED));
		Assert.That(srv.Nodes, Has.Count.EqualTo(2));
		Assert.That(_Server().LoadCount, Is.EqualTo(2));
	}


	/// <summary>Tests that a running load is discarded when the provider is replaced.</summary>
	[Test]
	public void ProviderChange_DiscardsLoad()
	{
		TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
		TestCatalogItem server = _Server();
		server.Gate = gate.Task;

		_Node("srv").Expand();
		_Pump();
		_Tree.Provider = null;

		gate.SetResult();
		_WaitFor(() => server.ChildrenLoaded);
		_Pump();

		Assert.That(_Tree.Nodes, Has.Count.EqualTo(0));
		Assert.That(_Events, Is.Empty);
	}


	/// <summary>Tests hiding system objects and showing data types.</summary>
	[Test]
	public void Options()
	{
		_Expand("srv");
		_Expand("srv", "sys");
		_Expand("srv", "public");
		_Expand("srv", "public", "Tables");
		_Expand("srv", "public", "Tables", "customers");

		Assert.That(_Node("srv", "public", "Tables", "customers", "id").Text, Is.EqualTo("id (INTEGER)"));
		_Tree.ShowDataTypes = false;
		Assert.That(_Node("srv", "public", "Tables", "customers", "id").Text, Is.EqualTo("id"));
		_Tree.ShowDataTypes = true;
		Assert.That(_Node("srv", "public", "Tables", "customers", "name").Text, Is.EqualTo("name (VARCHAR(50))"));

		_CatalogNode customers = _Node("srv", "public", "Tables", "customers");
		_Tree.ShowSystemObjects = false;
		Assert.That(_Find("srv", "sys"), Is.Null);
		Assert.That(_Node("srv", "public", "Tables", "customers"), Is.SameAs(customers));
		Assert.That(customers.IsExpanded, Is.True);

		_Tree.ShowSystemObjects = true;
		Assert.That(_Find("srv", "sys"), Is.Not.Null);
		Assert.That(_Node("srv").Nodes.Cast<TreeNode>().Select(m => m.Text), Is.EqualTo(new[] { "public", "sys" }));
		Assert.That(_Server().LoadCount, Is.EqualTo(1));
	}


	/// <summary>Tests that refreshing loads the children again and restores expanded nodes and the selection.</summary>
	[Test]
	public void Refresh_RestoresState()
	{
		_Expand("srv");
		_Expand("srv", "public");
		_Expand("srv", "public", "Tables");
		ICatalogItem customers = _Node("srv", "public", "Tables", "customers").Item;
		_Tree.SelectedNode = _Node("srv", "public", "Tables", "customers");

		_Wait(_Tree.RefreshItemAsync(_Server()));
		Assert.That(_WaitFor(() => (_Find("srv", "public", "Tables", "customers") is not null) && (_Tree.SelectedItem?.Name == "customers")), Is.True);

		Assert.That(_Server().LoadCount, Is.EqualTo(2));
		Assert.That(_Node("srv", "public").IsExpanded, Is.True);
		Assert.That(_Node("srv", "public", "Tables").IsExpanded, Is.True);
		Assert.That(_Tree.SelectedItem, Is.Not.SameAs(customers));
		Assert.That(_Tree.SelectedItem!.QualifiedName, Is.EqualTo("srv.public.customers"));

		_Expand("srv", "public", "Tables", "customers");
		_Tree.SelectedNode = _Node("srv", "public", "Tables", "customers", "id");
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.REFRESH), Is.True);
		_Wait(_Tree.ExecuteAsync(CatalogTreeCommand.REFRESH));
		Assert.That(_WaitFor(() => _Tree.SelectedItem?.Name == "id"), Is.True);
	}


	/// <summary>Tests that closing the provider empties the tree and opening it again restores the state.</summary>
	[Test]
	public void CloseAndOpen_RestoresState()
	{
		_Expand("srv");
		_Expand("srv", "public");
		_Expand("srv", "public", "Tables");
		_Tree.SelectedNode = _Node("srv", "public", "Tables", "orders");

		_Wait(_Provider.CloseAsync());
		Assert.That(_WaitFor(() => _Tree.Nodes.Count == 0), Is.True);
		Assert.That(_Tree.Catalog, Is.Null);

		_Wait(_Provider.OpenAsync());
		Assert.That(_WaitFor(() => _Tree.SelectedItem?.Name == "orders"), Is.True);
		Assert.That(_Tree.Catalog, Is.SameAs(_Provider.Catalog));
		Assert.That(_Node("srv", "public", "Tables").IsExpanded, Is.True);
	}


	/// <summary>Tests selecting an item and navigating by qualified name; the nodes on the path are loaded, a folder on the path
	///          that cannot be loaded is skipped.</summary>
	[Test]
	public void SelectAndNavigate()
	{
		Assert.That(_Wait(_Tree.NavigateAsync("srv.public.customers.id", CatalogKind.Column)), Is.True);
		Assert.That(_Tree.SelectedItem, Is.InstanceOf<IColumnItem>());
		Assert.That(_Tree.SelectedItem!.QualifiedName, Is.EqualTo("srv.public.customers.id"));
		Assert.That(_Node("srv", "public", "Tables").IsExpanded, Is.True);

		Assert.That(_Wait(_Tree.NavigateAsync("srv.public.nothing", CatalogKind.Table)), Is.False);

		ICatalogItem sys = _Node("srv", "sys").Item;
		Assert.That(_Wait(_Tree.SelectItemAsync(sys)), Is.True);
		Assert.That(_Tree.SelectedItem, Is.SameAs(sys));

		_Tree.ShowSystemObjects = false;
		Assert.That(_Wait(_Tree.SelectItemAsync(sys)), Is.False);
	}


	/// <summary>Tests the commands and the activation of items.</summary>
	[Test]
	public void Commands()
	{
		_Tree.SelectedNode = null;
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.OPEN), Is.False);
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.REFRESH), Is.True);

		_Expand("srv");
		_Expand("srv", "public");
		_Tree.SelectedNode = _Node("srv", "public", "Tables");
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.OPEN), Is.True);
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.COPY_NAME), Is.False);

		int activated = _Events.Count(m => m.StartsWith("activated"));
		_Wait(_Tree.ExecuteAsync(CatalogTreeCommand.OPEN));
		Assert.That(_WaitFor(() => _Node("srv", "public", "Tables").IsExpanded), Is.True);
		Assert.That(_Events.Count(m => m.StartsWith("activated")), Is.EqualTo(activated));

		_Expand("srv", "public", "Tables");
		_Tree.SelectedNode = _Node("srv", "public", "Tables", "customers");
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.OPEN), Is.True);
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.COPY_QUALIFIED_NAME), Is.True);

		_Wait(_Tree.ExecuteAsync(CatalogTreeCommand.OPEN));
		Assert.That(_Events.Last(), Is.EqualTo("activated customers"));

		_Wait(_Tree.ExecuteAsync(CatalogTreeCommand.COPY_QUALIFIED_NAME));
		Assert.That(Clipboard.GetText(), Is.EqualTo("srv.public.customers"));

		_Tree.Provider = null;
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.REFRESH), Is.False);
	}


	/// <summary>Tests executing actions: events, cancelling, errors and reloading the parent.</summary>
	[Test]
	public void Actions()
	{
		_Expand("srv");
		_Expand("srv", "public");
		_CatalogNode tables = _Expand("srv", "public", "Tables");
		TestCatalogItem folder = (TestCatalogItem) tables.Item;
		ICatalogItem orders = _Node("srv", "public", "Tables", "orders").Item;

		TestCatalogAction drop = new("drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT));
		List<string> log = new();
		bool cancel = false;

		_Tree.ActionExecuting += (s, e) =>
		{
			log.Add($"executing {e.Action.Key} {e.Sql} {e.Confirm}");
			e.Confirm = false;
			e.Cancel = cancel;
		};
		_Tree.ActionStarted += (s, e) => log.Add($"started {e.Action.Key} {e.Sql}");
		_Tree.ActionExecuted += (s, e) =>
		{
			log.Add($"executed {e.Action.Key} {e.Error?.Message}".TrimEnd());
			e.ShowError = false;
		};

		cancel = true;
		Assert.That(_Wait(_Tree.ExecuteActionAsync(drop, orders)), Is.False);
		Assert.That(drop.Count, Is.EqualTo(0));
		Assert.That(log, Is.EqualTo(new[] { "executing drop TEST DROP srv.public.orders True" }));

		cancel = false;
		log.Clear();
		Assert.That(_Wait(_Tree.ExecuteActionAsync(drop, orders)), Is.True);
		Assert.That(drop.Count, Is.EqualTo(1));
		Assert.That(log, Is.EqualTo(new[] { "executing drop TEST DROP srv.public.orders True", "started drop TEST DROP srv.public.orders",
											"executed drop" }));
		Assert.That(_WaitFor(() => tables.State == _CatalogNodeState.LOADED), Is.True);
		Assert.That(folder.LoadCount, Is.EqualTo(2));
		Assert.That(_Node("srv", "public", "Tables", "orders").Item, Is.Not.SameAs(orders));

		drop.Fail = new InvalidOperationException("Denied");
		log.Clear();
		Assert.That(_Wait(_Tree.ExecuteActionAsync(drop, _Node("srv", "public", "Tables", "orders").Item)), Is.False);
		Assert.That(log.Last(), Is.EqualTo("executed drop Denied"));
		Assert.That(folder.LoadCount, Is.EqualTo(2));
	}


	/// <summary>Tests the default context menu with the actions of the item and entries of the application.</summary>
	[Test]
	public void Menu()
	{
		_Expand("srv");
		_Expand("srv", "public");
		_Expand("srv", "public", "Tables");

		_CatalogNode customers = _Node("srv", "public", "Tables", "customers");
		((TestCatalogItem) customers.Item).ActionList = [new TestCatalogAction("drop", CatalogActionOption.CONFIRM),
														 new TestCatalogAction("analyze", CatalogActionOption.NONE)];
		_Tree.SelectedNode = customers;

		int opened = 0;
		_Tree.MenuOpening += (s, e) =>
		{
			opened++;
			e.Items.Insert(0, new ToolStripMenuItem("App first"));
			e.Items.Add(new ToolStripMenuItem("App entry"));
		};

		_Tree._PrepareMenu();
		_Tree._PrepareMenu();

		string[] texts = _Tree._DefaultMenu.Items.Cast<ToolStripItem>().Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text!).ToArray();
		Assert.That(opened, Is.EqualTo(2));
		Assert.That(texts.Count(m => m == "App entry"), Is.EqualTo(1));
		Assert.That(texts[0], Is.EqualTo("App first"));
		Assert.That(texts, Does.Not.Contain("Open"));
		Assert.That(texts, Does.Contain("Copy Qualified Name"));
		Assert.That(texts, Does.Contain("Test drop…"));
		Assert.That(texts, Does.Contain("Test analyze"));
		Assert.That(_Tree._DefaultMenu.Items.Cast<ToolStripItem>().Last().Text, Is.EqualTo("App entry"));

		_Tree.SelectedNode = null;
		_Tree._PrepareMenu();
		texts = _Tree._DefaultMenu.Items.Cast<ToolStripItem>().Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text!).ToArray();
		Assert.That(texts, Has.Length.EqualTo(3));
		Assert.That(texts[2], Is.EqualTo("App entry"));

		_Tree.SelectedNode = _Node("srv", "public", "Tables");
		_Tree._PrepareMenu();
		texts = _Tree._DefaultMenu.Items.Cast<ToolStripItem>().Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text!).ToArray();
		Assert.That(texts[1], Is.EqualTo("Close"));

		_Node("srv", "public", "Tables").Collapse();
		_Tree._PrepareMenu();
		texts = _Tree._DefaultMenu.Items.Cast<ToolStripItem>().Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text!).ToArray();
		Assert.That(texts[1], Is.EqualTo("Open"));
	}

	/// <summary>Tests the object menu items (also as items for a main menu): "New" and "Query" with their commands, other commands, actions, "Rename" and "Properties…".</summary>
	[Test]
	public void ObjectMenu()
	{
		_Expand("srv");
		_Expand("srv", "public");
		_Expand("srv", "public", "Tables");

		TestCatalogCommand table = new("table", CatalogCommandKind.NEW, 20, m => (m.Kind == CatalogKind.Table) || (m.Kind == CatalogKind.Folder));
		TestCatalogCommand index = new("index", CatalogCommandKind.NEW, 10, m => m.Kind == CatalogKind.Table);
		TestCatalogCommand export = new("export", CatalogCommandKind.EXPORT, 0, m => m.Kind == CatalogKind.Table);
		TestCatalogCommand props = new("props", CatalogCommandKind.PROPERTIES, 0, m => m.Kind == CatalogKind.Table);
		TestCatalogCommand select = new("select", CatalogCommandKind.QUERY, 0, m => m.Kind == CatalogKind.Table);
		ICatalogCommand[] all = [table, index, export, props, select];

		try
		{
			foreach(ICatalogCommand i in all) { CatalogCommands.Register(TestProviderDescriptor.KEY, i); }

			_CatalogNode customers = _Node("srv", "public", "Tables", "customers");
			((TestCatalogItem) customers.Item).ActionList = [new TestCatalogAction("drop", CatalogActionOption.CONFIRM)];
			_Tree.SelectedNode = customers;

			Assert.That(_Tree.GetCommands(), Is.EqualTo(new ICatalogCommand[] { index, table, props, export, select }));

			ToolStripItem[] items = _Tree.CreateObjectMenuItems();
			Assert.That(items.Select(m => (m is ToolStripSeparator) ? "|" : m.Text), Is.EqualTo(new[] { "New", "Query", "|", "Test export", "|", "Test drop…", "|", "Test props" }));
			Assert.That(((ToolStripMenuItem) items[0]).DropDownItems.Cast<ToolStripItem>().Select(m => m.Text), Is.EqualTo(new[] { "Test index", "Test table" }));
			Assert.That(((ToolStripMenuItem) items[1]).DropDownItems.Cast<ToolStripItem>().Select(m => m.Text), Is.EqualTo(new[] { "Test select" }));
			Assert.That(((ToolStripMenuItem) items[^1]).ShortcutKeyDisplayString, Is.EqualTo("Alt+Enter"));

			items = _Tree.CreateObjectMenuItems(_Node("srv", "public", "Tables").Item, true);
			Assert.That(items.Select(m => (m is ToolStripSeparator) ? "|" : m.Text), Is.EqualTo(new[] { "New", "Query", "|", "Rename", "|", "Properties…" }));
			Assert.That(items.Select(m => m.Enabled), Is.EqualTo(new[] { true, false, true, false, true, false }));

			_Tree.SelectedNode = null;
			Assert.That(_Tree.GetCommands(), Is.Empty);
			Assert.That(_Tree.CreateObjectMenuItems(), Is.Empty);
			Assert.That(_Tree.CreateObjectMenuItems(null, true).Where(m => m is not ToolStripSeparator).Select(m => m.Enabled), Is.EqualTo(new[] { false, false, false, false }));

			_Tree.SelectedNode = customers;
			_Tree._PrepareMenu();
			string[] texts = _Tree._DefaultMenu.Items.Cast<ToolStripItem>().Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text!).ToArray();
			Assert.That(texts, Does.Contain("New").And.Contain("Test export").And.Contain("Test props"));

			ToolStripItem[] menu = _Tree.CreateMenuItems();
			Assert.That(menu.Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text), Is.EqualTo(texts), "The items for a main menu are those of the context menu.");
			Assert.That(menu.Any(m => m.Owner is not null), Is.False);

			menu = _Tree.CreateMenuItems(true);
			Assert.That(menu.Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text), Is.EqualTo(texts[..^1].Append("Rename").Append(texts[^1])),
						"With placeholders, the disabled Rename is added.");
			Assert.That(menu.Single(m => m.Text == "Rename").Enabled, Is.False);

			_Tree.SelectedNode = null;
			menu = _Tree.CreateMenuItems(true);
			Assert.That(menu.Where(m => m.Available && (m is not ToolStripSeparator)).Select(m => m.Text), Is.EqualTo(new[] { "Refresh", "New", "Query", "Rename", "Properties…" }));
		}
		finally
		{
			foreach(ICatalogCommand i in all) { CatalogCommands.Unregister(TestProviderDescriptor.KEY, i.Key); }
		}
	}


	/// <summary>Tests executing commands: events, cancelling, errors and selecting the result.</summary>
	[Test]
	public void ExecuteCommand()
	{
		_Expand("srv");
		_Expand("srv", "public");
		_CatalogNode tables = _Expand("srv", "public", "Tables");
		TestCatalogItem folder = (TestCatalogItem) tables.Item;
		ICatalogItem customers = _Node("srv", "public", "Tables", "customers").Item;

		TestCatalogCommand command = new("new", CatalogCommandKind.NEW);
		List<string> log = new();
		bool cancel = false;

		_Tree.CommandExecuting += (s, e) =>
		{
			log.Add($"executing {e.Command.Key} {e.Item.Name}");
			e.Context.CopyToEditor = m => log.Add("copy " + m);
			e.Cancel = cancel;
		};
		_Tree.CommandExecuted += (s, e) =>
		{
			log.Add($"executed {e.Command.Key} {e.Result.Changed} {e.Error?.Message}".TrimEnd());
			e.ShowError = false;
		};

		cancel = true;
		Assert.That(_Wait(_Tree.ExecuteCommandAsync(command, customers)), Is.False);
		Assert.That(command.Count, Is.EqualTo(0));

		cancel = false;
		log.Clear();
		Assert.That(_Wait(_Tree.ExecuteCommandAsync(command, customers)), Is.False);
		Assert.That(command.Count, Is.EqualTo(1));
		Assert.That(command.LastContext!.Item, Is.SameAs(customers));
		command.LastContext.CopyToEditor!("x");
		Assert.That(log, Is.EqualTo(new[] { "executing new customers", "executed new False", "copy x" }));
		Assert.That(folder.LoadCount, Is.EqualTo(1));

		command.Result = new(true, folder, CatalogKind.Table, "orders");
		Assert.That(_Wait(_Tree.ExecuteCommandAsync(command, customers)), Is.True);
		Assert.That(_WaitFor(() => _Tree.SelectedItem?.Name == "orders"), Is.True);
		Assert.That(_Node("srv", "public", "Tables").Item, Is.Not.SameAs(folder));

		command.Fail = new InvalidOperationException("Denied");
		log.Clear();
		Assert.That(_Wait(_Tree.ExecuteCommandAsync(command, _Tree.SelectedItem)), Is.False);
		Assert.That(log.Last(), Is.EqualTo("executed new False Denied"));

		Assert.That(_Wait(_Tree.RenameAsync(_Tree.SelectedItem!, "other")), Is.False);
		Assert.That(_Tree.CanExecute(CatalogTreeCommand.RENAME), Is.False);
	}
}
