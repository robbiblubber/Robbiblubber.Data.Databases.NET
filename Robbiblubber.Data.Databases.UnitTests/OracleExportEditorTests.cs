namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Oracle;
using Robbiblubber.Data.Databases.Oracle.Controls;



/// <summary>This class tests the Oracle commands Export… and Import… and their editors. The tests need a database; its connection
///          string is read from the environment variable <c>RQOON_TEST_ORACLE</c>. The objects of a test have a prefix of their
///          own.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class OracleExportEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ORACLE";

	/// <summary>Environment variable with the connection string of an administrator of the test database.</summary>
	private const string _ADMIN_VARIABLE = "RQOON_TEST_ORACLE_ADMIN";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private OracleProvider? _Provider = null;

	/// <summary>Prefix of the objects of the test.</summary>
	private string _Prefix = string.Empty;

	/// <summary>Statements that drop the objects of the test.</summary>
	private readonly List<string> _Drops = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new OracleProviderDescriptor());
		CatalogCommands.Discover(typeof(OracleVisuals).Assembly);
	}


	/// <summary>Drops the objects of the test and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			foreach(string i in _Drops)
			{
				try { _Wait(((CatalogBase) _Provider.Catalog).ExecuteScriptAsync([i])); } catch(Exception) {}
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

	/// <summary>Opens a provider for the test database with a table, a view, an index and a sequence, or ignores the test if no
	///          database is configured.</summary>
	/// <returns>Returns the schema item of the session user.</returns>
	private OracleSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the ODP.NET connection string of a test database."); }

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		_Prefix = "RQ_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
		string user = _Wait(((OracleCatalog) _Provider.Catalog).GetCurrentSchemaAsync());
		_Drops.AddRange(["DROP VIEW " + _Prefix + "_V", "DROP SEQUENCE " + _Prefix + "_S", "DROP TABLE " + _Prefix + "_T PURGE", "DROP TABLE " + _Prefix + "_X PURGE"]);
		_Wait(((CatalogBase) _Provider.Catalog).ExecuteScriptAsync(["CREATE TABLE " + _Prefix + "_T (id NUMBER PRIMARY KEY, a VARCHAR2(10))",
																	"CREATE VIEW " + _Prefix + "_V AS SELECT id, a FROM " + _Prefix + "_T",
																	"CREATE INDEX " + _Prefix + "_I ON " + _Prefix + "_T (a)",
																	"CREATE SEQUENCE " + _Prefix + "_S",
																	"INSERT INTO " + _Prefix + "_T VALUES (1, 'one')"]));

		return (OracleSchemaItem) _Child(_Provider.Catalog.Items[0], user);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the commands Export… and Import….</summary>
	[Test]
	public void ExportImport_Commands()
	{
		OracleSchemaItem schema = _Open();
		ICatalogItem server = _Provider!.Catalog.Items[0];
		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_T");
		ICatalogItem sys = _Child(server, "SYS");

		Assert.That(_Keys(schema, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(schema, "Sequences"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(table, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Child(_Child(table, "Indexes"), _Prefix + "_I"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(_Child(_Child(table, "Columns"), "A"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(server, CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Provider.Catalog.Items.First(m => m.Name == "Users"), CatalogCommandKind.EXPORT), Does.Contain("export"));
		Assert.That(_Keys(_Provider.Catalog.Items.First(m => m.Name == "Directories"), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(sys, CatalogCommandKind.EXPORT), Does.Not.Contain("export"));
		Assert.That(_Keys(_Child(server, OracleSchemaItem.PUBLIC), CatalogCommandKind.EXPORT), Does.Not.Contain("export"));

		Assert.That(_Keys(server, CatalogCommandKind.IMPORT), Does.Contain("import"));
		Assert.That(_Keys(schema, CatalogCommandKind.IMPORT), Does.Contain("import"));
		Assert.That(_Keys(sys, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
		Assert.That(_Keys(table, CatalogCommandKind.IMPORT), Does.Not.Contain("import"));
	}


	/// <summary>Tests the selection and the options of the export editor.</summary>
	[Test]
	public void ExportEditor_Options()
	{
		OracleSchemaItem schema = _Open();
		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_T");
		List<ICatalogItem> objects = _Wait(_ExportCommand._GetObjectsAsync(schema, CancellationToken.None));
		Assert.That(objects.Select(m => m.Name), Does.Contain(_Prefix + "_T").And.Contain(_Prefix + "_V").And.Contain(_Prefix + "_S").And.Not.Contain(_Prefix + "_I"));
		Assert.That(objects.Where(m => m is CatalogFolder), Is.Empty);

		using(_ExportEditor editor = new(schema, objects, table, new CatalogCommandContext(table, null)))
		{
			Assert.That(editor.Title, Is.EqualTo("Export: " + schema.DisplayName));
			Assert.That(editor._FileBox.Text, Is.EqualTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), schema.Name + ".sql")));
			Assert.That(editor.Error, Is.Null);

			OracleExportOptions options = editor._GetOptions();
			Assert.That(options.Items, Is.EqualTo(new ICatalogItem[] { table }));
			Assert.That(options.Structure && options.Data && options.Indexes && options.Triggers && options.Privileges, Is.True);
			Assert.That(options.Storage || options.Drop || options.SetSchema, Is.False);
			Assert.That(options.RowsPerInsert, Is.EqualTo(50));

			editor._RowsBox.Value = 7;
			editor._DropBox.Checked = true;
			editor._StorageBox.Checked = true;
			editor._SchemaBox.Checked = true;
			options = editor._GetOptions();
			Assert.That((options.RowsPerInsert, options.Drop, options.Storage, options.SetSchema), Is.EqualTo((7, true, true, true)));

			editor._StructureBox.Checked = false;
			Assert.That(editor._DropBox.Enabled || editor._StorageBox.Enabled, Is.False);
			editor._DataBox.Checked = false;
			Assert.That(editor._RowsBox.Enabled, Is.False);
			Assert.That(editor.Error, Is.EqualTo("Export the structure, the data or both."));

			editor._ObjectSelector.CheckAll(false);
			Assert.That(editor.Error, Is.EqualTo("Select at least one object."));
			editor._ObjectSelector.CheckAll(true);
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new ICatalogItem[] { schema }), "A schema with all its objects is exported as schema.");
		}

		CatalogFolder sequences = (CatalogFolder) _Child(schema, "Sequences");
		using(_ExportEditor editor = new(schema, objects, sequences, new CatalogCommandContext(sequences, null)))
		{
			Assert.That(editor._GetOptions().Items.Select(m => m.Name), Does.Contain(_Prefix + "_S").And.Not.Contain(_Prefix + "_T"));
		}
	}

	/// <summary>Tests the export editor for the server with an administrator (<c>RQOON_TEST_ORACLE_ADMIN</c>): the groups of the
	///          schemas and of the users, roles, profiles and tablespaces, the checked items for a folder and an object, and the
	///          export of a user to a new tab.</summary>
	[Test]
	public void ExportEditor_ServerObjects()
	{
		string? cs = Environment.GetEnvironmentVariable(_ADMIN_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ADMIN_VARIABLE + " to the ODP.NET connection string of a user with CREATE USER and SELECT_CATALOG_ROLE."); }

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		_Prefix = "RQ_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
		string user = _Prefix + "_U";
		_Drops.Add("DROP USER " + user + " CASCADE");
		_Wait(((CatalogBase) _Provider.Catalog).ExecuteScriptAsync(["CREATE USER " + user + " IDENTIFIED BY \"User pw 1\"", "GRANT CREATE SESSION TO " + user,
																	  "CREATE SEQUENCE " + user + ".S"]));

		ICatalog catalog = _Provider.Catalog;
		ICatalogItem server = catalog.Items[0], users = catalog.Items.First(m => m.Name == "Users");
		ICatalogItem userItem = _Child(users, user);
		Assert.That(_Wait(OracleExporter.CanExportServerObjectsAsync(catalog)), Is.True);

		List<(CatalogFolder Folder, List<ICatalogItem> Items)> objects = _Wait(_ExportCommand._GetServerObjectsAsync(catalog, CancellationToken.None))!;
		Assert.That(objects.Select(m => m.Folder.Name), Is.EqualTo(new[] { "Users", "Roles", "Tablespaces" }).Or.EqualTo(new[] { "Users", "Roles", "Profiles", "Tablespaces" }));
		Assert.That(objects[0].Items.Select(m => m.Name), Does.Contain(user).And.Not.Contain("SYS"));
		Assert.That(objects.Last().Items.Select(m => m.Name), Does.Contain("USERS").And.Not.Contain("SYSTEM"));
		(ICatalogItem Server, List<ICatalogItem> Schemas) schemas = _Wait(_ExportCommand._GetSchemasAsync(catalog, CancellationToken.None));
		// only schemas with objects are listed; the schema of the session never counts as system schema, so SYSTEM is taken as SYS
		string system = ((_Wait(((OracleCatalog) catalog).GetCurrentSchemaAsync()) == "SYS") ? "SYSTEM" : "SYS");
		Assert.That(schemas.Schemas.Select(m => m.Name), Does.Contain(user).And.Not.Contain(system));

		List<string> opened = [];
		CatalogCommandContext context = new(userItem, null) { OpenScript = opened.Add };
		using(_ExportEditor editor = new(catalog, null, [], schemas, objects, server, context))
		{
			Assert.That(editor.Title, Is.EqualTo("Export: " + server.DisplayName));
			Assert.That(editor._FileBox.Text, Does.EndWith("export.sql"));
			Assert.That(editor.Error, Is.EqualTo("Select at least one object."), "Nothing is checked for the server.");
		}
		using(_ExportEditor editor = new(catalog, null, [], schemas, objects, users, context))
		{
			Assert.That(editor._GetOptions().Items, Is.EqualTo(objects[0].Items), "A folder checks its objects.");
		}
		using(_ExportEditor editor = new(catalog, null, [], schemas, objects, userItem, context))
		using(CatalogTaskDialog dialog = new(editor, context))
		{
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new[] { userItem }));
			Assert.That(editor._SchemaBox.Checked, Is.True);
			editor.ToTab = true;
			Assert.That(_Wait(dialog._RunForTest()), Is.True);
			Assert.That(opened.Single(), Does.Contain("CREATE USER \"" + user + "\"").And.Contain("GRANT CREATE SESSION TO \"" + user + "\""));
		}

		OracleSchemaItem schema = (OracleSchemaItem) _Child(server, _Wait(((OracleCatalog) catalog).GetCurrentSchemaAsync()));
		using(_ExportEditor editor = new(catalog, schema, [], null, objects, null, new CatalogCommandContext(schema, null)))
		{
			Assert.That(editor.Title, Is.EqualTo("Export: " + schema.DisplayName));
			Assert.That(editor._ObjectSelector.SetChecked(userItem), Is.True, "The schema export offers the users.");
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new[] { userItem }));
		}
	}


	/// <summary>Tests exporting with the editor to a file and to a new tab, and importing the file with the import editor.</summary>
	[Test]
	public void ExportImportEditor_Run()
	{
		OracleSchemaItem schema = _Open();
		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_T");
		List<string> opened = [];
		CatalogCommandContext context = new(table, null) { OpenScript = opened.Add };
		string file = Path.Combine(Path.GetTempPath(), "rqoon_export_" + Guid.NewGuid().ToString("N") + ".sql");

		try
		{
			using(_ExportEditor editor = new(schema, _Wait(_ExportCommand._GetObjectsAsync(schema, CancellationToken.None)), table, context))
			using(CatalogTaskDialog dialog = new(editor, context))
			{
				editor._FileBox.Text = file;
				editor._DropBox.Checked = true;
				Assert.That(_Wait(dialog._RunForTest()), Is.False);
				Assert.That(dialog._StatusText, Is.EqualTo("The script has been written to " + file + "."));

				byte[] bytes = File.ReadAllBytes(file);
				Assert.That(bytes[0], Is.Not.EqualTo(0xEF), "Scripts are written without BOM.");
				string text = System.Text.Encoding.UTF8.GetString(bytes);
				Assert.That(text, Does.Contain("CREATE TABLE \"" + _Prefix + "_T\"").And.Contain("INSERT ALL\r\n"));
				Assert.That(text.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
				Assert.That(File.Exists(file + ".tmp"), Is.False);

				editor.ToTab = true;
				Assert.That(_Wait(dialog._RunForTest()), Is.True);
				Assert.That(opened.Single(), Does.Contain("CREATE TABLE \"" + _Prefix + "_T\""));
			}

			File.AppendAllText(file, "\r\nINSERT INTO " + _Prefix + "_X VALUES (1);\r\nPROMPT done\r\n");
			using(_ImportEditor editor = new(_Provider!.Catalog, schema))
			using(CatalogTaskDialog dialog = new(editor, new CatalogCommandContext(schema, null)))
			{
				Assert.That(editor.Title, Is.EqualTo("Import: " + schema.DisplayName));
				Assert.That(editor._Options.Schema, Is.Null, "The schema of the session user is not set.");
				editor._FileBox.Text = Path.Combine(Path.GetTempPath(), "missing.sql");
				Assert.That(editor.Error, Does.StartWith("The file "));
				editor._FileBox.Text = file;
				Assert.That(editor.Error, Is.Null);

				Assert.That(_Wait(dialog._RunForTest()), Is.False);
				Assert.That(dialog._StatusText, Does.Contain(" errors, ").And.Contain("The script has stopped at the error.").And.EndWith("See the Result tab."));
				Assert.That(editor._ResultText, Does.Contain("ORA-00942"));

				editor._StopBox.Checked = false;
				Assert.That(_Wait(dialog._RunForTest()), Is.False);
				Assert.That(dialog._StatusText, Does.Contain(", 1 errors, 2 skipped. See the Result tab."));
				Assert.That(editor.GetResult().Changed, Is.True);
			}
		}
		finally { File.Delete(file); }
	}
}
