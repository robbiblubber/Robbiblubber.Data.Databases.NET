namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data;
using System.Data.Common;
using System.Globalization;

using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Spellbook;



/// <summary>This class tests the ODBC provider, its language and its connections.</summary>
/// <remarks>The tests that need a database run only if the environment variable <c>RQOON_TEST_ODBC</c> holds an ODBC connection
///          string, for example <c>Driver={MariaDB Unicode};Server=localhost;Database=test;UID=rqoon;PWD=…</c> or
///          <c>DSN=test</c>; otherwise they are ignored. The user needs the right to create tables. Each test works in a table of
///          its own, which is dropped afterwards. The cancel test needs a DBMS with <c>SLEEP()</c> (MySQL, MariaDB) or
///          <c>pg_sleep()</c> (PostgreSQL).</remarks>
[NonParallelizable]
public class OdbcTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ODBC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if the test needs none.</summary>
	private OdbcProvider? _Provider = null;

	/// <summary>Table of the test.</summary>
	private string _Table = string.Empty;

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
		return _OdbcCommand._Rewrite(text, names.ToHashSet(StringComparer.OrdinalIgnoreCase), OdbcLanguage.Default, order);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test database and creates the table of the test, or ignores the test if no database is
	///          configured.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<OdbcProvider> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the ODBC connection string of a test database."); }

		_Provider = new() { EnhancedConnectionString = cs!, TreatAs = OdbcProvider.TREAT_AS_GENERIC };
		await _Provider.OpenAsync();

		_Table = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		await _ExecuteAsync(_Provider, "CREATE TABLE " + _Table + " (id integer NOT NULL PRIMARY KEY, name varchar(50))");
		return _Provider;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new OdbcProviderDescriptor());
	}


	/// <summary>Gives the test a profile file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + Guid.NewGuid().ToString("N")[..12] + ".profiles");
		_OdbcProfile._FileName = _ProfileFile;
		_OdbcProfile._Reset();
	}


	/// <summary>Drops the table of the test, closes the provider and deletes the profile file.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		try
		{
			if(_Provider is not null)
			{
				if(_Provider.Transaction is not null) { await _Provider.RollbackAsync(); }
				if((_Table.Length > 0) && (_Provider.State == DbProviderState.OPEN)) { await _ExecuteAsync(_Provider, "DROP TABLE " + _Table); }
				await _Provider.DisposeAsync();
			}
		}
		finally
		{
			_Provider = null;
			_Table = string.Empty;
			_OdbcProfile._FileName = null;
			_OdbcProfile._Reset();
			if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the connection string built from the settings.</summary>
	[Test]
	public void ConnectionString_FromSettings()
	{
		OdbcProvider p = new() { DataSource = "sales", Username = "alex", Password = "se;cret", Attributes = ["Database = shop", "invalid", ""] };

		string cs = p.ConnectionString;
		Assert.That(cs, Does.Contain("Dsn=sales").IgnoreCase);
		Assert.That(cs, Does.Contain("Database=shop").IgnoreCase);
		Assert.That(cs, Does.Contain("UID=alex").IgnoreCase);
		Assert.That(cs, Does.Contain("{se;cret}").Or.Contain("\"se;cret\""));
		Assert.That(cs, Does.Not.Contain("invalid"));

		p.DataSource = string.Empty;
		p.Driver = "PostgreSQL Unicode";
		Assert.That(p.ConnectionString, Does.Contain("Driver={PostgreSQL Unicode}").IgnoreCase);
	}


	/// <summary>Tests that a connection without data source and driver throws.</summary>
	[Test]
	public void ConnectionString_NoSource()
	{
		OdbcProvider p = new() { Attributes = ["Server=localhost"] };
		Assert.Throws<InvalidOperationException>(() => _ = p.ConnectionString);

		p.Attributes = ["FILEDSN=c:\\data\\sales.dsn"];
		Assert.That(p.ConnectionString, Does.Contain("FILEDSN").IgnoreCase);
	}


	/// <summary>Tests that the settings survive saving and loading, without the password.</summary>
	[Test]
	public void SaveLoad_Settings()
	{
		OdbcProvider p = new() { Name = "Test", DataSource = "sales", Driver = "SQLite3", Attributes = ["Database=shop"], Username = "alex",
								 Password = "secret", Timeout = 30, CommandTimeout = 60 };

		DdnElement e = Ddn.Create();
		p.Save(e);

		OdbcProvider q = (OdbcProvider) DbProviders.Load(e);
		Assert.That(q.DataSource, Is.EqualTo("sales"));
		Assert.That(q.Driver, Is.Empty);
		Assert.That(q.Attributes, Is.EqualTo(new[] { "Database=shop" }));
		Assert.That(q.Username, Is.EqualTo("alex"));
		Assert.That(q.Password, Is.Empty);
		Assert.That(q.Timeout, Is.EqualTo(30));
		Assert.That(q.CommandTimeout, Is.EqualTo(60));
	}


	/// <summary>Tests that a password in braces is removed from the enhanced connection string when it is saved.</summary>
	[Test]
	public void SaveLoad_EnhancedSecret()
	{
		OdbcProvider p = new() { EnhancedConnectionString = "Driver={SQLite3};Database=a.db;PWD={se;cret}" };

		DdnElement e = Ddn.Create();
		p.Save(e);

		OdbcProvider q = (OdbcProvider) DbProviders.Load(e);
		Assert.That(q.EnhancedConnectionString, Does.Contain("SQLite3").And.Not.Contain("se;cret"));
	}


	/// <summary>Tests that the data source and driver settings have suggestions and that reading them does not throw.</summary>
	[Test]
	public void Settings_Choices()
	{
		DbProviderSetting ds = new OdbcProviderDescriptor().Settings.Single(m => m.Name == nameof(OdbcProvider.DataSource));
		DbProviderSetting dr = new OdbcProviderDescriptor().Settings.Single(m => m.Name == nameof(OdbcProvider.Driver));

		Assert.That(ds.Editor, Is.EqualTo(DbSettingEditor.CHOICE));
		Assert.That(ds.Choices, Is.EqualTo(nameof(OdbcProvider.GetDataSourceNames)));
		Assert.That(dr.Choices, Is.EqualTo(nameof(OdbcProvider.GetDriverNames)));
		Assert.DoesNotThrow(() => ds.GetChoices());
		Assert.That(dr.GetChoices(), Is.EquivalentTo(OdbcProvider.GetDriverNames()));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: language                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the language without and with a profile.</summary>
	[Test]
	public void Language_Profile()
	{
		Assert.That(OdbcLanguage.Default.QuoteIdentifier("order"), Is.EqualTo("\"order\""));
		Assert.That(OdbcLanguage.Default.Keywords, Does.Contain("SQLSTATE"));
		Assert.That(OdbcLanguage.Default.DefaultBindPrefixes, Is.EqualTo(":"));

		OdbcLanguage access = new("[", "]", ["COUNTER", "MEMO"]);
		Assert.That(access.QuoteIdentifier("my table"), Is.EqualTo("[my table]"));
		Assert.That(access.DataTypes, Does.Contain("MEMO"));
		Assert.That(access.Tokenize("[a b]").Single().Kind, Is.EqualTo(SqlTokenKind.QUOTED_IDENTIFIER));
		Assert.That(access.Tokenize("\"a b\"").Single().Kind, Is.EqualTo(SqlTokenKind.QUOTED_IDENTIFIER));
	}


	/// <summary>Tests that a provider without profile uses the default quotes, and that the profile file is read.</summary>
	[Test]
	public void Language_FromFile()
	{
		OdbcProvider p = new();
		Assert.That(p.Language.QuoteIdentifier("a b"), Is.EqualTo("\"a b\""));
		Assert.That(p.DbmsName, Is.Null);

		DdnElement doc = Ddn.Create();
		DdnElement e = doc.Element("c1");
		e.Set("id", p.Id);
		e.Set("dbms", "Test DB");
		e.Set("quoteprefix", "`");
		e.Set("quotesuffix", "`");
		e.Set("types", "TINYTEXT|YEAR");
		doc.Save(_ProfileFile);
		_OdbcProfile._Reset();

		Assert.That(p.DbmsName, Is.EqualTo("Test DB"));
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
		OdbcProvider p = await _OpenAsync();

		Assert.That(p.DbmsName, Is.Not.Null.And.Not.Empty);
		Assert.That(p.DriverName, Is.Not.Null.And.Not.Empty);
		Assert.That(p.Language.DataTypes.Count, Is.GreaterThan(OdbcLanguage.Default.DataTypes.Count));
		Assert.That(File.Exists(_ProfileFile), Is.True);

		IDbProvider clone = p.Clone();
		Assert.That(((OdbcProvider) clone).DbmsName, Is.EqualTo(p.DbmsName));

		string name = p.DbmsName!;
		_OdbcProfile._Reset();
		Assert.That(p.DbmsName, Is.EqualTo(name));
	}


	/// <summary>Tests statements with bind variables and results.</summary>
	[Test]
	public async Task Execute_BindVariables()
	{
		OdbcProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();

		SqlRun run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("/set i = 7\n/set n = 'Seven'\nINSERT INTO " + _Table + " VALUES (:i, :n);\nSELECT name, id FROM " + _Table +
											   " WHERE id = :i AND name = :n"));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join(", ", run.Results.OfType<SqlError>().Select(m => m.Message)));

		object?[] row = run.Tables.Single().Rows[0];
		Assert.That(row[0], Is.EqualTo("Seven"));
		Assert.That(Convert.ToInt64(row[1], CultureInfo.InvariantCulture), Is.EqualTo(7));
	}


	/// <summary>Tests commands with named parameters on the connection of the provider.</summary>
	[Test]
	public async Task Command_NamedParameters()
	{
		OdbcProvider p = await _OpenAsync();

		await using(DbCommand cmd = p.Connection.CreateCommand())
		{
			cmd.CommandText = "INSERT INTO " + _Table + " (name, id) VALUES (@n, @i)";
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
			cmd.CommandText = "SELECT count(*) FROM " + _Table + " WHERE id >= :min AND name <> :x AND id >= :min";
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
		OdbcProvider p = await _OpenAsync();

		await p.BeginTransactionAsync();
		await _ExecuteAsync(p, "INSERT INTO " + _Table + " VALUES (1, 'a')");
		await p.RollbackAsync();
		Assert.That(Convert.ToInt64((await _ExecuteAsync(p, "SELECT count(*) FROM " + _Table)).Tables[0].Rows[0][0], CultureInfo.InvariantCulture), Is.EqualTo(0));

		await p.BeginTransactionAsync();
		await _ExecuteAsync(p, "INSERT INTO " + _Table + " VALUES (2, 'b')");
		await p.CommitAsync();
		Assert.That(Convert.ToInt64((await _ExecuteAsync(p, "SELECT count(*) FROM " + _Table)).Tables[0].Rows[0][0], CultureInfo.InvariantCulture), Is.EqualTo(1));
	}


	/// <summary>Tests that commands run asynchronously and a cancelled token ends a long statement.</summary>
	[Test]
	public async Task Command_AsyncCancel()
	{
		OdbcProvider p = await _OpenAsync();
		string dbms = (p.DbmsName ?? string.Empty).ToLowerInvariant();
		string sql = (dbms.Contains("postgres") ? "SELECT pg_sleep(10)" : ((dbms.Contains("mysql") || dbms.Contains("maria")) ? "SELECT SLEEP(10)" : string.Empty));
		if(sql.Length == 0) { Assert.Ignore("The DBMS " + p.DbmsName + " has no known sleep function."); }

		await using DbCommand cmd = p.Connection.CreateCommand();
		cmd.CommandText = sql;
		using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(500));

		DateTime start = DateTime.UtcNow;
		Task<object?> task = cmd.ExecuteScalarAsync(cts.Token);
		Assert.That(task.IsCompleted, Is.False);

		try { await task; } catch(Exception) {}
		Assert.That(DateTime.UtcNow - start, Is.LessThan(TimeSpan.FromSeconds(8)));
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: catalog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that versions as ODBC reports them lose their leading zeros.</summary>
	[Test]
	public void Catalog_FormatVersion()
	{
		Assert.That(OdbcServerItem._FormatVersion("10.11.000014"), Is.EqualTo("10.11.14"));
		Assert.That(OdbcServerItem._FormatVersion("16.00.0015"), Is.EqualTo("16.0.15"));
		Assert.That(OdbcServerItem._FormatVersion("3.45.1 beta"), Is.EqualTo("3.45.1 beta"));
	}


	/// <summary>Tests that the data source comes from the settings or from the connection string.</summary>
	[Test]
	public void Catalog_DataSource()
	{
		Assert.That(OdbcServerItem._GetDataSource(new OdbcProvider() { DataSource = " rqmaria " }), Is.EqualTo("rqmaria"));
		Assert.That(OdbcServerItem._GetDataSource(new OdbcProvider() { EnhancedConnectionString = "DSN={my dsn};UID=a" }), Is.EqualTo("my dsn"));
		Assert.That(OdbcServerItem._GetDataSource(new OdbcProvider() { EnhancedConnectionString = "Driver={MariaDB Unicode};Server=localhost" }), Is.Null);
	}


	/// <summary>Tests the names of unique indexes that are taken as primary keys.</summary>
	[Test]
	public void Catalog_PrimaryKeyName()
	{
		Assert.That(new[] { "PRIMARY", "t1_pkey", "PK_t1", "PK__t1__3213E83F", "PrimaryKey" }.All(OdbcTableItem._IsPrimaryKeyName), Is.True);
		Assert.That(new[] { "u1", "t1_name_key", "ix_pk", "sqlite_autoindex_t1_1" }.Any(OdbcTableItem._IsPrimaryKeyName), Is.False);
	}


	/// <summary>Tests the data types and defaults built from rows of the collection <c>Columns</c>.</summary>
	[Test]
	public void Catalog_DataTypeAndDefault()
	{
		DataTable t = new();
		t.Columns.Add("TYPE_NAME", typeof(string));
		t.Columns.Add("DATA_TYPE", typeof(short));
		t.Columns.Add("COLUMN_SIZE", typeof(int));
		t.Columns.Add("DECIMAL_DIGITS", typeof(short));
		t.Columns.Add("COLUMN_DEF", typeof(string));

		DataRow varchar = t.Rows.Add("varchar", (short) 12, 20, DBNull.Value, "'x'");
		DataRow numeric = t.Rows.Add("NUMERIC", (short) 2, 10, (short) 2, "NULL");
		DataRow integer = t.Rows.Add("int4", (short) 4, 10, (short) 0, DBNull.Value);
		DataRow text = t.Rows.Add("text", (short) -9, int.MaxValue, DBNull.Value, DBNull.Value);

		Assert.That(OdbcColumnItem._GetDataType(varchar), Is.EqualTo("varchar(20)"));
		Assert.That(OdbcColumnItem._GetDataType(numeric), Is.EqualTo("NUMERIC(10,2)"));
		Assert.That(OdbcColumnItem._GetDataType(integer), Is.EqualTo("int4"));
		Assert.That(OdbcColumnItem._GetDataType(text), Is.EqualTo("text"));

		Assert.That(OdbcColumnItem._GetDefault(varchar), Is.EqualTo("'x'"));
		Assert.That(OdbcColumnItem._GetDefault(numeric), Is.Null);
		Assert.That(OdbcColumnItem._GetDefault(integer), Is.Null);
	}


	/// <summary>Tests that the source table is taken from simple queries on one table only (fallback of
	///          <see cref="SqlInterpreter"/> for drivers without base tables).</summary>
	[Test]
	public void EditTarget_Source()
	{
		ISqlLanguage lang = OdbcLanguage.Default;

		var s = _SourceProbe._Get(lang, "SELECT * FROM t1")!.Value;
		Assert.That(s.Table, Is.EqualTo(new[] { "t1" }));
		Assert.That(s.Columns, Is.Null);

		s = _SourceProbe._Get(lang, "select a, x.b AS c, \"D e\" from s.\"T 2\" x where a in (select 1 from y) order by a;")!.Value;
		Assert.That(s.Table, Is.EqualTo(new[] { "s", "T 2" }));
		Assert.That(s.Columns, Is.EqualTo(new[] { "a", "b", "D e" }));

		Assert.That(_SourceProbe._Get(lang, "SELECT a + 1 FROM t1"), Is.Null, "No column of the table.");
		Assert.That(_SourceProbe._Get(lang, "SELECT count(*) FROM t1"), Is.Null);
		Assert.That(_SourceProbe._Get(lang, "SELECT a, MAX(b) FROM t1"), Is.Null);
		s = _SourceProbe._Get(lang, "SELECT id, UPPER(s) AS u, a + (b * 2) c, s FROM t1")!.Value;
		Assert.That(s.Columns, Is.EqualTo(new[] { "id", null, null, "s" }));
		Assert.That(_SourceProbe._Get(lang, "SELECT DISTINCT a FROM t1"), Is.Null);
		Assert.That(_SourceProbe._Get(lang, "SELECT * FROM t1, t2"), Is.Null);
		Assert.That(_SourceProbe._Get(lang, "SELECT * FROM t1 JOIN t2 ON t1.id = t2.id"), Is.Null);
		Assert.That(_SourceProbe._Get(lang, "SELECT a FROM t1 GROUP BY a"), Is.Null);
		Assert.That(_SourceProbe._Get(lang, "SELECT a FROM t1 UNION SELECT a FROM t2"), Is.Null);
		Assert.That(_SourceProbe._Get(lang, "UPDATE t1 SET a = 1"), Is.Null);
	}


	/// <summary>Tests that messages of class 01 are warnings and others information.</summary>
	[Test]
	public void Messages_Severity()
	{
		Assert.That(OdbcInterpreter._GetSeverity("01000"), Is.EqualTo(SqlMessageSeverity.WARNING));
		Assert.That(OdbcInterpreter._GetSeverity("00000"), Is.EqualTo(SqlMessageSeverity.INFO));
		Assert.That(OdbcInterpreter._GetSeverity(null), Is.EqualTo(SqlMessageSeverity.INFO));
	}


	/// <summary>Tests that the catalog shows the server, the table of the test with its columns and key, and that system
	///          containers load on demand.</summary>
	[Test]
	public async Task Catalog_Table()
	{
		OdbcProvider p = await _OpenAsync();

		ICatalogItem server = p.Catalog.Items.Single();
		Assert.That(server, Is.InstanceOf<OdbcServerItem>());
		if(OdbcServerItem._GetDataSource(p) is string dsn) { Assert.That(server.Name, Is.EqualTo(dsn)); }
		Assert.That(server.Kind, Is.EqualTo(CatalogKind.Server));

		SqlCatalogCache cache = new(p.Catalog);
		await cache.LoadAsync();
		Assert.That((await cache.GetContainersAsync()).Where(m => m.Flags.HasFlag(CatalogItemFlag.SYSTEM)).All(m => m.Flags.HasFlag(CatalogItemFlag.ON_DEMAND)), Is.True);

		OdbcTableItem t = (OdbcTableItem) (await cache.FindObjectAsync([_Table]))!;
		Assert.That(t.Kind, Is.EqualTo(CatalogKind.Table));
		Assert.That(t.IsUpdatable, Is.True);
		Assert.That(t.QualifiedName, Does.EndWith(_Table));

		IReadOnlyList<IColumnItem> cols = await t.GetColumnsAsync();
		Assert.That(cols.Select(m => m.Name.ToLowerInvariant()), Is.EqualTo(new[] { "id", "name" }));
		Assert.That(cols[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY) && cols[0].Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(cols[1].Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.False);
		Assert.That(cols[1].DataType, Does.Contain("50"));
		Assert.That((await t.GetKeyColumnsAsync()).Select(m => m.ToLowerInvariant()), Is.EqualTo(new[] { "id" }));

		string definition = (await t.GetDefinitionAsync())!;
		Assert.That(definition, Does.StartWith("CREATE TABLE " + t.QualifiedName));
		Assert.That(definition, Does.Contain("PRIMARY KEY"));
	}


	/// <summary>Tests views and indexes: a view is not updatable, a unique index is listed and marks its column.</summary>
	[Test]
	public async Task Catalog_ViewAndIndex()
	{
		OdbcProvider p = await _OpenAsync();
		string view = _Table + "_v";
		await _ExecuteAsync(p, "CREATE UNIQUE INDEX " + _Table + "_ux ON " + _Table + " (name)");
		await _ExecuteAsync(p, "CREATE VIEW " + view + " AS SELECT id, name FROM " + _Table);
		try
		{
			p.Catalog.Invalidate();
			SqlCatalogCache cache = new(p.Catalog);

			OdbcTableItem v = (OdbcTableItem) (await cache.FindObjectAsync([view]))!;
			Assert.That(v.Kind, Is.EqualTo(CatalogKind.View));
			Assert.That(v.IsUpdatable, Is.False);
			Assert.That((await v.GetColumnsAsync()).Count, Is.EqualTo(2));
			Assert.That(await v.GetDefinitionAsync(), Does.StartWith("--"));

			OdbcTableItem t = (OdbcTableItem) (await cache.FindObjectAsync([_Table]))!;
			ICatalogItem indexes = (await t.GetChildrenAsync()).Single(m => m.Kind == CatalogKind.Folder && m.Name == "Indexes");
			OdbcIndexItem ux = (await indexes.GetChildrenAsync()).OfType<OdbcIndexItem>().Single(m => m.Name.Equals(_Table + "_ux", StringComparison.OrdinalIgnoreCase));
			Assert.That(ux.IsUnique, Is.True);
			Assert.That(ux.Columns.Select(m => m.ToLowerInvariant()), Is.EqualTo(new[] { "name" }));
			Assert.That((await t.GetColumnsAsync())[1].Flags.HasFlag(CatalogItemFlag.UNIQUE), Is.True);
			Assert.That(await t.GetDefinitionAsync(), Does.Contain("CREATE UNIQUE INDEX"));
		}
		finally { await _ExecuteAsync(p, "DROP VIEW " + view); }
	}


	/// <summary>Tests that results of the table are editable with the key from the catalog and that changes are written.</summary>
	[Test]
	public async Task Catalog_EditTarget()
	{
		OdbcProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "INSERT INTO " + _Table + " (id, name) VALUES (1, 'a')");

		ISqlInterpreter interpreter = p.CreateInterpreter();
		SqlCatalogCache cache = new(p.Catalog);
		SqlTable table = (await _ExecuteAsync(p, "SELECT id, name FROM " + _Table)).Results.OfType<SqlTable>().Single();
		SqlEditTarget target = await interpreter.GetEditTargetAsync(table, cache);
		Assert.That(target.IsEditable && target.CanInsert && target.CanDelete, Is.True);
		Assert.That(target.Columns[0].IsKey, Is.True);

		SqlTableChanges c = new(target);
		c.SetValue(c.Rows[0], 1, "b");
		SqlRun run = new(c.GetScript(interpreter.Language));
		await run.CollectAsync(interpreter.ApplyChangesAsync(c));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);

		SqlTable check = (await _ExecuteAsync(p, "SELECT name FROM " + _Table + " WHERE id = 1")).Results.OfType<SqlTable>().Single();
		Assert.That(check.Rows[0][0], Is.EqualTo("b"));
	}


	/// <summary>Tests that notices of PostgreSQL arrive as messages of the statement.</summary>
	[Test]
	public async Task Messages_Notice()
	{
		OdbcProvider p = await _OpenAsync();
		if(p.DbmsName?.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase) != true) { Assert.Ignore("Only PostgreSQL sends notices for this test."); }

		SqlRun run = await _ExecuteAsync(p, "DROP TABLE IF EXISTS " + _Table + "_none");
		SqlMessage msg = run.Results.OfType<SqlMessage>().Single(m => m.Text.Contains(_Table + "_none"));
		Assert.That(msg.Severity, Is.EqualTo(SqlMessageSeverity.INFO));
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SourceProbe                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class makes the source analysis of <see cref="SqlInterpreter"/> testable.</summary>
	private sealed class _SourceProbe: SqlInterpreter
	{
		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="provider">Provider.</param>
		private _SourceProbe(IDbProvider provider): base(provider)
		{}


		/// <summary>Gets the source of a simple query on one table.</summary>
		/// <param name="language">Language.</param>
		/// <param name="text">Text of the statement.</param>
		/// <returns>Returns the table and the base columns, NULL if the statement is no such query.</returns>
		internal static (IReadOnlyList<string> Table, IReadOnlyList<string?>? Columns)? _Get(ISqlLanguage language, string text)
		{
			return _GetSource(language, text);
		}
	}
}
