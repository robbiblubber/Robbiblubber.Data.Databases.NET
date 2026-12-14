namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the definitions of SQLite indexes and triggers, renaming and executing scripts.</summary>
[TestFixture]
public class SqliteObjectTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL, email TEXT UNIQUE, "we ird" TEXT);
		CREATE TABLE log (code TEXT, msg TEXT);
		CREATE INDEX ix_customer ON customer (name);
		CREATE VIEW v_customer AS SELECT id, name FROM customer;
		CREATE TRIGGER tr_customer AFTER INSERT ON customer
		BEGIN
			INSERT INTO log (code, msg) VALUES (NEW.id, 'inserted');
		END;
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
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a child item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		return (await item.GetChildrenAsync()).Single(m => m.Name == name);
	}


	/// <summary>Gets the names of the children of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the names.</returns>
	private static async Task<string[]> _NamesAsync(ICatalogItem item)
	{
		return (await item.GetChildrenAsync()).Select(m => m.Name).ToArray();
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


	/// <summary>Gets the first value of a query.</summary>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the value.</returns>
	private async Task<object?> _ScalarAsync(string sql)
	{
		return (await _ExecuteAsync(sql)).Tables[0].Rows[0][0];
	}


	/// <summary>Gets a table or view of the main database, with a fresh catalog.</summary>
	/// <param name="name">Name.</param>
	/// <param name="view">Determines if a view is requested.</param>
	/// <returns>Returns the item.</returns>
	private async Task<SqliteTableItem> _TableAsync(string name, bool view = false)
	{
		_Provider.Catalog.Invalidate();
		ICatalogItem folder = (await _Provider.Catalog.Items[0].GetChildrenAsync())[view ? 1 : 0];
		return (SqliteTableItem) await _ChildAsync(folder, name);
	}


	/// <summary>Gets a folder of a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="kind">Kind of the items in the folder.</param>
	/// <returns>Returns the folder.</returns>
	private static async Task<CatalogFolder> _FolderAsync(ICatalogItem table, CatalogKind kind)
	{
		return (await table.GetChildrenAsync()).OfType<CatalogFolder>().Single(m => m.ContentKind == kind);
	}


	/// <summary>Gets the stored statement of an object.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the statement.</returns>
	private async Task<string> _StoredAsync(string name)
	{
		return (string) (await _ScalarAsync("SELECT sql FROM sqlite_master WHERE name = '" + name + "'"))!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that folders know the kind of their items.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Folders_ContentKind()
	{
		ICatalogItem db = _Provider.Catalog.Items[0];
		Assert.That((await db.GetChildrenAsync()).OfType<CatalogFolder>().Select(m => m.ContentKind), Is.EqualTo(new[] { CatalogKind.Table, CatalogKind.View }));

		SqliteTableItem customer = await _TableAsync("customer");
		Assert.That((await customer.GetChildrenAsync()).OfType<CatalogFolder>().Select(m => m.ContentKind),
					Is.EqualTo(new[] { CatalogKind.Column, CatalogKind.Constraint, CatalogKind.Index, CatalogKind.Trigger, CatalogKind.Reference }));
	}


	/// <summary>Tests creating an index from a definition and reading it back.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task IndexDefinition_RoundTrip()
	{
		SqliteIndexDefinition d = new(null, "customer") { Name = "ix 1", IsUnique = true, Where = "id > 0" };
		d.Columns.Add(SqliteIndexColumn.FromColumn("name", "NOCASE", true));
		d.Columns.Add(new SqliteIndexColumn("lower(\"we ird\")"));

		string sql = d.GetCreateStatement();
		Assert.That(sql, Is.EqualTo("CREATE UNIQUE INDEX \"ix 1\" ON customer (name COLLATE NOCASE DESC, lower(\"we ird\")) WHERE id > 0"));
		await _ExecuteAsync(sql);

		SqliteIndexDefinition p = SqliteIndexDefinition.Parse(await _StoredAsync("ix 1"));
		Assert.That(p.Name, Is.EqualTo("ix 1"));
		Assert.That(p.Table, Is.EqualTo("customer"));
		Assert.That(p.IsUnique, Is.True);
		Assert.That(p.Where, Is.EqualTo("id > 0"));
		Assert.That(p.Columns.Select(m => m.ColumnName), Is.EqualTo(new[] { "name", null }));
		Assert.That(p.Columns[0].Collation, Is.EqualTo("NOCASE"));
		Assert.That(p.Columns[0].IsDescending, Is.True);
		Assert.That(p.GetCreateStatement(), Is.EqualTo(sql));
	}


	/// <summary>Tests parsing index statements with optional parts.</summary>
	[Test]
	public void IndexDefinition_Parse()
	{
		SqliteIndexDefinition p = SqliteIndexDefinition.Parse("create index if not exists main.x on \"t\"(a ASC,b collate BINARY desc)", "main");
		Assert.That(p.Name, Is.EqualTo("x"));
		Assert.That(p.Table, Is.EqualTo("t"));
		Assert.That(p.IsUnique, Is.False);
		Assert.That(p.Where, Is.Null.Or.Empty);
		Assert.That(p.Columns.Select(m => m.ColumnName), Is.EqualTo(new[] { "a", "b" }));
		Assert.That(p.Columns.Select(m => m.IsDescending), Is.EqualTo(new[] { false, true }));
		Assert.That(p.Columns[1].Collation, Is.EqualTo("BINARY"));

		Assert.Throws<FormatException>(() => SqliteIndexDefinition.Parse("CREATE TABLE x (a)"));
	}


	/// <summary>Tests the errors and the statements that change an index.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task IndexDefinition_Statements()
	{
		string stored = await _StoredAsync("ix_customer");
		SqliteIndexDefinition original = SqliteIndexDefinition.Parse(stored);
		SqliteIndexDefinition d = SqliteIndexDefinition.Parse(stored);

		Assert.That(d.Error, Is.Null);
		Assert.That(d.GetStatements(original), Is.Empty);

		d.IsUnique = true;
		IReadOnlyList<string> statements = d.GetStatements(original);
		Assert.That(statements, Has.Count.EqualTo(2));
		Assert.That(statements[0], Is.EqualTo("DROP INDEX ix_customer"));
		Assert.That(statements[1], Does.StartWith("CREATE UNIQUE INDEX ix_customer "));

		await ((CatalogBase) _Provider.Catalog).ExecuteScriptAsync(statements);
		Assert.That(await _StoredAsync("ix_customer"), Does.StartWith("CREATE UNIQUE INDEX"));

		Assert.That(d.GetStatements(null), Has.Count.EqualTo(1));

		d.Name = " ";
		Assert.That(d.Error, Is.EqualTo("Enter a name."));
		d.Name = "x";
		d.Columns.Clear();
		Assert.That(d.Error, Is.EqualTo("Add at least one column."));
	}


	/// <summary>Tests creating a trigger from a definition and reading it back.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TriggerDefinition_RoundTrip()
	{
		SqliteTriggerDefinition d = new(null, "customer") { Name = "tr1", Timing = SqliteTriggerTiming.AFTER, Event = SqliteTriggerEvent.UPDATE, When = "NEW.name <> OLD.name",
															Body = "INSERT INTO log (code) VALUES ('a');\nINSERT INTO log (code) VALUES ('b')" };
		d.UpdateColumns.Add("name");

		string sql = d.GetCreateStatement();
		await _ExecuteAsync(sql);

		SqliteTriggerDefinition p = SqliteTriggerDefinition.Parse(await _StoredAsync("tr1"));
		Assert.That(p.Name, Is.EqualTo("tr1"));
		Assert.That(p.Table, Is.EqualTo("customer"));
		Assert.That(p.IsTemporary, Is.False);
		Assert.That(p.Timing, Is.EqualTo(SqliteTriggerTiming.AFTER));
		Assert.That(p.Event, Is.EqualTo(SqliteTriggerEvent.UPDATE));
		Assert.That(p.UpdateColumns, Is.EqualTo(new[] { "name" }));
		Assert.That(p.When, Is.EqualTo("NEW.name <> OLD.name"));
		Assert.That(p.GetCreateStatement(), Is.EqualTo(sql));

		await _ExecuteAsync("INSERT INTO customer (name) VALUES ('Bob'); UPDATE customer SET name = 'Rob'");
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM log WHERE code IN ('a', 'b')"), Is.EqualTo(2L));
	}


	/// <summary>Tests INSTEAD OF triggers on views and free-form trigger statements.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TriggerDefinition_ViewsAndFreeForm()
	{
		SqliteTriggerDefinition d = new(null, "v_customer") { Name = "tv", Timing = SqliteTriggerTiming.INSTEAD_OF, Event = SqliteTriggerEvent.INSERT,
															  Body = "INSERT INTO customer (name) VALUES (NEW.name);" };
		await _ExecuteAsync(d.GetCreateStatement());

		SqliteTriggerDefinition p = SqliteTriggerDefinition.Parse(await _StoredAsync("tv"));
		Assert.That(p.Timing, Is.EqualTo(SqliteTriggerTiming.INSTEAD_OF));
		Assert.That(p.Event, Is.EqualTo(SqliteTriggerEvent.INSERT));
		Assert.That(p.Body, Is.EqualTo("INSERT INTO customer (name) VALUES (NEW.name);"));

		p = SqliteTriggerDefinition.Parse("create trigger \"x y\" instead of update of a,\"b\" on v for each row when 1 begin\n  select 1;\n  select 2;\nend");
		Assert.That(p.Name, Is.EqualTo("x y"));
		Assert.That(p.UpdateColumns, Is.EqualTo(new[] { "a", "b" }));
		Assert.That(p.When, Is.EqualTo("1"));
		Assert.That(p.Body, Is.EqualTo("select 1;\nselect 2;"));

		Assert.Throws<FormatException>(() => SqliteTriggerDefinition.Parse("CREATE INDEX x ON t (a)"));
	}


	/// <summary>Tests temporary triggers, which SQLite stores without TEMP in the temp schema.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TriggerDefinition_Temporary()
	{
		SqliteTriggerDefinition d = new("main", "customer") { Name = "ttemp", IsTemporary = true, Event = SqliteTriggerEvent.DELETE, Body = "SELECT 1;" };
		string sql = d.GetCreateStatement();
		Assert.That(sql, Does.StartWith("CREATE TEMP TRIGGER ttemp\n"));
		Assert.That(sql, Does.Contain(" ON main.customer\n"));

		SqlRun run = await _ExecuteAsync(sql + "; SELECT sql FROM temp.sqlite_master WHERE name = 'ttemp'");
		SqliteTriggerDefinition p = SqliteTriggerDefinition.Parse((string) run.Tables[0].Rows[0][0]!, "temp");
		Assert.That(p.IsTemporary, Is.True);
		Assert.That(p.Timing, Is.EqualTo(SqliteTriggerTiming.BEFORE));
		Assert.That(p.Event, Is.EqualTo(SqliteTriggerEvent.DELETE));
		Assert.That(p.QualifiedName, Is.EqualTo("\"temp\".ttemp"));
	}


	/// <summary>Tests the errors and the statements that change a trigger.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TriggerDefinition_Statements()
	{
		string stored = await _StoredAsync("tr_customer");
		SqliteTriggerDefinition original = SqliteTriggerDefinition.Parse(stored);
		SqliteTriggerDefinition d = SqliteTriggerDefinition.Parse(stored);

		Assert.That(d.Error, Is.Null);
		Assert.That(d.GetStatements(original), Is.Empty);

		d.Timing = SqliteTriggerTiming.BEFORE;
		IReadOnlyList<string> statements = d.GetStatements(original);
		Assert.That(statements, Has.Count.EqualTo(2));
		Assert.That(statements[0], Is.EqualTo("DROP TRIGGER tr_customer"));

		await ((CatalogBase) _Provider.Catalog).ExecuteScriptAsync(statements);
		Assert.That(SqliteTriggerDefinition.Parse(await _StoredAsync("tr_customer")).Timing, Is.EqualTo(SqliteTriggerTiming.BEFORE));

		d.Body = " ";
		Assert.That(d.Error, Is.EqualTo("Enter the statements of the trigger."));
		d.Name = string.Empty;
		Assert.That(d.Error, Is.EqualTo("Enter a name."));
	}


	/// <summary>Tests renaming tables, columns, indexes and triggers.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rename_Items()
	{
		SqliteTableItem customer = await _TableAsync("customer");
		IRenameableItem index = (IRenameableItem) await _ChildAsync(await _FolderAsync(customer, CatalogKind.Index), "ix_customer");
		IRenameableItem trigger = (IRenameableItem) await _ChildAsync(await _FolderAsync(customer, CatalogKind.Trigger), "tr_customer");
		IRenameableItem column = (IRenameableItem) await _ChildAsync(await _FolderAsync(customer, CatalogKind.Column), "name");

		Assert.That(((IRenameableItem) customer).CanRename, Is.True);
		Assert.That(index.CanRename && trigger.CanRename && column.CanRename, Is.True);
		Assert.That(await index.GetRenameStatementsAsync("ix2"), Is.EqualTo(new[] { "DROP INDEX ix_customer", "CREATE INDEX ix2 ON customer (name)" }));

		await index.RenameAsync("ix2");
		await trigger.RenameAsync("tr 2");
		await column.RenameAsync("full name");
		await ((IRenameableItem) customer).RenameAsync("client");

		SqliteTableItem client = await _TableAsync("client");
		Assert.That(await _NamesAsync(await _FolderAsync(client, CatalogKind.Index)), Does.Contain("ix2"));
		Assert.That(await _NamesAsync(await _FolderAsync(client, CatalogKind.Trigger)), Is.EqualTo(new[] { "tr 2" }));
		Assert.That(await _NamesAsync(await _FolderAsync(client, CatalogKind.Column)), Is.EqualTo(new[] { "id", "full name", "email", "we ird" }));

		await _ExecuteAsync("INSERT INTO client (\"full name\") VALUES ('Eve')");
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM log"), Is.EqualTo(1L));
	}


	/// <summary>Tests which items cannot be renamed and that invalid names are refused.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rename_Refused()
	{
		SqliteTableItem customer = await _TableAsync("customer");
		SqliteTableItem view = await _TableAsync("v_customer", true);
		ICatalogItem auto = (await (await _FolderAsync(customer, CatalogKind.Index)).GetChildrenAsync()).Single(m => ((SqliteIndexItem) m).Origin != "c");

		Assert.That(((IRenameableItem) auto).CanRename, Is.False);
		Assert.That((view as IRenameableItem)?.CanRename ?? false, Is.False);
		Assert.That((await _ChildAsync(await _FolderAsync(view, CatalogKind.Column), "id") as IRenameableItem)?.CanRename ?? false, Is.False);

		await Assert.CatchAsync<Exception>(async () => await ((IRenameableItem) auto).RenameAsync("x"));
		await Assert.CatchAsync<Exception>(async () => await ((IRenameableItem) customer).RenameAsync(" "));
		await Assert.CatchAsync<Exception>(async () => await ((IRenameableItem) customer).RenameAsync("log"));
		Assert.That((await _TableAsync("customer")).Name, Is.EqualTo("customer"));
	}


	/// <summary>Tests renaming while another trigger has an error, which SQLite checks when renaming.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rename_FaultyTrigger()
	{
		await _ExecuteAsync("CREATE TABLE plain (a TEXT); CREATE INDEX ix_plain ON plain (a); CREATE TRIGGER tr_plain AFTER INSERT ON plain BEGIN SELECT 1; END; " +
							"CREATE TRIGGER faulty AFTER DELETE ON log BEGIN SELECT missing.x FROM log; END");

		await ((IRenameableItem) await _TableAsync("plain")).RenameAsync("plain2");
		Assert.That(await _StoredAsync("ix_plain"), Does.Contain("plain2"));
		Assert.That(await _StoredAsync("tr_plain"), Does.Contain("plain2"));
		Assert.That(await _ScalarAsync("PRAGMA legacy_alter_table"), Is.EqualTo(0L));

		Exception? ex = await Assert.CatchAsync<InvalidOperationException>(async () => await ((IRenameableItem) await _TableAsync("customer")).RenameAsync("client"));
		Assert.That(ex!.Message, Does.Contain("faulty (trigger)").And.Contain("missing.x"));
		Assert.That(await _StoredAsync("v_customer"), Does.Contain("customer"));

		SqliteTableItem plain = await _TableAsync("plain2");
		ex = await Assert.CatchAsync<InvalidOperationException>(async () => await ((IRenameableItem) await _ChildAsync(await _FolderAsync(plain, CatalogKind.Column), "a")).RenameAsync("b"));
		Assert.That(ex!.Message, Does.Contain("faulty (trigger)"));
	}


	/// <summary>Tests that a script runs in one transaction and is rolled back on errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ExecuteScript_Transaction()
	{
		CatalogBase catalog = (CatalogBase) _Provider.Catalog;

		await catalog.ExecuteScriptAsync(["CREATE TABLE a (x)", " ", "INSERT INTO a VALUES (1)"]);
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM a"), Is.EqualTo(1L));

		await Assert.CatchAsync<Exception>(async () => await catalog.ExecuteScriptAsync(["CREATE TABLE b (x)", "INSERT INTO a VALUES (2)", "CREATE TABLE b (x)"]));
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM sqlite_master WHERE name = 'b'"), Is.EqualTo(0L));
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM a"), Is.EqualTo(1L));

		await catalog.ExecuteScriptAsync([]);
	}
}
