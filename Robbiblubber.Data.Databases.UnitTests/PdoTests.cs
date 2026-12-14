namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using Robbiblubber.Data.Databases.Remote;
using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Data.Remote.Messages;
using Robbiblubber.Spellbook;



/// <summary>This class tests the PDO provider, its connections and the generic catalog with the metadata of the PHP host.</summary>
/// <remarks>The tests that need a database run against a SQLite file through the PHP host (<c>rqhost-php</c>, copied to the
///          output by the provider project). They need PHP 8.2 or later with pdo_sqlite on the path; otherwise they are ignored.
///          The host serves SQLite without configuration.</remarks>
[NonParallelizable]
public class PdoTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if PHP can be started, NULL until it has been checked.</summary>
	private static bool? _PhpAvailable = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if the test needs none.</summary>
	private PdoProvider? _Provider = null;

	/// <summary>Database file of the test.</summary>
	private string _DatabaseFile = string.Empty;

	/// <summary>Profile file of the test.</summary>
	private string _ProfileFile = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Ignores the test if PHP with pdo_sqlite or the host is not available.</summary>
	internal static void _RequirePhp()
	{
		if(!File.Exists(PdoProvider.DefaultHostScript)) { Assert.Ignore("The PHP host is not in the output directory: " + PdoProvider.DefaultHostScript); }

		if(_PhpAvailable is null)
		{
			try
			{
				using Process p = Process.Start(new ProcessStartInfo("php", "-r \"exit(in_array('sqlite', PDO::getAvailableDrivers()) ? 0 : 1);\"")
												{ RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false })!;
				p.WaitForExit(20000);
				_PhpAvailable = (p.HasExited && (p.ExitCode == 0));
			}
			catch(Exception) { _PhpAvailable = false; }
		}
		if(_PhpAvailable != true) { Assert.Ignore("PHP with pdo_sqlite is not on the path."); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(IDbProvider provider, string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(provider.CreateInterpreter().ExecuteAsync(script));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Finds a child by name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		return (await item.GetChildrenAsync()).Single(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for a new SQLite database, or ignores the test if PHP is not available.</summary>
	/// <param name="treatAs">Value of <see cref="RemoteProviderBase.TreatAs"/>.</param>
	/// <returns>Returns the provider.</returns>
	private async Task<PdoProvider> _OpenAsync(string treatAs = RemoteProviderBase.TREAT_AS_GENERIC)
	{
		_RequirePhp();

		_Provider = new() { Dsn = "sqlite:" + _DatabaseFile.Replace('\\', '/'), TreatAs = treatAs };
		await _Provider.OpenAsync();
		return _Provider;
	}


	/// <summary>Opens a provider and creates a customer and an order table with keys, an index and a view.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<PdoProvider> _OpenWithSchemaAsync()
	{
		PdoProvider p = await _OpenAsync();
		await _ExecuteAsync(p, """
			CREATE TABLE customer (id INTEGER NOT NULL PRIMARY KEY, name VARCHAR(50) NOT NULL, code TEXT DEFAULT 'x');
			CREATE UNIQUE INDEX customer_name ON customer (name);
			CREATE TABLE purchase (id INTEGER NOT NULL, pos INTEGER NOT NULL, customer_id INTEGER, amount DECIMAL(10,2),
								   PRIMARY KEY (id, pos), CONSTRAINT fk_customer FOREIGN KEY (customer_id) REFERENCES customer (id) ON DELETE CASCADE);
			CREATE INDEX purchase_amount ON purchase (amount DESC);
			CREATE VIEW v_customer AS SELECT id, name FROM customer
			""");
		p.Catalog.Invalidate();
		return p;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PdoProviderDescriptor());
	}


	/// <summary>Gives the test a profile file and a database file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		string id = Guid.NewGuid().ToString("N")[..12];
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + id + ".profiles");
		_DatabaseFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + id + ".db");
		_RemoteProfile._FileName = _ProfileFile;
		_RemoteProfile._Reset();
	}


	/// <summary>Closes the provider and deletes the files of the test.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		try
		{
			if(_Provider is not null)
			{
				if(_Provider.Transaction is not null) { await _Provider.RollbackAsync(); }
				await _Provider.DisposeAsync();
			}
		}
		finally
		{
			_Provider = null;
			_RemoteProfile._FileName = null;
			_RemoteProfile._Reset();
			if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
			try { if(File.Exists(_DatabaseFile)) { File.Delete(_DatabaseFile); } }
			catch(IOException) {}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the driver prefix of DSNs.</summary>
	[Test]
	public void Prefix()
	{
		Assert.That(PdoProvider._GetPrefix("pgsql:host=db;dbname=shop"), Is.EqualTo("pgsql"));
		Assert.That(PdoProvider._GetPrefix(" SQLite:C:/x.db"), Is.EqualTo("sqlite"));
		Assert.That(PdoProvider._GetPrefix("sqlite::memory:"), Is.EqualTo("sqlite"));
		Assert.That(PdoProvider._GetPrefix("Server=x"), Is.Null);
		Assert.That(PdoProvider._GetPrefix("a b:c"), Is.Null);
		Assert.That(PdoProvider._GetPrefix(":x"), Is.Null);
	}


	/// <summary>Tests the connection string built from the settings.</summary>
	[Test]
	public void ConnectionString_FromSettings()
	{
		string config = Path.Combine(Path.GetTempPath(), "my host", "rqhost.config");
		PdoProvider p = new()
		{
			Dsn = " pgsql:host=db;dbname=shop ", Username = "alex", Password = "se;cret", Php = "/opt/php 8/bin/php", PhpOptions = "-d \"error_log=a b\"",
			HostScript = "/opt/rq/rqhost.php", HostConfig = config
		};

		RemoteConnectionStringBuilder b = new(p.ConnectionString);
		Assert.That(b.Command, Is.EqualTo("/opt/php 8/bin/php"));
		Assert.That(b.Target, Is.EqualTo("pgsql:host=db;dbname=shop"));
		Assert.That(b.UserId, Is.EqualTo("alex"));
		Assert.That(b.Password, Is.EqualTo("se;cret"));
		Assert.That(b.GetArgumentList(), Is.EqualTo(new[] { "-d", "error_log=a b", Path.GetFullPath("/opt/rq/rqhost.php"), "--stdio", "--config", config }));
	}


	/// <summary>Tests the defaults of the host: the delivered script and no configuration unless one is next to the options
	///          file.</summary>
	[Test]
	public void ConnectionString_Defaults()
	{
		PdoProvider p = new() { Dsn = "sqlite:x.db" };

		Assert.That(p._GetHostScript(), Is.EqualTo(Path.GetFullPath(PdoProvider.DefaultHostScript)));
		Assert.That(PdoProvider.DefaultHostScript, Does.EndWith(Path.Combine("rqhost-php", "rqhost.php")));

		string own = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DbOptionsStore.FileName))!, PdoProvider.HOST_CONFIG);
		Assert.That(p._GetHostConfig(), Is.EqualTo(File.Exists(own) ? Path.GetFullPath(own) : null));
		Assert.That(new RemoteConnectionStringBuilder(p.ConnectionString).Command, Is.EqualTo("php"));
	}


	/// <summary>Tests that a provider without DSN cannot build a connection string.</summary>
	[Test]
	public void ConnectionString_NoDsn()
	{
		PdoProvider p = new();
		Assert.That(() => p.ConnectionString, Throws.InstanceOf<InvalidOperationException>());
	}


	/// <summary>Tests that settings are saved and loaded, and the password only with secrets.</summary>
	[Test]
	public void SaveLoad_Settings()
	{
		PdoProvider p = new() { Dsn = "sqlite:a.db", Username = "u", Password = "pw", TreatAs = "generic", Timeout = 9, CommandTimeout = 7, HostConfig = "c.config" };
		DdnElement doc = Ddn.Create();
		p.Save(doc);

		PdoProvider q = new();
		q.Load(doc);
		Assert.That((q.Dsn, q.Username, q.TreatAs, q.Timeout, q.CommandTimeout, q.HostConfig), Is.EqualTo(("sqlite:a.db", "u", "generic", 9, 7, "c.config")));
		Assert.That(q.Password, Is.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: database                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that opening reads the profile, which is saved and shared with clones.</summary>
	[Test]
	public async Task Open_Profile()
	{
		PdoProvider p = await _OpenAsync();

		Assert.That(p.DbmsName, Is.EqualTo("SQLite"));
		Assert.That(p.DbmsVersion, Is.Not.Null.And.Not.Empty);
		Assert.That(p.DriverName, Is.EqualTo("sqlite"));
		Assert.That(p.Language.DataTypes.Count, Is.GreaterThan(RemoteLanguage.Default.DataTypes.Count));
		Assert.That(File.Exists(_ProfileFile), Is.True);
		Assert.That(p.Connection, Is.InstanceOf<IDbConnectionCapabilities>().And.InstanceOf<IDbConnectionMessages>());

		IDbProvider clone = p.Clone();
		Assert.That(((PdoProvider) clone).DbmsName, Is.EqualTo("SQLite"));

		_RemoteProfile._Reset();
		Assert.That(p.DbmsName, Is.EqualTo("SQLite"));
	}


	/// <summary>Tests that the connections of a provider share one host process, which ends with the last connection.</summary>
	[Test]
	public async Task Host_Shared()
	{
		PdoProvider p = await _OpenAsync();
		int? pid = p._CurrentHost?._Transport.ProcessId;
		Assert.That(pid, Is.Not.Null);

		await using(DbConnection cn = await p.OpenConnectionAsync())
		{
			Assert.That(p._CurrentHost?._Transport.ProcessId, Is.EqualTo(pid));
			Assert.That(((RemoteConnection) cn).SessionId, Is.Not.EqualTo(((RemoteConnection) p.Connection).SessionId));
		}
		Assert.That(p._CurrentHost!._IsBroken, Is.False);

		_RemoteHost host = p._CurrentHost!;
		await p.CloseAsync();
		Assert.That(host._Acquire(), Is.False, "The host ends with the last connection.");

		await p.OpenAsync();
		Assert.That(p._CurrentHost, Is.Not.SameAs(host));
		Assert.That(p._CurrentHost!._Transport.ProcessId, Is.Not.EqualTo(pid));
	}


	/// <summary>Tests that provider instances with the same settings share the host process.</summary>
	[Test]
	public async Task Host_SharedByProviders()
	{
		PdoProvider p = await _OpenAsync();
		int? pid = p._CurrentHost?._Transport.ProcessId;

		await using(PdoProvider q = new() { Dsn = p.Dsn, TreatAs = p.TreatAs })
		{
			await q.OpenAsync();
			Assert.That(q._CurrentHost, Is.SameAs(p._CurrentHost));
			Assert.That(q._CurrentHost?._Transport.ProcessId, Is.EqualTo(pid));
		}
		Assert.That(p._CurrentHost!._IsBroken, Is.False, "The host stays while a provider uses it.");

		using DbCommand cmd = p.Connection.CreateCommand();
		cmd.CommandText = "SELECT 1";
		Assert.That(Convert.ToInt64(await cmd.ExecuteScalarAsync()), Is.EqualTo(1));
	}


	/// <summary>Tests that a host that cannot be started fails with a message.</summary>
	[Test]
	public async Task Host_StartFailure()
	{
		_Provider = new() { Dsn = "sqlite:x.db", Php = "rqoon-no-such-php", Timeout = 5 };

		Exception? ex = null;
		try { await _Provider.OpenAsync(); }
		catch(Exception e) { ex = e; }

		Assert.That(ex, Is.Not.Null);
		Assert.That(ex!.Message, Does.Contain("rqoon-no-such-php"));
		Assert.That(_Provider.State, Is.EqualTo(DbProviderState.CLOSED));
	}


	/// <summary>Tests that an error of the host, such as a missing driver, contains the reason.</summary>
	[Test]
	public async Task Host_UnknownDriver()
	{
		_RequirePhp();
		_Provider = new() { Dsn = "nosuchdb:x", TreatAs = "generic" };

		Exception? ex = null;
		try { await _Provider.OpenAsync(); }
		catch(Exception e) { ex = e; }

		Assert.That(ex, Is.InstanceOf<DbException>());
		Assert.That(ex!.Message, Does.Contain("No driver accepts the connection string."));
		Assert.That(ex.Message, Does.Contain("\"nosuchdb\""));
		Assert.That(ex.Message, Does.Contain("pdo_nosuchdb"));
	}


	/// <summary>Tests statements with bind variables and results.</summary>
	[Test]
	public async Task Execute_BindVariables()
	{
		PdoProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id INTEGER NOT NULL PRIMARY KEY, name VARCHAR(50))");
		ISqlInterpreter ip = p.CreateInterpreter();

		SqlRun run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("/set i = 7\n/set n = 'Seven'\nINSERT INTO t VALUES (:i, :n);\nSELECT name, id FROM t WHERE id = :i AND name = :n"));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join(", ", run.Results.OfType<SqlError>().Select(m => m.Message)));

		object?[] row = run.Tables.Single().Rows[0];
		Assert.That(row[0], Is.EqualTo("Seven"));
		Assert.That(Convert.ToInt64(row[1], CultureInfo.InvariantCulture), Is.EqualTo(7));
	}


	/// <summary>Tests that transactions are committed and rolled back.</summary>
	[Test]
	public async Task Transaction_CommitRollback()
	{
		PdoProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id INTEGER NOT NULL PRIMARY KEY, name VARCHAR(50))");

		await p.BeginTransactionAsync();
		await _ExecuteAsync(p, "INSERT INTO t VALUES (1, 'a')");
		await p.RollbackAsync();
		Assert.That(Convert.ToInt64((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], CultureInfo.InvariantCulture), Is.EqualTo(0));

		await p.BeginTransactionAsync();
		await _ExecuteAsync(p, "INSERT INTO t VALUES (2, 'b')");
		await p.CommitAsync();
		Assert.That(Convert.ToInt64((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], CultureInfo.InvariantCulture), Is.EqualTo(1));
	}


	/// <summary>Tests that errors of statements arrive as errors of the run with the text of the database.</summary>
	[Test]
	public async Task Execute_Error()
	{
		PdoProvider p = await _OpenAsync();

		SqlRun run = new(string.Empty);
		await run.CollectAsync(p.CreateInterpreter().ExecuteAsync("SELECT * FROM no_such_table"));
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("no_such_table"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: catalog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the server item, the folders and the tables and views.</summary>
	[Test]
	public async Task Catalog_Structure()
	{
		PdoProvider p = await _OpenWithSchemaAsync();

		RemoteServerItem server = (RemoteServerItem) p.Catalog.Items.Single();
		Assert.That(server.Name, Does.StartWith("SQLite "));
		IReadOnlyList<CatalogProperty> props = await server.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "driver").Value, Is.EqualTo("sqlite"));
		Assert.That(props.Single(m => m.Key == "target").Value, Is.EqualTo(p.Dsn));

		IReadOnlyList<ICatalogItem> folders = await server.GetChildrenAsync();
		Assert.That(folders.Select(m => m.Name), Is.EqualTo(new[] { "Tables", "Views", "Procedures", "Functions" }));
		IReadOnlyList<ICatalogItem> tables = await folders[0].GetChildrenAsync();
		Assert.That(tables.Where(m => !m.Flags.HasFlag(CatalogItemFlag.SYSTEM)).Select(m => m.Name), Is.EqualTo(new[] { "customer", "purchase" }));
		Assert.That((await folders[1].GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "v_customer" }));

		SqlCatalogCache cache = new(p.Catalog);
		RemoteTableItem t = (RemoteTableItem) (await cache.FindObjectAsync(["purchase"]))!;
		Assert.That(t.Kind, Is.EqualTo(CatalogKind.Table));
		Assert.That(t.IsUpdatable, Is.True);
		Assert.That(t.Query, Is.EqualTo("SELECT * FROM purchase"));
		Assert.That((await t.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "Columns", "Constraints", "Indexes", "Referenced by" }));

		RemoteTableItem v = (RemoteTableItem) (await cache.FindObjectAsync(["v_customer"]))!;
		Assert.That(v.Kind, Is.EqualTo(CatalogKind.View));
		Assert.That(v.IsUpdatable, Is.False);
		Assert.That(v.HasForeignKeys, Is.False);
		Assert.That((await v.GetColumnsAsync()).Select(m => m.Name), Is.EqualTo(new[] { "id", "name" }));
		Assert.That(await v.GetDefinitionAsync(), Does.StartWith("--"));
	}


	/// <summary>Tests columns: types, flags, defaults and references.</summary>
	[Test]
	public async Task Catalog_Columns()
	{
		PdoProvider p = await _OpenWithSchemaAsync();
		SqlCatalogCache cache = new(p.Catalog);

		RemoteTableItem customer = (RemoteTableItem) (await cache.FindObjectAsync(["customer"]))!;
		IReadOnlyList<IColumnItem> cc = await customer.GetColumnsAsync();
		Assert.That(cc.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "code" }));
		Assert.That(cc[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY), Is.True);
		Assert.That(cc[1].Flags.HasFlag(CatalogItemFlag.NOT_NULL) && cc[1].Flags.HasFlag(CatalogItemFlag.UNIQUE), Is.True);
		Assert.That(cc[1].DataType, Does.Contain("50"));
		Assert.That(cc[2].Default, Is.EqualTo("'x'"));
		Assert.That(customer.HasForeignKeys, Is.False);

		RemoteTableItem purchase = (RemoteTableItem) (await cache.FindObjectAsync(["purchase"]))!;
		Assert.That(purchase.HasForeignKeys, Is.Null, "Unknown before the keys have been read.");
		IReadOnlyList<IColumnItem> pc = await purchase.GetColumnsAsync();
		Assert.That(pc.Where(m => m.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)).Select(m => m.Name), Is.EqualTo(new[] { "id", "pos" }));
		Assert.That(pc[2].Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);
		Assert.That((pc[2].ReferencedTable, pc[2].ReferencedColumn), Is.EqualTo(("customer", "id")));
		Assert.That(pc[3].DataType, Does.StartWith("DECIMAL"));
		Assert.That(purchase.HasForeignKeys, Is.True);
		Assert.That(await purchase.GetKeyColumnsAsync(), Is.EqualTo(new[] { "id", "pos" }));
		Assert.That((await pc[2].GetPropertiesAsync()).Single(m => m.Key == "references").Value, Is.EqualTo("customer (id)"));
	}


	/// <summary>Tests constraints, indexes, references and the definition of a table.</summary>
	[Test]
	public async Task Catalog_KeysAndIndexes()
	{
		PdoProvider p = await _OpenWithSchemaAsync();
		SqlCatalogCache cache = new(p.Catalog);

		RemoteTableItem purchase = (RemoteTableItem) (await cache.FindObjectAsync(["purchase"]))!;
		List<IConstraintItem> cons = (await (await _ChildAsync(purchase, "Constraints")).GetChildrenAsync()).Cast<IConstraintItem>().ToList();
		Assert.That(cons.Select(m => m.ConstraintType), Is.EqualTo(new[] { CatalogConstraintType.PRIMARY_KEY, CatalogConstraintType.FOREIGN_KEY }));
		Assert.That(cons[0].Columns, Is.EqualTo(new[] { "id", "pos" }));
		Assert.That(cons[1].Name, Is.EqualTo("fk_customer"));
		Assert.That(cons[1].IsNamed, Is.True);
		Assert.That((cons[1].ReferencedTable, cons[1].ReferencedColumns), Is.EqualTo(("customer", new[] { "id" })));
		Assert.That(((RemoteConstraintItem) cons[1]).OnDelete, Is.EqualTo("CASCADE"));
		Assert.That(await cons[1].GetDefinitionAsync(), Is.EqualTo("CONSTRAINT fk_customer FOREIGN KEY (customer_id) REFERENCES customer (id) ON DELETE CASCADE"));

		RemoteIndexItem amount = (await (await _ChildAsync(purchase, "Indexes")).GetChildrenAsync()).OfType<RemoteIndexItem>().Single(m => m.Name == "purchase_amount");
		Assert.That(amount.IsUnique, Is.False);
		Assert.That(amount.Columns, Is.EqualTo(new[] { "amount" }));

		string definition = (await purchase.GetDefinitionAsync())!;
		Assert.That(definition, Does.StartWith("CREATE TABLE purchase\n(\n    id INTEGER NOT NULL,"));
		Assert.That(definition, Does.Contain("    PRIMARY KEY (id, pos),\n    CONSTRAINT fk_customer FOREIGN KEY (customer_id) REFERENCES customer (id) ON DELETE CASCADE\n);"));
		Assert.That(definition, Does.Contain("CREATE INDEX purchase_amount ON purchase (amount"));

		RemoteTableItem customer = (RemoteTableItem) (await cache.FindObjectAsync(["customer"]))!;
		IReferenceItem by = (await (await _ChildAsync(customer, "Referenced by")).GetChildrenAsync()).Cast<IReferenceItem>().Single();
		Assert.That((by.Name, by.TargetKind, by.TargetQualifiedName), Is.EqualTo(("purchase", CatalogKind.Table, "purchase")));
		Assert.That(await by.GetTargetAsync(), Is.SameAs(purchase));

		RemoteIndexItem name = (await (await _ChildAsync(customer, "Indexes")).GetChildrenAsync()).OfType<RemoteIndexItem>().Single(m => m.Name == "customer_name");
		Assert.That(name.IsUnique && (!name.IsPrimaryKey), Is.True);
		Assert.That(await customer.GetDefinitionAsync(), Does.Contain("CREATE UNIQUE INDEX customer_name ON customer (name);"));
	}


	/// <summary>Tests that results are read-only, because PDO does not report the base columns of a result.</summary>
	[Test]
	public async Task Catalog_EditTarget()
	{
		PdoProvider p = await _OpenWithSchemaAsync();
		await _ExecuteAsync(p, "INSERT INTO customer (id, name) VALUES (1, 'a')");

		ISqlInterpreter interpreter = p.CreateInterpreter();
		SqlCatalogCache cache = new(p.Catalog);
		SqlTable table = (await _ExecuteAsync(p, "SELECT id, name FROM customer")).Results.OfType<SqlTable>().Single();
		Assert.That(table.Columns[0].BaseTableName, Is.EqualTo("customer"));
		Assert.That(table.Columns[0].BaseColumn, Is.Null);

		SqlEditTarget target = await interpreter.GetEditTargetAsync(table, cache);
		Assert.That(target.IsEditable || target.CanInsert || target.CanDelete, Is.False);
		Assert.That(target.Restriction, Is.EqualTo(SqlEditRestriction.EXPRESSION));
	}
}
