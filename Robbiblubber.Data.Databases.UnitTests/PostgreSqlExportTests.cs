namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests the PostgreSQL export and import of scripts and <c>COPY … FROM stdin</c> in scripts.</summary>
/// <remarks>The tests that need a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection
///          string; otherwise they are ignored. Each test works in a schema of its own, which is dropped afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlExportTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Script that creates the test objects. The view <c>v_old</c> is older than the table it uses, so the export has to
	///          follow the dependencies; customers and orders reference each other.</summary>
	private const string _SCRIPT = """
		CREATE VIEW v_old AS SELECT 0 AS x;
		CREATE TYPE mood AS ENUM ('sad', 'ok', 'happy');
		CREATE TYPE pair AS (a int, b text);
		CREATE DOMAIN posint AS int CHECK (VALUE > 0);
		CREATE FUNCTION is_even(n int) RETURNS boolean LANGUAGE sql IMMUTABLE AS 'SELECT n % 2 = 0';
		CREATE FUNCTION touch() RETURNS trigger LANGUAGE plpgsql AS $$BEGIN NEW.changed := now(); RETURN NEW; END$$;
		CREATE SEQUENCE counter START 10;
		SELECT setval('counter', 42);
		CREATE TABLE customer (id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name text NOT NULL UNIQUE, mood mood, best_order int, changed timestamptz);
		CREATE TABLE "order" (id serial PRIMARY KEY, customer_id int NOT NULL REFERENCES customer (id), amount numeric(10, 2) CHECK (amount >= 0), qty posint,
							  even boolean GENERATED ALWAYS AS (is_even(qty)) STORED, tags text[], info jsonb, data bytea, p pair, span interval);
		ALTER TABLE customer ADD FOREIGN KEY (best_order) REFERENCES "order" (id);
		CREATE TABLE measure (id int, day date, v double precision) PARTITION BY RANGE (day);
		CREATE TABLE measure_2024 PARTITION OF measure FOR VALUES FROM ('2024-01-01') TO ('2025-01-01');
		CREATE TABLE measure_2025 PARTITION OF measure FOR VALUES FROM ('2025-01-01') TO ('2026-01-01');
		CREATE OR REPLACE VIEW v_old AS SELECT count(*)::int AS x FROM customer;
		CREATE VIEW v_new AS SELECT x FROM v_old;
		CREATE MATERIALIZED VIEW order_sum AS SELECT customer_id, sum(amount) AS total FROM "order" GROUP BY customer_id;
		CREATE UNIQUE INDEX order_sum_customer ON order_sum (customer_id);
		CREATE MATERIALIZED VIEW empty_mv AS SELECT 1 AS one WITH NO DATA;
		CREATE INDEX order_amount ON "order" (amount DESC);
		CREATE TRIGGER customer_touch BEFORE UPDATE ON customer FOR EACH ROW EXECUTE FUNCTION touch();
		COMMENT ON TABLE customer IS 'People';
		COMMENT ON COLUMN customer.name IS 'Name';
		INSERT INTO customer (name, mood) VALUES ('Ann', 'happy'), ('Bob''s', NULL), (E'Line\nBreak\\x\ttab', 'sad');
		INSERT INTO "order" (customer_id, amount, qty, tags, info, data, p, span)
			 VALUES (1, 10.5, 2, '{a,"b c"}', '{"k": [1, 2]}', '\x00ff', '(1,"x y")', '1 day 02:00'), (2, 0, 3, NULL, NULL, NULL, NULL, NULL),
					(1, 99.99, 1, '{}', 'null', '\x', '(,)', '-1 mons');
		UPDATE customer SET best_order = 1 WHERE id = 1;
		INSERT INTO measure VALUES (1, '2024-05-01', 1.5), (2, '2025-02-03', 'NaN'), (3, '2025-12-31', 1e-300);
		REFRESH MATERIALIZED VIEW order_sum;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Connection string of the test server.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
	}


	/// <summary>Drops the schema of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTestAsync()
	{
		if(_Provider is null) { return; }

		try
		{
			await _QueryAsync("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
		}
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script with the interpreter of a provider and checks that it has no errors.</summary>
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


	/// <summary>Gets a child of a catalog item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name, or the display name if no child has the name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		IReadOnlyList<ICatalogItem> children = await item.GetChildrenAsync();
		ICatalogItem? rval = (children.FirstOrDefault(m => m.Name == name) ?? children.FirstOrDefault(m => m.DisplayName == name));
		Assert.That(rval, Is.Not.Null, name + " in " + item.Name);
		return rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server with the test objects in a new schema, or ignores the test if no server is
	///          configured.</summary>
	/// <param name="objects">Determines if the test objects are created.</param>
	/// <returns>Returns the schema item.</returns>
	private async Task<PostgreSqlSchemaItem> _OpenAsync(bool objects = true)
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Schema = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		await _Provider.OpenAsync();
		await _ExecuteAsync(_Provider, "CREATE SCHEMA " + _Schema);
		if(objects) { await _ExecuteAsync(_Provider, _SCRIPT); }

		return (PostgreSqlSchemaItem) await _ChildAsync(await _ChildAsync(_Provider.Catalog.Items[0], "Schemas"), _Schema);
	}


	/// <summary>Executes a query on a connection of its own and reads the first column of all rows.</summary>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the values as text.</returns>
	private async Task<List<string?>> _QueryAsync(string sql)
	{
		await using NpgsqlConnection connection = new(_ConnectionString);
		await connection.OpenAsync();
		await using NpgsqlCommand cmd = new(sql, connection);
		await using NpgsqlDataReader re = await cmd.ExecuteReaderAsync();

		List<string?> rval = [];
		while(await re.ReadAsync()) { rval.Add(re.IsDBNull(0) ? null : Convert.ToString(re.GetValue(0), System.Globalization.CultureInfo.InvariantCulture)); }
		return rval;
	}


	/// <summary>Gets a snapshot of the test schema: the definitions of its objects in a new catalog, the rows of its tables and
	///          materialized views, and the values of its sequences.</summary>
	/// <returns>Returns the snapshot, one line per object.</returns>
	private async Task<List<string>> _SnapshotAsync()
	{
		List<string> rval = [];

		await using(PostgreSqlProvider p = new() { EnhancedConnectionString = _ConnectionString + ";Search Path=" + _Schema })
		{
			await p.OpenAsync();
			ICatalogItem schema = await _ChildAsync(await _ChildAsync(p.Catalog.Items[0], "Schemas"), _Schema);
			foreach(ICatalogItem i in await schema.GetChildrenAsync())
			{
				foreach(ICatalogItem j in await i.GetChildrenAsync())
				{
					if(j is CatalogFolder) { continue; }
					rval.Add(j.Kind.Key + " " + j.QualifiedName + ": " + await j.GetDefinitionAsync());
				}
			}
		}

		string s = PostgreSqlLanguage.Instance.QuoteIdentifier(_Schema);
		foreach(string? i in await _QueryAsync("SELECT c.relkind::text || ' ' || quote_ident(c.relname) || ' ' || c.relispopulated || ' ' || " +
											   "COALESCE(pg_get_expr(c.relpartbound, c.oid), '') FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace " +
											   "WHERE n.nspname = '" + _Schema + "' AND c.relkind IN ('r', 'p', 'm', 'S') ORDER BY c.relname"))
		{
			string[] parts = i!.Split(' ', 4);
			string name = (s + "." + parts[1]);
			string query = parts[0] switch
			{
				"S" => ("SELECT last_value || '/' || is_called FROM " + name),
				"m" when (parts[2] == "false") => "SELECT 'not populated'",
				_ => ("SELECT COALESCE(string_agg(t::text, ' | ' ORDER BY t::text), '') FROM ONLY " + name + " t")
			};
			rval.Add(i + ": " + (await _QueryAsync(query))[0]);
		}
		return rval;
	}


	/// <summary>Exports the test schema, drops it, imports the script and checks that the schema is as before.</summary>
	/// <param name="format">Data format.</param>
	/// <returns>Returns the script.</returns>
	private async Task<string> _RoundTripAsync(PostgreSqlDataFormat format)
	{
		PostgreSqlSchemaItem schema = await _OpenAsync();
		List<string> before = await _SnapshotAsync();

		PostgreSqlExportOptions options = new() { DataFormat = format, RowsPerInsert = 2 };
		options.Items.Add(schema);
		string script = await new PostgreSqlExporter(_Provider!.Catalog, options).GetScriptAsync();

		await _QueryAsync("DROP SCHEMA " + _Schema + " CASCADE");
		PostgreSqlScriptResult result = await new PostgreSqlImporter(_Provider.Catalog).ExecuteScriptAsync(script.Replace("\n", "\r\n"));
		Assert.That(result.Errors.Select(m => m.Line + ": " + m.Message), Is.Empty, script);
		Assert.That(result.Stopped || result.RolledBack, Is.False);

		Assert.That(await _SnapshotAsync(), Is.EqualTo(before), script);
		return script;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: COPY in scripts                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests splitting a script with <c>COPY … FROM stdin</c> and its data.</summary>
	[Test]
	public void Split_CopyFromStdin()
	{
		string script = "SELECT 1;\nCOPY t (a, b) FROM stdin; -- rest\n1\tx;y\n\\N\t'\n\\.\nSELECT 2;\r\ncopy t from STDIN with (format csv);\r\n\"a\";b\r\n\\.\r\nCOPY t FROM stdin;\n3\tz";
		IReadOnlyList<SqlStatement> statements = PostgreSqlLanguage.Instance.Split(script);

		Assert.That(statements.Select(m => m.Verb.ToUpperInvariant()), Is.EqualTo(new[] { "SELECT", "COPY", "SELECT", "COPY", "COPY" }));
		Assert.That(statements[1].Text, Is.EqualTo("COPY t (a, b) FROM stdin; -- rest\n1\tx;y\n\\N\t'\n\\."));
		Assert.That(statements[2].Text, Is.EqualTo("SELECT 2"));
		Assert.That(statements[4].Text, Is.EqualTo("COPY t FROM stdin;\n3\tz"));
		Assert.That(statements[1].Start, Is.EqualTo(script.IndexOf("COPY", StringComparison.Ordinal)));

		Assert.That(PostgreSqlLanguage.Instance.Split("COPY t TO stdout; SELECT 1").Count, Is.EqualTo(2));
		Assert.That(PostgreSqlLanguage.Instance.Split("SELECT 'COPY t FROM stdin;'; SELECT 1").Count, Is.EqualTo(2));
	}


	/// <summary>Tests executing <c>COPY … FROM stdin</c> with the interpreter: line endings, NULL, identity columns, CSV and
	///          errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Interpreter_CopyFromStdin()
	{
		await _OpenAsync(false);
		await _ExecuteAsync(_Provider!, "CREATE TABLE t (id int GENERATED ALWAYS AS IDENTITY, v text)");

		SqlRun run = await _ExecuteAsync(_Provider!, "COPY t (id, v) FROM stdin;\r\n1\tx\r\n2\t\\N\r\n\\.\r\nCOPY t (id, v) FROM stdin (FORMAT csv);\n3,\"a,b\"\n\\.\n");
		Assert.That(run.Results.OfType<SqlRowsAffected>().Select(m => m.Count), Is.EqualTo(new[] { 2, -1 }));
		Assert.That(await _QueryAsync("SELECT id || ':' || COALESCE(v, 'NULL') FROM " + _Schema + ".t ORDER BY id"), Is.EqualTo(new[] { "1:x", "2:NULL", "3:a,b" }));

		SqlRun failed = new("COPY t (id, v) FROM stdin;\nx\ty\n\\.\nSELECT 1;");
		await failed.CollectAsync(_Provider!.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(failed.Script));
		Assert.That(failed.Results.OfType<SqlError>().Count(), Is.EqualTo(1));
		Assert.That(await _QueryAsync("SELECT count(*) FROM " + _Schema + ".t"), Is.EqualTo(new[] { "3" }));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: export                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests exporting a schema with COPY and importing it again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_RoundTrip_Copy()
	{
		string script = await _RoundTripAsync(PostgreSqlDataFormat.COPY);

		Assert.That(script, Does.StartWith("-- "));
		Assert.That(script, Does.Contain("\nBEGIN;\n").And.EndWith("COMMIT;\n"));
		Assert.That(script, Does.Contain("FROM stdin;\n").And.Contain("\n\\.\n"));
		Assert.That(script, Does.Not.Contain("INSERT INTO"));
		Assert.That(script, Does.Contain("WITH NO DATA").And.Contain("REFRESH MATERIALIZED VIEW " + _Schema + ".order_sum;"));
		Assert.That(script, Does.Not.Contain("REFRESH MATERIALIZED VIEW " + _Schema + ".empty_mv"));
		Assert.That(script, Does.Contain("setval('" + _Schema + ".counter', 42, true)"));
		Assert.That(script, Does.Contain("pg_get_serial_sequence('" + _Schema + ".customer', 'id'), 3, true)"));
		Assert.That(script.IndexOf("CREATE TABLE " + _Schema + ".customer", StringComparison.Ordinal), Is.LessThan(script.IndexOf("CREATE OR REPLACE VIEW " + _Schema + ".v_old", StringComparison.Ordinal)));
		Assert.That(script.IndexOf("COPY " + _Schema + ".customer", StringComparison.Ordinal), Is.LessThan(script.IndexOf("FOREIGN KEY", StringComparison.Ordinal)));
		Assert.That(script.IndexOf("FOREIGN KEY", StringComparison.Ordinal), Is.LessThan(script.IndexOf("CREATE TRIGGER", StringComparison.Ordinal)));
	}


	/// <summary>Tests exporting a schema with INSERT statements and importing it again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_RoundTrip_Insert()
	{
		string script = await _RoundTripAsync(PostgreSqlDataFormat.INSERT);

		Assert.That(script, Does.Not.Contain("FROM stdin"));
		Assert.That(script, Does.Contain("INSERT INTO " + _Schema + ".customer (id, name, mood, best_order, changed) OVERRIDING SYSTEM VALUE VALUES"));
		Assert.That(script, Does.Contain("E'Line\\nBreak\\\\x\\ttab'"));
		Assert.That(script, Does.Contain("'Bob''s'"));
		Assert.That(script, Does.Not.Contain("even,"));
	}


	/// <summary>Tests that a table is exported with the sequences it owns, without the sequences of identity columns, and
	///          without the structure or the data.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_TableWithSequence()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync();
		ICatalogItem order = await _ChildAsync(await _ChildAsync(schema, "Tables"), "order");
		ICatalogItem customer = await _ChildAsync(await _ChildAsync(schema, "Tables"), "customer");

		PostgreSqlExportOptions options = new() { Data = false, Transaction = false, Indexes = false, Triggers = false };
		options.Items.AddRange([order, customer]);
		string script = await new PostgreSqlExporter(_Provider!.Catalog, options).GetScriptAsync();

		Assert.That(script, Does.Contain("CREATE SEQUENCE " + _Schema + ".order_id_seq"));
		Assert.That(script, Does.Contain("OWNED BY " + _Schema + ".\"order\".id;"));
		Assert.That(script, Does.Not.Contain("customer_id_seq"));
		Assert.That(script, Does.Not.Contain("COPY").And.Not.Contain("setval").And.Not.Contain("BEGIN;"));
		Assert.That(script, Does.Not.Contain("CREATE INDEX").And.Not.Contain("CREATE TRIGGER"));
		Assert.That(script.IndexOf("CREATE SEQUENCE", StringComparison.Ordinal), Is.LessThan(script.IndexOf("CREATE TABLE " + _Schema + ".\"order\"", StringComparison.Ordinal)));

		options = new() { Structure = false };
		options.Items.Add(order);
		script = await new PostgreSqlExporter(_Provider.Catalog, options).GetScriptAsync();
		Assert.That(script, Does.Not.Contain("CREATE "));
		Assert.That(script, Does.Contain("COPY " + _Schema + ".\"order\" (id, customer_id, amount, qty, tags, info, data, p, span) FROM stdin;"));
		Assert.That(script, Does.Contain("setval('" + _Schema + ".order_id_seq', 3, true)"));
	}


	/// <summary>Tests that a script with DROP replaces existing objects.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Drop()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync();
		List<string> before = await _SnapshotAsync();

		PostgreSqlExportOptions options = new() { Drop = true };
		options.Items.Add(schema);
		string script = await new PostgreSqlExporter(_Provider!.Catalog, options).GetScriptAsync();

		Assert.That(script, Does.Contain("DROP TABLE IF EXISTS " + _Schema + ".customer;").And.Contain("DROP FUNCTION IF EXISTS " + _Schema + ".touch();"));
		Assert.That(script, Does.Not.Contain("DROP SCHEMA").And.Contain("CREATE SCHEMA IF NOT EXISTS " + _Schema + ";"));
		Assert.That(script, Does.Contain("ALTER TABLE IF EXISTS " + _Schema + ".customer DROP CONSTRAINT IF EXISTS customer_best_order_fkey;"));
		Assert.That(script.IndexOf("DROP VIEW IF EXISTS " + _Schema + ".v_new", StringComparison.Ordinal), Is.LessThan(script.IndexOf("DROP VIEW IF EXISTS " + _Schema + ".v_old", StringComparison.Ordinal)));

		PostgreSqlScriptResult result = await new PostgreSqlImporter(_Provider.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty);
		Assert.That(await _SnapshotAsync(), Is.EqualTo(before));
	}


	/// <summary>Tests that extensions are created after the schemas and before the other objects, and are not dropped.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Extension()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync();
		ICatalogItem plpgsql = await _ChildAsync(await _ChildAsync(_Provider!.Catalog.Items[0], "Extensions"), "plpgsql");

		PostgreSqlExportOptions options = new() { Drop = true, Data = false };
		options.Items.AddRange([schema, plpgsql]);
		string script = await new PostgreSqlExporter(_Provider.Catalog, options).GetScriptAsync();

		Assert.That(script, Does.Contain("CREATE EXTENSION IF NOT EXISTS plpgsql").And.Not.Contain("DROP EXTENSION"));
		Assert.That(script.IndexOf("CREATE SCHEMA", StringComparison.Ordinal), Is.LessThan(script.IndexOf("CREATE EXTENSION", StringComparison.Ordinal)));
		Assert.That(script.IndexOf("CREATE EXTENSION", StringComparison.Ordinal), Is.LessThan(script.IndexOf("CREATE TYPE", StringComparison.Ordinal)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: import                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the transaction and error options of the import.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Import_Options()
	{
		await _OpenAsync(false);
		PostgreSqlImporter importer = new(_Provider!.Catalog);
		string script = "CREATE TABLE a (id int);\nBEGIN;\nINSERT INTO a VALUES (1);\nINSERT INTO missing VALUES (1);\n" +
						"COPY a FROM stdin;\n2\n\\.\nCOMMIT;\n/set x = 1\nINSERT INTO a VALUES (3);";

		PostgreSqlScriptResult result = await importer.ExecuteScriptAsync(script);
		Assert.That((result.Statements, result.Executed, result.Skipped, result.Stopped, result.RolledBack), Is.EqualTo((8, 2, 1, true, true)));
		Assert.That(result.Errors.Single().Number, Is.EqualTo(4));
		Assert.That(result.Errors.Single().Line, Is.EqualTo(4));
		Assert.That(result.Errors.Single().Message, Does.Contain("missing"));
		Assert.That(await _QueryAsync("SELECT to_regclass('" + _Schema + ".a')::text"), Is.EqualTo(new string?[] { null }));

		result = await importer.ExecuteScriptAsync(script, new() { StopOnError = false });
		Assert.That((result.Executed, result.Skipped, result.Errors.Count, result.Stopped, result.RolledBack), Is.EqualTo((4, 3, 1, false, false)));
		Assert.That(await _QueryAsync("SELECT string_agg(id::text, ',' ORDER BY id) FROM " + _Schema + ".a"), Is.EqualTo(new[] { "1,2,3" }));

		await _QueryAsync("DROP TABLE " + _Schema + ".a");
		result = await importer.ExecuteScriptAsync(script, new() { Transaction = false, StopOnError = false });
		Assert.That((result.Executed, result.Skipped, result.Errors.Count), Is.EqualTo((5, 1, 2)));
		Assert.That(result.Errors[1].Message, Does.Contain("aborted"));
		Assert.That(await _QueryAsync("SELECT string_agg(id::text, ',' ORDER BY id) FROM " + _Schema + ".a"), Is.EqualTo(new[] { "3" }));

		result = await importer.ExecuteScriptAsync("BEGIN; INSERT INTO a VALUES (4); SET check_function_bodies = off; SET search_path = nothing", new() { Transaction = false });
		Assert.That((result.Errors.Count, result.CommittedOpenTransaction), Is.EqualTo((0, true)));
		Assert.That(await _QueryAsync("SELECT string_agg(id::text, ',' ORDER BY id) FROM " + _Schema + ".a"), Is.EqualTo(new[] { "3,4" }));

		string?[] settings = await ((CatalogBase) _Provider.Catalog).UseConnectionAsync(async (m, n) =>
		{
			await using NpgsqlCommand cmd = ((NpgsqlConnection) m).CreateCommand();
			cmd.CommandText = "SELECT current_setting('search_path') || '/' || current_setting('check_function_bodies')";
			return new[] { (string?) await cmd.ExecuteScalarAsync(n) };
		}, default);
		Assert.That(settings, Is.EqualTo(new[] { "pg_catalog/on" }));

		result = await importer.ExecuteScriptAsync("CREATE TABLE b (id int);\nBEGIN;\nINSERT INTO b VALUES (1);", new() { Transaction = false });
		Assert.That(result.CommittedOpenTransaction, Is.True);
		result = await importer.ExecuteScriptAsync("BEGIN;\nINSERT INTO b VALUES (2);\nSELECT 1/0;", new() { Transaction = false, StopOnError = false });
		Assert.That((result.Errors.Count, result.CommittedOpenTransaction, result.RolledBack), Is.EqualTo((1, false, true)));
		Assert.That(await _QueryAsync("SELECT count(*) FROM " + _Schema + ".b"), Is.EqualTo(new[] { "1" }));
	}


	/// <summary>Tests importing a script of pg_dump with commands of psql and COPY.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Import_PgDump()
	{
		await _OpenAsync(false);
		string s = _Schema;
		string script = "--\n-- PostgreSQL database dump\n--\n\n\\restrict Xy12\n\n-- Dumped from database version 16\n\n" +
						"SET statement_timeout = 0;\nSELECT pg_catalog.set_config('search_path', '', false);\nSET check_function_bodies = false;\n\n" +
						"CREATE TABLE " + s + ".t (\n    id integer NOT NULL,\n    v text\n);\n\n" +
						"COPY " + s + ".t (id, v) FROM stdin;\n1\ta\n2\tb\\nc\n\\.\n\n" +
						"ALTER TABLE ONLY " + s + ".t\n    ADD CONSTRAINT t_pkey PRIMARY KEY (id);\n\n\\unrestrict Xy12\n";

		PostgreSqlScriptResult result = await new PostgreSqlImporter(_Provider!.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty);
		Assert.That((result.Executed, result.Skipped), Is.EqualTo((6, 1)));
		Assert.That(await _QueryAsync("SELECT string_agg(id || '=' || v, ',' ORDER BY id) FROM " + s + ".t"), Is.EqualTo(new[] { "1=a,2=b\nc" }));
		Assert.That(await _QueryAsync("SELECT conname::text FROM pg_constraint WHERE conrelid = '" + s + ".t'::regclass AND contype <> 'n'"), Is.EqualTo(new[] { "t_pkey" }));
	}
}
