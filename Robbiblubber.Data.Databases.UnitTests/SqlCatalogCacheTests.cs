namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="SqlCatalogCache"/> with a SQLite catalog.</summary>
[TestFixture]
public class SqlCatalogCacheTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
		CREATE TABLE "order item" (order_id INTEGER NOT NULL, line INTEGER NOT NULL, customer_id INTEGER REFERENCES customer (id),
								   PRIMARY KEY (order_id, line));
		CREATE VIEW v_customer AS SELECT id, name FROM customer;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider.</summary>
	private SqliteProvider _Provider = null!;

	/// <summary>Cache.</summary>
	private SqlCatalogCache _Cache = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the test databases and the cache.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		SqliteProvider archive = new() { File = Path.Combine(_Dir, "archive.db"), CreateIfMissing = true };
		await archive.OpenAsync();
		await _ExecuteAsync(archive, "CREATE TABLE old (id INTEGER PRIMARY KEY, data BLOB); CREATE TABLE customer (id INTEGER)");
		await archive.DisposeAsync();

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true, Attachments = ["archive=" + Path.Combine(_Dir, "archive.db")] };
		await _Provider.OpenAsync();
		await _ExecuteAsync(_Provider, _SCHEMA);

		_Cache = new(_Provider.Catalog);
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
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _ExecuteAsync(IDbProvider provider, string script)
	{
		SqlRun run = new(script);
		await run.CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(script));

		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the objects and containers of the catalog.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Objects()
	{
		Assert.That(_Cache.IsLoaded, Is.False);
		await _Cache.LoadAsync();
		Assert.That(_Cache.IsLoaded, Is.True);

		IReadOnlyList<ICatalogItem> objects = await _Cache.GetObjectsAsync();
		Assert.That(objects.Where(SqlCatalogCache.IsTable).Select(m => m.Name), Is.SupersetOf(new[] { "customer", "order item", "old" }));
		Assert.That(objects.Where(SqlCatalogCache.IsView).Select(m => m.Name), Is.EqualTo(new[] { "v_customer" }));
		Assert.That(objects.All(SqlCatalogCache.IsRelation), Is.True);

		IReadOnlyList<ICatalogItem> containers = await _Cache.GetContainersAsync();
		Assert.That(containers.Select(m => m.Name), Is.SupersetOf(new[] { "main", "archive" }));
		Assert.That(containers.Any(m => SqlCatalogCache.IsKind(m, CatalogKind.Folder)), Is.False);
	}


	/// <summary>Tests finding objects and containers by their names.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Find()
	{
		ICatalogItem? item = await _Cache.FindObjectAsync(["ORDER ITEM"]);
		Assert.That(item!.Name, Is.EqualTo("order item"));

		item = await _Cache.FindObjectAsync(["archive", "customer"]);
		Assert.That(SqlCatalogCache.GetContainer(item!)!.Name, Is.EqualTo("archive"));

		item = await _Cache.FindObjectAsync(["main", "customer"]);
		Assert.That(SqlCatalogCache.GetContainer(item!)!.Name, Is.EqualTo("main"));

		Assert.That(await _Cache.FindObjectAsync(["v_customer"], SqlCatalogCache.IsTable), Is.Null);
		Assert.That(await _Cache.FindObjectAsync(["nothing"]), Is.Null);
		Assert.That(await _Cache.FindObjectAsync(["main", "old"]), Is.Null);

		ICatalogItem? archive = await _Cache.FindContainerAsync(["ARCHIVE"]);
		Assert.That(archive, Is.Not.Null);
		Assert.That((await _Cache.GetObjectsAsync(archive!)).Select(m => m.Name), Is.SupersetOf(new[] { "old", "customer" }).And.No.Member("v_customer"));
	}


	/// <summary>Tests the columns of tables and views.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Columns()
	{
		ICatalogItem item = (await _Cache.FindObjectAsync(["order item"]))!;

		IReadOnlyList<IColumnItem> columns = await _Cache.GetColumnsAsync(item);
		Assert.That(columns.Select(m => m.Name), Is.EqualTo(new[] { "order_id", "line", "customer_id" }));

		IColumnItem fk = columns.Single(m => m.Name == "customer_id");
		Assert.That(fk.ReferencedTable, Is.EqualTo("customer"));
		Assert.That(fk.ReferencedColumn, Is.EqualTo("id"));

		Assert.That(_Cache.TryGetColumns(item)!.Select(m => m.Name), Is.EqualTo(columns.Select(m => m.Name)));
		Assert.That((await _Cache.GetColumnsAsync((await _Cache.FindObjectAsync(["v_customer"]))!)).Select(m => m.Name),
					Is.EqualTo(new[] { "id", "name" }));
		Assert.That(await _Cache.GetColumnsAsync((await _Cache.FindContainerAsync(["main"]))!), Is.Empty);
	}


	/// <summary>Tests that the cache sees new objects after the catalog or the cache has been invalidated.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Invalidate()
	{
		await _Cache.LoadAsync();
		await _ExecuteAsync(_Provider, "CREATE TABLE fresh (a TEXT)");
		Assert.That(await _Cache.FindObjectAsync(["fresh"]), Is.Null);

		_Provider.Catalog.Invalidate();
		Assert.That(await _Cache.FindObjectAsync(["fresh"]), Is.Not.Null);

		await _ExecuteAsync(_Provider, "DROP TABLE fresh");
		_Provider.Catalog.Invalidate();
		_Cache.Invalidate();
		Assert.That(await _Cache.FindObjectAsync(["fresh"]), Is.Null);
	}
}
