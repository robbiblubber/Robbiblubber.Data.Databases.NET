namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL editors of indexes, views, sequences and triggers and their commands. The tests need a
///          PostgreSQL server; its connection string is read from the environment variable <c>RQOON_TEST_POSTGRESQL</c>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlObjectEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Script that creates the test objects.</summary>
	private const string _SCRIPT = """
		CREATE FUNCTION touch() RETURNS trigger LANGUAGE plpgsql AS $$BEGIN RETURN NEW; END$$;
		CREATE TABLE article (id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name text NOT NULL UNIQUE, price numeric(10, 2) DEFAULT 0);
		CREATE TABLE "Order Item" (id serial PRIMARY KEY, article_id int REFERENCES article (id), note text);
		CREATE TABLE measure (id int, day date) PARTITION BY RANGE (day);
		CREATE VIEW article_names AS SELECT name FROM article;
		CREATE MATERIALIZED VIEW article_count AS SELECT count(*) AS n FROM article;
		CREATE INDEX article_price ON article (price DESC);
		CREATE TRIGGER article_touch BEFORE INSERT ON article FOR EACH ROW EXECUTE FUNCTION touch();
		INSERT INTO article (name, price) VALUES ('a', 1), ('b', 2);
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		CatalogCommands.Discover(typeof(PostgreSqlVisuals).Assembly);
	}


	/// <summary>Drops the schema of the test and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			_Execute("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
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


	/// <summary>Gets a folder by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the folder.</returns>
	private static CatalogFolder _Folder(ICatalogItem item, string name)
	{
		return (CatalogFolder) _Child(item, name);
	}


	/// <summary>Gets the keys of the commands of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Command kind.</param>
	/// <returns>Returns the keys, without the commands for rules and policies, which the security tests check.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => (m.Kind == kind) && m.Key is not ("new.rule" or "new.policy")).Select(m => m.Key).ToArray();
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


	/// <summary>Opens a provider for the test server with the test objects in a new schema, or ignores the test if no server is
	///          configured.</summary>
	/// <returns>Returns the schema item.</returns>
	private PostgreSqlSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_Schema = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		_Wait(_Provider.OpenAsync());
		_Execute("CREATE SCHEMA " + _Schema);
		_Execute(_SCRIPT);

		return (PostgreSqlSchemaItem) _Child(_Child(_Provider.Catalog.Items[0], "Schemas"), _Schema);
	}


	/// <summary>Gets a table, view or materialized view of the test schema.</summary>
	/// <param name="schema">Schema item.</param>
	/// <param name="folder">Name of the folder.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the item.</returns>
	private static PostgreSqlTableItem _Table(ICatalogItem schema, string folder, string name)
	{
		return (PostgreSqlTableItem) _Child(_Child(schema, folder), name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the commands of the editors.</summary>
	[Test]
	public void ObjectEditors_Commands()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem article = _Table(schema, "Tables", "article");
		PostgreSqlTableItem names = _Table(schema, "Views", "article_names");
		PostgreSqlTableItem count = _Table(schema, "Materialized Views", "article_count");

		Assert.That(_Keys(schema, CatalogCommandKind.NEW).Take(3), Is.EqualTo(new[] { "new.table", "new.view", "new.mview" }));
		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Does.Contain("new.sequence"));
		Assert.That(_Keys(_Child(schema, "Views"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.view" }));
		Assert.That(_Keys(_Child(schema, "Materialized Views"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.mview" }));
		Assert.That(_Keys(_Child(schema, "Sequences"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.sequence" }));

		Assert.That(_Keys(article, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column", "new.foreignkey", "new.unique", "new.check", "new.index", "new.trigger" }));
		Assert.That(_Keys(_Child(article, "Indexes"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.index" }));
		Assert.That(_Keys(_Child(article, "Triggers"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.trigger" }));
		Assert.That(_Keys(_Child(_Child(article, "Indexes"), "article_price"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.index" }));
		Assert.That(_Keys(_Child(_Child(article, "Indexes"), "article_pkey"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.index" }));
		Assert.That(_Keys(_Child(_Child(article, "Triggers"), "article_touch"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.trigger" }));
		Assert.That(_Keys(_Child(_Child(schema, "Sequences"), "Order Item_id_seq"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.sequence" }));

		Assert.That(_Keys(names, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.trigger" }));
		Assert.That(_Keys(names, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.view" }));
		Assert.That(_Keys(count, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.index" }));
		Assert.That(_Keys(count, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.view" }));
		Assert.That(_Keys(_Table(schema, "Tables", "measure"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.partition", "new.attachpartition", "new.column", "new.foreignkey", "new.unique", "new.check", "new.index", "new.trigger" }));

		ICatalogItem system = _Child(_Child(_Provider!.Catalog.Items[0], "Schemas"), "pg_catalog");
		PostgreSqlTableItem pgClass = _Table(system, "Tables", "pg_class");
		Assert.That(_Keys(_Child(system, "Views"), CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(_Child(system, "Sequences"), CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(pgClass, CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(_Child(_Child(pgClass, "Indexes"), "pg_class_oid_index"), CatalogCommandKind.PROPERTIES), Is.Empty);
		Assert.That(_Keys(_Table(system, "Views", "pg_tables"), CatalogCommandKind.PROPERTIES), Is.Empty);
	}


	/// <summary>Tests creating and changing an index with the editor.</summary>
	[Test]
	public void IndexEditor_NewAndChange()
	{
		PostgreSqlSchemaItem schema = _Open();
		string s = _Schema;
		PostgreSqlTableItem article = _Table(schema, "Tables", "article");
		CatalogFolder indexes = _Folder(article, "Indexes");

		using _IndexEditor editor = new(schema.Catalog, s, "article", ["id", "name", "price"], indexes, ["article_pkey", "article_idx"], null, null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(indexes, null));

		Assert.That(editor.Title, Is.EqualTo("New Index on article"));
		Assert.That(editor.IsReadOnly, Is.False);
		Assert.That(editor._NameBox.Text, Is.EqualTo("article_idx_2"));
		Assert.That(editor._MethodBox.Text, Is.EqualTo("btree"));
		Assert.That(editor.Error, Is.EqualTo("The index needs at least one column or expression."));
		Assert.That(dialog._CanAccept, Is.False);

		editor._NameBox.Text = "article_idx";
		editor._AddColumnForTest("name");
		editor._ColumnsGrid.Rows[0].Cells[1].Value = "DESC";
		editor._UniqueBox.Checked = true;
		editor._IncludeBox.Text = "price";
		editor._WhereBox.Text = "price > 0";
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE UNIQUE INDEX article_idx ON " + s + ".article (name DESC) INCLUDE (price) WHERE price > 0" }));

		editor._MethodBox.Text = "hash";
		Assert.That(editor.Error, Is.EqualTo("Only B-tree indexes can be unique."));
		editor._MethodBox.Text = "btree";

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._WhereBox.Text, Is.EqualTo("price > 0::numeric"));
		Assert.That(editor._ColumnsGrid.Rows[0].Cells[1].Value, Is.EqualTo("DESC"));

		CatalogCommandResult result = editor.GetResult();
		Assert.That(result.SelectParent, Is.SameAs(indexes));
		Assert.That(result.SelectKind, Is.EqualTo(CatalogKind.Index));
		Assert.That(result.SelectName, Is.EqualTo("article_idx"));

		editor._NameBox.Text = "Article Index";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER INDEX " + s + ".article_idx RENAME TO \"Article Index\"" }));
		editor._NameBox.Text = "article_idx";
		editor._UniqueBox.Checked = false;
		editor._WhereBox.Text = string.Empty;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "DROP INDEX " + s + ".article_idx", "CREATE INDEX article_idx ON " + s + ".article (name DESC) INCLUDE (price)" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Wait(PostgreSqlIndexDefinition.LoadAsync(schema.Catalog, s, "article_idx"))!.IsUnique, Is.False);

		PostgreSqlIndexDefinition key = _Wait(PostgreSqlIndexDefinition.LoadAsync(schema.Catalog, s, "article_pkey"))!;
		using _IndexEditor readOnly = new(schema.Catalog, s, "article", ["id", "name", "price"], indexes, [], key, null);
		Assert.That(readOnly.IsReadOnly, Is.True);
		Assert.That(readOnly.Error, Does.Contain("article_pkey"));
		Assert.That(readOnly.GetStatements(), Is.Empty);
		Assert.That(readOnly._NameBox.ReadOnly, Is.True);
		Assert.That(readOnly._ColumnsGrid.ReadOnly, Is.True);
	}


	/// <summary>Tests creating and changing views and materialized views with the editor.</summary>
	[Test]
	public void ViewEditor_NewAndChange()
	{
		PostgreSqlSchemaItem schema = _Open();
		string s = _Schema;
		CatalogFolder views = _Folder(schema, "Views");

		using _ViewEditor editor = new(schema.Catalog, s, false, views, ["article_names"], null, null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(views, null));

		Assert.That(editor.Title, Is.EqualTo("New View"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_view"));
		Assert.That(editor.Error, Is.EqualTo("Enter the query of the view."));

		editor._QueryBox.Text = "SELECT name, price FROM article ORDER BY name";
		editor._ColumnsBox.Text = "title, cost";
		editor._CheckOptionBox.SelectedItem = "LOCAL";
		editor._CommentBox.Text = "Prices";
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"CREATE VIEW " + s + ".new_view (title, cost) AS\nSELECT name, price FROM article ORDER BY name\nWITH LOCAL CHECK OPTION",
			"COMMENT ON VIEW " + s + ".new_view IS 'Prices'"
		}));

		_Wait(editor._PreviewForTest());
		Assert.That(editor._PreviewText, Is.EqualTo("2 columns, 2 rows"));
		Assert.That(editor._PreviewGrid.Columns[0].HeaderText, Is.EqualTo("title"));
		Assert.That(editor._PreviewGrid.Rows[0].Cells[0].Value, Is.EqualTo("a"));

		editor._ColumnsBox.Text = "title";
		_Wait(editor._PreviewForTest());
		Assert.That(editor._PreviewText, Is.EqualTo("The view has 1 column names, but the query returns 2 columns."));
		editor._ColumnsBox.Text = "title, cost";

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._ColumnsBox.Text, Is.Empty);
		Assert.That(editor._QueryBox.Text, Does.Contain("AS title"));
		Assert.That(editor._CheckOptionBox.SelectedItem, Is.EqualTo("LOCAL"));
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("new_view"));
		Assert.That(editor.GetResult().SelectKind, Is.EqualTo(CatalogKind.View));

		PostgreSqlViewDefinition names = _Wait(PostgreSqlViewDefinition.LoadAsync(schema.Catalog, s, "article_names"))!;
		using(_ViewEditor existing = new(schema.Catalog, s, false, views, [], names, null))
		{
			Assert.That(existing.Title, Is.EqualTo("View Properties: article_names"));
			Assert.That(existing.GetStatements(), Is.Empty);
			existing._CommentBox.Text = "Names";
			Assert.That(existing.GetStatements(), Is.EqualTo(new[] { "COMMENT ON VIEW " + s + ".article_names IS 'Names'" }));
		}

		CatalogFolder mviews = _Folder(schema, "Materialized Views");
		using(_ViewEditor created = new(schema.Catalog, s, true, mviews, ["article_count"], null, null))
		{
			Assert.That(created.Title, Is.EqualTo("New Materialized View"));
			Assert.That(created._NameBox.Text, Is.EqualTo("new_mview"));
			Assert.That(created._WithDataBox.Checked, Is.True);
			created._QueryBox.Text = "SELECT max(price) AS top FROM article";
			created._WithDataBox.Checked = false;
			Assert.That(created.GetStatements(), Is.EqualTo(new[] { "CREATE MATERIALIZED VIEW " + s + ".new_mview AS\nSELECT max(price) AS top FROM article\nWITH NO DATA" }));
		}

		PostgreSqlViewDefinition count = _Wait(PostgreSqlViewDefinition.LoadAsync(schema.Catalog, s, "article_count"))!;
		using(_ViewEditor existing = new(schema.Catalog, s, true, mviews, [], count, null))
		{
			Assert.That(existing.Title, Is.EqualTo("Materialized View Properties: article_count"));
			Assert.That(existing._WithDataBox.Checked, Is.True);
			existing._WithDataBox.Checked = false;
			Assert.That(existing.GetStatements(), Is.EqualTo(new[] { "REFRESH MATERIALIZED VIEW " + s + ".article_count WITH NO DATA" }));
			Assert.That(existing.GetResult().SelectKind, Is.EqualTo(CatalogKind.MaterializedView));
		}
	}


	/// <summary>Tests creating and changing a sequence with the editor.</summary>
	[Test]
	public void SequenceEditor_NewAndChange()
	{
		PostgreSqlSchemaItem schema = _Open();
		string s = _Schema;
		CatalogFolder sequences = _Folder(schema, "Sequences");

		using _SequenceEditor editor = new(schema.Catalog, s, sequences, ["Order Item_id_seq", "article_id_seq"], null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(sequences, null));

		Assert.That(editor.Title, Is.EqualTo("New Sequence"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_sequence"));
		Assert.That(editor._TypeBox.SelectedItem, Is.EqualTo("bigint"));
		Assert.That(editor._IncrementBox.Text + " " + editor._CacheBox.Text + " [" + editor._MinBox.Text + editor._MaxBox.Text + editor._StartBox.Text + "]", Is.EqualTo("1 1 []"));
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE SEQUENCE " + s + ".new_sequence" }));

		editor._StartBox.Text = "x";
		Assert.That(editor.Error, Is.EqualTo("Start is no whole number."));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(dialog._CanAccept, Is.False);
		editor._StartBox.Text = string.Empty;

		editor._TypeBox.SelectedItem = "integer";
		editor._MaxBox.Text = "2147483647";
		editor._TypeBox.SelectedItem = "smallint";
		Assert.That(editor._MaxBox.Text, Is.EqualTo("32767"));
		editor._TypeBox.SelectedItem = "integer";
		Assert.That(editor._MaxBox.Text, Is.EqualTo("2147483647"));

		editor._MaxBox.Text = "1000";
		editor._StartBox.Text = "10";
		editor._CycleBox.Checked = true;
		editor._OwnedByBox.Text = s + ".\"Order Item\".note";
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"CREATE SEQUENCE " + s + ".new_sequence\n    AS integer\n    MAXVALUE 1000\n    START WITH 10\n    CYCLE\n    OWNED BY " + s + ".\"Order Item\".note"
		}));
		editor._MinBox.Text = "1000";
		Assert.That(editor.Error, Is.EqualTo("The minimum must be less than the maximum."));
		editor._MinBox.Text = string.Empty;

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._MinBox.Text + " " + editor._MaxBox.Text + " " + editor._StartBox.Text, Is.EqualTo("1 1000 10"));
		Assert.That(editor._LastValueBox.Text, Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("new_sequence"));

		editor._RestartBox.Text = "20";
		editor._IncrementBox.Text = "5";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER SEQUENCE " + s + ".new_sequence\n    INCREMENT BY 5\n    RESTART WITH 20" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor._RestartBox.Text, Is.Empty);
		_Execute("SELECT nextval('new_sequence')");
		PostgreSqlSequenceDefinition loaded = _Wait(PostgreSqlSequenceDefinition.LoadAsync(schema.Catalog, s, "new_sequence"))!;
		Assert.That(loaded.LastValue, Is.EqualTo(20));

		PostgreSqlSequenceDefinition serial = _Wait(PostgreSqlSequenceDefinition.LoadAsync(schema.Catalog, s, "Order Item_id_seq"))!;
		using(_SequenceEditor existing = new(schema.Catalog, s, sequences, [], serial))
		{
			Assert.That(existing.Title, Is.EqualTo("Sequence Properties: Order Item_id_seq"));
			Assert.That(existing.IsReadOnly, Is.False);
			Assert.That(existing._TypeBox.SelectedItem, Is.EqualTo("integer"));
			Assert.That(existing._OwnedByBox.Text, Is.EqualTo(s + ".\"Order Item\".id"));
			Assert.That(existing.GetStatements(), Is.Empty);
		}

		PostgreSqlSequenceDefinition identity = _Wait(PostgreSqlSequenceDefinition.LoadAsync(schema.Catalog, s, "article_id_seq"))!;
		using(_SequenceEditor existing = new(schema.Catalog, s, sequences, [], identity))
		{
			Assert.That(existing.IsReadOnly, Is.True);
			Assert.That(existing.Error, Does.Contain("identity column"));
			Assert.That(existing._NameBox.ReadOnly, Is.True);
			Assert.That(existing.GetStatements(), Is.Empty);
		}
	}


	/// <summary>Tests creating and changing triggers with the editor.</summary>
	[Test]
	public void TriggerEditor_NewAndChange()
	{
		PostgreSqlSchemaItem schema = _Open();
		string s = _Schema;
		PostgreSqlTableItem article = _Table(schema, "Tables", "article");
		CatalogFolder triggers = _Folder(article, "Triggers");
		string[] functions = [s + ".touch"];

		using _TriggerEditor editor = new(schema.Catalog, s, "article", false, ["id", "name", "price"], functions, triggers, ["article_touch"], null, null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(triggers, null));

		Assert.That(editor.Title, Is.EqualTo("New Trigger on article"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("tr_article"));
		Assert.That(editor._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "BEFORE", "AFTER" }));
		Assert.That(editor._LevelBox.SelectedIndex, Is.EqualTo(0));
		Assert.That(editor._InsertBox.Checked, Is.True);
		Assert.That(editor._ColumnsBox.Enabled, Is.False);
		Assert.That(editor._FunctionBox.Text, Is.EqualTo(s + ".touch"));
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE TRIGGER tr_article BEFORE INSERT ON " + s + ".article\nFOR EACH ROW\nEXECUTE FUNCTION " + s + ".touch()" }));

		editor._UpdateBox.Checked = true;
		Assert.That(editor._ColumnsBox.Enabled, Is.True);
		editor._ColumnsBox.SetItemChecked(2, true);
		editor._WhenBox.Text = "new.price > 100";
		editor._ArgumentsBox.Text = "'x'";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"CREATE TRIGGER tr_article BEFORE INSERT OR UPDATE OF price ON " + s + ".article\nFOR EACH ROW WHEN (new.price > 100)\nEXECUTE FUNCTION " + s + ".touch('x')"
		}));

		editor._TruncateBox.Checked = true;
		Assert.That(editor.Error, Is.EqualTo("TRUNCATE triggers fire for each statement."));
		editor._TruncateBox.Checked = false;

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._WhenBox.Text, Is.EqualTo("new.price > 100::numeric"));
		Assert.That(editor._ColumnsBox.CheckedItems.Cast<string>(), Is.EqualTo(new[] { "price" }));
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("tr_article"));
		Assert.That(editor.GetResult().SelectKind, Is.EqualTo(CatalogKind.Trigger));

		editor._NameBox.Text = "tr_price";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TRIGGER tr_article ON " + s + ".article RENAME TO tr_price" }));
		editor._TimingBox.SelectedIndex = 1;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"DROP TRIGGER tr_article ON " + s + ".article",
			"CREATE TRIGGER tr_price AFTER INSERT OR UPDATE OF price ON " + s + ".article\nFOR EACH ROW WHEN (new.price > 100::numeric)\nEXECUTE FUNCTION " + s + ".touch('x')"
		}));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Wait(PostgreSqlTriggerDefinition.LoadAsync(schema.Catalog, s, "article", "tr_price"))!.Timing, Is.EqualTo(PostgreSqlTriggerTiming.AFTER));

		using(_TriggerEditor view = new(schema.Catalog, s, "article_names", true, ["name"], functions, null, [], null, null))
		{
			Assert.That(view._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "INSTEAD OF", "BEFORE", "AFTER" }));
			Assert.That(view.Error, Is.Null);
			view._TimingBox.SelectedIndex = 2;
			Assert.That(view._LevelBox.SelectedIndex, Is.EqualTo(1));
			Assert.That(view.GetStatements(), Is.EqualTo(new[] { "CREATE TRIGGER tr_article_names AFTER INSERT ON " + s + ".article_names\nFOR EACH STATEMENT\nEXECUTE FUNCTION " + s + ".touch()" }));
			view._LevelBox.SelectedIndex = 0;
			Assert.That(view.Error, Is.EqualTo("Row triggers of views are INSTEAD OF triggers."));
		}

		PostgreSqlTriggerDefinition touch = _Wait(PostgreSqlTriggerDefinition.LoadAsync(schema.Catalog, s, "article", "article_touch"))!;
		using(_TriggerEditor existing = new(schema.Catalog, s, "article", false, ["id", "name", "price"], functions, triggers, [], touch, null))
		{
			Assert.That(existing.Title, Is.EqualTo("Trigger Properties: article_touch"));
			Assert.That(existing._InsertBox.Checked && (!existing._UpdateBox.Checked), Is.True);
			Assert.That(existing._FunctionBox.Text, Is.EqualTo(s + ".touch"));
			Assert.That(existing.GetStatements(), Is.Empty);
		}
	}
}
