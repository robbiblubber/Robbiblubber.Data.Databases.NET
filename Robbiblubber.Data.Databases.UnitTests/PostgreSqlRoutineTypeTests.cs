namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests the definitions of PostgreSQL routines, types and domains for their editors, and the notifications
///          of <c>LISTEN</c>.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string.
///          The objects of the tests are in a schema <c>rqoon_t_rt_…</c>, which is dropped afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlRoutineTypeTests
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


	/// <summary>Closes the provider and drops the schema of the test.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTestAsync()
	{
		if(_Provider is null) { return; }

		try
		{
			await _Provider.DisposeAsync();
		}
		finally
		{
			_Provider = null;
			await _QueryAsync("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server and creates the schema of the test, or ignores the test if no server is
	///          configured.</summary>
	/// <param name="interval">Interval of the check for notifications in seconds.</param>
	/// <returns>Returns the catalog.</returns>
	private async Task<CatalogBase> _OpenAsync(int interval = 2)
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Schema = "rqoon_t_rt_" + Guid.NewGuid().ToString("N")[..8];
		await _QueryAsync("CREATE SCHEMA " + _Schema);

		_Provider = new() { EnhancedConnectionString = cs!, NotificationInterval = interval };
		await _Provider.OpenAsync();
		return (CatalogBase) _Provider.Catalog;
	}


	/// <summary>Runs SQL on a connection of its own.</summary>
	/// <param name="sql">SQL.</param>
	/// <returns>Returns the first column of the rows.</returns>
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


	/// <summary>Reads a routine by its signature.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="signature">Signature without the schema.</param>
	/// <returns>Returns the definition.</returns>
	private async Task<PostgreSqlRoutineDefinition> _RoutineAsync(ICatalog catalog, string signature)
	{
		PostgreSqlRoutineDefinition? rval = await PostgreSqlRoutineDefinition.LoadBySignatureAsync(catalog, _Schema + "." + signature);
		Assert.That(rval, Is.Not.Null, signature);
		return rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a function is read with its parameters, defaults and options, and created again the same way.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Routine_LoadAndCreate()
	{
		CatalogBase catalog = await _OpenAsync();
		await catalog.ExecuteScriptAsync(["CREATE FUNCTION " + _Schema + ".f(a integer, INOUT b text DEFAULT 'x, y', VARIADIC c numeric[] DEFAULT '{1,2}') " +
										  "RETURNS text LANGUAGE plpgsql STABLE STRICT PARALLEL SAFE AS $$ BEGIN b := b || a; END $$",
										  "COMMENT ON FUNCTION " + _Schema + ".f(integer, text, numeric[]) IS 'It''s f'"]);

		PostgreSqlRoutineDefinition f = await _RoutineAsync(catalog, "f(integer, text, numeric[])");
		Assert.That(f.Parameters.Select(m => m.Mode + " " + m.Name + " " + m.Type + " " + m.Default),
					Is.EqualTo(new[] { "IN a integer ", "INOUT b text 'x, y'::text", "VARIADIC c numeric[] '{1,2}'::numeric[]" }));
		Assert.That(f.ReturnType, Is.EqualTo("text"));
		Assert.That((f.Volatility, f.IsStrict, f.Parallel, f.Comment, f.ReadOnlyReason), Is.EqualTo((PostgreSqlRoutineDefinition.STABLE, true, PostgreSqlRoutineDefinition.SAFE, "It's f", (string?) null)));
		Assert.That(f.Signature, Is.EqualTo(_Schema + ".f(integer, text, VARIADIC numeric[])"));

		IReadOnlyList<string> create = f.GetStatements(null);
		Assert.That(create[0], Does.StartWith("CREATE FUNCTION " + _Schema + ".f(").And.Contain("AS $function$"));
		await catalog.ExecuteScriptAsync(["DROP FUNCTION " + f.Signature, .. create]);
		PostgreSqlRoutineDefinition again = await _RoutineAsync(catalog, "f(integer, text, numeric[])");
		Assert.That(again.GetStatements(null), Is.EqualTo(create));
	}


	/// <summary>Tests the changes that keep the routine: the body, the options, the name, the owner and the comment.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Routine_Replace()
	{
		CatalogBase catalog = await _OpenAsync();
		PostgreSqlRoutineDefinition created = new(_Schema, "add") { Parameters = { new("a", "integer"), new("b", "integer") }, ReturnType = "integer", Body = "BEGIN\n    RETURN a + b;\nEND;" };
		await catalog.ExecuteScriptAsync(created.GetStatements(null));
		PostgreSqlRoutineDefinition f = await _RoutineAsync(catalog, "add(integer, integer)");

		Assert.That(f.GetStatements(f), Is.Empty, "Nothing has changed.");
		PostgreSqlRoutineDefinition g = f.Clone();
		g.Body = "BEGIN\n    RETURN a + b + 1;\nEND;";
		g.Volatility = PostgreSqlRoutineDefinition.IMMUTABLE;
		g.Name = "add2";
		g.Comment = "Adds";
		Assert.That(g.IsRecreated(f), Is.False);

		IReadOnlyList<string> statements = g.GetStatements(f);
		Assert.That(statements[0], Is.EqualTo("ALTER FUNCTION " + _Schema + ".add(integer, integer) RENAME TO add2"));
		Assert.That(statements[1], Does.StartWith("CREATE OR REPLACE FUNCTION " + _Schema + ".add2(a integer, b integer)").And.Contain("IMMUTABLE"));
		await catalog.ExecuteScriptAsync(statements);

		PostgreSqlRoutineDefinition h = await _RoutineAsync(catalog, "add2(integer, integer)");
		Assert.That((h.Volatility, h.Comment, h.Body.Trim()), Is.EqualTo((PostgreSqlRoutineDefinition.IMMUTABLE, "Adds", g.Body)));
		Assert.That(await _QueryAsync("SELECT " + _Schema + ".add2(1, 2)"), Is.EqualTo(new[] { "4" }));
	}


	/// <summary>Tests that a routine with other parameters is dropped and created again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Routine_Recreate()
	{
		CatalogBase catalog = await _OpenAsync();
		await catalog.ExecuteScriptAsync(["CREATE PROCEDURE " + _Schema + ".p(a integer) LANGUAGE plpgsql AS $$ BEGIN NULL; END $$"]);
		PostgreSqlRoutineDefinition p = await _RoutineAsync(catalog, "p(integer)");
		Assert.That(p.IsProcedure, Is.True);
		Assert.That(p.ReturnType, Is.Null);

		PostgreSqlRoutineDefinition q = p.Clone();
		q.Parameters[0].Type = "bigint";
		q.Parameters.Add(new("r", "integer", PostgreSqlRoutineParameter.OUT));
		Assert.That(q.IsRecreated(p), Is.True);
		IReadOnlyList<string> statements = q.GetStatements(p);
		Assert.That(statements[0], Is.EqualTo("DROP PROCEDURE " + _Schema + ".p(integer)"));
		Assert.That(statements, Has.Some.StartsWith("ALTER PROCEDURE " + _Schema + ".p(bigint) OWNER TO "));
		await catalog.ExecuteScriptAsync(statements);

		PostgreSqlRoutineDefinition r = await _RoutineAsync(catalog, "p(bigint)");
		Assert.That(r.Parameters.Select(m => m.Mode + " " + m.Type), Is.EqualTo(new[] { "IN bigint", "OUT integer" }));
	}


	/// <summary>Tests the routines that are read-only and the errors of the input.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Routine_ReadOnlyAndErrors()
	{
		CatalogBase catalog = await _OpenAsync();
		await _QueryAsync("CREATE FUNCTION " + _Schema + ".atomic(a integer) RETURNS integer LANGUAGE sql RETURN a");
		PostgreSqlRoutineDefinition atomic = await _RoutineAsync(catalog, "atomic(integer)");
		Assert.That(atomic.ReadOnlyReason, Is.Not.Null);
		Assert.Throws<InvalidOperationException>(() => atomic.GetStatements(atomic));

		PostgreSqlRoutineDefinition upper = (await PostgreSqlRoutineDefinition.LoadBySignatureAsync(catalog, "pg_catalog.upper(text)"))!;
		Assert.That(upper.ReadOnlyReason, Is.Not.Null, "Internal routine");
		Assert.That(await PostgreSqlRoutineDefinition.LoadBySignatureAsync(catalog, _Schema + ".missing()"), Is.Null);

		PostgreSqlRoutineDefinition d = new(_Schema, "e") { ReturnType = "integer", Body = "BEGIN RETURN 1; END;" };
		Assert.That(d.GetError(), Is.Null);
		d.Parameters.Add(new("a", "integer", PostgreSqlRoutineParameter.IN, "1"));
		d.Parameters.Add(new("b", "integer"));
		Assert.That(d.GetError(), Is.Not.Null, "Default order");
		d.Parameters[1].Default = "2";
		d.Parameters.Add(new("a", "text", PostgreSqlRoutineParameter.OUT));
		Assert.That(d.GetError(), Is.Not.Null, "Duplicate");
		d.Parameters[2].Name = "c";
		d.Parameters[2].Default = "'x'";
		Assert.That(d.GetError(), Is.Not.Null, "Default of OUT");
		d.Parameters[2].Default = null;
		Assert.That(d.GetError(), Is.Null);
		d.Body = " ";
		Assert.That(d.GetError(), Is.Not.Null, "Body");
	}


	/// <summary>Tests composite types: creating them, changing, renaming and dropping attributes, and the order of new
	///          attributes.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Type_Composite()
	{
		CatalogBase catalog = await _OpenAsync();
		PostgreSqlTypeDefinition t = new(_Schema, "Address") { Members = { new("street", "text"), new("zip", "varchar(10)") }, Comment = "it's" };
		await catalog.ExecuteScriptAsync(t.GetStatements(null));

		PostgreSqlTypeDefinition a = (await PostgreSqlTypeDefinition.LoadByNameAsync(catalog, t.QualifiedName))!;
		Assert.That(a.Category, Is.EqualTo(PostgreSqlTypeDefinition.COMPOSITE));
		Assert.That(a.Members.Select(m => m.Name + ":" + m.Value), Is.EqualTo(new[] { "street:text", "zip:character varying(10)" }));
		Assert.That(a.Comment, Is.EqualTo("it's"));
		Assert.That(a.GetStatements(a), Is.Empty);

		PostgreSqlTypeDefinition b = a.Clone();
		b.Name = "address2";
		b.Members[0].Name = "road";
		b.Members[1].Value = "varchar(20)";
		b.Members.Add(new("city", "text"));
		Assert.That(b.GetStatements(a), Is.EqualTo(new[] { "ALTER TYPE " + _Schema + ".\"Address\" RENAME TO address2",
														   "ALTER TYPE " + _Schema + ".address2 RENAME ATTRIBUTE street TO road",
														   "ALTER TYPE " + _Schema + ".address2 ALTER ATTRIBUTE zip TYPE varchar(20)",
														   "ALTER TYPE " + _Schema + ".address2 ADD ATTRIBUTE city text" }));
		await catalog.ExecuteScriptAsync(b.GetStatements(a));

		PostgreSqlTypeDefinition c = (await PostgreSqlTypeDefinition.LoadByNameAsync(catalog, _Schema + ".address2"))!;
		Assert.That(c.Members.Select(m => m.Name + ":" + m.Value), Is.EqualTo(new[] { "road:text", "zip:character varying(20)", "city:text" }));

		PostgreSqlTypeDefinition d = c.Clone();
		d.Members.RemoveAt(1);
		Assert.That(d.GetStatements(c), Is.EqualTo(new[] { "ALTER TYPE " + _Schema + ".address2 DROP ATTRIBUTE zip" }));

		PostgreSqlTypeDefinition e = c.Clone();
		e.Members.Insert(0, new("id", "integer"));
		Assert.That(e.GetError(c), Is.Not.Null, "New attributes come last.");
		(e.Members[1], e.Members[2]) = (e.Members[2], e.Members[1]);
		e.Members.RemoveAt(0);
		Assert.That(e.GetError(c), Is.Not.Null, "Order");
	}


	/// <summary>Tests enums: new values before, between and after the existing ones, renamed values, and that values cannot be
	///          removed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Type_Enum()
	{
		CatalogBase catalog = await _OpenAsync();
		PostgreSqlTypeDefinition t = new(_Schema, "mood", PostgreSqlTypeDefinition.ENUM) { Members = { new("sad"), new("ok") } };
		Assert.That(t.GetStatements(null)[0], Is.EqualTo("CREATE TYPE " + _Schema + ".mood AS ENUM ('sad', 'ok')"));
		await catalog.ExecuteScriptAsync(t.GetStatements(null));

		PostgreSqlTypeDefinition a = (await PostgreSqlTypeDefinition.LoadByNameAsync(catalog, t.QualifiedName))!;
		PostgreSqlTypeDefinition b = a.Clone();
		b.Members.Insert(0, new("awful"));
		b.Members.Insert(2, new("meh"));
		b.Members.Add(new("happy"));
		b.Members[1].Name = "Sad'";
		Assert.That(b.GetError(a), Is.Null);
		Assert.That(b.GetStatements(a), Is.EqualTo(new[] { "ALTER TYPE " + _Schema + ".mood RENAME VALUE 'sad' TO 'Sad'''",
														   "ALTER TYPE " + _Schema + ".mood ADD VALUE 'awful' BEFORE 'Sad'''",
														   "ALTER TYPE " + _Schema + ".mood ADD VALUE 'meh' AFTER 'Sad'''",
														   "ALTER TYPE " + _Schema + ".mood ADD VALUE 'happy' AFTER 'ok'" }));
		await catalog.ExecuteScriptAsync(b.GetStatements(a));

		PostgreSqlTypeDefinition c = (await PostgreSqlTypeDefinition.LoadByNameAsync(catalog, t.QualifiedName))!;
		Assert.That(c.Members.Select(m => m.Name), Is.EqualTo(new[] { "awful", "Sad'", "meh", "ok", "happy" }));

		PostgreSqlTypeDefinition d = c.Clone();
		d.Members.RemoveAt(0);
		Assert.That(d.GetError(c), Is.Not.Null, "Remove");
		d = c.Clone();
		(d.Members[0], d.Members[1]) = (d.Members[1], d.Members[0]);
		Assert.That(d.GetError(c), Is.Not.Null, "Order");
		d = c.Clone();
		d.Members.Add(new(new string('x', 64)));
		Assert.That(d.GetError(c), Is.Not.Null, "Length");
	}


	/// <summary>Tests that range types are read-only and that domains are no types here.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Type_ReadOnly()
	{
		CatalogBase catalog = await _OpenAsync();
		await catalog.ExecuteScriptAsync(["CREATE TYPE " + _Schema + ".floatrange AS RANGE (SUBTYPE = float8)", "CREATE DOMAIN " + _Schema + ".d AS integer"]);

		PostgreSqlTypeDefinition r = (await PostgreSqlTypeDefinition.LoadByNameAsync(catalog, _Schema + ".floatrange"))!;
		Assert.That((r.Category, r.ReadOnlyReason is not null), Is.EqualTo((PostgreSqlTypeDefinition.OTHER, true)));
		Assert.Throws<InvalidOperationException>(() => r.GetStatements(r));
		Assert.That(await PostgreSqlTypeDefinition.LoadByNameAsync(catalog, _Schema + ".d"), Is.Null);
		Assert.That(await PostgreSqlDomainDefinition.LoadByNameAsync(catalog, _Schema + ".floatrange"), Is.Null);
	}


	/// <summary>Tests domains: creating them with a default, NOT NULL and checks, and changing them.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Domain_CreateAndChange()
	{
		CatalogBase catalog = await _OpenAsync();
		PostgreSqlDomainDefinition d = new(_Schema, "amount", "numeric(10,2)") { Default = "1", NotNull = true, Checks = { new("positive", "VALUE > 0"), new("", "VALUE < 1000") } };
		Assert.That(d.GetStatements(null)[0], Is.EqualTo("CREATE DOMAIN " + _Schema + ".amount AS numeric(10,2)\n    DEFAULT 1\n    NOT NULL\n" +
														 "    CONSTRAINT positive CHECK (VALUE > 0)\n    CHECK (VALUE < 1000)"));
		await catalog.ExecuteScriptAsync(d.GetStatements(null));

		PostgreSqlDomainDefinition a = (await PostgreSqlDomainDefinition.LoadByNameAsync(catalog, d.QualifiedName))!;
		Assert.That((a.BaseType, a.Default, a.NotNull), Is.EqualTo(("numeric(10,2)", "1", true)));
		Assert.That(a.Checks.Select(m => m.Name), Is.EqualTo(new[] { "amount_check", "positive" }));
		Assert.That(a.Checks[1].Value, Does.Contain("VALUE >"));
		Assert.That(a.GetStatements(a), Is.Empty);

		PostgreSqlDomainDefinition b = a.Clone();
		b.Name = "amount2";
		b.Default = null;
		b.NotNull = false;
		b.Checks[0].Value = "VALUE < 500";
		b.Checks[1].Name = "is_positive";
		b.Checks.Add(new("not_seven", "VALUE <> 7"));
		string n = _Schema + ".amount2";
		Assert.That(b.GetStatements(a), Is.EqualTo(new[] { "ALTER DOMAIN " + _Schema + ".amount RENAME TO amount2", "ALTER DOMAIN " + n + " DROP DEFAULT",
														   "ALTER DOMAIN " + n + " DROP NOT NULL", "ALTER DOMAIN " + n + " DROP CONSTRAINT amount_check",
														   "ALTER DOMAIN " + n + " RENAME CONSTRAINT positive TO is_positive",
														   "ALTER DOMAIN " + n + " ADD CONSTRAINT amount_check CHECK (VALUE < 500)",
														   "ALTER DOMAIN " + n + " ADD CONSTRAINT not_seven CHECK (VALUE <> 7)" }));
		await catalog.ExecuteScriptAsync(b.GetStatements(a));

		PostgreSqlDomainDefinition c = (await PostgreSqlDomainDefinition.LoadByNameAsync(catalog, n))!;
		Assert.That((c.Default, c.NotNull), Is.EqualTo(((string?) null, false)));
		Assert.That(c.Checks.Select(m => m.Name), Is.EqualTo(new[] { "amount_check", "is_positive", "not_seven" }));

		PostgreSqlDomainDefinition e = c.Clone();
		e.BaseType = "integer";
		Assert.That(e.GetError(c), Is.Not.Null, "Base type");
		e = c.Clone();
		e.Checks[0].Value = " ";
		Assert.That(e.GetError(c), Is.Not.Null, "Expression");
	}


	/// <summary>Tests that notifications that arrive during a statement are its messages.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Notification_InStatement()
	{
		await _OpenAsync();
		List<string> events = [];
		_Provider!.MessageReceived += (s, e) => { lock(events) { events.Add(e.Message.Text); } };

		ISqlInterpreter interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);
		SqlRun run = new("LISTEN rqoon_t_channel; NOTIFY rqoon_t_channel, 'it''s me'; NOTIFY rqoon_t_channel;");
		await run.CollectAsync(interpreter.ExecuteAsync(run.Script));

		SqlMessage[] messages = run.Results.OfType<SqlMessage>().ToArray();
		Assert.That(messages.Select(m => m.Text.Split(" (PID ")[0]), Is.EqualTo(new[] { "NOTIFY rqoon_t_channel: \"it's me\"", "NOTIFY rqoon_t_channel" }));
		Assert.That(messages.All(m => (m.Severity == SqlMessageSeverity.INFO) && (m.Statement is not null)), Is.True);
		lock(events) { Assert.That(events, Is.Empty, "Messages of statements are no events."); }
	}


	/// <summary>Tests that notifications that arrive while the connection is idle are raised as events.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Notification_Idle()
	{
		await _OpenAsync(1);
		TaskCompletionSource<SqlMessage> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
		_Provider!.MessageReceived += (s, e) => received.TrySetResult(e.Message);

		ISqlInterpreter interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);
		SqlRun run = new("LISTEN rqoon_t_idle");
		await run.CollectAsync(interpreter.ExecuteAsync(run.Script));

		await using NpgsqlConnection other = new(_ConnectionString);
		await other.OpenAsync();
		await using(NpgsqlCommand cmd = new("NOTIFY rqoon_t_idle, '4711'", other)) { await cmd.ExecuteNonQueryAsync(); }

		Task done = await Task.WhenAny(received.Task, Task.Delay(10000));
		Assert.That(done, Is.SameAs(received.Task), "The notification has arrived.");
		SqlMessage m = await received.Task;
		Assert.That(m.Text, Is.EqualTo("NOTIFY rqoon_t_idle: \"4711\" (PID " + other.ProcessID + ")"));
		Assert.That(m.Statement, Is.Null);
	}


	/// <summary>Tests that the check for notifications is the keepalive of the connections.</summary>
	[Test]
	public void Notification_Keepalive()
	{
		PostgreSqlProvider p = new() { Host = "localhost", Database = "db" };
		Assert.That(new NpgsqlConnectionStringBuilder(p.ConnectionString).KeepAlive, Is.EqualTo(2));
		p.NotificationInterval = 0;
		Assert.That(new NpgsqlConnectionStringBuilder(p.ConnectionString).KeepAlive, Is.EqualTo(0));

		p = new() { EnhancedConnectionString = "Host=localhost;Database=db", NotificationInterval = 5 };
		Assert.That(new NpgsqlConnectionStringBuilder(p.ConnectionString).KeepAlive, Is.EqualTo(5));
		p = new() { EnhancedConnectionString = "Host=localhost;Database=db;Keepalive=30" };
		Assert.That(new NpgsqlConnectionStringBuilder(p.ConnectionString).KeepAlive, Is.EqualTo(30));
	}
}
