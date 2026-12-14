namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the SELECT statements of the explorer and the join keys from foreign keys.</summary>
[TestFixture]
public class SqlSelectScriptTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE "app user" (id INTEGER PRIMARY KEY, name TEXT);
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL, parent_id INTEGER REFERENCES customer);
		CREATE TABLE product (code TEXT PRIMARY KEY, name TEXT);
		CREATE TABLE "order item" (order_id INTEGER NOT NULL, line INTEGER NOT NULL, customer_id INTEGER NOT NULL REFERENCES customer (id),
								   product_code TEXT REFERENCES product, created_by INTEGER REFERENCES "app user" (id),
								   changed_by INTEGER REFERENCES "app user", PRIMARY KEY (order_id, line));
		CREATE TABLE shipment (id INTEGER PRIMARY KEY, order_id INTEGER, line INTEGER, FOREIGN KEY (order_id, line) REFERENCES "order item");
		CREATE TABLE plain (x);
		CREATE VIEW v_customer AS SELECT id, name FROM customer;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider.</summary>
	private SqliteProvider _Provider = null!;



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

		SqlRun run = new(_SCHEMA);
		await run.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(_SCHEMA));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
	}


	/// <summary>Closes the provider and deletes the temporary directory.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		await _Provider.DisposeAsync();
		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a table or view.</summary>
	/// <param name="name">Name.</param>
	/// <param name="view">Determines if the object is a view.</param>
	/// <returns>Returns the item.</returns>
	private async Task<ITableItem> _TableAsync(string name, bool view = false)
	{
		ICatalogItem folder = (await _Provider.Catalog.Items[0].GetChildrenAsync())[view ? 1 : 0];
		return (ITableItem) (await folder.GetChildrenAsync()).Single(m => m.Name == name);
	}


	/// <summary>Creates the statement for a table and joins its lines with \n.</summary>
	/// <param name="name">Name of the table.</param>
	/// <param name="joins">Determines if the referenced tables are joined.</param>
	/// <param name="view">Determines if the object is a view.</param>
	/// <returns>Returns the statement.</returns>
	private async Task<string> _SelectAsync(string name, bool joins, bool view = false)
	{
		string rval = await SqlSelectScript.CreateAsync(await _TableAsync(name, view), SqliteLanguage.Instance, joins);
		return rval.Replace(Environment.NewLine, "\n");
	}


	/// <summary>Executes a statement and returns the number of errors.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the error messages.</returns>
	private async Task<string[]> _ErrorsAsync(string sql)
	{
		SqlRun run = new(sql);
		await run.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(sql));
		return run.Results.OfType<SqlError>().Select(m => m.Message).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the aliases of tables.</summary>
	[Test]
	public void Alias()
	{
		Assert.That(SqlSelectScript.GetAlias("customer", []), Is.EqualTo("c"));
		Assert.That(SqlSelectScript.GetAlias("order item", []), Is.EqualTo("oi"));
		Assert.That(SqlSelectScript.GetAlias("order_item", []), Is.EqualTo("oi"));
		Assert.That(SqlSelectScript.GetAlias("OrderItem", []), Is.EqualTo("oi"));
		Assert.That(SqlSelectScript.GetAlias("customer", ["C", "c2"]), Is.EqualTo("c3"));
		Assert.That(SqlSelectScript.GetAlias("123", []), Is.EqualTo("t"));
		Assert.That(SqlSelectScript.GetAlias("order", [], SqliteLanguage.Instance), Is.EqualTo("o"));
		Assert.That(SqlSelectScript.GetAlias("all sales", [], SqliteLanguage.Instance), Is.EqualTo("as2"), "AS is a keyword.");
	}


	/// <summary>Tests the join keys: one per column, composite keys to a primary key with several columns.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task JoinKeys()
	{
		ITableItem item = await _TableAsync("order item");
		ITableItem user = await _TableAsync("app user");
		ITableItem shipment = await _TableAsync("shipment");
		ITableItem customer = await _TableAsync("customer");

		IReadOnlyList<SqlJoinKey> keys = SqlJoinKey.Find(await item.GetColumnsAsync(), user, await user.GetColumnsAsync());
		Assert.That(keys.Select(m => m.ToString()), Is.EqualTo(new[] { "(created_by) → (id)", "(changed_by) → (id)" }));
		Assert.That(keys[0].IsOptional, Is.True);
		Assert.That(keys[1].GetCondition(SqliteLanguage.Instance, "oi", "u"), Is.EqualTo("oi.changed_by = u.id"));
		Assert.That(keys[1].GetCondition(SqliteLanguage.Instance, "order item", "app user", true), Is.EqualTo("\"app user\".id = \"order item\".changed_by"));

		keys = SqlJoinKey.Find(await shipment.GetColumnsAsync(), item, await item.GetColumnsAsync());
		Assert.That(keys.Single().ToString(), Is.EqualTo("(order_id, line) → (order_id, line)"));
		Assert.That(keys[0].GetCondition(SqliteLanguage.Instance, "s", "oi"), Is.EqualTo("s.order_id = oi.order_id AND s.line = oi.line"));

		keys = SqlJoinKey.Find(await item.GetColumnsAsync(), customer, await customer.GetColumnsAsync());
		Assert.That(keys.Single().IsOptional, Is.False, "customer_id is NOT NULL.");
		Assert.That(SqlJoinKey.Find(await customer.GetColumnsAsync(), item, await item.GetColumnsAsync()), Is.Empty);
		Assert.That(SqlJoinKey.References((await item.GetColumnsAsync()).Single(m => m.Name == "created_by"), user), Is.True);
	}


	/// <summary>Tests a SELECT without joins, also of a view, and if tables have foreign keys.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Select()
	{
		Assert.That(await _SelectAsync("customer", false), Is.EqualTo("SELECT id,\n       name,\n       parent_id\nFROM customer;"));
		Assert.That(await _SelectAsync("order item", false), Does.StartWith("SELECT order_id,\n").And.EndWith("\nFROM \"order item\";"));
		Assert.That(await _SelectAsync("v_customer", false, true), Is.EqualTo("SELECT id,\n       name\nFROM v_customer;"));
		Assert.That(await _SelectAsync("plain", true), Is.EqualTo("SELECT x\nFROM plain;"), "Without foreign keys there is no alias.");

		Assert.That((await _TableAsync("order item")).HasForeignKeys, Is.True);
		Assert.That((await _TableAsync("customer")).HasForeignKeys, Is.True);
		Assert.That((await _TableAsync("plain")).HasForeignKeys, Is.False);
		Assert.That((await _TableAsync("product")).HasForeignKeys, Is.False);
		Assert.That((await _TableAsync("v_customer", true)).HasForeignKeys, Is.False);
	}


	/// <summary>Tests a SELECT with joins: JOIN and LEFT JOIN, two keys to the same table, aliases of names that are taken.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Select_Joins()
	{
		string sql = await _SelectAsync("order item", true);
		string[] expected = ["SELECT oi.order_id,",
							 "       oi.line,",
							 "       oi.customer_id,",
							 "       oi.product_code,",
							 "       oi.created_by,",
							 "       oi.changed_by,",
							 "       c.name,",
							 "       c.parent_id,",
							 "       p.name AS product_name,",
							 "       au.name AS app_user_name,",
							 "       au2.name AS au2_name",
							 "FROM \"order item\" oi",
							 "JOIN customer c ON c.id = oi.customer_id",
							 "LEFT JOIN product p ON p.code = oi.product_code",
							 "LEFT JOIN \"app user\" au ON au.id = oi.created_by",
							 "LEFT JOIN \"app user\" au2 ON au2.id = oi.changed_by;"];
		Assert.That(sql.Split('\n'), Is.EqualTo(expected));
		Assert.That(await _ErrorsAsync(sql), Is.Empty);
	}


	/// <summary>Tests a SELECT with a join to the table itself and with a key of several columns.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Select_Joins_SelfAndComposite()
	{
		string sql = await _SelectAsync("customer", true);
		Assert.That(sql, Is.EqualTo("SELECT c.id,\n       c.name,\n       c.parent_id,\n       c2.name AS customer_name,\n       c2.parent_id AS customer_parent_id\n" +
									"FROM customer c\nLEFT JOIN customer c2 ON c2.id = c.parent_id;"));
		Assert.That(await _ErrorsAsync(sql), Is.Empty);

		sql = await _SelectAsync("shipment", true);
		Assert.That(sql, Does.EndWith("FROM shipment s\nLEFT JOIN \"order item\" oi ON oi.order_id = s.order_id AND oi.line = s.line;"));
		Assert.That(sql, Does.Contain("oi.customer_id,").And.Not.Contain("oi.line,"));
		Assert.That(await _ErrorsAsync(sql), Is.Empty);
	}
}
