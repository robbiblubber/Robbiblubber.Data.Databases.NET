namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests row level security, the policies and the default privileges of PostgreSQL.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string;
///          the user must be a superuser or have CREATEROLE. Each test works in a schema of its own and with roles named
///          <c>rqoon_t_…</c>, which are dropped afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlRowSecurityTests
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

	/// <summary>Prefix of the roles of the test.</summary>
	private string _Prefix = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the PostgreSQL provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
	}


	/// <summary>Drops the schema and the roles of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTestAsync()
	{
		if(_Provider is null) { return; }

		try
		{
			await _QueryAsync("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
			foreach(string? i in await _QueryAsync("SELECT rolname FROM pg_roles WHERE rolname LIKE '" + _Prefix + "%'"))
			{
				await _QueryAsync("DROP OWNED BY " + PostgreSqlLanguage.Instance.QuoteIdentifier(i!) + "; DROP ROLE " + PostgreSqlLanguage.Instance.QuoteIdentifier(i!));
			}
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

	/// <summary>Gets a child of an item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name or display name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		IReadOnlyList<ICatalogItem> children = await item.GetChildrenAsync();
		ICatalogItem? rval = (children.FirstOrDefault(m => m.Name == name) ?? children.FirstOrDefault(m => m.DisplayName == name));
		Assert.That(rval, Is.Not.Null, name + " in " + item.Name);
		return rval!;
	}


	/// <summary>Gets a property of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="key">Key.</param>
	/// <returns>Returns the value.</returns>
	private static async Task<object?> _PropertyAsync(ICatalogItem item, string key)
	{
		return (await item.GetPropertiesAsync()).FirstOrDefault(m => m.Key == key)?.Value;
	}


	/// <summary>Gets an action of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="key">Key.</param>
	/// <returns>Returns the action.</returns>
	private static ICatalogAction _Action(ICatalogItem item, string key)
	{
		ICatalogAction? rval = item.Actions.FirstOrDefault(m => m.Key == key);
		Assert.That(rval, Is.Not.Null, key + " of " + item.Name);
		return rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server with a new schema, or ignores the test if no server is configured.</summary>
	/// <param name="script">Script that is run in the schema.</param>
	/// <returns>Returns the schema item.</returns>
	private async Task<PostgreSqlSchemaItem> _OpenAsync(string script = "")
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		string id = Guid.NewGuid().ToString("N")[..10];
		_Schema = "rqoon_test_" + id;
		_Prefix = "rqoon_t_" + id + "_";
		await _QueryAsync("CREATE SCHEMA " + _Schema);
		if(script.Length > 0) { await _QueryAsync("SET search_path = " + _Schema + "; " + script.Replace("{p}", _Prefix)); }

		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		await _Provider.OpenAsync();
		return (PostgreSqlSchemaItem) await _ChildAsync(await _ChildAsync(_Provider.Catalog.Items[0], "Schemas"), _Schema);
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


	/// <summary>Executes statements on the catalog connection.</summary>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns a task.</returns>
	private Task _ApplyAsync(IReadOnlyList<string> statements)
	{
		return ((CatalogBase) _Provider!.Catalog).ExecuteScriptAsync(statements);
	}


	/// <summary>Gets the roles folder of the server.</summary>
	/// <returns>Returns the folder, loaded again.</returns>
	private Task<CatalogFolder> _RolesAsync()
	{
		CatalogFolder rval = (CatalogFolder) _Provider!.Catalog.Items.Single(m => m.Name == "Roles");
		rval.Invalidate();
		return Task.FromResult(rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: policies                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statements of a new policy and of changes, without a server.</summary>
	[Test]
	public void Policy_Statements()
	{
		PostgreSqlPolicyDefinition policy = new("s.t", "own rows") { Command = "UPDATE", Using = " owner = current_user ", WithCheck = "owner = current_user", Comment = "Own" };
		policy.Roles.AddRange(["Clerk", "app"]);
		Assert.That(policy.GetStatements(null), Is.EqualTo(new[] { "CREATE POLICY \"own rows\" ON s.t FOR UPDATE TO \"Clerk\", app\n    USING (owner = current_user)\n    WITH CHECK (owner = current_user)",
																  "COMMENT ON POLICY \"own rows\" ON s.t IS 'Own'" }));

		PostgreSqlPolicyDefinition all = new("s.t", "p") { Permissive = false, Using = "true" };
		Assert.That(all.GetStatements(null), Is.EqualTo(new[] { "CREATE POLICY p ON s.t AS RESTRICTIVE TO PUBLIC\n    USING (true)" }));
		Assert.That(all.GetScript(), Is.EqualTo("CREATE POLICY p ON s.t AS RESTRICTIVE TO PUBLIC\n    USING (true);\n"));

		PostgreSqlPolicyDefinition changed = policy.Clone();
		changed.Name = "mine";
		changed.Roles.Clear();
		changed.Using = "owner = session_user";
		changed.Comment = null;
		Assert.That(changed.GetStatements(policy), Is.EqualTo(new[] { "ALTER POLICY \"own rows\" ON s.t RENAME TO mine", "ALTER POLICY mine ON s.t TO PUBLIC\n    USING (owner = session_user)",
																	  "COMMENT ON POLICY mine ON s.t IS NULL" }));
		Assert.That(policy.Clone().GetStatements(policy), Is.Empty);
		Assert.That(policy.Roles, Is.EqualTo(new[] { "Clerk", "app" }));

		PostgreSqlPolicyDefinition recreated = policy.Clone();
		recreated.Command = "ALL";
		Assert.That(recreated.GetStatements(policy)[0], Is.EqualTo("DROP POLICY \"own rows\" ON s.t"));
		Assert.That(recreated.GetStatements(policy)[1], Does.StartWith("CREATE POLICY \"own rows\" ON s.t TO \"Clerk\", app\n"));
		recreated = policy.Clone();
		recreated.WithCheck = " ";
		Assert.That(recreated.GetStatements(policy)[0], Is.EqualTo("DROP POLICY \"own rows\" ON s.t"));

		Assert.That(new PostgreSqlPolicyDefinition("s.t", " ").GetError(), Is.EqualTo("Enter a name."));
		Assert.That(new PostgreSqlPolicyDefinition("s.t", "p") { Command = "INSERT", Using = "true" }.GetError(), Does.Contain("INSERT"));
		Assert.That(new PostgreSqlPolicyDefinition("s.t", "p") { Command = "DELETE", WithCheck = "true" }.GetError(), Does.Contain("DELETE"));
		Assert.That(new PostgreSqlPolicyDefinition("s.t", "p") { Command = "INSERT", WithCheck = "true" }.GetError(), Is.Null);
		Assert.Throws<InvalidOperationException>(() => new PostgreSqlPolicyDefinition("s.t", "").GetStatements(null));
	}


	/// <summary>Tests the policies folder, the items and the definition of the table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Policy_Items()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE ROLE {p}clerk; CREATE TABLE t (id int, owner text); CREATE TABLE u (id int); CREATE VIEW v AS SELECT 1 AS one;" +
													   "ALTER TABLE t ENABLE ROW LEVEL SECURITY; ALTER TABLE t FORCE ROW LEVEL SECURITY;" +
													   "CREATE POLICY own ON t FOR SELECT TO {p}clerk USING (owner = current_user); COMMENT ON POLICY own ON t IS 'Own rows';" +
													   "CREATE POLICY ins ON t AS RESTRICTIVE FOR INSERT WITH CHECK (id > 0);" +
													   "CREATE POLICY off ON u USING (true);");
		PostgreSqlTableItem t = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(schema, "Tables"), "t");
		PostgreSqlTableItem u = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(schema, "Tables"), "u");
		PostgreSqlTableItem v = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(schema, "Views"), "v");
		string name = _Schema + ".t", clerk = _Prefix + "clerk";

		CatalogFolder policies = (CatalogFolder) await _ChildAsync(t, "Policies");
		Assert.That(policies.ContentKind, Is.EqualTo(PostgreSqlKinds.Policy));
		Assert.That((await t.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "Columns", "Constraints", "Indexes", "Triggers", "Rules", "Policies", "Referenced by" }));
		Assert.That((await v.GetChildrenAsync()).Select(m => m.Name), Does.Not.Contain("Policies"));
		Assert.That((await policies.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "ins", "own" }));

		ICatalogItem own = await _ChildAsync(policies, "own"), ins = await _ChildAsync(policies, "ins");
		Assert.That(own.Kind.Base, Is.EqualTo(CatalogKind.Privilege));
		Assert.That(own.Flags.HasFlag(CatalogItemFlag.INVALID), Is.False);
		Assert.That(await own.GetDefinitionAsync(), Is.EqualTo("CREATE POLICY own ON " + name + " FOR SELECT TO " + clerk + "\n    USING (owner = CURRENT_USER);\n" +
															   "COMMENT ON POLICY own ON " + name + " IS 'Own rows';\n"));
		Assert.That(await _PropertyAsync(own, "command"), Is.EqualTo("SELECT"));
		Assert.That(await _PropertyAsync(own, "roles"), Is.EqualTo(clerk));
		Assert.That(await _PropertyAsync(own, "using"), Is.EqualTo("owner = CURRENT_USER"));
		Assert.That(await _PropertyAsync(ins, "policytype"), Is.EqualTo("RESTRICTIVE"));
		Assert.That(await _PropertyAsync(ins, "roles"), Is.EqualTo("PUBLIC"));
		Assert.That(await _PropertyAsync(ins, "withcheck"), Is.EqualTo("id > 0"));
		Assert.That((await _ChildAsync((CatalogFolder) await _ChildAsync(u, "Policies"), "off")).Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);

		Assert.That(_Action(own, "drop").GetSql(own), Is.EqualTo("DROP POLICY own ON " + name));
		Assert.That(await ((IRenameableItem) own).GetRenameStatementsAsync("mine"), Is.EqualTo(new[] { "ALTER POLICY own ON " + name + " RENAME TO mine" }));

		string definition = (await t.GetDefinitionAsync())!;
		Assert.That(definition, Does.Contain("ALTER TABLE " + name + " ENABLE ROW LEVEL SECURITY;\nALTER TABLE " + name + " FORCE ROW LEVEL SECURITY;\nCREATE POLICY ins ON " + name +
											 " AS RESTRICTIVE FOR INSERT TO PUBLIC\n    WITH CHECK (id > 0);\nCREATE POLICY own"));
		Assert.That(await u.GetDefinitionAsync(), Does.Not.Contain("ROW LEVEL SECURITY"));

		PostgreSqlPolicyDefinition loaded = (await PostgreSqlPolicyDefinition.LoadAsync(_Provider!.Catalog, name, "own"))!;
		Assert.That(loaded.Roles, Is.EqualTo(new[] { clerk }));
		Assert.That(loaded.Comment, Is.EqualTo("Own rows"));
		PostgreSqlPolicyDefinition changed = loaded.Clone();
		changed.Name = "mine";
		changed.Using = "owner = session_user";
		changed.Roles.Add(PostgreSqlPrivileges.PUBLIC);
		await _ApplyAsync(changed.GetStatements(loaded));
		PostgreSqlPolicyDefinition again = (await PostgreSqlPolicyDefinition.LoadAsync(_Provider.Catalog, name, "mine"))!;
		Assert.That(again.Roles, Is.Empty);
		Assert.That(again.Using, Is.EqualTo("owner = SESSION_USER"));
		Assert.That(again.Comment, Is.EqualTo("Own rows"));

		PostgreSqlPolicyDefinition recreated = again.Clone();
		recreated.Command = "ALL";
		recreated.Permissive = false;
		await _ApplyAsync(recreated.GetStatements(again));
		again = (await PostgreSqlPolicyDefinition.LoadAsync(_Provider.Catalog, name, "mine"))!;
		Assert.That((again.Command, again.Permissive, again.Comment), Is.EqualTo(("ALL", false, "Own rows")));
		Assert.That(await PostgreSqlPolicyDefinition.LoadAsync(_Provider.Catalog, name, "own"), Is.Null);
	}


	/// <summary>Tests row level security in the table definition.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_RowSecurity()
	{
		await _OpenAsync("CREATE TABLE t (id int)");
		PostgreSqlTableDefinition original = (await PostgreSqlTableDefinition.LoadAsync(_Provider!.Catalog, _Schema, "t"))!;
		Assert.That((original.RowSecurity, original.ForceRowSecurity), Is.EqualTo((false, false)));

		PostgreSqlTableDefinition changed = original.Clone();
		changed.RowSecurity = changed.ForceRowSecurity = true;
		string name = _Schema + ".t";
		Assert.That(changed.GetStatements(original), Is.EqualTo(new[] { "ALTER TABLE " + name + " ENABLE ROW LEVEL SECURITY", "ALTER TABLE " + name + " FORCE ROW LEVEL SECURITY" }));
		await _ApplyAsync(changed.GetStatements(original));

		PostgreSqlTableDefinition loaded = (await PostgreSqlTableDefinition.LoadAsync(_Provider.Catalog, _Schema, "t"))!;
		Assert.That((loaded.RowSecurity, loaded.ForceRowSecurity), Is.EqualTo((true, true)));
		changed = loaded.Clone();
		changed.RowSecurity = false;
		changed.ForceRowSecurity = false;
		Assert.That(changed.GetStatements(loaded), Is.EqualTo(new[] { "ALTER TABLE " + name + " DISABLE ROW LEVEL SECURITY", "ALTER TABLE " + name + " NO FORCE ROW LEVEL SECURITY" }));

		PostgreSqlTableDefinition created = new(_Schema, "n") { RowSecurity = true };
		created.Columns.Add(new PostgreSqlColumnDefinition("id", "int"));
		Assert.That(created.GetStatements(null)[1], Is.EqualTo("ALTER TABLE " + _Schema + ".n ENABLE ROW LEVEL SECURITY"));
	}


	/// <summary>Tests that the export enables row level security and creates the policies after the rows.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Policies_Export()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE TABLE t (id int); INSERT INTO t VALUES (1), (-2); ALTER TABLE t ENABLE ROW LEVEL SECURITY; ALTER TABLE t FORCE ROW LEVEL SECURITY;" +
													   "CREATE POLICY pos ON t USING (id > 0) WITH CHECK (id > 0); COMMENT ON POLICY pos ON t IS 'Positive';");

		PostgreSqlExportOptions options = new() { DataFormat = PostgreSqlDataFormat.INSERT };
		options.Items.Add(schema);
		string script = await new PostgreSqlExporter(_Provider!.Catalog, options).GetScriptAsync();
		int data = script.IndexOf("INSERT INTO " + _Schema + ".t", StringComparison.Ordinal);
		Assert.That(script.IndexOf("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), Is.GreaterThan(data));
		Assert.That(script.IndexOf("CREATE POLICY pos", StringComparison.Ordinal), Is.GreaterThan(data));

		await _QueryAsync("DROP SCHEMA " + _Schema + " CASCADE");
		PostgreSqlScriptResult result = await new PostgreSqlImporter(_Provider.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty, script);
		Assert.That(await _QueryAsync("SELECT count(*) FROM " + _Schema + ".t"), Is.EqualTo(new[] { "2" }));
		Assert.That(await _QueryAsync("SELECT relforcerowsecurity FROM pg_class WHERE oid = '" + _Schema + ".t'::regclass"), Is.EqualTo(new[] { "True" }));
		Assert.That(await _QueryAsync("SELECT obj_description(oid, 'pg_policy') FROM pg_policy WHERE polname = 'pos'"), Is.EqualTo(new[] { "Positive" }));

		options.Policies = false;
		script = await new PostgreSqlExporter(_Provider.Catalog, options).GetScriptAsync();
		Assert.That(script, Does.Not.Contain("POLICY").And.Not.Contain("ROW LEVEL SECURITY"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: default privileges                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the default privileges of the database.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task DefaultPrivileges_Database()
	{
		await _OpenAsync("CREATE ROLE {p}owner; CREATE ROLE {p}reader;");
		string owner = _Prefix + "owner", reader = _Prefix + "reader";
		await _QueryAsync("GRANT USAGE, CREATE ON SCHEMA " + _Schema + " TO " + owner);

		PostgreSqlDefaultPrivileges defaults = (await PostgreSqlDefaultPrivileges.LoadAsync(_Provider!.Catalog, null))!;
		Assert.That(PostgreSqlDefaultPrivileges.GetObjectTypes(false), Is.EqualTo(new[] { "TABLES", "SEQUENCES", "FUNCTIONS", "TYPES", "SCHEMAS" }));
		Assert.That(defaults.Schema, Is.Null);
		Assert.That(defaults.Roles, Does.Contain(owner).And.Not.Contain("pg_read_all_data"));
		Assert.That(defaults.Defined.Where(m => m.Role == owner), Is.Empty);

		PostgreSqlPrivileges tables = defaults.Get(owner, "TABLES");
		Assert.That(tables.ObjectType, Is.EqualTo("TABLE"));
		Assert.That(tables.Owner, Is.EqualTo(owner));
		Assert.That(tables.Grants.Select(m => m.Role), Is.EqualTo(new[] { owner }));
		Assert.That(tables.Grants[0].Privileges, Is.EquivalentTo(tables.Available));
		PostgreSqlPrivileges functions = defaults.Get(owner, "FUNCTIONS");
		Assert.That(functions.Grants.Select(m => m.Role), Is.EqualTo(new[] { owner, "PUBLIC" }));

		tables.Grants.Add(new PostgreSqlGrant(reader) { Privileges = { "SELECT" } });
		functions.Grants.RemoveAll(m => m.Role == "PUBLIC");
		Assert.That(defaults.GetStatements(owner, "TABLES", tables), Is.EqualTo(new[] { "ALTER DEFAULT PRIVILEGES FOR ROLE " + owner + " GRANT SELECT ON TABLES TO " + reader }));
		Assert.That(defaults.GetStatements(owner, "FUNCTIONS", functions), Is.EqualTo(new[] { "ALTER DEFAULT PRIVILEGES FOR ROLE " + owner + " REVOKE EXECUTE ON FUNCTIONS FROM PUBLIC" }));
		Assert.That(defaults.GetStatements(owner, "TYPES", defaults.Get(owner, "TYPES")), Is.Empty);
		await _ApplyAsync([.. defaults.GetStatements(owner, "TABLES", tables), .. defaults.GetStatements(owner, "FUNCTIONS", functions)]);

		defaults = (await PostgreSqlDefaultPrivileges.LoadAsync(_Provider.Catalog, null))!;
		Assert.That(defaults.Defined.Where(m => m.Role == owner), Is.EqualTo(new[] { (owner, "TABLES"), (owner, "FUNCTIONS") }));
		Assert.That(defaults.Get(owner, "TABLES").Grants.Select(m => m.Role), Is.EqualTo(new[] { owner, reader }));
		Assert.That(defaults.Get(owner, "FUNCTIONS").Grants.Select(m => m.Role), Is.EqualTo(new[] { owner }));

		await _QueryAsync("SET ROLE " + owner + "; CREATE TABLE " + _Schema + ".made (id int)");
		Assert.That(await _QueryAsync("SELECT has_table_privilege('" + reader + "', '" + _Schema + ".made', 'SELECT')"), Is.EqualTo(new[] { "True" }));

		PostgreSqlPrivileges back = defaults.Get(owner, "TABLES");
		back.Grants.RemoveAll(m => m.Role == reader);
		await _ApplyAsync(defaults.GetStatements(owner, "TABLES", back));
		defaults = (await PostgreSqlDefaultPrivileges.LoadAsync(_Provider.Catalog, null))!;
		Assert.That(defaults.Defined.Where(m => m.Role == owner), Is.EqualTo(new[] { (owner, "FUNCTIONS") }));
	}


	/// <summary>Tests the default privileges of a schema.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task DefaultPrivileges_Schema()
	{
		await _OpenAsync("CREATE ROLE {p}owner; CREATE ROLE {p}reader;");
		string owner = _Prefix + "owner", reader = _Prefix + "reader";
		Assert.That(await PostgreSqlDefaultPrivileges.LoadAsync(_Provider!.Catalog, "rqoon_no_such_schema"), Is.Null);

		PostgreSqlDefaultPrivileges defaults = (await PostgreSqlDefaultPrivileges.LoadAsync(_Provider.Catalog, _Schema))!;
		Assert.That(PostgreSqlDefaultPrivileges.GetObjectTypes(true), Is.EqualTo(new[] { "TABLES", "SEQUENCES", "FUNCTIONS", "TYPES" }));
		Assert.That(defaults.Schema, Is.EqualTo(_Schema));
		Assert.That(defaults.Defined, Is.Empty);
		Assert.That(defaults.Get(owner, "SEQUENCES").Grants, Is.Empty);
		Assert.Throws<ArgumentException>(() => defaults.Get(owner, "SCHEMAS"));

		PostgreSqlPrivileges sequences = defaults.Get(owner, "SEQUENCES");
		sequences.Grants.Add(new PostgreSqlGrant(reader) { Privileges = { "USAGE", "SELECT" }, GrantOptions = { "USAGE", "SELECT" } });
		Assert.That(defaults.GetStatements(owner, "SEQUENCES", sequences),
					Is.EqualTo(new[] { "ALTER DEFAULT PRIVILEGES FOR ROLE " + owner + " IN SCHEMA " + _Schema + " GRANT USAGE, SELECT ON SEQUENCES TO " + reader + " WITH GRANT OPTION" }));
		await _ApplyAsync(defaults.GetStatements(owner, "SEQUENCES", sequences));

		defaults = (await PostgreSqlDefaultPrivileges.LoadAsync(_Provider.Catalog, _Schema))!;
		Assert.That(defaults.Defined, Is.EqualTo(new[] { (owner, "SEQUENCES") }));
		PostgreSqlGrant grant = defaults.Get(owner, "SEQUENCES").Grants.Single();
		Assert.That((grant.Role, grant.GrantOptions.Count), Is.EqualTo((reader, 2)));
	}
}
