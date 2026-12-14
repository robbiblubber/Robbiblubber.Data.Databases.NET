namespace Robbiblubber.Data.Databases.UnitTests;

using System.Diagnostics;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.H2;
using Robbiblubber.Data.Databases.H2.Controls;
using Robbiblubber.Data.Databases.Remote;



/// <summary>This class tests the H2 object editors and their commands against an in-memory H2 database.</summary>
/// <remarks>The tests need Java 21 or later on the path, <c>rqhost.jar</c> and the H2 driver as <c>drivers/h2.jar</c> (or <c>drivers/h2-&lt;version&gt;.jar</c>) in the output
///          directory; otherwise they are ignored.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public partial class H2ObjectEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if Java is available, NULL if not checked yet.</summary>
	private static bool? _JavaAvailable = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL if none is open.</summary>
	private H2Provider? _Provider = null;

	/// <summary>Profile file of the test.</summary>
	private string _ProfileFile = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Ignores the test if Java, the host or the H2 driver is missing.</summary>
	private static void _RequireH2()
	{
		if(!File.Exists(JdbcProviderBase.DefaultHostJar)) { Assert.Ignore("rqhost.jar is not in the output directory: " + JdbcProviderBase.DefaultHostJar); }

		// the host loads every jar of the drivers directory, so the jar can keep its version in the name (h2-2.3.232.jar)
		string drivers = Path.Combine(Path.GetDirectoryName(JdbcProviderBase.DefaultHostJar)!, JdbcProviderBase.DRIVERS_DIRECTORY);
		if((!Directory.Exists(drivers)) || (Directory.GetFiles(drivers, "h2*.jar").Length == 0))
		{
			Assert.Ignore("The H2 driver (" + H2Provider.DRIVER_JAR + " or h2-<version>.jar) is not in the output directory: " + drivers);
		}

		if(_JavaAvailable is null)
		{
			try
			{
				using Process p = Process.Start(new ProcessStartInfo("java", "-version") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false })!;
				p.WaitForExit(20000);
				_JavaAvailable = (p.HasExited && (p.ExitCode == 0));
			}
			catch(Exception) { _JavaAvailable = false; }
		}
		if(_JavaAvailable != true) { Assert.Ignore("Java is not on the path."); }
	}


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(60);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}
		task.GetAwaiter().GetResult();
		for(int i = 0; i < 3; i++) { Application.DoEvents(); }
	}


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		_Wait((Task) task);
		return task.Result;
	}


	/// <summary>Gets a child item by its name or display name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).First(m => (m.Name == name) || (m.DisplayName == name));
	}


	/// <summary>Gets the keys of the commands of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Command kind.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == kind).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens an in-memory database with a schema <c>SHOP</c>, two tables and a view.</summary>
	/// <returns>Returns the schema item.</returns>
	private H2SchemaItem _Open()
	{
		_RequireH2();

		_Provider = new() { Mode = H2ConnectionMode.MEMORY, Database = "e" + Guid.NewGuid().ToString("N")[..12] };
		_Wait(_Provider.OpenAsync());
		_Wait(((CatalogBase) _Provider.Catalog).ExecuteScriptAsync([
			"CREATE SCHEMA SHOP",
			"CREATE TABLE SHOP.CUSTOMER (ID INT PRIMARY KEY, NAME VARCHAR(50) NOT NULL, CITY VARCHAR(50))",
			"CREATE TABLE SHOP.PURCHASE (ID INT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, CUSTOMER_ID INT, AMOUNT DECIMAL(10, 2), " +
			"CONSTRAINT FK_CUSTOMER FOREIGN KEY (CUSTOMER_ID) REFERENCES SHOP.CUSTOMER (ID))",
			"CREATE VIEW SHOP.CUSTOMER_NAMES AS SELECT ID, NAME FROM SHOP.CUSTOMER",
			"INSERT INTO SHOP.CUSTOMER (ID, NAME) VALUES (1, 'Ann'), (2, 'Bob')"
		]));
		_Provider.Catalog.Invalidate();

		ICatalogItem server = _Provider.Catalog.Items[0];
		return (H2SchemaItem) _Child(server, "SHOP");
	}


	/// <summary>Gets the definition of a table.</summary>
	/// <param name="name">Table name.</param>
	/// <returns>Returns the definition.</returns>
	private H2TableDefinition _Table(string name)
	{
		H2TableDefinition? rval = _Wait(H2TableDefinition.LoadAsync(_Provider!.Catalog, "SHOP", name));
		Assert.That(rval, Is.Not.Null, name);
		return rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers and discovers the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new JdbcProviderDescriptor());
		DbProviders.Register(new H2ProviderDescriptor());
		CatalogCommands.Discover(typeof(H2Visuals).Assembly);
	}


	/// <summary>Gives the test a profile file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + Guid.NewGuid().ToString("N")[..12] + ".profiles");
		_RemoteProfile._FileName = _ProfileFile;
		_RemoteProfile._Reset();
	}


	/// <summary>Closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		try
		{
			if(_Provider is not null) { _Wait(_Provider.DisposeAsync().AsTask()); }
		}
		finally
		{
			_Provider = null;
			_RemoteProfile._FileName = null;
			_RemoteProfile._Reset();
			if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which commands the items offer.</summary>
	[Test]
	public void Commands_Availability()
	{
		H2SchemaItem schema = _Open();
		ICatalogItem server = schema.Parent!;
		ICatalogItem tables = _Child(schema, "Tables");
		ICatalogItem customer = _Child(tables, "CUSTOMER");
		ICatalogItem view = _Child(_Child(schema, "Views"), "CUSTOMER_NAMES");

		Assert.That(_Keys(server, CatalogCommandKind.NEW), Does.Contain("new.schema"));
		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.table", "new.view", "new.sequence", "new.function", "new.domain" }));
		Assert.That(_Keys(schema, CatalogCommandKind.PROPERTIES), Does.Contain("properties.schema"));
		Assert.That(_Keys(tables, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.table" }));
		Assert.That(_Keys(_Child(schema, "Sequences"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.sequence" }));
		Assert.That(_Keys(_Child(schema, "Procedures"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.function" }));
		Assert.That(_Keys(customer, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.column", "new.index", "new.trigger", "new.unique", "new.check", "new.foreignkey" }));
		Assert.That(_Keys(customer, CatalogCommandKind.PROPERTIES), Does.Contain("properties.table"));
		Assert.That(_Keys(_Child(customer, "Columns"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column" }));
		Assert.That(_Keys(_Child(_Child(customer, "Columns"), "NAME"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.column"));
		Assert.That(_Keys(_Child(customer, "Indexes"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.index" }));
		Assert.That(_Keys(view, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.trigger" }));
		Assert.That(_Keys(view, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.view" }));

		H2SchemaItem system = (H2SchemaItem) _Child(server, "INFORMATION_SCHEMA");
		Assert.That(_Keys(system, CatalogCommandKind.NEW), Is.Empty);
	}


	/// <summary>Tests creating a table with the editor: the default identity column, a new column and MEMORY storage.</summary>
	[Test]
	public void TableEditor_New()
	{
		H2SchemaItem schema = _Open();
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Tables");
		CatalogCommandContext context = new(folder, null);

		using _TableEditor editor = new(schema.Catalog, "SHOP", folder, ["CUSTOMER", "PURCHASE"], null, context: context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text, editor._StorageBox.Text, editor._StorageBox.Enabled), Is.EqualTo(("New Table", "NEW_TABLE", "CACHED", true)));
		Assert.That(editor._ColumnsGrid.Rows.Count, Is.EqualTo(1));

		editor._AddColumnForTest("TITLE", "VARCHAR(20)");
		Assert.That((editor._CanMoveForTest(1, -1), editor._CanMoveForTest(1, 1)), Is.EqualTo((true, false)));
		editor._MoveColumnForTest(1, -1);
		Assert.That(editor._Definition.Columns.Select(m => m.Name), Is.EqualTo(new[] { "TITLE", "ID" }));

		editor._StorageBox.SelectedItem = H2TableDefinition.MEMORY;
		Assert.That(editor.GetStatements()[0], Does.StartWith("CREATE MEMORY TABLE SHOP.NEW_TABLE"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That((editor._StorageBox.Enabled, editor.GetResult().SelectName), Is.EqualTo((false, "NEW_TABLE")));

		H2TableDefinition loaded = _Table("NEW_TABLE");
		Assert.That((loaded.StorageType, loaded.Columns[0].Name, loaded.PrimaryKey.Single()), Is.EqualTo((H2TableDefinition.MEMORY, "TITLE", "ID")));
	}


	/// <summary>Tests changing a table: new columns can be moved, existing columns cannot; renaming a column.</summary>
	[Test]
	public void TableEditor_Change()
	{
		H2SchemaItem schema = _Open();
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Tables");
		CatalogCommandContext context = new(folder, null);

		using _TableEditor editor = new(schema.Catalog, "SHOP", folder, ["CUSTOMER", "PURCHASE"], _Table("CUSTOMER"), column: "NAME", context: context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._StorageBox.Enabled, editor.IsReadOnly), Is.EqualTo(("Table Properties: CUSTOMER", false, false)));
		Assert.That(editor._SelectedRow?.Index, Is.EqualTo(1));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That((editor._CanMoveForTest(0, 1), editor._CanMoveForTest(1, -1)), Is.EqualTo((false, false)));

		DataGridViewRow row = editor._AddColumnForTest("NOTE", "VARCHAR(100)");
		Assert.That(row.Index, Is.EqualTo(3));
		editor._MoveColumnForTest(3, -1);
		editor._MoveColumnForTest(2, -1);
		Assert.That(editor._Definition.Columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "NOTE", "NAME", "CITY" }));
		Assert.That(editor.Error, Is.Null);

		editor._ColumnsGrid.Rows[3].Cells[0].Value = "TOWN";
		Assert.That(editor.GetStatements(), Has.Some.Contains("RENAME TO TOWN").And.Some.Contains("ADD COLUMN NOTE"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Table("CUSTOMER").Columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "NOTE", "NAME", "TOWN" }));

		editor._AddConstraintForTest(new H2UniqueConstraint(["NAME"], "UQ_NAME"));
		editor._AddConstraintForTest(new H2CheckConstraint("ID > 0", "CK_ID"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		H2TableDefinition loaded = _Table("CUSTOMER");
		Assert.That((loaded.Uniques.Single().Name, loaded.Checks.Single().Name), Is.EqualTo(("UQ_NAME", "CK_ID")));
		Assert.That(editor._ConstraintsGrid.Rows.Count, Is.EqualTo(2));
	}


	/// <summary>Tests the shortcut New › Foreign Key…: the editor adds a foreign key and selects it.</summary>
	[Test]
	public void TableEditor_NewForeignKey()
	{
		H2SchemaItem schema = _Open();
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Tables");
		CatalogCommandContext context = new(folder, null);

		using _TableEditor editor = new(schema.Catalog, "SHOP", folder, ["CUSTOMER", "PURCHASE"], _Table("PURCHASE"), newConstraint: CatalogConstraintType.FOREIGN_KEY, context: context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That(editor._KeysGrid.Rows.Count, Is.EqualTo(2));
		Assert.That(editor.Error, Is.EqualTo("A foreign key needs columns."));

		H2ForeignKey key = (H2ForeignKey) editor._SelectedRow!.Tag!;
		editor._SelectedRow.Cells[1].Value = "ID";
		editor._SelectedRow.Cells[2].Value = "CUSTOMER";
		Assert.That((key.Columns.Single(), key.Table), Is.EqualTo(("ID", "CUSTOMER")));
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("ALTER TABLE SHOP.PURCHASE ADD FOREIGN KEY (ID) REFERENCES SHOP.CUSTOMER"));
	}


	/// <summary>Tests creating and changing a sequence.</summary>
	[Test]
	public void SequenceEditor_NewAndChange()
	{
		H2SchemaItem schema = _Open();
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Sequences");
		CatalogCommandContext context = new(folder, null);

		using _SequenceEditor editor = new(schema.Catalog, "SHOP", folder, [], null);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text, editor._TypeBox.Text), Is.EqualTo(("New Sequence", "NEW_SEQUENCE", "BIGINT")));

		editor._IncrementBox.Text = "x";
		Assert.That(editor.Error, Is.EqualTo("Increment is no whole number."));
		Assert.That(dialog._CanAccept, Is.False);
		editor._IncrementBox.Text = "5";
		editor._TypeBox.SelectedItem = "INTEGER";
		Assert.That(editor.GetStatements().Single(), Does.StartWith("CREATE SEQUENCE SHOP.NEW_SEQUENCE AS INTEGER").And.Contain("INCREMENT BY 5"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That((editor._NameBox.ReadOnly, editor._TypeBox.Enabled), Is.EqualTo((true, false)));
	}


	/// <summary>Tests restarting an existing sequence.</summary>
	[Test]
	public void SequenceEditor_Restart()
	{
		H2SchemaItem schema = _Open();
		_Wait(((CatalogBase) schema.Catalog).ExecuteScriptAsync(["CREATE SEQUENCE SHOP.S1"]));
		H2SequenceDefinition original = _Wait(H2SequenceDefinition.LoadAsync(schema.Catalog, "SHOP", "S1"))!;
		CatalogCommandContext context = new(schema, null);

		using _SequenceEditor editor = new(schema.Catalog, "SHOP", null, [], original);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor._NextValueBox.Text, editor._RestartBox.Text), Is.EqualTo(("1", string.Empty)));

		editor._RestartBox.Text = "100";
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("ALTER SEQUENCE SHOP.S1 RESTART WITH 100"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That((editor._NextValueBox.Text, editor._RestartBox.Text), Is.EqualTo(("100", string.Empty)));
	}


	/// <summary>Tests creating an index and renaming it.</summary>
	[Test]
	public void IndexEditor_NewAndRename()
	{
		H2SchemaItem schema = _Open();
		H2TableItem table = (H2TableItem) _Child(_Child(schema, "Tables"), "CUSTOMER");
		CatalogFolder folder = (CatalogFolder) _Child(table, "Indexes");
		CatalogCommandContext context = new(folder, null);

		using _IndexEditor editor = new(schema.Catalog, "SHOP", "CUSTOMER", ["ID", "NAME", "CITY"], folder, [], null);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text), Is.EqualTo(("New Index on CUSTOMER", "IDX_CUSTOMER")));
		Assert.That(editor.Error, Is.EqualTo("The index needs at least one column."));

		editor._AddColumnForTest("NAME", true);
		editor._AddColumnForTest("CITY");
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("CREATE INDEX SHOP.IDX_CUSTOMER ON SHOP.CUSTOMER (NAME DESC, CITY)"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);

		editor._NameBox.Text = "IDX_NAME";
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("ALTER INDEX SHOP.IDX_CUSTOMER RENAME TO IDX_NAME"));
		editor._UniqueBox.Checked = true;
		Assert.That(editor.GetStatements()[0], Is.EqualTo("DROP INDEX SHOP.IDX_CUSTOMER"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Wait(H2IndexDefinition.LoadAsync(schema.Catalog, "SHOP", "IDX_NAME"))!.IsUnique, Is.True);
	}


	/// <summary>Tests creating a view and replacing its query.</summary>
	[Test]
	public void ViewEditor_NewAndReplace()
	{
		H2SchemaItem schema = _Open();
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Views");
		CatalogCommandContext context = new(folder, null);

		using _ViewEditor editor = new(schema.Catalog, "SHOP", folder, ["CUSTOMER_NAMES"], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text, editor.Error), Is.EqualTo(("New View", "NEW_VIEW", "The view needs a query.")));

		editor._QueryBox.Text = "SELECT ID, CITY FROM SHOP.CUSTOMER";
		Assert.That(editor.GetStatements().Single(), Does.StartWith("CREATE VIEW SHOP.NEW_VIEW AS"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor._ColumnsBox.Text, Is.EqualTo("ID, CITY"));

		editor._ColumnsBox.Text = "CUSTOMER_ID, CITY";
		Assert.That(editor.GetStatements().Single(), Does.StartWith("CREATE OR REPLACE VIEW SHOP.NEW_VIEW(CUSTOMER_ID, CITY) AS"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Wait(H2ViewDefinition.LoadAsync(schema.Catalog, "SHOP", "NEW_VIEW"))!.Columns, Is.EqualTo(new[] { "CUSTOMER_ID", "CITY" }));
	}


	/// <summary>Tests creating a domain; the base type is fixed afterwards.</summary>
	[Test]
	public void DomainEditor_New()
	{
		H2SchemaItem schema = _Open();
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Domains");
		CatalogCommandContext context = new(folder, null);

		using _DomainEditor editor = new(schema.Catalog, "SHOP", folder, [], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text, editor._TypeBox.Text), Is.EqualTo(("New Domain", "NEW_DOMAIN", "INTEGER")));

		editor._DefaultBox.Text = "1";
		editor._Definition.Checks.Add(new H2CheckConstraint("VALUE > 0", "CK_POSITIVE"));
		Assert.That(editor.GetStatements()[0], Does.StartWith("CREATE DOMAIN SHOP.NEW_DOMAIN AS INTEGER"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That((editor._TypeBox.Enabled, editor._ConstraintsGrid.Rows.Count), Is.EqualTo((false, 1)));
		Assert.That(editor.GetStatements(), Is.Empty);
	}


	/// <summary>Tests creating a schema; the owner is fixed afterwards.</summary>
	[Test]
	public void SchemaEditor_New()
	{
		H2SchemaItem schema = _Open();
		ICatalogItem server = schema.Parent!;
		CatalogCommandContext context = new(server, null);

		using _SchemaEditor editor = new(schema.Catalog, server, ["PUBLIC", "SHOP", "INFORMATION_SCHEMA"], null);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text, editor._OwnerBox.ReadOnly), Is.EqualTo(("New Schema", "NEW_SCHEMA", false)));
		editor._CommentBox.Text = "Test";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE SCHEMA NEW_SCHEMA", "COMMENT ON SCHEMA NEW_SCHEMA IS 'Test'" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor._OwnerBox.ReadOnly, Is.True);

		editor._OwnerBox.Text = "SOMEONE";
		Assert.That(editor.Error, Is.EqualTo("H2 cannot change the owner of a schema."));
	}


	/// <summary>Tests the checks of the trigger editor; trigger source is refused, a class is accepted.</summary>
	[Test]
	public void TriggerEditor_Checks()
	{
		H2SchemaItem schema = _Open();
		CatalogCommandContext context = new(schema, null);

		using _TriggerEditor editor = new(schema.Catalog, "SHOP", "CUSTOMER", null, [], null);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text, editor._TimingBox.Text), Is.EqualTo(("New Trigger on CUSTOMER", "TRG_CUSTOMER", "BEFORE")));
		Assert.That(editor.Error, Is.EqualTo("The trigger needs a Java class or Java source."));

		editor._SourceBox.Text = "org.h2.api.Trigger create() { return null; }";
		Assert.That(editor.Error, Does.StartWith("H2 cannot compile Java source of triggers"));
		editor._SourceBox.Text = string.Empty;
		editor._ClassBox.Text = "com.example.AuditTrigger";
		editor._QueueBox.Text = "x";
		Assert.That(editor.Error, Is.EqualTo("The queue size is no whole number."));
		editor._QueueBox.Text = string.Empty;
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("CREATE TRIGGER SHOP.TRG_CUSTOMER BEFORE INSERT ON SHOP.CUSTOMER FOR EACH ROW CALL 'com.example.AuditTrigger'"));
	}


	/// <summary>Tests creating a function for a Java method and changing it.</summary>
	[Test]
	public void RoutineEditor_NewAndChange()
	{
		H2SchemaItem schema = _Open();
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Functions");
		CatalogCommandContext context = new(folder, null);

		using _RoutineEditor editor = new(schema.Catalog, "SHOP", folder, [], null);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text), Is.EqualTo(("New Function", "NEW_FUNCTION")));

		editor._NameBox.Text = "CUBE_ROOT";
		editor._MethodBox.Text = "cbrt";
		Assert.That(editor.Error, Does.StartWith("The Java method needs its class"));
		editor._MethodBox.Text = "java.lang.Math.cbrt";
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("CREATE ALIAS SHOP.CUBE_ROOT FOR 'java.lang.Math.cbrt'"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("CUBE_ROOT"));

		editor._DeterministicBox.Checked = true;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "DROP ALIAS SHOP.CUBE_ROOT", "CREATE ALIAS SHOP.CUBE_ROOT DETERMINISTIC FOR 'java.lang.Math.cbrt'" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Wait(H2RoutineDefinition.LoadAsync(schema.Catalog, "SHOP", "CUBE_ROOT"))!.IsDeterministic, Is.True);
	}
}
