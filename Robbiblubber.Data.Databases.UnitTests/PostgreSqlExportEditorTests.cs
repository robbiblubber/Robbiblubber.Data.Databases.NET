namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL commands Export… and Import… and their editors. The tests need a
///          PostgreSQL server; its connection string is read from the environment variable <c>RQOON_TEST_POSTGRESQL</c>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlExportEditorTests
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

	/// <summary>Tests which items have the commands Export… and Import….</summary>
	[Test]
	public void ExportImport_Commands()
	{
		PostgreSqlSchemaItem schema = _Open();
		ICatalogItem database = _Provider!.Catalog.Items[0];
		PostgreSqlTableItem article = _Table(schema, "Tables", "article");
		ICatalogItem system = _Child(_Child(database, "Schemas"), "pg_catalog");

		Assert.That(_Keys(database, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(schema, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(article, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Wait(_Child(schema, "Trigger Functions").GetChildrenAsync().AsTask()).Single(), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(_Child(article, "Indexes"), "article_price"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(_Child(_Child(article, "Columns"), "name"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(system, CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(_Table(system, "Tables", "pg_class"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));

		Assert.That(_Keys(database, CatalogCommandKind.IMPORT), Does.Contain("import"));
		Assert.That(_Keys(schema, CatalogCommandKind.IMPORT), Does.Contain("import"));
		Assert.That(_Keys(system, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
		Assert.That(_Keys(article, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
	}


	/// <summary>Tests the selection and the options of the export editor.</summary>
	[Test]
	public void ExportEditor_Options()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlDatabaseItem database = (PostgreSqlDatabaseItem) _Provider!.Catalog.Items[0];
		PostgreSqlTableItem article = _Table(schema, "Tables", "article");
		List<ICatalogItem> objects = _Wait(_ExportCommand._GetObjectsAsync(schema, CancellationToken.None));
		Assert.That(objects.Take(3).Select(m => m.Name), Is.EquivalentTo(new[] { "article", "measure", "Order Item" }), "Tables come first.");
		Assert.That(objects.Select(m => m.Name), Does.Contain("article_names").And.Contain("Order Item_id_seq").And.Contain("article_count").And.Not.Contain("article_price"));
		Assert.That(objects.Where(m => m is CatalogFolder), Is.Empty);

		using(_ExportEditor editor = new(database, [(schema, objects)], article, new CatalogCommandContext(article, null)))
		{
			Assert.That(editor.Title, Is.EqualTo("Export: " + database.DisplayName));
			Assert.That(editor._FileBox.Text, Is.EqualTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), database.Name + ".sql")));
			Assert.That(editor.Error, Is.Null);

			PostgreSqlExportOptions options = editor._GetOptions();
			Assert.That(options.Items, Is.EqualTo(new ICatalogItem[] { article }));
			Assert.That(options.Structure && options.Data && options.Indexes && options.Triggers && options.Privileges && options.Transaction && (!options.Drop), Is.True);
			Assert.That((options.DataFormat, options.RowsPerInsert), Is.EqualTo((PostgreSqlDataFormat.COPY, 100)));
			Assert.That(editor._RowsBox.Enabled, Is.False);

			editor._FormatBox.SelectedIndex = 1;
			editor._RowsBox.Value = 7;
			editor._DropBox.Checked = true;
			Assert.That(editor._RowsBox.Enabled, Is.True);
			Assert.That((editor._GetOptions().DataFormat, editor._GetOptions().RowsPerInsert, editor._GetOptions().Drop), Is.EqualTo((PostgreSqlDataFormat.INSERT, 7, true)));

			editor._PrivilegesBox.Checked = false;
			Assert.That(editor._GetOptions().Privileges, Is.False);

			editor._StructureBox.Checked = false;
			Assert.That(editor._DropBox.Enabled, Is.False);
			Assert.That(editor._PrivilegesBox.Enabled, Is.False);
			editor._DataBox.Checked = false;
			Assert.That(editor.Error, Is.EqualTo("Export the structure, the data or both."));

			editor._ObjectSelector.CheckAll(false);
			Assert.That(editor.Error, Is.EqualTo("Select at least one object."));
			editor._ObjectSelector.CheckAll(true);
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new ICatalogItem[] { schema }), "A schema with all its objects is exported as schema.");
		}

		CatalogFolder views = _Folder(schema, "Views");
		using(_ExportEditor editor = new(database, [(schema, objects)], views, new CatalogCommandContext(views, null)))
		{
			Assert.That(editor._GetOptions().Items.Select(m => m.Name), Is.EqualTo(new[] { "article_names" }));
		}
	}


	/// <summary>Tests exporting with the editor to a file and to a new tab.</summary>
	[Test]
	public void ExportEditor_Run()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlDatabaseItem database = (PostgreSqlDatabaseItem) _Provider!.Catalog.Items[0];
		List<string> opened = [];
		CatalogCommandContext context = new(schema, null) { OpenScript = opened.Add };
		string file = Path.Combine(Path.GetTempPath(), "rqoon_export_" + Guid.NewGuid().ToString("N") + ".sql");

		try
		{
			using _ExportEditor editor = new(database, [(schema, _Wait(_ExportCommand._GetObjectsAsync(schema, CancellationToken.None)))], schema, context);
			using CatalogTaskDialog dialog = new(editor, context);
			editor._FileBox.Text = file;
			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(dialog._StatusText, Is.EqualTo("The script has been written to " + file + "."));

			byte[] bytes = File.ReadAllBytes(file);
			Assert.That(bytes[0], Is.Not.EqualTo(0xEF), "Scripts are written without BOM.");
			string text = System.Text.Encoding.UTF8.GetString(bytes);
			Assert.That(text, Does.Contain("\r\nCREATE SCHEMA IF NOT EXISTS " + _Schema + ";\r\n").And.Contain("COPY " + _Schema + ".article (id, name, price) FROM stdin;\r\n"));
			Assert.That(text.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
			Assert.That(File.Exists(file + ".tmp"), Is.False);

			editor.ToTab = true;
			Assert.That(_Wait(dialog._RunForTest()), Is.True);
			Assert.That(opened.Single(), Does.Contain("CREATE TABLE " + _Schema + ".article"));
		}
		finally { File.Delete(file); }
	}


	/// <summary>Tests running a script with the import editor.</summary>
	[Test]
	public void ImportEditor_Script()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlDatabaseItem database = (PostgreSqlDatabaseItem) _Provider!.Catalog.Items[0];
		CatalogCommandContext context = new(schema, null);
		string file = Path.Combine(Path.GetTempPath(), "rqoon_import_" + Guid.NewGuid().ToString("N") + ".sql");
		File.WriteAllText(file, "CREATE TABLE imported (x int);\r\nCOPY imported FROM stdin;\r\n1\r\n\\.\r\nINSERT INTO missing VALUES (1);\r\n", new System.Text.UTF8Encoding(true));

		try
		{
			using _ImportEditor editor = new(database);
			using CatalogTaskDialog dialog = new(editor, context);
			Assert.That(editor.Title, Is.EqualTo("Import: " + database.DisplayName));
			editor._FileBox.Text = Path.Combine(Path.GetTempPath(), "missing.sql");
			Assert.That(editor.Error, Does.StartWith("The file "));
			editor._FileBox.Text = file;
			Assert.That(editor.Error, Is.Null);

			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(dialog._StatusText, Is.EqualTo("2 of 3 statements executed, 1 errors, 0 skipped. The changes have been rolled back. See the Result tab."));
			Assert.That(editor._ResultText, Does.Contain("Statement 3 (line 5): relation \"missing\" does not exist"));

			editor._StopBox.Checked = false;
			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(dialog._StatusText, Does.StartWith("2 of 3 statements executed, 1 errors, 0 skipped. See"));
			Assert.That(editor.GetResult().Changed, Is.True);
			_Execute("SELECT 1 FROM " + _Schema + ".imported WHERE x = 1");
		}
		finally { File.Delete(file); }
	}
}
