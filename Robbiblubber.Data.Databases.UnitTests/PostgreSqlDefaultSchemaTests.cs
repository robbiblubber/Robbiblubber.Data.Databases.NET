namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Npgsql;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the default schema of PostgreSQL connections: the search path helpers,
///          <see cref="PostgreSqlProvider.ChangeSearchPathAsync"/>, <see cref="PostgreSqlProvider.CurrentSchema"/>, the flag of the
///          current schema in the catalog and "Set as Default Schema…".</summary>
/// <remarks>The tests that need a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection
///          string; the user must be allowed to create schemas. The schemas of the tests are named <c>rqoon_t_sc_…</c> and are
///          dropped afterwards.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlDefaultSchemaTests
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

	/// <summary>Prefix of the schemas of the test.</summary>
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


	/// <summary>Closes the provider and drops the schemas of the test.</summary>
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
			if(_Prefix.Length > 0)
			{
				foreach(string i in _Query("SELECT nspname FROM pg_namespace WHERE nspname LIKE '" + _Prefix + "%'"))
				{
					_Query("DROP SCHEMA " + PostgreSqlLanguage.Instance.QuoteIdentifier(i) + " CASCADE");
				}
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


	/// <summary>Gets a child of an item, loaded again.</summary>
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the schemas <c>…a</c> (with the table <c>t</c>) and <c>…b</c>, and opens a provider for the test server, or
	///          ignores the test if no server is configured.</summary>
	private void _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Prefix = "rqoon_t_sc_" + Guid.NewGuid().ToString("N")[..8] + "_";
		_Query("CREATE SCHEMA " + _Prefix + "a");
		_Query("CREATE TABLE " + _Prefix + "a.t (id int)");
		_Query("CREATE SCHEMA " + _Prefix + "b");

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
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


	/// <summary>Executes a script with an interpreter of the provider, as a tab does.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private SqlRun _Execute(string script)
	{
		SqlRun rval = new(script);
		_Wait(rval.CollectAsync(_Provider!.CreateInterpreter().ExecuteAsync(script)));
		return rval;
	}


	/// <summary>Gets the schemas of the database, loaded again.</summary>
	/// <returns>Returns the schemas.</returns>
	private IReadOnlyList<ICatalogItem> _Schemas()
	{
		ICatalogItem folder = _Child(_Provider!.Catalog.Items[0], "Schemas");
		folder.Invalidate();
		return _Wait(folder.GetChildrenAsync().AsTask());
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

	/// <summary>Tests how search paths are split into their entries and how entries are read.</summary>
	[Test]
	public void SearchPath_Split()
	{
		Assert.That(PostgreSqlProvider.SplitSearchPath("\"$user\", public"), Is.EqualTo(new[] { "\"$user\"", "public" }));
		Assert.That(PostgreSqlProvider.SplitSearchPath(" a,\"b,c\" ,, d "), Is.EqualTo(new[] { "a", "\"b,c\"", "d" }));
		Assert.That(PostgreSqlProvider.SplitSearchPath(string.Empty), Is.Empty);

		Assert.That(PostgreSqlProvider.GetSearchPathName("Sales"), Is.EqualTo("sales"), "Unquoted names are folded to lower case.");
		Assert.That(PostgreSqlProvider.GetSearchPathName("\"Sales\""), Is.EqualTo("Sales"));
		Assert.That(PostgreSqlProvider.GetSearchPathName("\"a\"\"b\""), Is.EqualTo("a\"b"));
		Assert.That(PostgreSqlProvider.GetSearchPathName("\"$user\""), Is.EqualTo("$user"));
		Assert.That(PostgreSqlProvider.GetSearchPathName("$user"), Is.EqualTo("$user"));
	}


	/// <summary>Tests the search path that makes a schema the default schema: the schema replaces the current schema, public and
	///          $user are kept.</summary>
	[Test]
	public void SearchPath_ForSchema()
	{
		Assert.That(PostgreSqlProvider.GetSearchPathForSchema("sales", "\"$user\", public", "public"), Is.EqualTo("sales, \"$user\", public"));
		Assert.That(PostgreSqlProvider.GetSearchPathForSchema("hr", "sales, \"$user\", public", "sales"), Is.EqualTo("hr, \"$user\", public"));
		Assert.That(PostgreSqlProvider.GetSearchPathForSchema("Sales", "public", "public"), Is.EqualTo("\"Sales\", public"));
		Assert.That(PostgreSqlProvider.GetSearchPathForSchema("sales", "x, SALES, public", "x"), Is.EqualTo("sales, public"));
		Assert.That(PostgreSqlProvider.GetSearchPathForSchema("sales", "x, public", null), Is.EqualTo("sales, x, public"));
		Assert.Throws<ArgumentException>(() => PostgreSqlProvider.GetSearchPathForSchema(string.Empty, "public", null));
	}


	/// <summary>Tests that a closed provider only takes the search path into its settings, also into an enhanced connection
	///          string.</summary>
	[Test]
	public void ChangeSearchPath_Closed()
	{
		PostgreSqlProvider p = new() { Host = "localhost" };
		_Wait(p.ChangeSearchPathAsync(" sales, public "));
		Assert.That(p.SearchPath, Is.EqualTo("sales, public"));
		Assert.That(new NpgsqlConnectionStringBuilder(p.ConnectionString).SearchPath, Is.EqualTo("sales, public"));
		Assert.That(p.CurrentSchema, Is.Null);

		PostgreSqlProvider e = new() { EnhancedConnectionString = "Host=localhost;SearchPath=x;Database=d" };
		_Wait(e.ChangeSearchPathAsync("hr, public"));
		Assert.That(e.SearchPath, Is.Empty);
		Assert.That(new NpgsqlConnectionStringBuilder(e.EnhancedConnectionString).SearchPath, Is.EqualTo("hr, public"));
		Assert.That(new NpgsqlConnectionStringBuilder(e.EnhancedConnectionString).Database, Is.EqualTo("d"));
		Assert.That(e.EnhancedConnectionString, Does.Not.Contain("SearchPath=").IgnoreCase);

		Assert.That(() => _Wait(p.ChangeSearchPathAsync(" ")), Throws.ArgumentException);
	}


	/// <summary>Tests that the provider knows the current schema after opening and after statements in a tab that change
	///          it, also when a rollback undoes the change.</summary>
	[Test]
	public void CurrentSchema_FollowsStatements()
	{
		_Open();
		Assert.That(_Provider!.CurrentSchema, Is.EqualTo(_Query("SELECT current_schema()").Single()));

		_Execute("SET search_path TO " + _Prefix + "b");
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_Prefix + "b"));

		_Execute("SELECT set_config('search_path', '" + _Prefix + "a, public', false)");
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_Prefix + "a"));

		_Wait(_Provider.BeginTransactionAsync());
		_Execute("SET search_path TO " + _Prefix + "b");
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_Prefix + "b"));
		Assert.That(() => _Wait(_Provider.ChangeSearchPathAsync("public")), Throws.InvalidOperationException);
		_Wait(_Provider.RollbackAsync());
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_Prefix + "a"), "The rollback undoes SET search_path.");

		_Execute("SET search_path TO " + _Prefix + "missing");
		Assert.That(_Provider.CurrentSchema, Is.Null, "No schema of the search path exists.");

		_Wait(_Provider.CloseAsync());
		Assert.That(_Provider.CurrentSchema, Is.Null);
	}


	/// <summary>Tests changing the search path of an open provider: the session, the catalog connection, the flag of the current
	///          schema and the lookup of unqualified names follow; a rejected search path keeps the settings.</summary>
	[Test]
	public void ChangeSearchPath_Open()
	{
		_Open();
		_Execute("CREATE TEMPORARY TABLE rqoon_t_keep (id int)");
		string path = _Prefix + "a, public";

		_Wait(_Provider!.ChangeSearchPathAsync(path));
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_Prefix + "a"));
		Assert.That(new NpgsqlConnectionStringBuilder(_Provider.EnhancedConnectionString).SearchPath, Is.EqualTo(path));
		Assert.That(_Execute("SELECT count(*) FROM rqoon_t_keep").Results.OfType<SqlError>(), Is.Empty, "The session is kept.");

		PostgreSqlCatalog catalog = (PostgreSqlCatalog) _Provider.Catalog;
		Assert.That(_Wait(catalog.GetSearchPathAsync()), Is.EqualTo(path));
		Assert.That(_Wait(catalog.GetCurrentSchemaAsync()), Is.EqualTo(_Prefix + "a"));

		IReadOnlyList<ICatalogItem> schemas = _Schemas();
		ICatalogItem a = schemas.Single(m => m.Name == _Prefix + "a");
		Assert.That(a.Flags.HasFlag(CatalogItemFlag.CURRENT), Is.True);
		Assert.That(schemas.Where(m => m.Flags.HasFlag(CatalogItemFlag.CURRENT)).Select(m => m.Name), Is.EqualTo(new[] { _Prefix + "a" }));
		ICatalogItem table = _Child(_Child(a, "Tables"), "t");
		Assert.That(table.Flags.HasFlag(CatalogItemFlag.CURRENT), Is.False, "The objects of the current schema are not current.");
		Assert.That(_Wait(catalog.FindAsync("t", CatalogKind.Table).AsTask())?.QualifiedName, Does.Contain(_Prefix + "a"));

		Assert.That(_Keys(schemas.Single(m => m.Name == _Prefix + "b"), CatalogCommandKind.CONNECTION), Is.EqualTo(new[] { "setdefaultschema" }));
		Assert.That(_Keys(a, CatalogCommandKind.CONNECTION), Is.Empty, "Not for the current schema.");
		Assert.That(_Keys(schemas.Single(m => m.Name == "pg_catalog"), CatalogCommandKind.CONNECTION), Is.Empty, "Not for system schemas.");

		Assert.That(() => _Wait(_Provider.ChangeSearchPathAsync("\"unterminated")), Throws.Exception);
		Assert.That(new NpgsqlConnectionStringBuilder(_Provider.EnhancedConnectionString).SearchPath, Is.EqualTo(path), "A rejected search path keeps the settings.");
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_Prefix + "a"));
	}


	/// <summary>Tests "Set as Default Schema…": the proposed search path, the check of the input, the save option passed to the
	///          host and the result.</summary>
	[Test]
	public void SetDefaultSchemaEditor_Run()
	{
		_Open();
		ICatalogItem b = _Schemas().Single(m => m.Name == _Prefix + "b");
		List<bool> calls = [];
		CatalogCommandContext context = _HostedContext(b, calls);
		string proposed = PostgreSqlProvider.GetSearchPathForSchema(b.Name, _Wait(((PostgreSqlCatalog) _Provider!.Catalog).GetSearchPathAsync()),
																	_Provider.CurrentSchema);

		using(_SetDefaultSchemaEditor editor = new((PostgreSqlSchemaItem) b, context, proposed))
		using(CatalogTaskDialog dialog = new(editor, context))
		{
			Assert.That(editor.Title, Is.EqualTo("Set Default Schema: " + b.Name));
			Assert.That(editor.AcceptText, Is.EqualTo("&Set"));
			Assert.That(editor._PathTextBox.Text, Does.StartWith(b.Name + ", "));
			Assert.That(editor._SaveCheckBox.Enabled, Is.True);

			int changed = 0;
			editor.InputChanged += (m, n) => changed++;
			editor._PathTextBox.Text = " ";
			Assert.That(editor.Error, Is.Not.Null);
			Assert.That(changed, Is.EqualTo(1));

			editor._PathTextBox.Text = proposed;
			Assert.That(editor.Error, Is.Null);
			editor._SaveCheckBox.Checked = true;

			Assert.That(_Wait(dialog._RunForTest()), Is.True);
			Assert.That(editor.GetResult().Changed, Is.True);
		}
		Assert.That(calls, Is.EqualTo(new[] { true }));
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(b.Name));
		Assert.That(_Schemas().Single(m => m.Name == b.Name).Flags.HasFlag(CatalogItemFlag.CURRENT), Is.True);
	}
}
