namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class tests the commands Export… and Import… of the MySQL family, their editors and the visuals;
///          <see cref="MySqlExportEditorTests"/> and <see cref="MariaDbExportEditorTests"/> run the tests for MySQL and MariaDB.</summary>
/// <remarks>The tests need a server; its connection string is read from the environment variable of the provider. Each test works
///          in a database of its own, which is dropped afterwards.</remarks>
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public abstract class MySqlBaseExportEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test objects.</summary>
	private const string _SCRIPT = "CREATE TABLE article (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(20) NOT NULL UNIQUE, price DECIMAL(10,2) DEFAULT 0);\n" +
								   "CREATE TABLE `order item` (id INT PRIMARY KEY, article_id INT, CONSTRAINT fk_article FOREIGN KEY (article_id) REFERENCES article (id));\n" +
								   "CREATE VIEW article_names AS SELECT name FROM article;\n" +
								   "CREATE TRIGGER article_touch BEFORE INSERT ON article FOR EACH ROW SET NEW.name = TRIM(NEW.name);\n" +
								   "CREATE EVENT cleanup ON SCHEDULE EVERY 1 DAY DISABLE DO DELETE FROM `order item`;\n" +
								   "INSERT INTO article (name, price) VALUES ('a', 1), ('b', 2)";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private MySqlBaseProvider? _Provider = null;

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


	/// <summary>Creates the visuals of the provider.</summary>
	/// <returns>Returns the visuals.</returns>
	protected abstract MySqlBaseVisuals _CreateVisuals();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Drops the database of the test and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the commands Export… and Import….</summary>
	[Test]
	public void ExportImport_Commands()
	{
		MySqlBaseDatabaseItem database = _Open();
		ICatalogItem server = _Provider!.Catalog.Items[0];
		ICatalogItem tables = _Child(database, "Tables");
		ICatalogItem article = _Child(tables, "article");
		ICatalogItem system = _Child(server, "information_schema");

		Assert.That(_Keys(server, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(database, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(tables, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(article, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(_Child(database, "Events"), "cleanup"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(_Child(article, "Triggers"), "article_touch"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(_Child(_Child(article, "Columns"), "name"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(system, CatalogCommandKind.EXPORT), Does.Not.Contain("export"));

		Assert.That(_Keys(database, CatalogCommandKind.IMPORT), Does.Contain("import"));
		Assert.That(_Keys(server, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
		Assert.That(_Keys(system, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
		Assert.That(_Keys(article, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
	}


	/// <summary>Tests the selection and the options of the export editor.</summary>
	[Test]
	public void ExportEditor_Options()
	{
		MySqlBaseDatabaseItem database = _Open();
		MySqlBaseCatalog catalog = database.Catalog;
		ICatalogItem article = _Child(_Child(database, "Tables"), "article");
		List<ICatalogItem> objects = _Wait(MySqlBaseExportCommand._GetObjectsAsync(database, CancellationToken.None));
		Assert.That(objects.Select(m => m.Name), Is.EqualTo(new[] { "article", "order item", "article_names", "cleanup" }));

		using(_ExportEditor editor = new(catalog, database.DisplayName, [(database, objects)], article, new CatalogCommandContext(article, null)))
		{
			Assert.That(editor.Title, Is.EqualTo("Export: " + database.DisplayName));
			Assert.That(editor._FileBox.Text, Is.EqualTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), _Database + ".sql")));
			Assert.That(editor.Error, Is.Null);

			MySqlBaseExportOptions options = editor._GetOptions();
			Assert.That(options.Items, Is.EqualTo(new[] { article }));
			Assert.That(options.Structure && options.Data && options.Triggers && (!options.Drop) && (!options.CreateDatabase) && (!options.Definers), Is.True);
			Assert.That(options.RowsPerInsert, Is.EqualTo(100));

			editor._RowsBox.Value = 7;
			editor._DropBox.Checked = editor._CreateDatabaseBox.Checked = editor._DefinersBox.Checked = true;
			editor._TriggersBox.Checked = false;
			options = editor._GetOptions();
			Assert.That((options.RowsPerInsert, options.Drop, options.CreateDatabase, options.Definers, options.Triggers), Is.EqualTo((7, true, true, true, false)));

			editor._StructureBox.Checked = false;
			Assert.That(editor._DropBox.Enabled || editor._TriggersBox.Enabled || editor._DefinersBox.Enabled, Is.False);
			Assert.That(editor._CreateDatabaseBox.Enabled, Is.True);
			editor._DataBox.Checked = false;
			Assert.That(editor._RowsBox.Enabled, Is.False);
			Assert.That(editor.Error, Is.EqualTo("Export the structure, the data or both."));

			editor._ObjectSelector.CheckAll(false);
			Assert.That(editor.Error, Is.EqualTo("Select at least one object."));
			editor._ObjectSelector.CheckAll(true);
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new ICatalogItem[] { database }), "A database with all its objects is exported as database.");
		}

		ICatalogItem views = _Child(database, "Views");
		using(_ExportEditor editor = new(catalog, database.DisplayName, [(database, objects)], views, new CatalogCommandContext(views, null)))
		{
			Assert.That(editor._GetOptions().Items.Select(m => m.Name), Is.EqualTo(new[] { "article_names" }));
		}

		ICatalogItem server = catalog.Items[0];
		List<MySqlBaseDatabaseItem> databases = _Wait(MySqlBaseExportCommand._GetDatabasesAsync((MySqlBaseServerItem) server, CancellationToken.None));
		Assert.That(databases, Does.Contain(database));
		Assert.That(databases.Select(m => m.Name), Does.Not.Contain("mysql").And.Not.Contain("information_schema"));
		using(_ExportEditor editor = new(catalog, server.DisplayName, [(database, objects)], null, new CatalogCommandContext(server, null)))
		{
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new ICatalogItem[] { database }), "The default database is checked for the server.");
		}
	}


	/// <summary>Tests exporting with the editor to a file and to a new tab.</summary>
	[Test]
	public void ExportEditor_Run()
	{
		MySqlBaseDatabaseItem database = _Open();
		List<string> opened = [];
		CatalogCommandContext context = new(database, null) { OpenScript = opened.Add };
		string file = Path.Combine(Path.GetTempPath(), "rqoon_export_" + Guid.NewGuid().ToString("N") + ".sql");

		try
		{
			using _ExportEditor editor = new(database.Catalog, database.DisplayName, [(database, _Wait(MySqlBaseExportCommand._GetObjectsAsync(database, CancellationToken.None)))], database, context);
			using CatalogTaskDialog dialog = new(editor, context);
			editor._FileBox.Text = file;
			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(dialog._StatusText, Is.EqualTo("The script has been written to " + file + "."));

			byte[] bytes = File.ReadAllBytes(file);
			Assert.That(bytes[0], Is.Not.EqualTo(0xEF), "Scripts are written without BOM.");
			string text = System.Text.Encoding.UTF8.GetString(bytes);
			Assert.That(text, Does.Contain("\r\nCREATE TABLE `article` (\r\n").And.Contain("INSERT INTO `article` (`id`, `name`, `price`) VALUES\r\n    (1, 'a', 1.00),\r\n"));
			Assert.That(text, Does.Contain("DELIMITER ;;\r\n"));
			Assert.That(text.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
			Assert.That(File.Exists(file + ".tmp"), Is.False);

			editor.ToTab = true;
			Assert.That(_Wait(dialog._RunForTest()), Is.True);
			Assert.That(opened.Single(), Does.Contain("CREATE TABLE `order item`"));
		}
		finally { File.Delete(file); }
	}


	/// <summary>Tests running a script with the import editor.</summary>
	[Test]
	public void ImportEditor_Script()
	{
		MySqlBaseDatabaseItem database = _Open();
		CatalogCommandContext context = new(database, null);
		string file = Path.Combine(Path.GetTempPath(), "rqoon_import_" + Guid.NewGuid().ToString("N") + ".sql");
		File.WriteAllText(file, "CREATE TABLE imported (x INT);\r\nDELIMITER $$\r\nCREATE PROCEDURE fill() BEGIN INSERT INTO imported VALUES (1); END$$\r\nDELIMITER ;\r\n" +
								"CALL fill();\r\nINSERT INTO missing VALUES (1);\r\nINSERT INTO imported VALUES (2);\r\n", new System.Text.UTF8Encoding(true));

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
			Assert.That(dialog._StatusText, Is.EqualTo("3 of 7 statements executed, 1 errors, 2 skipped. The script has stopped at the error. See the Result tab."));
			Assert.That(editor._ResultText, Does.Contain("Statement 6 (line 6): ").And.Contain("missing"));

			_Execute("DROP TABLE imported; DROP PROCEDURE fill");
			editor._StopBox.Checked = false;
			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(dialog._StatusText, Does.StartWith("4 of 7 statements executed, 1 errors, 2 skipped. See"));
			Assert.That(editor.GetResult().Changed, Is.True);
			_Execute("SELECT 1 FROM imported WHERE x = 2");
		}
		finally { File.Delete(file); }
	}


	/// <summary>Tests the icons of the kinds of the MySQL family.</summary>
	[Test]
	public void Visuals_Icons()
	{
		MySqlBaseDatabaseItem database = _Open();
		MySqlBaseVisuals visuals = _CreateVisuals();

		Assert.That(visuals.ProviderKey, Is.EqualTo(_Provider!.Descriptor.Key));
		Assert.That(visuals.GetIconKey(_Child(_Child(database, "Events"), "cleanup")), Is.EqualTo(CatalogKind.Procedure.Key));
		Assert.That(visuals.GetIconKey(_Child(_Child(database, "Tables"), "article")), Is.EqualTo(CatalogKind.Table.Key));
		Assert.That(visuals.GetProviderImage(16, false), Is.Not.Null);
		Assert.That(visuals.GetImage(DefaultProviderVisuals.PROVIDER_ICON, 16, false), Is.Not.Null, "The image of the provider type is embedded.");
		Assert.That(visuals.GetImage(DefaultProviderVisuals.PROVIDER_ICON, 16, true), Is.Not.Null, "The dark image of the provider type is embedded.");
		Assert.That(DbProviderVisuals.Discover(visuals.GetType().Assembly).Select(m => m.ProviderKey), Is.EqualTo(new[] { _Provider.Descriptor.Key }));
	}
}
