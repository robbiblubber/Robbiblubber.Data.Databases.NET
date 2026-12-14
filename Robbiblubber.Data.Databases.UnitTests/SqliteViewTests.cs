namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the definitions of SQLite views, the view preview and the settings of databases.</summary>
[TestFixture]
public class SqliteViewTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
		CREATE TABLE orders (id INTEGER PRIMARY KEY, customer_id INTEGER, total REAL);
		CREATE TABLE log (msg TEXT);
		INSERT INTO customer (name) VALUES ('Alice'), ('Bob'), ('Carol');
		INSERT INTO orders (customer_id, total) VALUES (1, 42.5), (2, 17), (1, 3);
		CREATE VIEW v_orders AS SELECT c.name, o.total FROM customer c JOIN orders o ON o.customer_id = c.id;
		CREATE VIEW v_sum (who, amount) AS SELECT name, sum(total) FROM v_orders GROUP BY name;
		CREATE TRIGGER tr_orders INSTEAD OF INSERT ON v_orders BEGIN INSERT INTO log VALUES (NEW.name); END;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider.</summary>
	private SqliteProvider _Provider = null!;

	/// <summary>Catalog of the provider.</summary>
	private SqliteCatalog _Catalog = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the test database.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await _Provider.OpenAsync();
		_Catalog = (SqliteCatalog) _Provider.Catalog;
		await _ExecuteAsync(_SCHEMA);
	}


	/// <summary>Closes the provider and deletes the temporary directory.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		await _Provider.DisposeAsync();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private async Task<SqlRun> _ExecuteAsync(string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(script));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Gets the values of a query, one string per row with the values separated by commas.</summary>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the rows.</returns>
	private async Task<string[]> _RowsAsync(string sql)
	{
		return (await _ExecuteAsync(sql)).Tables[0].Rows.Select(m => string.Join(",", m.Select(n => Convert.ToString(n, System.Globalization.CultureInfo.InvariantCulture) ?? "NULL"))).ToArray();
	}


	/// <summary>Gets a view of the main database, with a fresh catalog.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the item.</returns>
	private async Task<SqliteTableItem> _ViewAsync(string name)
	{
		_Provider.Catalog.Invalidate();
		ICatalogItem folder = (await _Provider.Catalog.Items[0].GetChildrenAsync())[1];
		return (SqliteTableItem) (await folder.GetChildrenAsync()).Single(m => m.Name == name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests reading view definitions and writing them as CREATE VIEW.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Parse_Render()
	{
		SqliteViewDefinition orders = await (await _ViewAsync("v_orders")).GetViewDefinitionAsync();
		Assert.That(orders.Name, Is.EqualTo("v_orders"));
		Assert.That(orders.Schema, Is.Null);
		Assert.That(orders.Columns, Is.Empty);
		Assert.That(orders.Query, Is.EqualTo("SELECT c.name, o.total FROM customer c JOIN orders o ON o.customer_id = c.id"));
		Assert.That(orders.GetCreateStatement(), Is.EqualTo("CREATE VIEW v_orders AS\nSELECT c.name, o.total FROM customer c JOIN orders o ON o.customer_id = c.id"));

		SqliteViewDefinition sum = SqliteViewDefinition.Parse("CREATE VIEW IF NOT EXISTS \"main\".\"v sum\" (who, \"amount\") AS\r\n  SELECT 1, 2;", "main");
		Assert.That(sum.Name, Is.EqualTo("v sum"));
		Assert.That(sum.Columns, Is.EqualTo(new[] { "who", "amount" }));
		Assert.That(sum.Query, Is.EqualTo("SELECT 1, 2"));
		Assert.That(sum.GetCreateStatement(), Is.EqualTo("CREATE VIEW \"v sum\" (who, amount) AS\nSELECT 1, 2"));
		Assert.That(SqliteViewDefinition.Parse(sum.GetCreateStatement()).IsChanged(sum), Is.False);

		Assert.That(new SqliteViewDefinition(null, "x").Error, Is.EqualTo("Enter the query of the view."));
		Assert.That(new SqliteViewDefinition(null, " ") { Query = "SELECT 1" }.Error, Is.EqualTo("Enter a name."));
		sum.Columns.Add("WHO");
		Assert.That(sum.Error, Is.EqualTo("The column who occurs twice."));
		Assert.Throws<FormatException>(() => SqliteViewDefinition.Parse("CREATE TABLE t (a)"));
	}


	/// <summary>Tests creating a view and the preview of its query.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Create_Preview()
	{
		SqliteViewDefinition d = new("main", "v_big") { Query = "SELECT name, total FROM v_orders WHERE total > 10 ORDER BY total DESC;" };

		(string[] columns, List<object?[]> rows) = await _Catalog.PreviewViewAsync(d, 1);
		Assert.That(columns, Is.EqualTo(new[] { "name", "total" }));
		Assert.That(rows.Single(), Is.EqualTo(new object?[] { "Alice", 42.5 }));

		d.Columns.AddRange(["who", "amount"]);
		Assert.That((await _Catalog.PreviewViewAsync(d, 10)).Columns, Is.EqualTo(new[] { "who", "amount" }));
		d.Columns.Add("extra");
		Exception? ex = await Assert.CatchAsync<InvalidOperationException>(() => _Catalog.PreviewViewAsync(d, 10));
		Assert.That(ex!.Message, Is.EqualTo("The view has 3 column names, but the query returns 2 columns."));
		d.Columns.RemoveAt(2);

		Assert.That(d.GetStatements(null), Is.EqualTo(new[] { "CREATE VIEW v_big (who, amount) AS\nSELECT name, total FROM v_orders WHERE total > 10 ORDER BY total DESC" }));
		await _Catalog.ApplyViewAsync(null, d);
		Assert.That(await _RowsAsync("SELECT who, amount FROM v_big"), Is.EqualTo(new[] { "Alice,42.5", "Bob,17" }));

		ex = await Assert.CatchAsync<Exception>(() => _Catalog.ApplyViewAsync(null, new SqliteViewDefinition(null, "v_bad") { Query = "SELECT * FROM missing" }));
		Assert.That(ex!.Message, Does.Contain("missing"));
		Assert.That(await _RowsAsync("SELECT count(*) FROM sqlite_master WHERE name = 'v_bad'"), Is.EqualTo(new[] { "0" }));
	}


	/// <summary>Tests changing a view: the trigger of the view is created again, other views are checked.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Change()
	{
		SqliteTableItem view = await _ViewAsync("v_orders");
		SqliteViewDefinition original = await view.GetViewDefinitionAsync();
		IReadOnlyList<string> triggers = await view.GetDependentStatementsAsync();
		Assert.That(triggers.Single(), Does.StartWith("CREATE TRIGGER tr_orders INSTEAD OF INSERT ON v_orders"));

		SqliteViewDefinition target = original.Clone();
		Assert.That(target.GetStatements(original, triggers), Is.Empty);

		target.Query = "SELECT c.name, o.total, o.id FROM customer c JOIN orders o ON o.customer_id = c.id";
		Assert.That(target.GetStatements(original, triggers), Is.EqualTo(new[] { "DROP VIEW v_orders", "CREATE VIEW v_orders AS\n" + target.Query, triggers[0] }));
		await _Catalog.ApplyViewAsync(original, target);

		Assert.That(await _RowsAsync("SELECT count(*) FROM v_orders WHERE id > 0"), Is.EqualTo(new[] { "3" }));
		await _ExecuteAsync("INSERT INTO v_orders (name) VALUES ('via trigger')");
		Assert.That(await _RowsAsync("SELECT msg FROM log"), Is.EqualTo(new[] { "via trigger" }));

		SqliteViewDefinition renamed = target.Clone();
		renamed.Name = "v_orders2";
		Assert.That(renamed.GetStatements(target, triggers)[2], Does.Contain("ON v_orders2"));
		Exception? ex = await Assert.CatchAsync<InvalidOperationException>(() => _Catalog.ApplyViewAsync(target, renamed));
		Assert.That(ex!.Message, Does.StartWith("The view v_sum does not work after the change:"));
		Assert.That(await _RowsAsync("SELECT name FROM sqlite_master WHERE type IN ('view', 'trigger') ORDER BY name"), Is.EqualTo(new[] { "tr_orders", "v_orders", "v_sum" }));

		await _ExecuteAsync("DROP VIEW v_sum");
		await _Catalog.ApplyViewAsync(target, renamed);
		Assert.That(await _RowsAsync("SELECT tbl_name FROM sqlite_master WHERE name = 'tr_orders'"), Is.EqualTo(new[] { "v_orders2" }));
	}


	/// <summary>Tests reading and changing the settings of a database.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Settings()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		SqliteDatabaseSettings original = await db.GetSettingsAsync();
		Assert.That(original.File, Does.EndWith("main.db"));
		Assert.That(original.Encoding, Is.EqualTo("UTF-8"));
		Assert.That(original.JournalMode, Is.EqualTo("DELETE"));
		Assert.That(original.AutoVacuum, Is.EqualTo("NONE"));
		Assert.That(original.Size, Is.EqualTo(original.PageCount * original.PageSize).And.GreaterThan(0));

		SqliteDatabaseSettings target = original.Clone();
		Assert.That(target.GetStatements(original), Is.Empty);

		target.UserVersion = 7;
		target.ApplicationId = 0x52514F4E;
		target.AutoVacuum = "FULL";
		target.PageSize = 8192;
		Assert.That(target.RequiresVacuum(original), Is.True);
		Assert.That(target.GetStatements(original), Is.EqualTo(new[] { "PRAGMA main.page_size = 8192", "PRAGMA main.auto_vacuum = FULL", "VACUUM main",
																	   "PRAGMA main.user_version = 7", "PRAGMA main.application_id = 1381060430" }));
		await db.ApplySettingsAsync(original, target);

		SqliteDatabaseSettings changed = await db.GetSettingsAsync();
		Assert.That(changed.UserVersion, Is.EqualTo(7));
		Assert.That(changed.ApplicationId, Is.EqualTo(0x52514F4E));
		Assert.That(changed.AutoVacuum, Is.EqualTo("FULL"));
		Assert.That(changed.PageSize, Is.EqualTo(8192));
		Assert.That(await _RowsAsync("SELECT count(*) FROM orders"), Is.EqualTo(new[] { "3" }));

		target = changed.Clone();
		target.JournalMode = "WAL";
		await db.ApplySettingsAsync(changed, target);
		Assert.That((await db.GetSettingsAsync()).JournalMode, Is.EqualTo("WAL"));

		target.PageSize = 4096;
		Assert.That(target.GetError(changed), Is.EqualTo("The page size cannot be changed in WAL mode. Choose another journal mode first."));
		target.PageSize = 1000;
		Assert.That(target.Error, Is.EqualTo("The page size must be a power of two from 512 to 65536."));
	}


	/// <summary>Tests that SQLite keeping another journal mode is an error.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Settings_MemoryJournal()
	{
		await using SqliteProvider memory = new() { File = ":memory:" };
		await memory.OpenAsync();

		SqliteDatabaseItem db = (SqliteDatabaseItem) memory.Catalog.Items[0];
		SqliteDatabaseSettings original = await db.GetSettingsAsync();
		Assert.That(original.JournalMode, Is.EqualTo("MEMORY"));

		SqliteDatabaseSettings target = original.Clone();
		target.JournalMode = "WAL";
		Exception? ex = await Assert.CatchAsync<InvalidOperationException>(() => db.ApplySettingsAsync(original, target));
		Assert.That(ex!.Message, Is.EqualTo("SQLite keeps the journal mode MEMORY; WAL is not possible for this database."));
	}
}
