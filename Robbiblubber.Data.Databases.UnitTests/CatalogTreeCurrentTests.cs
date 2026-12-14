namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class tests how <see cref="CatalogTreeView"/> shows current items (<see cref="CatalogItemFlag.CURRENT"/>): bold
///          and with <see cref="CatalogImages.OVERLAY_CURRENT"/>.</summary>
/// <remarks>The catalog of the tests is: <c>srv</c> (server) with the databases <c>a</c> and <c>b</c>, the current one is
///          <see cref="_Current"/>, the other one is loaded on demand; and the database <c>fixed</c> without flags, which cannot
///          be current. The server also has the schemas <c>public</c> (current, with the flag <see cref="CatalogItemFlag.CURRENT"/>),
///          <c>sales</c> and <c>Sales</c>.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class CatalogTreeCurrentTests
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

	/// <summary>Name of the current database.</summary>
	private string _Current = "a";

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


	/// <summary>Opens the provider, shows the tree and expands the server.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Current = "a";
		_Context = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

		_Provider = new() { CatalogFactory = m => new TestCatalog(m, _Build) };

		_Form = new() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), Size = new(400, 600), ShowInTaskbar = false };
		_Tree = new() { Dock = DockStyle.Fill };
		_Form.Controls.Add(_Tree);
		_Form.Show();

		_Wait(_Provider.OpenAsync());
		_Tree.Provider = _Provider;
		_Pump();

		Assert.That(_WaitFor(() => _Find("srv") is not null), Is.True);
		_CatalogNode server = _Find("srv")!;
		server.Expand();
		Assert.That(_WaitFor(() => server.State == _CatalogNodeState.LOADED), Is.True);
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


	/// <summary>Determines if a node is shown in bold.</summary>
	/// <param name="node">Node, NULL if it is not shown.</param>
	/// <returns>Returns TRUE if the node is shown in bold, otherwise FALSE.</returns>
	private static bool _IsBold(_CatalogNode? node)
	{
		return ((node?.NodeFont is not null) && node.NodeFont.Bold);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the root items of the test catalog.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the root items.</returns>
	private IReadOnlyList<ICatalogItem> _Build(TestCatalog catalog)
	{
		return [new TestCatalogItem(catalog, null, "srv", CatalogKind.Server, m =>
			   [
				   new TestCatalogItem(catalog, m, "a", CatalogKind.Database, null, _Flags("a")),
				   new TestCatalogItem(catalog, m, "b", CatalogKind.Database, null, _Flags("b")),
				   new TestCatalogItem(catalog, m, "fixed", CatalogKind.Database, null),
				   new TestCatalogItem(catalog, m, "public", CatalogKind.Schema, null, CatalogItemFlag.CURRENT),
				   new TestCatalogItem(catalog, m, "sales", CatalogKind.Schema, null),
				   new TestCatalogItem(catalog, m, "Sales", CatalogKind.Schema, null)
			   ])];
	}


	/// <summary>Gets the flags of a test database.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the flags.</returns>
	private CatalogItemFlag _Flags(string name)
	{
		return ((name == _Current) ? CatalogItemFlag.CURRENT : CatalogItemFlag.ON_DEMAND);
	}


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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the current database is shown in bold and has a tool tip line.</summary>
	[Test]
	public void Current_Bold()
	{
		_CatalogNode a = _Find("srv", "a")!, b = _Find("srv", "b")!;

		Assert.That(_IsBold(a), Is.True);
		Assert.That(a.NodeFont!.FontFamily.Name, Is.EqualTo(_Tree.Font.FontFamily.Name));
		Assert.That(a.NodeFont.Size, Is.EqualTo(_Tree.Font.Size));
		Assert.That(b.NodeFont, Is.Null, "Other databases use the font of the tree.");
		Assert.That(_IsBold(_Find("srv")), Is.False);

		Assert.That(a.ToolTipText.Split(Environment.NewLine), Has.Length.EqualTo(2), "The second line says it is the current database.");
		Assert.That(b.ToolTipText.Split(Environment.NewLine), Has.Length.EqualTo(1));
	}


	/// <summary>Tests the overlay of current items.</summary>
	[Test]
	public void Current_Overlay()
	{
		Assert.That(CatalogImages._GetOverlay(CatalogItemFlag.CURRENT), Is.EqualTo(CatalogImages.OVERLAY_CURRENT));
		Assert.That(CatalogImages._GetOverlay(CatalogItemFlag.CURRENT | CatalogItemFlag.SYSTEM),
					Is.EqualTo(CatalogImages.OVERLAY_CURRENT));
		Assert.That(CatalogImages._GetOverlay(CatalogItemFlag.CURRENT | CatalogItemFlag.INVALID),
					Is.EqualTo(CatalogImages.OVERLAY_INVALID));
		Assert.That(CatalogImages._GetOverlay(CatalogItemFlag.ON_DEMAND), Is.Null);

		foreach(bool i in new[] { false, true })
		{
			using Bitmap overlay = CatalogImages.CreateImage(CatalogImages.NO_ICON, 16, i, CatalogImages.OVERLAY_CURRENT);
			Assert.That(overlay.GetPixel(12, 12).A, Is.GreaterThan(0), "The overlay image is embedded.");
		}

		_CatalogNode a = _Find("srv", "a")!, b = _Find("srv", "b")!;
		Assert.That(a.ImageKey, Is.Not.EqualTo(b.ImageKey));
	}


	/// <summary>Tests that the bold node and the overlay move when the current database changes and the explorer is
	///          refreshed.</summary>
	[Test]
	public void Switch_MovesBold()
	{
		string current = _Find("srv", "a")!.ImageKey, other = _Find("srv", "b")!.ImageKey;

		_Current = "b";
		_Wait(_Tree.RefreshItemAsync(_Provider.Catalog.Items[0]));

		Assert.That(_WaitFor(() => _IsBold(_Find("srv", "b")) && (_Find("srv", "a") is not null)), Is.True);
		Assert.That(_IsBold(_Find("srv", "a")), Is.False);
		Assert.That(_Find("srv", "a")!.NodeFont, Is.Null);
		Assert.That(_Find("srv", "b")!.ImageKey, Is.EqualTo(current), "The overlay moves with the current database.");
		Assert.That(_Find("srv", "a")!.ImageKey, Is.EqualTo(other));
	}


	/// <summary>Tests that the bold font follows the font of the tree.</summary>
	[Test]
	public void FontChange_FollowsTree()
	{
		Font old = _Find("srv", "a")!.NodeFont!;
		using Font big = new(_Tree.Font.FontFamily, 14f);

		_Tree.Font = big;
		_Pump();

		Font current = _Find("srv", "a")!.NodeFont!;
		Assert.That(current, Is.Not.SameAs(old));
		Assert.That(current.Bold, Is.True);
		Assert.That(current.Size, Is.EqualTo(14f));
		Assert.That(_Find("srv", "b")!.NodeFont, Is.Null);

		_Tree.ResetFont();
		_Pump();
		Assert.That(_Find("srv", "a")!.NodeFont!.Size, Is.EqualTo(_Tree.Font.Size));
	}


	/// <summary>Tests that <see cref="CatalogTreeView.CurrentDatabase"/> overrides the flags, for example after <c>USE</c> in the
	///          active tab.</summary>
	[Test]
	public void CurrentDatabase_Overrides()
	{
		string current = _Find("srv", "a")!.ImageKey, other = _Find("srv", "b")!.ImageKey;

		_Tree.CurrentDatabase = "B";
		Assert.That(_IsBold(_Find("srv", "b")), Is.True, "The name is compared ignoring case.");
		Assert.That(_IsBold(_Find("srv", "a")), Is.False, "The flag of the item does not decide any more.");
		Assert.That(_Find("srv", "b")!.ImageKey, Is.EqualTo(current));
		Assert.That(_Find("srv", "a")!.ImageKey, Is.EqualTo(other));
		Assert.That(_Find("srv", "b")!.ToolTipText.Split(Environment.NewLine), Has.Length.EqualTo(2));
		Assert.That(_Find("srv", "a")!.ToolTipText.Split(Environment.NewLine), Has.Length.EqualTo(1));

		_Tree.CurrentDatabase = "unknown";
		Assert.That(_IsBold(_Find("srv", "a")) || _IsBold(_Find("srv", "b")), Is.False);

		_Tree.CurrentDatabase = string.Empty;
		Assert.That(_Tree.CurrentDatabase, Is.Null);
		Assert.That(_IsBold(_Find("srv", "a")), Is.True, "Without a name the flags decide again.");
		Assert.That(_Find("srv", "a")!.ImageKey, Is.EqualTo(current));
	}


	/// <summary>Tests that <see cref="CatalogTreeView.CurrentDatabase"/> only marks databases that can be current.</summary>
	[Test]
	public void CurrentDatabase_OnlyCandidates()
	{
		_Tree.CurrentDatabase = "fixed";

		Assert.That(_IsBold(_Find("srv", "fixed")), Is.False, "Without CURRENT or ON_DEMAND the database cannot be current.");
		Assert.That(_IsBold(_Find("srv", "a")), Is.False);
		Assert.That(_IsBold(_Find("srv")), Is.False);
	}


	/// <summary>Tests that <see cref="CatalogTreeView.CurrentDatabase"/> applies to nodes created after it was set.</summary>
	[Test]
	public void CurrentDatabase_Refresh()
	{
		_Tree.CurrentDatabase = "b";
		_Wait(_Tree.RefreshItemAsync(_Provider.Catalog.Items[0]));

		Assert.That(_WaitFor(() => _IsBold(_Find("srv", "b")) && (_Find("srv", "a") is not null)), Is.True);
		Assert.That(_IsBold(_Find("srv", "a")), Is.False);
	}


	/// <summary>Tests that a schema with the flag <see cref="CatalogItemFlag.CURRENT"/> is shown as current schema.</summary>
	[Test]
	public void CurrentSchema_Flag()
	{
		_CatalogNode schema = _Find("srv", "public")!;

		Assert.That(_IsBold(schema), Is.True);
		Assert.That(_IsBold(_Find("srv", "sales")), Is.False);
		Assert.That(schema.ToolTipText.Split(Environment.NewLine), Has.Length.EqualTo(2));
		Assert.That(schema.ToolTipText.Split(Environment.NewLine)[1], Is.EqualTo("Current schema"));
		Assert.That(_Find("srv", "a")!.ToolTipText.Split(Environment.NewLine)[1], Is.EqualTo("Current database"));
		Assert.That(schema.ImageKey, Is.Not.EqualTo(_Find("srv", "sales")!.ImageKey));
	}


	/// <summary>Tests that <see cref="CatalogTreeView.CurrentSchema"/> overrides the flags of schemas, for example after
	///          <c>SET search_path</c> in the active tab, and compares the case.</summary>
	[Test]
	public void CurrentSchema_Overrides()
	{
		string current = _Find("srv", "public")!.ImageKey, other = _Find("srv", "sales")!.ImageKey;

		_Tree.CurrentSchema = "sales";
		Assert.That(_IsBold(_Find("srv", "sales")), Is.True);
		Assert.That(_IsBold(_Find("srv", "Sales")), Is.False, "The name is compared with its case.");
		Assert.That(_IsBold(_Find("srv", "public")), Is.False, "The flag of the schema does not decide any more.");
		Assert.That(_Find("srv", "sales")!.ImageKey, Is.EqualTo(current));
		Assert.That(_Find("srv", "public")!.ImageKey, Is.EqualTo(other));
		Assert.That(_IsBold(_Find("srv", "a")), Is.True, "The current database is not affected.");

		_Tree.CurrentSchema = "unknown";
		Assert.That(_IsBold(_Find("srv", "public")) || _IsBold(_Find("srv", "sales")) || _IsBold(_Find("srv", "Sales")), Is.False);

		_Tree.CurrentSchema = string.Empty;
		Assert.That(_Tree.CurrentSchema, Is.Null);
		Assert.That(_IsBold(_Find("srv", "public")), Is.True, "Without a name the flags decide again.");
	}


	/// <summary>Tests that <see cref="CatalogTreeView.CurrentDatabase"/> does not change the current schema and the other way
	///          round, and that the current schema applies to nodes created after it was set.</summary>
	[Test]
	public void CurrentSchema_Independent()
	{
		_Tree.CurrentDatabase = "b";
		Assert.That(_IsBold(_Find("srv", "public")), Is.True);

		_Tree.CurrentSchema = "Sales";
		Assert.That(_IsBold(_Find("srv", "b")), Is.True);
		Assert.That(_IsBold(_Find("srv", "Sales")), Is.True);

		_Wait(_Tree.RefreshItemAsync(_Provider.Catalog.Items[0]));
		Assert.That(_WaitFor(() => _IsBold(_Find("srv", "Sales")) && (_Find("srv", "public") is not null)), Is.True);
		Assert.That(_IsBold(_Find("srv", "public")), Is.False);
	}
}
