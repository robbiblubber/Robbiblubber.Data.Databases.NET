namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests the statistics of tables and indexes (<see cref="PostgreSqlStatistics"/>) and the grant wizard
///          (<see cref="PostgreSqlGrantWizard"/>).</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string of a
///          superuser. The objects of the tests are in a schema <c>rqoon_t_at_…</c> and use roles of the same name, which are
///          dropped afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlAdminToolsTests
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

	/// <summary>Schema of the test, also the prefix of its roles.</summary>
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


	/// <summary>Closes the provider and drops the schema and the roles of the test.</summary>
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
			foreach(string? i in await _QueryAsync("SELECT quote_ident(rolname) FROM pg_roles WHERE rolname LIKE '" + _Schema + "%'"))
			{
				await _QueryAsync("DROP OWNED BY " + i);
				await _QueryAsync("DROP ROLE " + i);
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server and creates the schema of the test, or ignores the test if no server is
	///          configured.</summary>
	/// <returns>Returns the catalog.</returns>
	private async Task<CatalogBase> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Schema = "rqoon_t_at_" + Guid.NewGuid().ToString("N")[..8];
		await _QueryAsync("CREATE SCHEMA " + _Schema);

		_Provider = new() { EnhancedConnectionString = cs! };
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
		while(await re.ReadAsync()) { rval.Add(re.IsDBNull(0) ? null : Convert.ToString(re.GetValue(0), CultureInfo.InvariantCulture)); }
		return rval;
	}


	/// <summary>Creates the privileges of a choice of the grant wizard.</summary>
	/// <param name="values">Object types and their privileges, for example <c>("TABLE", ["SELECT"])</c>.</param>
	/// <returns>Returns the privileges by object type.</returns>
	private static Dictionary<string, IReadOnlyCollection<string>> _Privileges(params (string ObjectType, string[] Privileges)[] values)
	{
		return values.ToDictionary(m => m.ObjectType, m => (IReadOnlyCollection<string>) m.Privileges);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests without server                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the formatting of sizes.</summary>
	[Test]
	public void Statistics_FormatSize()
	{
		CultureInfo culture = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
			Assert.That(PostgreSqlStatistics.FormatSize(0), Is.EqualTo("0 bytes"));
			Assert.That(PostgreSqlStatistics.FormatSize(1023), Is.EqualTo("1023 bytes"));
			Assert.That(PostgreSqlStatistics.FormatSize(8192), Is.EqualTo("8 kB"));
			Assert.That(PostgreSqlStatistics.FormatSize(3565158), Is.EqualTo("3.4 MB"));
			Assert.That(PostgreSqlStatistics.FormatSize(1288490189), Is.EqualTo("1.2 GB"));
			Assert.That(PostgreSqlStatistics.FormatSize(2L * 1024 * 1024 * 1024 * 1024), Is.EqualTo("2.0 TB"));
			Assert.That(PostgreSqlStatistics.FormatSize(5000L * 1024 * 1024 * 1024 * 1024), Is.EqualTo("5000.0 TB"));
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests with server                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statistics of a schema: sizes, row counts, dead rows and unused indexes.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Statistics()
	{
		CatalogBase catalog = await _OpenAsync();
		string s = _Schema;
		await _QueryAsync("CREATE TABLE " + s + ".big (id int PRIMARY KEY, code text UNIQUE, note text); CREATE INDEX big_note ON " + s + ".big (note); " +
						  "CREATE TABLE " + s + ".small (id int); CREATE TABLE " + s + ".part (id int) PARTITION BY RANGE (id); " +
						  "CREATE MATERIALIZED VIEW " + s + ".mv AS SELECT 1 AS x; " +
						  "INSERT INTO " + s + ".big SELECT i, 'c' || i, repeat('x', 100) FROM generate_series(1, 1000) i; " +
						  "DELETE FROM " + s + ".big WHERE id > 400; SELECT count(*) FROM " + s + ".big WHERE id = 5; SELECT pg_stat_force_next_flush()");

		PostgreSqlStatistics stats = await PostgreSqlStatistics.LoadAsync(catalog, s);
		Assert.That(stats.Schema, Is.EqualTo(s));
		Assert.That(stats.DatabaseSize, Is.GreaterThan(0));
		Assert.That(stats.Time, Is.EqualTo(DateTime.Now).Within(TimeSpan.FromMinutes(1)));
		Assert.That(stats.Tables.Select(m => m.Schema).Distinct(), Is.EqualTo(new[] { s }));
		Assert.That(stats.Tables.Select(m => m.Name), Is.EquivalentTo(new[] { "big", "small", "part", "mv" }));
		Assert.That(stats.Tables[0].Name, Is.EqualTo("big"));
		Assert.That(stats.Tables.Select(m => m.TotalSize), Is.Ordered.Descending);

		PostgreSqlTableStatistics big = stats.Tables[0];
		Assert.That(big.QualifiedName, Is.EqualTo(s + ".big"));
		Assert.That(big.RelationKind, Is.EqualTo("r"));
		Assert.That((big.LiveRows, big.DeadRows, big.Inserted, big.Deleted), Is.EqualTo((400L, 600L, 1000L, 600L)));
		Assert.That(big.DeadRatio, Is.EqualTo(0.6).Within(0.0001));
		Assert.That(big.NeedsVacuum, Is.True);
		Assert.That(big.TableSize, Is.GreaterThan(0));
		Assert.That(big.IndexSize, Is.GreaterThan(0));
		Assert.That(big.TotalSize, Is.EqualTo(big.TableSize + big.IndexSize));
		Assert.That(big.IndexScans, Is.GreaterThanOrEqualTo(1));
		Assert.That(big.LastVacuum, Is.Null);
		Assert.That(stats.Tables.Single(m => m.Name == "part").RelationKind, Is.EqualTo("p"));
		Assert.That(stats.Tables.Single(m => m.Name == "mv").RelationKind, Is.EqualTo("m"));
		Assert.That(stats.Tables.Single(m => m.Name == "small").NeedsVacuum, Is.False);
		Assert.That(stats.VacuumCount, Is.EqualTo(1));

		Assert.That(stats.Indexes.Select(m => m.Name), Is.EquivalentTo(new[] { "big_pkey", "big_code_key", "big_note" }));
		PostgreSqlIndexStatistics pkey = stats.Indexes.Single(m => m.Name == "big_pkey");
		Assert.That((pkey.Table, pkey.IsPrimary, pkey.IsUnique, pkey.IsConstraint, pkey.IsValid, pkey.IsUnused), Is.EqualTo(("big", true, true, true, true, false)));
		Assert.That(pkey.Scans, Is.GreaterThanOrEqualTo(1));
		Assert.That(stats.Indexes.Single(m => m.Name == "big_code_key").IsUnused, Is.False);
		PostgreSqlIndexStatistics note = stats.Indexes.Single(m => m.Name == "big_note");
		Assert.That((note.Scans, note.IsUnique, note.IsUnused), Is.EqualTo((0L, false, true)));
		Assert.That(note.QualifiedName, Is.EqualTo(s + ".big_note"));
		Assert.That(note.Size, Is.GreaterThan(0));
		Assert.That(stats.UnusedCount, Is.EqualTo(1));

		await PostgreSqlStatistics.VacuumAsync(catalog, big);
		await _QueryAsync("SELECT pg_stat_force_next_flush()");
		big = (await PostgreSqlStatistics.LoadAsync(catalog, s)).Tables.Single(m => m.Name == "big");
		Assert.That(big.LastVacuum, Is.EqualTo(DateTime.Now).Within(TimeSpan.FromMinutes(5)));
		Assert.That(big.LastAnalyze, Is.Not.Null);
		Assert.That(big.DeadRows, Is.EqualTo(0));
		Assert.That(big.NeedsVacuum, Is.False);

		PostgreSqlStatistics all = await PostgreSqlStatistics.LoadAsync(catalog);
		Assert.That(all.Schema, Is.Null);
		Assert.That(all.Tables.Select(m => m.QualifiedName), Does.Contain(s + ".big"));
		Assert.That(all.Tables.Select(m => m.Schema), Has.None.EqualTo("pg_catalog").And.None.EqualTo("information_schema"));
		Assert.That(all.Indexes.Select(m => m.Schema), Has.None.EqualTo("pg_catalog"));
	}


	/// <summary>Tests the objects and roles of the grant wizard.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task GrantWizard_Load()
	{
		CatalogBase catalog = await _OpenAsync();
		string s = _Schema;
		await catalog.ExecuteScriptAsync(["CREATE ROLE " + s + "_reader", "CREATE TABLE " + s + ".b (id int)", "CREATE TABLE " + s + ".a (id int)",
										  "CREATE VIEW " + s + ".v AS SELECT 1 AS x", "CREATE SEQUENCE " + s + ".seq",
										  "CREATE FUNCTION " + s + ".f(a int, b text) RETURNS int LANGUAGE sql RETURN a",
										  "CREATE FUNCTION " + s + ".tf() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RETURN NEW; END; $$",
										  "CREATE PROCEDURE " + s + ".p() LANGUAGE sql AS $$ SELECT 1 $$",
										  "CREATE AGGREGATE " + s + ".agg(int) (SFUNC = int4pl, STYPE = int)"]);

		PostgreSqlGrantWizard wizard = await PostgreSqlGrantWizard.LoadAsync(catalog, s);
		Assert.That(wizard.Schema, Is.EqualTo(s));
		Assert.That(wizard.Objects.Select(m => m.ToString()),
					Is.EqualTo(new[] { "TABLE " + s + ".a", "TABLE " + s + ".b", "TABLE " + s + ".v", "SEQUENCE " + s + ".seq",
									   "FUNCTION " + s + ".f(a integer, b text)", "FUNCTION " + s + ".tf()", "PROCEDURE " + s + ".p()" }));
		Assert.That(wizard.Objects.Select(m => m.Kind), Is.EqualTo(new[] { CatalogKind.Table, CatalogKind.Table, CatalogKind.View, CatalogKind.Sequence,
																		  CatalogKind.Function, PostgreSqlKinds.TriggerFunction, CatalogKind.Procedure }));
		Assert.That(wizard.Objects[4].Name, Is.EqualTo("f(a integer, b text)"));
		Assert.That(wizard.Objects[0].Owner, Is.EqualTo((await _QueryAsync("SELECT current_user"))[0]));
		Assert.That(wizard.Roles[0], Is.EqualTo("PUBLIC"));
		Assert.That(wizard.Roles, Does.Contain(s + "_reader"));
		Assert.That(wizard.Roles.Where(m => m.StartsWith("pg_")), Is.Empty);
		Assert.That(wizard.Available["TABLE"], Does.Contain("SELECT").And.Contain("TRUNCATE"));
		Assert.That(wizard.Available["TABLE"].Contains("MAINTAIN"), Is.EqualTo(int.Parse((await _QueryAsync("SHOW server_version_num"))[0]!) >= 170000));
		Assert.That(wizard.Available["SEQUENCE"], Is.EqualTo(new[] { "USAGE", "SELECT", "UPDATE" }));
		Assert.That(wizard.Available["FUNCTION"], Is.EqualTo(new[] { "EXECUTE" }));
	}


	/// <summary>Tests the statements of the grant wizard and runs them.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task GrantWizard_Statements()
	{
		CatalogBase catalog = await _OpenAsync();
		string s = _Schema, r = (s + "_reader"), w = ("\"" + s + "_Writer\"");
		await catalog.ExecuteScriptAsync(["CREATE ROLE " + r, "CREATE ROLE " + w, "CREATE TABLE " + s + ".a (id int)", "CREATE TABLE " + s + ".b (id int)",
										  "CREATE SEQUENCE " + s + ".seq", "CREATE FUNCTION " + s + ".f() RETURNS int LANGUAGE sql RETURN 1",
										  "REVOKE EXECUTE ON FUNCTION " + s + ".f() FROM PUBLIC"]);
		PostgreSqlGrantWizard wizard = await PostgreSqlGrantWizard.LoadAsync(catalog, s);
		List<PostgreSqlGrantObject> all = wizard.Objects.ToList();
		string[] roles = [r, s + "_Writer"];

		Assert.That(wizard.GetError([], roles, _Privileges(("TABLE", ["SELECT"]))), Is.EqualTo("Select at least one object."));
		Assert.That(wizard.GetError(all, [], _Privileges(("TABLE", ["SELECT"]))), Is.EqualTo("Select at least one role."));
		Assert.That(wizard.GetError(all.Where(m => m.ObjectType == "FUNCTION"), roles, _Privileges(("TABLE", ["SELECT"]))),
					Is.EqualTo("Select at least one privilege for the selected objects."));
		Assert.That(wizard.GetError(all, ["PUBLIC"], _Privileges(("TABLE", ["SELECT"])), grantOption: true), Is.EqualTo("Grant options can only be granted to roles, not to PUBLIC."));
		Assert.That(wizard.GetError(all, ["PUBLIC"], _Privileges(("TABLE", ["SELECT"])), revoke: true, grantOption: true), Is.Null);
		Assert.Throws<InvalidOperationException>(() => wizard.GetStatements([], roles, _Privileges(("TABLE", ["SELECT"]))));

		Dictionary<string, IReadOnlyCollection<string>> privileges = _Privileges(("TABLE", ["INSERT", "SELECT"]), ("SEQUENCE", ["USAGE"]), ("FUNCTION", ["EXECUTE"]), ("PROCEDURE", []));
		IReadOnlyList<string> grant = wizard.GetStatements(all, roles, privileges);
		Assert.That(grant, Is.EqualTo(new[] { "GRANT SELECT, INSERT ON TABLE " + s + ".a, " + s + ".b TO " + r + ", " + w,
											 "GRANT USAGE ON SEQUENCE " + s + ".seq TO " + r + ", " + w,
											 "GRANT EXECUTE ON FUNCTION " + s + ".f() TO " + r + ", " + w }));
		await catalog.ExecuteScriptAsync(grant);
		Assert.That(await _QueryAsync("SELECT has_table_privilege('" + r + "', '" + s + ".b', 'SELECT'), has_table_privilege('" + r + "', '" + s + ".b', 'UPDATE')"), Is.EqualTo(new[] { "True" }));
		Assert.That(await _QueryAsync("SELECT has_sequence_privilege('" + s + "_Writer', '" + s + ".seq', 'USAGE')"), Is.EqualTo(new[] { "True" }));
		Assert.That(await _QueryAsync("SELECT has_function_privilege('" + r + "', '" + s + ".f()', 'EXECUTE')"), Is.EqualTo(new[] { "True" }));

		IReadOnlyList<string> option = wizard.GetStatements(all.Take(1), [r], _Privileges(("TABLE", ["SELECT"])), grantOption: true);
		Assert.That(option, Is.EqualTo(new[] { "GRANT SELECT ON TABLE " + s + ".a TO " + r + " WITH GRANT OPTION" }));
		await catalog.ExecuteScriptAsync(option);
		Assert.That(await _QueryAsync("SELECT has_table_privilege('" + r + "', '" + s + ".a', 'SELECT WITH GRANT OPTION')"), Is.EqualTo(new[] { "True" }));
		IReadOnlyList<string> revokeOption = wizard.GetStatements(all.Take(1), [r], _Privileges(("TABLE", ["SELECT"])), revoke: true, grantOption: true);
		Assert.That(revokeOption, Is.EqualTo(new[] { "REVOKE GRANT OPTION FOR SELECT ON TABLE " + s + ".a FROM " + r }));
		await catalog.ExecuteScriptAsync(revokeOption);
		Assert.That(await _QueryAsync("SELECT has_table_privilege('" + r + "', '" + s + ".a', 'SELECT WITH GRANT OPTION'), has_table_privilege('" + r + "', '" + s + ".a', 'SELECT')"),
					Is.EqualTo(new[] { "False" }));
		Assert.That(await _QueryAsync("SELECT has_table_privilege('" + r + "', '" + s + ".a', 'SELECT')"), Is.EqualTo(new[] { "True" }));

		IReadOnlyList<string> revoke = wizard.GetStatements(all, roles, privileges, revoke: true);
		Assert.That(revoke[0], Is.EqualTo("REVOKE SELECT, INSERT ON TABLE " + s + ".a, " + s + ".b FROM " + r + ", " + w));
		await catalog.ExecuteScriptAsync(revoke);
		Assert.That(await _QueryAsync("SELECT has_table_privilege('" + r + "', '" + s + ".a', 'SELECT') OR has_function_privilege('" + r + "', '" + s + ".f()', 'EXECUTE')"),
					Is.EqualTo(new[] { "False" }));

		List<PostgreSqlGrantObject> many = Enumerable.Range(0, 150).Select(m => new PostgreSqlGrantObject("TABLE", CatalogKind.Table, "t" + m, s + ".t" + m, "x")).ToList();
		IReadOnlyList<string> chunks = wizard.GetStatements(many, ["PUBLIC"], _Privileges(("TABLE", ["SELECT"])));
		Assert.That(chunks.Count, Is.EqualTo(2));
		Assert.That(chunks[0], Does.StartWith("GRANT SELECT ON TABLE " + s + ".t0, ").And.EndWith(s + ".t99 TO PUBLIC"));
		Assert.That(chunks[1], Does.StartWith("GRANT SELECT ON TABLE " + s + ".t100, ").And.EndWith(s + ".t149 TO PUBLIC"));
	}
}
