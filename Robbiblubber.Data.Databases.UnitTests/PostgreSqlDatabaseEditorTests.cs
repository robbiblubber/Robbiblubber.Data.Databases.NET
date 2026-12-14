namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Npgsql;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL windows for databases: the database editor and "Switch to Database…".</summary>
/// <remarks>The tests run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string; the user must be
///          a superuser or have CREATEDB. The databases of the tests are named <c>rqoon_t_db_…</c> and are dropped
///          afterwards.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlDatabaseEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Connection string of the test server.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Prefix of the databases of the test.</summary>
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


	/// <summary>Closes the provider and drops the databases of the test.</summary>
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
			foreach(string i in _Query("SELECT datname FROM pg_database WHERE datname LIKE '" + _Prefix + "%'"))
			{
				_Query("ALTER DATABASE " + PostgreSqlLanguage.Instance.QuoteIdentifier(i) + " IS_TEMPLATE false");
				_Query("DROP DATABASE " + PostgreSqlLanguage.Instance.QuoteIdentifier(i) + " WITH (FORCE)");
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
		_Prefix = "rqoon_t_db_" + Guid.NewGuid().ToString("N")[..8] + "_";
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


	/// <summary>Gets a database of the folder "Databases", loaded again.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the database.</returns>
	private PostgreSqlServerDatabaseItem _Database(string name)
	{
		CatalogFolder databases = (CatalogFolder) _Provider!.Catalog.Items.Single(m => m.Name == "Databases");
		databases.Invalidate();
		return (PostgreSqlServerDatabaseItem) _Child(databases, name);
	}


	/// <summary>Creates a context with a host that applies connection changes to the provider of the test.</summary>
	/// <param name="item">Item.</param>
	/// <param name="calls">Receives the save option of each call of the host.</param>
	/// <returns>Returns the context.</returns>
	private CatalogCommandContext _HostedContext(ICatalogItem item, List<bool> calls)
	{
		return new CatalogCommandContext(item, null)
		{
			CanSaveConnection = true,
			ConfigureConnections = async (change, save, cancellationToken) =>
			{
				calls.Add(save);
				await change(_Provider!, cancellationToken);
			}
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where the commands for databases are.</summary>
	[Test]
	public void Commands()
	{
		PostgreSqlDatabaseItem db = _Open();
		_Query("CREATE DATABASE " + _Prefix + "a");
		_Query("CREATE DATABASE " + _Prefix + "closed WITH ALLOW_CONNECTIONS false");

		CatalogFolder folder = (CatalogFolder) _Provider!.Catalog.Items.Single(m => m.Name == "Databases");
		CatalogFolder users = (CatalogFolder) _Provider.Catalog.Items.Single(m => m.Name == "Users");
		CatalogFolder roles = (CatalogFolder) _Provider.Catalog.Items.Single(m => m.Name == "Roles");
		PostgreSqlServerDatabaseItem a = _Database(_Prefix + "a");
		PostgreSqlServerDatabaseItem current = _Database(db.Name);

		Assert.That(_Keys(db, CatalogCommandKind.NEW), Does.Not.Contain("new.database"));
		Assert.That(_Keys(folder, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.database" }));
		Assert.That(_Keys(a, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.database" }));
		Assert.That(_Keys(users, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.user" }));
		Assert.That(_Keys(roles, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.role" }));
		Assert.That(_Keys(folder, CatalogCommandKind.NEW), Does.Not.Contain("new.role").And.Not.Contain("new.user"));
		Assert.That(_Keys(_Child(db, "Schemas"), CatalogCommandKind.NEW), Does.Not.Contain("new.database"));

		Assert.That(_Keys(a, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.database" }));
		Assert.That(_Keys(_Database("template0"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.database" }));
		Assert.That(_Keys(db, CatalogCommandKind.PROPERTIES), Does.Not.Contain("properties.database"));

		Assert.That(_Keys(a, CatalogCommandKind.CONNECTION), Is.EqualTo(new[] { "switchdatabase" }));
		Assert.That(_Keys(current, CatalogCommandKind.CONNECTION), Is.Empty);
		Assert.That(_Keys(_Database(_Prefix + "closed"), CatalogCommandKind.CONNECTION), Is.Empty);
		Assert.That(_Keys(_Database("template0"), CatalogCommandKind.CONNECTION), Is.Empty);

		Assert.That(new PostgreSqlVisuals().GetIconKey(a), Is.EqualTo(CatalogKind.Database.Key));
	}


	/// <summary>Tests the database editor for a new database: errors, the storage options and creating the database.</summary>
	[Test]
	public void DatabaseEditor_New()
	{
		_Open();
		using _DatabaseEditor editor = _Wait(_DatabaseEditor._CreateEditorAsync(_Provider!.Catalog, null, null, CancellationToken.None));

		Assert.That(editor.Title, Is.EqualTo("New Database"));
		Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Storage" }));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_database"));
		Assert.That(editor._OwnerBox.Text, Is.Empty);
		Assert.That(editor._TemplateBox.Items, Does.Contain("template0"));
		Assert.That(editor._TablespaceBox.SelectedIndex, Is.EqualTo(0));
		Assert.That(editor._ProviderBox.SelectedIndex, Is.EqualTo(0));
		Assert.That(editor._LocaleBox.Enabled, Is.False);
		Assert.That(editor._ConnectionsCheckBox.Checked, Is.True);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE DATABASE new_database" }));

		editor._NameBox.Text = _Prefix + "new";
		editor._LimitBox.Text = "x";
		Assert.That(editor.Error, Is.EqualTo("The connection limit is no whole number."));
		editor._LimitBox.Text = "4";
		editor._ProviderBox.SelectedIndex = 2;
		Assert.That(editor._LocaleBox.Enabled, Is.True);
		Assert.That(editor.Error, Is.EqualTo("Enter the locale of the locale provider icu."));
		editor._ProviderBox.SelectedIndex = 1;
		Assert.That(editor._LocaleBox.Enabled, Is.False);

		editor._TemplateBox.Text = "template0";
		editor._EncodingBox.Text = "UTF8";
		editor._CollateBox.Text = "C";
		editor._CommentBox.Text = "Neu";
		Assert.That(_Apply(editor), Is.EqualTo(new[]
		{
			"CREATE DATABASE " + _Prefix + "new WITH\n    TEMPLATE = template0\n    ENCODING = 'UTF8'\n    LOCALE_PROVIDER = libc\n    LC_COLLATE = 'C'\n    CONNECTION LIMIT = 4",
			"COMMENT ON DATABASE " + _Prefix + "new IS 'Neu'"
		}));
		Assert.That(_Query("SELECT datcollate || ' ' || datconnlimit FROM pg_database WHERE datname = '" + _Prefix + "new'"), Is.EqualTo(new[] { "C 4" }));

		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._EncodingBox.Enabled, Is.False);
		Assert.That(editor._TemplateBox.Enabled, Is.False);
		Assert.That(editor._TablespaceBox.Items, Does.Not.Contain("(as the template)"));
		Assert.That(editor._TablespaceBox.SelectedItem, Is.EqualTo("pg_default"));
		Assert.That(editor.GetResult().SelectKind, Is.EqualTo(PostgreSqlKinds.Database));
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(_Prefix + "new"));

		editor._LimitBox.Text = string.Empty;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER DATABASE " + _Prefix + "new WITH CONNECTION LIMIT -1" }));
	}


	/// <summary>Tests the database editor for existing databases: changes, the database of the connection and
	///          <c>template0</c>.</summary>
	[Test]
	public void DatabaseEditor_Existing()
	{
		PostgreSqlDatabaseItem db = _Open();
		_Query("CREATE DATABASE " + _Prefix + "a");

		PostgreSqlServerDatabaseItem a = _Database(_Prefix + "a");
		PostgreSqlDatabaseDefinition original = _Wait(a.GetDatabaseDefinitionAsync())!;
		using(_DatabaseEditor editor = _Wait(_DatabaseEditor._CreateEditorAsync(_Provider!.Catalog, null, original, CancellationToken.None)))
		{
			Assert.That(editor.Title, Is.EqualTo("Database Properties: " + _Prefix + "a"));
			Assert.That(editor.GetStatements(), Is.Empty);
			Assert.That(editor._EncodingBox.Enabled, Is.False);
			Assert.That(editor._ProviderBox.Enabled, Is.False);
			Assert.That(editor._CollateBox.Enabled, Is.False);
			Assert.That(editor._NameBox.ReadOnly, Is.False);
			Assert.That(editor._TablespaceBox.Enabled, Is.True);
			Assert.That(editor._TablespaceBox.SelectedItem, Is.EqualTo("pg_default"));
			Assert.That(editor._OwnerBox.Text, Is.EqualTo(original.Owner));

			editor._NameBox.Text = _Prefix + "b";
			editor._TemplateCheckBox.Checked = true;
			editor._LimitBox.Text = "2";
			editor._CommentBox.Text = "B";
			Assert.That(_Apply(editor), Is.EqualTo(new[]
			{
				"ALTER DATABASE " + _Prefix + "a RENAME TO " + _Prefix + "b",
				"ALTER DATABASE " + _Prefix + "b WITH CONNECTION LIMIT 2 IS_TEMPLATE true",
				"COMMENT ON DATABASE " + _Prefix + "b IS 'B'"
			}));
			Assert.That(editor.GetStatements(), Is.Empty);
			Assert.That(editor.GetResult().SelectName, Is.EqualTo(_Prefix + "b"));
		}
		Assert.That(_Query("SELECT datistemplate::text || ' ' || datconnlimit FROM pg_database WHERE datname = '" + _Prefix + "b'"), Is.EqualTo(new[] { "true 2" }));

		PostgreSqlDatabaseDefinition current = _Wait(db.GetDatabaseDefinitionAsync())!;
		using(_DatabaseEditor editor = _Wait(_DatabaseEditor._CreateEditorAsync(_Provider.Catalog, null, current, CancellationToken.None)))
		{
			Assert.That(editor.IsReadOnly, Is.False);
			Assert.That(editor._NameBox.ReadOnly, Is.True);
			Assert.That(editor._TablespaceBox.Enabled, Is.False);
			editor._CommentBox.Text = "Test";
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "COMMENT ON DATABASE " + PostgreSqlLanguage.Instance.QuoteIdentifier(db.Name) + " IS 'Test'" }));
		}

		PostgreSqlDatabaseDefinition template0 = _Wait(_Database("template0").GetDatabaseDefinitionAsync())!;
		using(_DatabaseEditor editor = _Wait(_DatabaseEditor._CreateEditorAsync(_Provider.Catalog, null, template0, CancellationToken.None)))
		{
			Assert.That(editor.IsReadOnly, Is.True);
			Assert.That(editor._NameBox.ReadOnly, Is.True);
			Assert.That(editor._OwnerBox.Enabled, Is.False);
			Assert.That(editor.Error, Is.Null);
			Assert.That(editor.GetStatements(), Is.Empty);
		}
	}


	/// <summary>Tests "Switch to Database…": the save option is passed to the host, the provider works with the database and
	///          the explorer shows it.</summary>
	[Test]
	public void SwitchDatabaseEditor_Run()
	{
		PostgreSqlDatabaseItem db = _Open();
		string home = db.Name;
		_Query("CREATE DATABASE " + _Prefix + "other");

		List<bool> calls = [];
		PostgreSqlServerDatabaseItem other = _Database(_Prefix + "other");
		CatalogCommandContext context = _HostedContext(other, calls);

		using CatalogTreeView tree = new() { Provider = _Provider };
		using(_SwitchDatabaseEditor editor = new(other, context))
		using(CatalogTaskDialog dialog = new(editor, context))
		{
			Assert.That(editor.Title, Is.EqualTo("Switch to Database: " + _Prefix + "other"));
			Assert.That(editor.AcceptText, Is.EqualTo("&Switch"));
			Assert.That(editor.Error, Is.Null);
			Assert.That(editor._SaveCheckBox.Enabled, Is.True);
			editor._SaveCheckBox.Checked = true;

			Assert.That(_Wait(dialog._RunForTest()), Is.True);
			Assert.That(editor.GetResult().Changed, Is.True);
		}
		Assert.That(calls, Is.EqualTo(new[] { true }));
		Assert.That(_Provider!.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(_Provider.Catalog.Items[0].Name, Is.EqualTo(_Prefix + "other"));
		Assert.That(tree.Catalog, Is.SameAs(_Provider.Catalog));

		CatalogCommandContext back = _HostedContext(_Database(home), calls);
		using(_SwitchDatabaseEditor editor = new(_Database(home), back))
		using(CatalogTaskDialog dialog = new(editor, back))
		{
			Assert.That(_Wait(dialog._RunForTest()), Is.True);
		}
		Assert.That(calls, Is.EqualTo(new[] { true, false }));
		Assert.That(_Provider.Catalog.Items[0].Name, Is.EqualTo(home));
	}
}
