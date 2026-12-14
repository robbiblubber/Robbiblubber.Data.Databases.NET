namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests what the providers of the MySQL family need to work over an ODBC connection.</summary>
/// <remarks>The tests that need a database run only if the environment variable <c>RQOON_TEST_ODBC</c> holds an ODBC connection
///          string of a MariaDB or MySQL server; otherwise they are ignored.</remarks>
[NonParallelizable]
public class OdbcGuestTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ODBC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Profile file of the test.</summary>
	private string _ProfileFile = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers and the recognizers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new OdbcProviderDescriptor());
		DbProviders.Register(new MariaDbProviderDescriptor());
		DbProviders.Register(new MySqlProviderDescriptor());
		DbRecognizers.Register(new MariaDbRecognizer());
		DbRecognizers.Register(new MySqlRecognizer());
		DbProviders.Register(new SqliteProviderDescriptor());
		DbRecognizers.Register(new SqliteRecognizer());
	}


	/// <summary>Gives the test a profile file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + Guid.NewGuid().ToString("N")[..12] + ".profiles");
		_OdbcProfile._FileName = _ProfileFile;
		_OdbcProfile._Reset();
	}


	/// <summary>Deletes the profile file.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_OdbcProfile._FileName = null;
		_OdbcProfile._Reset();
		if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test database, or ignores the test if none is configured or it is no server of the
	///          MySQL family.</summary>
	/// <returns>Returns the provider.</returns>
	/// <param name="treatAs">Value of <see cref="OdbcProvider.TreatAs"/>.</param>
	private static async Task<OdbcProvider> _OpenAsync(string treatAs = OdbcProvider.TREAT_AS_AUTO)
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the ODBC connection string of a MariaDB or MySQL server."); }

		OdbcProvider rval = new() { EnhancedConnectionString = cs!, TreatAs = treatAs };
		await rval.OpenAsync();
		if((rval.DbmsName?.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) != true) && (rval.DbmsName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) != true))
		{
			await rval.DisposeAsync();
			Assert.Ignore("The ODBC test database is no server of the MySQL family.");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: statements                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that statements are split at the semicolons outside of quotes and comments.</summary>
	[Test]
	public void SplitStatements()
	{
		Assert.That(MySqlBaseCatalog._SplitStatements("SELECT 1; SELECT ';', \"a;b\", `c;d` -- x;y\n; /* ; */ SELECT 'it\\'s;'; ;"),
					Is.EqualTo(new[] { "SELECT 1", "SELECT ';', \"a;b\", `c;d` -- x;y", "/* ; */ SELECT 'it\\'s;'" }));
		Assert.That(MySqlBaseCatalog._SplitStatements("SELECT 1"), Is.EqualTo(new[] { "SELECT 1" }));
	}


	/// <summary>Tests that the ODBC connection says it cannot execute several statements in one command.</summary>
	[Test]
	public async Task Connection_NoMultipleStatements()
	{
		await using OdbcProvider p = await _OpenAsync();
		Assert.That(p.Connection, Is.InstanceOf<IDbConnectionCapabilities>());
		Assert.That(((IDbConnectionCapabilities) p.Connection).SupportsMultipleStatements, Is.False);
	}


	/// <summary>Tests that queries with several statements are executed one by one over ODBC, each with its parameters.</summary>
	[Test]
	public async Task ReadSets_OneByOne()
	{
		await using OdbcProvider p = await _OpenAsync();
		List<List<object?[]>> sets = await MySqlBaseCatalog._ReadSetsAsync(p.Connection, "SELECT @a AS x; SELECT 2 AS y, @b AS z; SELECT @a + 10", CancellationToken.None,
																			("a", 1), ("b", "b"));
		Assert.That(sets, Has.Count.EqualTo(3));
		Assert.That(Convert.ToInt32(sets[0][0][0]), Is.EqualTo(1));
		Assert.That(sets[1][0][1], Is.EqualTo("b"));
		Assert.That(Convert.ToInt32(sets[2][0][0]), Is.EqualTo(11));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: recognizers                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that discovering an assembly also registers its recognizers.</summary>
	[Test]
	public void Discover_FindsRecognizers()
	{
		DbProviders.Discover(typeof(MariaDbProvider).Assembly);
		Assert.That(DbRecognizers.All, Has.Some.InstanceOf<MariaDbRecognizer>());
		Assert.That(DbRecognizers.ProviderKeys, Does.Contain("mariadb").And.Contain("mysql"));
		Assert.That(OdbcProvider.GetTreatAsChoices().Take(2), Is.EqualTo(new[] { "auto", "odbc" }));
		Assert.That(OdbcProvider.GetTreatAsChoices(), Does.Contain("mariadb"));
	}


	/// <summary>Tests that a recognition clamps the confidence and that a failing query gives NULL.</summary>
	[Test]
	public async Task Recognition_Basics()
	{
		Assert.That(new DbRecognition("x", 150).Confidence, Is.EqualTo(100));
		Assert.That(new DbRecognition("x", -5, " ").Product, Is.Null);

		await using OdbcProvider p = await _OpenAsync(OdbcProvider.TREAT_AS_GENERIC);
		DbRecognitionContext c = new(p.Connection, p.DbmsName, p.DbmsVersion, p.DriverName);
		Assert.That(await c.QueryAsync("SELECT nothing FROM no_such_table"), Is.Null);
		Assert.That(await c.QueryAsync("SELECT 42"), Is.EqualTo("42"));
	}


	/// <summary>Tests that the setting chooses the dialect without connection.</summary>
	[Test]
	public void TreatAs_Dialect()
	{
		OdbcProvider p = new();
		Assert.That(p.TreatAs, Is.EqualTo("auto"));
		Assert.That(p.Dialect, Is.Null);
		Assert.That(p.Guest, Is.Null);

		p.TreatAs = "MariaDB";
		Assert.That(p.Dialect, Is.EqualTo("mariadb"));
		Assert.That(p.Guest, Is.InstanceOf<MariaDbProvider>());
		Assert.That(p.Language, Is.SameAs(MariaDbLanguage.Instance));

		p.TreatAs = "nosuchprovider";
		Assert.That(p.Dialect, Is.Null);
		Assert.That(p.Guest, Is.Null);
		Assert.That(p.Language, Is.InstanceOf<OdbcLanguage>());

		p.TreatAs = "odbc";
		Assert.That(p.Dialect, Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: guest                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that opening recognizes the server and that the guest supplies catalog, language and interpreter.</summary>
	[Test]
	public async Task Open_GuestTakesOver()
	{
		await using OdbcProvider p = await _OpenAsync();

		Assert.That(p.Guest, Is.InstanceOf<MySqlBaseProvider>());
		MySqlBaseProvider g = (MySqlBaseProvider) p.Guest!;

		Assert.That(g.Features, Is.Not.Null);
		Assert.That(p.GuestProduct, Does.StartWith(g.Features!.ProductName + " "));
		Assert.That(p.Catalog, Is.InstanceOf<MySqlBaseCatalog>());
		Assert.That(p.Catalog.Provider, Is.SameAs(g));
		Assert.That(p.Language, Is.SameAs(g.Descriptor.Language));
		Assert.That(p.CreateInterpreter(), Is.InstanceOf<MySqlBaseInterpreter>());
	}


	/// <summary>Tests that the guest passes connection, state, identity, cloning and transactions to the host.</summary>
	[Test]
	public async Task Guest_Delegates()
	{
		await using OdbcProvider p = await _OpenAsync();
		IDbProvider g = p.Guest!;

		Assert.That(((IDbGuestProvider) g).HostProvider, Is.SameAs(p));
		Assert.That(g.Connection, Is.SameAs(p.Connection));
		Assert.That(g.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(g.Id, Is.EqualTo(p.Id));
		Assert.That(g.ConnectionString, Is.EqualTo(p.ConnectionString));
		Assert.That(g.Clone(), Is.InstanceOf<OdbcProvider>());

		List<DbTransactionChange> changes = [];
		g.TransactionChanged += (s, e) => changes.Add(e.Change);
		await g.BeginTransactionAsync();
		Assert.That(p.Transaction, Is.Not.Null);
		Assert.That(g.Transaction, Is.SameAs(p.Transaction));
		await p.RollbackAsync();
		Assert.That(g.Transaction, Is.Null);
		Assert.That(changes, Is.EqualTo(new[] { DbTransactionChange.BEGUN, DbTransactionChange.ROLLED_BACK }));

		await using(System.Data.Common.DbConnection cn = await g.OpenConnectionAsync())
		{
			Assert.That(cn, Is.InstanceOf<IDbConnectionCapabilities>());
		}
	}


	/// <summary>Tests that the catalog of the guest loads over ODBC and is released when the host is closed.</summary>
	[Test]
	public async Task Guest_Catalog()
	{
		await using OdbcProvider p = await _OpenAsync();
		ICatalog first = p.Catalog;

		Assert.That(first.Items.Select(m => m.Kind), Is.EqualTo(new[] { CatalogKind.Server, CatalogKind.Folder, CatalogKind.Folder }), "The server, Users and Roles.");
		IReadOnlyList<ICatalogItem> children = await first.Items[0].GetChildrenAsync();
		Assert.That(children.OfType<MySqlBaseDatabaseItem>(), Is.Not.Empty);
		CatalogFolder users = first.Items.OfType<CatalogFolder>().Single(m => m.ContentKind == CatalogKind.User);
		Assert.That(await users.GetChildrenAsync(), Is.Not.Empty);

		List<DbProviderState> states = [];
		p.Guest!.StateChanged += (s, e) => states.Add(e.NewState);
		await p.CloseAsync();
		Assert.That(states, Does.Contain(DbProviderState.CLOSED));
		Assert.That(p.Guest, Is.Not.Null);

		await p.OpenAsync();
		Assert.That(p.Catalog, Is.Not.SameAs(first));
		Assert.That(p.Catalog, Is.InstanceOf<MySqlBaseCatalog>());
	}


	/// <summary>Tests that the interpreter of the guest executes statements over ODBC.</summary>
	[Test]
	public async Task Guest_Interpreter()
	{
		await using OdbcProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();

		List<object?> values = [];
		await foreach(SqlResult i in ip.ExecuteAsync("SELECT 41 + 1 AS x"))
		{
			Assert.That(i, Is.Not.InstanceOf<SqlError>());
			if(i is SqlResultSet set) { await foreach(object?[] r in set.Rows) { values.Add(r[0]); } }
		}
		Assert.That(values.Select(Convert.ToInt32), Is.EqualTo(new[] { 42 }));
	}


	/// <summary>Tests that the recognized dialect is kept, so a clone has the guest before it is opened, and that the generic
	///          setting keeps the provider on its own.</summary>
	[Test]
	public async Task Dialect_Remembered()
	{
		int changed = 0;
		string key;

		await using(OdbcProvider p = await _OpenAsync())
		{
			key = p.Guest!.Descriptor.Key;

			OdbcProvider c = (OdbcProvider) p.Clone();
			c.GuestChanged += (s, e) => changed++;
			Assert.That(c.Dialect, Is.EqualTo(key));
			Assert.That(c.Guest, Is.Not.Null);
			Assert.That(c.Language, Is.SameAs(c.Guest!.Descriptor.Language));
			Assert.That(changed, Is.EqualTo(1));

			c.TreatAs = OdbcProvider.TREAT_AS_GENERIC;
			Assert.That(c.Guest, Is.Null);
			Assert.That(changed, Is.EqualTo(2));
			await c.DisposeAsync();
		}

		await using OdbcProvider q = await _OpenAsync(OdbcProvider.TREAT_AS_GENERIC);
		Assert.That(q.Guest, Is.Null);
		Assert.That(q.Catalog, Is.InstanceOf<OdbcCatalog>());
		Assert.That(q.CreateInterpreter(), Is.InstanceOf<OdbcInterpreter>());
	}


	/// <summary>Tests that SQLite libraries older than 3.37 are not recognized, because the provider needs newer features.</summary>
	[Test]
	public void Sqlite_MinimumVersion()
	{
		Assert.That(SqliteRecognizer.IsSupported("3.45.1"), Is.True);
		Assert.That(SqliteRecognizer.IsSupported("3.37.0"), Is.True);
		Assert.That(SqliteRecognizer.IsSupported("3.36.0"), Is.False);
		Assert.That(SqliteRecognizer.IsSupported("3.8.10.2"), Is.False);
		Assert.That(SqliteRecognizer.IsSupported("x"), Is.False);
	}


	/// <summary>Tests SQLite as guest over the SQLite ODBC driver: recognition, databases of the connection, catalog with
	///          parameters of Microsoft.Data.Sqlite, language without <c>RETURNING</c> and table changes; ignored without the driver.</summary>
	[Test]
	public async Task Sqlite_Guest()
	{
		string? driver = OdbcProvider.GetDriverNames().FirstOrDefault(m => m.Equals("SQLite3", StringComparison.OrdinalIgnoreCase) ||
																			 m.StartsWith("SQLite3 ODBC", StringComparison.OrdinalIgnoreCase));
		if(driver is null) { Assert.Ignore("The SQLite3 ODBC driver is not installed."); }

		string file = Path.Combine(Path.GetTempPath(), "rqoon_test_" + Guid.NewGuid().ToString("N")[..12] + ".db");
		try
		{
			await using(OdbcProvider p = new() { EnhancedConnectionString = "Driver={" + driver + "};Database=" + file })
			{
				await p.OpenAsync();
				Assert.That(p.Guest, Is.InstanceOf<SqliteProvider>());
				Assert.That(p.GuestProduct, Does.StartWith("SQLite 3."));
				Assert.That(p.Language.SupportsReturning, Is.False);

				ISqlInterpreter ip = p.CreateInterpreter();
				await foreach(SqlResult i in ip.ExecuteAsync("CREATE TABLE p (id INTEGER PRIMARY KEY AUTOINCREMENT, code TEXT NOT NULL UNIQUE); CREATE TABLE c (id INTEGER PRIMARY KEY, pid INT REFERENCES p (id)); " +
															  "CREATE VIEW v AS SELECT id FROM p; INSERT INTO p (code) VALUES ('a')"))
				{
					Assert.That(i, Is.Not.InstanceOf<SqlError>());
				}

				Assert.That(p.Catalog, Is.InstanceOf<SqliteCatalog>());
				SqliteDatabaseItem main = p.Catalog.Items.OfType<SqliteDatabaseItem>().Single();
				Assert.That(main.Name, Is.EqualTo("main"));
				Assert.That(Path.GetFullPath(main.File!), Is.EqualTo(Path.GetFullPath(file)));
				Assert.That((await main.GetPropertiesAsync()).Single(m => m.Key == "file").Value, Is.EqualTo(main.File));

				ITableItem c = (ITableItem) (await p.Catalog.FindAsync("c", CatalogKind.Table))!;
				Assert.That((await c.GetColumnsAsync()).Single(m => m.Name == "pid").ReferencedTable, Is.EqualTo("p"));
				Assert.That(await p.Catalog.FindAsync("v", CatalogKind.View), Is.Not.Null);

				SqlRun run = new("SELECT * FROM p");
				await run.CollectAsync(ip.ExecuteAsync(run.Script));
				SqlTable table = run.Results.OfType<SqlTable>().Single();
				SqlEditTarget target = await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
				Assert.That(target.IsEditable && target.CanInsert, Is.True, target.RestrictionText);

				SqlTableChanges changes = new(target);
				SqlEditRow added = changes.AddRow();
				changes.SetValue(added, 1, "b");
				run = new(changes.GetScript(ip.Language));
				await run.CollectAsync(ip.ApplyChangesAsync(changes));
				Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
				Assert.That(changes.HasChanges, Is.False);
				Assert.That(Convert.ToInt64(changes.Rows[1][0]), Is.EqualTo(2), "The key of the inserted row is read back without RETURNING.");
			}
		}
		finally
		{
			if(File.Exists(file)) { File.Delete(file); }
		}
	}
}
