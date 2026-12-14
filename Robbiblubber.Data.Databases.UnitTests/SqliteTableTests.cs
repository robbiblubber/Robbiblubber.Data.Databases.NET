namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the definitions of SQLite tables and changing tables with ALTER TABLE and rebuilds.</summary>
[TestFixture]
public class SqliteTableTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		PRAGMA foreign_keys = ON;
		CREATE TABLE customer (id INTEGER PRIMARY KEY AUTOINCREMENT, name VARCHAR(50) NOT NULL, email VARCHAR(100) UNIQUE, created TIMESTAMP DEFAULT CURRENT_TIMESTAMP, CHECK (length(name) > 0));
		CREATE TABLE orders (id INTEGER PRIMARY KEY, customer_id INTEGER NOT NULL REFERENCES customer (id) ON DELETE CASCADE, total DECIMAL(10,2) DEFAULT 0, CONSTRAINT ck_total CHECK (total >= 0));
		CREATE INDEX ix_orders ON orders (customer_id);
		CREATE UNIQUE INDEX ux_customer ON customer (name);
		CREATE VIEW v_orders AS SELECT c.name, o.total FROM customer c JOIN orders o ON o.customer_id = c.id;
		CREATE TRIGGER tr_customer AFTER UPDATE OF name ON customer BEGIN SELECT NEW.name; END;
		INSERT INTO customer (name, email) VALUES ('Alice', 'alice@example.com'), ('Bob', 'bob@example.com');
		INSERT INTO orders (customer_id, total) VALUES (1, 42.5), (2, 17);
		CREATE TABLE pair (a INT, b TEXT COLLATE NOCASE, c INT AS (a * 2) STORED, PRIMARY KEY (a, b) ON CONFLICT REPLACE,
						   FOREIGN KEY (a) REFERENCES orders (id) DEFERRABLE INITIALLY DEFERRED) WITHOUT ROWID, STRICT;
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


	/// <summary>Gets a table of the main database, with a fresh catalog.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the item.</returns>
	private async Task<SqliteTableItem> _TableAsync(string name)
	{
		_Provider.Catalog.Invalidate();
		ICatalogItem folder = (await _Provider.Catalog.Items[0].GetChildrenAsync())[0];
		return (SqliteTableItem) (await folder.GetChildrenAsync()).Single(m => m.Name == name);
	}


	/// <summary>Gets the definition of a table.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the definition.</returns>
	private async Task<SqliteTableDefinition> _DefinitionAsync(string name)
	{
		return await (await _TableAsync(name)).GetTableDefinitionAsync();
	}


	/// <summary>Changes a table and fails on errors.</summary>
	/// <param name="name">Name of the table.</param>
	/// <param name="change">Change of the definition.</param>
	/// <returns>Returns the statements of the change.</returns>
	private async Task<IReadOnlyList<string>> _ApplyAsync(string name, Action<SqliteTableDefinition> change)
	{
		SqliteTableItem table = await _TableAsync(name);
		SqliteTableDefinition original = await table.GetTableDefinitionAsync();
		SqliteTableDefinition target = original.Clone();
		change(target);

		IReadOnlyList<string> rval = target.GetStatements(original, await table.GetDependentStatementsAsync());
		await ((SqliteCatalog) _Provider.Catalog).ApplyTableAsync(original, target);

		return rval;
	}


	/// <summary>Changes a table and expects an error.</summary>
	/// <param name="name">Name of the table.</param>
	/// <param name="change">Change of the definition.</param>
	/// <returns>Returns the error message.</returns>
	private async Task<string> _FailAsync(string name, Action<SqliteTableDefinition> change)
	{
		SqliteTableDefinition original = await _DefinitionAsync(name);
		SqliteTableDefinition target = original.Clone();
		change(target);

		Exception? ex = await Assert.CatchAsync(() => ((SqliteCatalog) _Provider.Catalog).ApplyTableAsync(original, target));
		return ex!.Message;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests reading table definitions and writing them as CREATE TABLE.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Parse_Render()
	{
		SqliteTableDefinition customer = await _DefinitionAsync("customer");
		Assert.That(customer.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "email", "created" }));
		Assert.That(customer.Columns.Select(m => m.OriginalName), Is.EqualTo(new[] { "id", "name", "email", "created" }));
		Assert.That(customer.PrimaryKey, Is.EqualTo(new[] { "id" }));
		Assert.That(customer.IsAutoIncrement, Is.True);
		Assert.That(customer.Uniques.Single().Columns, Is.EqualTo(new[] { "email" }));
		Assert.That(customer.Checks.Single().Expression, Is.EqualTo("length(name) > 0"));
		Assert.That(customer.Columns[3].Default, Is.EqualTo("CURRENT_TIMESTAMP"));
		Assert.That(customer.Error, Is.Null);
		Assert.That(customer.GetCreateStatement(), Is.EqualTo("CREATE TABLE customer (\n    id INTEGER PRIMARY KEY AUTOINCREMENT,\n    name VARCHAR(50) NOT NULL,\n" +
															 "    email VARCHAR(100),\n    created TIMESTAMP DEFAULT CURRENT_TIMESTAMP,\n    UNIQUE (email),\n" +
															 "    CHECK (length(name) > 0)\n)"));

		SqliteTableDefinition orders = await _DefinitionAsync("orders");
		Assert.That(orders.Checks.Single().Name, Is.EqualTo("ck_total"));
		Assert.That(orders.ForeignKeys.Single().Columns, Is.EqualTo(new[] { "customer_id" }));
		Assert.That(orders.ForeignKeys.Single().Table, Is.EqualTo("customer"));
		Assert.That(orders.ForeignKeys.Single().OnDelete, Is.EqualTo("CASCADE"));

		SqliteTableDefinition pair = await _DefinitionAsync("pair");
		Assert.That(pair.IsStrict, Is.True);
		Assert.That(pair.IsWithoutRowId, Is.True);
		Assert.That(pair.PrimaryKey, Is.EqualTo(new[] { "a", "b" }));
		Assert.That(pair.PrimaryKeyConflict, Is.EqualTo("ON CONFLICT REPLACE"));
		Assert.That(pair.Columns[1].Collation, Is.EqualTo("NOCASE"));
		Assert.That(pair.Columns[2].Generated, Is.EqualTo("a * 2"));
		Assert.That(pair.Columns[2].IsStored, Is.True);
		Assert.That(pair.ForeignKeys.Single().Options, Is.EqualTo("DEFERRABLE INITIALLY DEFERRED"));
		Assert.That(pair.GetCreateStatement(), Does.EndWith(") WITHOUT ROWID, STRICT"));

		foreach(SqliteTableDefinition i in new[] { customer, orders, pair })
		{
			Assert.That(i.GetStatements(SqliteTableDefinition.Parse(i.GetCreateStatement())), Is.Empty);
		}
	}


	/// <summary>Tests the errors of definitions.</summary>
	[Test]
	public void Error()
	{
		SqliteTableDefinition d = new(null, "t");
		Assert.That(d.Error, Is.EqualTo("Add at least one column."));

		d.Columns.Add(new SqliteColumnDefinition("a", "TEXT"));
		Assert.That(d.Error, Is.Null);

		d.Columns.Add(new SqliteColumnDefinition("A", "TEXT"));
		Assert.That(d.Error, Is.EqualTo("The column a occurs twice."));
		d.Columns.RemoveAt(1);

		d.Uniques.Add(new SqliteUniqueConstraint(["x"]));
		Assert.That(d.Error, Is.EqualTo("A constraint refers to the unknown column x."));
		d.Uniques.Clear();

		d.IsWithoutRowId = true;
		Assert.That(d.Error, Is.EqualTo("A table WITHOUT ROWID needs a primary key."));
		d.IsWithoutRowId = false;

		d.IsAutoIncrement = true;
		d.PrimaryKey.Add("a");
		Assert.That(d.Error, Is.EqualTo("AUTOINCREMENT needs a primary key of one INTEGER column and a row ID."));
		d.Columns[0].Type = "INTEGER";
		Assert.That(d.Error, Is.Null);

		d.IsStrict = true;
		d.Columns.Add(new SqliteColumnDefinition("v", "VARCHAR(10)"));
		Assert.That(d.Error, Is.EqualTo("In a STRICT table the type of v must be INT, INTEGER, REAL, TEXT, BLOB or ANY."));

		d.Name = " ";
		Assert.That(d.Error, Is.EqualTo("Enter a name."));
	}


	/// <summary>Tests renaming a column in a definition: constraints and generated expressions follow.</summary>
	[Test]
	public void RenameColumn()
	{
		SqliteTableDefinition d = SqliteTableDefinition.Parse("CREATE TABLE t (a INT PRIMARY KEY, b INT UNIQUE, c INT AS (b + 1), CHECK (b > 0), FOREIGN KEY (b) REFERENCES t (a))");

		d.RenameColumn(d.Columns[1], "bb");
		d.RenameColumn(d.Columns[0], "aa");

		Assert.That(d.PrimaryKey, Is.EqualTo(new[] { "aa" }));
		Assert.That(d.Uniques.Single().Columns, Is.EqualTo(new[] { "bb" }));
		Assert.That(d.Checks.Single().Expression, Is.EqualTo("bb > 0"));
		Assert.That(d.Columns[2].Generated, Is.EqualTo("bb + 1"));
		Assert.That(d.ForeignKeys.Single().Columns, Is.EqualTo(new[] { "bb" }));
		Assert.That(d.ForeignKeys.Single().ReferencedColumns, Is.EqualTo(new[] { "aa" }));
		Assert.That(d.Error, Is.Null);
	}


	/// <summary>Tests adding, renaming and dropping columns with ALTER TABLE.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Alter_Columns()
	{
		IReadOnlyList<string> statements = await _ApplyAsync("customer", m =>
		{
			m.RenameColumn(m.Columns.Single(n => n.Name == "email"), "mail");
			m.Columns.Add(new SqliteColumnDefinition("phone", "TEXT") { Default = "'-'" });
		});
		Assert.That(statements, Is.EqualTo(new[] { "ALTER TABLE customer RENAME COLUMN email TO mail", "ALTER TABLE customer ADD COLUMN phone TEXT DEFAULT '-'" }));
		Assert.That(await _RowsAsync("SELECT id, mail, phone FROM customer"), Is.EqualTo(new[] { "1,alice@example.com,-", "2,bob@example.com,-" }));

		statements = await _ApplyAsync("customer", m => m.Columns.RemoveAll(n => n.Name == "phone"));
		Assert.That(statements, Is.EqualTo(new[] { "ALTER TABLE customer DROP COLUMN phone" }));

		statements = await _ApplyAsync("orders", m => m.Name = "purchase");
		Assert.That(statements, Is.EqualTo(new[] { "ALTER TABLE orders RENAME TO purchase" }));
		Assert.That(await _RowsAsync("SELECT count(*) FROM v_orders"), Is.EqualTo(new[] { "2" }));
	}


	/// <summary>Tests a rebuild: changed type, dropped column and new name; data, indexes, triggers, views and foreign keys are kept.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rebuild()
	{
		SqliteTableDefinition original = await _DefinitionAsync("customer");
		SqliteTableDefinition target = original.Clone();
		target.Columns.Single(m => m.Name == "name").Type = "TEXT";
		target.Columns.RemoveAll(m => m.Name == "created");
		target.Name = "client";
		Assert.That(target.RequiresRebuild(original), Is.True);

		IReadOnlyList<string> statements = await _ApplyAsync("customer", m =>
		{
			m.Columns.Single(n => n.Name == "name").Type = "TEXT";
			m.Columns.RemoveAll(n => n.Name == "created");
			m.Name = "client";
		});
		Assert.That(statements[0], Is.EqualTo("PRAGMA foreign_keys = OFF"));
		Assert.That(statements[1], Is.EqualTo("ALTER TABLE customer RENAME TO client"));
		Assert.That(statements, Does.Contain("INSERT INTO _rqoon_new_client (id, name, email) SELECT id, name, email FROM client"));
		Assert.That(statements, Does.Contain("CREATE UNIQUE INDEX ux_customer ON client (name)"));
		Assert.That(statements[^2], Is.EqualTo("PRAGMA foreign_key_check"));
		Assert.That(statements[^1], Is.EqualTo("PRAGMA foreign_keys = ON"));

		Assert.That(await _RowsAsync("SELECT * FROM client"), Is.EqualTo(new[] { "1,Alice,alice@example.com", "2,Bob,bob@example.com" }));
		Assert.That(await _RowsAsync("SELECT name FROM sqlite_master WHERE tbl_name = 'client' ORDER BY name"),
					Is.EqualTo(new[] { "client", "sqlite_autoindex_client_1", "tr_customer", "ux_customer" }));
		Assert.That(await _RowsAsync("SELECT * FROM v_orders"), Is.EqualTo(new[] { "Alice,42.5", "Bob,17" }));
		Assert.That((await _DefinitionAsync("orders")).ForeignKeys.Single().Table, Is.EqualTo("client"));
		Assert.That(await _RowsAsync("PRAGMA foreign_keys"), Is.EqualTo(new[] { "1" }));
		Assert.That(await _RowsAsync("SELECT seq FROM sqlite_sequence WHERE name = 'client'"), Is.EqualTo(new[] { "2" }));
	}


	/// <summary>Tests moving a column and changing STRICT and WITHOUT ROWID tables.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rebuild_Reorder()
	{
		await _ExecuteAsync("INSERT INTO pair (a, b) VALUES (1, 'x')");
		await _ApplyAsync("pair", m =>
		{
			SqliteColumnDefinition c = m.Columns[2];
			m.Columns.RemoveAt(2);
			m.Columns.Insert(0, c);
		});

		SqliteTableDefinition pair = await _DefinitionAsync("pair");
		Assert.That(pair.Columns.Select(m => m.Name), Is.EqualTo(new[] { "c", "a", "b" }));
		Assert.That(pair.IsStrict && pair.IsWithoutRowId, Is.True);
		Assert.That(await _RowsAsync("SELECT c, a, b FROM pair"), Is.EqualTo(new[] { "2,1,x" }));
	}


	/// <summary>Tests that failed changes are rolled back: foreign key violation, broken view, dropped indexed column, NOT NULL without default.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rebuild_Errors()
	{
		Assert.That(await _FailAsync("orders", m => m.ForeignKeys[0].Table = "missing"),
					Is.EqualTo("The rows violate a foreign key: a row of orders refers to a missing row of missing."));
		Assert.That(await _FailAsync("orders", m => { m.Checks.Clear(); m.Columns.RemoveAll(n => n.Name == "total"); }),
					Does.StartWith("The view v_orders does not work after the change:"));
		Assert.That(await _FailAsync("customer", m => m.Columns.RemoveAll(n => n.Name == "name")),
					Does.StartWith("The column name is used by the index ux_customer."));
		Assert.That(await _FailAsync("customer", m => m.Columns.Add(new SqliteColumnDefinition("z", "TEXT") { IsNotNull = true })), Does.Contain("NOT NULL"));

		SqliteTableDefinition orders = await _DefinitionAsync("orders");
		Assert.That(orders.ForeignKeys.Single().Table, Is.EqualTo("customer"));
		Assert.That(orders.Columns.Select(m => m.Name), Does.Contain("total"));
		Assert.That((await _DefinitionAsync("customer")).Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "email", "created" }));
		Assert.That(await _RowsAsync("SELECT count(*) FROM sqlite_master WHERE name LIKE '_rqoon%'"), Is.EqualTo(new[] { "0" }));
		Assert.That(await _RowsAsync("PRAGMA foreign_keys"), Is.EqualTo(new[] { "1" }));
	}


	/// <summary>Tests creating a table from a definition.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Create()
	{
		SqliteTableDefinition d = new("main", "item");
		d.Columns.Add(new SqliteColumnDefinition("id", "INTEGER"));
		d.Columns.Add(new SqliteColumnDefinition("customer_id", "INTEGER") { IsNotNull = true });
		d.Columns.Add(new SqliteColumnDefinition("label", "TEXT") { Default = "''", Collation = "NOCASE" });
		d.PrimaryKey.Add("id");
		d.IsAutoIncrement = true;
		d.ForeignKeys.Add(new SqliteForeignKey(["customer_id"], "customer") { OnDelete = "SET NULL" });

		Assert.That(d.GetStatements(null), Is.EqualTo(new[] { "CREATE TABLE item (\n    id INTEGER PRIMARY KEY AUTOINCREMENT,\n    customer_id INTEGER NOT NULL,\n" +
															  "    label TEXT DEFAULT '' COLLATE NOCASE,\n    FOREIGN KEY (customer_id) REFERENCES customer ON DELETE SET NULL\n)" }));
		await ((SqliteCatalog) _Provider.Catalog).ApplyTableAsync(null, d);

		SqliteTableDefinition p = await _DefinitionAsync("item");
		Assert.That(p.GetCreateStatement(), Is.EqualTo(d.GetCreateStatement()));
	}


	/// <summary>Tests the dependents of a table and the Drop action of columns.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Dependents_DropColumn()
	{
		SqliteTableItem customer = await _TableAsync("customer");
		Assert.That(await customer.GetDependentStatementsAsync(), Is.EqualTo(new[] { "CREATE UNIQUE INDEX ux_customer ON customer (name)",
																				   "CREATE TRIGGER tr_customer AFTER UPDATE OF name ON customer BEGIN SELECT NEW.name; END" }));

		ICatalogItem columns = (await customer.GetChildrenAsync()).OfType<CatalogFolder>().Single(m => m.ContentKind == CatalogKind.Column);
		ICatalogItem created = (await columns.GetChildrenAsync()).Single(m => m.Name == "created");
		ICatalogAction drop = created.Actions.Single(m => m.Key == "drop");
		Assert.That(drop.Options.HasFlag(CatalogActionOption.DESTRUCTIVE), Is.True);
		Assert.That(drop.Options.HasFlag(CatalogActionOption.REFRESH_OWNER), Is.True);
		Assert.That(CatalogSqlAction.GetOwner(created), Is.SameAs(customer));

		await drop.ExecuteAsync(created);
		Assert.That((await _DefinitionAsync("customer")).Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "email" }));

		SqliteTableItem view = (SqliteTableItem) (await (await _Provider.Catalog.Items[0].GetChildrenAsync())[1].GetChildrenAsync()).Single();
		ICatalogItem viewColumn = (await (await view.GetChildrenAsync()).OfType<CatalogFolder>().Single(m => m.ContentKind == CatalogKind.Column).GetChildrenAsync())[0];
		Assert.That(viewColumn.Actions, Is.Empty);
	}


	/// <summary>Tests renaming a table in the table properties while a trigger of another table has an error.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rename_FaultyTrigger()
	{
		await _ExecuteAsync("CREATE TABLE plain (a TEXT); CREATE INDEX ix_plain ON plain (a); CREATE TRIGGER tr_plain AFTER INSERT ON plain BEGIN SELECT 1; END; " +
							"CREATE TABLE junk (x); CREATE TRIGGER faulty AFTER DELETE ON junk BEGIN SELECT missing.x FROM junk; END; INSERT INTO plain VALUES ('v')");

		Assert.That(await _ApplyAsync("plain", m => m.Name = "plain2"), Is.EqualTo(new[] { "ALTER TABLE plain RENAME TO plain2" }));
		Assert.That(await _RowsAsync("SELECT tbl_name FROM sqlite_master WHERE name IN ('ix_plain', 'tr_plain')"), Is.EqualTo(new[] { "plain2", "plain2" }));
		Assert.That(await _RowsAsync("PRAGMA legacy_alter_table"), Is.EqualTo(new[] { "0" }));

		await _ApplyAsync("plain2", m => { m.Name = "plain3"; m.Columns[0].Type = "VARCHAR(10)"; });
		Assert.That(await _RowsAsync("SELECT a FROM plain3"), Is.EqualTo(new[] { "v" }));
		Assert.That(await _RowsAsync("SELECT tbl_name FROM sqlite_master WHERE name IN ('ix_plain', 'tr_plain')"), Is.EqualTo(new[] { "plain3", "plain3" }));

		Assert.That(await _FailAsync("customer", m => m.Name = "client"), Does.Contain("faulty (trigger)").And.Contain("missing.x"));
		Assert.That(await _FailAsync("plain3", m => m.RenameColumn(m.Columns[0], "b")), Does.Contain("faulty (trigger)"));
		Assert.That(await _RowsAsync("SELECT count(*) FROM sqlite_master WHERE name = 'customer'"), Is.EqualTo(new[] { "1" }));
		Assert.That(await _RowsAsync("PRAGMA legacy_alter_table"), Is.EqualTo(new[] { "0" }));
	}
}
