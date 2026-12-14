namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Data.Databases.Sqlite.Controls;



/// <summary>This class tests the explorer commands, the object and task dialogs and the SQLite editors.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class CatalogCommandTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key for registry tests.</summary>
	private const string _KEY = "unittest.commands";

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL, email TEXT UNIQUE);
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

	/// <summary>Synchronization context before the test.</summary>
	private SynchronizationContext? _Context = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider and its commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
		CatalogCommands.Discover(typeof(_IndexEditor).Assembly);
	}


	/// <summary>Creates the test database.</summary>
	/// <remarks>Asynchronous calls of the tests continue on the test thread, as they do in an application.</remarks>
	[SetUp]
	public void SetupTest()
	{
		_Context = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		_Wait(_Provider.OpenAsync());
		_Execute(_SCHEMA);
	}


	/// <summary>Closes the provider and deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		foreach(ICatalogCommand i in CatalogCommands.GetCommands(_KEY)) { CatalogCommands.Unregister(_KEY, i.Key); }

		_Wait(_Provider.DisposeAsync().AsTask());
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }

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
		DateTime end = DateTime.Now.AddSeconds(10);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}
		task.GetAwaiter().GetResult();
		_Pump();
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


	/// <summary>Gets a child item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).Single(m => m.Name == name);
	}


	/// <summary>Gets a folder of a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="kind">Kind of the items in the folder.</param>
	/// <returns>Returns the folder.</returns>
	private static CatalogFolder _Folder(ICatalogItem table, CatalogKind kind)
	{
		return _Wait(table.GetChildrenAsync().AsTask()).OfType<CatalogFolder>().Single(m => m.ContentKind == kind);
	}


	/// <summary>Gets the items of a folder without system tables, as the export command does.</summary>
	/// <param name="folder">Folder.</param>
	/// <returns>Returns the items.</returns>
	private static List<ICatalogItem> _UserObjects(CatalogFolder folder)
	{
		return _Wait(folder.GetChildrenAsync().AsTask()).Where(m => !m.Flags.HasFlag(CatalogItemFlag.SYSTEM)).ToList();
	}


	/// <summary>Gets the keys of the commands that are available for an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item)
	{
		return CatalogCommands.GetCommands(item).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private SqlRun _Execute(string script)
	{
		SqlRun rval = new(script);
		_Wait(rval.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(script)));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Gets the stored statement of an object, NULL if it does not exist.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the statement.</returns>
	private string? _Stored(string name)
	{
		SqlRun run = _Execute("SELECT sql FROM sqlite_master WHERE name = '" + name + "'");
		return ((run.Tables[0].Rows.Count == 0) ? null : (string?) run.Tables[0].Rows[0][0]);
	}


	/// <summary>Gets a table or view of the main database, with a fresh catalog.</summary>
	/// <param name="name">Name.</param>
	/// <param name="view">Determines if a view is requested.</param>
	/// <returns>Returns the item.</returns>
	private SqliteTableItem _Table(string name, bool view = false)
	{
		_Provider.Catalog.Invalidate();
		ICatalogItem folder = _Wait(_Provider.Catalog.Items[0].GetChildrenAsync().AsTask())[view ? 1 : 0];
		return (SqliteTableItem) _Child(folder, name);
	}


	/// <summary>Creates a command context.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the context.</returns>
	private static CatalogCommandContext _CreateContext(ICatalogItem item)
	{
		return new(item, null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests registering, replacing, ordering and removing commands.</summary>
	[Test]
	public void Registry()
	{
		TestCatalogCommand props = new("props", CatalogCommandKind.PROPERTIES);
		TestCatalogCommand second = new("second", CatalogCommandKind.NEW, 20);
		TestCatalogCommand first = new("first", CatalogCommandKind.NEW, 10);

		CatalogCommands.Register(_KEY, props);
		CatalogCommands.Register(_KEY, second);
		CatalogCommands.Register(_KEY, first);
		Assert.That(CatalogCommands.GetCommands(_KEY), Is.EqualTo(new ICatalogCommand[] { first, second, props }));

		TestCatalogCommand replaced = new("FIRST", CatalogCommandKind.NEW, 30);
		CatalogCommands.Register(_KEY, replaced);
		Assert.That(CatalogCommands.GetCommands(_KEY), Is.EqualTo(new ICatalogCommand[] { second, replaced, props }));

		Assert.That(CatalogCommands.Unregister(_KEY, "second"), Is.True);
		Assert.That(CatalogCommands.Unregister(_KEY, "second"), Is.False);
		Assert.That(CatalogCommands.GetCommands(_KEY), Is.EqualTo(new ICatalogCommand[] { replaced, props }));
		Assert.That(CatalogCommands.GetCommands("unknown"), Is.Empty);

		Assert.Throws<ArgumentException>(() => CatalogCommands.Register(string.Empty, props));
		Assert.Throws<ArgumentException>(() => CatalogCommands.Register(_KEY, new TestCatalogCommand(string.Empty, CatalogCommandKind.NEW)));
	}


	/// <summary>Tests that commands for an item are filtered and that failing conditions are left out.</summary>
	[Test]
	public void GetCommands_Filters()
	{
		SqliteTableItem customer = _Table("customer");
		string key = _Provider.Descriptor.Key;
		TestCatalogCommand views = new("test.views", CatalogCommandKind.EXPORT, 0, m => m.Kind == CatalogKind.View);
		TestCatalogCommand broken = new("test.broken", CatalogCommandKind.EXPORT, 0, m => throw new InvalidOperationException());

		try
		{
			CatalogCommands.Register(key, views);
			CatalogCommands.Register(key, broken);

			Assert.That(_Keys(customer), Does.Not.Contain("test.views").And.Not.Contain("test.broken"));
			Assert.That(_Keys(_Table("v_customer", true)), Does.Contain("test.views"));
		}
		finally
		{
			CatalogCommands.Unregister(key, views.Key);
			CatalogCommands.Unregister(key, broken.Key);
		}
	}


	/// <summary>Tests which SQLite commands are discovered and where they are available.</summary>
	[Test]
	public void Sqlite_Commands()
	{
		Assert.That(CatalogCommands.GetCommands(SqliteProviderDescriptor.KEY).Select(m => m.Key),
					Is.SupersetOf(new[] { "new.table", "new.view", "new.column", "new.index", "new.trigger", "properties.database", "properties.table", "properties.view", "properties.column", "properties.constraint", "properties.index", "new.unique", "new.check", "new.foreignkey", "properties.trigger", "export", "import", "backup", "restore", "select", "select.joins", "check", "attach", "detach", "new.virtualtable" }));

		SqliteTableItem customer = _Table("customer");
		SqliteTableItem view = _Table("v_customer", true);
		CatalogFolder indexes = _Folder(customer, CatalogKind.Index);
		CatalogFolder triggers = _Folder(customer, CatalogKind.Trigger);

		Assert.That(_Keys(customer), Is.EqualTo(new[] { "new.column", "new.foreignkey", "new.unique", "new.check", "new.index", "new.trigger", "properties.table", "export", "select", "check" }), "SELECT with Joins needs foreign keys.");
		Assert.That(_Keys(indexes), Is.EqualTo(new[] { "new.index" }));
		Assert.That(_Keys(triggers), Is.EqualTo(new[] { "new.trigger" }));
		Assert.That(_Keys(_Folder(customer, CatalogKind.Column)), Is.EqualTo(new[] { "new.column" }));
		Assert.That(_Keys(_Child(_Folder(customer, CatalogKind.Column), "email")), Is.EqualTo(new[] { "properties.column" }));
		Assert.That(_Keys(_Folder(customer, CatalogKind.Constraint)), Is.EqualTo(new[] { "new.foreignkey", "new.unique", "new.check" }));
		Assert.That(_Keys(_Child(_Folder(customer, CatalogKind.Constraint), "UNIQUE (email)")), Is.EqualTo(new[] { "properties.constraint" }));
		Assert.That(_Keys(_Child(_Folder(customer, CatalogKind.Constraint), "PRIMARY KEY (id)")), Is.EqualTo(new[] { "properties.constraint" }));
		Assert.That(_Keys(_Folder(view, CatalogKind.Column)), Is.Empty);
		Assert.That(_Keys(view), Is.EqualTo(new[] { "new.trigger", "properties.view", "export", "select" }));
		Assert.That(_Keys(_Child(indexes, "ix_customer")), Is.EqualTo(new[] { "properties.index" }));
		Assert.That(_Keys(_Child(triggers, "tr_customer")), Is.EqualTo(new[] { "properties.trigger" }));
		Assert.That(_Keys(_Provider.Catalog.Items[0]), Is.EqualTo(new[] { "new.table", "new.virtualtable", "new.view", "properties.database", "export", "import", "backup", "restore", "check", "attach" }));
		Assert.That(_Keys(_Folder(_Provider.Catalog.Items[0], CatalogKind.Table)), Is.EqualTo(new[] { "new.table", "new.virtualtable", "export", "import" }));
		Assert.That(_Keys(_Folder(_Provider.Catalog.Items[0], CatalogKind.View)), Is.EqualTo(new[] { "new.view", "export" }));
	}


	/// <summary>Tests the state of the object dialog: errors, no changes and the script.</summary>
	[Test]
	public void Dialog_State()
	{
		using TestObjectEditor editor = new();
		using CatalogObjectDialog dialog = new(editor, _CreateContext(_Table("customer")));

		Assert.That(dialog.Text, Is.EqualTo("Test Editor"));
		Assert.That(dialog._CanAccept, Is.True);
		Assert.That(dialog._Script, Is.EqualTo("-- No changes."));

		editor.Box.Text = "!";
		Assert.That(dialog._CanAccept, Is.False);
		Assert.That(dialog._ErrorText, Is.EqualTo("Invalid input"));
		Assert.That(dialog._Script, Is.EqualTo("-- Invalid input"));

		editor.Box.Text = "CREATE TABLE a (x)\r\nCREATE TABLE b (x);";
		Assert.That(dialog._CanAccept, Is.True);
		Assert.That(dialog._ErrorText, Is.Empty);
		Assert.That(dialog._Script, Is.EqualTo("CREATE TABLE a (x);\n\nCREATE TABLE b (x);"));
	}


	/// <summary>Tests that the object dialog lets the application configure it, with a name per kind of editor.</summary>
	[Test]
	public void Dialog_Configure()
	{
		Form? configured = null;
		CatalogCommandContext context = _CreateContext(_Table("customer"));
		context.ConfigureDialog = m => configured = m;

		using TestObjectEditor editor = new();
		using CatalogObjectDialog dialog = new(editor, context);

		Assert.That(configured, Is.SameAs(dialog));
		Assert.That(dialog.Name, Is.EqualTo("CatalogObjectDialog.TestObjectEditor"));
	}


	/// <summary>Tests applying the input of the object dialog, successfully and with an error.</summary>
	[Test]
	public void Dialog_Apply()
	{
		using TestObjectEditor editor = new();
		using CatalogObjectDialog dialog = new(editor, _CreateContext(_Table("customer")));

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(dialog.Applied, Is.False);
		Assert.That(editor.AppliedCount, Is.EqualTo(0));

		editor.Box.Text = "A\r\nB";
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(dialog.Applied, Is.True);
		Assert.That(editor.Executed, Is.EqualTo(new[] { "A", "B" }));
		Assert.That(editor.AppliedCount, Is.EqualTo(1));
		Assert.That(dialog._Script, Is.EqualTo("-- No changes."));

		editor.Fail = new InvalidOperationException("Denied");
		editor.Box.Text = "C";
		Assert.That(_Wait(dialog._ApplyForTest()), Is.False);
		Assert.That(dialog._ErrorText, Is.EqualTo("Denied"));
		Assert.That(dialog._CanAccept, Is.True);
		Assert.That(editor.AppliedCount, Is.EqualTo(1));
	}


	/// <summary>Tests that the cells for types, expressions, columns and tables of the table and index editors have auto
	///          completion, with the columns of the grid in scope.</summary>
	[Test]
	public void TableEditor_CompletionCells()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogFolder tables = _Folder(db, CatalogKind.Table);
		CatalogCommandContext context = _CreateContext(tables);

		using _TableEditor editor = new(db, tables, ["customer"], null, [], context: context);
		editor._NameBox.Text = "item";
		DataGridViewRow row = editor._AddColumnForTest("qty", "INTEGER");

		string? _Prefix(DataGridView grid, int column, DataGridViewRow r) => ((DataGridViewSqlColumn) grid.Columns[column]).CompletionPrefix!(r);

		Assert.That(editor._ColumnsGrid.Columns[0], Is.Not.InstanceOf<DataGridViewSqlColumn>());
		Assert.That(_Prefix(editor._ColumnsGrid, 1, row), Is.EqualTo(SqlCompletionPrefix.DATA_TYPE));
		Assert.That(_Prefix(editor._ColumnsGrid, 4, row), Is.EqualTo(SqlCompletionPrefix.EXPRESSION));
		Assert.That(_Prefix(editor._ColumnsGrid, 6, row), Is.EqualTo("WITH item AS (SELECT NULL AS id, NULL AS qty) SELECT * FROM item WHERE "));
		Assert.That(((DataGridViewSqlColumn) editor._ColumnsGrid.Columns[1]).ConfigureEditor, Is.Not.Null);

		DataGridViewRow key = editor._AddKeyForTest(new SqliteForeignKey(["qty"], "customer"));
		Assert.That(_Prefix(editor._KeysGrid, 2, key), Is.EqualTo(SqlCompletionPrefix.TABLE));
		Assert.That(_Prefix(editor._KeysGrid, 3, key), Is.EqualTo("SELECT * FROM customer WHERE "));

		using _TableEditor plain = new(db, tables, ["customer"], null, []);
		Assert.That(((DataGridViewSqlColumn) plain._ColumnsGrid.Columns[1]).ConfigureEditor, Is.Null);

		SqliteTableItem customer = _Table("customer");
		CatalogFolder folder = _Folder(customer, CatalogKind.Index);
		using _IndexEditor index = new(customer, ["id", "name", "email"], folder, [], null, false, _CreateContext(folder));
		DataGridViewSqlColumn expression = (DataGridViewSqlColumn) index._ColumnsGrid.Columns[0];
		Assert.That(expression.CompletionPrefix!(null!), Is.EqualTo("SELECT * FROM customer WHERE "));
	}


	/// <summary>Tests creating an index with the editor.</summary>
	[Test]
	public void IndexEditor_New()
	{
		SqliteTableItem customer = _Table("customer");
		CatalogFolder folder = _Folder(customer, CatalogKind.Index);
		CatalogCommandContext context = _CreateContext(folder);

		using _IndexEditor editor = new(customer, ["id", "name", "email"], folder, ["ix_customer"], null, false, context);
		using CatalogObjectDialog dialog = new(editor, context);

		Assert.That(editor._NameBox.Text, Is.EqualTo("ix_customer_2"));
		Assert.That(editor._WhereBox.CompletionPrefix, Is.EqualTo("SELECT * FROM customer WHERE "));
		Assert.That(editor.Error, Is.EqualTo("Add at least one column."));
		Assert.That(dialog._CanAccept, Is.False);

		editor._AddColumnForTest("email");
		editor._AddColumnForTest("name");
		editor._UniqueBox.Checked = true;
		editor._WhereBox.Text = "email IS NOT NULL";
		Assert.That(editor._GetColumnsForTest(), Is.EqualTo(new[] { "email", "name" }));
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE UNIQUE INDEX ix_customer_2 ON customer (email, name) WHERE email IS NOT NULL" }));

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Stored("ix_customer_2"), Does.StartWith("CREATE UNIQUE INDEX"));
		Assert.That(editor.GetStatements(), Is.Empty);

		CatalogCommandResult result = editor.GetResult();
		Assert.That(result.Changed, Is.True);
		Assert.That(result.SelectParent, Is.SameAs(folder));
		Assert.That(result.SelectKind, Is.EqualTo(CatalogKind.Index));
		Assert.That(result.SelectName, Is.EqualTo("ix_customer_2"));
	}


	/// <summary>Tests changing an index and showing an index that SQLite has created.</summary>
	[Test]
	public void IndexEditor_Properties()
	{
		SqliteTableItem customer = _Table("customer");
		CatalogFolder folder = _Folder(customer, CatalogKind.Index);
		SqliteIndexItem index = (SqliteIndexItem) _Child(folder, "ix_customer");
		SqliteIndexDefinition original = SqliteIndexDefinition.Parse(_Wait(index.GetDefinitionAsync().AsTask())!);

		using(_IndexEditor editor = new(customer, ["id", "name", "email"], folder, [], original, false, _CreateContext(index)))
		{
			Assert.That(editor.Title, Is.EqualTo("Index Properties: ix_customer"));
			Assert.That(editor._GetColumnsForTest(), Is.EqualTo(new[] { "name" }));
			Assert.That(editor.GetStatements(), Is.Empty);

			editor._NameBox.Text = "ix_name";
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "DROP INDEX ix_customer", "CREATE INDEX ix_name ON customer (name)" }));
		}

		SqliteIndexItem auto = _Wait(folder.GetChildrenAsync().AsTask()).OfType<SqliteIndexItem>().Single(m => m.Origin != "c");
		using(_IndexEditor editor = new(customer, ["id", "name", "email"], folder, [], SqliteIndexDefinition.Parse("CREATE UNIQUE INDEX " + auto.Name + " ON customer (email)"),
										true, _CreateContext(auto)))
		{
			Assert.That(editor.IsReadOnly, Is.True);
			Assert.That(editor._NameBox.ReadOnly, Is.True);
			Assert.That(editor.Error, Is.Null);
			Assert.That(editor.GetStatements(), Is.Empty);
		}
	}


	/// <summary>Tests creating a trigger on a table with the editor.</summary>
	[Test]
	public void TriggerEditor_New()
	{
		SqliteTableItem customer = _Table("customer");
		CatalogFolder folder = _Folder(customer, CatalogKind.Trigger);
		CatalogCommandContext context = _CreateContext(customer);

		using _TriggerEditor editor = new(customer, ["id", "name", "email"], folder, ["tr_customer"], null, context);
		using CatalogObjectDialog dialog = new(editor, context);

		Assert.That(editor._NameBox.Text, Is.EqualTo("tr_customer_2"));
		Assert.That(editor._WhenBox.CompletionPrefix, Is.EqualTo("SELECT * FROM customer AS NEW, customer AS OLD WHERE "));
		Assert.That(editor._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "BEFORE", "AFTER" }));
		Assert.That(editor._EventBox.SelectedItem, Is.EqualTo("INSERT"));
		Assert.That(editor._ColumnsBox.Enabled, Is.False);
		Assert.That(editor.Error, Is.EqualTo("Enter the statements of the trigger."));

		editor._TimingBox.SelectedIndex = 1;
		editor._EventBox.SelectedItem = "UPDATE";
		Assert.That(editor._ColumnsBox.Enabled, Is.True);
		editor._ColumnsBox.SetItemChecked(2, true);
		editor._WhenBox.Text = "NEW.email IS NOT NULL";
		editor._BodyBox.Text = "INSERT INTO log (code) VALUES (NEW.email);";
		_Pump();

		string sql = editor.GetStatements().Single();
		Assert.That(sql, Does.StartWith("CREATE TRIGGER tr_customer_2\nAFTER UPDATE OF email ON customer\n"));
		Assert.That(sql, Does.Contain("WHEN NEW.email IS NOT NULL\n"));

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Stored("tr_customer_2"), Is.Not.Null);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("tr_customer_2"));

		_Execute("INSERT INTO customer (name) VALUES ('Bob'); UPDATE customer SET email = 'bob@example.org' WHERE name = 'Bob'");
		Assert.That(_Execute("SELECT COUNT(*) FROM log WHERE code = 'bob@example.org'").Tables[0].Rows[0][0], Is.EqualTo(1L));
	}


	/// <summary>Tests the trigger editor for views and for an existing trigger.</summary>
	[Test]
	public void TriggerEditor_ViewsAndProperties()
	{
		SqliteTableItem view = _Table("v_customer", true);
		using(_TriggerEditor editor = new(view, ["id", "name"], null, [], null, _CreateContext(view)))
		{
			Assert.That(editor._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "INSTEAD OF" }));
			Assert.That(editor._NameBox.Text, Is.EqualTo("tr_v_customer"));
		}

		SqliteTableItem customer = _Table("customer");
		SqliteTriggerItem trigger = (SqliteTriggerItem) _Child(_Folder(customer, CatalogKind.Trigger), "tr_customer");
		SqliteTriggerDefinition original = SqliteTriggerDefinition.Parse(_Wait(trigger.GetDefinitionAsync().AsTask())!);

		using(_TriggerEditor editor = new(customer, ["id", "name", "email"], null, [], original, _CreateContext(trigger)))
		{
			Assert.That(editor.Title, Is.EqualTo("Trigger Properties: tr_customer"));
			Assert.That(editor._TimingBox.SelectedItem, Is.EqualTo("AFTER"));
			Assert.That(editor._BodyBox.Text, Is.EqualTo("INSERT INTO log (code, msg) VALUES (NEW.id, 'inserted');"));
			Assert.That(editor.GetStatements(), Is.Empty);

			editor._TimingBox.SelectedItem = "BEFORE";
			IReadOnlyList<string> statements = editor.GetStatements();
			Assert.That(statements, Has.Count.EqualTo(2));
			Assert.That(statements[0], Is.EqualTo("DROP TRIGGER tr_customer"));
			Assert.That(statements[1], Does.Contain("BEFORE INSERT ON customer"));
		}
	}


	/// <summary>Tests creating a table with the editor.</summary>
	[Test]
	public void TableEditor_New()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogFolder tables = _Folder(db, CatalogKind.Table);
		CatalogCommandContext context = _CreateContext(tables);

		using _TableEditor editor = new(db, tables, ["customer", "log", "new_table"], null, []);
		using CatalogObjectDialog dialog = new(editor, context);

		Assert.That(editor.Title, Is.EqualTo("New Table"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_table_2"));
		Assert.That(editor._ColumnsGrid.Rows.Count, Is.EqualTo(1));
		Assert.That(editor._ColumnsGrid.Rows[0].Cells[2].Value, Is.True);
		Assert.That(editor.Error, Is.Null);

		editor._NameBox.Text = "item";
		DataGridViewRow row = editor._AddColumnForTest("customer_id", "INTEGER");
		row.Cells[3].Value = true;
		editor._AddKeyForTest(new SqliteForeignKey(["customer_id"], "customer") { OnDelete = "CASCADE" });
		editor._AutoIncrementBox.Checked = true;
		Assert.That(editor._KeysGrid.Rows[0].Cells[4].Value, Is.EqualTo("CASCADE"));
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE TABLE item (\n    id INTEGER PRIMARY KEY AUTOINCREMENT,\n    customer_id INTEGER NOT NULL,\n" +
																"    FOREIGN KEY (customer_id) REFERENCES customer ON DELETE CASCADE\n)" }));

		editor._WithoutRowIdBox.Checked = true;
		Assert.That(editor.Error, Is.EqualTo("AUTOINCREMENT needs a primary key of one INTEGER column and a row ID."));
		Assert.That(dialog._CanAccept, Is.False);
		editor._WithoutRowIdBox.Checked = false;

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Stored("item"), Does.StartWith("CREATE TABLE item"));
		Assert.That(editor.GetStatements(), Is.Empty);

		CatalogCommandResult result = editor.GetResult();
		Assert.That(result.SelectParent, Is.SameAs(tables));
		Assert.That(result.SelectKind, Is.EqualTo(CatalogKind.Table));
		Assert.That(result.SelectName, Is.EqualTo("item"));
	}


	/// <summary>Tests changing a table with the editor: renaming a column with ALTER TABLE, then a rebuild.</summary>
	[Test]
	public void TableEditor_Properties()
	{
		SqliteTableItem customer = _Table("customer");
		SqliteTableDefinition original = _Wait(customer.GetTableDefinitionAsync());
		IReadOnlyList<string> dependents = _Wait(customer.GetDependentStatementsAsync());
		CatalogFolder tables = (CatalogFolder) customer.Parent!;

		using _TableEditor editor = new(customer.Database, tables, ["customer", "log"], original, dependents, "email");
		using CatalogObjectDialog dialog = new(editor, _CreateContext(customer));

		Assert.That(editor.Title, Is.EqualTo("Table Properties: customer"));
		Assert.That(editor._SelectedRow?.Index, Is.EqualTo(2));
		Assert.That(editor._ConstraintsGrid.Rows[0].Cells[2].Value, Is.EqualTo("email"));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._RebuildNote, Is.Empty);

		using(_TableEditor constraint = new(customer.Database, tables, ["customer", "log"], original, dependents, constraint: "UNIQUE (email)"))
		{
			Assert.That(constraint._SelectedRow?.DataGridView, Is.SameAs(constraint._ConstraintsGrid));
			Assert.That(constraint._SelectedRow?.Index, Is.EqualTo(0));
		}
		using(_TableEditor constraint = new(customer.Database, tables, ["customer", "log"], original, dependents, constraint: "CHECK (nothing)"))
		{
			Assert.That(constraint._SelectedRow, Is.Null);
		}
		using(_TableEditor constraint = new(customer.Database, tables, ["customer", "log"], original, dependents, newConstraint: CatalogConstraintType.CHECK))
		{
			Assert.That(constraint._SelectedRow?.DataGridView, Is.SameAs(constraint._ConstraintsGrid));
			Assert.That(constraint._SelectedRow?.Index, Is.EqualTo(1));
			Assert.That(constraint._Definition.Checks, Has.Count.EqualTo(1));
		}
		using(_TableEditor constraint = new(customer.Database, tables, ["customer", "log"], original, dependents, newConstraint: CatalogConstraintType.FOREIGN_KEY))
		{
			Assert.That(constraint._SelectedRow?.DataGridView, Is.SameAs(constraint._KeysGrid));
			Assert.That(constraint._Definition.ForeignKeys, Has.Count.EqualTo(1));
		}

		editor._ColumnsGrid.Rows[2].Cells[0].Value = "mail";
		Assert.That(editor._ConstraintsGrid.Rows[0].Cells[2].Value, Is.EqualTo("mail"));
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE customer RENAME COLUMN email TO mail" }));
		Assert.That(editor._RebuildNote, Is.Empty);

		editor._ColumnsGrid.Rows[1].Cells[1].Value = "VARCHAR(80)";
		Assert.That(editor._RebuildNote, Is.Not.Empty);
		Assert.That(editor.GetStatements(), Does.Contain("CREATE INDEX ix_customer ON customer (name)"));

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Stored("customer"), Does.Contain("mail").And.Contain("VARCHAR(80)"));
		Assert.That(_Stored("ix_customer"), Is.Not.Null);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._RebuildNote, Is.Empty);

		editor._RemoveColumnForTest(1);
		Assert.That(editor.Error, Does.StartWith("The column name is used by the index ix_customer."));
	}


	/// <summary>Tests the editor as New › Column… opens it, and moving columns.</summary>
	[Test]
	public void TableEditor_NewColumn()
	{
		SqliteTableItem customer = _Table("customer");
		SqliteTableDefinition original = _Wait(customer.GetTableDefinitionAsync());

		using _TableEditor editor = new(customer.Database, (CatalogFolder) customer.Parent!, ["customer", "log"], original, _Wait(customer.GetDependentStatementsAsync()), null, true);

		Assert.That(editor._SelectedRow?.Index, Is.EqualTo(3));
		Assert.That(editor._ColumnsGrid.Rows[3].Cells[0].Value, Is.EqualTo("column1"));
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE customer ADD COLUMN column1 TEXT" }));

		editor._MoveColumnForTest(3, -1);
		Assert.That(editor._Definition.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "column1", "email" }));
		Assert.That(editor._RebuildNote, Is.Not.Empty);
		Assert.That(editor.GetStatements()[0], Is.EqualTo("PRAGMA foreign_keys = OFF"));
	}


	/// <summary>Tests creating a view with the editor, with the preview.</summary>
	[Test]
	public void ViewEditor_New()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogFolder views = _Folder(db, CatalogKind.View);
		CatalogCommandContext context = _CreateContext(views);

		using _ViewEditor editor = new(db, views, ["v_customer"], null, [], context);
		using CatalogObjectDialog dialog = new(editor, context);

		Assert.That(editor.Title, Is.EqualTo("New View"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_view"));
		Assert.That(editor.Error, Is.EqualTo("Enter the query of the view."));
		Assert.That(dialog._CanAccept, Is.False);

		editor._NameBox.Text = "v_names";
		editor._ColumnsBox.Text = "who";
		editor._QueryBox.Text = "SELECT name FROM customer";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE VIEW v_names (who) AS\nSELECT name FROM customer" }));

		_Execute("INSERT INTO customer (name) VALUES ('Alice')");
		_Wait(editor._PreviewForTest());
		Assert.That(editor._PreviewGrid.Columns.Cast<DataGridViewColumn>().Select(m => m.HeaderText), Is.EqualTo(new[] { "who" }));
		Assert.That(editor._PreviewGrid.Rows[0].Cells[0].Value, Is.EqualTo("Alice"));
		Assert.That(editor._PreviewText, Is.EqualTo("1 columns, 1 rows"));

		editor._ColumnsBox.Text = "who, what";
		_Wait(editor._PreviewForTest());
		Assert.That(editor._PreviewText, Is.EqualTo("The view has 2 column names, but the query returns 1 columns."));
		editor._ColumnsBox.Text = "who";

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Stored("v_names"), Does.StartWith("CREATE VIEW v_names"));
		Assert.That(editor.GetStatements(), Is.Empty);

		CatalogCommandResult result = editor.GetResult();
		Assert.That(result.SelectParent, Is.SameAs(views));
		Assert.That(result.SelectKind, Is.EqualTo(CatalogKind.View));
		Assert.That(result.SelectName, Is.EqualTo("v_names"));
	}


	/// <summary>Tests changing a view with the editor.</summary>
	[Test]
	public void ViewEditor_Properties()
	{
		SqliteTableItem view = _Table("v_customer", true);
		SqliteViewDefinition original = _Wait(view.GetViewDefinitionAsync());

		using _ViewEditor editor = new(view.Database, (CatalogFolder) view.Parent!, [], original, _Wait(view.GetDependentStatementsAsync()), _CreateContext(view));
		using CatalogObjectDialog dialog = new(editor, _CreateContext(view));

		Assert.That(editor.Title, Is.EqualTo("View Properties: v_customer"));
		Assert.That(editor._QueryBox.Text, Is.EqualTo("SELECT id, name FROM customer"));
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._QueryBox.Text = "SELECT id, name, email FROM customer";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "DROP VIEW v_customer", "CREATE VIEW v_customer AS\nSELECT id, name, email FROM customer" }));

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Stored("v_customer"), Does.Contain("email"));
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._QueryBox.Text = "SELECT * FROM missing";
		Assert.That(_Wait(dialog._ApplyForTest()), Is.False);
		Assert.That(dialog._ErrorText, Does.Contain("missing"));
		Assert.That(_Stored("v_customer"), Does.Contain("email"));
	}


	/// <summary>Tests changing the settings of a database with the editor.</summary>
	[Test]
	public void DatabaseEditor()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		SqliteDatabaseSettings original = _Wait(db.GetSettingsAsync());

		using _DatabaseEditor editor = new(db, original);
		using CatalogObjectDialog dialog = new(editor, _CreateContext(db));

		Assert.That(editor.Title, Is.EqualTo("Database Properties: main.db"));
		Assert.That(editor._JournalBox.SelectedItem, Is.EqualTo("DELETE"));
		Assert.That(editor._VacuumBox.SelectedItem, Is.EqualTo("NONE"));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._VacuumNote, Is.Empty);

		editor._VersionBox.Value = 3;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "PRAGMA main.user_version = 3" }));
		editor._VacuumBox.SelectedItem = "INCREMENTAL";
		Assert.That(editor._VacuumNote, Is.Not.Empty);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "PRAGMA main.auto_vacuum = INCREMENTAL", "VACUUM main", "PRAGMA main.user_version = 3" }));

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Wait(db.GetSettingsAsync()).AutoVacuum, Is.EqualTo("INCREMENTAL"));
		Assert.That(_Wait(db.GetSettingsAsync()).UserVersion, Is.EqualTo(3));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._VacuumNote, Is.Empty);

		editor._JournalBox.SelectedItem = "WAL";
		editor._PageSizeBox.SelectedItem = "8192";
		Assert.That(editor.Error, Is.EqualTo("The page size cannot be changed in WAL mode. Choose another journal mode first."));
		Assert.That(dialog._CanAccept, Is.False);
	}


	/// <summary>Tests the object selector: groups check their items and follow them.</summary>
	[Test]
	public void ObjectSelector()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogFolder tables = _Folder(db, CatalogKind.Table);
		CatalogFolder views = _Folder(db, CatalogKind.View);
		int changes = 0;

		using CatalogObjectSelector selector = new();
		selector.CheckedChanged += (s, e) => changes++;
		selector.AddGroup(tables, _UserObjects(tables));
		selector.AddGroup(views, _UserObjects(views), true);

		Assert.That(selector.CheckedItems.Select(m => m.Name), Is.EqualTo(new[] { "v_customer" }));
		Assert.That(selector._TreeView.Nodes[0].Checked, Is.False);
		Assert.That(selector._TreeView.Nodes[1].Checked, Is.True);

		Assert.That(selector.SetChecked(_Table("customer")), Is.True);
		Assert.That(selector.GetChecked(tables).Select(m => m.Name), Is.EqualTo(new[] { "customer" }));
		Assert.That(selector._TreeView.Nodes[0].Checked, Is.False);

		selector._TreeView.Nodes[0].Checked = true;
		Assert.That(selector.GetChecked(tables).Select(m => m.Name), Is.EqualTo(new[] { "customer", "log" }));

		selector._TreeView.Nodes[1].Nodes[0].Checked = false;
		Assert.That(selector._TreeView.Nodes[1].Checked, Is.False);
		Assert.That(selector.GetChecked(views), Is.Empty);

		selector.CheckAll(false);
		Assert.That(selector.CheckedItems, Is.Empty);
		selector.CheckAll(true);
		Assert.That(selector.CheckedItems.Count, Is.EqualTo(3));
		Assert.That(changes, Is.GreaterThanOrEqualTo(7));
	}


	/// <summary>Tests the task dialog: errors, progress, messages, stopping and failures.</summary>
	[Test]
	public void TaskDialog_Run()
	{
		using TestTaskEditor editor = new();
		CatalogCommandContext context = _CreateContext(_Provider.Catalog.Items[0]);
		Form? configured = null;
		context.ConfigureDialog = m => configured = m;
		using CatalogTaskDialog dialog = new(editor, context);

		Assert.That(configured, Is.SameAs(dialog));
		Assert.That(dialog.Name, Is.EqualTo("CatalogTaskDialog.TestTaskEditor"));
		Assert.That(dialog.Text, Is.EqualTo("Test Task"));
		Assert.That(dialog._CanAccept, Is.True);

		editor.Box.Text = "!";
		Assert.That(dialog._CanAccept, Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("Invalid input"));
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(editor.Runs, Is.EqualTo(0));
		editor.Box.Text = string.Empty;

		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("Done"));
		Assert.That(dialog.Completed, Is.True);

		TaskCompletionSource never = new();
		editor.Wait = never.Task;
		Task<bool> run = dialog._RunForTest();
		_Pump();
		Assert.That(dialog._StatusText, Is.EqualTo("Working"));
		Assert.That(editor.Box.Enabled, Is.False);
		Assert.That(dialog._CanAccept, Is.False);
		dialog._CancelForTest();
		Assert.That(_Wait(run), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("Stopped."));
		Assert.That(editor.Box.Enabled, Is.True);

		editor.Wait = null;
		editor.Fail = new InvalidOperationException("Broken");
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("Broken"));

		editor.Fail = null;
		editor.Message = null;
		Assert.That(_Wait(dialog._RunForTest()), Is.True);
		Assert.That(editor.Runs, Is.EqualTo(4));
	}


	/// <summary>Tests the export editor: preselection, errors and options.</summary>
	[Test]
	public void ExportEditor_Options()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogFolder tables = _Folder(db, CatalogKind.Table);
		CatalogFolder views = _Folder(db, CatalogKind.View);
		SqliteTableItem customer = _Table("customer");
		CatalogCommandContext context = _CreateContext(customer);

		using _ExportEditor editor = new(db, _Provider.File, tables, _UserObjects(tables), views, _UserObjects(views), customer, context);
		Assert.That(editor.Title, Is.EqualTo("Export: main.db"));
		Assert.That(editor._OffersTab, Is.False);
		Assert.That(editor._FileBox.Text, Is.EqualTo(Path.Combine(_Dir, "main.sql")));
		Assert.That(editor.Error, Is.Null);

		SqliteExportOptions options = editor._GetOptions();
		Assert.That(options.Tables, Is.EqualTo(new[] { "customer" }));
		Assert.That(options.Views, Is.Empty);
		Assert.That(options.Structure && options.Data && options.Indexes && options.Triggers && options.Transaction && options.ForeignKeysOff, Is.True);
		Assert.That(options.RowsPerInsert, Is.EqualTo(100));

		editor._DropBox.SelectedIndex = 2;
		editor._RowsBox.Value = 5;
		Assert.That(editor._GetOptions().Drop, Is.EqualTo(SqliteExportDrop.IF_NOT_EXISTS));
		Assert.That(editor._GetOptions().RowsPerInsert, Is.EqualTo(5));

		editor._StructureBox.Checked = false;
		editor._DataBox.Checked = false;
		Assert.That(editor.Error, Is.EqualTo("Export the structure, the data or both."));
		editor.Target = _ExportTarget.DATABASE_FILE;
		Assert.That(editor._GetOptions().Structure, Is.True, "A database file always gets the structure.");
		Assert.That(editor._StructureBox.Enabled, Is.False);
		Assert.That(editor._FileBox.Text, Is.EqualTo(Path.Combine(_Dir, "main.db")));
		Assert.That(editor.Error, Is.EqualTo("The export cannot replace the database itself."));

		editor._FileBox.Text = string.Empty;
		Assert.That(editor.Error, Is.EqualTo("Enter a valid file name."));
		editor._ObjectSelector.CheckAll(false);
		Assert.That(editor.Error, Is.EqualTo("Select at least one table or view."));
	}


	/// <summary>Tests exporting with the editor to a script file, a new script tab and a database file.</summary>
	[Test]
	public void ExportEditor_Run()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogFolder tables = _Folder(db, CatalogKind.Table);
		CatalogFolder views = _Folder(db, CatalogKind.View);
		CatalogCommandContext context = _CreateContext(db);
		List<string> opened = [];
		context.OpenScript = opened.Add;
		_Execute("INSERT INTO customer (name, email) VALUES ('Alice', 'a@example.com')");

		using _ExportEditor editor = new(db, _Provider.File, tables, _UserObjects(tables), views, _UserObjects(views), null, context);
		using CatalogTaskDialog dialog = new(editor, context);
		Assert.That(editor._OffersTab, Is.True);
		Assert.That(editor._GetOptions().Tables, Is.EqualTo(new[] { "customer", "log" }));
		Assert.That(editor._GetOptions().Views, Is.EqualTo(new[] { "v_customer" }));

		string file = Path.Combine(_Dir, "export.sql");
		editor._FileBox.Text = file;
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("The script has been written to " + file + "."));
		byte[] bytes = File.ReadAllBytes(file);
		Assert.That(bytes[0], Is.Not.EqualTo(0xEF), "Scripts are written without BOM.");
		string text = System.Text.Encoding.UTF8.GetString(bytes);
		Assert.That(text, Does.Contain("\r\nCREATE TABLE customer").And.Contain("'Alice'"));
		Assert.That(text.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
		Assert.That(File.Exists(file + ".tmp"), Is.False);

		editor.Target = _ExportTarget.SCRIPT_TAB;
		Assert.That(_Wait(dialog._RunForTest()), Is.True);
		Assert.That(opened.Single(), Does.Contain("CREATE VIEW v_customer"));

		editor.Target = _ExportTarget.DATABASE_FILE;
		file = Path.Combine(_Dir, "export.db");
		editor._FileBox.Text = file;
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("The database " + file + " has been created."));

		SqliteProvider copy = new() { File = file };
		try
		{
			_Wait(copy.OpenAsync());
			SqlRun run = new("SELECT name FROM customer");
			_Wait(run.CollectAsync(copy.Descriptor.CreateInterpreter(copy).ExecuteAsync("SELECT name FROM customer")));
			Assert.That(run.Tables[0].Rows[0][0], Is.EqualTo("Alice"));
		}
		finally
		{
			_Wait(copy.DisposeAsync().AsTask());
			Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		}
	}


	/// <summary>Tests running a script with the import editor, with an error on the Result tab.</summary>
	[Test]
	public void ImportEditor_Script()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogCommandContext context = _CreateContext(db);
		string file = Path.Combine(_Dir, "import.sql");
		File.WriteAllText(file, "CREATE TABLE imported (x);\r\nINSERT INTO imported VALUES (1);\r\nINSERT INTO missing VALUES (1);\r\n", new System.Text.UTF8Encoding(true));

		using _ImportEditor editor = new(db, _Provider.File);
		using CatalogTaskDialog dialog = new(editor, context);
		Assert.That(editor.Title, Is.EqualTo("Import: main.db"));
		Assert.That(editor._FileBox.Text, Is.EqualTo(file));
		Assert.That(editor._ObjectsText, Is.EqualTo("A script imports what it contains."));
		Assert.That(editor.Error, Is.Null);

		editor._FileBox.Text = Path.Combine(_Dir, "missing.sql");
		Assert.That(editor.Error, Does.StartWith("The file "));
		editor._FileBox.Text = file;

		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("2 of 3 statements executed, 1 errors, 0 skipped. The changes have been rolled back. See the Result tab."));
		Assert.That(editor._ResultText, Does.Contain("Statement 3 (line 3): SQLite Error 1: 'no such table: missing'."));
		Assert.That(_Stored("imported"), Is.Null);

		editor._StopBox.Checked = false;
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(_Stored("imported"), Does.StartWith("CREATE TABLE imported"));
		Assert.That(editor.GetResult().Changed, Is.True);
	}


	/// <summary>Tests importing a database file with the import editor.</summary>
	[Test]
	public void ImportEditor_Database()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogCommandContext context = _CreateContext(db);
		string file = Path.Combine(_Dir, "source.db");
		SqliteProvider source = new() { File = file, CreateIfMissing = true };
		try
		{
			_Wait(source.OpenAsync());
			SqlRun run = new("");
			_Wait(run.CollectAsync(source.Descriptor.CreateInterpreter(source).ExecuteAsync("CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT); CREATE TABLE extra (x); INSERT INTO extra VALUES (5);")));
		}
		finally
		{
			_Wait(source.DisposeAsync().AsTask());
			Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		}

		using _ImportEditor editor = new(db, _Provider.File);
		using CatalogTaskDialog dialog = new(editor, context);
		editor.Source = _ImportSource.DATABASE_FILE;
		Assert.That(editor._FileBox.Text, Is.EqualTo(Path.Combine(_Dir, "import.db")));
		editor._FileBox.Text = _Provider.File;
		Assert.That(editor.Error, Is.EqualTo("The database cannot be imported into itself."));

		editor._FileBox.Text = file;
		Assert.That(editor.Error, Is.EqualTo("Reading the objects…"));
		_Wait(editor._LoadObjectsAsync());
		Assert.That(editor._ObjectsText, Is.EqualTo("Objects of source.db:"));
		Assert.That(editor._GetOptions().Tables, Is.EqualTo(new[] { "customer", "extra" }));
		Assert.That(editor.Error, Is.Null);

		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("These objects exist already: customer."));
		Assert.That(_Stored("extra"), Is.Null);

		editor._ExistingBox.SelectedIndex = (int) SqliteImportExisting.SKIP;
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("The objects of " + file + " have been imported."));
		Assert.That(_Execute("SELECT x FROM extra").Tables[0].Rows[0][0], Is.EqualTo(5L));
		Assert.That(editor.GetResult().Changed, Is.True);

		editor._ObjectSelector.CheckAll(false);
		Assert.That(editor.Error, Is.EqualTo("Select at least one table or view."));
	}


	/// <summary>Tests backing up and restoring with the backup editor.</summary>
	[Test]
	public void BackupEditor_Run()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogCommandContext context = _CreateContext(db);
		_Execute("INSERT INTO customer (name) VALUES ('Alice')");

		using _BackupEditor backup = new(db, _Provider.File, false);
		using CatalogTaskDialog backupDialog = new(backup, context);
		Assert.That(backup.Title, Is.EqualTo("Back Up: main.db"));
		Assert.That(backup._FileBox.Text, Does.StartWith(Path.Combine(_Dir, "main.")).And.EndWith(".db"));
		backup._FileBox.Text = _Provider.File;
		Assert.That(backup.Error, Is.EqualTo("The backup cannot replace the database itself."));

		string file = Path.Combine(_Dir, "backup.db");
		backup._FileBox.Text = file;
		Assert.That(backup.Error, Is.Null);
		Assert.That(_Wait(backupDialog._RunForTest()), Is.False);
		Assert.That(backupDialog._StatusText, Does.StartWith("The backup " + file + " has been written ("));
		Assert.That(backup.GetResult().Changed, Is.False);

		List<string> questions = [];
		backup._ConfirmForTest = m => { questions.Add(m); return false; };
		Assert.That(_Wait(backupDialog._RunForTest()), Is.False);
		Assert.That(questions.Single(), Is.EqualTo("The file " + file + " exists. Replace it?"));

		_Execute("DELETE FROM customer");
		using _BackupEditor restore = new(db, _Provider.File, true);
		using CatalogTaskDialog restoreDialog = new(restore, context);
		Assert.That(restore.Title, Is.EqualTo("Restore: main.db"));
		restore._FileBox.Text = Path.Combine(_Dir, "missing.db");
		Assert.That(restore.Error, Does.StartWith("The file "));
		restore._FileBox.Text = file;

		questions.Clear();
		restore._ConfirmForTest = m => { questions.Add(m); return false; };
		Assert.That(_Wait(restoreDialog._RunForTest()), Is.False);
		Assert.That(questions.Single(), Is.EqualTo("Replace the database main.db with the backup " + file + "? This cannot be undone."));
		Assert.That(_Execute("SELECT count(*) FROM customer").Tables[0].Rows[0][0], Is.EqualTo(0L));

		restore._ConfirmForTest = m => true;
		Assert.That(_Wait(restoreDialog._RunForTest()), Is.False);
		Assert.That(restoreDialog._StatusText, Is.EqualTo("The database has been restored from " + file + "."));
		Assert.That(_Execute("SELECT name FROM customer").Tables[0].Rows[0][0], Is.EqualTo("Alice"));
		Assert.That(restore.GetResult().Changed, Is.True);
	}


	/// <summary>Tests the check editor: options, problems in the grid, the status text.</summary>
	[Test]
	public void CheckEditor_Run()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogCommandContext context = _CreateContext(db);

		using _CheckEditor editor = new(db, null);
		using CatalogTaskDialog dialog = new(editor, context);
		Assert.That(editor.Title, Is.EqualTo("Check: main.db"));
		Assert.That(editor._QuickCheckBox.Enabled, Is.True);

		editor._FileCheckBox.Checked = false;
		Assert.That(editor._QuickCheckBox.Enabled, Is.False);
		editor._KeysCheckBox.Checked = false;
		Assert.That(editor.Error, Is.EqualTo("Choose at least one check."));

		editor._FileCheckBox.Checked = true;
		editor._KeysCheckBox.Checked = true;
		Assert.That(editor.Error, Is.Null);
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("No problems found."));
		Assert.That(editor._IssuesGrid.Rows, Is.Empty);

		_Execute("PRAGMA foreign_keys = OFF; CREATE TABLE item (id INTEGER PRIMARY KEY, customer_id INTEGER REFERENCES customer (id)); INSERT INTO item VALUES (5, 99)");
		editor._QuickCheckBox.Checked = true;
		Assert.That(_Wait(dialog._RunForTest()), Is.False);
		Assert.That(dialog._StatusText, Is.EqualTo("1 problem found."));
		DataGridViewRow row = editor._IssuesGrid.Rows[0];
		Assert.That(row.Cells.Cast<DataGridViewCell>().Select(m => m.Value), Is.EqualTo(new object[] { "Foreign key", "item", "5", "customer_id: no row in customer (id)." }));
		Assert.That(editor.GetResult().Changed, Is.False);

		using _CheckEditor table = new(db, "customer");
		Assert.That(table.Title, Is.EqualTo("Check: customer"));
		Assert.That(_Keys(_Table("customer")), Does.Contain("check"));
	}


	/// <summary>Tests New › Virtual Table…: the module switches the controls and the default columns, a content table fills the
	///          columns and the row id, the statements create an FTS5 table with triggers; the editor is read-only after
	///          creating.</summary>
	[Test]
	public void VirtualTableEditor_Run()
	{
		_Execute("CREATE TABLE articles (id INTEGER PRIMARY KEY, title TEXT, body TEXT); INSERT INTO articles (title, body) VALUES ('Hello', 'searchable words');");
		_Provider.Catalog.Invalidate();

		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogFolder folder = _Folder(db, CatalogKind.Table);
		using _VirtualTableEditor editor = new(db, folder, _Wait(folder.GetChildrenAsync().AsTask()));
		Assert.That(editor.Title, Is.EqualTo("New Virtual Table"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_search"));
		Assert.That(editor.Error, Is.EqualTo("Enter at least one column."));
		Assert.That(editor._RowIdBox.Enabled, Is.False);
		Assert.That(editor._ContentBox.Items.Cast<object>().Take(2), Is.EqualTo(new object[] { "(stored in the table)", "(none: contentless)" }));
		Assert.That(editor._ContentBox.Items.Cast<object>().Skip(2), Has.Member("articles").And.Member("customer"));

		editor._ModuleBox.SelectedIndex = 1;
		Assert.That(editor._ColumnsBox.Text, Is.EqualTo("id, min_x, max_x, min_y, max_y"));
		Assert.That(editor._UnindexedBox.Enabled, Is.False);
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("CREATE VIRTUAL TABLE new_search USING rtree(id, min_x, max_x, min_y, max_y)"));
		editor._ModuleBox.SelectedIndex = 0;
		Assert.That(editor._ColumnsBox.Text, Is.Empty);

		editor._ContentBox.Text = "articles";
		_Wait(editor._FillFromContentForTest());
		Assert.That(editor._ColumnsBox.Text, Is.EqualTo("title, body"));
		Assert.That(editor._RowIdBox.Text, Is.EqualTo("id"));
		Assert.That(editor._RowIdBox.Enabled, Is.True);
		editor._SyncCheckBox.Checked = true;
		editor._TokenizerBox.Text = "trigram";
		Assert.That(editor.Error, Is.Null);

		IReadOnlyList<string> statements = editor.GetStatements();
		Assert.That(statements[0], Is.EqualTo("CREATE VIRTUAL TABLE new_search USING fts5(title, body, content = 'articles', content_rowid = 'id', tokenize = 'trigram')"));
		Assert.That(statements, Has.Count.EqualTo(5));

		_Wait(editor.ApplyAsync(statements, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.IsReadOnly, Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("new_search"));
		Assert.That(_Execute("SELECT title FROM new_search WHERE title LIKE '%ell%'").Tables[0].Rows[0][0], Is.EqualTo("Hello"));
	}


	/// <summary>Tests Attach Database… and Detach Database…: the alias follows the file name, a missing file is created on request,
	///          the database is attached to the provider of the catalog without host; Detach goes through the host and passes the
	///          save option.</summary>
	[Test]
	public void AttachEditor_Run()
	{
		SqliteDatabaseItem db = (SqliteDatabaseItem) _Provider.Catalog.Items[0];
		CatalogCommandContext context = _CreateContext(db);
		Assert.That(context.CanSaveConnection, Is.False);

		using _AttachEditor editor = new(db, context, false);
		using CatalogTaskDialog dialog = new(editor, context);
		Assert.That(editor.Title, Is.EqualTo("Attach Database"));
		Assert.That(editor._SaveCheckBox.Enabled, Is.False);
		Assert.That(editor.Error, Is.EqualTo("Enter a database file."));

		string file = Path.Combine(_Dir, "attached.db");
		editor._FileBox.Text = file;
		Assert.That(editor._AliasBox.Text, Is.EqualTo("attached"));
		Assert.That(editor.Error, Is.EqualTo("The file does not exist."));
		editor._CreateCheckBox.Checked = true;
		Assert.That(editor.Error, Is.Null);

		editor._AliasBox.Text = "att";
		editor._FileBox.Text = Path.Combine(_Dir, "other.db");
		Assert.That(editor._AliasBox.Text, Is.EqualTo("att"), "A changed alias stays.");
		editor._FileBox.Text = file;

		Assert.That(_Wait(dialog._RunForTest()), Is.True);
		Assert.That(File.Exists(file), Is.True);
		Assert.That(editor.GetResult().Changed, Is.True);
		Assert.That(_Provider.Attachments, Is.EqualTo(new[] { "att=" + file }));

		SqliteDatabaseItem att = (SqliteDatabaseItem) _Provider.Catalog.Items.Single(m => m.Name == "att");
		Assert.That(_Keys(att), Does.Contain("detach"));
		Assert.That(_Keys(db), Does.Not.Contain("detach"));

		List<bool> calls = new();
		CatalogCommandContext hosted = _CreateContext(att);
		hosted.CanSaveConnection = true;
		hosted.ConfigureConnections = async (change, save, cancellationToken) =>
		{
			calls.Add(save);
			await change(_Provider, cancellationToken);
		};

		using _AttachEditor detach = new(att, hosted, true);
		using CatalogTaskDialog detachDialog = new(detach, hosted);
		Assert.That(detach.Title, Is.EqualTo("Detach Database: att"));
		Assert.That(detach._SaveCheckBox.Enabled, Is.True);
		detach._SaveCheckBox.Checked = true;

		Assert.That(_Wait(detachDialog._RunForTest()), Is.True);
		Assert.That(calls, Is.EqualTo(new[] { true }));
		Assert.That(_Provider.Attachments, Is.Empty);
		Assert.That(_Provider.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { "main" }));
	}


	/// <summary>Tests "Query › SELECT": the statement is opened in a new tab, or copied to the editor without tabs.</summary>
	[Test]
	public void Select_Run()
	{
		ICatalogCommand select = CatalogCommands.GetCommands(_Table("customer")).Single(m => m.Key == "select");
		CatalogCommandContext context = _CreateContext(_Table("customer"));
		List<string> opened = [], copied = [];
		context.OpenScript = opened.Add;
		context.CopyToEditor = copied.Add;

		Assert.That(_Wait(select.ExecuteAsync(context)).Changed, Is.False);
		Assert.That(opened.Single(), Is.EqualTo("SELECT id," + Environment.NewLine + "       name," + Environment.NewLine + "       email" + Environment.NewLine + "FROM customer;"));
		Assert.That(copied, Is.Empty);

		context.OpenScript = null;
		_Wait(select.ExecuteAsync(context));
		Assert.That(copied.Single(), Does.StartWith("SELECT id,"));
	}
}
