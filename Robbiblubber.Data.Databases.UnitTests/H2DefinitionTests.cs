namespace Robbiblubber.Data.Databases.UnitTests;

using System.Diagnostics;

using Robbiblubber.Data.Databases.H2;
using Robbiblubber.Data.Databases.Remote;



/// <summary>This class tests the definitions of the H2 designers (<see cref="H2TableDefinition"/> and the others): reading them,
///          checking them and the statements that make the changes, against an in-memory H2 database.</summary>
/// <remarks>The tests need Java 21 or later on the path, <c>rqhost.jar</c> and the H2 driver as <c>drivers/h2.jar</c> (or <c>drivers/h2-&lt;version&gt;.jar</c>) in the output
///          directory; otherwise they are ignored.</remarks>
[NonParallelizable]
public class H2DefinitionTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if Java is available, NULL if not checked yet.</summary>
	private static bool? _JavaAvailable = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Providers opened by the test.</summary>
	private readonly List<IDbProvider> _Providers = [];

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


	/// <summary>Executes statements on the catalog connection.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns a task.</returns>
	private static Task _ApplyAsync(IDbProvider provider, IEnumerable<string> statements)
	{
		return ((CatalogBase) provider.Catalog).ExecuteScriptAsync(statements);
	}


	/// <summary>Reads a table definition.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the definition.</returns>
	private static async Task<H2TableDefinition> _TableAsync(IDbProvider provider, string schema, string name)
	{
		H2TableDefinition? rval = await H2TableDefinition.LoadAsync(provider.Catalog, schema, name);
		Assert.That(rval, Is.Not.Null, schema + "." + name);
		return rval!;
	}


	/// <summary>Gets a column of a definition.</summary>
	/// <param name="table">Definition.</param>
	/// <param name="name">Column name.</param>
	/// <returns>Returns the column.</returns>
	private static H2ColumnDefinition _Column(H2TableDefinition table, string name)
	{
		return table.Columns.Single(m => (m.Name == name));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens an in-memory database with a schema <c>SHOP</c> and a few tables.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<H2Provider> _OpenAsync()
	{
		_RequireH2();

		H2Provider rval = new() { Mode = H2ConnectionMode.MEMORY, Database = "d" + Guid.NewGuid().ToString("N")[..12] };
		_Providers.Add(rval);
		await rval.OpenAsync();
		await _ApplyAsync(rval, [
			"CREATE SCHEMA SHOP",
			"CREATE DOMAIN SHOP.CODE AS VARCHAR(10) CHECK (VALUE <> '')",
			"CREATE TABLE SHOP.CUSTOMER (ID INT PRIMARY KEY, NAME VARCHAR(50) NOT NULL DEFAULT 'x', CODE SHOP.CODE, \"Mixed\" INT, CONSTRAINT UQ_NAME UNIQUE (NAME))",
			"COMMENT ON TABLE SHOP.CUSTOMER IS 'Customers'",
			"COMMENT ON COLUMN SHOP.CUSTOMER.NAME IS 'Name'",
			"CREATE TABLE SHOP.PURCHASE (ID INT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, CUSTOMER_ID INT, AMOUNT DECIMAL(10, 2), " +
			"STAMP TIMESTAMP ON UPDATE CURRENT_TIMESTAMP, DOUBLED DECIMAL(12, 2) GENERATED ALWAYS AS (AMOUNT * 2), SECRET INT INVISIBLE, " +
			"CONSTRAINT FK_CUSTOMER FOREIGN KEY (CUSTOMER_ID) REFERENCES SHOP.CUSTOMER (ID) ON DELETE CASCADE, CONSTRAINT CK_AMOUNT CHECK (AMOUNT > 0))",
			"INSERT INTO SHOP.CUSTOMER (ID, NAME, \"Mixed\") VALUES (1, 'Ann', 1), (2, 'Bob', 2)",
			"INSERT INTO SHOP.PURCHASE (CUSTOMER_ID, AMOUNT) VALUES (1, 10), (2, 20)"
		]);
		rval.Catalog.Invalidate();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new JdbcProviderDescriptor());
		DbProviders.Register(new H2ProviderDescriptor());
	}


	/// <summary>Gives the test a profile file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + Guid.NewGuid().ToString("N")[..12] + ".profiles");
		_RemoteProfile._FileName = _ProfileFile;
		_RemoteProfile._Reset();
	}


	/// <summary>Closes the providers.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		try
		{
			foreach(IDbProvider i in _Providers)
			{
				if(i is IAsyncDisposable d) { await d.DisposeAsync(); }
			}
		}
		finally
		{
			_Providers.Clear();
			_RemoteProfile._FileName = null;
			_RemoteProfile._Reset();
			if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: tables                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a table with all kinds of columns and constraints.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_Load()
	{
		H2Provider p = await _OpenAsync();
		H2TableDefinition t = await _TableAsync(p, "SHOP", "PURCHASE");

		Assert.That(t.Columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "CUSTOMER_ID", "AMOUNT", "STAMP", "DOUBLED", "SECRET" }));
		Assert.That(t.ReadOnlyReason, Is.Null);
		Assert.That(t.StorageType, Is.EqualTo(H2TableDefinition.MEMORY));
		Assert.That(_Column(t, "ID").Identity, Is.EqualTo(H2Identity.BY_DEFAULT));
		Assert.That(_Column(t, "ID").Default, Is.Null);
		Assert.That(_Column(t, "AMOUNT").Type, Is.EqualTo("DECIMAL(10, 2)"));
		Assert.That(_Column(t, "STAMP").OnUpdate, Is.EqualTo("CURRENT_TIMESTAMP"));
		Assert.That(_Column(t, "DOUBLED").Generated, Is.EqualTo("\"AMOUNT\" * 2"));
		Assert.That(_Column(t, "SECRET").IsInvisible, Is.True);
		Assert.That(t.PrimaryKey, Is.EqualTo(new[] { "ID" }));
		Assert.That(t.Checks.Single().Name, Is.EqualTo("CK_AMOUNT"));
		Assert.That(t.Checks.Single().Expression, Does.StartWith("\"AMOUNT\" > "));

		H2ForeignKey fk = t.ForeignKeys.Single();
		Assert.That(fk.Name, Is.EqualTo("FK_CUSTOMER"));
		Assert.That(fk.Columns, Is.EqualTo(new[] { "CUSTOMER_ID" }));
		Assert.That(fk.Table, Is.EqualTo("CUSTOMER"));
		Assert.That(fk.ReferencedColumns, Is.EqualTo(new[] { "ID" }));
		Assert.That(fk.OnDelete, Is.EqualTo("CASCADE"));
		Assert.That(fk.OnUpdate, Is.Null);

		H2TableDefinition c = await _TableAsync(p, "SHOP", "CUSTOMER");
		Assert.That(c.Comment, Is.EqualTo("Customers"));
		Assert.That(_Column(c, "NAME").Comment, Is.EqualTo("Name"));
		Assert.That(_Column(c, "NAME").Default, Is.EqualTo("'x'"));
		Assert.That(_Column(c, "NAME").IsNotNull, Is.True);
		Assert.That(_Column(c, "CODE").Type, Is.EqualTo("CODE"));
		Assert.That(c.Uniques.Single().Columns, Is.EqualTo(new[] { "NAME" }));

		Assert.That(await H2TableDefinition.LoadAsync(p.Catalog, "SHOP", "NOPE"), Is.Null);
	}


	/// <summary>An unchanged copy makes no statements.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_Unchanged()
	{
		H2Provider p = await _OpenAsync();
		foreach(string i in new[] { "CUSTOMER", "PURCHASE" })
		{
			H2TableDefinition t = await _TableAsync(p, "SHOP", i);
			Assert.That(t.Clone().GetStatements(t), Is.Empty, i);
			Assert.That(t.Clone().GetError(t), Is.Null, i);
		}
	}


	/// <summary>Creates a table with all kinds of columns and constraints and reads it again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_Create()
	{
		H2Provider p = await _OpenAsync();

		H2TableDefinition t = new("SHOP", "Order Item") { Comment = "Items", PrimaryKeyName = "PK_ITEM" };
		t.Columns.Add(new H2ColumnDefinition("ID", "BIGINT") { Identity = H2Identity.ALWAYS });
		t.Columns.Add(new H2ColumnDefinition("PURCHASE_ID", "INTEGER") { IsNotNull = true });
		t.Columns.Add(new H2ColumnDefinition("QTY", "INTEGER") { Default = "1", Comment = "Quantity" });
		t.Columns.Add(new H2ColumnDefinition("TOTAL", "INTEGER") { Generated = "QTY * 10" });
		t.Columns.Add(new H2ColumnDefinition("CHANGED", "TIMESTAMP") { OnUpdate = "CURRENT_TIMESTAMP", IsInvisible = true });
		t.PrimaryKey.Add("ID");
		t.Uniques.Add(new H2UniqueConstraint(["PURCHASE_ID", "QTY"], "UQ_ITEM"));
		t.Checks.Add(new H2CheckConstraint("QTY > 0"));
		t.ForeignKeys.Add(new H2ForeignKey(["PURCHASE_ID"], "PURCHASE", null, "FK_PURCHASE") { OnDelete = "CASCADE" });

		Assert.That(t.GetError(null), Is.Null);
		IReadOnlyList<string> statements = t.GetStatements(null);
		Assert.That(statements[0], Does.StartWith("CREATE TABLE SHOP.\"Order Item\""));
		await _ApplyAsync(p, statements);

		H2TableDefinition r = await _TableAsync(p, "SHOP", "Order Item");
		Assert.That(r.Comment, Is.EqualTo("Items"));
		Assert.That(r.StorageType, Is.EqualTo(H2TableDefinition.MEMORY));
		Assert.That(r.PrimaryKeyName, Is.EqualTo("PK_ITEM"));
		Assert.That(_Column(r, "ID").Identity, Is.EqualTo(H2Identity.ALWAYS));
		Assert.That(_Column(r, "QTY").Default, Is.EqualTo("1"));
		Assert.That(_Column(r, "QTY").Comment, Is.EqualTo("Quantity"));
		Assert.That(_Column(r, "TOTAL").Generated, Is.EqualTo("\"QTY\" * 10"));
		Assert.That(_Column(r, "CHANGED").IsInvisible, Is.True);
		Assert.That(r.Uniques.Single().Name, Is.EqualTo("UQ_ITEM"));
		Assert.That(r.Checks.Single().Expression, Is.EqualTo("\"QTY\" > 0"));
		Assert.That(r.ForeignKeys.Single().OnDelete, Is.EqualTo("CASCADE"));
		Assert.That(r.ForeignKeys.Single().ReferencedColumns, Is.EqualTo(new[] { "ID" }));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);
	}


	/// <summary>Changes columns of an existing table: rename, type, default, NOT NULL, identity, ON UPDATE, visibility and
	///          comments; the rows stay.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_AlterColumns()
	{
		H2Provider p = await _OpenAsync();
		H2TableDefinition o = await _TableAsync(p, "SHOP", "CUSTOMER");
		H2TableDefinition t = o.Clone();

		t.Name = "CLIENT";
		t.Comment = null;
		t.RenameColumn(_Column(t, "NAME"), "FULL_NAME");
		_Column(t, "FULL_NAME").Type = "VARCHAR(100)";
		_Column(t, "FULL_NAME").Default = null;
		_Column(t, "FULL_NAME").Comment = "Full name";
		_Column(t, "Mixed").Default = "7";
		_Column(t, "Mixed").IsNotNull = true;
		_Column(t, "Mixed").OnUpdate = "8";
		_Column(t, "Mixed").IsInvisible = true;
		_Column(t, "CODE").IsNotNull = false;

		Assert.That(t.GetError(o), Is.Null);
		IReadOnlyList<string> statements = t.GetStatements(o);
		Assert.That(statements[0], Is.EqualTo("ALTER TABLE SHOP.CUSTOMER RENAME TO CLIENT"));
		Assert.That(statements, Has.Some.EqualTo("ALTER TABLE SHOP.CLIENT ALTER COLUMN NAME RENAME TO FULL_NAME"));
		await _ApplyAsync(p, statements);

		H2TableDefinition r = await _TableAsync(p, "SHOP", "CLIENT");
		Assert.That(r.Comment, Is.Null);
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "FULL_NAME", "CODE", "Mixed" }));
		Assert.That(_Column(r, "FULL_NAME").Type, Is.EqualTo("CHARACTER VARYING(100)"));
		Assert.That(_Column(r, "FULL_NAME").Default, Is.Null);
		Assert.That(_Column(r, "FULL_NAME").IsNotNull, Is.True);
		Assert.That(_Column(r, "FULL_NAME").Comment, Is.EqualTo("Full name"));
		Assert.That(_Column(r, "Mixed").Default, Is.EqualTo("7"));
		Assert.That(_Column(r, "Mixed").IsNotNull, Is.True);
		Assert.That(_Column(r, "Mixed").OnUpdate, Is.EqualTo("8"));
		Assert.That(_Column(r, "Mixed").IsInvisible, Is.True);
		Assert.That(r.Uniques.Single().Columns, Is.EqualTo(new[] { "FULL_NAME" }));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		IReadOnlyList<string> names = await _QueryNamesAsync(p, "SELECT FULL_NAME FROM SHOP.CLIENT ORDER BY ID");
		Assert.That(names, Is.EqualTo(new[] { "Ann", "Bob" }));
	}


	/// <summary>Adds columns at their position, drops a column and changes identity and generated columns.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_AddDropColumns()
	{
		H2Provider p = await _OpenAsync();
		H2TableDefinition o = await _TableAsync(p, "SHOP", "PURCHASE");
		H2TableDefinition t = o.Clone();

		t.Columns.Insert(0, new H2ColumnDefinition("FIRST_ONE", "INTEGER"));
		t.Columns.Insert(3, new H2ColumnDefinition("MIDDLE", "VARCHAR(5)") { Default = "'m'", IsNotNull = true, Comment = "Middle" });
		t.Columns.Add(new H2ColumnDefinition("LAST_ONE", "BOOLEAN"));
		t.Columns.Remove(_Column(t, "SECRET"));
		_Column(t, "ID").Identity = H2Identity.ALWAYS;
		_Column(t, "DOUBLED").Generated = "AMOUNT * 3";
		_Column(t, "STAMP").OnUpdate = null;

		Assert.That(t.GetError(o), Is.Null);
		IReadOnlyList<string> statements = t.GetStatements(o);
		Assert.That(statements, Has.Some.EqualTo("ALTER TABLE SHOP.PURCHASE ADD COLUMN FIRST_ONE INTEGER FIRST"));
		Assert.That(statements, Has.Some.EqualTo("ALTER TABLE SHOP.PURCHASE ADD COLUMN MIDDLE VARCHAR(5) DEFAULT 'm' COMMENT 'Middle' NOT NULL AFTER CUSTOMER_ID"));
		Assert.That(statements, Has.Some.EqualTo("ALTER TABLE SHOP.PURCHASE ADD COLUMN LAST_ONE BOOLEAN"));
		await _ApplyAsync(p, statements);

		H2TableDefinition r = await _TableAsync(p, "SHOP", "PURCHASE");
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "FIRST_ONE", "ID", "CUSTOMER_ID", "MIDDLE", "AMOUNT", "STAMP", "DOUBLED", "LAST_ONE" }));
		Assert.That(_Column(r, "ID").Identity, Is.EqualTo(H2Identity.ALWAYS));
		Assert.That(_Column(r, "DOUBLED").Generated, Is.EqualTo("\"AMOUNT\" * 3"));
		Assert.That(_Column(r, "STAMP").OnUpdate, Is.Null);
		Assert.That(_Column(r, "MIDDLE").Default, Is.EqualTo("'m'"));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		H2TableDefinition plain = r.Clone();
		_Column(plain, "DOUBLED").Generated = null;
		_Column(plain, "ID").Identity = H2Identity.NONE;
		await _ApplyAsync(p, plain.GetStatements(r));

		H2TableDefinition r2 = await _TableAsync(p, "SHOP", "PURCHASE");
		Assert.That(_Column(r2, "DOUBLED").Generated, Is.Null);
		Assert.That(_Column(r2, "ID").Identity, Is.EqualTo(H2Identity.NONE));
		Assert.That(await _QueryNamesAsync(p, "SELECT DOUBLED FROM SHOP.PURCHASE ORDER BY AMOUNT"), Is.EqualTo(new[] { "30.00", "60.00" }));
	}


	/// <summary>Changes the primary key and the constraints.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_Constraints()
	{
		H2Provider p = await _OpenAsync();
		H2TableDefinition o = await _TableAsync(p, "SHOP", "PURCHASE");
		H2TableDefinition t = o.Clone();

		t.PrimaryKey.Add("CUSTOMER_ID");
		t.PrimaryKeyName = "PK_PURCHASE";
		t.Checks.Single().Name = "CK_POSITIVE";
		t.ForeignKeys.Single().OnDelete = null;
		t.Uniques.Add(new H2UniqueConstraint(["AMOUNT", "CUSTOMER_ID"], "UQ_AMOUNT"));

		Assert.That(t.GetError(o), Is.Null);
		IReadOnlyList<string> statements = t.GetStatements(o);
		Assert.That(statements, Has.Some.EqualTo("ALTER TABLE SHOP.PURCHASE ALTER COLUMN CUSTOMER_ID SET NOT NULL"));
		Assert.That(statements, Has.Some.EqualTo("ALTER TABLE SHOP.PURCHASE RENAME CONSTRAINT CK_AMOUNT TO CK_POSITIVE"));
		await _ApplyAsync(p, statements);

		H2TableDefinition r = await _TableAsync(p, "SHOP", "PURCHASE");
		Assert.That(r.PrimaryKey, Is.EqualTo(new[] { "ID", "CUSTOMER_ID" }));
		Assert.That(r.PrimaryKeyName, Is.EqualTo("PK_PURCHASE"));
		Assert.That(r.Checks.Single().Name, Is.EqualTo("CK_POSITIVE"));
		Assert.That(r.ForeignKeys.Single().OnDelete, Is.Null);
		Assert.That(r.Uniques.Single().Name, Is.EqualTo("UQ_AMOUNT"));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		H2TableDefinition none = r.Clone();
		none.PrimaryKey.Clear();
		none.Checks.Clear();
		none.Uniques.Clear();
		none.ForeignKeys.Clear();
		await _ApplyAsync(p, none.GetStatements(r));

		H2TableDefinition r2 = await _TableAsync(p, "SHOP", "PURCHASE");
		Assert.That(r2.PrimaryKey, Is.Empty);
		Assert.That(r2.Checks, Is.Empty);
		Assert.That(r2.Uniques, Is.Empty);
		Assert.That(r2.ForeignKeys, Is.Empty);
	}


	/// <summary>Tests that a referenced table without schema is looked for in the schema of the table, not in the schema of the
	///          session.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_ForeignKeyInSchema()
	{
		H2Provider provider = await _OpenAsync();

		H2TableDefinition table = new("SHOP", "LINE");
		table.Columns.Add(new H2ColumnDefinition("ID", "INT"));
		table.Columns.Add(new H2ColumnDefinition("CUSTOMER_ID", "INT"));
		table.ForeignKeys.Add(new H2ForeignKey(["CUSTOMER_ID"], "CUSTOMER", null, "FK_LINE"));
		Assert.That(table.GetStatements(null).Single(), Does.Contain("REFERENCES SHOP.CUSTOMER"));
		await _ApplyAsync(provider, table.GetStatements(null));

		H2TableDefinition original = await _TableAsync(provider, "SHOP", "LINE");
		Assert.That(original.ForeignKeys.Single().Table, Is.EqualTo("CUSTOMER"));

		H2TableDefinition target = original.Clone();
		target.ForeignKeys.Single().OnDelete = "CASCADE";
		IReadOnlyList<string> statements = target.GetStatements(original);
		Assert.That(statements.Last(), Does.EndWith("REFERENCES SHOP.CUSTOMER (ID) ON DELETE CASCADE"));
		await _ApplyAsync(provider, statements);
		Assert.That((await _TableAsync(provider, "SHOP", "LINE")).ForeignKeys.Single().OnDelete, Is.EqualTo("CASCADE"));
	}


	/// <summary>Checks the errors of definitions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_Errors()
	{
		H2TableDefinition t = new("PUBLIC", "T");
		Assert.That(t.GetError(null), Does.Contain("column"));
		t.Columns.Add(new H2ColumnDefinition("A", "INTEGER"));
		Assert.That(t.GetError(null), Is.Null);

		t.Name = " ";
		Assert.That(t.GetError(null), Does.Contain("name"));
		t.Name = "T";

		t.Columns.Add(new H2ColumnDefinition("A", "INTEGER"));
		Assert.That(t.GetError(null), Does.Contain("two columns A"));
		t.Columns[1].Name = "B";
		t.Columns[1].Type = string.Empty;
		Assert.That(t.GetError(null), Does.Contain("needs a type"));
		t.Columns[1].Type = "INTEGER";
		t.Columns[1].Generated = "A + 1";
		t.Columns[1].Default = "1";
		Assert.That(t.GetError(null), Does.Contain("generated column B"));
		t.Columns[1].Generated = null;
		t.Columns[1].Identity = H2Identity.ALWAYS;
		Assert.That(t.GetError(null), Does.Contain("identity column B"));
		t.Columns[1].Default = null;
		t.Columns[1].Identity = H2Identity.NONE;

		t.PrimaryKey.Add("X");
		Assert.That(t.GetError(null), Does.Contain("column X"));
		t.PrimaryKey.Clear();
		t.Uniques.Add(new H2UniqueConstraint([]));
		Assert.That(t.GetError(null), Does.Contain("UNIQUE"));
		t.Uniques.Clear();
		t.Checks.Add(new H2CheckConstraint(" "));
		Assert.That(t.GetError(null), Does.Contain("CHECK"));
		t.Checks.Clear();
		t.ForeignKeys.Add(new H2ForeignKey(["A"], "P", ["X", "Y"]));
		Assert.That(t.GetError(null), Does.Contain("as many"));
		t.ForeignKeys.Clear();
		t.Uniques.Add(new H2UniqueConstraint(["A"], "C"));
		t.Checks.Add(new H2CheckConstraint("A > 0", "C"));
		Assert.That(t.GetError(null), Does.Contain("two constraints C"));

		H2Provider p = await _OpenAsync();
		H2TableDefinition o = await _TableAsync(p, "SHOP", "CUSTOMER");
		H2TableDefinition moved = o.Clone();
		moved.Columns.Reverse();
		Assert.That(moved.GetError(o), Does.Contain("order"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: other objects                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates, renames and comments a schema.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Schema_CreateAndAlter()
	{
		H2Provider p = await _OpenAsync();
		H2SchemaDefinition n = new("SALES") { Owner = "SA", Comment = "Sales" };
		Assert.That(n.GetError(null), Is.Null);
		await _ApplyAsync(p, n.GetStatements(null));

		H2SchemaDefinition o = (await H2SchemaDefinition.LoadAsync(p.Catalog, "SALES"))!;
		Assert.That(o.Owner, Is.EqualTo("SA"));
		Assert.That(o.Comment, Is.EqualTo("Sales"));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		H2SchemaDefinition t = o.Clone();
		t.Name = "Sales 2";
		t.Comment = null;
		await _ApplyAsync(p, t.GetStatements(o));
		H2SchemaDefinition r = (await H2SchemaDefinition.LoadAsync(p.Catalog, "Sales 2"))!;
		Assert.That(r.Comment, Is.Null);
		Assert.That(await H2SchemaDefinition.LoadAsync(p.Catalog, "SALES"), Is.Null);

		t = r.Clone();
		t.Owner = "OTHER";
		Assert.That(t.GetError(r), Does.Contain("owner"));
		Assert.That((await H2SchemaDefinition.LoadAsync(p.Catalog, "INFORMATION_SCHEMA"))!.ReadOnlyReason, Is.Not.Null);
	}


	/// <summary>Creates and changes a sequence.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Sequence_CreateAndAlter()
	{
		H2Provider p = await _OpenAsync();
		H2SequenceDefinition n = new("SHOP", "NUMBERS") { DataType = "INTEGER", Start = 5, Increment = 2, MinValue = 1, MaxValue = 1000, Cycle = true, Cache = 10, Comment = "N" };
		Assert.That(n.GetError(null), Is.Null);
		await _ApplyAsync(p, n.GetStatements(null));

		H2SequenceDefinition o = (await H2SequenceDefinition.LoadAsync(p.Catalog, "SHOP", "NUMBERS"))!;
		Assert.That(o.DataType, Is.EqualTo("INTEGER"));
		Assert.That((o.Start, o.Increment, o.MinValue, o.MaxValue, o.Cycle, o.Cache, o.NextValue), Is.EqualTo(((long?) 5, 2L, (long?) 1, (long?) 1000, true, (long?) 10, (long?) 5)));
		Assert.That(o.Comment, Is.EqualTo("N"));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		H2SequenceDefinition t = o.Clone();
		t.Increment = 3;
		t.Restart = 100;
		t.Cycle = false;
		t.MaxValue = 500;
		Assert.That(t.GetStatements(o), Is.EqualTo(new[] { "ALTER SEQUENCE SHOP.NUMBERS RESTART WITH 100 INCREMENT BY 3 MAXVALUE 500 NO CYCLE" }));
		await _ApplyAsync(p, t.GetStatements(o));
		H2SequenceDefinition r = (await H2SequenceDefinition.LoadAsync(p.Catalog, "SHOP", "NUMBERS"))!;
		Assert.That((r.Increment, r.MaxValue, r.Cycle, r.NextValue), Is.EqualTo((3L, (long?) 500, false, (long?) 100)));

		t = r.Clone();
		t.Name = "OTHER";
		Assert.That(t.GetError(r), Does.Contain("rename"));
		t = r.Clone();
		t.DataType = "BIGINT";
		Assert.That(t.GetError(r), Does.Contain("data type"));
		t = r.Clone();
		t.Increment = 0;
		Assert.That(t.GetError(r), Does.Contain("0"));
		t = r.Clone();
		t.Restart = 1000;
		Assert.That(t.GetError(r), Does.Contain("between"));
	}


	/// <summary>Creates an index, renames it and changes its columns.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Index_CreateAndAlter()
	{
		H2Provider p = await _OpenAsync();
		H2IndexDefinition n = new("SHOP", "PURCHASE", "IX_AMOUNT") { Comment = "By amount" };
		n.Columns.Add(new H2IndexColumn("AMOUNT", true));
		n.Columns.Add(new H2IndexColumn("CUSTOMER_ID"));
		Assert.That(n.GetError(null), Is.Null);
		await _ApplyAsync(p, n.GetStatements(null));

		H2IndexDefinition o = (await H2IndexDefinition.LoadAsync(p.Catalog, "SHOP", "IX_AMOUNT"))!;
		Assert.That(o.Table, Is.EqualTo("PURCHASE"));
		Assert.That(o.Columns.Select(m => m.ToSql()), Is.EqualTo(new[] { "AMOUNT DESC", "CUSTOMER_ID" }));
		Assert.That(o.Comment, Is.EqualTo("By amount"));
		Assert.That(o.ReadOnlyReason, Is.Null);
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		H2IndexDefinition t = o.Clone();
		t.Name = "IX_RENAMED";
		Assert.That(t.GetStatements(o), Is.EqualTo(new[] { "ALTER INDEX SHOP.IX_AMOUNT RENAME TO IX_RENAMED" }));
		t.IsUnique = true;
		t.Columns.RemoveAt(1);
		Assert.That(t.GetStatements(o)[0], Is.EqualTo("DROP INDEX SHOP.IX_AMOUNT"));
		await _ApplyAsync(p, t.GetStatements(o));

		H2IndexDefinition r = (await H2IndexDefinition.LoadAsync(p.Catalog, "SHOP", "IX_RENAMED"))!;
		Assert.That(r.IsUnique, Is.True);
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "AMOUNT" }));
		Assert.That(r.Comment, Is.EqualTo("By amount"));

		string generated = (await _QueryNamesAsync(p, "SELECT INDEX_NAME FROM INFORMATION_SCHEMA.INDEXES WHERE TABLE_SCHEMA = 'SHOP' AND TABLE_NAME = 'CUSTOMER' AND IS_GENERATED"))[0];
		Assert.That((await H2IndexDefinition.LoadAsync(p.Catalog, "SHOP", generated))!.ReadOnlyReason, Is.Not.Null);

		t = r.Clone();
		t.Columns.Add(new H2IndexColumn("AMOUNT"));
		Assert.That(t.GetError(r), Does.Contain("twice"));
	}


	/// <summary>Creates, renames and replaces a view.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task View_CreateAndAlter()
	{
		H2Provider p = await _OpenAsync();
		H2ViewDefinition n = new("SHOP", "V_NAMES") { Query = "SELECT ID, NAME FROM SHOP.CUSTOMER;", Comment = "Names" };
		n.Columns.AddRange(["CUSTOMER_ID", "CUSTOMER_NAME"]);
		Assert.That(n.GetError(), Is.Null);
		await _ApplyAsync(p, n.GetStatements(null));

		H2ViewDefinition o = (await H2ViewDefinition.LoadAsync(p.Catalog, "SHOP", "V_NAMES"))!;
		Assert.That(o.Columns, Is.EqualTo(new[] { "CUSTOMER_ID", "CUSTOMER_NAME" }));
		Assert.That(o.Query, Does.Contain("\"NAME\""));
		Assert.That(o.Comment, Is.EqualTo("Names"));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		H2ViewDefinition t = o.Clone();
		t.Name = "V_CUSTOMERS";
		t.Columns.Clear();
		t.Query = "SELECT ID, NAME, 1 AS ONE FROM SHOP.CUSTOMER";
		IReadOnlyList<string> statements = t.GetStatements(o);
		Assert.That(statements[0], Is.EqualTo("ALTER VIEW SHOP.V_NAMES RENAME TO V_CUSTOMERS"));
		await _ApplyAsync(p, statements);

		H2ViewDefinition r = (await H2ViewDefinition.LoadAsync(p.Catalog, "SHOP", "V_CUSTOMERS"))!;
		Assert.That(r.Columns, Is.EqualTo(new[] { "ID", "NAME", "ONE" }));
		Assert.That(r.Comment, Is.EqualTo("Names"));

		t = r.Clone();
		t.Query = " ";
		Assert.That(t.GetError(), Does.Contain("query"));
	}


	/// <summary>Creates and changes a domain with CHECK constraints.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Domain_CreateAndAlter()
	{
		H2Provider p = await _OpenAsync();
		H2DomainDefinition n = new("SHOP", "PRICE", "DECIMAL(10, 2)") { Default = "0", OnUpdate = "1", Comment = "Prices" };
		n.Checks.Add(new H2CheckConstraint("VALUE >= 0", "CK_PRICE"));
		Assert.That(n.GetError(null), Is.Null);
		await _ApplyAsync(p, n.GetStatements(null));

		H2DomainDefinition o = (await H2DomainDefinition.LoadAsync(p.Catalog, "SHOP", "PRICE"))!;
		Assert.That(o.BaseType, Is.EqualTo("DECIMAL(10, 2)"));
		Assert.That((o.Default, o.OnUpdate, o.Comment), Is.EqualTo(("0", "1", "Prices")));
		Assert.That(o.Checks.Single().Name, Is.EqualTo("CK_PRICE"));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		H2DomainDefinition t = o.Clone();
		t.Name = "AMOUNT";
		t.Default = null;
		t.OnUpdate = "2";
		t.Checks.Single().Name = "CK_AMOUNT_D";
		t.Checks.Add(new H2CheckConstraint("VALUE < 1000", "CK_MAX"));
		await _ApplyAsync(p, t.GetStatements(o));

		H2DomainDefinition r = (await H2DomainDefinition.LoadAsync(p.Catalog, "SHOP", "AMOUNT"))!;
		Assert.That((r.Default, r.OnUpdate), Is.EqualTo(((string?) null, "2")));
		Assert.That(r.Checks.Select(m => m.Name), Is.EqualTo(new[] { "CK_AMOUNT_D", "CK_MAX" }));

		t = r.Clone();
		t.Checks.RemoveAt(1);
		t.Checks[0].Expression = "VALUE > 0";
		await _ApplyAsync(p, t.GetStatements(r));
		H2DomainDefinition r2 = (await H2DomainDefinition.LoadAsync(p.Catalog, "SHOP", "AMOUNT"))!;
		Assert.That(r2.Checks.Single().Expression, Does.Contain("> 0"));

		H2DomainDefinition child = (await H2DomainDefinition.LoadAsync(p.Catalog, "SHOP", "CODE"))!;
		Assert.That(child.BaseType, Is.EqualTo("CHARACTER VARYING(10)"));
		t = r2.Clone();
		t.BaseType = "INTEGER";
		Assert.That(t.GetError(r2), Does.Contain("base type"));
	}


	/// <summary>Reads a trigger with a Java class, changes it and checks triggers with Java source.</summary>
	/// <returns>Returns a task.</returns>
	/// <remarks>The trigger class is the full-text trigger of H2, which needs a full-text index of the table.</remarks>
	[Test]
	public async Task Trigger_CreateAndAlter()
	{
		H2Provider p = await _OpenAsync();
		await _ApplyAsync(p, ["CREATE ALIAS FT_INIT FOR 'org.h2.fulltext.FullText.init'", "CALL FT_INIT()", "CALL FT_CREATE_INDEX('SHOP', 'CUSTOMER', NULL)"]);

		H2TriggerDefinition o = (await H2TriggerDefinition.LoadAsync(p.Catalog, "SHOP", "FT_CUSTOMER"))!;
		Assert.That((o.Table, o.Timing, o.OnInsert, o.OnUpdate, o.OnDelete, o.ForEachRow), Is.EqualTo(("CUSTOMER", "AFTER", true, true, true, true)));
		Assert.That(o.JavaClass, Is.EqualTo("org.h2.fulltext.FullText$FullTextTrigger"));
		Assert.That(o.Source, Is.Null);
		Assert.That(o.Clone().GetStatements(o), Is.Empty);
		Assert.That(o.Clone().GetError(o), Is.Null);

		H2TriggerDefinition t = o.Clone();
		t.QueueSize = 10;
		t.Comment = "It's full text";
		IReadOnlyList<string> statements = t.GetStatements(o);
		Assert.That(statements[0], Is.EqualTo("DROP TRIGGER SHOP.FT_CUSTOMER"));
		Assert.That(statements[1], Does.EndWith("CALL 'org.h2.fulltext.FullText$FullTextTrigger'"));
		await _ApplyAsync(p, statements);

		H2TriggerDefinition r = (await H2TriggerDefinition.LoadAsync(p.Catalog, "SHOP", "FT_CUSTOMER"))!;
		Assert.That((r.QueueSize, r.Comment), Is.EqualTo(((long?) 10, "It's full text")));
		t = r.Clone();
		t.Comment = null;
		Assert.That(t.GetStatements(r), Is.EqualTo(new[] { "COMMENT ON TRIGGER SHOP.FT_CUSTOMER IS NULL" }));

		H2TriggerDefinition n = new("SHOP", "CUSTOMER", "TR_SOURCE") { OnInsert = true, Source = "org.h2.api.Trigger create() { return (c, o, n) -> { }; }" };
		Assert.That(n.GetError(null), Does.Contain("drivers"));
		Assert.That(n.GetCreateStatement(), Is.EqualTo("CREATE TRIGGER SHOP.TR_SOURCE BEFORE INSERT ON SHOP.CUSTOMER FOR EACH ROW AS 'org.h2.api.Trigger create() { return (c, o, n) -> { }; }'"));
		n.JavaClass = "x.Y";
		Assert.That(n.GetError(null), Does.Contain("not both"));
		n.Source = null;
		Assert.That(n.GetError(null), Is.Null);
		n.OnSelect = true;
		Assert.That(n.GetError(null), Does.Contain("SELECT"));

		Assert.That(H2TriggerDefinition._GetSource("CREATE ALIAS A AS 'it''s'"), Is.EqualTo("it's"));
		Assert.That(H2TriggerDefinition._GetSource("CREATE TRIGGER T CALL 'x'"), Is.Null);
	}


	/// <summary>Creates functions with Java source and a Java method and changes them.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Routine_CreateAndAlter()
	{
		H2Provider p = await _OpenAsync();
		H2RoutineDefinition n = new("SHOP", "TWICE") { Source = "int twice(int x) { return x * 2; }", IsDeterministic = true, Comment = "Doubles" };
		Assert.That(n.GetError(null), Is.Null);
		await _ApplyAsync(p, n.GetStatements(null));
		await _ApplyAsync(p, new H2RoutineDefinition("SHOP", "FLOOR_MOD") { JavaMethod = "java.lang.Math.cbrt" }.GetStatements(null));

		H2RoutineDefinition o = (await H2RoutineDefinition.LoadAsync(p.Catalog, "SHOP", "TWICE"))!;
		Assert.That((o.Source, o.JavaMethod, o.IsDeterministic, o.IsProcedure, o.Comment), Is.EqualTo(("int twice(int x) { return x * 2; }", (string?) null, true, false, "Doubles")));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);
		H2RoutineDefinition m = (await H2RoutineDefinition.LoadAsync(p.Catalog, "SHOP", "FLOOR_MOD"))!;
		Assert.That(m.JavaMethod, Is.EqualTo("java.lang.Math.cbrt"));
		Assert.That(m.Clone().GetStatements(m), Is.Empty);

		H2RoutineDefinition t = o.Clone();
		t.Source = "int twice(int x) { return x * 3; }";
		IReadOnlyList<string> statements = t.GetStatements(o);
		Assert.That(statements[0], Is.EqualTo("DROP ALIAS SHOP.TWICE"));
		await _ApplyAsync(p, statements);
		Assert.That(await _QueryNamesAsync(p, "SELECT SHOP.TWICE(2)"), Is.EqualTo(new[] { "6" }));
		Assert.That((await H2RoutineDefinition.LoadAsync(p.Catalog, "SHOP", "TWICE"))!.Comment, Is.EqualTo("Doubles"));

		t = o.Clone();
		t.JavaMethod = "cbrt";
		t.Source = null;
		Assert.That(t.GetError(o), Does.Contain("class"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods: queries                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the first column of a query as texts.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the values.</returns>
	private static async Task<IReadOnlyList<string>> _QueryNamesAsync(IDbProvider provider, string sql)
	{
		return await ((CatalogBase) provider.Catalog).UseConnectionAsync(async (m, n) =>
		{
			List<string> rval = [];
			await using System.Data.Common.DbCommand cmd = m.CreateCommand();
			cmd.CommandText = sql;
			await using System.Data.Common.DbDataReader reader = await cmd.ExecuteReaderAsync(n);
			while(await reader.ReadAsync(n)) { rval.Add(Convert.ToString(reader.GetValue(0), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty); }
			return rval;
		});
	}
}
