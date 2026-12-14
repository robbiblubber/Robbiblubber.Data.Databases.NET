namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests the roles, the privileges and the rules of PostgreSQL.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string;
///          the user must be a superuser or have CREATEROLE. Each test works in a schema of its own and with roles named
///          <c>rqoon_t_…</c>, which are dropped afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlSecurityTests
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


	/// <summary>Gets the folder "Roles" or "Users" of the server.</summary>
	/// <param name="name">Name of the folder.</param>
	/// <returns>Returns the folder, loaded again.</returns>
	private Task<CatalogFolder> _RolesAsync(string name = "Roles")
	{
		CatalogFolder rval = (CatalogFolder) _Provider!.Catalog.Items.Single(m => m.Name == name);
		rval.Invalidate();
		return Task.FromResult(rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: roles                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statements of a new role and of changes, without a server.</summary>
	[Test]
	public void Role_Statements()
	{
		PostgreSqlRoleDefinition role = new("Anna") { CanLogin = true, ConnectionLimit = 3, ValidUntil = "2030-01-01", Comment = "It's me" };
		role.MemberOf.Add(new PostgreSqlMembership("staff", true));

		Assert.That(role.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE ROLE \"Anna\" WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT NOREPLICATION NOBYPASSRLS CONNECTION LIMIT 3 VALID UNTIL '2030-01-01'",
			"GRANT staff TO \"Anna\" WITH ADMIN OPTION",
			"COMMENT ON ROLE \"Anna\" IS 'It''s me'"
		}));

		PostgreSqlRoleDefinition changed = role.Clone();
		changed.Name = "anna";
		changed.CanLogin = false;
		changed.ConnectionLimit = -1;
		changed.ValidUntil = null;
		changed.MemberOf[0] = new PostgreSqlMembership("staff", false);
		changed.MemberOf.Add(new PostgreSqlMembership("sales", false));
		changed.Comment = null;
		changed.Password = string.Empty;

		Assert.That(changed.GetStatements(role), Is.EqualTo(new[]
		{
			"ALTER ROLE \"Anna\" RENAME TO anna",
			"ALTER ROLE anna WITH NOLOGIN CONNECTION LIMIT -1 VALID UNTIL 'infinity' PASSWORD NULL",
			"REVOKE ADMIN OPTION FOR staff FROM anna",
			"GRANT sales TO anna",
			"COMMENT ON ROLE anna IS NULL"
		}));
		Assert.That(role.Clone().GetStatements(role), Is.Empty);

		changed.MemberOf.Add(new PostgreSqlMembership("anna", false));
		Assert.That(changed.GetError(), Is.EqualTo("A role cannot be a member of itself."));
		changed.MemberOf[^1] = new PostgreSqlMembership("sales", true);
		Assert.That(changed.GetError(), Is.EqualTo("sales is listed more than once."));
		Assert.That(new PostgreSqlRoleDefinition(" ").GetError(), Is.EqualTo("Enter a name."));
		Assert.That(new PostgreSqlRoleDefinition("pg_mine").GetError(), Is.Not.Null);
		Assert.That(new PostgreSqlRoleDefinition("x") { ConnectionLimit = -2 }.GetError(), Is.Not.Null);
	}


	/// <summary>Tests the SCRAM-SHA-256 verifier of passwords.</summary>
	[Test]
	public void Role_ScramVerifier()
	{
		byte[] salt = Convert.FromBase64String("W22ZaJ0SNY7soEsUEjb6gQ==");
		string verifier = PostgreSqlRoleDefinition.CreateScramVerifier("pencil", salt);

		Assert.That(verifier, Does.StartWith("SCRAM-SHA-256$4096:W22ZaJ0SNY7soEsUEjb6gQ==$"));
		Assert.That(verifier.Split('$')[2].Split(':').Select(m => Convert.FromBase64String(m).Length), Is.EqualTo(new[] { 32, 32 }));
		Assert.That(PostgreSqlRoleDefinition.CreateScramVerifier("pencil", salt), Is.EqualTo(verifier));
		Assert.That(PostgreSqlRoleDefinition.CreateScramVerifier("pencil"), Is.Not.EqualTo(verifier));

		PostgreSqlRoleDefinition role = new("u") { CanLogin = true, Password = "secret" };
		string create = role.GetStatements(null)[0];
		Assert.That(create, Does.Contain(" PASSWORD 'SCRAM-SHA-256$4096:").And.Not.Contain("secret"));
	}


	/// <summary>Tests creating, reading, changing and dropping roles on the server, and logging in with the new password.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Role_CreateChangeDrop()
	{
		await _OpenAsync();
		string group = _Prefix + "staff", user = _Prefix + "anna";

		await _ApplyAsync(new PostgreSqlRoleDefinition(group).GetStatements(null));
		PostgreSqlRoleDefinition role = new(user) { CanLogin = true, ConnectionLimit = 3, ValidUntil = "2099-01-01 00:00:00+00", Password = "Se;cr'et", Comment = "Anna" };
		role.MemberOf.Add(new PostgreSqlMembership(group, true));
		await _ApplyAsync(role.GetStatements(null));

		PostgreSqlRoleDefinition loaded = (await PostgreSqlRoleDefinition.LoadAsync(_Provider!.Catalog, user))!;
		Assert.That(loaded.CanLogin, Is.True);
		Assert.That(loaded.Superuser, Is.False);
		Assert.That(loaded.Inherit, Is.True);
		Assert.That(loaded.ConnectionLimit, Is.EqualTo(3));
		Assert.That(loaded.ValidUntil, Is.EqualTo("2099-01-01 00:00:00+00"));
		Assert.That(loaded.Comment, Is.EqualTo("Anna"));
		Assert.That(loaded.MemberOf, Is.EqualTo(new[] { new PostgreSqlMembership(group, true) }));
		Assert.That(loaded.Password, Is.Null);
		Assert.That(loaded.ReadOnlyReason, Is.Null);
		Assert.That(await _QueryAsync("SELECT rolpassword LIKE 'SCRAM-SHA-256$4096:%' FROM pg_authid WHERE rolname = '" + user + "'"), Is.EqualTo(new[] { "True" }));

		NpgsqlConnectionStringBuilder login = new(_ConnectionString) { Username = user, Password = "Se;cr'et", Pooling = false };
		await using(NpgsqlConnection cn = new(login.ConnectionString))
		{
			await cn.OpenAsync();
			await using NpgsqlCommand cmd = new("SELECT current_user", cn);
			Assert.That(await cmd.ExecuteScalarAsync(), Is.EqualTo(user));
		}

		PostgreSqlRoleDefinition changed = loaded.Clone();
		changed.Name = user + "_x";
		changed.CanLogin = false;
		changed.CreateDatabase = true;
		changed.ConnectionLimit = -1;
		changed.ValidUntil = null;
		changed.MemberOf.Clear();
		changed.Comment = null;
		await _ApplyAsync(changed.GetStatements(loaded));

		Assert.That(await PostgreSqlRoleDefinition.LoadAsync(_Provider.Catalog, user), Is.Null);
		PostgreSqlRoleDefinition again = (await PostgreSqlRoleDefinition.LoadAsync(_Provider.Catalog, user + "_x"))!;
		Assert.That(again.CanLogin, Is.False);
		Assert.That(again.CreateDatabase, Is.True);
		Assert.That(again.ConnectionLimit, Is.EqualTo(-1));
		Assert.That(again.ValidUntil, Is.EqualTo("infinity").Or.Null);
		Assert.That(again.MemberOf, Is.Empty);
		Assert.That(again.Comment, Is.Null);
		Assert.That(changed.GetStatements(again), Is.Empty.Or.EqualTo(new[] { "ALTER ROLE " + PostgreSqlLanguage.Instance.QuoteIdentifier(user + "_x") + " WITH VALID UNTIL 'infinity'" }));

		PostgreSqlRoleDefinition predefined = (await PostgreSqlRoleDefinition.LoadAsync(_Provider.Catalog, "pg_read_all_data"))!;
		Assert.That(predefined.ReadOnlyReason, Is.Not.Null);
		Assert.That(() => predefined.GetStatements(predefined), Throws.InvalidOperationException);
		Assert.That(predefined.GetScript(), Does.StartWith("CREATE ROLE pg_read_all_data WITH NOLOGIN"));
	}


	/// <summary>Tests the folders "Users" and "Roles": kinds, properties, definition, rename and drop with the notice of owned
	///          objects.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Role_Items()
	{
		await _OpenAsync("CREATE ROLE {p}staff; CREATE ROLE {p}anna LOGIN CONNECTION LIMIT 2 IN ROLE {p}staff; COMMENT ON ROLE {p}anna IS 'A';" +
						 "CREATE TABLE owned (id int); ALTER TABLE owned OWNER TO {p}anna; CREATE TABLE seen (id int); GRANT SELECT ON seen TO {p}staff;");
		CatalogFolder users = await _RolesAsync("Users"), roles = await _RolesAsync();
		Assert.That(users.ContentKind, Is.EqualTo(CatalogKind.User));
		Assert.That(roles.ContentKind, Is.EqualTo(CatalogKind.Role));

		IReadOnlyList<ICatalogItem> logins = await users.GetChildrenAsync();
		IReadOnlyList<ICatalogItem> items = await roles.GetChildrenAsync();
		PostgreSqlRoleItem anna = (PostgreSqlRoleItem) logins.Single(m => m.Name == _Prefix + "anna");
		PostgreSqlRoleItem staff = (PostgreSqlRoleItem) items.Single(m => m.Name == _Prefix + "staff");
		ICatalogItem system = items.First(m => m.Name.StartsWith("pg_", StringComparison.Ordinal));

		Assert.That(logins.Cast<PostgreSqlRoleItem>().All(m => m.CanLogin && (m.Kind == CatalogKind.User)), Is.True);
		Assert.That(items.Cast<PostgreSqlRoleItem>().All(m => (!m.CanLogin) && (m.Kind == CatalogKind.Role)), Is.True);
		Assert.That(items.Select(m => m.Name), Does.Not.Contain(_Prefix + "anna"));
		Assert.That(anna.Kind, Is.EqualTo(CatalogKind.User));
		Assert.That(staff.Kind, Is.EqualTo(CatalogKind.Role));
		Assert.That(system.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(items.Last().Name, Does.StartWith("pg_"));
		Assert.That(system.Actions, Is.Empty);
		Assert.That(((IRenameableItem) system).CanRename, Is.False);

		Assert.That(await _PropertyAsync(anna, "canlogin"), Is.True);
		Assert.That(await _PropertyAsync(anna, "connectionlimit"), Is.EqualTo(2));
		Assert.That(await _PropertyAsync(anna, "memberof"), Is.EqualTo(_Prefix + "staff"));
		Assert.That(await _PropertyAsync(staff, "members"), Is.EqualTo(_Prefix + "anna"));
		Assert.That(await _PropertyAsync(anna, "comment"), Is.EqualTo("A"));

		string definition = (await anna.GetDefinitionAsync())!;
		Assert.That(definition, Does.StartWith("CREATE ROLE " + _Prefix + "anna WITH LOGIN NOSUPERUSER").And.Contain("CONNECTION LIMIT 2")
									.And.Contain("GRANT " + _Prefix + "staff TO " + _Prefix + "anna;").And.Contain("COMMENT ON ROLE " + _Prefix + "anna IS 'A';"));

		string? notice = await _Action(anna, "drop").GetNoticeAsync(anna);
		Assert.That(notice, Does.Contain("table " + _Schema + ".owned (owner)"));
		Assert.That(await _Action(staff, "drop").GetNoticeAsync(staff), Does.Contain("table " + _Schema + ".seen").And.Not.Contain("(owner)"));
		Assert.That(_Action(anna, "drop").GetSql(anna), Is.EqualTo("DROP ROLE " + _Prefix + "anna"));

		Assert.That(await anna.GetRenameStatementsAsync("Anna B"), Is.EqualTo(new[] { "ALTER ROLE " + _Prefix + "anna RENAME TO \"Anna B\"" }));
		await anna.RenameAsync(_Prefix + "berta");
		Assert.That((await (await _RolesAsync("Users")).GetChildrenAsync()).Select(m => m.Name), Does.Contain(_Prefix + "berta").And.Not.Contain(_Prefix + "anna"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: privileges                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the privileges of a table: reading, granting with grant option, revoking.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Privileges_Table()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE ROLE {p}reader; CREATE ROLE {p}writer; CREATE TABLE t (id int);");
		ICatalogItem table = await _ChildAsync(await _ChildAsync(schema, "Tables"), "t");
		string reader = _Prefix + "reader", writer = _Prefix + "writer", owner = (await _QueryAsync("SELECT current_user")).Single()!;

		Assert.That(PostgreSqlPrivileges.HasPrivileges(table), Is.True);
		PostgreSqlPrivileges original = (await PostgreSqlPrivileges.LoadAsync(table))!;
		Assert.That(original.ObjectType, Is.EqualTo("TABLE"));
		Assert.That(original.Owner, Is.EqualTo(owner));
		Assert.That(original.Grants.Select(m => m.Role), Is.EqualTo(new[] { owner }));
		Assert.That(original.Available, Does.Contain("SELECT").And.Contain("TRIGGER"));

		PostgreSqlPrivileges changed = original.Clone();
		PostgreSqlGrant r = new(reader);
		r.Privileges.UnionWith(["SELECT", "INSERT"]);
		r.GrantOptions.Add("INSERT");
		PostgreSqlGrant p = new(PostgreSqlPrivileges.PUBLIC);
		p.Privileges.Add("SELECT");
		changed.Grants.AddRange([r, p]);

		string name = PostgreSqlPrivileges.GetSqlName(table);
		Assert.That(name, Is.EqualTo(_Schema + ".t"));
		Assert.That(changed.GetStatements(original, name), Is.EqualTo(new[]
		{
			"GRANT SELECT ON TABLE " + name + " TO " + reader,
			"GRANT INSERT ON TABLE " + name + " TO " + reader + " WITH GRANT OPTION",
			"GRANT SELECT ON TABLE " + name + " TO PUBLIC"
		}));
		await _ApplyAsync(changed.GetStatements(original, name));

		PostgreSqlPrivileges loaded = (await PostgreSqlPrivileges.LoadAsync(table))!;
		Assert.That(loaded.Grants.Select(m => m.Role), Is.EqualTo(new[] { owner, PostgreSqlPrivileges.PUBLIC, reader }));
		PostgreSqlGrant lr = loaded.Grants.Single(m => m.Role == reader);
		Assert.That(lr.Privileges, Is.EquivalentTo(new[] { "SELECT", "INSERT" }));
		Assert.That(lr.GrantOptions, Is.EquivalentTo(new[] { "INSERT" }));
		Assert.That(changed.GetStatements(loaded, name), Is.Empty);

		PostgreSqlPrivileges second = loaded.Clone();
		PostgreSqlGrant sr = second.Grants.Single(m => m.Role == reader);
		sr.Privileges.Remove("SELECT");
		sr.GrantOptions.Clear();
		second.Grants.RemoveAll(m => m.Role == PostgreSqlPrivileges.PUBLIC);
		PostgreSqlGrant w = new(writer);
		w.Privileges.UnionWith(["UPDATE", "DELETE"]);
		w.GrantOptions.UnionWith(["UPDATE", "DELETE"]);
		second.Grants.Add(w);

		Assert.That(second.GetStatements(loaded, name), Is.EqualTo(new[]
		{
			"REVOKE SELECT ON TABLE " + name + " FROM PUBLIC",
			"REVOKE SELECT ON TABLE " + name + " FROM " + reader,
			"REVOKE GRANT OPTION FOR INSERT ON TABLE " + name + " FROM " + reader,
			"GRANT UPDATE, DELETE ON TABLE " + name + " TO " + writer + " WITH GRANT OPTION"
		}));
		await _ApplyAsync(second.GetStatements(loaded, name));
		Assert.That(second.GetStatements((await PostgreSqlPrivileges.LoadAsync(table))!, name), Is.Empty);

		PostgreSqlPrivileges twice = second.Clone();
		twice.Grants.Add(new PostgreSqlGrant(writer));
		Assert.That(twice.GetError(), Does.Contain(writer));
		Assert.That(() => twice.GetStatements(second, name), Throws.InvalidOperationException);
	}


	/// <summary>Tests the privileges of the other kinds of objects and their defaults.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Privileges_Kinds()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE ROLE {p}app; CREATE SEQUENCE counter; CREATE FUNCTION twice(n int) RETURNS int LANGUAGE sql AS 'SELECT n * 2';" +
													   "CREATE PROCEDURE noop() LANGUAGE sql AS 'SELECT 1'; CREATE TYPE mood AS ENUM ('ok'); CREATE DOMAIN posint AS int CHECK (VALUE > 0);" +
													   "CREATE VIEW v AS SELECT 1 AS one;");
		string app = _Prefix + "app";
		ICatalogItem database = _Provider!.Catalog.Items[0];
		ICatalogItem sequence = await _ChildAsync(await _ChildAsync(schema, "Sequences"), "counter");
		ICatalogItem function = await _ChildAsync(await _ChildAsync(schema, "Functions"), "twice");
		ICatalogItem procedure = await _ChildAsync(await _ChildAsync(schema, "Procedures"), "noop");
		ICatalogItem type = await _ChildAsync(await _ChildAsync(schema, "Types"), "mood");
		ICatalogItem domain = await _ChildAsync(await _ChildAsync(schema, "Domains"), "posint");
		ICatalogItem view = await _ChildAsync(await _ChildAsync(schema, "Views"), "v");

		async Task<PostgreSqlPrivileges> Check(ICatalogItem item, string objectType, string[] available, string? publicPrivilege)
		{
			PostgreSqlPrivileges rval = (await PostgreSqlPrivileges.LoadAsync(item))!;
			Assert.That(rval.ObjectType, Is.EqualTo(objectType), item.Name);
			Assert.That(rval.Available, Is.EqualTo(available), item.Name);
			PostgreSqlGrant? pub = rval.Grants.FirstOrDefault(m => m.Role == PostgreSqlPrivileges.PUBLIC);
			Assert.That(pub?.Privileges.Contains(publicPrivilege ?? "-"), Is.EqualTo((publicPrivilege is null) ? null : true), item.Name);
			return rval;
		}

		await Check(database, "DATABASE", ["CONNECT", "CREATE", "TEMPORARY"], "CONNECT");
		await Check(schema, "SCHEMA", ["USAGE", "CREATE"], null);
		await Check(sequence, "SEQUENCE", ["USAGE", "SELECT", "UPDATE"], null);
		await Check(type, "TYPE", ["USAGE"], "USAGE");
		await Check(domain, "DOMAIN", ["USAGE"], "USAGE");
		await Check(view, "TABLE", (await PostgreSqlPrivileges.LoadAsync(await _ChildAsync(await _ChildAsync(schema, "Views"), "v")))!.Available.ToArray(), null);
		await Check(procedure, "PROCEDURE", ["EXECUTE"], "EXECUTE");
		PostgreSqlPrivileges routine = await Check(function, "FUNCTION", ["EXECUTE"], "EXECUTE");

		string name = PostgreSqlPrivileges.GetSqlName(function);
		PostgreSqlPrivileges changed = routine.Clone();
		changed.Grants.RemoveAll(m => m.Role == PostgreSqlPrivileges.PUBLIC);
		PostgreSqlGrant g = new(app);
		g.Privileges.Add("EXECUTE");
		changed.Grants.Add(g);
		Assert.That(changed.GetStatements(routine, name), Is.EqualTo(new[] { "REVOKE EXECUTE ON FUNCTION " + name + " FROM PUBLIC", "GRANT EXECUTE ON FUNCTION " + name + " TO " + app }));
		await _ApplyAsync(changed.GetStatements(routine, name));
		Assert.That((await PostgreSqlPrivileges.LoadAsync(function))!.Grants.Select(m => m.Role), Does.Contain(app).And.Not.Contain(PostgreSqlPrivileges.PUBLIC));

		Assert.That(PostgreSqlPrivileges.GetSqlName(database), Is.EqualTo(PostgreSqlLanguage.Instance.QuoteIdentifier(database.Name)));
		Assert.That(PostgreSqlPrivileges.GetSqlName(schema), Is.EqualTo(_Schema));
		Assert.That(PostgreSqlPrivileges.HasPrivileges(await _ChildAsync(await _ChildAsync(database, "Schemas"), "pg_catalog")), Is.False);
		Assert.That(PostgreSqlPrivileges.HasPrivileges(await _ChildAsync(schema, "Tables")), Is.False);

		PostgreSqlPrivileges fresh = new("SEQUENCE") { Owner = "me" };
		PostgreSqlGrant own = new("me");
		own.Privileges.Add("USAGE");
		PostgreSqlGrant use = new(app);
		use.Privileges.Add("USAGE");
		fresh.Grants.AddRange([own, use]);
		Assert.That(fresh.GetStatements(null, "s.q"), Is.EqualTo(new[] { "GRANT USAGE ON SEQUENCE s.q TO " + app }));
		Assert.That(() => new PostgreSqlPrivileges("INDEX"), Throws.ArgumentException);
	}


	/// <summary>Tests the privileges of columns: reading, granting, revoking and reading by name.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Privileges_Column()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE ROLE {p}clerk; CREATE TABLE \"Order\" (id int, \"Net Price\" numeric, note text); " +
													   "GRANT SELECT (id, note), UPDATE (note) ON \"Order\" TO {p}clerk; CREATE VIEW v AS SELECT 1 AS one;");
		string clerk = _Prefix + "clerk", owner = (await _QueryAsync("SELECT current_user")).Single()!;
		ICatalogItem table = await _ChildAsync(await _ChildAsync(schema, "Tables"), "Order");
		CatalogFolder columns = (CatalogFolder) await _ChildAsync(table, "Columns");
		ICatalogItem note = await _ChildAsync(columns, "note"), price = await _ChildAsync(columns, "Net Price");

		Assert.That(PostgreSqlPrivileges.HasPrivileges(note), Is.True);
		Assert.That(PostgreSqlPrivileges.HasPrivileges(await _ChildAsync(await _ChildAsync(await _ChildAsync(await _ChildAsync(schema, "Views"), "v"), "Columns"), "one")), Is.True);
		Assert.That(PostgreSqlPrivileges.HasPrivileges(columns), Is.False);
		Assert.That(PostgreSqlPrivileges.GetSqlName(price), Is.EqualTo(_Schema + ".\"Order\" (\"Net Price\")"));

		PostgreSqlPrivileges n = (await PostgreSqlPrivileges.LoadAsync(note))!;
		Assert.That((n.ObjectType, n.Owner, n.Column), Is.EqualTo(("COLUMN", owner, "note")));
		Assert.That(n.Available, Is.EqualTo(new[] { "SELECT", "INSERT", "UPDATE", "REFERENCES" }));
		Assert.That(n.Grants.Select(m => m.Role), Is.EqualTo(new[] { clerk }), "Columns have no default privileges.");
		Assert.That(n.Grants[0].Privileges, Is.EquivalentTo(new[] { "SELECT", "UPDATE" }));

		PostgreSqlPrivileges p = (await PostgreSqlPrivileges.LoadAsync(price))!;
		Assert.That(p.Grants, Is.Empty);
		PostgreSqlPrivileges changed = p.Clone();
		PostgreSqlGrant g = new(clerk);
		g.Privileges.UnionWith(["SELECT", "REFERENCES"]);
		g.GrantOptions.Add("SELECT");
		changed.Grants.Add(g);

		string name = PostgreSqlPrivileges.GetSqlName(price), on = " ON TABLE " + _Schema + ".\"Order\" TO " + clerk;
		Assert.That(changed.GetStatements(p, name), Is.EqualTo(new[] { "GRANT REFERENCES (\"Net Price\")" + on, "GRANT SELECT (\"Net Price\")" + on + " WITH GRANT OPTION" }));
		await _ApplyAsync(changed.GetStatements(p, name));
		Assert.That(await _QueryAsync("SELECT has_column_privilege('" + clerk + "', '" + _Schema + ".\"Order\"', 'Net Price', 'SELECT WITH GRANT OPTION')"), Is.EqualTo(new[] { "True" }));

		PostgreSqlPrivileges loaded = (await PostgreSqlPrivileges.LoadByNameAsync(_Provider!.Catalog, "COLUMN", name))!;
		Assert.That(loaded.Column, Is.EqualTo("Net Price"));
		Assert.That(changed.GetStatements(loaded, name), Is.Empty);
		Assert.That((await PostgreSqlPrivileges.LoadByNameAsync(_Provider.Catalog, "COLUMN", _Schema + ".\"Order\" (NOTE)"))!.Grants.Select(m => m.Role), Is.EqualTo(new[] { clerk }),
					"Unquoted names are folded to lower case.");
		Assert.That(await PostgreSqlPrivileges.LoadByNameAsync(_Provider.Catalog, "COLUMN", _Schema + ".\"Order\" (missing)"), Is.Null);

		PostgreSqlPrivileges revoked = loaded.Clone();
		revoked.Grants.Clear();
		Assert.That(revoked.GetStatements(loaded, name), Is.EqualTo(new[] { "REVOKE SELECT (\"Net Price\"), REFERENCES (\"Net Price\")" + on.Replace(" TO ", " FROM ") }));
		await _ApplyAsync(revoked.GetStatements(loaded, name));
		Assert.That((await PostgreSqlPrivileges.LoadAsync(price))!.Grants, Is.Empty);
		Assert.That(() => PostgreSqlPrivileges.LoadAsync(_Provider.Catalog, "COLUMN", 1), Throws.ArgumentException);
	}


	/// <summary>Tests that the export writes the privileges and those of the columns, and that they are the same after an
	///          import.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Privileges_Export()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE ROLE {p}app; CREATE TABLE t (id int, secret text); CREATE SEQUENCE counter; " +
													   "CREATE FUNCTION twice(n int) RETURNS int LANGUAGE sql AS 'SELECT n * 2'; CREATE VIEW v AS SELECT id FROM t; " +
													   "GRANT SELECT, INSERT ON t TO {p}app WITH GRANT OPTION; GRANT UPDATE (secret) ON t TO {p}app; " +
													   "GRANT USAGE ON SEQUENCE counter TO PUBLIC; REVOKE EXECUTE ON FUNCTION twice(int) FROM PUBLIC; " +
													   "GRANT EXECUTE ON FUNCTION twice(int) TO {p}app; GRANT SELECT ON v TO PUBLIC; REVOKE TRIGGER ON t FROM CURRENT_USER;");
		string app = _Prefix + "app", owner = (await _QueryAsync("SELECT current_user")).Single()!;
		await _QueryAsync("GRANT USAGE ON SCHEMA " + _Schema + " TO " + app);
		string acl = "SELECT c.relname || ':' || COALESCE(c.relacl::text, '-') FROM pg_class c WHERE c.relnamespace = '" + _Schema + "'::regnamespace AND c.relname IN ('t', 'v', 'counter') " +
					 "UNION ALL SELECT a.attname || ':' || COALESCE(a.attacl::text, '-') FROM pg_attribute a WHERE a.attrelid = '" + _Schema + ".t'::regclass AND a.attnum > 0 " +
					 "UNION ALL SELECT p.proname || ':' || COALESCE(p.proacl::text, '-') FROM pg_proc p WHERE p.pronamespace = '" + _Schema + "'::regnamespace " +
					 "UNION ALL SELECT n.nspname || ':' || COALESCE(n.nspacl::text, '-') FROM pg_namespace n WHERE n.nspname = '" + _Schema + "' ORDER BY 1";
		List<string?> before = await _QueryAsync(acl);

		PostgreSqlExportOptions options = new() { Data = false };
		options.Items.Add(schema);
		string script = await new PostgreSqlExporter(_Provider!.Catalog, options).GetScriptAsync();
		string t = _Schema + ".t";
		Assert.That(script, Does.Contain("GRANT USAGE ON SCHEMA " + _Schema + " TO " + app + ";\n"));
		Assert.That(script, Does.Contain("GRANT SELECT, INSERT ON TABLE " + t + " TO " + app + " WITH GRANT OPTION;\n"));
		Assert.That(script, Does.Contain("GRANT UPDATE (secret) ON TABLE " + t + " TO " + app + ";\n"));
		Assert.That(script, Does.Contain("GRANT USAGE ON SEQUENCE " + _Schema + ".counter TO PUBLIC;\n"));
		Assert.That(script, Does.Contain("REVOKE EXECUTE ON FUNCTION " + _Schema + ".twice(n integer) FROM PUBLIC;\n"));
		Assert.That(script, Does.Contain("GRANT SELECT ON TABLE " + _Schema + ".v TO PUBLIC;\n"));
		Assert.That(script, Does.Not.Contain(" FROM " + owner + ";").And.Not.Contain(" TO " + owner + ";"), "The privileges of the owner are left out.");
		Assert.That(script.IndexOf("GRANT SELECT, INSERT", StringComparison.Ordinal), Is.GreaterThan(script.IndexOf("CREATE VIEW", StringComparison.Ordinal)));

		options.Privileges = false;
		Assert.That(await new PostgreSqlExporter(_Provider.Catalog, options).GetScriptAsync(), Does.Not.Contain("GRANT ").And.Not.Contain("REVOKE "));

		await _QueryAsync("DROP SCHEMA " + _Schema + " CASCADE");
		PostgreSqlScriptResult result = await new PostgreSqlImporter(_Provider.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty, script);

		List<string?> after = await _QueryAsync(acl);
		Assert.That(after.Where(m => !m!.StartsWith("t:", StringComparison.Ordinal)), Is.EqualTo(before.Where(m => !m!.StartsWith("t:", StringComparison.Ordinal))), script);
		Assert.That(await _QueryAsync("SELECT has_table_privilege('" + owner + "', '" + t + "', 'TRIGGER')"), Is.EqualTo(new[] { "True" }), "The owner keeps all privileges.");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: rules                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the folder "Rules" of tables and views: items, definitions, actions and the definition of the table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rules_Items()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE TABLE t (id int); CREATE TABLE log (id int);" +
													   "CREATE RULE keep AS ON DELETE TO t DO INSTEAD NOTHING; COMMENT ON RULE keep ON t IS 'No deletes';" +
													   "CREATE RULE copy AS ON INSERT TO t DO ALSO INSERT INTO log VALUES (NEW.id); ALTER TABLE t DISABLE RULE copy;" +
													   "CREATE VIEW v AS SELECT id FROM t; CREATE RULE ins AS ON INSERT TO v DO INSTEAD INSERT INTO t VALUES (NEW.id);" +
													   "CREATE MATERIALIZED VIEW m AS SELECT 1 AS one;");
		PostgreSqlTableItem table = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(schema, "Tables"), "t");
		PostgreSqlTableItem view = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(schema, "Views"), "v");
		PostgreSqlTableItem mview = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(schema, "Materialized Views"), "m");

		CatalogFolder rules = (CatalogFolder) await _ChildAsync(table, "Rules");
		Assert.That(rules.ContentKind, Is.EqualTo(PostgreSqlKinds.Rule));
		Assert.That((await rules.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "copy", "keep" }));
		Assert.That((await (await _ChildAsync(view, "Rules")).GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "ins" }));
		Assert.That((await mview.GetChildrenAsync()).Select(m => m.Name), Does.Not.Contain("Rules"));

		ICatalogItem keep = await _ChildAsync(rules, "keep"), copy = await _ChildAsync(rules, "copy");
		string name = _Schema + ".t";
		Assert.That(keep.Kind, Is.EqualTo(PostgreSqlKinds.Rule));
		Assert.That(keep.Kind.Base, Is.EqualTo(CatalogKind.Trigger));
		Assert.That(keep.QualifiedName, Is.EqualTo(name + ".keep"));
		Assert.That(await keep.GetDefinitionAsync(), Is.EqualTo("CREATE RULE keep AS\n    ON DELETE TO " + name + " DO INSTEAD NOTHING;\nCOMMENT ON RULE keep ON " + name + " IS 'No deletes';\n"));
		Assert.That(await copy.GetDefinitionAsync(), Does.Contain("ALTER TABLE " + name + " DISABLE RULE copy;"));
		Assert.That(await _PropertyAsync(keep, "event"), Is.EqualTo("DELETE"));
		Assert.That(await _PropertyAsync(keep, "instead"), Is.True);
		Assert.That(await _PropertyAsync(copy, "instead"), Is.False);
		Assert.That(await _PropertyAsync(copy, "enabled"), Is.EqualTo("DISABLED"));
		Assert.That(copy.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);

		Assert.That(_Action(keep, "drop").GetSql(keep), Is.EqualTo("DROP RULE keep ON " + name));
		Assert.That(_Action(keep, "drop.cascade").GetSql(keep), Is.EqualTo("DROP RULE keep ON " + name + " CASCADE"));
		Assert.That(_Action(keep, "disable").GetSql(keep), Is.EqualTo("ALTER TABLE " + name + " DISABLE RULE keep"));
		Assert.That(_Action(copy, "enable").GetSql(copy), Is.EqualTo("ALTER TABLE " + name + " ENABLE RULE copy"));
		Assert.That(await ((IRenameableItem) keep).GetRenameStatementsAsync("Keep it"), Is.EqualTo(new[] { "ALTER RULE keep ON " + name + " RENAME TO \"Keep it\"" }));

		string definition = (await table.GetDefinitionAsync())!;
		Assert.That(definition, Does.Contain("CREATE RULE copy AS\n    ON INSERT TO " + name + " DO  INSERT INTO " + _Schema + ".log (id)"));
		Assert.That(definition, Does.Contain("CREATE RULE keep AS\n    ON DELETE TO " + name + " DO INSTEAD NOTHING;"));
		Assert.That(await view.GetDefinitionAsync(), Does.Contain("CREATE RULE ins AS"));

		await _Action(keep, "drop").ExecuteAsync(keep);
		rules.Invalidate();
		Assert.That((await rules.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "copy" }));
	}


	/// <summary>Tests that the export creates rules after the rows, so INSERT rules do not change them.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Rules_Export()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync("CREATE TABLE t (id int); INSERT INTO t VALUES (1), (2); CREATE RULE skip AS ON INSERT TO t DO INSTEAD NOTHING;");

		PostgreSqlExportOptions options = new() { DataFormat = PostgreSqlDataFormat.INSERT };
		options.Items.Add(schema);
		string script = await new PostgreSqlExporter(_Provider!.Catalog, options).GetScriptAsync();
		Assert.That(script.IndexOf("CREATE RULE skip", StringComparison.Ordinal), Is.GreaterThan(script.IndexOf("INSERT INTO " + _Schema + ".t", StringComparison.Ordinal)));

		await _QueryAsync("DROP SCHEMA " + _Schema + " CASCADE");
		PostgreSqlScriptResult result = await new PostgreSqlImporter(_Provider.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty, script);
		Assert.That(await _QueryAsync("SELECT count(*) FROM " + _Schema + ".t"), Is.EqualTo(new[] { "2" }));
		Assert.That(await _QueryAsync("SELECT rulename FROM pg_rules WHERE schemaname = '" + _Schema + "'"), Is.EqualTo(new[] { "skip" }));
	}
}
