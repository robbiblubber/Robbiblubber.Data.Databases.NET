namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.SqlServer;
using Robbiblubber.Data.Databases.SqlServer.Controls;



/// <summary>This class tests the SQL Server commands Export… and Import… and their editors. The tests need a SQL Server; its
///          connection string is read from the environment variable <c>RQOON_TEST_SQLSERVER</c>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SqlServerExportEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_SQLSERVER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private SqlServerProvider? _Provider = null;

	/// <summary>Prefix of the test objects; it is also the name of the test schema.</summary>
	private string _Prefix = string.Empty;

	/// <summary>Statements that drop the test objects.</summary>
	private readonly List<string> _Drops = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqlServerProviderDescriptor());
		CatalogCommands.Discover(typeof(SqlServerVisuals).Assembly);
	}


	/// <summary>Drops the test objects and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			foreach(string i in _Drops)
			{
				try { _Wait(SqlServerDefinitions.ExecuteAsync(_Provider.Catalog, null, [i])); } catch(Exception) {}
			}
		}
		finally
		{
			_Wait(_Provider.DisposeAsync().AsTask());
			_Provider = null;
			_Drops.Clear();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(30);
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


	/// <summary>Gets a child item by its name or its display name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).First(m => (m.Name == name) || (m.DisplayName == name));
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

	/// <summary>Executes statements in the home database.</summary>
	/// <param name="statements">Statements.</param>
	private void _Execute(params string[] statements)
	{
		_Wait(SqlServerDefinitions.ExecuteAsync(_Provider!.Catalog, null, statements));
	}


	/// <summary>Opens a provider for the test server with the test objects in a new schema, or ignores the test if no server is
	///          configured.</summary>
	/// <returns>Returns the schema item.</returns>
	private SqlServerSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test database."); }

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		_Prefix = "rq" + Guid.NewGuid().ToString("N")[..8];
		string s = _Prefix;
		_Drops.AddRange(["DROP TABLE IF EXISTS " + s + ".imported", "DROP PROCEDURE IF EXISTS " + s + ".p", "DROP VIEW IF EXISTS " + s + ".v",
						 "DROP TABLE IF EXISTS " + s + ".t", "DROP SCHEMA IF EXISTS " + s]);
		_Execute("CREATE SCHEMA " + s,
				 "CREATE TABLE " + s + ".t (id int NOT NULL CONSTRAINT " + s + "_pk PRIMARY KEY, a nvarchar(10) NULL)",
				 "CREATE INDEX ix_t_a ON " + s + ".t (a)",
				 "CREATE VIEW " + s + ".v AS SELECT id, a FROM " + s + ".t",
				 "CREATE PROCEDURE " + s + ".p AS SELECT 1",
				 "INSERT INTO " + s + ".t (id, a) VALUES (1, N'x'), (2, NULL)");

		return (SqlServerSchemaItem) _Wait(_Provider.Catalog.FindAsync(s, CatalogKind.Schema).AsTask())!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the commands Export… and Import….</summary>
	[Test]
	public void ExportImport_Commands()
	{
		SqlServerSchemaItem schema = _Open();
		SqlServerDatabaseItem database = schema.Database;
		ICatalogItem table = _Child(_Child(schema, "Tables"), "t");
		ICatalogItem system = _Wait(_Provider!.Catalog.FindAsync("sys", CatalogKind.Schema).AsTask())!;
		ICatalogItem master = _Wait(_Provider.Catalog.FindAsync("master", CatalogKind.Database).AsTask())!;

		Assert.That(_Keys(database, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(schema, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(table, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(_Child(schema, "Views"), "v"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(_Child(schema, "Procedures"), "p"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(_Child(table, "Indexes"), "ix_t_a"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(_Child(_Child(table, "Columns"), "a"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(system, CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(master, CatalogCommandKind.EXPORT), Does.Not.Contain("export"), "System databases are not exported.");

		Assert.That(_Keys(database, CatalogCommandKind.IMPORT), Does.Contain("import"));
		Assert.That(_Keys(schema, CatalogCommandKind.IMPORT), Does.Contain("import"));
		Assert.That(_Keys(master, CatalogCommandKind.IMPORT), Does.Contain("import"), "Scripts can be run in system databases.");
		Assert.That(_Keys(system, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
		Assert.That(_Keys(table, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
	}


	/// <summary>Tests the selection and the options of the export editor.</summary>
	[Test]
	public void ExportEditor_Options()
	{
		SqlServerSchemaItem schema = _Open();
		SqlServerDatabaseItem database = schema.Database;
		ICatalogItem table = _Child(_Child(schema, "Tables"), "t");
		List<ICatalogItem> objects = _Wait(_ExportCommand._GetObjectsAsync(schema, CancellationToken.None));
		Assert.That(objects.Select(m => m.Name), Is.EquivalentTo(new[] { "t", "v", "p" }));
		Assert.That(objects[0].Name, Is.EqualTo("t"), "Tables come first.");

		using(_ExportEditor editor = new(database, [(schema, objects)], table, new CatalogCommandContext(table, null)))
		{
			Assert.That(editor.Title, Is.EqualTo("Export: " + database.DisplayName));
			Assert.That(editor._FileBox.Text, Is.EqualTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), database.Name + ".sql")));
			Assert.That(editor.Error, Is.Null);

			SqlServerExportOptions options = editor._GetOptions();
			Assert.That(options.Items, Is.EqualTo(new[] { table }));
			Assert.That(options.Structure && options.Data && options.Indexes && options.Triggers && options.Permissions && options.ExtendedProperties && options.Transaction && (!options.Drop), Is.True);
			Assert.That(options.RowsPerInsert, Is.EqualTo(100));
			Assert.That(editor._RowsBox.Maximum, Is.EqualTo(SqlServerExportOptions.MAX_ROWS_PER_INSERT));

			editor._RowsBox.Value = 7;
			editor._DropBox.Checked = true;
			editor._PropertiesBox.Checked = false;
			Assert.That((editor._GetOptions().RowsPerInsert, editor._GetOptions().Drop, editor._GetOptions().ExtendedProperties), Is.EqualTo((7, true, false)));

			editor._PermissionsBox.Checked = false;
			Assert.That(editor._GetOptions().Permissions, Is.False);

			editor._StructureBox.Checked = false;
			Assert.That(editor._DropBox.Enabled, Is.False);
			Assert.That(editor._PermissionsBox.Enabled, Is.False);
			editor._DataBox.Checked = false;
			Assert.That(editor.Error, Is.EqualTo("Export the structure, the data or both."));

			editor._ObjectSelector.CheckAll(false);
			Assert.That(editor.Error, Is.EqualTo("Select at least one object."));
			editor._ObjectSelector.CheckAll(true);
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new ICatalogItem[] { schema }), "A schema with all its objects is exported as schema.");
		}

		ICatalogItem views = _Child(schema, "Views");
		using(_ExportEditor editor = new(database, [(schema, objects)], views, new CatalogCommandContext(views, null)))
		{
			Assert.That(editor._GetOptions().Items.Select(m => m.Name), Is.EqualTo(new[] { "v" }));
		}
	}


	/// <summary>Tests exporting with the editor to a file and to a new tab.</summary>
	[Test]
	public void ExportEditor_Run()
	{
		SqlServerSchemaItem schema = _Open();
		SqlServerDatabaseItem database = schema.Database;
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
			Assert.That(text, Does.Contain("IF SCHEMA_ID(N'" + _Prefix + "') IS NULL EXEC(N'CREATE SCHEMA " + _Prefix + "');\r\nGO\r\n"));
			Assert.That(text, Does.Contain("CREATE TABLE " + _Prefix + ".t").And.Contain("INSERT INTO " + _Prefix + ".t (id, a) VALUES"));
			Assert.That(text, Does.Contain("CREATE PROCEDURE " + _Prefix + ".p AS SELECT 1\r\nGO\r\n"));
			Assert.That(text.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
			Assert.That(File.Exists(file + ".tmp"), Is.False);

			editor.ToTab = true;
			Assert.That(_Wait(dialog._RunForTest()), Is.True);
			Assert.That(opened.Single(), Does.Contain("CREATE VIEW " + _Prefix + ".v"));
		}
		finally { File.Delete(file); }
	}


	/// <summary>Tests running a script with the import editor.</summary>
	[Test]
	public void ImportEditor_Script()
	{
		SqlServerSchemaItem schema = _Open();
		SqlServerDatabaseItem database = schema.Database;
		CatalogCommandContext context = new(schema, null);
		string file = Path.Combine(Path.GetTempPath(), "rqoon_import_" + Guid.NewGuid().ToString("N") + ".sql");
		File.WriteAllText(file, "CREATE TABLE " + _Prefix + ".imported (x int);\r\nGO\r\nINSERT INTO " + _Prefix + ".imported VALUES (1);\r\nGO\r\nINSERT INTO " + _Prefix + ".missing VALUES (1);\r\nGO\r\n",
						  new System.Text.UTF8Encoding(true));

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
			Assert.That(editor._ResultText, Does.Contain("Statement 3 (line 5): Invalid object name '" + _Prefix + ".missing'."));

			editor._StopBox.Checked = false;
			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(dialog._StatusText, Does.StartWith("2 of 3 statements executed, 1 errors, 0 skipped. See"));
			Assert.That(editor.GetResult().Changed, Is.True);
			_Execute("IF OBJECT_ID(N'" + _Prefix + ".imported') IS NULL THROW 50000, N'The table has not been imported.', 1");
		}
		finally { File.Delete(file); }
	}
}
