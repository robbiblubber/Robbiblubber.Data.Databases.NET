namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Npgsql;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL windows and commands for server objects: the New commands of event triggers,
///          publications, subscriptions and foreign data, and the tablespace editor.</summary>
/// <remarks><para>The tests run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string of a
///          superuser. The tablespaces of the tests are named <c>rqoon_t_so_…</c> and are dropped afterwards.</para>
///          <para>Creating a tablespace also needs the environment variable <c>RQOON_TEST_POSTGRESQL_TABLESPACE</c>: an empty
///          directory on the server that belongs to the operating system user of PostgreSQL.</para></remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlServerObjectEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Name of the environment variable with the directory for tablespaces on the test server.</summary>
	private const string _TABLESPACE_VARIABLE = "RQOON_TEST_POSTGRESQL_TABLESPACE";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Connection string of the test server.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Prefix of the objects of the test.</summary>
	private string _Prefix = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the PostgreSQL provider and its commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		CatalogCommands.Discover(typeof(PostgreSqlVisuals).Assembly);
	}


	/// <summary>Closes the provider and drops the tablespaces of the test.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			_Wait(_Provider.DisposeAsync().AsTask());
		}
		finally
		{
			_Provider = null;
			foreach(string i in _Query("SELECT spcname FROM pg_tablespace WHERE spcname LIKE '" + _Prefix + "%'"))
			{
				_Query("DROP TABLESPACE " + PostgreSqlLanguage.Instance.QuoteIdentifier(i));
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task while the messages of the thread are processed.</summary>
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


	/// <summary>Waits for a task while the messages of the thread are processed.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		_Wait((Task) task);
		return task.Result;
	}


	/// <summary>Gets a child of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).Single(m => m.Name == name);
	}


	/// <summary>Gets the keys of the commands of a kind.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == kind).Select(m => m.Key).ToArray();
	}


	/// <summary>Applies the statements of an editor, as the dialog does.</summary>
	/// <param name="editor">Editor.</param>
	/// <returns>Returns the statements.</returns>
	private static IReadOnlyList<string> _Apply(ICatalogObjectEditor editor)
	{
		Assert.That(editor.Error, Is.Null);
		IReadOnlyList<string> rval = editor.GetStatements();
		_Wait(editor.ApplyAsync(rval, CancellationToken.None));
		editor.Applied();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the database of the connection.</returns>
	private PostgreSqlDatabaseItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Prefix = "rqoon_t_so_" + Guid.NewGuid().ToString("N")[..8] + "_";
		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		return (PostgreSqlDatabaseItem) _Provider.Catalog.Items[0];
	}


	/// <summary>Runs SQL on a connection of its own.</summary>
	/// <param name="sql">SQL.</param>
	/// <returns>Returns the first column of the rows.</returns>
	private List<string> _Query(string sql)
	{
		using NpgsqlConnection connection = new(_ConnectionString);
		connection.Open();
		using NpgsqlCommand cmd = new(sql, connection);
		using NpgsqlDataReader re = cmd.ExecuteReader();

		List<string> rval = [];
		while(re.Read()) { rval.Add(Convert.ToString(re.GetValue(0), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty); }
		return rval;
	}


	/// <summary>Gets the folder "Tablespaces", loaded again.</summary>
	/// <returns>Returns the folder.</returns>
	private CatalogFolder _Tablespaces()
	{
		CatalogFolder rval = (CatalogFolder) _Provider!.Catalog.Items.Single(m => m.Name == "Tablespaces");
		rval.Invalidate();
		return rval;
	}


	/// <summary>Runs a New command that opens a script template.</summary>
	/// <param name="item">Item.</param>
	/// <param name="key">Key of the command.</param>
	/// <returns>Returns the script.</returns>
	private static string _Template(ICatalogItem item, string key)
	{
		List<string> opened = [];
		CatalogCommandContext context = new(item, null) { OpenScript = opened.Add };
		_Wait(CatalogCommands.GetCommands(item).Single(m => m.Key == key).ExecuteAsync(context));
		return opened.Single();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where the New commands of the server objects are available, and their templates.</summary>
	[Test]
	public void Commands()
	{
		PostgreSqlDatabaseItem db = _Open();
		ICatalogItem foreign = _Child(db, "Foreign Data");
		string[] objects = ["new.eventtrigger", "new.publication", "new.subscription"];
		string[] foreignObjects = ["new.fdw", "new.foreignserver", "new.usermapping"];

		Assert.That(_Keys(db, CatalogCommandKind.NEW), Is.SupersetOf(objects).And.SupersetOf(foreignObjects));
		Assert.That(_Keys(db, CatalogCommandKind.NEW).Intersect(new[] { "new.database", "new.role", "new.tablespace" }), Is.Empty);
		Assert.That(_Keys(foreign, CatalogCommandKind.NEW), Is.SupersetOf(foreignObjects));
		Assert.That(_Keys(_Child(foreign, "Foreign Servers"), CatalogCommandKind.NEW).Intersect(foreignObjects), Is.EqualTo(new[] { "new.foreignserver" }));
		Assert.That(_Keys(_Child(db, "Event Triggers"), CatalogCommandKind.NEW), Does.Contain("new.eventtrigger").And.Not.Contains("new.publication"));
		Assert.That(_Keys(_Child(db, "Subscriptions"), CatalogCommandKind.NEW), Does.Contain("new.subscription"));
		Assert.That(_Keys(_Tablespaces(), CatalogCommandKind.NEW), Does.Contain("new.tablespace").And.Not.Contains("new.eventtrigger"));
		Assert.That(_Keys(_Child(_Child(db, "Schemas"), "public"), CatalogCommandKind.NEW), Does.Not.Contain("new.eventtrigger").And.Not.Contains("new.fdw"));

		ICatalogItem pgDefault = _Child(_Tablespaces(), "pg_default");
		Assert.That(_Keys(pgDefault, CatalogCommandKind.PROPERTIES), Does.Contain("properties.tablespace"));
		Assert.That(_Keys(pgDefault, CatalogCommandKind.NEW), Does.Contain("new.tablespace"));

		Assert.That(_Template(db, "new.eventtrigger"), Does.Contain("CREATE EVENT TRIGGER event_trigger_name ON ddl_command_end"));
		Assert.That(_Template(db, "new.publication"), Does.Contain("CREATE PUBLICATION publication_name"));
		Assert.That(_Template(db, "new.subscription"), Does.Contain("CREATE SUBSCRIPTION subscription_name"));
		Assert.That(_Template(db, "new.foreignserver"), Does.Contain("CREATE SERVER server_name"));
		Assert.That(_Template(foreign, "new.fdw"), Does.Contain("CREATE FOREIGN DATA WRAPPER wrapper_name"));
		Assert.That(_Template(foreign, "new.foreignserver"), Does.Contain("CREATE SERVER server_name"));
		Assert.That(_Template(_Child(foreign, "User Mappings"), "new.usermapping"), Does.Contain("CREATE USER MAPPING FOR CURRENT_USER"));
	}


	/// <summary>Tests where the New commands of the schema objects foreign table, aggregate, collation, operator and text search are
	///          available, and their templates.</summary>
	[Test]
	public void Commands_SchemaObjects()
	{
		PostgreSqlDatabaseItem db = _Open();
		ICatalogItem schemas = _Child(db, "Schemas");
		ICatalogItem pub = _Child(schemas, "public");
		ICatalogItem textSearch = _Child(pub, "Text Search");
		string[] objects = ["new.foreigntable", "new.aggregate", "new.collation", "new.operator"];
		string[] textSearchObjects = ["new.tsconfig", "new.tsdictionary", "new.tsparser", "new.tstemplate"];

		Assert.That(_Keys(pub, CatalogCommandKind.NEW), Is.SupersetOf(objects));
		Assert.That(_Keys(pub, CatalogCommandKind.NEW).Intersect(textSearchObjects), Is.Empty);
		Assert.That(_Keys(textSearch, CatalogCommandKind.NEW), Is.SupersetOf(textSearchObjects));
		Assert.That(_Keys(_Child(textSearch, "Dictionaries"), CatalogCommandKind.NEW).Intersect(textSearchObjects), Is.EqualTo(new[] { "new.tsdictionary" }));
		Assert.That(_Keys(_Child(pub, "Operators"), CatalogCommandKind.NEW), Does.Contain("new.operator"));
		Assert.That(_Keys(_Child(_Child(schemas, "pg_catalog"), "Text Search"), CatalogCommandKind.NEW), Is.Empty);

		Assert.That(_Template(pub, "new.foreigntable"), Does.Contain("CREATE FOREIGN TABLE public.new_foreign_table"));
		Assert.That(_Template(_Child(pub, "Aggregates"), "new.aggregate"), Does.StartWith("CREATE AGGREGATE public.new_aggregate(numeric)"));
		Assert.That(_Template(pub, "new.collation"), Does.StartWith("CREATE COLLATION public.new_collation"));
		Assert.That(_Template(pub, "new.operator"), Does.Contain("CREATE OPERATOR public.==="));
		Assert.That(_Template(_Child(textSearch, "Configurations"), "new.tsconfig"), Does.StartWith("CREATE TEXT SEARCH CONFIGURATION public.new_configuration"));
		Assert.That(_Template(textSearch, "new.tstemplate"), Does.Contain("CREATE TEXT SEARCH TEMPLATE public.new_template"));
	}


	/// <summary>Tests the checks of the tablespace editor for a new tablespace, without creating it.</summary>
	[Test]
	public void TablespaceEditor_Errors()
	{
		_Open();
		using _TablespaceEditor editor = _Wait(_TablespaceEditor._CreateEditorAsync(_Provider!.Catalog, _Tablespaces(), null, CancellationToken.None));

		Assert.That(editor.Title, Is.EqualTo("New Tablespace"));
		Assert.That(editor.Pages, Has.Count.EqualTo(2));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_tablespace"));
		Assert.That(editor._MaintenanceBox.ReadOnly, Is.False);
		Assert.That(editor.Error, Is.EqualTo("Enter the directory of the tablespace."));
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._LocationBox.Text = "/srv/pg/ts";
		Assert.That(editor.Error, Is.Null);
		editor._SeqCostBox.Text = "abc";
		Assert.That(editor.Error, Is.EqualTo("\"abc\" is no number."));
		editor._SeqCostBox.Text = "1,25";
		editor._EffectiveBox.Text = "1.5";
		Assert.That(editor.Error, Is.EqualTo("\"1.5\" is no whole number."));
		editor._EffectiveBox.Text = "32";
		editor._NameBox.Text = "pg_x";
		Assert.That(editor.Error, Does.StartWith("Names that start with pg_"));
		editor._NameBox.Text = "ts";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE TABLESPACE ts LOCATION '/srv/pg/ts'\n    WITH (seq_page_cost = 1.25, effective_io_concurrency = 32)" }));
	}


	/// <summary>Tests the tablespace editor for a tablespace of the system: it is read-only.</summary>
	[Test]
	public void TablespaceEditor_System()
	{
		_Open();
		PostgreSqlTablespaceDefinition original = _Wait(((PostgreSqlTablespaceItem) _Child(_Tablespaces(), "pg_default")).GetTablespaceDefinitionAsync())!;
		using _TablespaceEditor editor = _Wait(_TablespaceEditor._CreateEditorAsync(_Provider!.Catalog, _Tablespaces(), original, CancellationToken.None));

		Assert.That(editor.Title, Is.EqualTo("Tablespace Properties: pg_default"));
		Assert.That(editor.IsReadOnly, Is.True);
		Assert.That(editor._NameBox.ReadOnly, Is.True);
		Assert.That(editor._OwnerBox.Enabled, Is.False);
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements(), Is.Empty);
	}


	/// <summary>Tests creating a tablespace with the editor and changing it.</summary>
	[Test]
	public void TablespaceEditor_CreateAndEdit()
	{
		_Open();
		string? location = Environment.GetEnvironmentVariable(_TABLESPACE_VARIABLE);
		if(string.IsNullOrWhiteSpace(location)) { Assert.Ignore("Set " + _TABLESPACE_VARIABLE + " to an empty directory on the test server."); }

		using _TablespaceEditor editor = _Wait(_TablespaceEditor._CreateEditorAsync(_Provider!.Catalog, _Tablespaces(), null, CancellationToken.None));
		editor._NameBox.Text = _Prefix + "ts";
		editor._LocationBox.Text = location!;
		editor._RandomCostBox.Text = "1.1";
		editor._CommentBox.Text = "Editor";
		IReadOnlyList<string> statements = _Apply(editor);
		Assert.That(statements[0], Does.StartWith("CREATE TABLESPACE " + _Prefix + "ts LOCATION "));
		Assert.That(editor._LocationBox.ReadOnly, Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(_Prefix + "ts"));

		editor._RandomCostBox.Text = string.Empty;
		editor._MaintenanceBox.Text = "8";
		Assert.That(_Apply(editor), Is.EqualTo(new[] { "ALTER TABLESPACE " + _Prefix + "ts SET (maintenance_io_concurrency = 8)",
													  "ALTER TABLESPACE " + _Prefix + "ts RESET (random_page_cost)" }));
		Assert.That(_Query("SELECT array_to_string(spcoptions, ',') FROM pg_tablespace WHERE spcname = '" + _Prefix + "ts'"), Is.EqualTo(new[] { "maintenance_io_concurrency=8" }));

		PostgreSqlTablespaceItem ts = (PostgreSqlTablespaceItem) _Child(_Tablespaces(), _Prefix + "ts");
		Assert.That(_Keys(ts, CatalogCommandKind.PROPERTIES), Does.Contain("properties.tablespace"));
	}
}
