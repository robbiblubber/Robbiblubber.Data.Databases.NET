namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class tests the commands of the "New" submenu, the object editors and the window "Process List…" of the MySQL
///          family; <see cref="MySqlCommandTests"/> and <see cref="MariaDbCommandTests"/> run the tests for MySQL and
///          MariaDB.</summary>
/// <remarks>The tests need a server; its connection string is read from the environment variable of the provider. Each test works
///          in a database of its own, which is dropped afterwards.</remarks>
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public abstract class MySqlBaseCommandTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test objects.</summary>
	private const string _SCRIPT = "CREATE TABLE article (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(20) NOT NULL, created TIMESTAMP DEFAULT CURRENT_TIMESTAMP);\n" +
								   "CREATE VIEW article_names AS SELECT name FROM article;\n" +
								   "INSERT INTO article (name) VALUES ('a'), ('b')";

	/// <summary>Script that creates a function, a procedure, a trigger and an event.</summary>
	private const string _OBJECTS = "CREATE FUNCTION article_count() RETURNS INT DETERMINISTIC READS SQL DATA RETURN (SELECT COUNT(*) FROM article);\n" +
									"CREATE PROCEDURE article_add(IN n VARCHAR(20)) INSERT INTO article (name) VALUES (n);\n" +
									"CREATE TRIGGER article_bi BEFORE INSERT ON article FOR EACH ROW SET NEW.name = TRIM(NEW.name);\n" +
									"CREATE EVENT article_cleanup ON SCHEDULE EVERY 1 DAY DISABLE DO DELETE FROM article WHERE id < 0";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private MySqlBaseProvider? _Provider = null;

	/// <summary>Further providers of the test.</summary>
	private readonly List<MySqlBaseProvider> _Others = [];

	/// <summary>Database of the test.</summary>
	private string _Database = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the environment variable with the connection string of the test server.</summary>
	protected abstract string _EnvironmentVariable
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a provider.</summary>
	/// <returns>Returns the provider.</returns>
	protected abstract MySqlBaseProvider _CreateProvider();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Drops the database of the test and closes the providers.</summary>
	[TearDown]
	public void TearDownTest()
	{
		foreach(MySqlBaseProvider i in _Others)
		{
			try { _Wait(i.DisposeAsync().AsTask()); } catch(Exception) {}
		}
		_Others.Clear();
		if(_Provider is null) { return; }

		try
		{
			_Execute("DROP DATABASE IF EXISTS `" + _Database + "`");
		}
		finally
		{
			_Wait(_Provider.DisposeAsync().AsTask());
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(20);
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


	/// <summary>Gets a child item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).Single(m => m.Name == name);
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

	/// <summary>Executes a script and checks that it has no errors.</summary>
	/// <param name="script">Script.</param>
	private void _Execute(string script)
	{
		SqlRun run = new(script);
		_Wait(run.CollectAsync(_Provider!.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(script)));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty, script);
	}


	/// <summary>Opens a provider for the test server with the test objects in a new database, or ignores the test if no server is
	///          configured.</summary>
	/// <returns>Returns the database item.</returns>
	private MySqlBaseDatabaseItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_EnvironmentVariable);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _EnvironmentVariable + " to the connection string of a test server."); }

		_Database = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		MySqlBaseProvider admin = _CreateProvider();
		admin.EnhancedConnectionString = cs!;
		_Wait(admin.OpenAsync());
		try
		{
			SqlRun run = new("CREATE DATABASE");
			_Wait(run.CollectAsync(admin.Descriptor.CreateInterpreter(admin).ExecuteAsync("CREATE DATABASE `" + _Database + "`")));
		}
		finally { _Wait(admin.DisposeAsync().AsTask()); }

		_Provider = _CreateProvider();
		_Provider.EnhancedConnectionString = cs + ";Database=" + _Database;
		_Wait(_Provider.OpenAsync());
		_Execute(_SCRIPT);

		return (MySqlBaseDatabaseItem) _Child(_Provider.Catalog.Items[0], _Database);
	}


	/// <summary>Opens another connection to the test database.</summary>
	/// <returns>Returns the provider.</returns>
	private MySqlBaseProvider _OpenOther()
	{
		MySqlBaseProvider rval = _CreateProvider();
		rval.EnhancedConnectionString = Environment.GetEnvironmentVariable(_EnvironmentVariable) + ";Database=" + _Database;
		_Wait(rval.OpenAsync());
		_Others.Add(rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the editors, the template, "Process List…", "Statistics…", "Privileges…" and "Grant Wizard…".</summary>
	[Test]
	public void Commands_Available()
	{
		MySqlBaseDatabaseItem database = _Open();
		_Execute(_OBJECTS);
		if(database.Catalog.Features.SupportsSequences) { _Execute("CREATE SEQUENCE article_seq"); }
		ICatalogItem server = _Provider!.Catalog.Items[0];
		ICatalogItem tables = _Child(database, "Tables");
		ICatalogItem article = _Child(tables, "article");
		ICatalogItem system = _Child(server, "mysql");
		bool sequences = database.Catalog.Features.SupportsSequences;
		// mysql.db is a table on MySQL and MariaDB; mysql.user is a view on MariaDB

		Assert.That(_Keys(server, CatalogCommandKind.MONITOR), Does.Contain("processes"));
		Assert.That(_Keys(database, CatalogCommandKind.MONITOR), Does.Contain("processes"));
		Assert.That(_Keys(system, CatalogCommandKind.MONITOR), Does.Contain("processes"));
		Assert.That(_Keys(tables, CatalogCommandKind.MONITOR), Does.Not.Contain("processes"));
		Assert.That(_Keys(server, CatalogCommandKind.MONITOR), Does.Contain("statistics"));
		Assert.That(_Keys(database, CatalogCommandKind.MONITOR), Does.Contain("statistics"));
		Assert.That(_Keys(system, CatalogCommandKind.MONITOR), Does.Not.Contain("statistics"));
		Assert.That(_Keys(tables, CatalogCommandKind.MONITOR), Does.Not.Contain("statistics"));

		Assert.That(_Keys(server, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.database", "new.user", "new.role" }));
		string[] dbTemplates = (sequences ? ["new.table", "new.view", "new.sequence", "new.function", "new.procedure", "new.event"]
										  : ["new.table", "new.view", "new.function", "new.procedure", "new.event"]);
		Assert.That(_Keys(database, CatalogCommandKind.NEW), Is.EqualTo(dbTemplates));
		Assert.That(_Keys(system, CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(tables, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.table" }));
		Assert.That(_Keys(_Child(database, "Views"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.view" }));
		Assert.That(_Keys(_Child(database, "Functions"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.function" }));
		Assert.That(_Keys(_Child(database, "Procedures"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.procedure" }));
		Assert.That(_Keys(_Child(database, "Events"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.event" }));
		if(sequences) { Assert.That(_Keys(_Child(database, "Sequences"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.sequence" })); }
		Assert.That(_Keys(article, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column", "new.unique", "new.check", "new.foreignkey", "new.trigger", "new.index" }));
		Assert.That(_Keys(_Child(article, "Triggers"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.trigger" }));
		Assert.That(_Keys(_Child(article, "Indexes"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.index" }));
		Assert.That(_Keys(_Child(article, "Columns"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column" }));
		Assert.That(_Keys(_Child(article, "Constraints"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.unique", "new.check", "new.foreignkey" }));
		Assert.That(_Keys(_Child(_Child(database, "Views"), "article_names"), CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(_Child(_Child(_Child(server, "mysql"), "Tables"), "db"), CatalogCommandKind.NEW), Is.Empty);

		Assert.That(_Keys(article, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.table" }));
		Assert.That(_Keys(_Child(_Child(article, "Columns"), "name"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.column" }));
		Assert.That(_Keys(_Child(_Child(article, "Constraints"), "PRIMARY"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.constraint" }));
		Assert.That(_Keys(_Child(_Child(article, "Indexes"), "PRIMARY"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.index" }));
		Assert.That(_Keys(_Child(_Child(article, "Triggers"), "article_bi"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.trigger" }));
		Assert.That(_Keys(_Child(_Child(database, "Views"), "article_names"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.view" }));
		Assert.That(_Keys(_Child(_Child(database, "Functions"), "article_count"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.function" }));
		Assert.That(_Keys(_Child(_Child(database, "Procedures"), "article_add"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.procedure" }));
		Assert.That(_Keys(_Child(_Child(database, "Events"), "article_cleanup"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.event" }));
		if(sequences) { Assert.That(_Keys(_Child(_Child(database, "Sequences"), "article_seq"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.sequence" })); }
		Assert.That(_Keys(_Child(_Child(_Child(server, "mysql"), "Tables"), "db"), CatalogCommandKind.PROPERTIES), Is.Empty);

		ICatalogItem users = _Provider.Catalog.Items[1];
		ICatalogItem roles = _Provider.Catalog.Items[2];
		// any account that is no system account will do; the test user depends on the connection string
		ICatalogItem account = _Wait(users.GetChildrenAsync().AsTask()).First(m => !m.Flags.HasFlag(CatalogItemFlag.SYSTEM));
		Assert.That(_Keys(users, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.user" }));
		Assert.That(_Keys(roles, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.role" }));
		Assert.That(_Keys(account, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.user" }));
		Assert.That(_Keys(account, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.user" }));
		Assert.That(_Keys(server, CatalogCommandKind.PROPERTIES), Is.Empty);

		Assert.That(_Keys(server, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		Assert.That(_Keys(database, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges", "grantwizard" }));
		Assert.That(_Keys(system, CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(tables, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		Assert.That(_Keys(_Child(database, "Views"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		Assert.That(_Keys(_Child(database, "Functions"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		Assert.That(_Keys(_Child(database, "Procedures"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		Assert.That(_Keys(_Child(database, "Events"), CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(article, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		Assert.That(_Keys(_Child(article, "Columns"), CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(_Child(_Child(article, "Columns"), "name"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		Assert.That(_Keys(_Child(_Child(article, "Triggers"), "article_bi"), CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(_Child(_Child(database, "Views"), "article_names"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		Assert.That(_Keys(_Child(_Child(database, "Functions"), "article_count"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		Assert.That(_Keys(_Child(_Child(database, "Procedures"), "article_add"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		Assert.That(_Keys(_Child(_Child(database, "Events"), "article_cleanup"), CatalogCommandKind.PRIVILEGES), Is.Empty);
		if(sequences)
		{
			Assert.That(_Keys(_Child(database, "Sequences"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
			Assert.That(_Keys(_Child(_Child(database, "Sequences"), "article_seq"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		}
		Assert.That(_Keys(_Child(_Child(_Child(server, "mysql"), "Tables"), "db"), CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(users, CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(account, CatalogCommandKind.PRIVILEGES), Is.Empty);
	}


	/// <summary>Tests that the template for databases opens in the editor and runs; the other objects have editors.</summary>
	[Test]
	public void Templates_Run()
	{
		MySqlBaseDatabaseItem database = _Open();
		ICatalogItem server = _Provider!.Catalog.Items[0];
		MySqlBaseImporter importer = new(database.Catalog);
		Assert.That(CatalogCommands.GetCommands(database).OfType<MySqlBaseTemplateCommand>(), Is.Empty);

		List<string> inserted = [];
		ICatalogCommand db = CatalogCommands.GetCommands(server).Single(m => m.Key == "new.database");
		_Wait(db.ExecuteAsync(new CatalogCommandContext(server, null) { CopyToEditor = inserted.Add }));
		Assert.That(inserted.Single(), Does.StartWith("CREATE DATABASE new_database\n    CHARACTER SET utf8mb4\n"));
		string name = _Database + "_new";
		try
		{
			Assert.That(_Wait(importer.ExecuteScriptAsync(inserted[0].Replace("new_database", name))).Errors, Is.Empty);
		}
		finally { _Execute("DROP DATABASE IF EXISTS `" + name + "`"); }

		Assert.Throws<InvalidOperationException>(() => db.ExecuteAsync(new CatalogCommandContext(server, null)));
	}


	/// <summary>Tests the formatting of durations.</summary>
	[Test]
	public void ProcessList_FormatDuration()
	{
		Assert.That(_ProcessListWindow._FormatDuration(TimeSpan.FromSeconds(12.7)), Is.EqualTo("12 s"));
		Assert.That(_ProcessListWindow._FormatDuration(TimeSpan.FromSeconds(185)), Is.EqualTo("3:05"));
		Assert.That(_ProcessListWindow._FormatDuration(new TimeSpan(2, 3, 5)), Is.EqualTo("2:03:05"));
		Assert.That(_ProcessListWindow._FormatDuration(new TimeSpan(5, 2, 3, 5)), Is.EqualTo("5 d 2:03:05"));
	}


	/// <summary>Tests the window: processes, the database filter, the selection and killing.</summary>
	[Test]
	public void ProcessList_Window()
	{
		MySqlBaseDatabaseItem database = _Open();
		MySqlBaseProvider other = _OpenOther();
		long holder = _Wait(((MySqlBaseCatalog) other.Catalog).UseConnectionAsync(async (m, n) =>
		{
			await MySqlBaseCatalog._ReadAsync(m, "START TRANSACTION", n);
			await MySqlBaseCatalog._ReadAsync(m, "UPDATE article SET name = 'c' WHERE id = 1", n);
			return (MySqlBaseCatalog._Long((await MySqlBaseCatalog._ReadAsync(m, "SELECT CONNECTION_ID()", n))[0][0]) ?? 0);
		}));

		using Form owner = new() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false };
		owner.Show();
		List<string> copied = [];
		CatalogCommandContext context = new(database, owner) { CopyToEditor = copied.Add };

		_Wait(CatalogCommands.GetCommands(database).Single(m => m.Key == "processes").ExecuteAsync(context));
		_ProcessListWindow w = owner.OwnedForms.OfType<_ProcessListWindow>().Single();
		try
		{
			w._ShowMessages = false;
			Assert.That(w.Text, Does.EndWith(_Database));
			Assert.That(w._DatabaseBox.Visible, Is.True);
			w._IdleBox.Checked = true;
			Assert.That(_Wait(w._RefreshAsync()), Is.True);
			Assert.That(w._Processes.Rows.Count, Is.EqualTo(w._Snapshot!.Processes.Count));
			Assert.That(w._Status, Does.Contain(w._Snapshot.Processes.Count.ToString()));
			Assert.That(w._SelectProcess(holder), Is.True);
			Assert.That(w._SelectedId, Is.EqualTo(holder));
			Assert.That(w._Snapshot.GetProcess(holder)!.RowsModified, Is.EqualTo(1));

			w._DatabaseBox.Checked = true;
			_Wait(w._RefreshAsync());
			Assert.That(w._Snapshot!.Processes.All(m => m.Database == _Database), Is.True);
			Assert.That(w._SelectedId, Is.EqualTo(holder), "The selection is kept.");

			Assert.That(_Wait(w._KillQueryAsync()), Is.False, "The connection is idle.");
			Assert.That(w._SelectProcess(holder), Is.True);
			Assert.That(_Wait(w._KillConnectionAsync()), Is.True);
			for(int i = 0; (i < 20) && (w._Snapshot!.GetProcess(holder) is not null); i++) { _Wait(Task.Delay(100)); _Wait(w._RefreshAsync()); }
			Assert.That(w._Snapshot!.GetProcess(holder), Is.Null);
			Assert.That(_Wait(database.Catalog._QueryAsync("SELECT name FROM article WHERE id = 1", CancellationToken.None))[0][0], Is.EqualTo("a"));
		}
		finally { w.Close(); }
	}


	/// <summary>Tests the table editor for an existing table: renaming, adding and moving columns, the comment and applying the
	///          changes.</summary>
	[Test]
	public void TableEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		MySqlBaseTableDefinition original = _Wait(MySqlBaseTableDefinition.LoadAsync(database.Catalog, _Database, "article"))!;
		IReadOnlyList<string> engines = _Wait(MySqlBaseTableDefinition.GetEnginesAsync(database.Catalog));
		IReadOnlyList<string> collations = _Wait(MySqlBaseTableDefinition.GetCollationsAsync(database.Catalog));

		using _TableEditor editor = new(database.Catalog, _Database, null, ["article"], engines, collations, original, column: "name");
		Assert.That(editor.IsReadOnly, Is.False);
		Assert.That(editor._SelectedRow!.Cells[0].Value, Is.EqualTo("name"));
		Assert.That(editor._EngineBox.Text, Is.EqualTo("InnoDB"));
		Assert.That(editor._VersioningBox.Visible, Is.EqualTo(database.Catalog.Features.SupportsSystemVersioning));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.Error, Is.Null);

		editor._ColumnsGrid.Rows[1].Cells[0].Value = "title";
		editor._AddColumnForTest("price", "decimal(10,2)");
		editor._MoveColumnForTest(3, -2);
		editor._CommentBox.Text = "Articles";
		Assert.That(editor._Definition.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "price", "title", "created" }));
		Assert.That(editor.Error, Is.Null);

		IReadOnlyList<string> sql = editor.GetStatements();
		Assert.That(sql, Has.Count.EqualTo(2));
		Assert.That(sql[0], Does.Contain("ADD COLUMN price decimal(10,2) AFTER id").And.Contain("CHANGE COLUMN name title"));
		Assert.That(sql[1], Does.EndWith("COMMENT = 'Articles'"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);

		MySqlBaseTableDefinition r = _Wait(MySqlBaseTableDefinition.LoadAsync(database.Catalog, _Database, "article"))!;
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "price", "title", "created" }));
		Assert.That(r.Comment, Is.EqualTo("Articles"));
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("article"));

		editor._ColumnsGrid.Rows[0].Cells[0].Value = string.Empty;
		Assert.That(editor.Error, Is.Not.Null);
	}


	/// <summary>Tests the table editor for a new table with a foreign key, and the pages that the commands select.</summary>
	[Test]
	public void TableEditor_Create()
	{
		MySqlBaseDatabaseItem database = _Open();
		using _TableEditor editor = new(database.Catalog, _Database, null, ["article", "new_table"], ["InnoDB"], ["utf8mb4_bin"], null);
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_table_2"));
		Assert.That(editor._Definition.Columns.Single().IsAutoIncrement, Is.True);

		editor._AddColumnForTest("article_id", "int");
		editor._AddKeyForTest(new MySqlBaseForeignKey(["article_id"], "article", ["id"]) { OnDelete = "CASCADE" });
		editor._AddConstraintForTest(new MySqlBaseUniqueConstraint(["article_id"], "uq_article"));
		editor._AddConstraintForTest(new MySqlBaseCheckConstraint("article_id > 0"));
		Assert.That(editor.Error, Is.Null);

		string sql = editor.GetStatements().Single();
		Assert.That(sql, Does.StartWith("CREATE TABLE " + _Database + ".new_table_2 (\n    id int NOT NULL AUTO_INCREMENT,\n    article_id int,\n    PRIMARY KEY (id),\n"));
		Assert.That(sql, Does.Contain("UNIQUE KEY uq_article (article_id)").And.Contain("FOREIGN KEY (article_id) REFERENCES article (id) ON DELETE CASCADE"));
		_Wait(editor.ApplyAsync([sql], CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("new_table_2"));

		MySqlBaseTableDefinition original = _Wait(MySqlBaseTableDefinition.LoadAsync(database.Catalog, _Database, "new_table_2"))!;
		using _TableEditor unique = new(database.Catalog, _Database, null, [], [], [], original, constraint: "uq_article");
		Assert.That(unique._SelectedRow!.DataGridView, Is.SameAs(unique._ConstraintsGrid));
		using _TableEditor key = new(database.Catalog, _Database, null, [], [], [], original, newConstraint: CatalogConstraintType.FOREIGN_KEY);
		Assert.That(key._SelectedRow!.DataGridView, Is.SameAs(key._KeysGrid));
		Assert.That(key.Error, Is.Not.Null, "The new foreign key has no columns.");
		using _TableEditor column = new(database.Catalog, _Database, null, [], [], [], original, newColumn: true);
		Assert.That(column._Definition.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "article_id", "column1" }));
	}


	/// <summary>Tests the index editor: a new index with a prefix, then renaming and hiding it.</summary>
	[Test]
	public void IndexEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		using _IndexEditor editor = new(database.Catalog, _Database, "article", ["id", "name", "created"], null, ["PRIMARY"], null);
		Assert.That(editor._NameBox.Text, Is.EqualTo("ix_article"));
		Assert.That(editor._CanAddExpressions, Is.EqualTo(database.Catalog.Features.SupportsFunctionalIndexes));
		Assert.That(editor.Error, Is.Not.Null, "The index has no columns.");

		editor._AddColumnForTest("name");
		editor._ColumnsGrid.Rows[0].Cells[1].Value = "5";
		editor._CommentBox.Text = "by name";
		Assert.That(editor.Error, Is.Null);
		IReadOnlyList<string> sql = editor.GetStatements();
		Assert.That(sql.Single(), Is.EqualTo("CREATE INDEX ix_article ON " + _Database + ".article (name(5)) COMMENT 'by name'"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._NameBox.Text = "ix_name";
		editor._InvisibleBox.Checked = true;
		sql = editor.GetStatements();
		Assert.That(sql, Has.Count.EqualTo(2));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("ix_name"));

		MySqlBaseIndexDefinition r = _Wait(MySqlBaseIndexDefinition.LoadAsync(database.Catalog, _Database, "article", "ix_name"))!;
		Assert.That(r.IsInvisible, Is.True);
		Assert.That(r.Columns.Single().Length, Is.EqualTo(5));

		MySqlBaseIndexDefinition pk = _Wait(MySqlBaseIndexDefinition.LoadAsync(database.Catalog, _Database, "article", "PRIMARY"))!;
		using _IndexEditor primary = new(database.Catalog, _Database, "article", ["id"], null, [], pk);
		Assert.That(primary.IsReadOnly, Is.True);
		Assert.That(primary.GetStatements(), Is.Empty);
	}

	/// <summary>Tests the view editor: a new view with column names and a preview, then renaming and changing it.</summary>
	[Test]
	public void ViewEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		using _ViewEditor editor = new(database.Catalog, _Database, null, ["article", "article_names", "new_view"], null, null);
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_view_2"));
		Assert.That(editor.Error, Is.Not.Null, "The view has no query.");

		editor._QueryBox.Text = "SELECT id, name FROM article";
		editor._ColumnsBox.Text = "article_id, article_name";
		editor._AlgorithmBox.SelectedItem = MySqlBaseViewDefinition.MERGE;
		Assert.That(editor.Error, Is.Null);
		_Wait(editor._PreviewForTest());
		Assert.That(editor._PreviewGrid.Columns.Cast<DataGridViewColumn>().Select(m => m.HeaderText), Is.EqualTo(new[] { "article_id", "article_name" }));
		Assert.That(editor._PreviewGrid.Rows.Count, Is.EqualTo(2));

		IReadOnlyList<string> sql = editor.GetStatements();
		Assert.That(sql.Single(), Does.StartWith("CREATE ALGORITHM=MERGE VIEW " + _Database + ".new_view_2 (article_id, article_name) AS\n"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._NameBox.Text = "article_view";
		editor._CheckOptionBox.SelectedItem = "CASCADED";
		sql = editor.GetStatements();
		Assert.That(sql, Has.Count.EqualTo(2));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("article_view"));
		Assert.That(_Wait(MySqlBaseViewDefinition.LoadAsync(database.Catalog, _Database, "article_view"))!.CheckOption, Is.EqualTo("CASCADED"));
	}


	/// <summary>Tests the trigger editor: a new trigger that changes the rows, then changing its timing.</summary>
	[Test]
	public void TriggerEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		using _TriggerEditor editor = new(database.Catalog, _Database, "article", null, [], null, null);
		Assert.That(editor._NameBox.Text, Is.EqualTo("trg_article"));
		Assert.That(editor._BodyBox.CompletionPrefix, Is.EqualTo("CREATE TRIGGER t BEFORE INSERT ON " + _Database + ".article FOR EACH ROW\n"));
		editor._BodyBox.Text = "SET NEW.name = UPPER(NEW.name)";
		Assert.That(editor.Error, Is.Null);

		IReadOnlyList<string> sql = editor.GetStatements();
		Assert.That(sql.Single(), Is.EqualTo("CREATE TRIGGER " + _Database + ".trg_article BEFORE INSERT ON " + _Database + ".article FOR EACH ROW\nSET NEW.name = UPPER(NEW.name)"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);
		_Execute("INSERT INTO article (name) VALUES ('low')");
		Assert.That(_Wait(database.Catalog._QueryAsync("SELECT name FROM article WHERE id = 3", CancellationToken.None))[0][0], Is.EqualTo("LOW"));

		editor._EventBox.SelectedItem = MySqlBaseTriggerDefinition.UPDATE;
		Assert.That(editor._BodyBox.CompletionPrefix, Does.StartWith("CREATE TRIGGER t BEFORE UPDATE ON "));
		sql = editor.GetStatements();
		Assert.That(sql, Is.Not.Empty);
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(_Wait(MySqlBaseTriggerDefinition.LoadAsync(database.Catalog, _Database, "trg_article"))!.Event, Is.EqualTo(MySqlBaseTriggerDefinition.UPDATE));
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("trg_article"));
	}


	/// <summary>Tests the event editor: a new disabled event, then changing its schedule.</summary>
	[Test]
	public void EventEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		using _EventEditor editor = new(database.Catalog, _Database, null, [], "OFF", null, null);
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_event"));
		Assert.That(editor._StatusBox.SelectedItem, Is.EqualTo(MySqlBaseEventDefinition.DISABLED));
		Assert.That(editor._EveryBox.Checked, Is.True);
		Assert.That(editor._AtBox.Enabled, Is.False);
		Assert.That(editor.Error, Is.Not.Null, "The event has no body.");

		editor._BodyBox.Text = "DELETE FROM article WHERE id < 0";
		editor._IntervalBox.Text = "6";
		editor._UnitBox.SelectedItem = "HOUR";
		editor._CommentBox.Text = "cleanup";
		Assert.That(editor.Error, Is.Null);
		IReadOnlyList<string> sql = editor.GetStatements();
		Assert.That(sql.Single(), Does.StartWith("CREATE EVENT " + _Database + ".new_event\n    ON SCHEDULE EVERY 6 HOUR\n    ON COMPLETION NOT PRESERVE\n    DISABLE\n    COMMENT 'cleanup'"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._OnceBox.Checked = true;
		Assert.That(editor._AtBox.Enabled, Is.True);
		editor._AtBox.Text = "2037-01-01 00:00:00";
		editor._NameBox.Text = "article_once";
		sql = editor.GetStatements();
		Assert.That(sql.Single(), Does.Contain("ON SCHEDULE AT '2037-01-01 00:00:00'").And.Contain("RENAME TO " + _Database + ".article_once"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		MySqlBaseEventDefinition r = _Wait(MySqlBaseEventDefinition.LoadAsync(database.Catalog, _Database, "article_once"))!;
		Assert.That(r.IsRecurring, Is.False);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("article_once"));
	}


	/// <summary>Tests the routine editor: a new function, then changing its comment and its parameters; and a procedure.</summary>
	[Test]
	public void RoutineEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		using _RoutineEditor editor = new(database.Catalog, _Database, true, null, [], null, null);
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_function"));
		Assert.That(editor._ParametersGrid.Columns[0].Visible, Is.False, "Functions have no modes.");
		Assert.That(editor.Error, Is.Null);

		IReadOnlyList<string> sql = editor.GetStatements();
		Assert.That(sql.Single(), Does.StartWith("CREATE FUNCTION " + _Database + ".new_function(value INT)\n    RETURNS INT\n    DETERMINISTIC\n    NO SQL\n"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(_Wait(database.Catalog._QueryAsync("SELECT " + _Database + ".new_function(21)", CancellationToken.None))[0][0], Is.EqualTo(42));

		editor._CommentBox.Text = "doubles";
		Assert.That(editor._RecreateText, Is.Empty);
		Assert.That(editor.GetStatements().Single(), Does.StartWith("ALTER FUNCTION "));

		editor._AddParameterForTest("factor", "INT");
		editor._BodyBox.Text = "RETURN value * factor";
		Assert.That(editor._RecreateText, Is.Not.Empty);
		sql = editor.GetStatements();
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(_Wait(database.Catalog._QueryAsync("SELECT " + _Database + ".new_function(5, 3)", CancellationToken.None))[0][0], Is.EqualTo(15));
		Assert.That(_Wait(MySqlBaseRoutineDefinition.LoadAsync(database.Catalog, _Database, "new_function", true))!.Comment, Is.EqualTo("doubles"));

		using _RoutineEditor procedure = new(database.Catalog, _Database, false, null, [], null, null);
		Assert.That(procedure._ParametersGrid.Columns[0].Visible, Is.True);
		procedure._AddParameterForTest("total", "BIGINT", MySqlBaseRoutineParameter.OUT);
		procedure._BodyBox.Text = "SELECT COUNT(*) INTO total FROM article";
		sql = procedure.GetStatements();
		Assert.That(sql.Single(), Does.StartWith("CREATE PROCEDURE " + _Database + ".new_procedure(IN value INT, OUT total BIGINT)"));
		_Wait(procedure.ApplyAsync(sql, CancellationToken.None));
		procedure.Applied();
		Assert.That(procedure.GetResult().SelectName, Is.EqualTo("new_procedure"));
	}


	/// <summary>Tests the account editor: a new role, a new user with password, limit and default role, then locking the user.</summary>
	[Test]
	public void AccountEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		MySqlBaseCatalog catalog = database.Catalog;
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);
		string role = ("r_" + _Database[^6..]), user = ("u_" + _Database[^6..]);
		string r = (maria ? ("`" + role + "`") : ("`" + role + "`@`%`"));

		try
		{
			using(_AccountEditor re = new(catalog, null, true, [], [], null))
			{
				Assert.That(re._NameBox.Text, Is.EqualTo("new_role"));
				re._NameBox.Text = role;
				Assert.That(re.Error, Is.Null);
				Assert.That(re.GetStatements(), Is.EqualTo(new[] { "CREATE ROLE " + r }));
				_Wait(re.ApplyAsync(re.GetStatements(), CancellationToken.None));
				re.Applied();
				Assert.That(re.GetStatements(), Is.Empty);
				Assert.That(re._NameBox.ReadOnly, Is.True);
				Assert.That(re.GetResult().SelectName, Is.EqualTo(role));
			}

			using _AccountEditor editor = new(catalog, null, false, [r], [], null);
			editor._NameBox.Text = user;
			editor._HostBox.Text = "localhost";
			editor._PasswordBox.Text = "pw-1";
			Assert.That(editor.Error, Is.Not.Null, "The passwords do not match.");
			editor._ConfirmBox.Text = "pw-1";
			editor._QueriesBox.Text = "x";
			Assert.That(editor.Error, Is.Not.Null);
			editor._QueriesBox.Text = "7";
			editor._RoleGrid.Rows.Add(role, false, true);
			Assert.That(editor.Error, Is.Null);

			IReadOnlyList<string> sql = editor.GetStatements();
			Assert.That(sql[0], Does.StartWith("CREATE USER `" + user + "`@`localhost` IDENTIFIED ").And.Contain(" WITH MAX_QUERIES_PER_HOUR 7"));
			Assert.That(string.Join("\n", sql), Does.Not.Contain("pw-1"));
			Assert.That(sql, Does.Contain("GRANT " + r + " TO `" + user + "`@`localhost`"));
			_Wait(editor.ApplyAsync(sql, CancellationToken.None));
			editor.Applied();
			Assert.That(editor.GetStatements(), Is.Empty);
			Assert.That(editor._PasswordBox.Text, Is.Empty);

			editor._LockedBox.Checked = true;
			sql = editor.GetStatements();
			Assert.That(sql.Single(), Is.EqualTo("ALTER USER `" + user + "`@`localhost` ACCOUNT LOCK"));
			_Wait(editor.ApplyAsync(sql, CancellationToken.None));
			editor.Applied();
			Assert.That(_Wait(MySqlBaseAccountDefinition.LoadAsync(catalog, user, "localhost"))!.IsLocked, Is.True);
			Assert.That(editor.GetResult().SelectName, Is.EqualTo(user + "@localhost"));
		}
		finally { _Execute("DROP USER IF EXISTS " + user + "@localhost; DROP ROLE IF EXISTS " + role); }
	}


	/// <summary>Tests the sequence editor (MariaDB): a new sequence, then restarting it.</summary>
	[Test]
	public void SequenceEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		if(!database.Catalog.Features.SupportsSequences) { Assert.Ignore("The server has no sequences."); }

		using _SequenceEditor editor = new(database.Catalog, _Database, null, [], null);
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_sequence"));
		editor._IncrementBox.Text = "10";
		Assert.That(editor.Error, Is.Null);
		editor._MaxBox.Text = "x";
		Assert.That(editor.Error, Is.Not.Null);
		editor._MaxBox.Text = "100000";

		IReadOnlyList<string> sql = editor.GetStatements();
		Assert.That(sql.Single(), Does.StartWith("CREATE SEQUENCE " + _Database + ".new_sequence\n    START WITH 1\n    INCREMENT BY 10\n"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._NextBox.Text, Is.EqualTo("1"));

		editor._RestartBox.Checked = true;
		editor._RestartValueBox.Text = "500";
		sql = editor.GetStatements();
		Assert.That(sql.Single(), Is.EqualTo("ALTER SEQUENCE " + _Database + ".new_sequence RESTART WITH 500"));
		_Wait(editor.ApplyAsync(sql, CancellationToken.None));
		editor.Applied();
		Assert.That(editor._RestartBox.Checked, Is.False);
		Assert.That(_Wait(database.Catalog._QueryAsync("SELECT NEXT VALUE FOR " + _Database + ".new_sequence", CancellationToken.None))[0][0], Is.EqualTo(500));
	}


	/// <summary>Tests the privileges window: a table with a column per privilege, adding, changing and removing a row; the
	///          server with the list of the privileges of the selected row.</summary>
	[Test]
	public void PrivilegesEditor_Edit()
	{
		MySqlBaseDatabaseItem database = _Open();
		MySqlBaseCatalog catalog = database.Catalog;
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);
		string role = ("r_" + _Database[^6..]);
		string r = (maria ? ("`" + role + "`") : ("`" + role + "`@`%`"));
		string t = ("`" + _Database + "`.`article`");

		try
		{
			_Execute("CREATE ROLE " + role);
			ICatalogItem article = _Child(_Child(database, "Tables"), "article");
			MySqlBasePrivileges privileges = _Wait(MySqlBasePrivileges.LoadAsync(article))!;

			using(_PrivilegesEditor editor = new(catalog, "article", privileges, [r]))
			{
				Assert.That(editor.Title, Is.EqualTo("Privileges: article"));
				Assert.That(editor._PrivilegeList, Is.Null);
				Assert.That(editor._GrantGrid.Columns.Count, Is.EqualTo(privileges.Available.Count + 2));
				Assert.That(editor._GrantGrid.Rows.Count, Is.EqualTo(0));
				Assert.That(editor.GetStatements(), Is.Empty);

				editor._AddButton.PerformClick();
				DataGridViewRow row = editor._GrantGrid.Rows[0];
				Assert.That(row.Cells[0].Value, Is.EqualTo(role));
				Assert.That(row.Cells[1].Value, Is.EqualTo(true));
				row.Cells[2].Value = true;
				Assert.That(editor.Error, Is.Null);
				Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT SELECT, INSERT ON " + t + " TO " + r }));
				_Wait(editor.ApplyAsync(editor.GetStatements(), CancellationToken.None));
				editor.Applied();
				Assert.That(editor.GetStatements(), Is.Empty);
				Assert.That(editor._GrantGrid.Rows.Count, Is.EqualTo(1));

				row = editor._GrantGrid.Rows[0];
				row.Cells[2].Value = false;
				row.Cells[^1].Value = true;
				Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "REVOKE INSERT ON " + t + " FROM " + r, "GRANT USAGE ON " + t + " TO " + r + " WITH GRANT OPTION" }));
				row.Cells[2].Value = true;
				row.Cells[^1].Value = false;

				editor._AddButton.PerformClick();
				editor._GrantGrid.Rows[1].Cells[0].Value = role;
				Assert.That(editor.Error, Is.EqualTo("The privileges of " + role + " are listed more than once."));
				editor._GrantGrid.Rows[1].Selected = true;
				editor._RemoveButton.PerformClick();
				Assert.That(editor.Error, Is.Null);

				editor._GrantGrid.Rows[0].Selected = true;
				editor._RemoveButton.PerformClick();
				Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "REVOKE SELECT, INSERT ON " + t + " FROM " + r }));
				_Wait(editor.ApplyAsync(editor.GetStatements(), CancellationToken.None));
				editor.Applied();
				Assert.That(_Wait(MySqlBasePrivileges.LoadAsync(article))!.Grants, Is.Empty);
				Assert.That(editor.GetResult().SelectName, Is.Null);
			}

			MySqlBasePrivileges global = _Wait(MySqlBasePrivileges.LoadAsync(_Provider!.Catalog.Items[0]))!;
			using(_PrivilegesEditor editor = new(catalog, "server", global, [r]))
			{
				Assert.That(editor._PrivilegeList, Is.Not.Null);
				Assert.That(editor._GrantGrid.Columns.Count, Is.EqualTo(3));
				Assert.That(editor._PrivilegeList!.Items.Count, Is.EqualTo(global.Available.Count));

				editor._AddButton.PerformClick();
				DataGridViewRow row = editor._GrantGrid.Rows.Cast<DataGridViewRow>().Single(m => m.Cells[0].Value as string == role);
				Assert.That(row.Selected, Is.True);
				Assert.That(editor._PrivilegeList.CheckedItems.Cast<string>(), Is.EqualTo(new[] { global.Available[0] }));
				editor._PrivilegeList.SetItemChecked(global.Available.ToList().IndexOf("PROCESS"), true);
				Assert.That(row.Cells[1].Value, Is.EqualTo(global.Available[0] + ", PROCESS"));
				Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT " + global.Available[0] + ", PROCESS ON *.* TO " + r }));
			}
		}
		finally { _Execute("DROP ROLE IF EXISTS " + role); }
	}


	/// <summary>Tests the grant wizard: the objects of the folder are selected, the privileges of their object types are enabled,
	///          GRANT and REVOKE of a privilege for a role.</summary>
	[Test]
	public void GrantWizard_Editor()
	{
		MySqlBaseDatabaseItem database = _Open();
		MySqlBaseCatalog catalog = database.Catalog;
		_Execute(_OBJECTS);
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);
		string role = ("r_" + _Database[^6..]);
		string r = (maria ? ("`" + role + "`") : ("`" + role + "`@`%`"));
		string v = ("`" + _Database + "`.`article_names`");

		try
		{
			_Execute("CREATE ROLE " + role);
			MySqlBaseGrantWizard wizard = _Wait(MySqlBaseGrantWizard.LoadAsync(catalog, _Database));

			using _GrantWizardEditor editor = new(catalog, wizard, CatalogKind.View);
			Assert.That(editor.Title, Is.EqualTo("Grant Wizard: " + _Database));
			Assert.That(editor._Objects.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[0].Value is true).Select(m => ((MySqlBaseGrantObject) m.Tag!).Name), Is.EqualTo(new[] { "article_names" }));
			Assert.That(editor._IsEnabled(MySqlBasePrivileges.TABLE), Is.True);
			Assert.That(editor._IsEnabled(MySqlBasePrivileges.FUNCTION), Is.False);
			Assert.That(editor.Error, Is.EqualTo("Select at least one account."));

			int n = editor._AccountList.Items.Cast<object>().ToList().FindIndex(m => m.ToString() == role);
			editor._AccountList.SetItemChecked(n, true);
			Assert.That(editor.Error, Is.EqualTo("Select at least one privilege for the selected objects."));
			editor._GetPrivilegeBox(MySqlBasePrivileges.TABLE, "SELECT").Checked = true;
			Assert.That(editor.Error, Is.Null);
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT SELECT ON " + v + " TO " + r }));
			_Wait(editor.ApplyAsync(editor.GetStatements(), CancellationToken.None));
			editor.Applied();
			Assert.That(editor._AppliedCount, Is.EqualTo(1));

			editor._Action.SelectedIndex = 1;
			Assert.That(editor._GrantOption.Text, Is.EqualTo("Only the &grant option"));
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "REVOKE SELECT ON " + v + " FROM " + r }));
			editor._GrantOption.Checked = true;
			Assert.That(editor.Error, Is.EqualTo("None of the selected accounts has the grant option on the selected objects."));
			editor._GrantOption.Checked = false;
			_Wait(editor.ApplyAsync(editor.GetStatements(), CancellationToken.None));
			editor.Applied();
			Assert.That(editor.Error, Is.EqualTo("None of the selected accounts has these privileges on the selected objects."));
			Assert.That(editor.GetResult(), Is.SameAs(CatalogCommandResult.None));
		}
		finally { _Execute("DROP ROLE IF EXISTS " + role); }
	}


	/// <summary>Tests the statistics window: the tables and indexes of the database, "Only problems", the DROP statement of an
	///          index and ANALYZE TABLE, which keeps the selection.</summary>
	[Test]
	public void StatisticsWindow()
	{
		MySqlBaseDatabaseItem database = _Open();
		_Execute("CREATE INDEX article_created ON article (created)");

		using Form owner = new() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false };
		owner.Show();
		List<string> copied = [];
		CatalogCommandContext context = new(database, owner) { CopyToEditor = copied.Add };

		_StatisticsWindow w = _StatisticsWindow._Show(database, context);
		try
		{
			w._ShowMessages = false;
			w._Problems.Checked = false;
			Assert.That(_Wait(w._RefreshAsync()), Is.True);
			Assert.That(w.Text, Is.EqualTo("Statistics: " + _Database));
			Assert.That(w._Snapshot!.Database, Is.EqualTo(_Database));
			Assert.That(w._Tables.Rows.Cast<DataGridViewRow>().Select(m => ((MySqlBaseTableStatistics) m.Tag!).Name), Is.EqualTo(new[] { "article" }));
			Assert.That(w._Indexes.Rows.Cast<DataGridViewRow>().Select(m => ((MySqlBaseIndexStatistics) m.Tag!).Name), Is.EquivalentTo(new[] { "PRIMARY", "article_created" }));
			Assert.That(w._Status, Does.StartWith("Size "));
			Assert.That(w._Status, (database.Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) ? Does.Contain("no usage counters") : Does.Contain("used since"));

			w._Indexes.CurrentCell = w._Indexes.Rows.Cast<DataGridViewRow>().Single(m => ((MySqlBaseIndexStatistics) m.Tag!).Name == "article_created").Cells[0];
			Assert.That(w._GetDropStatement(), Is.EqualTo("ALTER TABLE `" + _Database + "`.`article` DROP INDEX `article_created`;\n"));
			w._Indexes.CurrentCell = w._Indexes.Rows.Cast<DataGridViewRow>().Single(m => ((MySqlBaseIndexStatistics) m.Tag!).Name == "PRIMARY").Cells[0];
			Assert.That(w._GetDropStatement(), Is.Null, "The primary key is not dropped.");

			w._Problems.Checked = true;
			Assert.That(w._Tables.Rows.Count, Is.EqualTo(0), "The small table is not worth optimizing.");
			w._Problems.Checked = false;

			w._Tables.CurrentCell = w._Tables.Rows[0].Cells[0];
			Assert.That(_Wait(w._MaintainAsync(false)), Is.True);
			Assert.That(((MySqlBaseTableStatistics) w._Tables.CurrentRow!.Tag!).Name, Is.EqualTo("article"), "The selection is kept.");
			Assert.That(((MySqlBaseTableStatistics) w._Tables.CurrentRow!.Tag!).LastAnalyze, Is.Not.Null);
			Assert.That(_Wait(w._MaintainAsync(true)), Is.True);
		}
		finally
		{
			w.Close();
			w.Dispose();
		}
	}
}
