namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;
using System.Text;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Spellbook;



/// <summary>This class tests the PostgreSQL provider, its language and its interpreter.</summary>
/// <remarks>The tests that need a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection
///          string, for example <c>Host=localhost;Username=rqoon;Password=…;Database=rqoon_test</c>; otherwise they are ignored.
///          The user needs the right to create schemas in the database. Each test works in a schema of its own, which is dropped
///          afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";


	/// <summary>Script that creates the objects of the catalog tests.</summary>
	private const string _CATALOG_SCRIPT = """
		CREATE TABLE article (id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name text NOT NULL UNIQUE,
							  price numeric(10, 2) DEFAULT 0 CONSTRAINT price_positive CHECK (price >= 0), double_price numeric GENERATED ALWAYS AS (price * 2) STORED);
		COMMENT ON TABLE article IS 'Articles';
		COMMENT ON COLUMN article.name IS 'Name of the article';
		CREATE TABLE "Order Item" (id serial PRIMARY KEY, article_id int REFERENCES article (id) ON DELETE CASCADE, note text COLLATE "C");
		CREATE INDEX order_note ON "Order Item" (lower(note)) WHERE note IS NOT NULL;
		CREATE TABLE nokey (x int NOT NULL, y int);
		CREATE UNIQUE INDEX nokey_x ON nokey (x);
		CREATE TABLE heap (x int, y int);
		CREATE TABLE measure (id int, day date) PARTITION BY RANGE (day);
		CREATE TABLE measure_2024 PARTITION OF measure FOR VALUES FROM ('2024-01-01') TO ('2025-01-01') PARTITION BY LIST (id);
		CREATE TABLE measure_2024_1 PARTITION OF measure_2024 FOR VALUES IN (1);
		CREATE VIEW article_note AS SELECT a.name, o.note FROM article a JOIN "Order Item" o ON o.article_id = a.id;
		CREATE MATERIALIZED VIEW article_count AS SELECT count(*) AS n FROM article WITH NO DATA;
		CREATE SEQUENCE counter AS int START 5 INCREMENT 2 MAXVALUE 99 CYCLE;
		CREATE FUNCTION add(x int, y int DEFAULT 1) RETURNS int LANGUAGE sql IMMUTABLE AS 'SELECT x + y';
		CREATE FUNCTION add(x text, y text) RETURNS text LANGUAGE sql IMMUTABLE AS 'SELECT x || y';
		CREATE FUNCTION touch() RETURNS trigger LANGUAGE plpgsql AS $$BEGIN RETURN NEW; END$$;
		CREATE TRIGGER article_touch BEFORE INSERT ON article FOR EACH ROW EXECUTE FUNCTION touch();
		CREATE PROCEDURE reset(x int) LANGUAGE sql AS 'SELECT 1';
		CREATE AGGREGATE total(int) (SFUNC = int4pl, STYPE = int, INITCOND = '0');
		CREATE TYPE mood AS ENUM ('sad', 'ok', 'happy');
		CREATE TYPE pair AS (l int, r text COLLATE "C");
		CREATE TYPE floatrange AS RANGE (SUBTYPE = float8, SUBTYPE_DIFF = float8mi);
		CREATE DOMAIN posint AS int NOT NULL DEFAULT 1 CONSTRAINT posint_check CHECK (VALUE > 0);
		CREATE COLLATION german (PROVIDER = icu, LOCALE = 'de-DE');
		CREATE COLLATION plain (LOCALE = 'C');
		CREATE OPERATOR === (LEFTARG = int, RIGHTARG = int, FUNCTION = int4eq, COMMUTATOR = ===);
		CREATE TEXT SEARCH CONFIGURATION search (COPY = english);
		CREATE TEXT SEARCH DICTIONARY words (TEMPLATE = simple, STOPWORDS = english);
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if no test server is configured or the test needs none.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the PostgreSQL provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
	}


	/// <summary>Drops the schema of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			if(_Provider.Transaction is not null) { await _Provider.RollbackAsync(); }
			if(_Schema.Length > 0) { await _ExecuteAsync(_Provider, "DROP SCHEMA IF EXISTS " + _Schema + " CASCADE"); }
		}
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
			_Schema = string.Empty;
		}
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
		await rval.CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(script));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Executes a script with an interpreter.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _RunAsync(ISqlInterpreter interpreter, string script, SqlExecutionOptions? options = null)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(interpreter.ExecuteAsync(script, options));
		return rval;
	}


	/// <summary>Gets the texts of the statements of a script.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the texts.</returns>
	private static string[] _Split(string script)
	{
		return PostgreSqlLanguage.Instance.Split(script).Select(m => m.Text).ToArray();
	}



	/// <summary>Gets a child of a catalog item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name, or the display name if no child has the name; for folders the default text.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		IReadOnlyList<ICatalogItem> children = await item.GetChildrenAsync();
		ICatalogItem? rval = (children.FirstOrDefault(m => m.Name == name) ?? children.FirstOrDefault(m => m.DisplayName == name));
		Assert.That(rval, Is.Not.Null, name + " in " + item.Name + ": " + string.Join(", ", children.Select(m => m.Name)));
		return rval!;
	}


	/// <summary>Gets a catalog item by its path of names.</summary>
	/// <param name="item">Item to start from.</param>
	/// <param name="path">Names; for folders the default text.</param>
	/// <returns>Returns the item.</returns>
	private static async Task<ICatalogItem> _PathAsync(ICatalogItem item, params string[] path)
	{
		foreach(string i in path) { item = await _ChildAsync(item, i); }
		return item;
	}


	/// <summary>Gets the names of the children of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the names.</returns>
	private static async Task<string[]> _NamesAsync(ICatalogItem item)
	{
		return (await item.GetChildrenAsync()).Select(m => m.DisplayName).ToArray();
	}


	/// <summary>Gets the value of a property of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="key">Key.</param>
	/// <returns>Returns the value.</returns>
	private static async Task<object?> _PropertyAsync(ICatalogItem item, string key)
	{
		return (await item.GetPropertiesAsync()).Single(m => m.Key == key).Value;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server in a new schema, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<PostgreSqlProvider> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_Schema = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		await _Provider.OpenAsync();
		await _ExecuteAsync(_Provider, "CREATE SCHEMA " + _Schema);
		return _Provider;
	}


	/// <summary>Opens a provider with the objects of the catalog tests in its schema.</summary>
	/// <returns>Returns the schema item.</returns>
	private async Task<ICatalogItem> _OpenCatalogAsync()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, _CATALOG_SCRIPT);
		return await _PathAsync(p.Catalog.Items[0], "Schemas", _Schema);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the provider is discovered.</summary>
	[Test]
	public void Discover_FindsPostgreSql()
	{
		Assert.That(DbProviders.Discover(typeof(PostgreSqlProvider).Assembly), Has.Some.InstanceOf<PostgreSqlProviderDescriptor>());
		Assert.That(DbProviders.Create("PostgreSQL"), Is.InstanceOf<PostgreSqlProvider>());
		Assert.That(DbProviders.Find("postgresql")!.Language, Is.SameAs(PostgreSqlLanguage.Instance));
		Assert.That(DbProviders.Find("postgresql")!.Settings.Select(m => m.Name), Does.Contain("Host").And.Contain("SslMode").And.Contain("StatementSavepoints"));
	}


	/// <summary>Tests that the settings survive saving and loading.</summary>
	[Test]
	public void SaveLoad_Settings()
	{
		PostgreSqlProvider p = new()
		{
			Name = "Test", Host = "db.example.org", Port = 6543, Database = "sales", Username = "alex", Authentication = PostgreSqlAuthentication.KERBEROS,
			SslMode = PostgreSqlSslMode.VERIFY_FULL, RootCertificate = "root.crt", SearchPath = "sales, public", ApplicationName = "test",
			Timeout = 30, CommandTimeout = 60, StatementSavepoints = false, KerberosServiceName = "pg"
		};
		DdnElement e = Ddn.Create();
		p.Save(e);

		PostgreSqlProvider q = (PostgreSqlProvider) DbProviders.Load(e);
		Assert.That(q.Host, Is.EqualTo("db.example.org"));
		Assert.That(q.Port, Is.EqualTo(6543));
		Assert.That(q.Database, Is.EqualTo("sales"));
		Assert.That(q.Username, Is.EqualTo("alex"));
		Assert.That(q.Authentication, Is.EqualTo(PostgreSqlAuthentication.KERBEROS));
		Assert.That(q.SslMode, Is.EqualTo(PostgreSqlSslMode.VERIFY_FULL));
		Assert.That(q.RootCertificate, Is.EqualTo("root.crt"));
		Assert.That(q.SearchPath, Is.EqualTo("sales, public"));
		Assert.That(q.ApplicationName, Is.EqualTo("test"));
		Assert.That(q.Timeout, Is.EqualTo(30));
		Assert.That(q.CommandTimeout, Is.EqualTo(60));
		Assert.That(q.StatementSavepoints, Is.False);
		Assert.That(q.KerberosServiceName, Is.EqualTo("pg"));
	}


	/// <summary>Tests the connection string built from the settings.</summary>
	[Test]
	public void ConnectionString_FromSettings()
	{
		PostgreSqlProvider p = new() { Host = " db ", Database = "sales", Username = "alex", Password = "a;b'c", SslMode = PostgreSqlSslMode.REQUIRE, SearchPath = "sales" };
		NpgsqlConnectionStringBuilder cs = new(p.ConnectionString);

		Assert.That(cs.Host, Is.EqualTo("db"));
		Assert.That(cs.Port, Is.EqualTo(PostgreSqlProvider.DEFAULT_PORT));
		Assert.That(cs.Database, Is.EqualTo("sales"));
		Assert.That(cs.Username, Is.EqualTo("alex"));
		Assert.That(cs.Password, Is.EqualTo("a;b'c"));
		Assert.That(cs.SslMode, Is.EqualTo(SslMode.Require));
		Assert.That(cs.SearchPath, Is.EqualTo("sales"));
		Assert.That(cs.ApplicationName, Is.EqualTo(PostgreSqlProvider.DEFAULT_APPLICATION_NAME));
		Assert.That(cs.Pooling, Is.False);
		Assert.That(cs.CommandTimeout, Is.EqualTo(0));

		p.Authentication = PostgreSqlAuthentication.KERBEROS;
		Assert.That(new NpgsqlConnectionStringBuilder(p.ConnectionString).Password, Is.Null);
	}


	/// <summary>Tests that an enhanced connection string gets error details and no pooling, unless it says otherwise.</summary>
	[Test]
	public void ConnectionString_Enhanced()
	{
		PostgreSqlProvider p = new() { EnhancedConnectionString = "Host=db;Username=alex" };
		NpgsqlConnectionStringBuilder cs = new(p.ConnectionString);
		Assert.That(cs.Pooling, Is.False);
		Assert.That(cs.IncludeErrorDetail, Is.True);

		p.EnhancedConnectionString = "Host=db;Username=alex;Pooling=true;Include Error Detail=false";
		cs = new(p.ConnectionString);
		Assert.That(cs.Pooling, Is.True);
		Assert.That(cs.IncludeErrorDetail, Is.False);
	}


	/// <summary>Tests that relative certificate paths are resolved against the connection file.</summary>
	[Test]
	public void ConnectionString_RelativeCertificates()
	{
		string dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			ConnectionFile file = ConnectionFile.Create(Path.Combine(dir, "connections.rqoon"));
			PostgreSqlProvider p = new() { RootCertificate = "certs/root.crt", ClientCertificate = Path.Combine(dir, "client.pfx") };
			file.Root.Add(p);

			NpgsqlConnectionStringBuilder cs = new(p.ConnectionString);
			Assert.That(cs.RootCertificate, Is.EqualTo(Path.Combine(dir, "certs", "root.crt")));
			Assert.That(cs.SslCertificate, Is.EqualTo(Path.Combine(dir, "client.pfx")));

			p.EnhancedConnectionString = "Host=x;Root Certificate=other.crt";
			Assert.That(new NpgsqlConnectionStringBuilder(p.ConnectionString).RootCertificate, Is.EqualTo(Path.Combine(dir, "other.crt")));
		}
		finally { Directory.Delete(dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: language                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the keywords that auto completion offers at the start of a statement.</summary>
	[Test]
	public void Completion_StatementKeywords()
	{
		SqlCompletionContext ctx = SqlCompletionAnalyzer.Analyze(PostgreSqlLanguage.Instance, "SELECT 1;\nSTA", "SELECT 1;\nSTA".Length);
		Assert.That(ctx.Keywords, Does.Contain("START TRANSACTION").And.Contain("SET").And.Contain("SHOW").And.Contain("COPY").And.Contain("REFRESH MATERIALIZED VIEW"));
		Assert.That(ctx.Keywords, Does.Not.Contain("PRAGMA").And.Not.Contain("ATTACH"));
	}


	/// <summary>Tests that dollar-quoted bodies do not split.</summary>
	[Test]
	public void Split_DollarQuotes()
	{
		string[] s = _Split("""
			CREATE FUNCTION f() RETURNS int AS $$ SELECT 1; $$ LANGUAGE sql;
			DO $body$ BEGIN RAISE NOTICE 'a;b'; PERFORM $x$;$x$; END $body$;
			SELECT $1, '$$';
			""");

		Assert.That(s, Has.Length.EqualTo(3));
		Assert.That(s[0], Does.EndWith("LANGUAGE sql"));
		Assert.That(s[1], Does.EndWith("END $body$"));
		Assert.That(s[2], Is.EqualTo("SELECT $1, '$$'"));
	}


	/// <summary>Tests that bodies in SQL standard form do not split.</summary>
	[Test]
	public void Split_BeginAtomic()
	{
		string[] s = _Split("""
			CREATE OR REPLACE FUNCTION g(a int) RETURNS int LANGUAGE sql BEGIN ATOMIC SELECT CASE WHEN a > 0 THEN 1 ELSE 0 END; SELECT 2; END;
			SELECT 3;
			BEGIN; COMMIT;
			""");

		Assert.That(s, Has.Length.EqualTo(4));
		Assert.That(s[0], Does.EndWith("SELECT 2; END"));
		Assert.That(s[2], Is.EqualTo("BEGIN"));
	}


	/// <summary>Tests escape strings, nested comments and other string forms.</summary>
	[Test]
	public void Tokenize_StringsAndComments()
	{
		string text = @"SELECT E'it\'s; ok', B'01', X'1F', U&'d\0061t', U&""a;b"" /* outer /* inner; */ still; */ ; SELECT 2";
		string[] s = _Split(text);

		Assert.That(s, Has.Length.EqualTo(2));
		SqlToken[] tokens = PostgreSqlLanguage.Instance.Tokenize(s[0]).Where(m => m.Kind != SqlTokenKind.WHITESPACE).ToArray();
		Assert.That(tokens.Where(m => m.Kind == SqlTokenKind.STRING).Select(m => m.GetText(s[0])), Is.EqualTo(new[] { @"E'it\'s; ok'", "B'01'", "X'1F'", @"U&'d\0061t'" }));
		Assert.That(tokens.Single(m => m.Kind == SqlTokenKind.QUOTED_IDENTIFIER).GetText(s[0]), Is.EqualTo("U&\"a;b\""));
		Assert.That(PostgreSqlLanguage.Instance.Tokenize(text).Single(m => m.Kind == SqlTokenKind.COMMENT).GetText(text), Is.EqualTo("/* outer /* inner; */ still; */"));
	}


	/// <summary>Tests that casts and the jsonb operator ? are no bind variables, but :name and @name are.</summary>
	[Test]
	public void BindReferences_CastsAndOperators()
	{
		string text = "SELECT x::int, '{}'::jsonb ? 'a', :id, @name, a[1:2] FROM t WHERE c = :id";
		IReadOnlyList<SqlBindReference> refs = PostgreSqlLanguage.Instance.GetBindReferences(text, PostgreSqlLanguage.Instance.BindPrefixes);

		Assert.That(refs.Select(m => m.Text), Is.EqualTo(new[] { ":id", "@name", ":id" }));
		Assert.That(PostgreSqlLanguage.Instance.BindPrefixes, Is.EqualTo(":@"));
	}


	/// <summary>Tests the quoting of names.</summary>
	[Test]
	public void QuoteIdentifier_FoldsToLowerCase()
	{
		PostgreSqlLanguage l = PostgreSqlLanguage.Instance;

		Assert.That(l.QuoteIdentifier("customer_id"), Is.EqualTo("customer_id"));
		Assert.That(l.QuoteIdentifier("Customer"), Is.EqualTo("\"Customer\""));
		Assert.That(l.QuoteIdentifier("order item"), Is.EqualTo("\"order item\""));
		Assert.That(l.QuoteIdentifier("select"), Is.EqualTo("\"select\""));
		Assert.That(l.QuoteIdentifier("name"), Is.EqualTo("name"));
		Assert.That(l.QuoteIdentifier("a\"b"), Is.EqualTo("\"a\"\"b\""));
		Assert.That(l.QuoteQualifiedName("public", "MyTable"), Is.EqualTo("public.\"MyTable\""));
	}


	/// <summary>Tests the literals of PostgreSQL types.</summary>
	[Test]
	public void FormatLiteral_PostgreSqlTypes()
	{
		PostgreSqlLanguage l = PostgreSqlLanguage.Instance;

		Assert.That(l.FormatLiteral(true), Is.EqualTo("TRUE"));
		Assert.That(l.FormatLiteral(new byte[] { 0xDE, 0xAD }), Is.EqualTo("'\\xdead'::bytea"));
		Assert.That(l.FormatLiteral(double.NaN), Is.EqualTo("'NaN'::double precision"));
		Assert.That(l.FormatLiteral(new TimeSpan(1, 2, 3, 4)), Is.EqualTo("INTERVAL '1 02:03:04'"));
		Assert.That(l.FormatLiteral(new DateOnly(2026, 11, 10)), Is.EqualTo("DATE '2026-11-10'"));
		Assert.That(l.FormatLiteral(new[] { 1, 2 }), Is.EqualTo("ARRAY[1, 2]"));
		Assert.That(l.FormatLiteral(new[] { "a", null }), Is.EqualTo("ARRAY['a', NULL]"));
		Assert.That(l.FormatLiteral("it's"), Is.EqualTo("'it''s'"));
	}


	/// <summary>Tests the function signatures.</summary>
	[Test]
	public void Signatures_AreRead()
	{
		Assert.That(PostgreSqlLanguage.Instance.GetSignatures("jsonb_set"), Has.Count.EqualTo(2));
		Assert.That(PostgreSqlLanguage.Instance.Functions, Does.Contain("gen_random_uuid"));
		Assert.That(PostgreSqlLanguage.Instance.DdlCommitsTransaction, Is.False);
		Assert.That(PostgreSqlLanguage.Instance.SupportsReturning, Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: interpreter without server                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the mapping of error positions back over bind variables.</summary>
	[Test]
	public void MapErrorPosition_BindVariables()
	{
		string text = "SELECT :value, :x FROM missing";
		IReadOnlyList<SqlBindReference> refs = PostgreSqlLanguage.Instance.GetBindReferences(text, ":@");
		int sent = "SELECT $1, $2 FROM missing".IndexOf("missing") + 1;

		Assert.That(PostgreSqlInterpreter._MapErrorPosition(text, sent, refs), Is.EqualTo(text.IndexOf("missing")));
		Assert.That(PostgreSqlInterpreter._MapErrorPosition(text, 1, refs), Is.EqualTo(0));
		Assert.That(PostgreSqlInterpreter._MapErrorPosition(text, 0, refs), Is.Null);
	}


	/// <summary>Tests building a plan from the JSON output of EXPLAIN.</summary>
	[Test]
	public void BuildPlan_FromJson()
	{
		List<SqlPlanNode> plan = PostgreSqlInterpreter._BuildPlan("""
			[{"Plan": {"Node Type": "Hash Join", "Join Type": "Left", "Total Cost": 12.5, "Plans": [
				{"Node Type": "Seq Scan", "Relation Name": "customer", "Schema": "public", "Alias": "c", "Plan Rows": 10},
				{"Node Type": "Index Scan", "Index Name": "ix_order", "Relation Name": "order", "Schema": "public", "Alias": "order"}]}}]
			""");

		Assert.That(plan, Has.Count.EqualTo(1));
		Assert.That(plan[0].Text, Is.EqualTo("Hash Join (Left)"));
		Assert.That(plan[0].Properties, Does.Contain(new KeyValuePair<string, object?>("Total Cost", 12.5)));
		Assert.That(plan[0].Children.Select(m => m.Text), Is.EqualTo(new[] { "Seq Scan on public.customer c", "Index Scan using ix_order on public.order" }));
		Assert.That(plan[0].Children[0].Properties, Does.Contain(new KeyValuePair<string, object?>("Plan Rows", 10L)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: server                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests a query and the metadata of its columns.</summary>
	[Test]
	public async Task Execute_Query()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE customer (id int PRIMARY KEY, name text NOT NULL, tags text[], data jsonb); INSERT INTO customer VALUES (1, 'Alice', '{a,b}', '{\"x\": 1}')");

		SqlRun run = await _ExecuteAsync(p, "SELECT id, name, tags, data, id + 1 AS next FROM customer");
		SqlTable t = run.Tables.Single();

		Assert.That(t.Rows[0][0], Is.EqualTo(1));
		Assert.That(t.Rows[0][1], Is.EqualTo("Alice"));
		Assert.That(t.Rows[0][2], Is.EqualTo("{a,b}"));
		Assert.That(t.Columns[0].BaseTableName, Is.EqualTo("customer"));
		Assert.That(t.Columns[0].BaseSchemaName, Is.EqualTo(_Schema));
		Assert.That(t.Columns[0].IsKey, Is.True);
		Assert.That(t.Columns[1].AllowDbNull, Is.False);
		Assert.That(t.Columns[4].IsExpression, Is.True);
	}


	/// <summary>Tests that values without a fitting .NET type are read as text.</summary>
	[Test]
	public async Task Execute_ValuesAsText()
	{
		PostgreSqlProvider p = await _OpenAsync();
		SqlRun run = await _ExecuteAsync(p, "SELECT interval '1 month 2 days', 'NaN'::numeric, 123456789012345678901234567890.5::numeric, 'pg_class'::regclass, int4range(1, 5), " +
											"(SELECT relacl FROM pg_class WHERE relacl IS NOT NULL LIMIT 1), 42, 1.5::float8, now(), gen_random_uuid()");
		object?[] row = run.Tables[0].Rows[0];

		Assert.That(row[0], Is.EqualTo("1 mon 2 days"));
		Assert.That(row[1], Is.EqualTo("NaN"));
		Assert.That(row[2], Is.EqualTo("123456789012345678901234567890.5"));
		Assert.That(row[3], Is.EqualTo("pg_class"));
		Assert.That(row[4], Is.EqualTo("[1,5)"));
		Assert.That(row[5], Is.InstanceOf<string>().And.StartsWith("{"));
		Assert.That(row[6], Is.EqualTo(42));
		Assert.That(row[7], Is.EqualTo(1.5));
		Assert.That(row[8], Is.InstanceOf<DateTime>());
		Assert.That(row[9], Is.InstanceOf<Guid>());
		Assert.That(run.Tables[0].Columns[1].DataTypeName, Is.EqualTo("numeric"));
	}


	/// <summary>Tests that notices are returned as messages.</summary>
	[Test]
	public async Task Execute_Notices()
	{
		PostgreSqlProvider p = await _OpenAsync();
		SqlRun run = await _ExecuteAsync(p, "DO $$ BEGIN RAISE NOTICE 'hello %', 42; RAISE WARNING 'careful' USING HINT = 'look'; END $$");

		SqlMessage[] m = run.Results.OfType<SqlMessage>().ToArray();
		Assert.That(m.Select(n => n.Severity), Is.EqualTo(new[] { SqlMessageSeverity.NOTICE, SqlMessageSeverity.WARNING }));
		Assert.That(m[0].Text, Is.EqualTo("hello 42"));
		Assert.That(m[1].Text, Does.StartWith("careful").And.Contain("look"));
	}


	/// <summary>Tests the position, detail and hint of errors.</summary>
	[Test]
	public async Task Execute_ErrorPositionAndDetail()
	{
		PostgreSqlProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);

		string sql = "/set v = 5\nSELECT :v, nothing FROM missing_table";
		SqlRun run = await _RunAsync(ip, sql);
		SqlError e = run.Results.OfType<SqlError>().Single();
		string text = e.Statement!.Text;
		Assert.That(e.Position, Is.EqualTo(text.IndexOf("missing_table")));

		await _RunAsync(ip, "CREATE TABLE u (id int PRIMARY KEY); INSERT INTO u VALUES (1)");
		run = await _RunAsync(ip, "INSERT INTO u VALUES (1)");
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("(id)=(1)"));
	}


	/// <summary>Tests that an error in a manual transaction undoes only the failed statement.</summary>
	[Test]
	public async Task Execute_StatementSavepoints()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY)");

		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ip.TransactionMode = SqlTransactionMode.MANUAL;
		SqlRun run = await _RunAsync(ip, "INSERT INTO t VALUES (1); INSERT INTO t VALUES (1); INSERT INTO t VALUES (2); COMMIT", new() { StopOnError = false });

		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(p.Transaction, Is.Null);
		Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(2L));
		Assert.That(ip.TransactionLog.Entries.Count(m => m.Kind == SqlTransactionLogEntryKind.CHANGE), Is.EqualTo(2));
	}


	/// <summary>Tests that /savepoints off keeps the behavior of PostgreSQL.</summary>
	[Test]
	public async Task Execute_SavepointsOff()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY)");

		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ip.TransactionMode = SqlTransactionMode.MANUAL;
		SqlRun run = await _RunAsync(ip, "/savepoints off\nINSERT INTO t VALUES (1); INSERT INTO t VALUES (1); INSERT INTO t VALUES (2)", new() { StopOnError = false });

		Assert.That(((PostgreSqlInterpreter) ip).StatementSavepoints, Is.False);
		Assert.That(run.ErrorCount, Is.EqualTo(2));
		Assert.That(run.Results.OfType<SqlError>().Last().Exception, Is.InstanceOf<PostgresException>().With.Property("SqlState").EqualTo("25P02"));
		await p.RollbackAsync();
	}


	/// <summary>Tests that a provider setting switches the savepoints off.</summary>
	[Test]
	public async Task StatementSavepoints_FromProvider()
	{
		PostgreSqlProvider p = await _OpenAsync();
		p.StatementSavepoints = false;

		Assert.That(((PostgreSqlInterpreter) p.Descriptor.CreateInterpreter(p)).StatementSavepoints, Is.False);
		SqlRun run = await _RunAsync(p.Descriptor.CreateInterpreter(p), "/savepoints");
		Assert.That(run.Results.OfType<SqlMessage>().Single().Text, Does.Contain("abort").IgnoreCase);
	}


	/// <summary>Tests that DDL is rolled back with the transaction.</summary>
	[Test]
	public async Task Execute_TransactionalDdl()
	{
		PostgreSqlProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ip.TransactionMode = SqlTransactionMode.MANUAL;

		await _RunAsync(ip, "CREATE TABLE gone (id int); ROLLBACK");
		Assert.That(p.Transaction, Is.Null);
		SqlRun run = await _ExecuteAsync(p, "SELECT to_regclass('gone') IS NULL");
		Assert.That(run.Tables[0].Rows[0][0], Is.True);
	}


	/// <summary>Tests explaining statements.</summary>
	[Test]
	public async Task Explain_Plan()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY, a text)");

		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		SqlRun run = await _RunAsync(ip, "SELECT * FROM t WHERE a = 'x'; CREATE TABLE u (id int); INSERT INTO t VALUES (1, 'a')", new() { Explain = true });

		SqlPlan[] plans = run.Results.OfType<SqlPlan>().ToArray();
		Assert.That(run.ErrorCount, Is.EqualTo(0));
		Assert.That(plans, Has.Length.EqualTo(3));
		Assert.That(plans[0].Nodes[0].Text, Is.EqualTo("Seq Scan on " + _Schema + ".t"));
		Assert.That(plans[0].Nodes[0].Properties.Select(m => m.Key), Does.Contain("Filter"));
		Assert.That(plans[1].Nodes, Is.Empty);
		Assert.That(plans[2].Nodes[0].Text, Does.StartWith("Insert"));
		Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(0L));
	}


	/// <summary>Tests the options of the provider.</summary>
	[Test]
	public void Options_Explain()
	{
		PostgreSqlOptions options = (PostgreSqlOptions) DbProviders.Find(PostgreSqlProviderDescriptor.KEY)!.Options!;

		Assert.That(options.Settings.Select(m => m.Name), Is.EqualTo(new[] { "ExplainAnalyze", "ExplainBuffers", "ExplainSettings" }));
		Assert.That(new PostgreSqlOptions()._GetExplainOptions(), Is.EqualTo("FORMAT JSON, VERBOSE"));
		Assert.That(new PostgreSqlOptions { ExplainAnalyze = true, ExplainBuffers = true, ExplainSettings = true }._GetExplainOptions(),
					Is.EqualTo("FORMAT JSON, VERBOSE, ANALYZE, BUFFERS, SETTINGS"));
	}


	/// <summary>Tests explaining with ANALYZE: the statements are executed and rolled back, with and without open transaction.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain_Analyze()
	{
		PostgreSqlProvider p = await _OpenAsync();
		PostgreSqlOptions options = (PostgreSqlOptions) p.Descriptor.Options!;
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY)");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);

		options.ExplainAnalyze = true;
		try
		{
			SqlRun run = await _RunAsync(ip, "INSERT INTO t VALUES (1)", new() { Explain = true });
			SqlPlanNode root = run.Results.OfType<SqlPlan>().Single().Nodes[0];
			Assert.That(root.Properties.Select(m => m.Key), Does.Contain("Actual Total Time").And.Contain("Execution Time"));
			Assert.That(p.Transaction, Is.Null);
			Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(0L));

			ip.TransactionMode = SqlTransactionMode.MANUAL;
			await _RunAsync(ip, "INSERT INTO t VALUES (2)");
			run = await _RunAsync(ip, "INSERT INTO t VALUES (3); SELECT * FROM missing", new() { Explain = true });
			Assert.That(run.ErrorCount, Is.EqualTo(1));
			Assert.That(p.Transaction, Is.Not.Null);
			run = await _RunAsync(ip, "SELECT count(*) FROM t");
			Assert.That(run.Tables[0].Rows[0][0], Is.EqualTo(1L));
			await p.RollbackAsync();
		}
		finally { options.ExplainAnalyze = false; }
	}


	/// <summary>Tests which typed <c>EXPLAIN</c> statements return the data and the plan of their query.</summary>
	[Test]
	public void Explain_TypedQuery()
	{
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("EXPLAIN SELECT 1"), Is.EqualTo(("FORMAT JSON", 8, "SELECT 1")));
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("explain analyse verbose\n  values (1)"), Is.EqualTo(("FORMAT JSON, ANALYZE, VERBOSE", 26, "values (1)")));
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("EXPLAIN (ANALYZE, COSTS OFF) TABLE t"), Is.EqualTo(("FORMAT JSON, ANALYZE, COSTS OFF", 29, "TABLE t")));
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("EXPLAIN WITH x AS (SELECT 1) SELECT * FROM x")?.Query, Is.EqualTo("WITH x AS (SELECT 1) SELECT * FROM x"));

		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("EXPLAIN (FORMAT TEXT) SELECT 1"), Is.Null);
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("EXPLAIN INSERT INTO t VALUES (1)"), Is.Null);
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("EXPLAIN WITH x AS (DELETE FROM t RETURNING *) SELECT * FROM x"), Is.Null);
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("EXPLAINSELECT 1"), Is.Null);
		Assert.That(PostgreSqlInterpreter._GetExplainedQuery("SELECT 1"), Is.Null);
	}


	/// <summary>Tests that a typed <c>EXPLAIN</c> of a query returns its data and its plan.</summary>
	[Test]
	public async Task Explain_Typed()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY, name text); INSERT INTO t VALUES (1, 'a'), (2, 'b')");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);

		SqlRun run = await _RunAsync(ip, "EXPLAIN SELECT * FROM t");
		Assert.That(run.ErrorCount, Is.EqualTo(0));
		Assert.That(run.Tables.Single().Rows, Has.Count.EqualTo(2));
		SqlPlan plan = run.Results.OfType<SqlPlan>().Single();
		Assert.That(plan.Nodes[0].Text, Does.Contain("t"));
		Assert.That(plan.Nodes[0].Properties.Select(m => m.Key), Does.Not.Contain("Actual Total Time"));
		List<SqlResult> results = [.. run.Results];
		Assert.That(results.IndexOf(plan), Is.GreaterThan(results.IndexOf(run.Tables[0])));

		run = await _RunAsync(ip, "EXPLAIN ANALYZE SELECT * FROM t WHERE id = 1");
		Assert.That(run.Tables.Single().Rows, Has.Count.EqualTo(1));
		Assert.That(run.Results.OfType<SqlPlan>().Single().Nodes[0].Properties.Select(m => m.Key), Does.Contain("Actual Total Time").And.Contain("Execution Time"));
		Assert.That(p.Transaction, Is.Null);

		run = await _RunAsync(ip, "EXPLAIN (FORMAT TEXT) SELECT * FROM t");
		Assert.That(run.Results.OfType<SqlPlan>(), Is.Empty);
		Assert.That(run.Tables.Single().Columns[0].Name, Is.EqualTo("QUERY PLAN"));

		run = await _RunAsync(ip, "EXPLAIN INSERT INTO t VALUES (3, 'c')");
		Assert.That(run.Results.OfType<SqlPlan>(), Is.Empty);
		Assert.That(run.Tables.Single().Columns[0].Name, Is.EqualTo("QUERY PLAN"));

		string sql = "EXPLAIN  SELECT nothing FROM missing_table";
		run = await _RunAsync(ip, sql);
		Assert.That(run.Results.OfType<SqlPlan>(), Is.Empty);
		Assert.That(run.Results.OfType<SqlError>().Single().Position, Is.EqualTo(sql.IndexOf("missing_table")));

		run = await _RunAsync(ip, "EXPLAIN SELECT * FROM t", new() { Explain = true });
		Assert.That(run.Tables, Is.Empty);
		Assert.That(run.Results.OfType<SqlPlan>().Single().Nodes, Is.Not.Empty);

		ip.TransactionMode = SqlTransactionMode.MANUAL;
		await _RunAsync(ip, "INSERT INTO t VALUES (3, 'c')");
		run = await _RunAsync(ip, "EXPLAIN ANALYZE SELECT * FROM t");
		Assert.That(run.Tables.Single().Rows, Has.Count.EqualTo(3));
		Assert.That(run.Results.OfType<SqlPlan>(), Has.Exactly(1).Items);
		Assert.That(p.Transaction, Is.Not.Null);
		await p.RollbackAsync();
		Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(2L));
	}


	/// <summary>Tests that a running statement is cancelled.</summary>
	[Test]
	public async Task Execute_Cancel()
	{
		PostgreSqlProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(500));

		SqlRun run = new("SELECT pg_sleep(30)");
		System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
		try { await run.CollectAsync(ip.ExecuteAsync("SELECT pg_sleep(30)"), cts.Token); }
		catch(OperationCanceledException) {}

		Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
		Assert.That((await _ExecuteAsync(p, "SELECT 1")).Tables[0].Rows[0][0], Is.EqualTo(1));
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: editing                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the conversion of edited texts and which columns are compared.</summary>
	[Test]
	public void Edit_ParseValue()
	{
		PostgreSqlLanguage l = PostgreSqlLanguage.Instance;
		CultureInfo de = CultureInfo.GetCultureInfo("de-AT");
		SqlColumn numeric = new(0, "n", "numeric(10, 2)", typeof(string));

		Assert.That(l.ParseValue("1.5", numeric, de), Is.EqualTo("1.5"));
		Assert.That(l.ParseValue("1,5", numeric, de), Is.EqualTo("1.5"));
		Assert.That(l.ParseValue(" NaN ", numeric, de), Is.EqualTo("NaN"));
		Assert.That(() => l.ParseValue("eins", numeric, de), Throws.InstanceOf<FormatException>());
		Assert.That(l.ParseValue("1 day 02:00", new SqlColumn(0, "i", "interval", typeof(string)), de), Is.EqualTo("1 day 02:00"));
		Assert.That(l.ParseValue("{1,2}", new SqlColumn(0, "a", "numeric[]", typeof(string)), de), Is.EqualTo("{1,2}"));
		Assert.That(l.ParseValue("42", new SqlColumn(0, "x", "integer", typeof(int)), de), Is.EqualTo(42));
		Assert.That(l.ParseValue("01.02.2024", new SqlColumn(0, "d", "date", typeof(DateOnly)), de), Is.EqualTo(new DateOnly(2024, 2, 1)));
		Assert.That(l.ParseValue("2024-01-02", new SqlColumn(0, "d", "date", typeof(DateOnly)), de), Is.EqualTo(new DateOnly(2024, 1, 2)));
		Assert.That(l.ParseValue("01.02.2024 10:00", new SqlColumn(0, "t", "timestamp without time zone", typeof(DateTime)), de), Is.EqualTo(new DateTime(2024, 2, 1, 10, 0, 0)));
		Assert.That(l.ParseValue("11:30", new SqlColumn(0, "t", "time without time zone", typeof(TimeOnly)), de), Is.EqualTo(new TimeOnly(11, 30)));

		SqlColumn tz = new(0, "ts", "timestamp with time zone", typeof(DateTime));
		DateTime utc = (DateTime) l.ParseValue("2024-01-02 10:00:00", tz, de)!;
		Assert.That((utc, utc.Kind), Is.EqualTo((new DateTime(2024, 1, 2, 10, 0, 0), DateTimeKind.Utc)));
		Assert.That(l.ParseValue("2024-01-02 10:00:00+01", tz, de), Is.EqualTo(new DateTime(2024, 1, 2, 9, 0, 0, DateTimeKind.Utc)));

		Assert.That(l.IsComparable(numeric), Is.True);
		Assert.That(l.IsComparable(new SqlColumn(0, "a", "character varying(20)[]", typeof(string))), Is.True);
		Assert.That(l.IsComparable(new SqlColumn(0, "ctid", "tid", typeof(string))), Is.False);
		Assert.That(l.IsComparable(new SqlColumn(0, "j", "json", typeof(string))), Is.False);
		Assert.That(l.IsComparable(new SqlColumn(0, "p", "point", typeof(string))), Is.False);
		Assert.That(l.IsComparable(new SqlColumn(0, "m", "mood", typeof(string))), Is.False);
		Assert.That(l.IsComparable(new SqlColumn(0, "f", "double precision", typeof(double))), Is.False);
	}


	/// <summary>Tests the input texts of values for parameters and <c>COPY</c>.</summary>
	[Test]
	public void Edit_ValueTexts()
	{
		Assert.That(_PostgreSqlValues._ToText(new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc)), Is.EqualTo("2024-01-02 03:04:05+00"));
		Assert.That(_PostgreSqlValues._ToText(new DateTime(2024, 1, 2, 3, 4, 5, 500)), Is.EqualTo("2024-01-02 03:04:05.5"));
		Assert.That(_PostgreSqlValues._ToText(new DateOnly(2024, 1, 2)), Is.EqualTo("2024-01-02"));
		Assert.That(_PostgreSqlValues._ToText(new TimeOnly(10, 0)), Is.EqualTo("10:00:00"));
		Assert.That(_PostgreSqlValues._ToText(new TimeSpan(-1, -2, 0, 0)), Is.EqualTo("-1 days 02:00:00"));
		Assert.That(_PostgreSqlValues._ToText(1.5m), Is.EqualTo("1.5"));
		Assert.That(_PostgreSqlValues._ToText(double.NegativeInfinity), Is.EqualTo("-Infinity"));
		Assert.That(_PostgreSqlValues._ToText(new byte[] { 1, 0xAB }), Is.EqualTo("\\x01ab"));
		Assert.That(_PostgreSqlValues._ToText(new object?[] { 1, "a \"b\"", null }), Is.EqualTo("{\"1\",\"a \\\"b\\\"\",NULL}"));

		StringBuilder line = new();
		_PostgreSqlValues._AppendCopy(line, "a\tb\nc\\d");
		line.Append('|');
		_PostgreSqlValues._AppendCopy(line, null);
		Assert.That(line.ToString(), Is.EqualTo("a\\tb\\nc\\\\d|\\N"));
	}


	/// <summary>Tests that a table without primary key is edited by its <c>ctid</c>, with values of many types.</summary>
	[Test]
	public async Task Edit_WithoutKey()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE heap (x int, n numeric(10, 2), j json, d date, t time, ts timestamptz, iv interval, a int[], b bytea, u uuid, e inet, f float8, s text); " +
							   "INSERT INTO heap VALUES (1, 1.5, '{}', '2024-01-02', '10:00', '2024-01-02 10:00+00', '1 day', '{1,2}', '\\x0102', " +
							   "'a0eebc99-9c0b-4ef8-bb6d-6bb9bd380a11', '10.0.0.1', 0.5, 'one'), (2, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'two')");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ITableItem heap = (ITableItem) await _PathAsync(p.Catalog.Items[0], "Schemas", _Schema, "Tables", "heap");

		string query = await ip.GetTableQueryAsync(heap, order: "x");
		Assert.That(query, Does.StartWith("SELECT ctid, *"));
		SqlTable table = (await _RunAsync(ip, query)).Tables.Single();
		SqlEditTarget target = await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		Assert.That(target.IsEditable, Is.True, target.RestrictionText);
		Assert.That(target.Columns[0].Restriction, Is.EqualTo(SqlEditRestriction.SYSTEM_COLUMN));
		Assert.That(target.CanInsert && target.CanDelete, Is.True);

		CultureInfo de = CultureInfo.GetCultureInfo("de-AT");
		SqlTableChanges changes = new(target);
		SqlEditRow row = changes.Rows[0];
		string ctid = (string) row[0]!;
		void set(SqlEditRow r, string column, string text)
		{
			int i = table.Columns.Single(m => m.Name == column).Ordinal;
			changes.SetValue(r, i, ip.Language.ParseValue(text, table.Columns[i], de));
		}
		set(row, "n", "2,25");
		set(row, "j", "{\"a\": 1}");
		set(row, "d", "2024-03-04");
		set(row, "t", "11:30");
		set(row, "ts", "2024-03-04 12:00:00");
		set(row, "iv", "2 days 03:00");
		set(row, "a", "{3,4}");
		set(row, "b", "0x0a0b");
		set(row, "e", "192.168.0.1/24");
		set(row, "f", "0,25");
		set(changes.Rows[1], "s", "zwei");
		SqlEditRow added = changes.AddRow();
		set(added, "x", "3");
		set(added, "n", "7");

		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(run.Results.OfType<SqlRowsAffected>().Count(), Is.EqualTo(3));
		Assert.That(changes.HasChanges, Is.False);
		Assert.That(changes.Rows[0][0], Is.Not.EqualTo(ctid), "The new ctid is read back.");
		Assert.That(changes.Rows[0][2], Is.EqualTo("2.25"));
		Assert.That(changes.Rows[2][0], Is.Not.Null);

		SqlTable check = (await _RunAsync(ip, "SELECT n::text, j::text, d::text, t::text, ts AT TIME ZONE 'UTC', iv::text, a::text, b, e::text, f, s FROM heap ORDER BY x")).Tables.Single();
		Assert.That(check.Rows[0][..4], Is.EqualTo(new object?[] { "2.25", "{\"a\": 1}", "2024-03-04", "11:30:00" }));
		Assert.That(check.Rows[0][4], Is.EqualTo(new DateTime(2024, 3, 4, 12, 0, 0)));
		Assert.That(check.Rows[0][5..], Is.EqualTo(new object?[] { "2 days 03:00:00", "{3,4}", new byte[] { 10, 11 }, "192.168.0.1/24", 0.25, "one" }));
		Assert.That(check.Rows[1][10], Is.EqualTo("zwei"));
		Assert.That(check.Rows[2][0], Is.EqualTo("7.00"));

		set(changes.Rows[0], "s", "eins");
		changes.DeleteRow(changes.Rows[2]);
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That((await _RunAsync(ip, "SELECT string_agg(s, ',' ORDER BY x) FROM heap")).Tables[0].Rows[0][0], Is.EqualTo("eins,zwei"));
	}


	/// <summary>Tests that identities and generated columns are not edited and that their values are read back.</summary>
	[Test]
	public async Task Edit_Generated()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE item (id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY, code int GENERATED BY DEFAULT AS IDENTITY, price numeric, " +
							   "total numeric GENERATED ALWAYS AS (price * 2) STORED); INSERT INTO item (price) VALUES (1)");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ITableItem item = (ITableItem) await _PathAsync(p.Catalog.Items[0], "Schemas", _Schema, "Tables", "item");
		SqlTable table = (await _RunAsync(ip, await ip.GetTableQueryAsync(item))).Tables.Single();
		SqlEditTarget target = await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));

		Assert.That(target.Columns.Select(m => m.Restriction), Is.EqualTo(new[] { SqlEditRestriction.GENERATED, SqlEditRestriction.NONE, SqlEditRestriction.NONE,
																				   SqlEditRestriction.GENERATED }));
		Assert.That(target.CanInsert, Is.True);
		Assert.That(SqlEditTarget.GetText(SqlEditRestriction.GENERATED), Is.EqualTo("The database generates the value of the column."));

		SqlTableChanges changes = new(target);
		Assert.That(() => changes.SetValue(changes.Rows[0], 0, 5), Throws.InvalidOperationException);
		changes.SetValue(changes.Rows[0], 2, "3");
		SqlEditRow added = changes.AddRow();
		changes.SetValue(added, 2, "10");
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));

		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(changes.Rows[0].GetValues(), Is.EqualTo(new object?[] { 1, 1, "3", "6" }));
		Assert.That(changes.Rows[1].GetValues(), Is.EqualTo(new object?[] { 2, 2, "10", "20" }));
	}


	/// <summary>Tests that a row changed since it has been read is a conflict, and that it is read again.</summary>
	[Test]
	public async Task Edit_Conflict()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE heap (x int, n numeric, s text); INSERT INTO heap VALUES (1, 1.5, 'one')");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ITableItem heap = (ITableItem) await _PathAsync(p.Catalog.Items[0], "Schemas", _Schema, "Tables", "heap");
		SqlTable table = (await _RunAsync(ip, await ip.GetTableQueryAsync(heap))).Tables.Single();
		SqlTableChanges changes = new(await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog)));

		await _RunAsync(ip, "UPDATE heap SET s = 'other'");
		changes.SetValue(changes.Rows[0], 3, "mine");
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(changes.Rows[0].IsConflict, Is.True);
		Assert.That((await _RunAsync(ip, "SELECT s FROM heap")).Tables[0].Rows[0][0], Is.EqualTo("other"));

		Assert.That(await ip.ResolveConflictsAsync(changes, false), Is.EqualTo(1));
		Assert.That(changes.Rows, Is.Empty, "The ctid of the row has changed, so the row is not found again.");
	}


	/// <summary>Tests that a row of a partitioned table is edited by <c>tableoid</c> and <c>ctid</c>.</summary>
	[Test]
	public async Task Edit_Partitioned()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE measure (id int, v text) PARTITION BY LIST (id); CREATE TABLE measure_1 PARTITION OF measure FOR VALUES IN (1); " +
							   "CREATE TABLE measure_2 PARTITION OF measure FOR VALUES IN (2); INSERT INTO measure VALUES (1, 'a'), (2, 'b')");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ITableItem measure = (ITableItem) await _PathAsync(p.Catalog.Items[0], "Schemas", _Schema, "Tables", "measure");
		SqlTable table = (await _RunAsync(ip, await ip.GetTableQueryAsync(measure, order: "id"))).Tables.Single();
		Assert.That(table.Rows[0][1], Is.EqualTo(table.Rows[1][1]), "Both rows have the same ctid.");

		SqlTableChanges changes = new(await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog)));
		changes.SetValue(changes.Rows[1], 3, "B");
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That((await _RunAsync(ip, "SELECT string_agg(v, ',' ORDER BY id) FROM measure")).Tables[0].Rows[0][0], Is.EqualTo("a,B"));
	}


	/// <summary>Tests the bulk insert with <c>COPY</c>.</summary>
	[Test]
	public async Task Bulk_Copy()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE target (x int, n numeric, iv interval, a int[], s text, ts timestamp, tz timestamptz)");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		await _RunAsync(ip, "SET timezone = 'Europe/Vienna'");

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(_Schema + ".target", ["x", "n", "iv", "a", "s", "ts", "tz"]))
		{
			Assert.That(bulk, Is.InstanceOf<PostgreSqlBulkInsert>());
			for(int i = 0; i < 2500; i++)
			{
				await bulk.WriteAsync([i, (i + 0.5m), TimeSpan.FromHours(i % 30), new[] { i, i + 1 }, ((i == 7) ? "tab\there\nline \\ end" : null), new DateTime(2024, 1, 2, 3, 4, 5), new DateTime(2024, 1, 2, 3, 4, 5)]);
			}
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(2500));
		}
		Assert.That(p.Transaction, Is.Null);

		SqlTable check = (await _RunAsync(ip, "SELECT count(*), sum(n)::text, max(iv)::text, (SELECT a::text FROM target WHERE x = 3), (SELECT s FROM target WHERE x = 7), " +
											  "count(s), min(ts), min(tz) AT TIME ZONE 'UTC' FROM target")).Tables.Single();
		Assert.That(check.Rows[0], Is.EqualTo(new object?[] { 2500L, "3125000.0", "1 day 05:00:00", "{3,4}", "tab\there\nline \\ end", 1L, new DateTime(2024, 1, 2, 3, 4, 5), new DateTime(2024, 1, 2, 3, 4, 5) }));
	}


	/// <summary>Tests that a failed batch of a bulk insert in an open transaction does not abort the transaction.</summary>
	[Test]
	public async Task Bulk_FailedBatch()
	{
		PostgreSqlProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE target (x int PRIMARY KEY)");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ip.TransactionMode = SqlTransactionMode.MANUAL;
		await _RunAsync(ip, "INSERT INTO target VALUES (100)");

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(_Schema + ".target", ["x"], new SqlBulkOptions() { BatchSize = 2 }))
		{
			await bulk.WriteAsync([1]);
			await bulk.WriteAsync([2]);
			await bulk.WriteAsync([3]);
			Assert.That(async () => await bulk.WriteAsync([100]), Throws.InstanceOf<SqlBulkInsertException>());
			Assert.That(bulk.RowCount, Is.EqualTo(2));
		}

		Assert.That(p.Transaction, Is.Not.Null);
		Assert.That((await _RunAsync(ip, "SELECT count(*) FROM target")).Tables[0].Rows[0][0], Is.EqualTo(3L));
		await p.RollbackAsync();
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: catalog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the folders of the database and of a schema.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_Folders()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalogItem db = _Provider!.Catalog.Items[0];

		Assert.That(db.QualifiedName, Is.Empty);
		Assert.That((await db.GetChildrenAsync()).Select(m => m.Name),
					Is.EqualTo(new[] { "Schemas", "Extensions", "Casts", "Languages", "Event Triggers", "Publications", "Subscriptions", "Foreign Data" }));
		Assert.That(_Provider.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { db.Name, "Databases", "Users", "Roles", "Tablespaces" }));
		Assert.That((await _PathAsync(db, "Schemas", "pg_catalog")).Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(schema.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.False);
		Assert.That((await schema.GetChildrenAsync()).Select(m => m.Name),
					Is.EqualTo(new[] { "Tables", "Views", "Materialized Views", "Foreign Tables", "Sequences", "Functions", "Trigger Functions", "Procedures", "Aggregates",
									   "Types", "Domains", "Collations", "Operators", "Text Search" }));
		Assert.That(await _NamesAsync(await _PathAsync(schema, "Text Search")), Is.EqualTo(new[] { "Configurations", "Dictionaries", "Parsers", "Templates" }));
		Assert.That(await _NamesAsync(await _ChildAsync(db, "Extensions")), Does.Contain("plpgsql"));
	}


	/// <summary>Tests the objects in the folders of a schema.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_SchemaObjects()
	{
		ICatalogItem schema = await _OpenCatalogAsync();

		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Tables")), Is.EqualTo(new[] { "Order Item", "article", "heap", "measure", "nokey" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Views")), Is.EqualTo(new[] { "article_note" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Materialized Views")), Is.EqualTo(new[] { "article_count" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Sequences")), Is.EqualTo(new[] { "Order Item_id_seq", "article_id_seq", "counter" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Functions")), Is.EqualTo(new[] { "add(x integer, y integer)", "add(x text, y text)" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Trigger Functions")), Is.EqualTo(new[] { "touch()" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Procedures")), Is.EqualTo(new[] { "reset(IN x integer)" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Aggregates")), Is.EqualTo(new[] { "total(integer)" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Types")), Is.EqualTo(new[] { "floatrange", "mood", "pair" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Domains")), Is.EqualTo(new[] { "posint" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Collations")), Is.EqualTo(new[] { "german", "plain" }));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Operators")), Is.EqualTo(new[] { "=== (integer, integer)" }));
		Assert.That(await _NamesAsync(await _PathAsync(schema, "Text Search", "Configurations")), Is.EqualTo(new[] { "search" }));
		Assert.That(await _NamesAsync(await _PathAsync(schema, "Text Search", "Dictionaries")), Is.EqualTo(new[] { "words" }));

		ICatalogItem function = await _PathAsync(schema, "Functions", "add");
		Assert.That(function.QualifiedName, Is.EqualTo(_Schema + ".add(x integer, y integer)"));
		Assert.That(await _PropertyAsync(function, "volatility"), Is.EqualTo("IMMUTABLE"));
		Assert.That(await _PropertyAsync(await _PathAsync(schema, "Sequences", "counter"), "maximum"), Is.EqualTo(99L));
		Assert.That(await _PropertyAsync(await _PathAsync(schema, "Sequences", "article_id_seq"), "identity"), Is.True);
		Assert.That(await _PropertyAsync(await _PathAsync(schema, "Sequences", "Order Item_id_seq"), "ownedby"), Is.EqualTo(_Schema + ".\"Order Item\".id"));
		Assert.That(await _PropertyAsync(await _PathAsync(schema, "Types", "mood"), "values"), Is.EqualTo("sad, ok, happy"));
		Assert.That((await _PathAsync(schema, "Domains", "posint")).Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(await _PropertyAsync(await _PathAsync(schema, "Collations", "german"), "provider"), Is.EqualTo("icu"));
	}


	/// <summary>Tests columns, constraints, indexes and triggers of a table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_TableParts()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ITableItem article = (ITableItem) await _PathAsync(schema, "Tables", "article");

		Assert.That(article.QualifiedName, Is.EqualTo(_Schema + ".article"));
		Assert.That(await _NamesAsync(article), Is.EqualTo(new[] { "Columns", "Constraints", "Indexes", "Triggers", "Rules", "Policies", "Referenced by" }));
		IReadOnlyList<IColumnItem> columns = await article.GetColumnsAsync();
		Assert.That(columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "price", "double_price" }));
		Assert.That(columns[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY) && columns[0].Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(columns[1].Flags.HasFlag(CatalogItemFlag.UNIQUE) && columns[1].Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(columns[3].Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(await _PropertyAsync(columns[1], "comment"), Is.EqualTo("Name of the article"));
		Assert.That(await _PropertyAsync(columns[2], "datatype"), Is.EqualTo("numeric(10,2)"));
		Assert.That(await columns[0].GetDefinitionAsync(), Is.EqualTo("ALTER TABLE " + _Schema + ".article\n    ADD COLUMN id integer GENERATED ALWAYS AS IDENTITY NOT NULL;\n"));
		Assert.That(await columns[1].GetDefinitionAsync(), Does.EndWith("ADD COLUMN name text NOT NULL;\n\nCOMMENT ON COLUMN " + _Schema + ".article.name IS 'Name of the article';\n"));
		Assert.That(await columns[3].GetDefinitionAsync(), Does.Contain("double_price numeric GENERATED ALWAYS AS ((price * (2)::numeric)) STORED;"));

		Assert.That(await _NamesAsync(await _ChildAsync(article, "Constraints")), Is.EqualTo(new[] { "article_pkey", "article_name_key", "price_positive" }));
		Assert.That(await _NamesAsync(await _ChildAsync(article, "Indexes")), Is.EqualTo(new[] { "article_name_key", "article_pkey" }));
		Assert.That(await _NamesAsync(await _ChildAsync(article, "Triggers")), Is.EqualTo(new[] { "article_touch" }));
		Assert.That(await _PropertyAsync(await _PathAsync(article, "Triggers", "article_touch"), "function"), Is.EqualTo(_Schema + ".touch"));
		Assert.That(await _PropertyAsync(article, "comment"), Is.EqualTo("Articles"));

		ITableItem order = (ITableItem) await _PathAsync(schema, "Tables", "Order Item");
		Assert.That(order.QualifiedName, Is.EqualTo(_Schema + ".\"Order Item\""));
		Assert.That(order.HasForeignKeys, Is.True);
		IColumnItem fk = (await order.GetColumnsAsync())[1];
		Assert.That(fk.Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);
		Assert.That(await _PropertyAsync(fk, "references"), Does.Contain("article"));
		ICatalogItem index = await _PathAsync(order, "Indexes", "order_note");
		Assert.That(await _PropertyAsync(index, "predicate"), Is.EqualTo("note IS NOT NULL"));
		Assert.That(await _PropertyAsync(await _PathAsync(order, "Constraints", "Order Item_article_id_fkey"), "ondelete"), Is.EqualTo("CASCADE"));
	}


	/// <summary>Tests the key columns of tables with primary key, with unique index, without key and of partitioned tables.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_KeyColumns()
	{
		ICatalogItem schema = await _OpenCatalogAsync();

		Assert.That(await ((ITableItem) await _PathAsync(schema, "Tables", "article")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "id" }));
		Assert.That(await ((ITableItem) await _PathAsync(schema, "Tables", "nokey")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "x" }));
		Assert.That(await ((ITableItem) await _PathAsync(schema, "Tables", "heap")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "ctid" }));
		Assert.That(await ((ITableItem) await _PathAsync(schema, "Tables", "measure")).GetKeyColumnsAsync(), Is.EqualTo(new[] { "tableoid", "ctid" }));
		Assert.That(await ((ITableItem) await _PathAsync(schema, "Views", "article_note")).GetKeyColumnsAsync(), Is.Empty);
		Assert.That(((ITableItem) await _PathAsync(schema, "Views", "article_note")).IsUpdatable, Is.False);
	}


	/// <summary>Tests references between tables and views.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_References()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalogItem article = await _PathAsync(schema, "Tables", "article");

		IReferenceItem[] by = (await (await _ChildAsync(article, "Referenced by")).GetChildrenAsync()).Cast<IReferenceItem>().ToArray();
		Assert.That(by.Select(m => m.TargetQualifiedName), Is.EquivalentTo(new[] { _Schema + ".\"Order Item\"", _Schema + ".article_note", _Schema + ".article_count" }));
		IReferenceItem[] uses = (await (await _PathAsync(schema, "Views", "article_note", "Uses")).GetChildrenAsync()).Cast<IReferenceItem>().ToArray();
		Assert.That(uses.Select(m => m.TargetQualifiedName), Is.EquivalentTo(new[] { _Schema + ".\"Order Item\"", _Schema + ".article" }));
		Assert.That(await uses.Single(m => m.Name == "article").GetTargetAsync(), Is.SameAs(article));
	}


	/// <summary>Tests partitions and finding items.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_PartitionsAndFind()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalog catalog = _Provider!.Catalog;

		ICatalogItem measure = await _PathAsync(schema, "Tables", "measure");
		ICatalogItem leaf = await _PathAsync(measure, "Partitions", "measure_2024", "Partitions", "measure_2024_1");
		Assert.That(await _PropertyAsync(leaf, "partitionbound"), Is.EqualTo("FOR VALUES IN (1)"));
		Assert.That(await _PropertyAsync(measure, "partitionkey"), Is.EqualTo("RANGE (day)"));

		Assert.That(await catalog.FindAsync(_Schema + ".measure_2024_1", CatalogKind.Table), Is.SameAs(leaf));
		Assert.That(await catalog.FindAsync("article", CatalogKind.Table), Is.SameAs(await _PathAsync(schema, "Tables", "article")));
		Assert.That(await catalog.FindAsync(_Schema + ".\"Order Item\"", CatalogKind.Table), Is.Not.Null);
		Assert.That(await catalog.FindAsync(_Schema + ".article_note", CatalogKind.View), Is.Not.Null);
		Assert.That(await catalog.FindAsync(_Schema + ".article.name", CatalogKind.Column), Is.Not.Null);
		Assert.That(await catalog.FindAsync(_Schema + ".mood", CatalogKind.UserDefinedType), Is.Not.Null);
		Assert.That(await catalog.FindAsync(_Schema + ".missing", CatalogKind.Table), Is.Null);
		Assert.That(await catalog.FindAsync(_Schema, CatalogKind.Schema), Is.SameAs(schema));
	}


	/// <summary>Tests that the definitions of the objects recreate them: the schema is dropped, the definitions are executed and
	///          then give the same definitions again.</summary>
	/// <remarks>Sequences are owned by their columns at the end, after the tables have been created.</remarks>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_DefinitionsRecreate()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		string[][] paths = [["Types", "mood"], ["Types", "pair"], ["Types", "floatrange"], ["Domains", "posint"], ["Collations", "german"], ["Collations", "plain"],
							["Functions", "add"], ["Trigger Functions", "touch"], ["Procedures", "reset"], ["Aggregates", "total"], ["Operators", "==="],
							["Sequences", "counter"], ["Sequences", "Order Item_id_seq"], ["Tables", "article"], ["Tables", "Order Item"], ["Tables", "nokey"], ["Tables", "measure"],
							["Tables", "measure", "Partitions", "measure_2024"], ["Tables", "measure", "Partitions", "measure_2024", "Partitions", "measure_2024_1"],
							["Views", "article_note"], ["Materialized Views", "article_count"],
							["Text Search", "Configurations", "search"], ["Text Search", "Dictionaries", "words"]];
		List<string> definitions = new();
		foreach(string[] i in paths) { definitions.Add((await (await _PathAsync(schema, i)).GetDefinitionAsync())!); }
		string schemaDefinition = (await schema.GetDefinitionAsync())!;
		Assert.That(schemaDefinition, Does.StartWith("CREATE SCHEMA " + _Schema + " AUTHORIZATION "));
		Assert.That(definitions[13], Does.Contain("GENERATED ALWAYS AS IDENTITY").And.Contain("CONSTRAINT price_positive CHECK").And.Contain("COMMENT ON COLUMN"));

		await _ExecuteAsync(_Provider!, "DROP SCHEMA " + _Schema + " CASCADE");
		string[] lines = string.Join("\n", definitions).Split('\n');
		string script = (schemaDefinition + "\n" + string.Join("\n", lines.Where(m => !m.StartsWith("ALTER SEQUENCE"))) + "\n" +
						 string.Join("\n", lines.Where(m => m.StartsWith("ALTER SEQUENCE"))));
		await _ExecuteAsync(_Provider!, script);
		ICatalogItem before = schema;
		_Provider!.Catalog.Invalidate();

		schema = await _PathAsync(_Provider.Catalog.Items[0], "Schemas", _Schema);
		Assert.That(schema, Is.Not.SameAs(before));
		for(int i = 0; i < paths.Length; i++)
		{
			Assert.That(await (await _PathAsync(schema, paths[i])).GetDefinitionAsync(), Is.EqualTo(definitions[i]), string.Join("/", paths[i]));
		}
	}


	/// <summary>Tests that catalog scripts run with the search path of the connection, while definitions name the schema.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_ScriptSearchPath()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) _Provider!.Catalog;

		await catalog.ExecuteScriptAsync(["CREATE TABLE later (id int REFERENCES article (id))"]);
		catalog.Invalidate();
		ICatalogItem later = await _PathAsync(catalog.Items[0], "Schemas", _Schema, "Tables", "later");
		Assert.That(await later.GetDefinitionAsync(), Does.Contain("REFERENCES " + _Schema + ".article(id)"));
		Assert.That(await catalog.FindAsync("later", CatalogKind.Table), Is.SameAs(later));
	}


	/// <summary>Tests that invalidating the catalog, the database or a schema loads new objects: the explorer refreshes this way
	///		  after DDL statements.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_Invalidate()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalog catalog = _Provider!.Catalog;
		ICatalogItem db = catalog.Items[0];
		string other = _Schema + "_other";

		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Views")), Is.EqualTo(new[] { "article_note" }));
		await _ExecuteAsync(_Provider, "CREATE VIEW " + _Schema + ".second AS SELECT 1 AS x; CREATE SCHEMA " + other);
		try
		{
			schema.Invalidate();
			Assert.That(await _NamesAsync(await _ChildAsync(schema, "Views")), Is.EqualTo(new[] { "article_note", "second" }));

			db.Invalidate();
			Assert.That(await _NamesAsync(await _ChildAsync(db, "Schemas")), Does.Contain(other));

			await _ExecuteAsync(_Provider, "DROP VIEW " + _Schema + ".second");
			catalog.Invalidate();
			Assert.That(catalog.Items[0], Is.Not.SameAs(db));
			Assert.That(await _NamesAsync(await _PathAsync(catalog.Items[0], "Schemas", _Schema, "Views")), Is.EqualTo(new[] { "article_note" }));
		}
		finally { await _ExecuteAsync(_Provider, "DROP SCHEMA " + other); }
	}


	/// <summary>Tests that the properties and definitions of the system schemas can be read.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog_SystemSchemas()
	{
		await _OpenAsync();
		ICatalogItem db = _Provider!.Catalog.Items[0];

		Assert.That(await _PropertyAsync(db, "serverversion"), Does.StartWith((await _ExecuteAsync(_Provider, "SHOW server_version")).Tables[0].Rows[0][0]!.ToString()!.Split(' ')[0]));
		Assert.That(await db.GetDefinitionAsync(), Does.StartWith("CREATE DATABASE "));
		foreach(string name in new[] { "pg_catalog", "information_schema" })
		{
			Queue<ICatalogItem> queue = new(await (await _PathAsync(db, "Schemas", name)).GetChildrenAsync());
			int count = 0;
			while(queue.TryDequeue(out ICatalogItem? item))
			{
				if(item.Kind == CatalogKind.Folder)
				{
					IReadOnlyList<ICatalogItem> children = await item.GetChildrenAsync();
					foreach(ICatalogItem i in children.Take(25)) { queue.Enqueue(i); }
					continue;
				}
				await item.GetPropertiesAsync();
				Assert.That(await item.GetDefinitionAsync(), Is.Not.Null.And.Not.Empty, item.QualifiedName);
				Assert.That(item.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True, item.QualifiedName);
				count++;
			}
			Assert.That(count, Is.GreaterThan(20), name);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: actions                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keys of the actions of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item)
	{
		return item.Actions.Select(m => m.Key).ToArray();
	}


	/// <summary>Gets an action of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="key">Key.</param>
	/// <returns>Returns the action.</returns>
	private static ICatalogAction _Action(ICatalogItem item, string key)
	{
		ICatalogAction? rval = item.Actions.FirstOrDefault(m => m.Key == key);
		Assert.That(rval, Is.Not.Null, key + " of " + item.QualifiedName + ": " + string.Join(", ", _Keys(item)));
		return rval!;
	}


	/// <summary>Tests which actions the kinds of objects have.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Actions_Kinds()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		string[] drop = ["drop", "drop.cascade"];

		Assert.That(_Keys(schema), Is.EqualTo(drop));
		Assert.That(_Keys(await _PathAsync(schema, "Tables", "article")), Is.EqualTo(drop.Concat(["truncate", "vacuum", "analyze", "reindex"])));
		Assert.That(_Keys(await _PathAsync(schema, "Tables", "measure")), Is.EqualTo(drop.Concat(["truncate", "vacuum", "analyze"])));
		Assert.That(_Keys(await _PathAsync(schema, "Views", "article_note")), Is.EqualTo(drop));
		Assert.That(_Keys(await _PathAsync(schema, "Materialized Views", "article_count")),
					Is.EqualTo(drop.Concat(["vacuum", "analyze", "reindex", "refresh", "refresh.concurrently"])));
		Assert.That(_Keys(await _PathAsync(schema, "Tables", "article", "Columns", "name")), Is.EqualTo(drop));
		Assert.That(_Keys(await _PathAsync(schema, "Views", "article_note", "Columns", "name")), Is.Empty);
		Assert.That(_Keys(await _PathAsync(schema, "Tables", "article", "Constraints", "price_positive")), Is.EqualTo(drop));
		Assert.That(_Keys(await _PathAsync(schema, "Tables", "article", "Indexes", "article_pkey")), Is.EqualTo(new[] { "reindex" }));
		Assert.That(_Keys(await _PathAsync(schema, "Tables", "Order Item", "Indexes", "order_note")), Is.EqualTo(drop.Append("reindex")));
		Assert.That(_Keys(await _PathAsync(schema, "Tables", "article", "Triggers", "article_touch")), Is.EqualTo(drop.Append("disable")));
		foreach(string i in new[] { "Sequences", "Functions", "Trigger Functions", "Procedures", "Aggregates", "Types", "Domains", "Collations", "Operators" })
		{
			foreach(ICatalogItem j in await (await _ChildAsync(schema, i)).GetChildrenAsync()) { Assert.That(_Keys(j), Is.EqualTo(drop), j.QualifiedName); }
		}

		Assert.That(((IRenameableItem) await _PathAsync(schema, "Operators", "=== (integer, integer)")).CanRename, Is.False);
		Assert.That(((IRenameableItem) await _PathAsync(schema, "Functions", "add(x integer, y integer)")).CanRename, Is.True);

		ICatalogItem system = await _PathAsync(_Provider!.Catalog.Items[0], "Schemas", "pg_catalog");
		Assert.That(_Keys(system), Is.Empty);
		Assert.That(((IRenameableItem) system).CanRename, Is.False);
		ICatalogItem pgClass = await _PathAsync(system, "Tables", "pg_class");
		Assert.That(_Keys(pgClass), Is.Empty);
		Assert.That(_Keys(await _PathAsync(pgClass, "Columns", "relname")), Is.Empty);
		Assert.That(((IRenameableItem) pgClass).CanRename, Is.False);
		Assert.That(_Keys((await (await _ChildAsync(system, "Functions")).GetChildrenAsync())[0]), Is.Empty);
	}


	/// <summary>Tests the SQL of the drop actions: routines with their signature, triggers with their table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Actions_DropSql()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		string s = _Schema;

		ICatalogItem add = await _PathAsync(schema, "Functions", "add(x integer, y integer)");
		Assert.That(_Action(add, "drop").GetSql(add), Is.EqualTo("DROP FUNCTION " + s + ".add(x integer, y integer)"));
		Assert.That(_Action(add, "drop.cascade").GetSql(add), Is.EqualTo("DROP FUNCTION " + s + ".add(x integer, y integer) CASCADE"));
		ICatalogItem total = await _PathAsync(schema, "Aggregates", "total(integer)");
		Assert.That(_Action(total, "drop").GetSql(total), Is.EqualTo("DROP AGGREGATE " + s + ".total(integer)"));
		ICatalogItem reset = await _PathAsync(schema, "Procedures", "reset(IN x integer)");
		Assert.That(_Action(reset, "drop").GetSql(reset), Is.EqualTo("DROP PROCEDURE " + s + ".reset(IN x integer)"));
		ICatalogItem trigger = await _PathAsync(schema, "Tables", "article", "Triggers", "article_touch");
		Assert.That(_Action(trigger, "drop").GetSql(trigger), Is.EqualTo("DROP TRIGGER article_touch ON " + s + ".article"));
		ICatalogItem column = await _PathAsync(schema, "Tables", "Order Item", "Columns", "note");
		Assert.That(_Action(column, "drop").GetSql(column), Is.EqualTo("ALTER TABLE " + s + ".\"Order Item\" DROP COLUMN note"));
		ICatalogItem constraint = await _PathAsync(schema, "Tables", "article", "Constraints", "price_positive");
		Assert.That(_Action(constraint, "drop").GetSql(constraint), Is.EqualTo("ALTER TABLE " + s + ".article DROP CONSTRAINT price_positive"));
		ICatalogItem view = await _PathAsync(schema, "Materialized Views", "article_count");
		Assert.That(_Action(view, "drop").GetSql(view), Is.EqualTo("DROP MATERIALIZED VIEW " + s + ".article_count"));
		Assert.That(_Action(view, "refresh.concurrently").GetSql(view), Is.EqualTo("REFRESH MATERIALIZED VIEW CONCURRENTLY " + s + ".article_count"));
		ICatalogItem op = await _PathAsync(schema, "Operators", "=== (integer, integer)");
		Assert.That(_Action(op, "drop").GetSql(op), Is.EqualTo("DROP OPERATOR " + s + ".===(integer, integer)"));
		ICatalogItem config = await _PathAsync(schema, "Text Search", "Configurations", "search");
		Assert.That(_Action(config, "drop").GetSql(config), Is.EqualTo("DROP TEXT SEARCH CONFIGURATION " + s + ".search"));
	}


	/// <summary>Tests that the confirmations of the drop actions list the dependent objects.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Actions_DropNotice()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		await _ExecuteAsync(_Provider!, "CREATE TABLE feeling (m mood[], c int DEFAULT nextval('counter')); CREATE VIEW article_names AS SELECT name FROM article_note; " +
										"CREATE FUNCTION first_article() RETURNS article LANGUAGE sql AS 'SELECT * FROM article LIMIT 1'");
		schema.Invalidate();

		ICatalogItem article = await _PathAsync(schema, "Tables", "article");
		string? restrict = await _Action(article, "drop").GetNoticeAsync(article), cascade = await _Action(article, "drop.cascade").GetNoticeAsync(article);
		Assert.That(restrict, Does.Contain("Drop Cascade").And.Contain("view " + _Schema + ".article_note").And.Contain("view " + _Schema + ".article_names")
								  .And.Contain("Order Item_article_id_fkey").And.Contain("first_article"));
		Assert.That(restrict, Does.Not.Contain("article_pkey").And.Not.Contain("price_positive").And.Not.Contain("article_touch"));
		Assert.That(cascade, Does.StartWith("The following objects depend on it and are dropped too:").And.Contain("article_names"));

		ICatalogItem heap = await _PathAsync(schema, "Tables", "heap");
		Assert.That(await _Action(heap, "drop").GetNoticeAsync(heap), Is.Null);
		Assert.That(await _Action(heap, "drop.cascade").GetNoticeAsync(heap), Is.EqualTo("No other objects depend on it."));

		ICatalogItem name = await _PathAsync(schema, "Tables", "article", "Columns", "name");
		Assert.That(await _Action(name, "drop").GetNoticeAsync(name), Does.Contain("article_note"));
		ICatalogItem price = await _PathAsync(schema, "Tables", "article", "Columns", "price");
		Assert.That(await _Action(price, "drop").GetNoticeAsync(price), Does.Contain("column double_price of table " + _Schema + ".article").And.Not.Contain("article_note")
																			   .And.Not.Contain("price_positive"));

		ICatalogItem key = await _PathAsync(schema, "Tables", "article", "Constraints", "article_pkey");
		Assert.That(await _Action(key, "drop").GetNoticeAsync(key), Does.Contain("Order Item_article_id_fkey"));
		ICatalogItem mood = await _PathAsync(schema, "Types", "mood");
		Assert.That(await _Action(mood, "drop").GetNoticeAsync(mood), Does.Contain("column m of table " + _Schema + ".feeling"));
		ICatalogItem counter = await _PathAsync(schema, "Sequences", "counter");
		Assert.That(await _Action(counter, "drop").GetNoticeAsync(counter), Does.Contain("default value for column c of table " + _Schema + ".feeling"));
		ICatalogItem touch = await _PathAsync(schema, "Trigger Functions", "touch()");
		Assert.That(await _Action(touch, "drop").GetNoticeAsync(touch), Does.Contain("trigger article_touch on table " + _Schema + ".article"));
		Assert.That(await _Action(schema, "drop.cascade").GetNoticeAsync(schema), Does.Contain("table " + _Schema + ".heap").And.Contain("and ").And.Contain(" more"));
	}


	/// <summary>Tests that the actions are executed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Actions_Execute()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalogItem tables = await _ChildAsync(schema, "Tables");
		await _ExecuteAsync(_Provider!, "INSERT INTO article (name) VALUES ('a'), ('b')");

		ICatalogItem article = await _ChildAsync(tables, "article");
		foreach(string i in new[] { "vacuum", "analyze", "reindex" }) { await _Action(article, i).ExecuteAsync(article); }
		ICatalogItem count = await _PathAsync(schema, "Materialized Views", "article_count");
		await _Action(count, "refresh").ExecuteAsync(count);
		Assert.That((await _ExecuteAsync(_Provider!, "SELECT n FROM article_count")).Tables[0].Rows[0][0], Is.EqualTo(2L));
		await Assert.ThrowsAsync<PostgresException>(async () => await _Action(count, "refresh.concurrently").ExecuteAsync(count));
		await _ExecuteAsync(_Provider!, "CREATE UNIQUE INDEX article_count_n ON article_count (n)");
		await _Action(count, "refresh.concurrently").ExecuteAsync(count);

		ICatalogItem trigger = await _PathAsync(article, "Triggers", "article_touch");
		await _Action(trigger, "disable").ExecuteAsync(trigger);
		trigger = await _PathAsync(article, "Triggers", "article_touch");
		Assert.That(trigger.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		await _Action(trigger, "enable").ExecuteAsync(trigger);
		Assert.That((await _PathAsync(article, "Triggers", "article_touch")).Flags.HasFlag(CatalogItemFlag.INVALID), Is.False);

		await _Action(await _ChildAsync(tables, "heap"), "drop").ExecuteAsync(await _ChildAsync(tables, "heap"));
		Assert.That(await _NamesAsync(tables), Does.Not.Contain("heap"));

		PostgresException? error = await Assert.ThrowsAsync<PostgresException>(async () => await _Action(article, "drop").ExecuteAsync(article));
		Assert.That(error!.SqlState, Is.EqualTo(PostgresErrorCodes.DependentObjectsStillExist));
		Assert.That((await Assert.ThrowsAsync<PostgresException>(async () => await _Action(article, "truncate").ExecuteAsync(article)))!.SqlState, Is.EqualTo(PostgresErrorCodes.FeatureNotSupported));
		ICatalogItem item = await _ChildAsync(tables, "Order Item");
		await _ExecuteAsync(_Provider!, "INSERT INTO \"Order Item\" (article_id) SELECT id FROM article");
		await _Action(item, "truncate").ExecuteAsync(item);
		Assert.That((await _ExecuteAsync(_Provider!, "SELECT count(*) FROM \"Order Item\"")).Tables[0].Rows[0][0], Is.EqualTo(0L));

		ICatalogItem price = await _PathAsync(article, "Columns", "price");
		await _Action(price, "drop.cascade").ExecuteAsync(price);
		Assert.That(await _NamesAsync(await _ChildAsync(article, "Columns")), Is.EqualTo(new[] { "id", "name" }));

		await _Action(article, "drop.cascade").ExecuteAsync(article);
		Assert.That(await _NamesAsync(tables), Does.Not.Contain("article"));
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Views")), Is.Empty);
		Assert.That(await _NamesAsync(await _PathAsync(schema, "Tables", "Order Item", "Constraints")), Is.EqualTo(new[] { "Order Item_pkey" }));

		ICatalogItem add = await _PathAsync(schema, "Functions", "add(x integer, y integer)");
		await _Action(add, "drop").ExecuteAsync(add);
		Assert.That(await _NamesAsync(await _ChildAsync(schema, "Functions")), Is.EqualTo(new[] { "add(x text, y text)" }));
	}


	/// <summary>Tests that objects are renamed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rename_Objects()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		string s = _Schema;

		async Task<ICatalogItem> Rename(string name, params string[] path)
		{
			IRenameableItem item = (IRenameableItem) await _PathAsync(schema, path);
			Assert.That(item.CanRename, Is.True, item.QualifiedName);
			await item.RenameAsync(name);
			schema.Invalidate();
			return await _PathAsync(schema, path[..^1]);
		}

		IRenameableItem article = (IRenameableItem) await _PathAsync(schema, "Tables", "article");
		Assert.That(await article.GetRenameStatementsAsync("article"), Is.Empty);
		Assert.That(await article.GetRenameStatementsAsync("Article"), Is.EqualTo(new[] { "ALTER TABLE " + s + ".article RENAME TO \"Article\"" }));
		await Assert.ThrowsAsync<ArgumentException>(async () => await article.GetRenameStatementsAsync(" "));
		IRenameableItem add = (IRenameableItem) await _PathAsync(schema, "Functions", "add(x integer, y integer)");
		Assert.That(await add.GetRenameStatementsAsync("plus"), Is.EqualTo(new[] { "ALTER FUNCTION " + s + ".add(x integer, y integer) RENAME TO plus" }));
		IRenameableItem trigger = (IRenameableItem) await _PathAsync(schema, "Tables", "article", "Triggers", "article_touch");
		Assert.That(await trigger.GetRenameStatementsAsync("t"), Is.EqualTo(new[] { "ALTER TRIGGER article_touch ON " + s + ".article RENAME TO t" }));
		IRenameableItem view = (IRenameableItem) await _PathAsync(schema, "Views", "article_note", "Columns", "note");
		Assert.That(await view.GetRenameStatementsAsync("text"), Is.EqualTo(new[] { "ALTER VIEW " + s + ".article_note RENAME COLUMN note TO text" }));

		Assert.That(await _NamesAsync(await Rename("Article Item", "Tables", "Order Item")), Does.Contain("Article Item"));
		Assert.That(await _NamesAsync(await Rename("title", "Tables", "article", "Columns", "name")), Does.Contain("title"));
		Assert.That(await _NamesAsync(await Rename("price_check", "Tables", "article", "Constraints", "price_positive")), Does.Contain("price_check"));
		Assert.That(await _NamesAsync(await Rename("note_lower", "Tables", "Article Item", "Indexes", "order_note")), Does.Contain("note_lower"));
		Assert.That(await _NamesAsync(await Rename("touch_article", "Tables", "article", "Triggers", "article_touch")), Does.Contain("touch_article"));
		Assert.That(await _NamesAsync(await Rename("plus", "Functions", "add(x integer, y integer)")), Does.Contain("plus(x integer, y integer)"));
		Assert.That(await _NamesAsync(await Rename("sum_up", "Aggregates", "total(integer)")), Does.Contain("sum_up(integer)"));
		Assert.That(await _NamesAsync(await Rename("ticker", "Sequences", "counter")), Does.Contain("ticker"));
		Assert.That(await _NamesAsync(await Rename("feeling", "Types", "mood")), Does.Contain("feeling"));
		Assert.That(await _NamesAsync(await Rename("positive", "Domains", "posint")), Does.Contain("positive"));
		Assert.That(await _NamesAsync(await Rename("names", "Views", "article_note")), Does.Contain("names"));
		Assert.That(await _NamesAsync(await Rename("counts", "Materialized Views", "article_count")), Does.Contain("counts"));
		Assert.That(await _NamesAsync(await Rename("finder", "Text Search", "Configurations", "search")), Does.Contain("finder"));

		IRenameableItem renamed = (IRenameableItem) schema;
		string name = (s + "_renamed");
		await renamed.RenameAsync(name);
		_Schema = name;
		ICatalogItem db = _Provider!.Catalog.Items[0];
		db.Invalidate();
		Assert.That(await _NamesAsync(await _ChildAsync(db, "Schemas")), Does.Contain(name).And.Not.Contain(s));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: table definitions                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a table definition and checks that it gives no statements unchanged.</summary>
	/// <param name="schema">Schema item.</param>
	/// <param name="name">Table name.</param>
	/// <returns>Returns the definition.</returns>
	private async Task<PostgreSqlTableDefinition> _LoadTableAsync(ICatalogItem schema, string name)
	{
		PostgreSqlTableDefinition? rval = await PostgreSqlTableDefinition.LoadAsync(schema.Catalog, _Schema, name);
		Assert.That(rval, Is.Not.Null, name);
		Assert.That(rval!.Clone().GetStatements(rval), Is.Empty, name);
		return rval;
	}


	/// <summary>Executes the statements of a changed definition and reads the table again.</summary>
	/// <param name="schema">Schema item.</param>
	/// <param name="definition">Changed definition.</param>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the definition read again.</returns>
	private async Task<PostgreSqlTableDefinition> _ApplyAsync(ICatalogItem schema, PostgreSqlTableDefinition definition, PostgreSqlTableDefinition? original)
	{
		Assert.That(definition.GetError(original), Is.Null);
		await ((CatalogBase) schema.Catalog).ExecuteScriptAsync(definition.GetStatements(original));
		return await _LoadTableAsync(schema, definition.Name);
	}


	/// <summary>Tests that table definitions are read from the database.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TableDefinition_Load()
	{
		ICatalogItem schema = await _OpenCatalogAsync();

		PostgreSqlTableDefinition article = await _LoadTableAsync(schema, "article");
		Assert.That(article.QualifiedName, Is.EqualTo(_Schema + ".article"));
		Assert.That(article.Comment, Is.EqualTo("Articles"));
		Assert.That(article.ReadOnlyReason, Is.Null);
		Assert.That(article.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "price", "double_price" }));
		Assert.That(article.Columns.Select(m => m.Type), Is.EqualTo(new[] { "integer", "text", "numeric(10,2)", "numeric" }));
		Assert.That(article.Columns.Select(m => m.IsNotNull), Is.EqualTo(new[] { true, true, false, false }));
		Assert.That(article.Columns.Select(m => m.IsExisting), Is.All.True);
		Assert.That(article.Columns[0].Identity, Is.EqualTo(PostgreSqlIdentity.ALWAYS));
		Assert.That(article.Columns[1].Comment, Is.EqualTo("Name of the article"));
		Assert.That(article.Columns[2].Default, Is.EqualTo("0"));
		Assert.That(article.Columns[3].Generated, Does.Contain("price"));
		Assert.That(article.Columns[3].Default, Is.Null);
		Assert.That(article.PrimaryKey, Is.EqualTo(new[] { "id" }));
		Assert.That(article.PrimaryKeyName, Is.EqualTo("article_pkey"));
		Assert.That(article.Uniques.Select(m => m.ToSql()), Is.EqualTo(new[] { "CONSTRAINT article_name_key UNIQUE (name)" }));
		Assert.That(article.Checks.Select(m => m.Name), Is.EqualTo(new[] { "price_positive" }));
		Assert.That(article.Checks[0].Expression, Does.Contain("price >= "));
		Assert.That(article.ForeignKeys, Is.Empty);

		PostgreSqlTableDefinition item = await _LoadTableAsync(schema, "Order Item");
		Assert.That(item.Columns[0].Default, Does.StartWith("nextval("));
		Assert.That(item.Columns[2].Collation, Is.EqualTo("pg_catalog.\"C\""));
		Assert.That(item.ForeignKeys.Select(m => m.ToSql()), Is.EqualTo(new[] { "CONSTRAINT \"Order Item_article_id_fkey\" FOREIGN KEY (article_id) REFERENCES " + _Schema + ".article (id) ON DELETE CASCADE" }));

		PostgreSqlTableDefinition measure = await _LoadTableAsync(schema, "measure");
		Assert.That((measure.ReadOnlyReason, measure.PartitionStrategy), Is.EqualTo(((string?) null, "RANGE")), "Partitioned tables can be changed (PG12).");
		PostgreSqlTableDefinition partition = await _LoadTableAsync(schema, "measure_2024_1");
		Assert.That((partition.ReadOnlyReason, partition.PartitionOf), Is.EqualTo(((string?) null, _Schema + ".measure_2024")), "Partitions can be changed (PG12).");
		Assert.That(partition.Columns.All(m => m.IsInherited), Is.True);
		Assert.That(partition.GetError(partition), Is.Null);
		Assert.That(await PostgreSqlTableDefinition.LoadAsync(schema.Catalog, _Schema, "article_note"), Is.Null);
		Assert.That(await PostgreSqlTableDefinition.LoadAsync(schema.Catalog, _Schema, "missing"), Is.Null);

		PostgreSqlTableItem table = (PostgreSqlTableItem) await _PathAsync(schema, "Tables", "article");
		Assert.That((await table.GetTableDefinitionAsync())!.Columns, Has.Count.EqualTo(4));
	}


	/// <summary>Tests that new tables are created.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TableDefinition_Create()
	{
		ICatalogItem schema = await _OpenCatalogAsync();

		PostgreSqlTableDefinition simple = new(_Schema, "simple");
		simple.Columns.Add(new("id", "bigint") { Identity = PostgreSqlIdentity.BY_DEFAULT });
		simple.Columns.Add(new("Label", "varchar(20)") { IsNotNull = true, Default = "'x'", Collation = "\"C\"", Comment = "It's a label" });
		simple.PrimaryKey.Add("id");
		Assert.That(simple.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE TABLE " + _Schema + ".simple (\n    id bigint GENERATED BY DEFAULT AS IDENTITY,\n    \"Label\" varchar(20) COLLATE \"C\" DEFAULT 'x' NOT NULL,\n    PRIMARY KEY (id)\n)",
			"COMMENT ON COLUMN " + _Schema + ".simple.\"Label\" IS 'It''s a label'"
		}));
		PostgreSqlTableDefinition loaded = await _ApplyAsync(schema, simple, null);
		Assert.That(loaded.PrimaryKeyName, Is.EqualTo("simple_pkey"));
		Assert.That(loaded.Columns[1].Type, Is.EqualTo("character varying(20)"));
		Assert.That(loaded.Columns[1].Comment, Is.EqualTo("It's a label"));

		PostgreSqlTableDefinition full = new(_Schema, "Full Table") { Comment = "Everything", PrimaryKeyName = "full_key" };
		full.Columns.Add(new("a", "int") { IsNotNull = true });
		full.Columns.Add(new("b", "int"));
		full.Columns.Add(new("sum", "int") { Generated = "a + b" });
		full.Columns.Add(new("article", "int"));
		full.PrimaryKey.AddRange(["a", "b"]);
		full.Uniques.Add(new(["article", "b"]));
		full.Checks.Add(new("a > 0", "a_positive"));
		full.ForeignKeys.Add(new(["article"], "article", ["id"], "full_article") { OnDelete = "set null", OnUpdate = "NO ACTION" });
		full.ForeignKeys.Add(new(["article"], "article"));
		loaded = await _ApplyAsync(schema, full, null);
		Assert.That(loaded.Comment, Is.EqualTo("Everything"));
		Assert.That(loaded.PrimaryKeyName, Is.EqualTo("full_key"));
		Assert.That(loaded.PrimaryKey, Is.EqualTo(new[] { "a", "b" }));
		Assert.That(loaded.Columns[0].IsNotNull && loaded.Columns[1].IsNotNull, Is.True);
		Assert.That(loaded.Columns[2].Generated, Is.EqualTo("(a + b)"));
		Assert.That(loaded.Uniques.Single().Columns, Is.EqualTo(new[] { "article", "b" }));
		Assert.That(loaded.Checks.Single().Name, Is.EqualTo("a_positive"));
		Assert.That(loaded.ForeignKeys.Select(m => m.Name + ": " + m.OnDelete + "/" + m.OnUpdate), Is.EqualTo(new[] { "Full Table_article_fkey: /", "full_article: SET NULL/" }));
	}


	/// <summary>Tests that existing tables are changed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TableDefinition_Alter()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		string s = _Schema;
		await _ExecuteAsync(_Provider!, "INSERT INTO article (name, price) VALUES ('a', 1.5), ('b', 2); INSERT INTO heap VALUES (1, 10), (2, 20); " +
										"INSERT INTO \"Order Item\" (article_id, note) VALUES (1, '42')");

		PostgreSqlTableDefinition original = await _LoadTableAsync(schema, "article");
		PostgreSqlTableDefinition article = original.Clone();
		article.Name = "Article";
		article.Comment = null;
		article.RenameColumn(article.Columns[1], "title");
		article.Columns[1].Comment = "Title";
		article.Columns[0].Identity = PostgreSqlIdentity.BY_DEFAULT;
		article.Columns[2].Type = "numeric(12,3)";
		article.Columns[2].Default = "1";
		article.Columns[2].IsNotNull = true;
		article.Columns[3].Generated = null;
		article.Columns.Add(new("created", "date") { IsNotNull = true, Default = "CURRENT_DATE" });
		article.Uniques[0].Name = "article_title";
		article.Checks[0].Expression = "price > 0";
		article.PrimaryKeyName = "article_key";
		Assert.That(article.GetStatements(original), Is.EqualTo(new[]
		{
			"ALTER TABLE " + s + ".article RENAME TO \"Article\"",
			"ALTER TABLE " + s + ".\"Article\" DROP CONSTRAINT price_positive",
			"ALTER TABLE " + s + ".\"Article\" RENAME COLUMN name TO title",
			"ALTER TABLE " + s + ".\"Article\" RENAME CONSTRAINT article_pkey TO article_key",
			"ALTER TABLE " + s + ".\"Article\" RENAME CONSTRAINT article_name_key TO article_title",
			"ALTER TABLE " + s + ".\"Article\" ALTER COLUMN double_price DROP EXPRESSION",
			"ALTER TABLE " + s + ".\"Article\" ALTER COLUMN id SET GENERATED BY DEFAULT",
			"ALTER TABLE " + s + ".\"Article\" ALTER COLUMN price DROP DEFAULT",
			"ALTER TABLE " + s + ".\"Article\" ALTER COLUMN price TYPE numeric(12,3) USING price::numeric(12,3)",
			"ALTER TABLE " + s + ".\"Article\" ALTER COLUMN price SET DEFAULT 1",
			"ALTER TABLE " + s + ".\"Article\" ALTER COLUMN price SET NOT NULL",
			"ALTER TABLE " + s + ".\"Article\" ADD COLUMN created date DEFAULT CURRENT_DATE NOT NULL",
			"ALTER TABLE " + s + ".\"Article\" ADD CONSTRAINT price_positive CHECK (price > 0)",
			"COMMENT ON TABLE " + s + ".\"Article\" IS NULL",
			"COMMENT ON COLUMN " + s + ".\"Article\".title IS 'Title'"
		}));
		PostgreSqlTableDefinition loaded = await _ApplyAsync(schema, article, original);
		Assert.That(loaded.Comment, Is.Null);
		Assert.That(loaded.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "title", "price", "double_price", "created" }));
		Assert.That(loaded.Columns[0].Identity, Is.EqualTo(PostgreSqlIdentity.BY_DEFAULT));
		Assert.That(loaded.Columns[2].Type + " " + loaded.Columns[2].Default + " " + loaded.Columns[2].IsNotNull, Is.EqualTo("numeric(12,3) 1 True"));
		Assert.That(loaded.Columns[3].Generated, Is.Null);
		Assert.That(loaded.PrimaryKeyName, Is.EqualTo("article_key"));
		Assert.That(loaded.Uniques.Single().ToSql(), Is.EqualTo("CONSTRAINT article_title UNIQUE (title)"));
		Assert.That(loaded.Checks.Single().Expression, Does.Contain("price > "));
		Assert.That((await _ExecuteAsync(_Provider!, "SELECT string_agg(title || price || double_price, ',' ORDER BY id) FROM \"Article\"")).Tables[0].Rows[0][0], Is.EqualTo("a1.5003.00,b2.0004.00"));

		PostgreSqlTableDefinition step = loaded.Clone();
		step.Columns[0].Identity = PostgreSqlIdentity.NONE;
		step.Columns[0].Default = "0";
		step.Columns.RemoveAt(3);
		step.Uniques.Clear();
		step.Checks[0].Name = "positive";
		loaded = await _ApplyAsync(schema, step, loaded);
		Assert.That(loaded.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "title", "price", "created" }));
		Assert.That(loaded.Columns[0].Identity + " " + loaded.Columns[0].Default + " " + loaded.Columns[0].IsNotNull, Is.EqualTo("NONE 0 True"));
		Assert.That(loaded.Uniques, Is.Empty);
		Assert.That(loaded.Checks.Single().Name, Is.EqualTo("positive"));

		original = await _LoadTableAsync(schema, "heap");
		PostgreSqlTableDefinition heap = original.Clone();
		heap.Columns[0].Identity = PostgreSqlIdentity.ALWAYS;
		heap.Columns[1].Type = "text";
		heap.PrimaryKey.Add("x");
		heap.Uniques.Add(new(["y"], "heap_y"));
		heap.ForeignKeys.Add(new(["x"], s + ".\"Article\"", ["id"]) { OnDelete = "CASCADE" });
		loaded = await _ApplyAsync(schema, heap, original);
		Assert.That(loaded.Columns[0].Identity + " " + loaded.Columns[0].IsNotNull, Is.EqualTo("ALWAYS True"));
		Assert.That(loaded.Columns[1].Type, Is.EqualTo("text"));
		Assert.That(loaded.PrimaryKey, Is.EqualTo(new[] { "x" }));
		Assert.That(loaded.ForeignKeys.Single().OnDelete, Is.EqualTo("CASCADE"));

		heap = loaded.Clone();
		heap.RenameColumn(heap.Columns[0], "key");
		heap.PrimaryKey.Clear();
		heap.ForeignKeys[0].OnDelete = null;
		heap.Columns[0].Identity = PostgreSqlIdentity.NONE;
		heap.Columns[0].IsNotNull = false;
		loaded = await _ApplyAsync(schema, heap, loaded);
		Assert.That(loaded.PrimaryKey, Is.Empty);
		Assert.That(loaded.Columns[0].Name + " " + loaded.Columns[0].IsNotNull, Is.EqualTo("key False"));
		Assert.That(loaded.ForeignKeys.Single().Columns, Is.EqualTo(new[] { "key" }));
		Assert.That(loaded.ForeignKeys.Single().OnDelete, Is.Null);
		Assert.That(loaded.Uniques.Single().Name, Is.EqualTo("heap_y"));

		original = await _LoadTableAsync(schema, "Order Item");
		PostgreSqlTableDefinition item = original.Clone();
		item.Columns[2].Type = "varchar(50)";
		item.Columns[2].Collation = null;
		Assert.That(item.GetStatements(original), Is.EqualTo(new[] { "ALTER TABLE " + s + ".\"Order Item\" ALTER COLUMN note TYPE varchar(50) USING note::varchar(50)" }));
		PostgresException? error = await Assert.ThrowsAsync<PostgresException>(async () => await _ApplyAsync(schema, item, original));
		Assert.That(error!.SqlState, Is.EqualTo(PostgresErrorCodes.FeatureNotSupported));
		await _ExecuteAsync(_Provider!, "DROP VIEW article_note");
		loaded = await _ApplyAsync(schema, item, original);
		Assert.That(loaded.Columns[2].Type + " " + loaded.Columns[2].Collation, Is.EqualTo("character varying(50) "));
	}


	/// <summary>Tests the errors of table definitions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TableDefinition_Errors()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		PostgreSqlTableDefinition original = await _LoadTableAsync(schema, "article");

		string? Error(Action<PostgreSqlTableDefinition> change, bool create = false)
		{
			PostgreSqlTableDefinition rval = original.Clone();
			change(rval);
			return rval.GetError(create ? null : original);
		}

		Assert.That(Error(m => { }), Is.Null);
		Assert.That(Error(m => m.Name = " "), Is.EqualTo("The table needs a name."));
		Assert.That(Error(m => m.Columns.Add(new("", "int"))), Is.EqualTo("Every column needs a name."));
		Assert.That(Error(m => m.Columns.Add(new("name", "int"))), Is.EqualTo("There are two columns name."));
		Assert.That(Error(m => m.Columns.Add(new("x", " "))), Is.EqualTo("The column x needs a type."));
		Assert.That(Error(m => m.Columns[3].Default = "1"), Does.StartWith("The generated column double_price"));
		Assert.That(Error(m => m.Columns[0].Default = "1"), Does.StartWith("The identity column id"));
		Assert.That(Error(m => m.Columns.Reverse()), Does.StartWith("PostgreSQL cannot change the order"));
		Assert.That(Error(m => m.Columns.Reverse(), true), Is.Null);
		Assert.That(Error(m => m.Columns.Insert(0, new("x", "int"))), Does.StartWith("PostgreSQL cannot change the order"));
		Assert.That(Error(m => m.Columns.RemoveAt(1)), Does.Contain("refers to the column name"));
		Assert.That(Error(m => m.Columns[3].Generated = "price * 3"), Does.StartWith("PostgreSQL cannot change the expression of the column double_price"));
		Assert.That(Error(m => { m.Columns[2].Generated = "1"; m.Columns[2].Default = null; }), Does.StartWith("PostgreSQL cannot change the expression of the column price"));
		Assert.That(Error(m => m.Columns.Add(new("x", "int") { Generated = "price" })), Is.Null);
		Assert.That(Error(m => m.PrimaryKey.Add("missing")), Is.EqualTo("The primary key refers to the column missing, which the table does not have."));
		Assert.That(Error(m => m.Uniques.Add(new([]))), Is.EqualTo("A UNIQUE constraint needs columns."));
		Assert.That(Error(m => m.Checks.Add(new(" "))), Is.EqualTo("A CHECK constraint needs a condition."));
		Assert.That(Error(m => m.ForeignKeys.Add(new([], "x"))), Is.EqualTo("A foreign key needs columns."));
		Assert.That(Error(m => m.ForeignKeys.Add(new(["missing"], "x"))), Does.StartWith("A foreign key refers to the column missing"));
		Assert.That(Error(m => m.ForeignKeys.Add(new(["id"], " "))), Is.EqualTo("A foreign key needs the table it refers to."));
		Assert.That(Error(m => m.ForeignKeys.Add(new(["id"], "x", ["a", "b"]))), Is.EqualTo("A foreign key needs as many referenced columns as columns."));
		Assert.That(Error(m => m.Checks[0].Name = "article_pkey"), Is.EqualTo("There are two constraints article_pkey."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: index, view, sequence and trigger definitions                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that index definitions are read, changed and created again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task IndexDefinition_LoadAndChange()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalog catalog = schema.Catalog;
		string s = _Schema;
		await _ExecuteAsync(_Provider!, "CREATE INDEX complex ON article USING btree (lower(name) DESC NULLS LAST, name text_pattern_ops, name COLLATE \"C\", ((id + 1)) NULLS FIRST) " +
										"INCLUDE (price) WHERE price > 0; COMMENT ON INDEX complex IS 'Complex'; CREATE INDEX hashed ON article USING hash (name)");

		PostgreSqlIndexDefinition complex = (await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "complex"))!;
		Assert.That(complex.Table, Is.EqualTo("article"));
		Assert.That(complex.ReadOnlyReason, Is.Null);
		Assert.That(complex.Comment, Is.EqualTo("Complex"));
		Assert.That(complex.Where, Is.EqualTo("price > 0::numeric"));
		Assert.That(complex.Include, Is.EqualTo(new[] { "price" }));
		Assert.That(complex.Columns.Select(m => m.ToSql()), Is.EqualTo(new[] { "(lower(name)) DESC NULLS LAST", "name text_pattern_ops", "name COLLATE \"C\"", "((id + 1)) NULLS FIRST" }));
		Assert.That(complex.Clone().GetStatements(complex), Is.Empty);

		string create = complex.GetCreateStatement();
		Assert.That(create, Is.EqualTo("CREATE INDEX complex ON " + s + ".article (" + string.Join(", ", complex.Columns.Select(m => m.ToSql())) + ") INCLUDE (price) WHERE price > 0::numeric"));
		await _ExecuteAsync(_Provider!, "DROP INDEX complex");
		await ((CatalogBase) catalog).ExecuteScriptAsync(complex.GetStatements(null));
		PostgreSqlIndexDefinition again = (await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "complex"))!;
		Assert.That(again.GetCreateStatement(), Is.EqualTo(create));
		Assert.That(again.Comment, Is.EqualTo("Complex"));

		PostgreSqlIndexDefinition hashed = (await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "hashed"))!;
		Assert.That(hashed.Method, Is.EqualTo("hash"));
		Assert.That(hashed.GetCreateStatement(), Is.EqualTo("CREATE INDEX hashed ON " + s + ".article USING hash (name)"));
		Assert.That((await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "article_pkey"))!.ReadOnlyReason, Does.Contain("article_pkey"));
		Assert.That(await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "missing"), Is.Null);

		PostgreSqlIndexDefinition renamed = again.Clone();
		renamed.Name = "Complex Index";
		renamed.Comment = null;
		Assert.That(renamed.GetStatements(again), Is.EqualTo(new[] { "ALTER INDEX " + s + ".complex RENAME TO \"Complex Index\"", "COMMENT ON INDEX " + s + ".\"Complex Index\" IS NULL" }));

		PostgreSqlIndexDefinition changed = again.Clone();
		changed.Columns.RemoveAt(3);
		changed.Columns[0].IsDescending = false;
		changed.Where = null;
		changed.Include.Clear();
		changed.IsUnique = true;
		IReadOnlyList<string> statements = changed.GetStatements(again);
		Assert.That(statements, Is.EqualTo(new[] { "DROP INDEX " + s + ".complex", "CREATE UNIQUE INDEX complex ON " + s + ".article ((lower(name)), name text_pattern_ops, name COLLATE \"C\")",
												   "COMMENT ON INDEX " + s + ".complex IS 'Complex'" }));
		await ((CatalogBase) catalog).ExecuteScriptAsync(statements);
		Assert.That((await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "complex"))!.IsUnique, Is.True);

		PostgreSqlIndexDefinition created = new(s, "Order Item", "item_note") { Method = "gin" };
		created.Columns.Add(new PostgreSqlIndexColumn("to_tsvector('english'::regconfig, note)"));
		await ((CatalogBase) catalog).ExecuteScriptAsync(created.GetStatements(null));
		Assert.That((await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "item_note"))!.Columns.Single().Expression, Does.StartWith("to_tsvector("));

		Assert.That(new PostgreSqlIndexDefinition(s, "article", " ").GetError(null), Is.EqualTo("The index needs a name."));
		Assert.That(new PostgreSqlIndexDefinition(s, "article", "x").GetError(null), Is.EqualTo("The index needs at least one column or expression."));
		created.IsUnique = true;
		Assert.That(created.GetError(null), Is.EqualTo("Only B-tree indexes can be unique."));
		Assert.That(created.GetError((await PostgreSqlIndexDefinition.LoadAsync(catalog, s, "article_pkey"))!), Does.StartWith("The index belongs to the constraint"));
	}


	/// <summary>Tests that view definitions are read and changed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ViewDefinition_LoadAndChange()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalog catalog = schema.Catalog;
		string s = _Schema;
		await _ExecuteAsync(_Provider!, "INSERT INTO article (name, price) VALUES ('a', 1), ('b', 2); REFRESH MATERIALIZED VIEW article_count; " +
										"CREATE UNIQUE INDEX article_count_n ON article_count (n); COMMENT ON MATERIALIZED VIEW article_count IS 'Count'");

		PostgreSqlViewDefinition note = (await PostgreSqlViewDefinition.LoadAsync(catalog, s, "article_note"))!;
		Assert.That(note.IsMaterialized, Is.False);
		Assert.That(note.Query, Does.StartWith("SELECT a.name").And.Contain("JOIN " + s + ".\"Order Item\" o").And.Not.EndWith(";"));
		Assert.That(note.CheckOption, Is.Null);
		Assert.That(note.Clone().GetStatements(note), Is.Empty);

		PostgreSqlViewDefinition changed = note.Clone();
		changed.Name = "Article Note";
		changed.Query = "SELECT a.name, o.note, a.price FROM article a JOIN \"Order Item\" o ON o.article_id = a.id";
		changed.Comment = "Notes";
		Assert.That(changed.GetError(), Is.Null);
		Assert.That(changed.GetStatements(note), Is.EqualTo(new[]
		{
			"ALTER VIEW " + s + ".article_note RENAME TO \"Article Note\"",
			"CREATE OR REPLACE VIEW " + s + ".\"Article Note\" AS\nSELECT a.name, o.note, a.price FROM article a JOIN \"Order Item\" o ON o.article_id = a.id",
			"COMMENT ON VIEW " + s + ".\"Article Note\" IS 'Notes'"
		}));
		await ((CatalogBase) catalog).ExecuteScriptAsync(changed.GetStatements(note));
		note = (await PostgreSqlViewDefinition.LoadAsync(catalog, s, "Article Note"))!;
		Assert.That(note.Query, Does.Contain("a.price"));
		Assert.That(note.Comment, Is.EqualTo("Notes"));

		PostgreSqlViewDefinition cheap = new(s, "cheap") { Query = "SELECT * FROM article WHERE price < 10;", CheckOption = "local" };
		cheap.Columns.AddRange(["id", "name", "price", "twice"]);
		Assert.That(cheap.GetStatements(null).Single(), Is.EqualTo("CREATE VIEW " + s + ".cheap (id, name, price, twice) AS\nSELECT * FROM article WHERE price < 10\nWITH LOCAL CHECK OPTION"));
		await ((CatalogBase) catalog).ExecuteScriptAsync(cheap.GetStatements(null));
		PostgreSqlViewDefinition loaded = (await PostgreSqlViewDefinition.LoadAsync(catalog, s, "cheap"))!;
		Assert.That(loaded.CheckOption, Is.EqualTo("LOCAL"));
		Assert.That(loaded.Columns, Is.Empty);
		PostgreSqlViewDefinition plain = loaded.Clone();
		plain.CheckOption = null;
		await ((CatalogBase) catalog).ExecuteScriptAsync(plain.GetStatements(loaded));
		Assert.That((await PostgreSqlViewDefinition.LoadAsync(catalog, s, "cheap"))!.CheckOption, Is.Null);

		PostgreSqlViewDefinition count = (await PostgreSqlViewDefinition.LoadAsync(catalog, s, "article_count"))!;
		Assert.That(count.IsMaterialized && count.WithData, Is.True);
		Assert.That(count.Comment, Is.EqualTo("Count"));
		Assert.That(count.Clone().GetStatements(count), Is.Empty);
		PostgreSqlViewDefinition empty = count.Clone();
		empty.WithData = false;
		Assert.That(empty.GetStatements(count), Is.EqualTo(new[] { "REFRESH MATERIALIZED VIEW " + s + ".article_count WITH NO DATA" }));

		PostgreSqlViewDefinition requery = count.Clone();
		requery.Query = "SELECT count(*) AS n, max(price) AS top FROM article";
		IReadOnlyList<string> statements = requery.GetStatements(count);
		Assert.That(statements, Is.EqualTo(new[]
		{
			"DROP MATERIALIZED VIEW " + s + ".article_count",
			"CREATE MATERIALIZED VIEW " + s + ".article_count AS\nSELECT count(*) AS n, max(price) AS top FROM article\nWITH DATA",
			"CREATE UNIQUE INDEX article_count_n ON " + s + ".article_count (n)",
			"COMMENT ON MATERIALIZED VIEW " + s + ".article_count IS 'Count'"
		}));
		await ((CatalogBase) catalog).ExecuteScriptAsync(statements);
		Assert.That(Convert.ToDecimal((await _ExecuteAsync(_Provider!, "SELECT top FROM article_count")).Tables[0].Rows[0][0], CultureInfo.InvariantCulture), Is.EqualTo(2m));
		Assert.That((await PostgreSqlViewDefinition.LoadAsync(catalog, s, "article_count"))!._Indexes.Single().Name, Is.EqualTo("article_count_n"));

		(string[] columns, List<object?[]> rows) = await PostgreSqlViewDefinition.PreviewAsync(catalog, new PostgreSqlViewDefinition(s, "x") { Query = "SELECT name, price FROM article ORDER BY name;" }, 1);
		Assert.That(columns, Is.EqualTo(new[] { "name", "price" }));
		Assert.That(rows.Single(), Is.EqualTo(new object?[] { "a", 1m }));
		PostgreSqlViewDefinition named = new(s, "x") { Query = "SELECT name FROM article" };
		named.Columns.AddRange(["a", "b"]);
		await Assert.ThrowsAsync<InvalidOperationException>(async () => await PostgreSqlViewDefinition.PreviewAsync(catalog, named, 10));
		await Assert.ThrowsAsync<PostgresException>(async () => await PostgreSqlViewDefinition.PreviewAsync(catalog, new PostgreSqlViewDefinition(s, "x") { Query = "SELECT * FROM missing" }, 10));
		Assert.That((await PostgreSqlViewDefinition.PreviewAsync(catalog, new PostgreSqlViewDefinition(s, "x") { Query = "SELECT 1 AS one" }, 10)).Rows, Has.Count.EqualTo(1));

		Assert.That(new PostgreSqlViewDefinition(s, " ").GetError(), Is.EqualTo("The view needs a name."));
		Assert.That(new PostgreSqlViewDefinition(s, "x") { Query = " ; " }.GetError(), Is.EqualTo("Enter the query of the view."));
		Assert.That(new PostgreSqlViewDefinition(s, "x") { Query = "SELECT 1", CheckOption = "always" }.GetError(), Is.EqualTo("The check option is LOCAL or CASCADED."));
		Assert.That(await PostgreSqlViewDefinition.LoadAsync(catalog, s, "article"), Is.Null);
	}


	/// <summary>Tests that sequence definitions are read, created and changed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SequenceDefinition_LoadAndChange()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalog catalog = schema.Catalog;
		string s = _Schema;
		await _ExecuteAsync(_Provider!, "SELECT nextval('counter'); SELECT nextval('counter')");

		PostgreSqlSequenceDefinition counter = (await PostgreSqlSequenceDefinition.LoadAsync(catalog, s, "counter"))!;
		Assert.That(counter.DataType + " " + counter.Start + " " + counter.Increment + " " + counter.MinValue + " " + counter.MaxValue + " " + counter.Cache + " " + counter.Cycle,
					Is.EqualTo("integer 5 2 1 99 1 True"));
		Assert.That(counter.LastValue, Is.EqualTo(7));
		Assert.That(counter.OwnedBy, Is.Null);
		Assert.That(counter.ReadOnlyReason, Is.Null);
		Assert.That(counter.Clone().GetStatements(counter), Is.Empty);

		PostgreSqlSequenceDefinition item = (await PostgreSqlSequenceDefinition.LoadAsync(catalog, s, "Order Item_id_seq"))!;
		Assert.That(item.OwnedBy, Is.EqualTo(s + ".\"Order Item\".id"));
		Assert.That(item.ReadOnlyReason, Is.Null);
		PostgreSqlSequenceDefinition identity = (await PostgreSqlSequenceDefinition.LoadAsync(catalog, s, "article_id_seq"))!;
		Assert.That(identity.ReadOnlyReason, Does.Contain("identity column " + s + ".article.id"));
		Assert.That(identity.GetError(identity), Is.EqualTo(identity.ReadOnlyReason));

		PostgreSqlSequenceDefinition changed = counter.Clone();
		changed.Name = "Counter";
		changed.ChangeDataType("bigint");
		changed.Increment = 3;
		changed.MaxValue = null;
		changed.Cycle = false;
		changed.Restart = 10;
		changed.OwnedBy = s + ".heap.x";
		changed.Comment = "Tickets";
		Assert.That(changed.GetError(counter), Is.Null);
		Assert.That(changed.GetStatements(counter), Is.EqualTo(new[]
		{
			"ALTER SEQUENCE " + s + ".counter RENAME TO \"Counter\"",
			"ALTER SEQUENCE " + s + ".\"Counter\"\n    AS bigint\n    INCREMENT BY 3\n    NO MAXVALUE\n    RESTART WITH 10\n    NO CYCLE\n    OWNED BY " + s + ".heap.x",
			"COMMENT ON SEQUENCE " + s + ".\"Counter\" IS 'Tickets'"
		}));
		await ((CatalogBase) catalog).ExecuteScriptAsync(changed.GetStatements(counter));
		PostgreSqlSequenceDefinition loaded = (await PostgreSqlSequenceDefinition.LoadAsync(catalog, s, "Counter"))!;
		Assert.That(loaded.DataType + " " + loaded.Increment + " " + loaded.MaxValue + " " + loaded.Cycle + " " + loaded.OwnedBy, Is.EqualTo("bigint 3 " + long.MaxValue + " False " + s + ".heap.x"));
		Assert.That((await _ExecuteAsync(_Provider!, "SELECT nextval('\"Counter\"')")).Tables[0].Rows[0][0], Is.EqualTo(10L));

		PostgreSqlSequenceDefinition small = loaded.Clone();
		small.ChangeDataType("smallint");
		small.OwnedBy = null;
		Assert.That(small.MaxValue, Is.EqualTo(short.MaxValue));
		Assert.That(small.GetStatements(loaded)[0], Is.EqualTo("ALTER SEQUENCE " + s + ".\"Counter\"\n    AS smallint\n    MAXVALUE 32767\n    OWNED BY NONE"));
		await ((CatalogBase) catalog).ExecuteScriptAsync(small.GetStatements(loaded));

		PostgreSqlSequenceDefinition created = new(s, "down") { DataType = "integer", Increment = -1, Start = -5, Cache = 10 };
		Assert.That(created.GetStatements(null).Single(), Is.EqualTo("CREATE SEQUENCE " + s + ".down\n    AS integer\n    INCREMENT BY -1\n    START WITH -5\n    CACHE 10"));
		await ((CatalogBase) catalog).ExecuteScriptAsync(created.GetStatements(null));
		Assert.That((await _ExecuteAsync(_Provider!, "SELECT nextval('down')")).Tables[0].Rows[0][0], Is.EqualTo(-5L));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x").GetStatements(null), Is.EqualTo(new[] { "CREATE SEQUENCE " + s + ".x" }));

		Assert.That(new PostgreSqlSequenceDefinition(s, " ").GetError(null), Is.EqualTo("The sequence needs a name."));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x") { DataType = "text" }.GetError(null), Is.EqualTo("The data type is smallint, integer or bigint."));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x") { Increment = 0 }.GetError(null), Is.EqualTo("The increment cannot be 0."));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x") { Cache = 0 }.GetError(null), Is.EqualTo("The cache is at least 1."));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x") { DataType = "smallint", MaxValue = 100000 }.GetError(null), Is.EqualTo("The minimum and maximum must fit the data type."));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x") { MinValue = 5, MaxValue = 5 }.GetError(null), Is.EqualTo("The minimum must be less than the maximum."));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x") { Start = 0 }.GetError(null), Is.EqualTo("The start value must be between the minimum and the maximum."));
		Assert.That(new PostgreSqlSequenceDefinition(s, "x") { Restart = -1 }.GetError(null), Is.EqualTo("The restart value must be between the minimum and the maximum."));
	}


	/// <summary>Tests that trigger definitions are read, created and changed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TriggerDefinition_LoadAndChange()
	{
		ICatalogItem schema = await _OpenCatalogAsync();
		ICatalog catalog = schema.Catalog;
		string s = _Schema;

		PostgreSqlTriggerDefinition touch = (await PostgreSqlTriggerDefinition.LoadAsync(catalog, s, "article", "article_touch"))!;
		Assert.That(touch.Timing + " " + touch.Events + " " + touch.ForEachRow + " " + touch.Function, Is.EqualTo("BEFORE INSERT True " + s + ".touch"));
		Assert.That(touch.When, Is.Null);
		Assert.That(touch.Arguments, Is.Null);
		Assert.That(touch.ReadOnlyReason, Is.Null);
		Assert.That(touch.Clone().GetStatements(touch), Is.Empty);
		Assert.That(await PostgreSqlTriggerDefinition.GetFunctionsAsync(catalog), Does.Contain(s + ".touch"));

		PostgreSqlTriggerDefinition created = new(s, "article", "Check Price") { Timing = PostgreSqlTriggerTiming.BEFORE, Events = PostgreSqlTriggerEvents.INSERT | PostgreSqlTriggerEvents.UPDATE,
																				 When = "new.price > 100", Function = s + ".touch", Arguments = "'a', 'b''c', 3", Comment = "Expensive" };
		created.UpdateColumns.AddRange(["price", "name"]);
		Assert.That(created.GetError(null), Is.Null);
		Assert.That(created.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE TRIGGER \"Check Price\" BEFORE INSERT OR UPDATE OF price, name ON " + s + ".article\nFOR EACH ROW WHEN (new.price > 100)\nEXECUTE FUNCTION " + s + ".touch('a', 'b''c', 3)",
			"COMMENT ON TRIGGER \"Check Price\" ON " + s + ".article IS 'Expensive'"
		}));
		await ((CatalogBase) catalog).ExecuteScriptAsync(created.GetStatements(null));
		PostgreSqlTriggerDefinition loaded = (await PostgreSqlTriggerDefinition.LoadAsync(catalog, s, "article", "Check Price"))!;
		Assert.That(loaded.Events, Is.EqualTo(PostgreSqlTriggerEvents.INSERT | PostgreSqlTriggerEvents.UPDATE));
		Assert.That(loaded.UpdateColumns, Is.EquivalentTo(new[] { "price", "name" }));
		Assert.That(loaded.When, Is.EqualTo("new.price > 100::numeric"));
		Assert.That(loaded.Arguments, Is.EqualTo("'a', 'b''c', '3'"));
		Assert.That(loaded.Comment, Is.EqualTo("Expensive"));

		PostgreSqlTriggerDefinition renamed = loaded.Clone();
		renamed.Name = "check_price";
		Assert.That(renamed.GetStatements(loaded), Is.EqualTo(new[] { "ALTER TRIGGER \"Check Price\" ON " + s + ".article RENAME TO check_price" }));
		await ((CatalogBase) catalog).ExecuteScriptAsync(renamed.GetStatements(loaded));

		await _ExecuteAsync(_Provider!, "ALTER TABLE article DISABLE TRIGGER check_price");
		loaded = (await PostgreSqlTriggerDefinition.LoadAsync(catalog, s, "article", "check_price"))!;
		PostgreSqlTriggerDefinition after = loaded.Clone();
		after.Timing = PostgreSqlTriggerTiming.AFTER;
		after.Events = PostgreSqlTriggerEvents.DELETE;
		after.UpdateColumns.Clear();
		after.When = null;
		after.Arguments = null;
		after.ForEachRow = false;
		after.OldTable = "gone";
		Assert.That(after.GetStatements(loaded), Is.EqualTo(new[]
		{
			"DROP TRIGGER check_price ON " + s + ".article",
			"CREATE TRIGGER check_price AFTER DELETE ON " + s + ".article\nREFERENCING OLD TABLE AS gone\nFOR EACH STATEMENT\nEXECUTE FUNCTION " + s + ".touch()",
			"ALTER TABLE " + s + ".article DISABLE TRIGGER check_price",
			"COMMENT ON TRIGGER check_price ON " + s + ".article IS 'Expensive'"
		}));
		await ((CatalogBase) catalog).ExecuteScriptAsync(after.GetStatements(loaded));
		loaded = (await PostgreSqlTriggerDefinition.LoadAsync(catalog, s, "article", "check_price"))!;
		Assert.That(loaded.OldTable + " " + loaded.ForEachRow + " " + loaded._Enabled, Is.EqualTo("gone False D"));

		PostgreSqlTriggerDefinition instead = new(s, "article_note", "note_insert", true) { Timing = PostgreSqlTriggerTiming.INSTEAD_OF, Function = s + ".touch" };
		Assert.That(instead.GetError(null), Is.Null);
		await ((CatalogBase) catalog).ExecuteScriptAsync(instead.GetStatements(null));
		loaded = (await PostgreSqlTriggerDefinition.LoadAsync(catalog, s, "article_note", "note_insert"))!;
		Assert.That(loaded.IsView && (loaded.Timing == PostgreSqlTriggerTiming.INSTEAD_OF), Is.True);

		string? Error(Action<PostgreSqlTriggerDefinition> change, bool view = false)
		{
			PostgreSqlTriggerDefinition rval = new(s, "t", "x", view) { Function = "f" };
			change(rval);
			return rval.GetError(null);
		}

		Assert.That(Error(m => m.Name = " "), Is.EqualTo("The trigger needs a name."));
		Assert.That(Error(m => m.Events = PostgreSqlTriggerEvents.NONE), Is.EqualTo("The trigger needs at least one event."));
		Assert.That(Error(m => m.Function = " "), Is.EqualTo("The trigger needs a trigger function."));
		Assert.That(Error(m => m.Timing = PostgreSqlTriggerTiming.INSTEAD_OF), Is.EqualTo("INSTEAD OF triggers are only for views."));
		Assert.That(Error(m => { m.Timing = PostgreSqlTriggerTiming.INSTEAD_OF; m.When = "true"; }, true), Does.StartWith("INSTEAD OF triggers fire for each row"));
		Assert.That(Error(m => { }, true), Is.EqualTo("Row triggers of views are INSTEAD OF triggers."));
		Assert.That(Error(m => m.ForEachRow = false, true), Is.Null);
		Assert.That(Error(m => m.Events = PostgreSqlTriggerEvents.TRUNCATE), Is.EqualTo("TRUNCATE triggers fire for each statement."));
		Assert.That(Error(m => m.NewTable = "n"), Is.EqualTo("Transition tables are only for AFTER triggers."));
		Assert.That(Error(m => { m.Timing = PostgreSqlTriggerTiming.AFTER; m.OldTable = "o"; }), Is.EqualTo("The table of the old rows needs UPDATE or DELETE."));
		Assert.That(Error(m => { m.Timing = PostgreSqlTriggerTiming.AFTER; m.Events = PostgreSqlTriggerEvents.DELETE; m.NewTable = "n"; }), Is.EqualTo("The table of the new rows needs INSERT or UPDATE."));
		Assert.That(await PostgreSqlTriggerDefinition.LoadAsync(catalog, s, "article", "missing"), Is.Null);
	}
}
