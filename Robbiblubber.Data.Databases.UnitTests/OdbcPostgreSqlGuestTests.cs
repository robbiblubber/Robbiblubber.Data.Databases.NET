namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests what the PostgreSQL provider needs to work over an ODBC connection, and the capabilities of
///          providers.</summary>
/// <remarks>The tests that need a database run only if the environment variable <c>RQOON_TEST_ODBC_POSTGRESQL</c> holds an ODBC
///          connection string of a PostgreSQL server with psqlODBC, for example
///          <c>Driver={PostgreSQL Unicode};Server=localhost;Database=postgres;UID=rqoon;PWD=…</c>; otherwise they are ignored. The
///          user needs the right to create schemas.</remarks>
[NonParallelizable]
public class OdbcPostgreSqlGuestTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ODBC_POSTGRESQL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Profile file of the test.</summary>
	private string _ProfileFile = string.Empty;

	/// <summary>Host of the test, NULL if the test needs none.</summary>
	private OdbcProvider? _Host = null;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers and the recognizer.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new OdbcProviderDescriptor());
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		DbRecognizers.Register(new PostgreSqlRecognizer());
	}


	/// <summary>Gives the test a profile file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + Guid.NewGuid().ToString("N")[..12] + ".profiles");
		_OdbcProfile._FileName = _ProfileFile;
		_OdbcProfile._Reset();
	}


	/// <summary>Drops the schema of the test, closes the host and deletes the profile file.</summary>
	[TearDown]
	public async Task TearDownTest()
	{
		if(_Host is not null)
		{
			try
			{
				if(_Host.Transaction is not null) { await _Host.RollbackAsync(); }
				if(_Schema.Length > 0) { await _ExecuteAsync(_Host, "DROP SCHEMA IF EXISTS " + _Schema + " CASCADE"); }
			}
			finally
			{
				await _Host.DisposeAsync();
				_Host = null;
				_Schema = string.Empty;
			}
		}
		_OdbcProfile._FileName = null;
		_OdbcProfile._Reset();
		if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the connection string of the test database, or ignores the test if none is configured.</summary>
	/// <returns>Returns the connection string.</returns>
	private static string _GetConnectionString()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the ODBC connection string of a PostgreSQL server."); }
		return cs!;
	}


	/// <summary>Opens a host for the test database with a new schema in the search path.</summary>
	/// <returns>Returns the guest.</returns>
	private async Task<PostgreSqlProvider> _OpenAsync()
	{
		string cs = _GetConnectionString();
		_Schema = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];

		_Host = new() { EnhancedConnectionString = cs };
		await _Host.OpenAsync();
		if(_Host.Guest is not PostgreSqlProvider rval)
		{
			string dbms = (_Host.DbmsName ?? string.Empty);
			await _Host.DisposeAsync();
			_Host = null;
			Assert.Ignore("The ODBC test database is no PostgreSQL server (" + dbms + ").");
			return null!;
		}

		await _ExecuteAsync(_Host, "CREATE SCHEMA " + _Schema + "; SET search_path TO " + _Schema);
		return rval;
	}


	/// <summary>Executes a script and fails the test on errors.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="sql">Script.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(IDbProvider provider, string sql)
	{
		SqlRun rval = new(sql);
		await rval.CollectAsync(provider.CreateInterpreter().ExecuteAsync(sql));
		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: without database                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the product read from the version of the server.</summary>
	[Test]
	public void Recognizer_Product()
	{
		Assert.That(PostgreSqlRecognizer.GetProduct("PostgreSQL 16.4 on x86_64-pc-linux-gnu, compiled by gcc", "160004"), Is.EqualTo("PostgreSQL 16.4"));
		Assert.That(PostgreSqlRecognizer.GetProduct("PostgreSQL 13.0", "130000"), Is.EqualTo("PostgreSQL 13.0"));
		Assert.That(PostgreSqlRecognizer.GetProduct("PostgreSQL 12.9 on x86_64", "120009"), Is.Null, "Older than the provider supports.");
		Assert.That(PostgreSqlRecognizer.GetProduct("PostgreSQL 8.0.2 on i686-pc-linux-gnu, Redshift 1.0.1", "80002"), Is.Null);
		Assert.That(PostgreSqlRecognizer.GetProduct("CockroachDB CCL v23.1.0", "130000"), Is.Null);
		Assert.That(PostgreSqlRecognizer.GetProduct(null, null), Is.Null);
	}


	/// <summary>Tests that the recognizer tells errors of the sign-in of psqlODBC, and that ODBC asks it.</summary>
	[Test]
	public void Recognizer_AuthenticationError()
	{
		IDbRecognizer r = new PostgreSqlRecognizer();
		Assert.That(r.IsAuthenticationError(new Exception("ERROR [08001] connection to server at \"localhost\" failed: FATAL:  password authentication failed for user \"rq\"")), Is.True);
		Assert.That(r.IsAuthenticationError(new Exception("ERROR [08001] connection to server failed: fe_sendauth: no password supplied")), Is.True);
		Assert.That(r.IsAuthenticationError(new Exception("ERROR [08001] connection to server at \"localhost\" failed: Connection refused")), Is.False);

		OdbcProvider p = new() { EnhancedConnectionString = "Driver={PostgreSQL Unicode};Server=x" };
		Exception wrong = new("FATAL:  password authentication failed for user \"rq\"");
		Assert.That(p.IsAuthenticationError(wrong), Is.True, "Without a remembered dialect, all recognizers are asked.");
		p.TreatAs = OdbcProvider.TREAT_AS_GENERIC;
		Assert.That(p.IsAuthenticationError(wrong), Is.False, "Generic ODBC knows only the SQL state 28000.");
		p.TreatAs = PostgreSqlProviderDescriptor.KEY;
		Assert.That(p.IsAuthenticationError(wrong), Is.True);
	}


	/// <summary>Tests the server messages read from a message of psqlODBC.</summary>
	[Test]
	public void Messages_Parse()
	{
		(SqlMessageSeverity Severity, string Text)[] m = PostgreSqlInterpreter._ParseMessages("NOTICE: hello 1;WARNING: careful\nDETAIL: det;INFO: inf").ToArray();
		Assert.That(m.Select(n => n.Severity), Is.EqualTo(new[] { SqlMessageSeverity.NOTICE, SqlMessageSeverity.WARNING, SqlMessageSeverity.INFO }));
		Assert.That(m[0].Text, Is.EqualTo("hello 1"));
		Assert.That(m[1].Text, Does.StartWith("careful").And.Contain("det"));
		Assert.That(m[2].Text, Is.EqualTo("inf"));
		Assert.That(PostgreSqlInterpreter._ParseMessages("a; b").Single(), Is.EqualTo((SqlMessageSeverity.INFO, "a; b")));
	}


	/// <summary>Tests the values that psqlODBC returns as text.</summary>
	[Test]
	public void Values_AsText()
	{
		Assert.That(_PostgreSqlValues._ParseArray("{1,\"a b\",NULL,\"NULL\",\"x\\\"y\",{2,3}}"), Is.EqualTo(new string?[] { "1", "a b", null, "NULL", "x\"y", "{2,3}" }));
		Assert.That(_PostgreSqlValues._ParseArray("{}"), Is.Empty);
		Assert.That(_PostgreSqlValues._ParseArray("[0:1]={5,6}"), Is.EqualTo(new[] { "5", "6" }));
		Assert.That(_PostgreSqlValues._ParseArray("abc"), Is.Null);

		Assert.That(PostgreSqlCatalog._Strings("{r,w}"), Is.EqualTo(new[] { "r", "w" }));
		Assert.That(PostgreSqlCatalog._Strings(new[] { 1, 2 }), Is.EqualTo(new[] { "1", "2" }));
		Assert.That(PostgreSqlCatalog._Strings(null), Is.Empty);
		Assert.That(new object?[] { "1", "t", "true", true, "0", "f", false, null }.Select(PostgreSqlCatalog._Bool),
					Is.EqualTo(new[] { true, true, true, true, false, false, false, false }));
	}


	/// <summary>Tests that UPDATE and DELETE with RETURNING are put into a common table expression without Npgsql.</summary>
	[Test]
	public void WrapReturning()
	{
		PostgreSqlInterpreter ip = (PostgreSqlInterpreter) new PostgreSqlProvider().CreateInterpreter();
		Assert.That(ip._WrapReturning("UPDATE t SET a = 1 WHERE ctid = :p RETURNING a;"), Is.EqualTo("WITH rqoon_returning AS (UPDATE t SET a = 1 WHERE ctid = :p RETURNING a) SELECT * FROM rqoon_returning"));
		Assert.That(ip._WrapReturning("delete from t returning *"), Does.StartWith("WITH rqoon_returning AS (delete"));
		Assert.That(ip._WrapReturning("UPDATE t SET a = (SELECT 'returning')"), Is.EqualTo("UPDATE t SET a = (SELECT 'returning')"));
		Assert.That(ip._WrapReturning("INSERT INTO t VALUES (1) RETURNING id"), Is.EqualTo("INSERT INTO t VALUES (1) RETURNING id"));
		Assert.That(ip._WrapReturning("SELECT 1"), Is.EqualTo("SELECT 1"));
	}


	/// <summary>Tests the capabilities of providers.</summary>
	[Test]
	public void Capabilities()
	{
		PostgreSqlProvider own = new();
		Assert.That(DbCapabilities.Supports(own, PostgreSqlCapabilities.COPY), Is.True);
		Assert.That(DbCapabilities.Supports(own, PostgreSqlCapabilities.NOTIFICATIONS), Is.True);
		Assert.That(DbCapabilities.Supports((IDbProvider?) null, "x"), Is.True);
		Assert.That(new OdbcProvider().Supports(PostgreSqlCapabilities.COPY), Is.True, "Without guest, ODBC knows no keys.");

		OdbcProvider host = new() { EnhancedConnectionString = "Driver={PostgreSQL Unicode};Server=x", TreatAs = PostgreSqlProviderDescriptor.KEY };
		PostgreSqlProvider guest = (PostgreSqlProvider) host.Guest!;
		foreach(string i in new[] { PostgreSqlCapabilities.COPY, PostgreSqlCapabilities.NOTIFICATIONS, PostgreSqlCapabilities.CHANGE_DATABASE })
		{
			Assert.That(guest.Supports(i), Is.False, i);
			Assert.That(host.Supports(i), Is.False, "The host asks the guest: " + i);
		}
		Assert.That(guest.Supports("other"), Is.True);
		Assert.That(() => guest.ChangeDatabaseAsync("other"), Throws.InstanceOf<NotSupportedException>());
	}


	/// <summary>Tests turning <c>COPY … FROM STDIN</c> in text format into INSERT statements.</summary>
	[Test]
	public void Copy_Text()
	{
		(List<string> statements, int rows) = _PostgreSqlCopy._ToInserts("COPY s.t (a, b) FROM stdin", "1\tx\\\\y\n2\t\\N\n3\tit's\n\\.\nignored\n", 2);
		Assert.That(rows, Is.EqualTo(3));
		Assert.That(statements, Is.EqualTo(new[] { "INSERT INTO s.t (a, b) OVERRIDING SYSTEM VALUE VALUES\n    ('1', E'x\\\\y'),\n    ('2', NULL)",
													"INSERT INTO s.t (a, b) OVERRIDING SYSTEM VALUE VALUES\n    ('3', 'it''s')" }));

		(statements, _) = _PostgreSqlCopy._ToInserts("copy t from STDIN;", "a\\tb\\101\\x41\r\n");
		Assert.That(statements.Single(), Does.EndWith("('a\tbAA')"));
		Assert.That(_PostgreSqlCopy._ToInserts("COPY t FROM stdin", string.Empty).Statements, Is.Empty);
	}


	/// <summary>Tests turning <c>COPY … FROM STDIN</c> as CSV into INSERT statements, and the options that are not supported.</summary>
	[Test]
	public void Copy_Csv()
	{
		(List<string> statements, int rows) = _PostgreSqlCopy._ToInserts("COPY t (a, b, c) FROM stdin (FORMAT csv, HEADER true)",
																			"a,b,c\n1,\"x,\"\"y\"\"\",\n2,\"\",\"line\nbreak\"\n\\.\n");
		Assert.That(rows, Is.EqualTo(2));
		Assert.That(statements.Single(), Does.EndWith("('1', 'x,\"y\"', NULL),\n    ('2', '', 'line\nbreak')"));
		Assert.That(_PostgreSqlCopy._ToInserts("COPY t FROM stdin WITH CSV", "1,2\n").Statements.Single(), Does.EndWith("('1', '2')"));

		foreach(string i in new[] { "COPY t FROM stdin (FORMAT binary)", "COPY t FROM stdin (DELIMITER ';')", "COPY t FROM stdin (HEADER)",
									"COPY t FROM stdin (FORMAT csv, QUOTE '''')", "COPY t FROM 'file.txt'", "COPY t TO stdout" })
		{
			Assert.That(() => _PostgreSqlCopy._ToInserts(i, "1\n"), Throws.InstanceOf<NotSupportedException>(), i);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: with database                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the guest takes over and finds the database of the connection.</summary>
	[Test]
	public async Task Guest_Open()
	{
		PostgreSqlProvider p = await _OpenAsync();
		Assert.That(_Host!.GuestProduct, Does.StartWith("PostgreSQL 1"));
		Assert.That(p.Language, Is.SameAs(_Host.Language));

		SqlRun run = await _ExecuteAsync(_Host, "SELECT current_database()");
		Assert.That(p.Catalog.Items[0], Is.InstanceOf<PostgreSqlDatabaseItem>());
		Assert.That(p.Catalog.Items[0].Name, Is.EqualTo(run.Tables[0].Rows[0][0]));
		Assert.That(await p.Catalog.FindAsync(_Schema, CatalogKind.Schema), Is.Not.Null);
	}


	/// <summary>Tests that a wrong password is an error of the sign-in.</summary>
	[Test]
	public async Task Guest_WrongPassword()
	{
		string cs = Regex.Replace(_GetConnectionString(), @"(?i)(?:^|;)\s*(?:PWD|Password)\s*=[^;]*", string.Empty).Trim(';') + ";PWD=rqoon_wrong_" + Guid.NewGuid().ToString("N")[..6];

		await using OdbcProvider p = new() { EnhancedConnectionString = cs };
		Exception? ex = null;
		try { await p.OpenAsync(); }
		catch(Exception e) { ex = e; }
		Assert.That(ex, Is.Not.Null);
		if(!ex!.Message.Contains("password", StringComparison.OrdinalIgnoreCase)) { Assert.Ignore("The server does not ask for a password: " + ex.Message); }
		Assert.That(p.IsAuthenticationError(ex), Is.True, ex.Message);
	}


	/// <summary>Tests that notices of the server arrive as messages with their severity.</summary>
	[Test]
	public async Task Guest_Notices()
	{
		PostgreSqlProvider p = await _OpenAsync();
		SqlRun run = await _ExecuteAsync(p, "DO $$ BEGIN RAISE NOTICE 'hello %', 42; RAISE WARNING 'careful'; END $$");

		SqlMessage[] m = run.Results.OfType<SqlMessage>().ToArray();
		Assert.That(m.Select(n => n.Severity), Is.EqualTo(new[] { SqlMessageSeverity.NOTICE, SqlMessageSeverity.WARNING }));
		Assert.That(m.Select(n => n.Text), Is.EqualTo(new[] { "hello 42", "careful" }));
	}


	/// <summary>Tests that numbers that do not fit into a decimal are read as text.</summary>
	[Test]
	public async Task Guest_Numeric()
	{
		PostgreSqlProvider p = await _OpenAsync();
		SqlRun run = await _ExecuteAsync(p, "SELECT 'NaN'::numeric, 123456789012345678901234567890.5::numeric, 1.50::numeric, NULL::numeric");
		Assert.That(run.Tables[0].Rows[0], Is.EqualTo(new object?[] { "NaN", "123456789012345678901234567890.5", 1.50m, null }));
	}


	/// <summary>Tests editing a table without key by its <c>ctid</c>: a changed row is a conflict.</summary>
	[Test]
	public async Task Guest_EditConflict()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE heap (x int, s text); INSERT INTO heap VALUES (1, 'one')");
		ISqlInterpreter ip = p.CreateInterpreter();
		ITableItem heap = (ITableItem) (await p.Catalog.FindAsync(_Schema + ".heap", CatalogKind.Table))!;

		SqlRun read = new(await ip.GetTableQueryAsync(heap));
		await read.CollectAsync(ip.ExecuteAsync(read.Script));
		SqlTableChanges changes = new(await ip.GetEditTargetAsync(read.Tables.Single(), new SqlCatalogCache(p.Catalog)));
		changes.SetValue(changes.Rows[0], 2, "two");
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));

		await _ExecuteAsync(p, "UPDATE heap SET s = 'other'");
		changes.SetValue(changes.Rows[0], 2, "mine");
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(changes.Rows[0].IsConflict, Is.True, changes.Rows[0].Error);
	}


	/// <summary>Tests that commands of the connection take part in the open transaction without being given it.</summary>
	[Test]
	public async Task Guest_Transaction()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (x int)");

		await p.BeginTransactionAsync();
		await using(DbCommand cmd = p.Connection.CreateCommand())
		{
			cmd.CommandText = "INSERT INTO t VALUES (1)";
			Assert.That(await cmd.ExecuteNonQueryAsync(), Is.EqualTo(1));
		}
		await p.RollbackAsync();
		Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(0L));

		await using(DbCommand cmd = p.Connection.CreateCommand())
		{
			cmd.CommandText = "INSERT INTO t VALUES (2)";
			Assert.That(await cmd.ExecuteNonQueryAsync(), Is.EqualTo(1), "The ended transaction is no longer used.");
		}
	}


	/// <summary>Tests <c>COPY … FROM STDIN</c> in a script, in text format and as CSV.</summary>
	[Test]
	public async Task Guest_CopyFromStdin()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int GENERATED ALWAYS AS IDENTITY, v text, a int[])");

		SqlRun run = await _ExecuteAsync(p, "COPY t (id, v, a) FROM stdin;\r\n1\tx\\ty\t{1,2}\r\n2\t\\N\t\\N\r\n\\.\r\nCOPY t (id, v) FROM stdin (FORMAT csv);\n3,\"a,b\"\n\\.\nSELECT 1");
		Assert.That(run.Results.OfType<SqlRowsAffected>().Select(m => m.Count), Is.EqualTo(new[] { 2, 1 }));
		SqlRun check = await _ExecuteAsync(p, "SELECT string_agg(id || ':' || COALESCE(v, 'NULL') || ':' || COALESCE(a::text, '-'), '|' ORDER BY id) FROM t");
		Assert.That(check.Tables[0].Rows[0][0], Is.EqualTo("1:x\ty:{1,2}|2:NULL:-|3:a,b:-"));

		SqlRun failed = new("COPY t FROM stdin (FORMAT binary);\n\\.\nSELECT 1;");
		await failed.CollectAsync(p.CreateInterpreter().ExecuteAsync(failed.Script));
		Assert.That(failed.Results.OfType<SqlError>().Count(), Is.EqualTo(1));
	}


	/// <summary>Tests a bulk insert with arrays, times with time zone and more than one batch.</summary>
	[Test]
	public async Task Guest_BulkInsert()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (x int, a int[], s text, tz timestamptz, n numeric)");
		ISqlInterpreter ip = p.CreateInterpreter();

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(_Schema + ".t", ["x", "a", "s", "tz", "n"]))
		{
			for(int i = 0; i < 1500; i++)
			{
				await bulk.WriteAsync([i, new[] { i, i + 1 }, ((i == 7) ? "tab\there\nline \\ end" : null), new DateTime(2024, 1, 2, 3, 4, 5), 1.5m]);
			}
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(1500));
		}

		// the text is compared on the server: psqlODBC turns LF into CRLF when it reads (LFConversion, on by default on Windows)
		SqlRun check = await _ExecuteAsync(p, "SELECT count(*), (SELECT a::text FROM t WHERE x = 3), (SELECT (s = 'tab' || chr(9) || 'here' || chr(10) || 'line \\ end')::text FROM t WHERE x = 7), " +
											  "to_char(min(tz) AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS'), sum(n)::text FROM t");
		Assert.That(check.Tables[0].Rows[0], Is.EqualTo(new object?[] { 1500L, "{3,4}", "true", "2024-01-02 03:04:05", "2250.0" }));
	}


	/// <summary>Tests exporting a schema with data in the format of <c>COPY</c> and importing it again.</summary>
	[Test]
	public async Task Guest_ExportImport()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY, v text, a text[], n numeric); " +
							   "INSERT INTO t (v, a, n) VALUES (E'tab\\there', '{\"x y\",NULL}', 'NaN'), (NULL, NULL, 1.5), ('Bob''s', '{}', 123456789012345678901234567890.5)");
		const string query = "SELECT string_agg(id || ':' || COALESCE(v, 'NULL') || ':' || COALESCE(a::text, '-') || ':' || n, '|' ORDER BY id) FROM t";
		object? before = (await _ExecuteAsync(p, query)).Tables[0].Rows[0][0];

		PostgreSqlExportOptions options = new();
		options.Items.Add((await p.Catalog.FindAsync(_Schema, CatalogKind.Schema))!);
		string script = await new PostgreSqlExporter(p.Catalog, options).GetScriptAsync();
		Assert.That(script, Does.Contain("FROM stdin;\n"));

		await _ExecuteAsync(p, "DROP SCHEMA " + _Schema + " CASCADE");
		PostgreSqlScriptResult result = await new PostgreSqlImporter(p.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Line + ": " + m.Message), Is.Empty, script);
		Assert.That(result.Stopped || result.RolledBack, Is.False);

		await _ExecuteAsync(p, "SET search_path TO " + _Schema);
		Assert.That((await _ExecuteAsync(p, query)).Tables[0].Rows[0][0], Is.EqualTo(before));
	}


	/// <summary>Tests editing a partitioned table by <c>tableoid</c> and <c>ctid</c>.</summary>
	[Test]
	public async Task Guest_EditPartitioned()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE measure (id int, v text) PARTITION BY LIST (id); CREATE TABLE measure_1 PARTITION OF measure FOR VALUES IN (1); " +
							   "CREATE TABLE measure_2 PARTITION OF measure FOR VALUES IN (2); INSERT INTO measure VALUES (1, 'a'), (2, 'b')");
		ISqlInterpreter ip = p.CreateInterpreter();
		ITableItem measure = (ITableItem) (await p.Catalog.FindAsync(_Schema + ".measure", CatalogKind.Table))!;

		SqlRun read = new(await ip.GetTableQueryAsync(measure, order: "id"));
		await read.CollectAsync(ip.ExecuteAsync(read.Script));
		SqlTableChanges changes = new(await ip.GetEditTargetAsync(read.Tables.Single(), new SqlCatalogCache(p.Catalog)));
		changes.SetValue(changes.Rows[1], 3, "B");
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));

		SqlRun check = await _ExecuteAsync(p, "SELECT string_agg(v, ',' ORDER BY id) FROM measure");
		Assert.That(check.Tables[0].Rows[0][0], Is.EqualTo("a,B"));
	}
}
