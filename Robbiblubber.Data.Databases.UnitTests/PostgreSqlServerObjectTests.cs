namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests the server objects of PostgreSQL: the folders of the database and the server, casts, procedural
///          languages, event triggers, publications, subscriptions, foreign data wrappers, foreign servers, user mappings and
///          tablespaces.</summary>
/// <remarks><para>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection
///          string of a superuser. The objects of the tests are named <c>rqoon_t_so_…</c> and are dropped afterwards.</para>
///          <para>The tests that create tablespaces also need the environment variable <c>RQOON_TEST_POSTGRESQL_TABLESPACE</c>: an
///          empty directory on the server that belongs to the operating system user of PostgreSQL.</para></remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlServerObjectTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Name of the environment variable with the directory for tablespaces on the test server.</summary>
	private const string _TABLESPACE_VARIABLE = "RQOON_TEST_POSTGRESQL_TABLESPACE";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Connection string of the test server.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Prefix of the objects of the test.</summary>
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


	/// <summary>Closes the provider and drops the objects of the test.</summary>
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
			string like = (" LIKE '" + _Prefix + "%'");
			foreach(string? i in await _QueryAsync("SELECT quote_ident(subname) FROM pg_subscription WHERE subname" + like))
			{
				await _QueryAsync("ALTER SUBSCRIPTION " + i + " DISABLE");
				await _QueryAsync("ALTER SUBSCRIPTION " + i + " SET (slot_name = NONE)");
				await _QueryAsync("DROP SUBSCRIPTION " + i);
			}
			foreach(string? i in await _QueryAsync("SELECT quote_ident(evtname) FROM pg_event_trigger WHERE evtname" + like)) { await _QueryAsync("DROP EVENT TRIGGER " + i); }
			foreach(string? i in await _QueryAsync("SELECT quote_ident(pubname) FROM pg_publication WHERE pubname" + like)) { await _QueryAsync("DROP PUBLICATION " + i); }
			foreach(string? i in await _QueryAsync("SELECT quote_ident(fdwname) FROM pg_foreign_data_wrapper WHERE fdwname" + like))
			{
				await _QueryAsync("DROP FOREIGN DATA WRAPPER " + i + " CASCADE");
			}
			foreach(string? i in await _QueryAsync("SELECT quote_ident(lanname) FROM pg_language WHERE lanname" + like)) { await _QueryAsync("DROP LANGUAGE " + i + " CASCADE"); }
			foreach(string? i in await _QueryAsync("SELECT quote_ident(nspname) FROM pg_namespace WHERE nspname" + like)) { await _QueryAsync("DROP SCHEMA " + i + " CASCADE"); }
			foreach(string? i in await _QueryAsync("SELECT quote_ident(spcname) FROM pg_tablespace WHERE spcname" + like)) { await _QueryAsync("DROP TABLESPACE " + i); }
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


	/// <summary>Gets the keys of the actions of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item)
	{
		return item.Actions.Select(m => m.Key).ToArray();
	}


	/// <summary>Gets the value of a property.</summary>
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

	/// <summary>Opens a provider for the test server, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the database of the connection.</returns>
	private async Task<PostgreSqlDatabaseItem> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Prefix = "rqoon_t_so_" + Guid.NewGuid().ToString("N")[..8] + "_";

		_Provider = new() { EnhancedConnectionString = cs! };
		await _Provider.OpenAsync();
		return (PostgreSqlDatabaseItem) _Provider.Catalog.Items[0];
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
	private Task _ApplyAsync(params string[] statements)
	{
		return ((CatalogBase) _Provider!.Catalog).ExecuteScriptAsync(statements);
	}


	/// <summary>Gets the name of an object of the test, quoted.</summary>
	/// <param name="name">Name without the prefix.</param>
	/// <returns>Returns the name.</returns>
	private string _Name(string name)
	{
		return PostgreSqlLanguage.Instance.QuoteIdentifier(_Prefix + name);
	}


	/// <summary>Gets a folder of the database again, with its items loaded again.</summary>
	/// <param name="path">Names of the folders below the database.</param>
	/// <returns>Returns the folder.</returns>
	private async Task<ICatalogItem> _FolderAsync(params string[] path)
	{
		ICatalogItem rval = _Provider!.Catalog.Items[0];
		rval.Invalidate();
		foreach(string i in path) { rval = await _ChildAsync(rval, i); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests without server                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statements that cannot run in a transaction.</summary>
	[Test]
	public void IsNonTransactional_Subscriptions()
	{
		Assert.That(PostgreSqlCatalog.IsNonTransactional("CREATE SUBSCRIPTION s CONNECTION '' PUBLICATION p"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("  alter subscription s refresh publication"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("DROP SUBSCRIPTION s"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("CREATE PUBLICATION p FOR ALL TABLES"), Is.False);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("CREATE TABLESPACE t LOCATION '/x'"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("ALTER TABLESPACE t RENAME TO u"), Is.False);
	}


	/// <summary>Tests the statements of a new tablespace.</summary>
	[Test]
	public void TablespaceDefinition_Create()
	{
		PostgreSqlTablespaceDefinition definition = new("data") { Location = "/srv/pg/data", Owner = "app", SeqPageCost = 1.5, EffectiveIoConcurrency = 200, Comment = "Fast disk" };

		Assert.That(definition.GetError(), Is.Null);
		Assert.That(definition.GetStatements(null), Is.EqualTo(new[] { "CREATE TABLESPACE data OWNER app LOCATION '/srv/pg/data'\n    WITH (seq_page_cost = 1.5, effective_io_concurrency = 200)",
																	 "COMMENT ON TABLESPACE data IS 'Fast disk'" }));
		Assert.That(definition.GetScript(), Does.StartWith("CREATE TABLESPACE data OWNER app LOCATION '/srv/pg/data'\n    WITH (").And.EndWith(";\n\nCOMMENT ON TABLESPACE data IS 'Fast disk';\n"));
		Assert.That(new PostgreSqlTablespaceDefinition("x") { Location = "C:\\pg\\x" }.GetError(), Is.Null);
		Assert.That(new PostgreSqlTablespaceDefinition("x") { Location = "C:\\pg\\x" }.GetStatements(null), Is.EqualTo(new[] { "CREATE TABLESPACE x LOCATION 'C:\\pg\\x'" }));
	}


	/// <summary>Tests the statements that change a tablespace.</summary>
	[Test]
	public void TablespaceDefinition_Alter()
	{
		PostgreSqlTablespaceDefinition original = new("data") { Location = "/srv/pg/data", Owner = "app", SeqPageCost = 1.5, RandomPageCost = 2, Comment = "Fast disk" };
		PostgreSqlTablespaceDefinition changed = original.Clone();

		Assert.That(changed.GetStatements(original), Is.Empty);

		changed.Name = "Data 2";
		changed.Owner = "admin";
		changed.SeqPageCost = null;
		changed.RandomPageCost = 1.1;
		changed.MaintenanceIoConcurrency = 10;
		changed.Comment = null;
		Assert.That(changed.GetStatements(original), Is.EqualTo(new[] { "ALTER TABLESPACE data RENAME TO \"Data 2\"", "ALTER TABLESPACE \"Data 2\" OWNER TO admin",
																	  "ALTER TABLESPACE \"Data 2\" SET (random_page_cost = 1.1, maintenance_io_concurrency = 10)",
																	  "ALTER TABLESPACE \"Data 2\" RESET (seq_page_cost)", "COMMENT ON TABLESPACE \"Data 2\" IS NULL" }));
	}


	/// <summary>Tests the checks of tablespace definitions.</summary>
	[Test]
	public void TablespaceDefinition_Errors()
	{
		PostgreSqlTablespaceDefinition original = new("data") { Location = "/srv/pg/data" };

		Assert.That(new PostgreSqlTablespaceDefinition(" ") { Location = "/x" }.GetError(), Is.EqualTo("Enter a name."));
		Assert.That(new PostgreSqlTablespaceDefinition("pg_x") { Location = "/x" }.GetError(), Does.StartWith("Names that start with pg_"));
		Assert.That(new PostgreSqlTablespaceDefinition("x").GetError(), Is.EqualTo("Enter the directory of the tablespace."));
		Assert.That(new PostgreSqlTablespaceDefinition("x") { Location = "data/x" }.GetError(), Is.EqualTo("The directory must be an absolute path on the server."));
		Assert.That(new PostgreSqlTablespaceDefinition("x") { Location = "/x", RandomPageCost = -1 }.GetError(), Is.EqualTo("The page costs must not be negative."));
		Assert.That(new PostgreSqlTablespaceDefinition("x") { Location = "/x", EffectiveIoConcurrency = 1001 }.GetError(), Is.EqualTo("The I/O concurrency must be between 0 and 1000."));

		PostgreSqlTablespaceDefinition moved = original.Clone();
		moved.Location = "/srv/other";
		Assert.That(moved.GetError(original), Is.EqualTo("The directory of a tablespace cannot be changed."));
		Assert.Throws<InvalidOperationException>(() => moved.GetStatements(original));
	}



	/// <summary>Tests the suggestions in statements of publications, foreign data wrappers, event triggers and TRUNCATE.</summary>
	[Test]
	public void Completion_ServerObjects()
	{
		static SqlCompletionContext Analyze(string text)
		{
			int position = text.IndexOf('|');
			return SqlCompletionAnalyzer.Analyze(PostgreSqlLanguage.Instance, text.Remove(position, 1), position);
		}

		const SqlCompletionKinds TABLES = (SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS);

		Assert.That(Analyze("CREATE PUBLICATION p |").Keywords, Is.EqualTo(new[] { "FOR", "WITH" }));
		Assert.That(Analyze("CREATE PUBLICATION p FOR |").Keywords, Is.EqualTo(new[] { "TABLE", "ALL TABLES", "TABLES IN SCHEMA" }));
		Assert.That(Analyze("CREATE PUBLICATION p FOR TABLE |").Kinds, Is.EqualTo(TABLES));
		Assert.That(Analyze("CREATE PUBLICATION p FOR TABLE s.|").Kinds, Is.EqualTo(SqlCompletionKinds.TABLES));
		Assert.That(Analyze("CREATE PUBLICATION p FOR TABLE s.|").Qualifier, Is.EqualTo(new[] { "s" }));
		Assert.That(Analyze("CREATE PUBLICATION p FOR TABLE a (id, x) WHERE (id > 0), |").Kinds, Is.EqualTo(TABLES | SqlCompletionKinds.KEYWORDS));
		Assert.That(Analyze("CREATE PUBLICATION p FOR TABLES IN SCHEMA |").Kinds, Is.EqualTo(SqlCompletionKinds.SCHEMAS));
		Assert.That(Analyze("ALTER PUBLICATION p ADD |").Keywords, Is.EqualTo(new[] { "TABLE", "TABLES IN SCHEMA" }));
		Assert.That(Analyze("ALTER PUBLICATION p ADD TABLE |").Kinds, Is.EqualTo(TABLES));
		Assert.That(Analyze("CREATE FOREIGN DATA WRAPPER w |").Keywords, Does.Contain("HANDLER").And.Contain("VALIDATOR").And.Contain("OPTIONS"));
		Assert.That(Analyze("CREATE FOREIGN DATA WRAPPER w HANDLER |").Kinds, Is.EqualTo(SqlCompletionKinds.FUNCTIONS));
		Assert.That(Analyze("CREATE EVENT TRIGGER e ON ddl_command_end EXECUTE FUNCTION |").Kinds, Is.EqualTo(SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.SCHEMAS));
		Assert.That(Analyze("TRUNCATE TABLE |").Kinds, Is.EqualTo(TABLES));
		Assert.That(Analyze("CREATE TABLE |").Keywords, Is.EqualTo(new[] { "IF NOT EXISTS" }));
		Assert.That(Analyze("DROP TABLE |").Keywords, Is.EqualTo(new[] { "IF EXISTS" }));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests with server                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the folders of the database and of the server.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Folders()
	{
		PostgreSqlDatabaseItem db = await _OpenAsync();

		Assert.That(_Provider!.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { db.Name, "Databases", "Users", "Roles", "Tablespaces" }));
		Assert.That((await db.GetChildrenAsync()).Select(m => m.Name),
					Is.EqualTo(new[] { "Schemas", "Extensions", "Casts", "Languages", "Event Triggers", "Publications", "Subscriptions", "Foreign Data" }));
		ICatalogItem foreign = await _ChildAsync(db, "Foreign Data");
		Assert.That((await foreign.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "Foreign Data Wrappers", "Foreign Servers", "User Mappings" }));
		Assert.That((await foreign.GetChildrenAsync()).Select(m => ((CatalogFolder) m).ContentKind),
					Is.EqualTo(new[] { PostgreSqlKinds.ForeignDataWrapper, PostgreSqlKinds.ForeignServer, PostgreSqlKinds.UserMapping }));
		Assert.That(((CatalogFolder) await _ChildAsync(db, "Event Triggers")).ContentKind, Is.EqualTo(PostgreSqlKinds.EventTrigger));
		Assert.That(PostgreSqlKinds.EventTrigger.Base, Is.EqualTo(CatalogKind.Trigger));

		ICatalogItem tablespaces = _Provider.Catalog.Items[3];
		Assert.That(tablespaces.Parent, Is.Null);
		Assert.That(((CatalogFolder) tablespaces).ContentKind, Is.EqualTo(PostgreSqlKinds.Tablespace));
		IReadOnlyList<ICatalogItem> items = await tablespaces.GetChildrenAsync();
		Assert.That(items.Select(m => m.Name), Is.SupersetOf(new[] { "pg_default", "pg_global" }));
		ICatalogItem pgDefault = items.Single(m => m.Name == "pg_default");
		Assert.That(pgDefault.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(pgDefault.Actions, Is.Empty);
		Assert.That(((IRenameableItem) pgDefault).CanRename, Is.False);
		Assert.That(await _PropertyAsync(pgDefault, "location"), Is.Null);
		Assert.That(await _PropertyAsync(pgDefault, "size"), Is.Not.Null);
		Assert.That(await pgDefault.GetDefinitionAsync(), Does.StartWith("-- pg_default is a tablespace of the system"));
		Assert.That((await ((PostgreSqlTablespaceItem) pgDefault).GetTablespaceDefinitionAsync())!.ReadOnlyReason, Is.Not.Null);
	}


	/// <summary>Tests casts: system casts, a cast of the user with its definition, properties and actions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Casts()
	{
		await _OpenAsync();
		string s = _Name("s");
		await _ApplyAsync("CREATE SCHEMA " + s, "CREATE TYPE " + s + ".pair AS (a int, b int)",
						  "CREATE FUNCTION " + s + ".pair_text(" + s + ".pair) RETURNS text LANGUAGE sql RETURN ($1).a || '/' || ($1).b",
						  "CREATE CAST (" + s + ".pair AS text) WITH FUNCTION " + s + ".pair_text(" + s + ".pair) AS ASSIGNMENT",
						  "CREATE CAST (" + s + ".pair AS varchar) WITH INOUT",
						  "COMMENT ON CAST (" + s + ".pair AS text) IS 'Pair'");

		ICatalogItem folder = await _FolderAsync("Casts");
		Assert.That(((CatalogFolder) folder).ContentKind, Is.EqualTo(PostgreSqlKinds.Cast));
		IReadOnlyList<ICatalogItem> casts = await folder.GetChildrenAsync();
		ICatalogItem system = casts.Single(m => m.Name == "bigint AS integer");
		Assert.That(system.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(system.Actions, Is.Empty);
		Assert.That(await _PropertyAsync(system, "castcontext"), Is.EqualTo("ASSIGNMENT"));
		Assert.That(await _PropertyAsync(system, "function"), Is.EqualTo("pg_catalog.int4(bigint)"));
		Assert.That(casts.TakeWhile(m => !m.Flags.HasFlag(CatalogItemFlag.SYSTEM)).Count(), Is.EqualTo(casts.Count(m => !m.Flags.HasFlag(CatalogItemFlag.SYSTEM))));

		ICatalogItem pair = casts.Single(m => m.Name == (_Prefix + "s.pair AS text"));
		Assert.That(pair.Kind, Is.EqualTo(PostgreSqlKinds.Cast));
		Assert.That(pair.DisplayName, Is.EqualTo(_Prefix + "s.pair → text"));
		Assert.That(pair.QualifiedName, Is.EqualTo("(" + _Prefix + "s.pair AS text)"));
		Assert.That(pair.Flags, Is.EqualTo(CatalogItemFlag.NONE));
		Assert.That(((IRenameableItem) pair).CanRename, Is.False);
		Assert.That(_Keys(pair), Is.EqualTo(new[] { "drop", "drop.cascade" }));
		Assert.That(await _PropertyAsync(pair, "source"), Is.EqualTo(_Prefix + "s.pair"));
		Assert.That(await _PropertyAsync(pair, "target"), Is.EqualTo("text"));
		Assert.That(await _PropertyAsync(pair, "castmethod"), Is.EqualTo("FUNCTION"));
		Assert.That(await _PropertyAsync(pair, "comment"), Is.EqualTo("Pair"));
		string definition = (await pair.GetDefinitionAsync())!;
		Assert.That(definition, Is.EqualTo("CREATE CAST (" + _Prefix + "s.pair AS text)\n    WITH FUNCTION " + _Prefix + "s.pair_text(" + _Prefix + "s.pair)\n    AS ASSIGNMENT;\n\n" +
										   "COMMENT ON CAST (" + _Prefix + "s.pair AS text) IS 'Pair';\n"));

		ICatalogItem inout = casts.Single(m => m.Name == (_Prefix + "s.pair AS character varying"));
		Assert.That(await inout.GetDefinitionAsync(), Is.EqualTo("CREATE CAST (" + _Prefix + "s.pair AS character varying)\n    WITH INOUT;\n"));
		Assert.That(await _PropertyAsync(inout, "castcontext"), Is.EqualTo("EXPLICIT"));
		Assert.That(await _PropertyAsync(inout, "castmethod"), Is.EqualTo("INOUT"));

		Assert.That(pair.Actions[0].GetSql(pair), Is.EqualTo("DROP CAST (" + _Prefix + "s.pair AS text)"));
		await pair.Actions[0].ExecuteAsync(pair);
		Assert.That((await (await _FolderAsync("Casts")).GetChildrenAsync()).Select(m => m.Name), Does.Not.Contain(_Prefix + "s.pair AS text"));
		await _ApplyAsync(definition.Split(";\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
		Assert.That(await (await _ChildAsync(await _FolderAsync("Casts"), _Prefix + "s.pair AS text")).GetDefinitionAsync(), Is.EqualTo(definition));
	}


	/// <summary>Tests procedural languages: built-in languages, the language of an extension and a language of the user.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Languages()
	{
		await _OpenAsync();
		string l = _Name("pl");
		await _ApplyAsync("CREATE TRUSTED LANGUAGE " + l + " HANDLER plpgsql_call_handler INLINE plpgsql_inline_handler VALIDATOR plpgsql_validator",
						  "COMMENT ON LANGUAGE " + l + " IS 'Copy'");

		ICatalogItem folder = await _FolderAsync("Languages");
		Assert.That(((CatalogFolder) folder).ContentKind, Is.EqualTo(PostgreSqlKinds.Language));
		IReadOnlyList<ICatalogItem> languages = await folder.GetChildrenAsync();
		Assert.That(languages[0].Name, Is.EqualTo(_Prefix + "pl"));

		ICatalogItem sql = languages.Single(m => m.Name == "sql");
		Assert.That(sql.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(sql.Actions, Is.Empty);
		Assert.That(await _PropertyAsync(sql, "procedural"), Is.EqualTo(false));
		Assert.That(await sql.GetDefinitionAsync(), Is.EqualTo("-- sql is built into PostgreSQL; it has no CREATE LANGUAGE.\n"));

		ICatalogItem plpgsql = languages.Single(m => m.Name == "plpgsql");
		Assert.That(plpgsql.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(await _PropertyAsync(plpgsql, "extension"), Is.EqualTo("plpgsql"));
		Assert.That(await plpgsql.GetDefinitionAsync(), Does.StartWith("-- plpgsql belongs to the extension plpgsql.\nCREATE TRUSTED LANGUAGE plpgsql\n    HANDLER pg_catalog.plpgsql_call_handler\n"));

		ICatalogItem pl = languages[0];
		string owner = (await _QueryAsync("SELECT current_user"))[0]!;
		Assert.That(pl.Kind, Is.EqualTo(PostgreSqlKinds.Language));
		Assert.That(pl.Flags, Is.EqualTo(CatalogItemFlag.NONE));
		Assert.That(_Keys(pl), Is.EqualTo(new[] { "drop", "drop.cascade" }));
		Assert.That(await _PropertyAsync(pl, "trusted"), Is.EqualTo(true));
		Assert.That(await _PropertyAsync(pl, "validator"), Is.EqualTo("pg_catalog.plpgsql_validator"));
		Assert.That(await _PropertyAsync(pl, "functioncount"), Is.EqualTo(0L));
		Assert.That(await pl.GetDefinitionAsync(), Is.EqualTo("CREATE TRUSTED LANGUAGE " + _Prefix + "pl\n    HANDLER pg_catalog.plpgsql_call_handler\n" +
															  "    INLINE pg_catalog.plpgsql_inline_handler\n    VALIDATOR pg_catalog.plpgsql_validator;\n" +
															  "ALTER LANGUAGE " + _Prefix + "pl OWNER TO " + owner + ";\n\nCOMMENT ON LANGUAGE " + _Prefix + "pl IS 'Copy';\n"));

		await _ApplyAsync("CREATE SCHEMA " + _Name("s"), "CREATE FUNCTION " + _Name("s") + ".f() RETURNS int LANGUAGE " + l + " AS $$ BEGIN RETURN 1; END; $$");
		pl = await _ChildAsync(await _FolderAsync("Languages"), _Prefix + "pl");
		Assert.That(await _PropertyAsync(pl, "functioncount"), Is.EqualTo(1L));
		Assert.That(await pl.Actions[0].GetNoticeAsync(pl), Does.Contain("function " + _Prefix + "s.f()"));

		Assert.That(((IRenameableItem) pl).CanRename, Is.True);
		await ((IRenameableItem) pl).RenameAsync(_Prefix + "pl2");
		ICatalogItem pl2 = await _ChildAsync(await _FolderAsync("Languages"), _Prefix + "pl2");
		await pl2.Actions.Single(m => m.Key == "drop.cascade").ExecuteAsync(pl2);
		Assert.That(await _QueryAsync("SELECT lanname FROM pg_language WHERE lanname LIKE '" + _Prefix + "%'"), Is.Empty);
		Assert.That(await _QueryAsync("SELECT proname FROM pg_proc WHERE proname = 'f' AND pronamespace = '" + _Prefix + "s'::regnamespace"), Is.Empty);
	}


	/// <summary>Tests event triggers: definition, properties and the actions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task EventTriggers()
	{
		await _OpenAsync();
		await _ApplyAsync("CREATE SCHEMA " + _Name("s"),
						  "CREATE FUNCTION " + _Name("s") + ".f() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN END; $$",
						  "CREATE EVENT TRIGGER " + _Name("e") + " ON ddl_command_end WHEN TAG IN ('CREATE TABLE', 'DROP TABLE') EXECUTE FUNCTION " + _Name("s") + ".f()",
						  "COMMENT ON EVENT TRIGGER " + _Name("e") + " IS 'Watch'");

		ICatalogItem e = await _ChildAsync(await _FolderAsync("Event Triggers"), _Prefix + "e");
		Assert.That(e.Kind, Is.EqualTo(PostgreSqlKinds.EventTrigger));
		Assert.That(e.Flags.HasFlag(CatalogItemFlag.INVALID), Is.False);
		Assert.That(_Keys(e), Is.EqualTo(new[] { "drop", "disable" }));
		Assert.That(await _PropertyAsync(e, "event"), Is.EqualTo("ddl_command_end"));
		Assert.That(await _PropertyAsync(e, "tags"), Is.EqualTo("CREATE TABLE, DROP TABLE"));
		Assert.That(await _PropertyAsync(e, "enabled"), Is.EqualTo(true));
		string definition = (await e.GetDefinitionAsync())!;
		Assert.That(definition, Is.EqualTo("CREATE EVENT TRIGGER " + _Prefix + "e ON ddl_command_end\n    WHEN TAG IN ('CREATE TABLE', 'DROP TABLE')\n    EXECUTE FUNCTION " +
										   _Prefix + "s.f();\n\nCOMMENT ON EVENT TRIGGER " + _Prefix + "e IS 'Watch';\n"));

		await e.Actions.Single(m => m.Key == "disable").ExecuteAsync(e);
		e = await _ChildAsync(await _FolderAsync("Event Triggers"), _Prefix + "e");
		Assert.That(e.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		Assert.That(_Keys(e), Is.EqualTo(new[] { "drop", "enable" }));
		Assert.That(await e.GetDefinitionAsync(), Does.Contain("ALTER EVENT TRIGGER " + _Prefix + "e DISABLE;\n"));

		await ((IRenameableItem) e).RenameAsync(_Prefix + "f");
		ICatalogItem f = await _ChildAsync(await _FolderAsync("Event Triggers"), _Prefix + "f");
		Assert.That(f.Actions.Single(m => m.Key == "drop").GetSql(f), Is.EqualTo("DROP EVENT TRIGGER " + _Prefix + "f"));
		await f.Actions.Single(m => m.Key == "drop").ExecuteAsync(f);
		Assert.That(await _QueryAsync("SELECT evtname FROM pg_event_trigger WHERE evtname LIKE '" + _Prefix + "%'"), Is.Empty);
	}


	/// <summary>Tests publications: definitions with tables, column lists, row filters and schemas, and the round trip of the
	///          definition.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Publications()
	{
		await _OpenAsync();
		string s = _Name("s");
		await _ApplyAsync("CREATE SCHEMA " + s, "CREATE SCHEMA " + _Name("t"),
						  "CREATE TABLE " + s + ".a (id int PRIMARY KEY, name text, secret text)", "CREATE TABLE " + s + ".b (id int PRIMARY KEY)",
						  "CREATE PUBLICATION " + _Name("all") + " FOR ALL TABLES",
						  "CREATE PUBLICATION " + _Name("p") + " FOR TABLE " + s + ".a (id, name) WHERE (id > 0), " + s + ".b " +
						  "WITH (publish = 'insert, update', publish_via_partition_root = true)",
						  "CREATE PUBLICATION " + _Name("q") + " FOR TABLE " + s + ".b, TABLES IN SCHEMA " + _Name("t"),
						  "COMMENT ON PUBLICATION " + _Name("p") + " IS 'Sync'");

		ICatalogItem folder = await _FolderAsync("Publications");
		ICatalogItem all = await _ChildAsync(folder, _Prefix + "all");
		Assert.That(all.Kind, Is.EqualTo(PostgreSqlKinds.Publication));
		Assert.That(await all.GetDefinitionAsync(), Is.EqualTo("CREATE PUBLICATION " + _Prefix + "all\n    FOR ALL TABLES;\n"));
		Assert.That(await _PropertyAsync(all, "alltables"), Is.EqualTo(true));
		Assert.That(_Keys(all), Is.EqualTo(new[] { "drop" }));

		ICatalogItem p = await _ChildAsync(folder, _Prefix + "p");
		Assert.That(await _PropertyAsync(p, "publish"), Is.EqualTo("insert, update"));
		Assert.That(await _PropertyAsync(p, "tablecount"), Is.EqualTo(2L));
		Assert.That(await _PropertyAsync(p, "viaroot"), Is.EqualTo(true));
		string definition = (await p.GetDefinitionAsync())!;
		Assert.That(definition, Is.EqualTo("CREATE PUBLICATION " + _Prefix + "p\n    FOR TABLE " + _Prefix + "s.a (id, name) WHERE ((id > 0)),\n        TABLE " + _Prefix +
										   "s.b\n    WITH (publish = 'insert, update', publish_via_partition_root = true);\n\n" +
										   "COMMENT ON PUBLICATION " + _Prefix + "p IS 'Sync';\n"));
		Assert.That(await (await _ChildAsync(folder, _Prefix + "q")).GetDefinitionAsync(),
					Is.EqualTo("CREATE PUBLICATION " + _Prefix + "q\n    FOR TABLE " + _Prefix + "s.b,\n        TABLES IN SCHEMA " + _Prefix + "t;\n"));

		await p.Actions.Single(m => m.Key == "drop").ExecuteAsync(p);
		await _ApplyAsync(definition.Split(";\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
		Assert.That(await (await _ChildAsync(await _FolderAsync("Publications"), _Prefix + "p")).GetDefinitionAsync(), Is.EqualTo(definition));

		await ((IRenameableItem) all).RenameAsync(_Prefix + "everything");
		Assert.That((await (await _FolderAsync("Publications")).GetChildrenAsync()).Select(m => m.Name), Does.Contain(_Prefix + "everything"));
	}


	/// <summary>Tests subscriptions, created without a connection to a publisher.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Subscriptions()
	{
		await _OpenAsync();
		await _ApplyAsync("CREATE SUBSCRIPTION " + _Name("sub") + " CONNECTION 'host=publisher.invalid dbname=shop' PUBLICATION pub_a, pub_b " +
						  "WITH (connect = false, slot_name = NONE, synchronous_commit = 'local', binary = true)");

		ICatalogItem sub = await _ChildAsync(await _FolderAsync("Subscriptions"), _Prefix + "sub");
		Assert.That(sub.Kind, Is.EqualTo(PostgreSqlKinds.Subscription));
		Assert.That(sub.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		Assert.That(_Keys(sub), Is.EqualTo(new[] { "drop", "enable" }));
		Assert.That(await _PropertyAsync(sub, "publications"), Is.EqualTo("pub_a, pub_b"));
		Assert.That(await _PropertyAsync(sub, "enabled"), Is.EqualTo(false));
		Assert.That(await _PropertyAsync(sub, "slot"), Is.Null);
		Assert.That(await _PropertyAsync(sub, "synchronouscommit"), Is.EqualTo("local"));
		Assert.That(await sub.GetDefinitionAsync(), Is.EqualTo("CREATE SUBSCRIPTION " + _Prefix + "sub\n    CONNECTION 'host=publisher.invalid dbname=shop'\n" +
															   "    PUBLICATION pub_a, pub_b\n    WITH (enabled = false, slot_name = NONE, synchronous_commit = 'local', binary = true);\n"));

		await ((IRenameableItem) sub).RenameAsync(_Prefix + "sub2");
		ICatalogItem sub2 = await _ChildAsync(await _FolderAsync("Subscriptions"), _Prefix + "sub2");
		Assert.That(sub2.Actions.Single(m => m.Key == "enable").GetSql(sub2), Is.EqualTo("ALTER SUBSCRIPTION " + _Prefix + "sub2 ENABLE"));
		await sub2.Actions.Single(m => m.Key == "drop").ExecuteAsync(sub2);
		Assert.That(await _QueryAsync("SELECT subname FROM pg_subscription WHERE subname LIKE '" + _Prefix + "%'"), Is.Empty);
	}


	/// <summary>Tests foreign data wrappers, foreign servers and user mappings: definitions, display names, actions and the round
	///          trip of the definitions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ForeignData()
	{
		await _OpenAsync();
		string w = _Name("w"), srv = _Name("srv");
		string user = (await _QueryAsync("SELECT current_user"))[0]!;
		await _ApplyAsync("CREATE FOREIGN DATA WRAPPER " + w + " OPTIONS (debug 'true')",
						  "CREATE SERVER " + srv + " TYPE 'test' VERSION '1.0' FOREIGN DATA WRAPPER " + w + " OPTIONS (host 'remote', port '5433')",
						  "CREATE USER MAPPING FOR CURRENT_USER SERVER " + srv + " OPTIONS (user 'remote_user', password 'it''s')",
						  "CREATE USER MAPPING FOR PUBLIC SERVER " + srv,
						  "COMMENT ON SERVER " + srv + " IS 'Remote'");

		ICatalogItem wrapper = await _ChildAsync(await _FolderAsync("Foreign Data", "Foreign Data Wrappers"), _Prefix + "w");
		Assert.That(wrapper.Kind, Is.EqualTo(PostgreSqlKinds.ForeignDataWrapper));
		Assert.That(_Keys(wrapper), Is.EqualTo(new[] { "drop", "drop.cascade" }));
		Assert.That(await _PropertyAsync(wrapper, "servercount"), Is.EqualTo(1L));
		Assert.That(await _PropertyAsync(wrapper, "options"), Is.EqualTo("debug=true"));
		string wrapperDefinition = (await wrapper.GetDefinitionAsync())!;
		Assert.That(wrapperDefinition, Is.EqualTo("CREATE FOREIGN DATA WRAPPER " + _Prefix + "w\n    OPTIONS (debug 'true');\n"));
		Assert.That(await wrapper.Actions.Single(m => m.Key == "drop").GetNoticeAsync(wrapper), Does.Contain("server " + _Prefix + "srv"));

		ICatalogItem server = await _ChildAsync(await _FolderAsync("Foreign Data", "Foreign Servers"), _Prefix + "srv");
		Assert.That(server.Kind, Is.EqualTo(PostgreSqlKinds.ForeignServer));
		Assert.That(await _PropertyAsync(server, "wrapper"), Is.EqualTo(_Prefix + "w"));
		Assert.That(await _PropertyAsync(server, "servertype"), Is.EqualTo("test"));
		string serverDefinition = (await server.GetDefinitionAsync())!;
		Assert.That(serverDefinition, Is.EqualTo("CREATE SERVER " + _Prefix + "srv TYPE 'test' VERSION '1.0'\n    FOREIGN DATA WRAPPER " + _Prefix + "w\n" +
												 "    OPTIONS (host 'remote', port '5433');\n\nCOMMENT ON SERVER " + _Prefix + "srv IS 'Remote';\n"));

		IReadOnlyList<ICatalogItem> mappings = (await (await _FolderAsync("Foreign Data", "User Mappings")).GetChildrenAsync()).Where(m => m.DisplayName.EndsWith(" @ " + _Prefix + "srv")).ToList();
		Assert.That(mappings.Select(m => m.DisplayName), Is.EquivalentTo(new[] { "PUBLIC @ " + _Prefix + "srv", user + " @ " + _Prefix + "srv" }));
		ICatalogItem mine = mappings.Single(m => m.Name == user);
		Assert.That(mine.Kind, Is.EqualTo(PostgreSqlKinds.UserMapping));
		Assert.That(((IRenameableItem) mine).CanRename, Is.False);
		Assert.That(_Keys(mine), Is.EqualTo(new[] { "drop" }));
		string quotedUser = PostgreSqlLanguage.Instance.QuoteIdentifier(user);
		Assert.That(mine.QualifiedName, Is.EqualTo("FOR " + quotedUser + " SERVER " + _Prefix + "srv"));
		Assert.That(mine.Actions[0].GetSql(mine), Is.EqualTo("DROP USER MAPPING FOR " + quotedUser + " SERVER " + _Prefix + "srv"));
		string mappingDefinition = (await mine.GetDefinitionAsync())!;
		Assert.That(mappingDefinition, Is.EqualTo("CREATE USER MAPPING FOR " + quotedUser + " SERVER " + _Prefix + "srv\n    OPTIONS (\"user\" 'remote_user', password 'it''s');\n"));
		ICatalogItem pub = mappings.Single(m => m.Name == "PUBLIC");
		Assert.That(await pub.GetDefinitionAsync(), Is.EqualTo("CREATE USER MAPPING FOR PUBLIC SERVER " + _Prefix + "srv;\n"));

		await mine.Actions[0].ExecuteAsync(mine);
		Assert.That((await (await _FolderAsync("Foreign Data", "User Mappings")).GetChildrenAsync()).Count(m => m.DisplayName.EndsWith(" @ " + _Prefix + "srv")), Is.EqualTo(1));

		await wrapper.Actions.Single(m => m.Key == "drop.cascade").ExecuteAsync(wrapper);
		Assert.That((await (await _FolderAsync("Foreign Data", "Foreign Servers")).GetChildrenAsync()).Select(m => m.Name), Does.Not.Contain(_Prefix + "srv"));

		string[] Split(string m) => m.Split(";\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		await _ApplyAsync([.. Split(wrapperDefinition), .. Split(serverDefinition), .. Split(mappingDefinition)]);
		server = await _ChildAsync(await _FolderAsync("Foreign Data", "Foreign Servers"), _Prefix + "srv");
		Assert.That(await server.GetDefinitionAsync(), Is.EqualTo(serverDefinition));

		await ((IRenameableItem) server).RenameAsync(_Prefix + "srv2");
		Assert.That((await (await _FolderAsync("Foreign Data", "User Mappings")).GetChildrenAsync()).Select(m => m.DisplayName), Does.Contain(user + " @ " + _Prefix + "srv2"));
	}


	/// <summary>Tests creating, changing, renaming and dropping a tablespace.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Tablespaces()
	{
		await _OpenAsync();
		string? location = Environment.GetEnvironmentVariable(_TABLESPACE_VARIABLE);
		if(string.IsNullOrWhiteSpace(location)) { Assert.Ignore("Set " + _TABLESPACE_VARIABLE + " to an empty directory on the test server."); }

		PostgreSqlTablespaceDefinition definition = new(_Prefix + "ts") { Location = location, RandomPageCost = 1.1, Comment = "Test" };
		await _ApplyAsync([.. definition.GetStatements(null)]);

		ICatalogItem folder = _Provider!.Catalog.Items[3];
		folder.Invalidate();
		PostgreSqlTablespaceItem ts = (PostgreSqlTablespaceItem) await _ChildAsync(folder, _Prefix + "ts");
		Assert.That(ts.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.False);
		Assert.That(_Keys(ts), Is.EqualTo(new[] { "drop" }));
		Assert.That(await _PropertyAsync(ts, "location"), Is.EqualTo(location));
		Assert.That(await _PropertyAsync(ts, "options"), Is.EqualTo("random_page_cost=1.1"));
		Assert.That(await _PropertyAsync(ts, "comment"), Is.EqualTo("Test"));
		definition.Owner = (await _QueryAsync("SELECT current_user"))[0];
		Assert.That(await ts.GetDefinitionAsync(), Is.EqualTo(definition.GetScript()));

		PostgreSqlTablespaceDefinition original = (await ts.GetTablespaceDefinitionAsync())!;
		Assert.That(original.RandomPageCost, Is.EqualTo(1.1));
		Assert.That(original.ReadOnlyReason, Is.Null);
		PostgreSqlTablespaceDefinition changed = original.Clone();
		changed.RandomPageCost = null;
		changed.EffectiveIoConcurrency = 16;
		changed.Comment = null;
		await _ApplyAsync([.. changed.GetStatements(original)]);
		PostgreSqlTablespaceDefinition loaded = (await ts.GetTablespaceDefinitionAsync())!;
		Assert.That((loaded.RandomPageCost, loaded.EffectiveIoConcurrency, loaded.Comment), Is.EqualTo(((double?) null, (int?) 16, (string?) null)));

		await _ApplyAsync("CREATE SCHEMA " + _Name("s"), "CREATE TABLE " + _Name("s") + ".t (id int) TABLESPACE " + _Name("ts"));
		Assert.That(await ts.Actions[0].GetNoticeAsync(ts), Does.StartWith("Tables and indexes of this database in it: 1."));
		await Assert.CatchAsync(async () => await ts.Actions[0].ExecuteAsync(ts));
		await _ApplyAsync("DROP SCHEMA " + _Name("s") + " CASCADE");
		Assert.That(await ts.Actions[0].GetNoticeAsync(ts), Is.Null);

		await ts.RenameAsync(_Prefix + "ts2");
		folder.Invalidate();
		PostgreSqlTablespaceItem ts2 = (PostgreSqlTablespaceItem) await _ChildAsync(folder, _Prefix + "ts2");
		await ts2.Actions[0].ExecuteAsync(ts2);
		Assert.That(await _QueryAsync("SELECT spcname FROM pg_tablespace WHERE spcname LIKE '" + _Prefix + "%'"), Is.Empty);
	}
}
