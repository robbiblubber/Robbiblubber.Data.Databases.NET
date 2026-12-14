namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using Robbiblubber.Data.Databases.Remote;
using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Data.Remote.Messages;
using Robbiblubber.Spellbook;



/// <summary>This class tests the JDBC provider, its language, its connections and its generic catalog.</summary>
/// <remarks>The tests that need a database run against a SQLite file through the Java host (<c>rqhost.jar</c>, copied to the
///          output by the provider project). They need Java 21 or later on the path; otherwise they are ignored. The host serves
///          SQLite without configuration.</remarks>
[NonParallelizable]
public class JdbcTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if Java can be started, NULL until it has been checked.</summary>
	private static bool? _JavaAvailable = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if the test needs none.</summary>
	private JdbcProvider? _Provider = null;

	/// <summary>Database file of the test.</summary>
	private string _DatabaseFile = string.Empty;

	/// <summary>Profile file of the test.</summary>
	private string _ProfileFile = string.Empty;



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


	/// <summary>Rewrites a command text with named parameters.</summary>
	/// <param name="text">Text.</param>
	/// <param name="order">Receives the names in the order of the markers.</param>
	/// <param name="names">Parameter names.</param>
	/// <returns>Returns the rewritten text.</returns>
	private static string _Rewrite(string text, out List<string> order, params string[] names)
	{
		order = [];
		return _RemoteConnection._Rewrite(text, names.ToHashSet(StringComparer.OrdinalIgnoreCase), RemoteLanguage.Default, order);
	}


	/// <summary>Ignores the test if Java or the host is not available.</summary>
	private static void _RequireJava()
	{
		if(!File.Exists(JdbcProvider.DefaultHostJar)) { Assert.Ignore("rqhost.jar is not in the output directory: " + JdbcProvider.DefaultHostJar); }

		if(_JavaAvailable is null)
		{
			try
			{
				using Process p = Process.Start(new ProcessStartInfo("java", "-version") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false })!;
				p.WaitForExit(20000);
				_JavaAvailable = (p.HasExited && (p.ExitCode == 0));
			}
			catch(Exception) { _JavaAvailable = false; }
		}
		if(_JavaAvailable != true) { Assert.Ignore("Java is not on the path."); }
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

	/// <summary>Opens a provider for a new SQLite database, or ignores the test if Java is not available.</summary>
	/// <param name="treatAs">Value of <see cref="RemoteProviderBase.TreatAs"/>.</param>
	/// <returns>Returns the provider.</returns>
	private async Task<JdbcProvider> _OpenAsync(string treatAs = RemoteProviderBase.TREAT_AS_GENERIC)
	{
		_RequireJava();

		_Provider = new() { Url = "jdbc:sqlite:" + _DatabaseFile.Replace('\\', '/'), TreatAs = treatAs };
		await _Provider.OpenAsync();
		return _Provider;
	}


	/// <summary>Opens a provider and creates a customer and an order table with keys, an index and a view.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<JdbcProvider> _OpenWithSchemaAsync()
	{
		JdbcProvider p = await _OpenAsync();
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
		DbProviders.Register(new JdbcProviderDescriptor());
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
	// test methods: parameters                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that named parameters become positional markers in the order of their references.</summary>
	[Test]
	public void Rewrite_Order()
	{
		string text = _Rewrite("SELECT * FROM t WHERE a = :b AND c = @a OR d = ?b", out List<string> order, "a", "b");

		Assert.That(text, Is.EqualTo("SELECT * FROM t WHERE a = ? AND c = ? OR d = ?"));
		Assert.That(order, Is.EqualTo(new[] { "b", "a", "b" }));
	}


	/// <summary>Tests that references in strings, comments and quoted identifiers and names that are no parameter are kept.</summary>
	[Test]
	public void Rewrite_KeepsOthers()
	{
		string text = _Rewrite("SELECT ':a', \"@a\", @total -- :a\nFROM t /* @a */ WHERE x = $a", out List<string> order, "a");

		Assert.That(text, Is.EqualTo("SELECT ':a', \"@a\", @total -- :a\nFROM t /* @a */ WHERE x = ?"));
		Assert.That(order, Is.EqualTo(new[] { "a" }));
	}


	/// <summary>Tests that a text without references is not changed.</summary>
	[Test]
	public void Rewrite_Positional()
	{
		string text = _Rewrite("INSERT INTO t VALUES (?, ?)", out List<string> order, "p0", "p1");

		Assert.That(text, Is.EqualTo("INSERT INTO t VALUES (?, ?)"));
		Assert.That(order, Is.Empty);
	}


	/// <summary>Tests that the connection rewrites a request before it is sent: text and parameters in marker order.</summary>
	[Test]
	public void Rewrite_Request()
	{
		JdbcProvider p = new() { Url = "jdbc:sqlite::memory:" };
		_RemoteConnection cn = new("Endpoint=http://localhost:1/;Target=x", () => p.Language, 0, 0);

		ExecMessage exec = new()
		{
			Sql = "UPDATE t SET a = @a WHERE b = :b AND c = :a",
			Parameters = [new("a", RemoteType.Of(RemoteTypeKind.INT32), 1), new(":b", RemoteType.Of(RemoteTypeKind.STRING), "x")]
		};
		cn._PrepareExecForTest(exec);
		Assert.That(exec.Sql, Is.EqualTo("UPDATE t SET a = ? WHERE b = ? AND c = ?"));
		Assert.That(exec.Parameters.Select(m => m.Value), Is.EqualTo(new object[] { 1, "x", 1 }));

		ExecMessage plain = new() { Sql = "SELECT 1", Parameters = [new(null, RemoteType.Of(RemoteTypeKind.INT32), 1)] };
		cn._PrepareExecForTest(plain);
		Assert.That(plain.Sql, Is.EqualTo("SELECT 1"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the subprotocol of JDBC URLs.</summary>
	[Test]
	public void Subprotocol()
	{
		Assert.That(JdbcProvider._GetSubprotocol("jdbc:postgresql://db/shop"), Is.EqualTo("postgresql"));
		Assert.That(JdbcProvider._GetSubprotocol(" JDBC:SQLite:C:/x.db"), Is.EqualTo("sqlite"));
		Assert.That(JdbcProvider._GetSubprotocol("jdbc:derby:memory:x;create=true"), Is.EqualTo("derby"));
		Assert.That(JdbcProvider._GetSubprotocol("Server=x"), Is.Null);
	}


	/// <summary>Tests the connection string built from the settings.</summary>
	[Test]
	public void ConnectionString_FromSettings()
	{
		string config = Path.Combine(Path.GetTempPath(), "my host", "rqhost.config");
		JdbcProvider p = new()
		{
			Url = " jdbc:postgresql://db/shop ", Username = "alex", Password = "se;cret", Java = "/opt/java 21/bin/java", JavaOptions = "-Xmx256m \"-Dx=a b\"",
			HostJar = "/opt/rq/rqhost.jar", HostConfig = config
		};

		RemoteConnectionStringBuilder b = new(p.ConnectionString);
		Assert.That(b.Command, Is.EqualTo("/opt/java 21/bin/java"));
		Assert.That(b.Target, Is.EqualTo("jdbc:postgresql://db/shop"));
		Assert.That(b.UserId, Is.EqualTo("alex"));
		Assert.That(b.Password, Is.EqualTo("se;cret"));
		Assert.That(b.GetArgumentList(), Is.EqualTo(new[] { "-Xmx256m", "-Dx=a b", "-jar", Path.GetFullPath("/opt/rq/rqhost.jar"), "--stdio", "--config", config }));
	}


	/// <summary>Tests the defaults of the host: the delivered jar and no configuration unless one is next to the options
	///          file.</summary>
	[Test]
	public void ConnectionString_Defaults()
	{
		JdbcProvider p = new() { Url = "jdbc:sqlite:x.db" };

		Assert.That(p._GetHostJar(), Is.EqualTo(Path.GetFullPath(JdbcProvider.DefaultHostJar)));
		Assert.That(Path.GetFileName(JdbcProvider.DefaultHostJar), Is.EqualTo("rqhost.jar"));

		string own = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DbOptionsStore.FileName))!, JdbcProvider.HOST_CONFIG);
		Assert.That(p._GetHostConfig(), Is.EqualTo(File.Exists(own) ? Path.GetFullPath(own) : null));
		Assert.That(new RemoteConnectionStringBuilder(p.ConnectionString).Command, Is.EqualTo("java"));
	}


	/// <summary>Tests that a provider without URL cannot build a connection string.</summary>
	[Test]
	public void ConnectionString_NoUrl()
	{
		JdbcProvider p = new();
		Assert.That(() => p.ConnectionString, Throws.InstanceOf<InvalidOperationException>());
	}


	/// <summary>Tests that settings are saved and loaded, and the password only with secrets.</summary>
	[Test]
	public void SaveLoad_Settings()
	{
		JdbcProvider p = new() { Url = "jdbc:sqlite:a.db", Username = "u", Password = "pw", TreatAs = "generic", Timeout = 9, CommandTimeout = 7, HostConfig = "c.config" };
		DdnElement doc = Ddn.Create();
		p.Save(doc);

		JdbcProvider q = new();
		q.Load(doc);
		Assert.That((q.Url, q.Username, q.TreatAs, q.Timeout, q.CommandTimeout, q.HostConfig), Is.EqualTo(("jdbc:sqlite:a.db", "u", "generic", 9, 7, "c.config")));
		Assert.That(q.Password, Is.Empty);
	}


	/// <summary>Tests the choices of <see cref="RemoteProviderBase.TreatAs"/>.</summary>
	[Test]
	public void Settings_Choices()
	{
		IReadOnlyList<string> choices = RemoteProviderBase.GetTreatAsChoices();
		Assert.That(choices.Take(2), Is.EqualTo(new[] { "auto", "generic" }));

		JdbcProvider p = new() { TreatAs = "generic" };
		Assert.That(p.Dialect, Is.Null);
		p.TreatAs = "nosuchprovider";
		Assert.That(p.Dialect, Is.Null);
		p.TreatAs = JdbcProviderDescriptor.KEY;
		Assert.That(p.Dialect, Is.Null);
	}


	/// <summary>Tests the sign-in errors.</summary>
	[Test]
	public void AuthenticationError()
	{
		JdbcProvider p = new() { TreatAs = "generic" };

		Assert.That(p.IsAuthenticationError(new RemoteDbException(new ErrorMessage() { Class = RemoteErrorClass.AUTH, Text = "denied" })), Is.True);
		Assert.That(p.IsAuthenticationError(new RemoteDbException(new ErrorMessage() { Class = RemoteErrorClass.DATABASE, Text = "x", SqlState = "28P01" })), Is.True);
		Assert.That(p.IsAuthenticationError(new RemoteDbException(new ErrorMessage() { Class = RemoteErrorClass.DATABASE, Text = "x", SqlState = "42000" })), Is.False);
	}


	/// <summary>Tests the severity of notices.</summary>
	[Test]
	public void Messages_Severity()
	{
		Assert.That(RemoteInterpreter._GetSeverity(new(new NoticeMessage() { Severity = RemoteNoticeSeverity.WARNING, Text = "w" })), Is.EqualTo(SqlMessageSeverity.WARNING));
		Assert.That(RemoteInterpreter._GetSeverity(new(new NoticeMessage() { Severity = RemoteNoticeSeverity.INFO, Text = "w", SqlState = "01000" })), Is.EqualTo(SqlMessageSeverity.WARNING));
		Assert.That(RemoteInterpreter._GetSeverity(new(new NoticeMessage() { Severity = RemoteNoticeSeverity.INFO, Text = "i" })), Is.EqualTo(SqlMessageSeverity.INFO));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: language                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the language without and with a profile.</summary>
	[Test]
	public void Language_Profile()
	{
		Assert.That(RemoteLanguage.Default.QuoteIdentifier("order"), Is.EqualTo("\"order\""));
		Assert.That(RemoteLanguage.Default.DefaultBindPrefixes, Is.EqualTo(":"));

		RemoteLanguage mysql = new("`", "`", ["TINYTEXT"]);
		Assert.That(mysql.QuoteIdentifier("my table"), Is.EqualTo("`my table`"));
		Assert.That(mysql.DataTypes, Does.Contain("TINYTEXT"));
		Assert.That(mysql.Tokenize("`a b`").Single().Kind, Is.EqualTo(SqlTokenKind.QUOTED_IDENTIFIER));
		Assert.That(mysql.Tokenize("\"a b\"").Single().Kind, Is.EqualTo(SqlTokenKind.QUOTED_IDENTIFIER));
	}


	/// <summary>Tests that a provider without profile uses the default quotes, and that the profile file is read.</summary>
	[Test]
	public void Language_FromFile()
	{
		JdbcProvider p = new();
		Assert.That(p.Language.QuoteIdentifier("a b"), Is.EqualTo("\"a b\""));
		Assert.That(p.DbmsName, Is.Null);

		DdnElement doc = Ddn.Create();
		DdnElement e = doc.Element("c1");
		e.Set("id", p.Id);
		e.Set("dbms", "Test DB");
		e.Set("driver", "test");
		e.Set("quoteprefix", "`");
		e.Set("quotesuffix", "`");
		e.Set("types", "TINYTEXT|YEAR");
		doc.Save(_ProfileFile);
		_RemoteProfile._Reset();

		Assert.That(p.DbmsName, Is.EqualTo("Test DB"));
		Assert.That(p.DriverName, Is.EqualTo("test"));
		Assert.That(p.Language.QuoteIdentifier("a b"), Is.EqualTo("`a b`"));
		Assert.That(p.Language.DataTypes, Does.Contain("YEAR"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: database                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that opening reads the profile, which is saved and shared with clones.</summary>
	[Test]
	public async Task Open_Profile()
	{
		JdbcProvider p = await _OpenAsync();

		Assert.That(p.DbmsName, Is.EqualTo("SQLite"));
		Assert.That(p.DbmsVersion, Is.Not.Null.And.Not.Empty);
		Assert.That(p.DriverName, Is.EqualTo("sqlite"));
		Assert.That(p.Language.DataTypes.Count, Is.GreaterThan(RemoteLanguage.Default.DataTypes.Count));
		Assert.That(File.Exists(_ProfileFile), Is.True);
		Assert.That(p.Connection, Is.InstanceOf<IDbConnectionCapabilities>().And.InstanceOf<IDbConnectionMessages>());

		IDbProvider clone = p.Clone();
		Assert.That(((JdbcProvider) clone).DbmsName, Is.EqualTo("SQLite"));

		_RemoteProfile._Reset();
		Assert.That(p.DbmsName, Is.EqualTo("SQLite"));
	}


	/// <summary>Tests that the connections of a provider share one host process, which ends with the last connection.</summary>
	[Test]
	public async Task Host_Shared()
	{
		JdbcProvider p = await _OpenAsync();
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


	/// <summary>Tests that provider instances with the same settings share the host process (embedded databases such as Derby
	///          can only be opened by one process).</summary>
	[Test]
	public async Task Host_SharedByProviders()
	{
		JdbcProvider p = await _OpenAsync();
		int? pid = p._CurrentHost?._Transport.ProcessId;

		await using(JdbcProvider q = new() { Url = p.Url, TreatAs = p.TreatAs })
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
		_Provider = new() { Url = "jdbc:sqlite:x.db", Java = "rqoon-no-such-java", Timeout = 5 };

		Exception? ex = null;
		try { await _Provider.OpenAsync(); }
		catch(Exception e) { ex = e; }

		Assert.That(ex, Is.Not.Null);
		Assert.That(ex!.Message, Does.Contain("rqoon-no-such-java"));
		Assert.That(_Provider.State, Is.EqualTo(DbProviderState.CLOSED));
	}


	/// <summary>Tests that an error of the host, such as a missing driver, contains the reason.</summary>
	[Test]
	public async Task Host_UnknownDriver()
	{
		_RequireJava();
		_Provider = new() { Url = "jdbc:nosuchdb://x", TreatAs = "generic" };

		Exception? ex = null;
		try { await _Provider.OpenAsync(); }
		catch(Exception e) { ex = e; }

		Assert.That(ex, Is.InstanceOf<DbException>());
		Assert.That(ex!.Message, Does.Contain("No driver accepts the connection string."));
		Assert.That(ex.Message, Does.Contain("\"nosuchdb\""));
		Assert.That(ex.Message, Does.Contain(Path.Combine(Path.GetDirectoryName(JdbcProvider.DefaultHostJar)!, "drivers")));
	}


	/// <summary>Tests statements with bind variables and results.</summary>
	[Test]
	public async Task Execute_BindVariables()
	{
		JdbcProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id INTEGER NOT NULL PRIMARY KEY, name VARCHAR(50))");
		ISqlInterpreter ip = p.CreateInterpreter();

		SqlRun run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("/set i = 7\n/set n = 'Seven'\nINSERT INTO t VALUES (:i, :n);\nSELECT name, id FROM t WHERE id = :i AND name = :n"));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join(", ", run.Results.OfType<SqlError>().Select(m => m.Message)));

		object?[] row = run.Tables.Single().Rows[0];
		Assert.That(row[0], Is.EqualTo("Seven"));
		Assert.That(Convert.ToInt64(row[1], CultureInfo.InvariantCulture), Is.EqualTo(7));
	}


	/// <summary>Tests commands with named parameters on the connection of the provider.</summary>
	[Test]
	public async Task Command_NamedParameters()
	{
		JdbcProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id INTEGER NOT NULL PRIMARY KEY, name VARCHAR(50))");

		await using(DbCommand cmd = p.Connection.CreateCommand())
		{
			cmd.CommandText = "INSERT INTO t (name, id) VALUES (@n, @i)";
			DbParameter i = cmd.CreateParameter();
			i.ParameterName = "@i";
			cmd.Parameters.Add(i);
			DbParameter n = cmd.CreateParameter();
			n.ParameterName = "@n";
			cmd.Parameters.Add(n);

			for(int k = 1; k <= 3; k++)
			{
				i.Value = k;
				n.Value = "Name " + k;
				Assert.That(await cmd.ExecuteNonQueryAsync(), Is.EqualTo(1));
			}
		}

		await using(DbCommand cmd = p.Connection.CreateCommand())
		{
			cmd.CommandText = "SELECT count(*) FROM t WHERE id >= :min AND name <> :x AND id >= :min";
			DbParameter min = cmd.CreateParameter();
			min.ParameterName = "min";
			min.Value = 2;
			cmd.Parameters.Add(min);
			DbParameter x = cmd.CreateParameter();
			x.ParameterName = ":x";
			x.Value = "nobody";
			cmd.Parameters.Add(x);

			Assert.That(Convert.ToInt64(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture), Is.EqualTo(2));
		}
	}


	/// <summary>Tests that transactions are committed and rolled back.</summary>
	[Test]
	public async Task Transaction_CommitRollback()
	{
		JdbcProvider p = await _OpenAsync();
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
		JdbcProvider p = await _OpenAsync();

		SqlRun run = new(string.Empty);
		await run.CollectAsync(p.CreateInterpreter().ExecuteAsync("SELECT * FROM no_such_table"));
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("no_such_table"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: catalog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that versions lose their leading zeros.</summary>
	[Test]
	public void Catalog_FormatVersion()
	{
		Assert.That(RemoteServerItem._FormatVersion("03.045.0001"), Is.EqualTo("3.45.1"));
		Assert.That(RemoteServerItem._FormatVersion("16.4 (Debian)"), Is.EqualTo("16.4 (Debian)"));
	}


	/// <summary>Tests the server item, the folders and the tables and views.</summary>
	[Test]
	public async Task Catalog_Structure()
	{
		JdbcProvider p = await _OpenWithSchemaAsync();

		RemoteServerItem server = (RemoteServerItem) p.Catalog.Items.Single();
		Assert.That(server.Name, Does.StartWith("SQLite "));
		IReadOnlyList<CatalogProperty> props = await server.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "driver").Value, Is.EqualTo("sqlite"));
		Assert.That(props.Single(m => m.Key == "target").Value, Is.EqualTo(p.Url));

		IReadOnlyList<ICatalogItem> folders = await server.GetChildrenAsync();
		Assert.That(folders.Select(m => m.Name), Is.EqualTo(new[] { "Tables", "Views", "Procedures", "Functions" }));
		IReadOnlyList<ICatalogItem> tables = await folders[0].GetChildrenAsync();
		Assert.That(tables.Where(m => !m.Flags.HasFlag(CatalogItemFlag.SYSTEM)).Select(m => m.Name), Is.EqualTo(new[] { "customer", "purchase" }));
		Assert.That(tables.Single(m => m.Name == "sqlite_schema").Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True, "SQLite reports its own tables as system tables.");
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
		JdbcProvider p = await _OpenWithSchemaAsync();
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
		JdbcProvider p = await _OpenWithSchemaAsync();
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


	/// <summary>Tests that results of a table are editable with the key from the catalog and that changes are written.</summary>
	[Test]
	public async Task Catalog_EditTarget()
	{
		JdbcProvider p = await _OpenWithSchemaAsync();
		await _ExecuteAsync(p, "INSERT INTO customer (id, name) VALUES (1, 'a')");

		ISqlInterpreter interpreter = p.CreateInterpreter();
		SqlCatalogCache cache = new(p.Catalog);
		SqlTable table = (await _ExecuteAsync(p, "SELECT id, name FROM customer")).Results.OfType<SqlTable>().Single();
		SqlEditTarget target = await interpreter.GetEditTargetAsync(table, cache);
		Assert.That(target.IsEditable && target.CanInsert && target.CanDelete, Is.True);
		Assert.That(target.Columns[0].IsKey, Is.True);

		SqlTableChanges c = new(target);
		c.SetValue(c.Rows[0], 1, "b");
		SqlRun run = new(c.GetScript(interpreter.Language));
		await run.CollectAsync(interpreter.ApplyChangesAsync(c));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);

		SqlTable check = (await _ExecuteAsync(p, "SELECT name FROM customer WHERE id = 1")).Results.OfType<SqlTable>().Single();
		Assert.That(check.Rows[0][0], Is.EqualTo("b"));
	}
}
