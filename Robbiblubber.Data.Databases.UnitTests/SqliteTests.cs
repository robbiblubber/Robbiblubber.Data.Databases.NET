namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Spellbook;



/// <summary>This class tests the SQLite provider and catalog.</summary>
[TestFixture]
public class SqliteTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL, email TEXT UNIQUE, created TEXT DEFAULT CURRENT_TIMESTAMP);
		CREATE TABLE "order item" (order_id INTEGER NOT NULL, line INTEGER NOT NULL, customer_id INTEGER REFERENCES customer (id),
								   total INTEGER GENERATED ALWAYS AS (line * 2) VIRTUAL, PRIMARY KEY (order_id, line)) WITHOUT ROWID;
		CREATE TABLE log (code TEXT NOT NULL, msg TEXT);
		CREATE UNIQUE INDEX ix_log_code ON log (code);
		CREATE TABLE plain (a TEXT);
		CREATE INDEX ix_plain_a ON plain (a);
		CREATE VIEW v_customer AS SELECT id, name FROM customer;
		CREATE TRIGGER tr_customer AFTER INSERT ON customer
		BEGIN
			INSERT INTO log (code, msg) VALUES (NEW.id, 'inserted; really');
		END;
		INSERT INTO customer (name, email) VALUES ('Alice', 'alice@example.org');
		INSERT INTO plain (a) VALUES ('x'), ('y');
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


	/// <summary>Creates the test databases.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		SqliteProvider archive = new() { File = Path.Combine(_Dir, "archive.db"), CreateIfMissing = true };
		await archive.OpenAsync();
		await _ExecuteAsync(archive, "CREATE TABLE old (id INTEGER PRIMARY KEY, data BLOB)");
		await archive.DisposeAsync();

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true, Attachments = ["archive=" + Path.Combine(_Dir, "archive.db")] };
		await _Provider.OpenAsync();
		await _ExecuteAsync(_Provider, _SCHEMA);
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
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(IDbProvider provider, string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(script));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Gets a child item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		return (await item.GetChildrenAsync()).Single(m => m.Name == name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a table or view of the main database.</summary>
	/// <param name="name">Name.</param>
	/// <param name="view">Determines if a view is requested.</param>
	/// <returns>Returns the item.</returns>
	private async Task<SqliteTableItem> _TableAsync(string name, bool view = false)
	{
		ICatalogItem folder = (await _Provider.Catalog.Items[0].GetChildrenAsync())[view ? 1 : 0];
		return (SqliteTableItem) await _ChildAsync(folder, name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the provider is discovered.</summary>
	[Test]
	public void Discover_FindsSqlite()
	{
		Assert.That(DbProviders.Discover(typeof(SqliteProvider).Assembly), Has.Some.InstanceOf<SqliteProviderDescriptor>());
		Assert.That(DbProviders.Create("SQLite"), Is.InstanceOf<SqliteProvider>());
		Assert.That(DbProviders.Find("sqlite")!.Language, Is.SameAs(SqliteLanguage.Instance));

		DbProviderDescriptor d = DbProviders.Find("sqlite")!;
		Assert.That(d.Vendor, Is.EqualTo("robbiblubber.org"));
		Assert.That(d.Description, Is.Not.Empty);
		Assert.That(d.HelpUrl, Is.EqualTo(new Uri("https://sqlite.org/lang.html")));
	}


	/// <summary>Tests that the settings survive saving and loading.</summary>
	[Test]
	public void SaveLoad_Settings()
	{
		SqliteProvider p = new() { Name = "Test", File = "x.db", ReadOnly = true, ForeignKeys = false, Attachments = ["a=a.db", "b=b.db"] };
		DdnElement e = Ddn.Create();
		p.Save(e);

		SqliteProvider q = (SqliteProvider) DbProviders.Load(e);
		Assert.That(q.File, Is.EqualTo("x.db"));
		Assert.That(q.ReadOnly, Is.True);
		Assert.That(q.ForeignKeys, Is.False);
		Assert.That(q.Attachments, Is.EqualTo(new[] { "a=a.db", "b=b.db" }));
		Assert.That(q.EnhancedConnectionString, Is.Empty);
	}


	/// <summary>Tests that with a connection string only the settings that do not belong to the connection are saved.</summary>
	[Test]
	public void SaveLoad_ConnectionString()
	{
		SqliteProvider p = new() { Name = "Test", File = "x.db", ReadOnly = true, Attachments = ["a=a.db"], EnhancedConnectionString = "Data Source=y.db;Default Timeout=60" };
		DdnElement e = Ddn.Create();
		p.Save(e);

		SqliteProvider q = (SqliteProvider) DbProviders.Load(e);
		Assert.That(q.EnhancedConnectionString, Is.EqualTo("Data Source=y.db;Default Timeout=60"));
		Assert.That(q.Name, Is.EqualTo("Test"));
		Assert.That(q.Attachments, Is.EqualTo(new[] { "a=a.db" }), "Attachments are not part of the connection string.");
		Assert.That(q.File, Is.Empty, "The file belongs to the connection.");
		Assert.That(q.ReadOnly, Is.False);
	}


	/// <summary>Tests that an enhanced connection string replaces the single settings.</summary>
	[Test]
	public async Task EnhancedConnectionString_IsUsed()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "connections.rqoon"));
		await using SqliteProvider p = new() { File = "ignored.db", EnhancedConnectionString = "Data Source=main.db;Mode=ReadOnly;Pooling=False" };
		file.Root.Add(p);

		Assert.That(p.ConnectionString, Does.Contain(Path.Combine(_Dir, "main.db")));
		Assert.That(p.ConnectionString, Does.Not.Contain("ignored.db"));

		await p.OpenAsync();
		SqlRun run = new("x");
		await run.CollectAsync(p.Descriptor.CreateInterpreter(p).ExecuteAsync("SELECT COUNT(*) FROM customer; DELETE FROM customer"));

		Assert.That(run.Tables[0].Rows[0][0], Is.EqualTo(1L));
		Assert.That(run.ErrorCount, Is.EqualTo(1));
	}


	/// <summary>Tests that a missing file is not created unless requested.</summary>
	[Test]
	public async Task Open_MissingFile_Fails()
	{
		string path = Path.Combine(_Dir, "missing.db");
		await using SqliteProvider p = new() { File = path };

		await Assert.CatchAsync<Exception>(() => p.OpenAsync());
		Assert.That(File.Exists(path), Is.False);
	}


	/// <summary>Tests that relative paths are resolved against the connection file.</summary>
	[Test]
	public void File_RelativeToConnectionFile()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "sub", "connections.rqoon"));
		SqliteProvider p = new() { File = "data.db" };
		file.Root.Add(p);

		Assert.That(p.ConnectionString, Does.Contain(Path.Combine(_Dir, "sub", "data.db")));
	}


	/// <summary>Tests that foreign keys are enforced and triggers work.</summary>
	[Test]
	public async Task ForeignKeysAndTriggers()
	{
		SqlRun run = new("x");
		await run.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync("INSERT INTO \"order item\" (order_id, line, customer_id) VALUES (1, 1, 999)"));
		Assert.That(run.ErrorCount, Is.EqualTo(1));

		run = await _ExecuteAsync(_Provider, "SELECT msg FROM log");
		Assert.That(run.Tables[0].Rows.Single()[0], Is.EqualTo("inserted; really"));
	}


	/// <summary>Tests the display names of databases in memory and with <c>file:</c> URIs.</summary>
	[Test]
	public async Task Catalog_DatabaseDisplayNames()
	{
		await using SqliteProvider p = new() { File = ":memory:", Attachments = ["x=file:data/x.db?mode=ro", "y=file::memory:?cache=shared"] };

		Assert.That(p.Catalog.Items.Select(m => m.DisplayName), Is.EqualTo(new[] { "main", "x (x.db)", "y" }));
		Assert.That(p.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { "main", "x", "y" }));
	}


	/// <summary>Tests attachments given as a file without an alias, and blank attachments.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Attachments_WithoutAlias()
	{
		await using SqliteProvider p = new() { File = ":memory:", Attachments = ["data/demo.db", "C:\\temp\\rqoon\\third.db", "file:data/other.db?mode=ro", "  ", "z = z.db"] };
		Assert.That(p.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { "main", "demo", "third", "other", "z" }));

		await using SqliteProvider q = new() { File = Path.Combine(_Dir, "plain.db"), CreateIfMissing = true, Attachments = [Path.Combine(_Dir, "archive.db"), ""] };
		await q.OpenAsync();
		SqlRun run = await _ExecuteAsync(q, "SELECT COUNT(*) FROM archive.old");
		Assert.That(run.Tables[0].Rows.Single()[0], Is.EqualTo(0L));

		await using SqliteProvider r = new() { File = ":memory:", Attachments = ["=x.db"] };
		Assert.That(() => r.Catalog.Items, Throws.TypeOf<FormatException>().With.Message.Contains("expected alias=file or file"));
	}


	/// <summary>Tests the databases, tables and views.</summary>
	[Test]
	public async Task Catalog_DatabasesTablesViews()
	{
		IReadOnlyList<ICatalogItem> dbs = _Provider.Catalog.Items;

		Assert.That(dbs.Select(m => m.Name), Is.EqualTo(new[] { "main", "archive" }));
		Assert.That(dbs.Select(m => m.DisplayName), Is.EqualTo(new[] { "main.db", "archive (archive.db)" }));
		Assert.That(dbs.Select(m => m.Kind), Is.All.EqualTo(CatalogKind.Database));
		Assert.That(dbs[0].QualifiedName, Is.Empty);

		IReadOnlyList<ICatalogItem> folders = await dbs[0].GetChildrenAsync();
		IReadOnlyList<ICatalogItem> tables = await folders[0].GetChildrenAsync();
		Assert.That(tables.Select(m => m.Name), Is.EqualTo(new[] { "customer", "log", "order item", "plain", "sqlite_schema" }));
		Assert.That(tables.Where(m => m.Flags.HasFlag(CatalogItemFlag.SYSTEM)).Select(m => m.Name), Is.EqualTo(new[] { "sqlite_schema" }));
		Assert.That(await tables[4].GetDefinitionAsync(), Does.StartWith("CREATE TABLE sqlite_schema (\n    type text,\n"));
		Assert.That((await (await tables[4].GetChildrenAsync())[0].GetChildrenAsync()).Select(m => m.Name),
					Is.EqualTo(new[] { "type", "name", "tbl_name", "rootpage", "sql" }));
		Assert.That(tables[4].Actions, Is.Empty);
		Assert.That((await folders[1].GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "v_customer" }));

		ICatalogItem old = (await (await dbs[1].GetChildrenAsync())[0].GetChildrenAsync()).Single(m => (!m.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
		Assert.That(old.QualifiedName, Is.EqualTo("archive.old"));

		SqliteTableItem orderItem = await _TableAsync("order item");
		Assert.That(orderItem.QualifiedName, Is.EqualTo("\"order item\""));
		Assert.That(orderItem.Query, Is.EqualTo("SELECT * FROM \"order item\""));
		Assert.That(orderItem.WithoutRowId, Is.True);
		Assert.That(await orderItem.GetDefinitionAsync(), Does.StartWith("CREATE TABLE \"order item\""));
	}


	/// <summary>Tests the columns and their flags.</summary>
	[Test]
	public async Task Catalog_Columns()
	{
		IReadOnlyList<IColumnItem> customer = await (await _TableAsync("customer")).GetColumnsAsync();
		Assert.That(customer.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "email", "created" }));
		Assert.That(customer[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY), Is.True);
		Assert.That(customer[1].Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(customer[2].Flags.HasFlag(CatalogItemFlag.UNIQUE), Is.True);
		Assert.That(customer[3].Default, Is.EqualTo("CURRENT_TIMESTAMP"));
		Assert.That(customer[1].QualifiedName, Is.EqualTo("customer.name"));
		Assert.That(customer[0].Ordinal, Is.EqualTo(1));

		IReadOnlyList<IColumnItem> orderItem = await (await _TableAsync("order item")).GetColumnsAsync();
		IColumnItem fk = orderItem.Single(m => m.Name == "customer_id");
		Assert.That(fk.Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);
		Assert.That(fk.ReferencedTable, Is.EqualTo("customer"));
		Assert.That(fk.ReferencedColumn, Is.EqualTo("id"));
		Assert.That(orderItem.Single(m => m.Name == "total").Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);

		IReadOnlyList<IColumnItem> view = await (await _TableAsync("v_customer", true)).GetColumnsAsync();
		Assert.That(view.Select(m => m.Name), Is.EqualTo(new[] { "id", "name" }));
	}


	/// <summary>Tests the columns that identify rows.</summary>
	[Test]
	public async Task Catalog_KeyColumns()
	{
		Assert.That(await (await _TableAsync("customer")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "id" }));
		Assert.That(await (await _TableAsync("order item")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "order_id", "line" }));
		Assert.That(await (await _TableAsync("log")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "code" }));
		Assert.That(await (await _TableAsync("plain")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "rowid" }));
		Assert.That(await (await _TableAsync("v_customer", true)).GetKeyColumnsAsync(), Is.Empty);
		Assert.That((await _TableAsync("v_customer", true)).IsUpdatable, Is.False);
	}


	/// <summary>Tests indexes and triggers.</summary>
	[Test]
	public async Task Catalog_IndexesAndTriggers()
	{
		IReadOnlyList<ICatalogItem> folders = await (await _TableAsync("customer")).GetChildrenAsync();
		Assert.That(folders, Has.Count.EqualTo(5));

		SqliteIndexItem auto = (SqliteIndexItem) (await folders[2].GetChildrenAsync()).Single();
		Assert.That(auto.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(auto.Flags.HasFlag(CatalogItemFlag.UNIQUE), Is.True);
		Assert.That(auto.Columns, Is.EqualTo(new[] { "email" }));
		Assert.That(auto.Actions.Select(m => m.Key), Is.EqualTo(new[] { "reindex" }));

		ICatalogItem trigger = (await folders[3].GetChildrenAsync()).Single();
		Assert.That(trigger.Kind, Is.EqualTo(CatalogKind.Trigger));
		Assert.That(await trigger.GetDefinitionAsync(), Does.Contain("tr_customer"));

		IReadOnlyList<ICatalogItem> plainFolders = await (await _TableAsync("plain")).GetChildrenAsync();
		ICatalogItem index = (await plainFolders[2].GetChildrenAsync()).Single();
		Assert.That(index.Name, Is.EqualTo("ix_plain_a"));
		Assert.That(index.Flags, Is.EqualTo(CatalogItemFlag.NONE));
		Assert.That(await index.GetDefinitionAsync(), Does.StartWith("CREATE INDEX"));
		Assert.That(index.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "reindex" }));
	}


	/// <summary>Tests explaining statements: plans as trees, bind variables, client commands and transaction control, no history.</summary>
	[Test]
	public async Task Interpreter_Explain()
	{
		ISqlInterpreter interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);
		Assert.That(interpreter.CanExplain, Is.True);
		interpreter.BindVariables.Set(SqlBindVariable.Parse("id", SqlBindType.AUTO, "1"));
		int executed = 0;
		interpreter.Executed += (s, e) => executed++;

		SqlRun run = new("explain");
		await run.CollectAsync(interpreter.ExecuteAsync("""
			SELECT * FROM customer WHERE id = :id;
			SELECT name FROM customer WHERE id IN (SELECT code FROM log) ORDER BY name;
			DELETE FROM plain;
			BEGIN;
			CREATE TABLE never (a);
			""", new SqlExecutionOptions { Explain = true }));

		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		List<SqlPlan> plans = run.Results.OfType<SqlPlan>().ToList();
		Assert.That(plans, Has.Count.EqualTo(4));
		Assert.That(plans[0].Nodes.Single().Text, Does.StartWith("SEARCH customer USING INTEGER PRIMARY KEY"));

		SqlPlanNode list = plans[1].Nodes.Single(m => m.Text.Contains("SUBQUERY"));
		Assert.That(list.Children.Single().Text, Does.Contain("log"));
		Assert.That(plans[1].ToText(), Does.Contain("\n  SCAN log"));
		Assert.That(plans[2].Statement!.Text, Does.StartWith("DELETE"));
		Assert.That(plans[3].Nodes, Is.Empty, "CREATE TABLE has no plan.");
		Assert.That(run.Results.OfType<SqlMessage>().Single().Text, Does.StartWith("Not explained"));

		Assert.That(_Provider.Transaction, Is.Null);
		Assert.That(executed, Is.Zero);
		Assert.That((await _ExecuteAsync(_Provider, "SELECT count(*) FROM plain")).Tables[0].Rows[0][0], Is.EqualTo(2L), "Nothing has been executed.");
		Assert.That((await _ExecuteAsync(_Provider, "SELECT count(*) FROM sqlite_master WHERE name = 'never'")).Tables[0].Rows[0][0], Is.EqualTo(0L));
	}


	/// <summary>Tests the integrity, quick and foreign key checks of a database and a table.</summary>
	[Test]
	public async Task Database_Check()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		Assert.That(await db.CheckAsync(SqliteCheckType.INTEGRITY), Is.Empty);
		Assert.That(await db.CheckAsync(SqliteCheckType.QUICK), Is.Empty);
		Assert.That(await db.CheckAsync(SqliteCheckType.INTEGRITY, "customer"), Is.Empty);
		Assert.That(await db.CheckAsync(SqliteCheckType.FOREIGN_KEYS), Is.Empty);

		await _ExecuteAsync(_Provider, """
			PRAGMA foreign_keys = OFF;
			CREATE TABLE orders (id INTEGER PRIMARY KEY, customer_id INTEGER, CONSTRAINT fk_customer FOREIGN KEY (customer_id) REFERENCES customer (id));
			INSERT INTO orders (id, customer_id) VALUES (7, 99), (8, 1);
			INSERT INTO "order item" (order_id, line, customer_id) VALUES (1, 1, 42);
			""");

		IReadOnlyList<SqliteCheckIssue> issues = await db.CheckAsync(SqliteCheckType.FOREIGN_KEYS);
		Assert.That(issues.Select(m => m.Table), Is.EquivalentTo(new[] { "orders", "order item" }));
		Assert.That(issues.All(m => m.Type == SqliteCheckType.FOREIGN_KEYS), Is.True);

		SqliteCheckIssue order = issues.Single(m => m.Table == "orders");
		Assert.That(order.RowId, Is.EqualTo(7));
		Assert.That(order.Message, Is.EqualTo("customer_id: no row in customer (id)."));
		Assert.That(issues.Single(m => m.Table == "order item").RowId, Is.Null, "WITHOUT ROWID tables have no rowid.");

		Assert.That((await db.CheckAsync(SqliteCheckType.FOREIGN_KEYS, "orders")).Select(m => m.RowId), Is.EqualTo(new long?[] { 7 }));
		Assert.That(await db.CheckAsync(SqliteCheckType.FOREIGN_KEYS, "customer"), Is.Empty);
		Assert.That(await db.CheckAsync(SqliteCheckType.INTEGRITY), Is.Empty);
	}


	/// <summary>Tests dropping constraints: the table is rebuilt without them, the table is reloaded.</summary>
	[Test]
	public async Task Constraint_Drop()
	{
		await _ExecuteAsync(_Provider, """
			CREATE TABLE orders (id INTEGER PRIMARY KEY, customer_id INTEGER, code TEXT CONSTRAINT uq_code UNIQUE, total INTEGER CHECK (total > 0),
								 CONSTRAINT fk_customer FOREIGN KEY (customer_id) REFERENCES customer (id));
			CREATE INDEX ix_orders_total ON orders (total);
			INSERT INTO orders (customer_id, code, total) VALUES (1, 'a', 5);
			""");
		_Provider.Catalog.Invalidate();

		SqliteTableItem orders = await _TableAsync("orders");
		ICatalogItem folder = (await orders.GetChildrenAsync())[1];
		List<ICatalogItem> cons = (await folder.GetChildrenAsync()).ToList();
		Assert.That(cons.Select(m => m.Actions.Select(n => n.Key).FirstOrDefault()), Is.EqualTo(new[] { null, "drop", "drop", "drop" }), "The primary key cannot be dropped.");

		ICatalogAction drop = cons[1].Actions.Single();
		Assert.That(drop.Options, Is.EqualTo(CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_OWNER));
		Assert.That(CatalogSqlAction.GetOwner(cons[1]), Is.SameAs(orders));
		string? sql = drop.GetSql(cons[1]);
		Assert.That(sql, Does.Contain("CREATE TABLE").And.Contain("ix_orders_total").And.Not.Contain("fk_customer").And.EndWith(";"));

		ICatalogItem column = (await (await orders.GetChildrenAsync())[0].GetChildrenAsync()).Single(m => m.Name == "customer_id");
		Assert.That(column.Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);

		await drop.ExecuteAsync(cons[1]);
		SqliteTableDefinition def = await orders.GetTableDefinitionAsync();
		Assert.That(def.ForeignKeys, Is.Empty);
		Assert.That(def.Uniques.Select(m => m.Name), Is.EqualTo(new[] { "uq_code" }));
		Assert.That(await orders.GetDependentStatementsAsync(), Has.Some.Contains("ix_orders_total"));

		column = (await (await orders.GetChildrenAsync())[0].GetChildrenAsync()).Single(m => m.Name == "customer_id");
		Assert.That(column.Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.False, "The table has been reloaded.");
		cons = (await folder.GetChildrenAsync()).ToList();
		Assert.That(cons.Select(m => m.Name), Is.EqualTo(new[] { "PRIMARY KEY (id)", "uq_code", "CHECK (total > 0)" }));

		await cons[2].Actions.Single().ExecuteAsync(cons[2]);
		Assert.That((await orders.GetTableDefinitionAsync()).Checks, Is.Empty);
		Assert.That((await _ExecuteAsync(_Provider, "SELECT code FROM orders")).Tables[0].Rows[0][0], Is.EqualTo("a"));

		Assert.That(async () => await cons[2].Actions.Single().ExecuteAsync(cons[2]), Throws.InvalidOperationException.With.Message.Contains("any more"));
	}


	/// <summary>Tests virtual table definitions: FTS5 tables with options, an external content table kept up to date by triggers,
	///          also in an attached database, R*Tree indexes; the errors of invalid definitions.</summary>
	[Test]
	public async Task VirtualTable_Create()
	{
		SqliteVirtualTableDefinition fts = new("main", "notes_fts");
		Assert.That(fts.Error, Is.EqualTo("Enter at least one column."));
		fts.Columns.AddRange(["title", "body", "tag"]);
		fts.UnindexedColumns.Add("TAG");
		fts.Tokenizer = "porter unicode61";
		fts.Prefix = " 2  3 ";
		fts.Detail = "Column";
		Assert.That(fts.Error, Is.Null);
		Assert.That(fts.GetCreateStatement(), Is.EqualTo("CREATE VIRTUAL TABLE notes_fts USING fts5(title, body, tag UNINDEXED, tokenize = 'porter unicode61', prefix = '2 3', detail = column)"));
		Assert.That(fts.GetStatements(), Has.Count.EqualTo(1));

		await _ExecuteAsync(_Provider, string.Join(";\n", fts.GetStatements()) + ";\n" +
										"INSERT INTO notes_fts (title, body, tag) VALUES ('Running', 'The dogs were running home', 'x'), ('Cats', 'Sleeping all day', 'y');");
		Assert.That((await _ExecuteAsync(_Provider, "SELECT title FROM notes_fts WHERE notes_fts MATCH 'run*'")).Tables[0].Rows.Select(m => m[0]),
					Is.EqualTo(new[] { "Running" }), "Porter stems, prefix query.");

		await _ExecuteAsync(_Provider, "CREATE TABLE archive.docs (id INTEGER PRIMARY KEY, title TEXT, body TEXT); INSERT INTO archive.docs (title, body) VALUES ('Alpha', 'first text'), ('Beta', 'second text');");
		SqliteVirtualTableDefinition ext = new("archive", "docs_fts") { Content = "docs", ContentRowId = "id", SyncTriggers = true };
		ext.Columns.AddRange(["title", "body"]);
		Assert.That(ext.Error, Is.Null);
		IReadOnlyList<string> statements = ext.GetStatements();
		Assert.That(statements[0], Is.EqualTo("CREATE VIRTUAL TABLE archive.docs_fts USING fts5(title, body, content = 'docs', content_rowid = 'id')"));
		Assert.That(statements.Skip(1).Take(3).Select(m => m.Split(' ')[2]), Is.EqualTo(new[] { "archive.docs_fts_ai", "archive.docs_fts_ad", "archive.docs_fts_au" }));
		Assert.That(statements[^1], Is.EqualTo("INSERT INTO archive.docs_fts(docs_fts) VALUES ('rebuild')"));
		await ((CatalogBase) _Provider.Catalog).ExecuteScriptAsync(statements);

		async Task<object?[]> search(string query)
		{
			return (await _ExecuteAsync(_Provider, "SELECT rowid FROM archive.docs_fts WHERE docs_fts MATCH '" + query + "' ORDER BY rowid")).Tables[0].Rows.Select(m => m[0]).ToArray();
		}
		Assert.That(await search("text"), Is.EqualTo(new object[] { 1L, 2L }), "The index is built from the rows of the content table.");
		await _ExecuteAsync(_Provider, "INSERT INTO archive.docs (title, body) VALUES ('Gamma', 'third words'); UPDATE archive.docs SET body = 'changed' WHERE id = 1; DELETE FROM archive.docs WHERE id = 2;");
		Assert.That(await search("text"), Is.Empty);
		Assert.That(await search("words"), Is.EqualTo(new object[] { 3L }));
		Assert.That(await search("changed"), Is.EqualTo(new object[] { 1L }));

		SqliteVirtualTableDefinition none = new(null, "tags_fts") { Content = string.Empty };
		none.Columns.Add("tag");
		Assert.That(none.GetCreateStatement(), Is.EqualTo("CREATE VIRTUAL TABLE tags_fts USING fts5(tag, content = '')"));
		none.SyncTriggers = true;
		Assert.That(none.Error, Is.EqualTo("Triggers need a content table."));

		SqliteVirtualTableDefinition rtree = new(null, "boxes", SqliteVirtualTableModule.RTREE);
		rtree.Columns.AddRange(["id", "min_x", "max_x"]);
		rtree.AuxiliaryColumns.Add("label");
		Assert.That(rtree.Error, Is.Null);
		Assert.That(rtree.GetCreateStatement(), Is.EqualTo("CREATE VIRTUAL TABLE boxes USING rtree(id, min_x, max_x, +label)"));
		await _ExecuteAsync(_Provider, rtree.GetCreateStatement() + "; INSERT INTO boxes VALUES (1, 0, 10, 'a'), (2, 20, 30, 'b');");
		Assert.That((await _ExecuteAsync(_Provider, "SELECT label FROM boxes WHERE min_x <= 5 AND max_x >= 5")).Tables[0].Rows[0][0], Is.EqualTo("a"));

		rtree.Module = SqliteVirtualTableModule.RTREE_I32;
		rtree.Name = "cells";
		rtree.Columns.AddRange(["min_y", "max_y"]);
		Assert.That(rtree.GetCreateStatement(), Does.StartWith("CREATE VIRTUAL TABLE cells USING rtree_i32(id, min_x, max_x, min_y, max_y"));
		await _ExecuteAsync(_Provider, rtree.GetCreateStatement());

		_Provider.Catalog.Invalidate();
		SqliteTableItem boxes = await _TableAsync("boxes");
		Assert.That(boxes.TableType, Is.EqualTo("virtual"));
		Assert.That((await _ChildAsync(_Provider.Catalog.Items[0], "Tables")).GetChildrenAsync().Result.Where(m => m.Name.StartsWith("notes_fts_")).All(m => m.Flags.HasFlag(CatalogItemFlag.SYSTEM)), Is.True,
					"The shadow tables are system tables.");

		rtree.Columns.RemoveAt(4);
		Assert.That(rtree.Error, Does.StartWith("An R*Tree has an id column"));
		fts.Columns.Add("rank");
		Assert.That(fts.Error, Is.EqualTo("The column name rank is reserved."));
		fts.Columns.RemoveAt(3);
		fts.UnindexedColumns.Add("other");
		Assert.That(fts.Error, Is.EqualTo("The unindexed column other is no column of the table."));
		fts.UnindexedColumns.RemoveAt(1);
		fts.Prefix = "2 x";
		Assert.That(fts.Error, Does.StartWith("The prefix lengths"));
		fts.Prefix = null;
		fts.Detail = "partial";
		Assert.That(fts.Error, Is.EqualTo("The detail is full, column or none."));
		fts.Detail = null;
		fts.Columns.Add("Title");
		Assert.That(fts.Error, Is.EqualTo("The column title occurs twice."));
		fts.Name = " ";
		Assert.That(fts.Error, Is.EqualTo("Enter a name."));
	}


	/// <summary>Tests attaching and detaching databases while the provider is open: the connection, the catalog connection and
	///          clones see them, the catalog shows them; errors for invalid aliases, other files and open transactions.</summary>
	[Test]
	public async Task Provider_AttachDetach()
	{
		string extra = Path.Combine(_Dir, "extra.db");
		await using(SqliteProvider p = new() { File = extra, CreateIfMissing = true })
		{
			await p.OpenAsync();
			await _ExecuteAsync(p, "CREATE TABLE extra_table (a INTEGER); INSERT INTO extra_table VALUES (42);");
		}

		ICatalogItem main = _Provider.Catalog.Items[0], archive = _Provider.Catalog.Items[1];
		Assert.That(await (await _ChildAsync(archive, "Tables")).GetChildrenAsync(), Is.Not.Empty, "The catalog connection is open.");

		await _Provider.AttachAsync(" extra ", extra);
		Assert.That(_Provider.Attachments[^1], Is.EqualTo("extra=" + extra));
		Assert.That(_Provider.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { "main", "archive", "extra" }));
		Assert.That(_Provider.Catalog.Items[0], Is.SameAs(main), "Unchanged databases are kept.");
		Assert.That(_Provider.Catalog.Items[1], Is.SameAs(archive));

		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[2];
		Assert.That(db.IsAttached, Is.True);
		Assert.That(((SqliteDatabaseItem) main).IsAttached, Is.False);
		Assert.That(db.File, Is.EqualTo(extra));
		Assert.That((await (await _ChildAsync(db, "Tables")).GetChildrenAsync()).Select(m => m.Name), Has.Member("extra_table"));
		Assert.That((await _ExecuteAsync(_Provider, "SELECT a FROM extra.extra_table")).Tables[0].Rows[0][0], Is.EqualTo(42L));

		await _Provider.AttachAsync("EXTRA", extra);
		Assert.That(_Provider.Attachments, Has.Length.EqualTo(2), "Attaching the same file again changes nothing.");
		Assert.That(async () => await _Provider.AttachAsync("extra", Path.Combine(_Dir, "archive.db")), Throws.InvalidOperationException.With.Message.Contains("extra"));
		Assert.That(async () => await _Provider.AttachAsync("main", extra), Throws.TypeOf<FormatException>());
		Assert.That(async () => await _Provider.AttachAsync("a.b", extra), Throws.TypeOf<FormatException>());
		Assert.That(async () => await _Provider.AttachAsync("x", " "), Throws.TypeOf<FormatException>());

		await using(IDbProvider clone = _Provider.Clone())
		{
			await clone.OpenAsync();
			Assert.That((await _ExecuteAsync(clone, "SELECT a FROM extra.extra_table")).Tables[0].Rows[0][0], Is.EqualTo(42L), "Clones attach it when they are opened.");
		}

		await _Provider.BeginTransactionAsync();
		Assert.That(async () => await _Provider.DetachAsync("extra"), Throws.InvalidOperationException);
		await _Provider.RollbackAsync();

		await _Provider.DetachAsync("Extra");
		Assert.That(_Provider.Attachments, Is.EqualTo(new[] { "archive=" + Path.Combine(_Dir, "archive.db") }));
		Assert.That(_Provider.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { "main", "archive" }));
		SqlRun run = new("SELECT a FROM extra.extra_table");
		await run.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(run.Script));
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(await _Provider.Catalog.FindAsync("extra.extra_table", CatalogKind.Table), Is.Null);
		await _Provider.DetachAsync("extra");

		SqliteProvider closed = new() { File = extra };
		await closed.AttachAsync("other", "other.db");
		Assert.That(closed.Attachments, Is.EqualTo(new[] { "other=other.db" }), "A closed provider only remembers the database.");
		await closed.DetachAsync("other");
		Assert.That(closed.Attachments, Is.Empty);
	}


	/// <summary>Tests the folders Referenced by and Uses: tables with foreign keys, views and triggers of other objects refer to an
	///          object, views use the tables and views they select from; references find their targets.</summary>
	[Test]
	public async Task Catalog_References()
	{
		await _ExecuteAsync(_Provider, """
			CREATE TABLE client (id INTEGER PRIMARY KEY, name TEXT);
			CREATE TABLE purchase (id INTEGER PRIMARY KEY, customer_id INTEGER REFERENCES client (id), billing_id INTEGER REFERENCES Client (id));
			CREATE TABLE journal (msg TEXT);
			CREATE VIEW v_client AS SELECT c.name, 'purchase' AS label FROM client c;
			CREATE VIEW v_purchase AS SELECT o.id, v.name FROM purchase o JOIN v_client v ON v.name IS NOT NULL;
			CREATE TRIGGER tr_purchase AFTER INSERT ON purchase BEGIN INSERT INTO journal (msg) SELECT name FROM client WHERE id = NEW.customer_id; END;
			CREATE TRIGGER tr_client AFTER DELETE ON client BEGIN DELETE FROM journal; END;
			""");
		_Provider.Catalog.Invalidate();

		SqliteTableItem client = await _TableAsync("client");
		CatalogFolder folder = (CatalogFolder) (await client.GetChildrenAsync()).Single(m => m.Name == "Referenced by");
		Assert.That(folder.ContentKind, Is.EqualTo(CatalogKind.Reference));

		List<SqliteReferenceItem> refs = (await folder.GetChildrenAsync()).Cast<SqliteReferenceItem>().ToList();
		Assert.That(refs.Select(m => m.Name), Is.EqualTo(new[] { "purchase", "v_client", "tr_purchase" }), "Triggers on the table itself are in its triggers folder.");
		Assert.That(refs.Select(m => m.TargetKind), Is.EqualTo(new[] { CatalogKind.Table, CatalogKind.View, CatalogKind.Trigger }));
		Assert.That(refs.All(m => m.Kind == CatalogKind.Reference), Is.True);
		Assert.That(refs.Select(m => new DefaultProviderVisuals("test").GetIconKey(m)), Is.EqualTo(new[] { "table", "view", "trigger" }));
		Assert.That(refs[0].Columns, Is.EqualTo(new[] { "customer_id", "billing_id" }));
		Assert.That(refs[0].QualifiedName, Is.EqualTo("purchase"));
		Assert.That(await refs[0].GetDefinitionAsync(), Does.StartWith("CREATE TABLE purchase"));
		Assert.That((await refs[2].GetPropertiesAsync()).Single(m => m.Key == "table").Value, Is.EqualTo("purchase"));

		SqliteTableItem purchase = await _TableAsync("purchase");
		Assert.That(await refs[0].GetTargetAsync(), Is.SameAs(purchase));
		Assert.That(await refs[1].GetTargetAsync(), Is.SameAs(await _TableAsync("v_client", true)));
		ICatalogItem? trigger = await refs[2].GetTargetAsync();
		Assert.That(trigger, Is.InstanceOf<SqliteTriggerItem>());
		Assert.That(((SqliteTriggerItem) trigger!).Table, Is.SameAs(purchase));

		IReadOnlyList<ICatalogItem> log = await (await purchase.GetChildrenAsync()).Single(m => m.Name == "Referenced by").GetChildrenAsync();
		Assert.That(log.Select(m => m.Name), Is.EqualTo(new[] { "v_purchase" }), "The string 'purchase' and the ON clause of its trigger do not count.");
		log = await (await (await _TableAsync("journal")).GetChildrenAsync()).Single(m => m.Name == "Referenced by").GetChildrenAsync();
		Assert.That(log.Select(m => m.Name), Is.EqualTo(new[] { "tr_client", "tr_purchase" }));

		SqliteTableItem view = await _TableAsync("v_purchase", true);
		IReadOnlyList<ICatalogItem> uses = await (await view.GetChildrenAsync()).Single(m => m.Name == "Uses").GetChildrenAsync();
		Assert.That(uses.Select(m => m.Name), Is.EqualTo(new[] { "purchase", "v_client" }));
		Assert.That(uses.Cast<IReferenceItem>().Select(m => m.TargetKind), Is.EqualTo(new[] { CatalogKind.Table, CatalogKind.View }));
		Assert.That(await ((IReferenceItem) uses[1]).GetTargetAsync(), Is.SameAs(await _TableAsync("v_client", true)));

		uses = await (await (await _TableAsync("v_client", true)).GetChildrenAsync()).Single(m => m.Name == "Uses").GetChildrenAsync();
		Assert.That(uses.Select(m => m.Name), Is.EqualTo(new[] { "client" }));

		await _ExecuteAsync(_Provider, "DROP VIEW v_purchase");
		purchase.Invalidate();
		log = await (await purchase.GetChildrenAsync()).Single(m => m.Name == "Referenced by").GetChildrenAsync();
		Assert.That(log, Is.Empty);
		Assert.That(await refs[1].GetTargetAsync(), Is.Not.Null);
	}


	/// <summary>Tests the constraints folder: primary key, foreign keys, UNIQUE and CHECK constraints, also those declared with a
	///          column.</summary>
	[Test]
	public async Task Catalog_Constraints()
	{
		await _ExecuteAsync(_Provider, """
			CREATE TABLE orders (id INTEGER PRIMARY KEY, customer_id INTEGER NOT NULL, code TEXT CONSTRAINT uq_code UNIQUE ON CONFLICT REPLACE,
								 total INTEGER DEFAULT 1 CHECK (total > 0),
								 CONSTRAINT fk_customer FOREIGN KEY (customer_id) REFERENCES customer (id) ON DELETE CASCADE,
								 CHECK (total   <   1000000 AND   customer_id IS NOT NULL AND code IS NOT NULL AND code <> 'none'))
			""");
		_Provider.Catalog.Invalidate();

		SqliteTableItem orders = await _TableAsync("orders");
		IReadOnlyList<ICatalogItem> folders = await orders.GetChildrenAsync();
		Assert.That(folders.Select(m => m.Name), Is.EqualTo(new[] { "Columns", "Constraints", "Indexes", "Triggers", "Referenced by" }));

		List<IConstraintItem> cons = (await folders[1].GetChildrenAsync()).Cast<IConstraintItem>().ToList();
		Assert.That(cons.Select(m => m.ConstraintType), Is.EqualTo(new[] { CatalogConstraintType.PRIMARY_KEY, CatalogConstraintType.FOREIGN_KEY,
																					 CatalogConstraintType.UNIQUE, CatalogConstraintType.CHECK, CatalogConstraintType.CHECK }));
		Assert.That(cons.All(m => m.Kind == CatalogKind.Constraint), Is.True);
		Assert.That(cons.Select(m => m.Name), Is.EqualTo(new[] { "PRIMARY KEY (id)", "fk_customer", "uq_code", "CHECK (total > 0)",
																  "CHECK (total < 1000000 AND customer_id IS NOT NULL AND…)" }));
		Assert.That(cons.Select(m => m.IsNamed), Is.EqualTo(new[] { false, true, true, false, false }));

		Assert.That(cons[0].Columns, Is.EqualTo(new[] { "id" }));
		Assert.That(await cons[0].GetDefinitionAsync(), Is.EqualTo("PRIMARY KEY (id)"));

		Assert.That(cons[1].Columns, Is.EqualTo(new[] { "customer_id" }));
		Assert.That(cons[1].ReferencedColumns, Is.EqualTo(new[] { "id" }));
		Assert.That(cons[1].QualifiedName, Is.EqualTo(SqliteLanguage.Instance.QuoteIdentifier("fk_customer")));
		Assert.That(await cons[1].GetDefinitionAsync(), Does.StartWith("CONSTRAINT fk_customer FOREIGN KEY (customer_id) REFERENCES customer (id)"));
		Assert.That((await cons[1].GetPropertiesAsync()).Single(m => m.Key == "ondelete").Value, Is.EqualTo("CASCADE"));
		ICatalogItem? customer = await _Provider.Catalog.FindAsync(cons[1].ReferencedTable!, CatalogKind.Table);
		Assert.That(customer?.Name, Is.EqualTo("customer"));

		Assert.That(cons[2].Columns, Is.EqualTo(new[] { "code" }));
		Assert.That(await cons[2].GetDefinitionAsync(), Is.EqualTo("CONSTRAINT uq_code UNIQUE (code) ON CONFLICT REPLACE"));
		Assert.That(cons[2].ReferencedTable, Is.Null);

		Assert.That(cons[3].Columns, Is.Empty);
		Assert.That(cons[3].Expression, Is.EqualTo("total > 0"));
		Assert.That(await cons[3].GetDefinitionAsync(), Is.EqualTo("CHECK (total > 0)"));
		Assert.That((await cons[3].GetPropertiesAsync()).Single(m => m.Key == "condition").Value, Is.EqualTo("total > 0"));

		DefaultProviderVisuals visuals = new("test");
		Assert.That(cons.Select(m => visuals.GetIconKey(m)), Is.EqualTo(new[] { "constraint_pk", "constraint_fk", "constraint_unique", "constraint", "constraint" }));

		Assert.That(await (await (await _TableAsync("plain")).GetChildrenAsync())[1].GetChildrenAsync(), Is.Empty);
		Assert.That((await (await _TableAsync("v_customer", true)).GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "Columns", "Triggers", "Uses", "Referenced by" }));
	}


	/// <summary>Tests that table definitions in a single line are formatted with a line per column, and that definitions with line
	///          breaks are kept.</summary>
	[Test]
	public async Task Catalog_TableDefinitionFormat()
	{
		Assert.That(await (await _TableAsync("customer")).GetDefinitionAsync(),
					Is.EqualTo("CREATE TABLE customer (\n    id INTEGER PRIMARY KEY,\n    name TEXT NOT NULL,\n    email TEXT UNIQUE,\n" +
							   "    created TEXT DEFAULT CURRENT_TIMESTAMP\n)"));

		string? item = await (await _TableAsync("order item")).GetDefinitionAsync();
		Assert.That(item, Does.StartWith("CREATE TABLE \"order item\" (order_id INTEGER NOT NULL,"));
		Assert.That(item, Does.EndWith("WITHOUT ROWID"));
	}


	/// <summary>Tests the definitions of columns and of automatic indexes.</summary>
	[Test]
	public async Task Catalog_ColumnAndAutoIndexDefinitions()
	{
		Assert.That(await (await _Provider.Catalog.FindAsync("customer.email", CatalogKind.Column))!.GetDefinitionAsync(), Is.EqualTo("email TEXT UNIQUE"));
		Assert.That(await (await _Provider.Catalog.FindAsync("customer.created", CatalogKind.Column))!.GetDefinitionAsync(),
					Is.EqualTo("created TEXT DEFAULT CURRENT_TIMESTAMP"));
		Assert.That(await (await _Provider.Catalog.FindAsync("\"order item\".total", CatalogKind.Column))!.GetDefinitionAsync(),
					Is.EqualTo("total INTEGER GENERATED ALWAYS AS (line * 2) VIRTUAL"));
		Assert.That(await (await _Provider.Catalog.FindAsync("v_customer.name", CatalogKind.Column))!.GetDefinitionAsync(), Does.StartWith("name"));

		IReadOnlyList<ICatalogItem> folders = await (await _TableAsync("customer")).GetChildrenAsync();
		string? auto = await (await folders[2].GetChildrenAsync()).Single().GetDefinitionAsync();
		Assert.That(auto, Does.StartWith("-- "));
		Assert.That(auto, Does.Contain("CREATE UNIQUE INDEX").And.EndWith("ON customer (email);"));
	}


	/// <summary>Tests finding items by qualified name.</summary>
	[Test]
	public async Task Catalog_Find()
	{
		Assert.That((await _Provider.Catalog.FindAsync("\"order item\"", CatalogKind.Table))?.Name, Is.EqualTo("order item"));
		Assert.That((await _Provider.Catalog.FindAsync("CUSTOMER.name", CatalogKind.Column))?.Name, Is.EqualTo("name"));
		Assert.That((await _Provider.Catalog.FindAsync("archive.old", CatalogKind.Table))?.Name, Is.EqualTo("old"));
		Assert.That(await _Provider.Catalog.FindAsync("missing", CatalogKind.Table), Is.Null);
	}


	/// <summary>Tests the properties of a database.</summary>
	[Test]
	public async Task Catalog_DatabaseProperties()
	{
		IReadOnlyList<CatalogProperty> props = await _Provider.Catalog.Items[0].GetPropertiesAsync();

		Assert.That(props.Single(m => m.Key == "file").Value, Is.EqualTo(Path.Combine(_Dir, "main.db")));
		Assert.That((long) props.Single(m => m.Key == "pagesize").Value!, Is.GreaterThan(0));
		Assert.That(props.Single(m => m.Key == "encoding").Value, Is.EqualTo("UTF-8"));
	}


	/// <summary>Tests the definitions of the main and of an attached database.</summary>
	[Test]
	public async Task Catalog_DatabaseDefinition()
	{
		string? main = await _Provider.Catalog.Items.Single(m => m.Name == "main").GetDefinitionAsync();
		string? archive = await _Provider.Catalog.Items.Single(m => m.Name == "archive").GetDefinitionAsync();

		Assert.That(main, Does.Not.Contain("ATTACH"));
		Assert.That(main, Does.Contain(Path.Combine(_Dir, "main.db")));
		Assert.That(main, Does.Contain("encoding UTF-8"));
		Assert.That(main, Does.Contain("PRAGMA main.journal_mode = "));
		Assert.That(main, Does.Contain("PRAGMA main.auto_vacuum = NONE;"));
		Assert.That(main, Does.Contain("PRAGMA main.user_version = 0;"));
		Assert.That(archive, Does.StartWith("ATTACH DATABASE '" + Path.Combine(_Dir, "archive.db") + "' AS archive;"));
		Assert.That(archive, Does.Contain("PRAGMA archive.application_id = 0;"));
	}


	/// <summary>Tests the drop and truncate actions.</summary>
	[Test]
	public async Task Actions_DropAndTruncate()
	{
		SqliteTableItem plain = await _TableAsync("plain");
		ICatalogAction drop = plain.Actions.Single(m => m.Key == "drop");

		Assert.That(drop.Options.HasFlag(CatalogActionOption.CONFIRM), Is.True);
		Assert.That(drop.GetSql(plain), Is.EqualTo("DROP TABLE plain"));
		await drop.ExecuteAsync(plain);
		Assert.That((await plain.Parent!.GetChildrenAsync()).Select(m => m.Name), Does.Not.Contain("plain"));

		SqliteTableItem log = await _TableAsync("log");
		await log.Actions.Single(m => m.Key == "truncate").ExecuteAsync(log);
		SqlRun run = await _ExecuteAsync(_Provider, "SELECT COUNT(*) FROM log");
		Assert.That(run.Tables[0].Rows[0][0], Is.EqualTo(0L));

		SqliteTableItem view = await _TableAsync("v_customer", true);
		Assert.That(view.Actions.Single().GetSql(view), Is.EqualTo("DROP VIEW v_customer"));
	}


	/// <summary>Tests that a running statement is cancelled and the interpreter can execute again.</summary>
	[Test]
	public async Task Interpreter_Cancel()
	{
		ISqlInterpreter interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);
		Assert.That(interpreter, Is.InstanceOf<SqliteInterpreter>());

		using CancellationTokenSource cts = new(500);
		SqlRun run = new("WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT COUNT(*) FROM n;");
		Task task = run.CollectAsync(interpreter.ExecuteAsync(run.Script, null, cts.Token), cts.Token);

		Assert.That(await Task.WhenAny(task, Task.Delay(10000)), Is.SameAs(task));
		Assert.That(run.IsCancelled, Is.True);
		Assert.That(run.ErrorCount, Is.EqualTo(0));

		run = new("SELECT 42;");
		await run.CollectAsync(interpreter.ExecuteAsync(run.Script));
		Assert.That(run.Tables[0].Rows[0][0], Is.EqualTo(42L));
	}


	/// <summary>Tests the bulk insert: its own transaction, commit interval, rollback, the failing row, the busy interpreter, the
	///          transaction of the interpreter and the base implementation with several rows per statement.</summary>
	[Test]
	public async Task Interpreter_BulkInsert()
	{
		ISqlInterpreter interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);
		async Task<long> count(string sql)
		{
			SqlRun run = await _ExecuteAsync(_Provider, sql);
			return (long) run.Tables[0].Rows[0][0]!;
		}

		await using(ISqlBulkInsert bulk = await interpreter.BeginBulkInsertAsync("plain", ["a"]))
		{
			Assert.Multiple(() =>
			{
				Assert.That(bulk, Is.InstanceOf<SqliteBulkInsert>());
				Assert.That(bulk.OwnsTransaction, Is.True);
				Assert.That(bulk.Columns.Single().Name, Is.EqualTo("a"));
				Assert.That(bulk.Columns.Single().Type, Is.EqualTo(typeof(string)));
				Assert.That(interpreter.IsBusy, Is.True);
				Assert.That(() => interpreter.ExecuteAsync("SELECT 1"), Throws.InvalidOperationException);
			});
			for(int i = 0; i < 5; i++) { await bulk.WriteAsync(["b" + i]); }
			Assert.That(bulk.RowCount, Is.EqualTo(5));
			Assert.That(async () => await bulk.WriteAsync(["x", "y"]), Throws.ArgumentException);
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(5L));
			Assert.That(bulk.CommittedCount, Is.EqualTo(5));
			Assert.That(async () => await bulk.WriteAsync(["x"]), Throws.InvalidOperationException);
		}
		Assert.Multiple(async () =>
		{
			Assert.That(interpreter.IsBusy, Is.False);
			Assert.That(_Provider.Transaction, Is.Null);
			Assert.That(await count("SELECT COUNT(*) FROM plain"), Is.EqualTo(7L));
			SqlTransactionLogEntry change = interpreter.TransactionLog.Entries.Single(m => m.Kind == SqlTransactionLogEntryKind.CHANGE);
			Assert.That(change.RowsAffected, Is.EqualTo(5L));
			Assert.That(change.Statement!.Text, Does.StartWith("INSERT INTO plain (a)"));
		});

		await using(ISqlBulkInsert bulk = await interpreter.BeginBulkInsertAsync("plain", ["a"]))
		{
			await bulk.WriteAsync(["z"]);
		}
		Assert.That(await count("SELECT COUNT(*) FROM plain"), Is.EqualTo(7L));

		await using(ISqlBulkInsert bulk = await interpreter.BeginBulkInsertAsync("log", ["code", "msg"], new SqlBulkOptions() { CommitInterval = 2 }))
		{
			await bulk.WriteAsync(["c1", null]);
			await bulk.WriteAsync(["c2", null]);
			await bulk.WriteAsync(["c3", null]);
			SqlBulkInsertException? ex = await Assert.ThrowsAsync<SqlBulkInsertException>(async () => await bulk.WriteAsync(["c3", "duplicate"]));
			Assert.Multiple(() =>
			{
				Assert.That(ex!.FirstRow, Is.EqualTo(3));
				Assert.That(ex.Count, Is.EqualTo(1));
				Assert.That(ex.InnerException, Is.InstanceOf<System.Data.Common.DbException>());
				Assert.That(bulk.CommittedCount, Is.EqualTo(2));
			});
			Assert.That(async () => await bulk.CompleteAsync(), Throws.InvalidOperationException);
		}
		Assert.That(await count("SELECT COUNT(*) FROM log WHERE code LIKE 'c%'"), Is.EqualTo(2L));
		Assert.That(_Provider.Transaction, Is.Null);

		interpreter.TransactionMode = SqlTransactionMode.MANUAL;
		await using(ISqlBulkInsert bulk = await interpreter.BeginBulkInsertAsync("plain", ["a"]))
		{
			Assert.That(bulk.OwnsTransaction, Is.False);
			await bulk.WriteAsync(["m1"]);
			await bulk.WriteAsync(["m2"]);
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(2L));
			Assert.That(bulk.CommittedCount, Is.EqualTo(0));
		}
		Assert.That(_Provider.Transaction, Is.Not.Null);
		Assert.That(interpreter.TransactionLog.Entries[^1].RowsAffected, Is.EqualTo(2L));
		Assert.That(interpreter.TransactionLog.OpenCount, Is.EqualTo(1));
		await _Provider.RollbackAsync();
		interpreter.TransactionMode = SqlTransactionMode.AUTO_COMMIT;
		Assert.That(await count("SELECT COUNT(*) FROM plain"), Is.EqualTo(7L));

		SqlInterpreter generic = new(_Provider);
		await using(ISqlBulkInsert bulk = await generic.BeginBulkInsertAsync("plain", ["a"], new SqlBulkOptions() { BatchSize = 3 }))
		{
			Assert.That(bulk, Is.Not.InstanceOf<SqliteBulkInsert>());
			for(int i = 0; i < 7; i++) { await bulk.WriteAsync(["g" + i]); }
			Assert.That(bulk.RowCount, Is.EqualTo(6));
			Assert.That(await bulk.FlushAsync(), Is.EqualTo(7L));
			Assert.That(bulk.CommittedCount, Is.Zero);
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(7L));
		}
		Assert.That(await count("SELECT COUNT(*) FROM plain WHERE a LIKE 'g%'"), Is.EqualTo(7L));

		await using(ISqlBulkInsert bulk = await generic.BeginBulkInsertAsync("log", ["code"], new SqlBulkOptions() { BatchSize = 3 }))
		{
			await bulk.WriteAsync(["d1"]);
			await bulk.WriteAsync(["d2"]);
			await bulk.WriteAsync(["d3"]);
			await bulk.WriteAsync(["d4"]);
			await bulk.WriteAsync(["d1"]);
			SqlBulkInsertException? ex = await Assert.ThrowsAsync<SqlBulkInsertException>(async () => await bulk.WriteAsync(["d6"]));
			Assert.That(ex!.FirstRow, Is.EqualTo(3));
			Assert.That(ex.Count, Is.EqualTo(3));
		}
		Assert.That(await count("SELECT COUNT(*) FROM log WHERE code LIKE 'd%'"), Is.EqualTo(0L));

		Assert.That(async () => await interpreter.BeginBulkInsertAsync("plain", []), Throws.ArgumentException);
		Assert.That(async () => await interpreter.BeginBulkInsertAsync("missing", ["a"]), Throws.InstanceOf<System.Data.Common.DbException>());
		Assert.That(interpreter.IsBusy, Is.False);
		Assert.That(_Provider.Transaction, Is.Null);
	}


	/// <summary>Tests the reader of the interpreter: values, the transaction, statements without rows, cancelling.</summary>
	[Test]
	public async Task Interpreter_Reader()
	{
		ISqlInterpreter interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);

		await using(ISqlRowReader reader = await interpreter.OpenReaderAsync("SELECT id, name, NULL AS empty FROM customer"))
		{
			Assert.That(reader.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "empty" }));
			Assert.That(interpreter.IsBusy, Is.True);
			object?[]? row = await reader.ReadAsync();
			Assert.That(row, Is.EqualTo(new object?[] { 1L, "Alice", null }));
			Assert.That(await reader.ReadAsync(), Is.Null);
			Assert.That(reader.RowCount, Is.EqualTo(1));
		}
		Assert.That(interpreter.IsBusy, Is.False);

		await _Provider.BeginTransactionAsync();
		await _ExecuteAsync(_Provider, "INSERT INTO plain (a) VALUES ('t')");
		await using(ISqlRowReader reader = await interpreter.OpenReaderAsync("SELECT COUNT(*) FROM plain"))
		{
			Assert.That((await reader.ReadAsync())![0], Is.EqualTo(3L));
		}
		await _Provider.RollbackAsync();

		await using(ISqlRowReader reader = await interpreter.OpenReaderAsync("UPDATE plain SET a = a"))
		{
			Assert.That(reader.Columns, Is.Empty);
			Assert.That(await reader.ReadAsync(), Is.Null);
		}

		using(CancellationTokenSource cts = new(300))
		{
			Task<ISqlRowReader> open = interpreter.OpenReaderAsync("WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT COUNT(*) FROM n", cts.Token);
			Assert.That(await Task.WhenAny(open, Task.Delay(10000)), Is.SameAs(open));
			Assert.That(async () => await open, Throws.InstanceOf<OperationCanceledException>());
		}
		await using(ISqlRowReader reader = await interpreter.OpenReaderAsync("SELECT a FROM plain"))
		{
			using CancellationTokenSource cts = new();
			cts.Cancel();
			Assert.That(async () => await reader.ReadAsync(cts.Token), Throws.InstanceOf<OperationCanceledException>());
		}
		Assert.That(interpreter.IsBusy, Is.False);
		Assert.That(async () => await interpreter.OpenReaderAsync("SELECT * FROM missing"), Throws.InstanceOf<System.Data.Common.DbException>());
		Assert.That(interpreter.IsBusy, Is.False);
	}
}
