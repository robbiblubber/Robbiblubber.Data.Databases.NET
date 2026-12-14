namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests the databases of the PostgreSQL server: the folder "Databases", the definitions of databases and the
///          statements that create, change and drop them, scripts with statements that cannot run in a transaction, and
///          switching the connection to another database.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string;
///          the user must be a superuser or have CREATEDB. The databases of the tests are named <c>rqoon_t_db_…</c> and are
///          dropped afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlDatabaseTests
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

	/// <summary>Prefix of the databases of the test.</summary>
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


	/// <summary>Closes the provider and drops the databases of the test.</summary>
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
			foreach(string? i in await _QueryAsync("SELECT datname FROM pg_database WHERE datname LIKE '" + _Prefix + "%'"))
			{
				await _QueryAsync("ALTER DATABASE " + PostgreSqlLanguage.Instance.QuoteIdentifier(i!) + " IS_TEMPLATE false");
				await _QueryAsync("DROP DATABASE " + PostgreSqlLanguage.Instance.QuoteIdentifier(i!) + " WITH (FORCE)");
			}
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
		_Prefix = "rqoon_t_db_" + Guid.NewGuid().ToString("N")[..8] + "_";

		_Provider = new() { EnhancedConnectionString = cs! };
		await _Provider.OpenAsync();
		return (PostgreSqlDatabaseItem) _Provider.Catalog.Items[0];
	}


	/// <summary>Runs SQL on a connection of its own, to the database of the connection string.</summary>
	/// <param name="sql">SQL.</param>
	/// <param name="database">Database, NULL for the one of the connection string.</param>
	/// <returns>Returns the first column of the rows.</returns>
	private async Task<List<string?>> _QueryAsync(string sql, string? database = null)
	{
		NpgsqlConnectionStringBuilder cs = new(_ConnectionString);
		if(database is not null) { cs.Database = database; }

		await using NpgsqlConnection connection = new(cs.ConnectionString);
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


	/// <summary>Gets a database of the folder "Databases".</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the database.</returns>
	private async Task<PostgreSqlServerDatabaseItem> _DatabaseAsync(string name)
	{
		return (PostgreSqlServerDatabaseItem) await _ChildAsync(_Provider!.Catalog.Items.Single(m => m.Name == "Databases"), name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests without server                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statements that create a database.</summary>
	[Test]
	public void Definition_Create()
	{
		Assert.That(new PostgreSqlDatabaseDefinition("sales").GetStatements(null), Is.EqualTo(new[] { "CREATE DATABASE sales" }));

		PostgreSqlDatabaseDefinition d = new("Sales 2")
		{
			Owner = "alex", Template = "template0", Encoding = "UTF8", LocaleProvider = PostgreSqlDatabaseDefinition.ICU, Locale = "de-AT", Collate = "C", CType = "C",
			Tablespace = "fast", ConnectionLimit = 10, IsTemplate = true, AllowConnections = false, Comment = "Sales' data"
		};
		Assert.That(d.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE DATABASE \"Sales 2\" WITH\n    OWNER = alex\n    TEMPLATE = template0\n    ENCODING = 'UTF8'\n    LOCALE_PROVIDER = icu\n    ICU_LOCALE = 'de-AT'\n" +
			"    LC_COLLATE = 'C'\n    LC_CTYPE = 'C'\n    TABLESPACE = fast\n    CONNECTION LIMIT = 10\n    IS_TEMPLATE = true\n    ALLOW_CONNECTIONS = false",
			"COMMENT ON DATABASE \"Sales 2\" IS 'Sales'' data'"
		}));
		Assert.That(d.GetScript(), Does.EndWith("ALLOW_CONNECTIONS = false;\n\nCOMMENT ON DATABASE \"Sales 2\" IS 'Sales'' data';\n"));

		d.LocaleProvider = PostgreSqlDatabaseDefinition.BUILTIN;
		d.Locale = "C.UTF-8";
		Assert.That(d.GetStatements(null)[0], Does.Contain("LOCALE_PROVIDER = builtin\n    BUILTIN_LOCALE = 'C.UTF-8'\n"));
	}


	/// <summary>Tests the statements that change a database.</summary>
	[Test]
	public void Definition_Alter()
	{
		PostgreSqlDatabaseDefinition original = new("sales") { Owner = "alex", Tablespace = "pg_default", Encoding = "UTF8" };
		PostgreSqlDatabaseDefinition d = original.Clone();
		Assert.That(d.GetStatements(original), Is.Empty);

		d.Name = "sales_old";
		d.Owner = "anna";
		d.ConnectionLimit = 5;
		d.IsTemplate = true;
		d.AllowConnections = false;
		d.Tablespace = "fast";
		d.Comment = "Old";
		Assert.That(d.GetStatements(original), Is.EqualTo(new[]
		{
			"ALTER DATABASE sales RENAME TO sales_old",
			"ALTER DATABASE sales_old OWNER TO anna",
			"ALTER DATABASE sales_old WITH ALLOW_CONNECTIONS false CONNECTION LIMIT 5 IS_TEMPLATE true",
			"ALTER DATABASE sales_old SET TABLESPACE fast",
			"COMMENT ON DATABASE sales_old IS 'Old'"
		}));

		PostgreSqlDatabaseDefinition back = d.Clone();
		back.Comment = null;
		back.ConnectionLimit = -1;
		Assert.That(back.GetStatements(d), Is.EqualTo(new[] { "ALTER DATABASE sales_old WITH CONNECTION LIMIT -1", "COMMENT ON DATABASE sales_old IS NULL" }));
	}


	/// <summary>Tests the checks of database definitions.</summary>
	[Test]
	public void Definition_Errors()
	{
		Assert.That(new PostgreSqlDatabaseDefinition(" ").GetError(), Is.EqualTo("Enter a name."));
		Assert.That(new PostgreSqlDatabaseDefinition("a") { ConnectionLimit = -2 }.GetError(), Does.StartWith("The connection limit"));
		Assert.That(new PostgreSqlDatabaseDefinition("a") { LocaleProvider = PostgreSqlDatabaseDefinition.ICU }.GetError(), Is.EqualTo("Enter the locale of the locale provider icu."));
		Assert.That(new PostgreSqlDatabaseDefinition("a") { LocaleProvider = "glibc" }.GetError(), Does.StartWith("The locale provider must be"));
		Assert.That(new PostgreSqlDatabaseDefinition("a") { LocaleProvider = PostgreSqlDatabaseDefinition.LIBC }.GetError(), Is.Null);

		PostgreSqlDatabaseDefinition original = new("a") { Encoding = "UTF8" };
		PostgreSqlDatabaseDefinition d = original.Clone();
		d.Encoding = "LATIN1";
		Assert.That(d.GetError(original), Is.EqualTo("The encoding and the locales of a database cannot be changed."));
		Assert.Throws<InvalidOperationException>(() => d.GetStatements(original));
	}


	/// <summary>Tests which statements cannot run in a transaction.</summary>
	[Test]
	public void NonTransactional()
	{
		Assert.That(PostgreSqlCatalog.IsNonTransactional("CREATE DATABASE x"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("  drop database if exists x"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("CREATE TABLESPACE fast LOCATION '/x'"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("ALTER DATABASE \"a b\" SET TABLESPACE fast"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("ALTER DATABASE x SET TABLESPACE fast"), Is.True);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("ALTER DATABASE x SET search_path = a"), Is.False);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("ALTER DATABASE x RENAME TO y"), Is.False);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("COMMENT ON DATABASE x IS 'CREATE DATABASE'"), Is.False);
		Assert.That(PostgreSqlCatalog.IsNonTransactional("CREATE TABLE database (id int)"), Is.False);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests with server                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the folder "Databases" next to the database of the connection: all databases of the server, their
	///          properties and actions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Databases_Folder()
	{
		PostgreSqlDatabaseItem db = await _OpenAsync();

		Assert.That(_Provider!.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { db.Name, "Databases", "Users", "Roles", "Tablespaces" }));
		ICatalogItem folder = _Provider.Catalog.Items[1];
		Assert.That(folder.Parent, Is.Null);
		Assert.That(((CatalogFolder) folder).ContentKind, Is.EqualTo(PostgreSqlKinds.Database));
		IReadOnlyList<ICatalogItem> databases = await folder.GetChildrenAsync();
		Assert.That(databases.Select(m => m.Name), Is.SupersetOf(new[] { db.Name, "template0", "template1" }));
		Assert.That(databases.Select(m => m.Name), Is.Ordered.Using((IComparer<string>) StringComparer.Ordinal));
		Assert.That(databases.Select(m => m.Kind), Is.All.EqualTo(PostgreSqlKinds.Database));

		PostgreSqlServerDatabaseItem current = await _DatabaseAsync(db.Name);
		Assert.That(current.IsCurrent, Is.True);
		Assert.That(current.QualifiedName, Is.EqualTo(PostgreSqlLanguage.Instance.QuoteIdentifier(db.Name)));
		Assert.That(_Keys(current), Is.Empty);
		Assert.That(current.CanRename, Is.False);
		Assert.That(await _PropertyAsync(current, "currentdatabase"), Is.EqualTo(true));
		Assert.That(await _PropertyAsync(current, "sessions"), Is.GreaterThanOrEqualTo(1L));
		Assert.That(await _PropertyAsync(current, "size"), Is.GreaterThan(0L));

		PostgreSqlServerDatabaseItem template0 = await _DatabaseAsync("template0");
		Assert.That(template0.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(template0.AllowConnections, Is.False);
		Assert.That(_Keys(template0), Is.Empty);
		Assert.That(await _PropertyAsync(template0, "istemplate"), Is.EqualTo(true));
		Assert.That((await template0.GetDatabaseDefinitionAsync())!.ReadOnlyReason, Is.Not.Null);

		await _QueryAsync("CREATE DATABASE " + _Prefix + "a");
		folder.Invalidate();
		PostgreSqlServerDatabaseItem a = await _DatabaseAsync(_Prefix + "a");
		Assert.That(a.IsCurrent, Is.False);
		Assert.That(a.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.False);
		Assert.That(_Keys(a), Is.EqualTo(new[] { "drop", "dropforce" }));
		Assert.That(a.CanRename, Is.True);

		string definition = (await db.GetDefinitionAsync())!;
		Assert.That(definition, Does.StartWith("CREATE DATABASE " + PostgreSqlLanguage.Instance.QuoteIdentifier(db.Name) + " WITH\n    OWNER = "));
		Assert.That(definition, Does.Contain("\n    TEMPLATE = template0\n    ENCODING = '"));
		Assert.That(await current.GetDefinitionAsync(), Is.EqualTo(definition));
	}


	/// <summary>Tests creating, changing and reading a database with its definition; CREATE DATABASE runs outside of the
	///          transaction of the comment.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_CreateAndAlter()
	{
		await _OpenAsync();
		string owner = (await _QueryAsync("SELECT current_user"))[0]!;

		PostgreSqlDatabaseDefinition created = new(_Prefix + "new")
		{
			Template = "template0", Encoding = "UTF8", Collate = "C", CType = "C", ConnectionLimit = 3, Comment = "Neu"
		};
		await _ApplyAsync(created.GetStatements(null));

		PostgreSqlDatabaseDefinition loaded = (await PostgreSqlDatabaseDefinition.LoadAsync(_Provider!.Catalog, _Prefix + "new"))!;
		Assert.That(loaded.Owner, Is.EqualTo(owner));
		Assert.That(loaded.Encoding, Is.EqualTo("UTF8"));
		Assert.That(loaded.Collate, Is.EqualTo("C"));
		Assert.That(loaded.CType, Is.EqualTo("C"));
		Assert.That(loaded.LocaleProvider, Is.EqualTo(PostgreSqlDatabaseDefinition.LIBC));
		Assert.That(loaded.Locale, Is.Null);
		Assert.That(loaded.Tablespace, Is.EqualTo("pg_default"));
		Assert.That(loaded.ConnectionLimit, Is.EqualTo(3));
		Assert.That(loaded.IsTemplate, Is.False);
		Assert.That(loaded.AllowConnections, Is.True);
		Assert.That(loaded.Comment, Is.EqualTo("Neu"));
		Assert.That(loaded.IsCurrent, Is.False);
		Assert.That(loaded.Template, Is.EqualTo("template0"));
		Assert.That(loaded.GetError(), Is.Null);

		PostgreSqlDatabaseDefinition changed = loaded.Clone();
		changed.Name = _Prefix + "renamed";
		changed.ConnectionLimit = -1;
		changed.IsTemplate = true;
		changed.Comment = null;
		await _ApplyAsync(changed.GetStatements(loaded));

		Assert.That(await PostgreSqlDatabaseDefinition.LoadAsync(_Provider.Catalog, _Prefix + "new"), Is.Null);
		PostgreSqlDatabaseDefinition again = (await PostgreSqlDatabaseDefinition.LoadAsync(_Provider.Catalog, _Prefix + "renamed"))!;
		Assert.That(again.ConnectionLimit, Is.EqualTo(-1));
		Assert.That(again.IsTemplate, Is.True);
		Assert.That(again.Comment, Is.Null);
		Assert.That(again.GetStatements(changed), Is.Empty);

		string script = again.GetScript();
		Assert.That(script, Does.StartWith("CREATE DATABASE " + _Prefix + "renamed WITH\n    OWNER = "));
		Assert.That(script, Does.Contain("\n    LC_COLLATE = 'C'\n    LC_CTYPE = 'C'\n    TABLESPACE = pg_default\n    IS_TEMPLATE = true;\n"));

		Assert.That(await PostgreSqlDatabaseDefinition.GetDatabaseNamesAsync(_Provider.Catalog), Does.Contain(_Prefix + "renamed"));
		Assert.That(await PostgreSqlDatabaseDefinition.GetTablespaceNamesAsync(_Provider.Catalog), Does.Contain("pg_default"));
		Assert.That(await PostgreSqlDatabaseDefinition.GetLocaleNamesAsync(_Provider.Catalog), Has.Some.EqualTo("C"));
	}


	/// <summary>Tests that a failing script keeps the database that has been created before the statement that fails.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_ScriptOutsideTransaction()
	{
		await _OpenAsync();

		await Assert.CatchAsync(() => _ApplyAsync(["CREATE DATABASE " + _Prefix + "kept", "COMMENT ON DATABASE " + _Prefix + "kept IS 'x'", "SELECT 1/0"]));
		Assert.That(await _QueryAsync("SELECT datname FROM pg_database WHERE datname = '" + _Prefix + "kept'"), Has.Count.EqualTo(1));
		Assert.That(await _QueryAsync("SELECT shobj_description(oid, 'pg_database') FROM pg_database WHERE datname = '" + _Prefix + "kept'"), Is.EqualTo(new string?[] { null }));
	}


	/// <summary>Tests renaming and dropping databases, with FORCE while a session is connected.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_RenameAndDrop()
	{
		await _OpenAsync();
		await _QueryAsync("CREATE DATABASE " + _Prefix + "a");
		await _QueryAsync("CREATE DATABASE " + _Prefix + "b");

		PostgreSqlServerDatabaseItem a = await _DatabaseAsync(_Prefix + "a");
		await a.RenameAsync(_Prefix + "c");
		Assert.That(await _QueryAsync("SELECT datname FROM pg_database WHERE datname LIKE '" + _Prefix + "%' ORDER BY 1"), Is.EqualTo(new[] { _Prefix + "b", _Prefix + "c" }));

		a.Parent!.Invalidate();
		PostgreSqlServerDatabaseItem c = await _DatabaseAsync(_Prefix + "c");
		ICatalogAction drop = c.Actions.Single(m => m.Key == "drop");
		Assert.That(drop.GetSql(c), Is.EqualTo("DROP DATABASE " + _Prefix + "c"));
		Assert.That(await drop.GetNoticeAsync(c), Is.Null);
		await drop.ExecuteAsync(c);

		await using NpgsqlConnection session = new(new NpgsqlConnectionStringBuilder(_ConnectionString) { Database = _Prefix + "b" }.ConnectionString);
		await session.OpenAsync();

		PostgreSqlServerDatabaseItem b = await _DatabaseAsync(_Prefix + "b");
		Assert.That(await b.Actions.Single(m => m.Key == "drop").GetNoticeAsync(b), Does.StartWith("Sessions connected to the database: 1. DROP DATABASE fails"));
		await Assert.CatchAsync(async () => await b.Actions.Single(m => m.Key == "drop").ExecuteAsync(b));

		ICatalogAction force = b.Actions.Single(m => m.Key == "dropforce");
		Assert.That(force.GetSql(b), Is.EqualTo("DROP DATABASE " + _Prefix + "b WITH (FORCE)"));
		Assert.That(await force.GetNoticeAsync(b), Is.EqualTo("Sessions connected to the database: 1. They are ended first."));
		await force.ExecuteAsync(b);

		Assert.That(await _QueryAsync("SELECT datname FROM pg_database WHERE datname LIKE '" + _Prefix + "%'"), Is.Empty);
	}


	/// <summary>Tests switching the connection to another database, also with an enhanced connection string and with a
	///          cancellation token that is cancelled when the provider is closed, and that the connection keeps its database if
	///          the other one cannot be opened.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ChangeDatabase()
	{
		PostgreSqlDatabaseItem db = await _OpenAsync();
		string home = db.Name;
		await _QueryAsync("CREATE DATABASE " + _Prefix + "other");

		ICatalog before = _Provider!.Catalog;
		await _Provider.ChangeDatabaseAsync(_Prefix + "other");
		Assert.That(_Provider.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(_Provider.Catalog, Is.Not.SameAs(before));
		Assert.That(_Provider.Catalog.Items[0].Name, Is.EqualTo(_Prefix + "other"));
		Assert.That(new NpgsqlConnectionStringBuilder(_Provider.EnhancedConnectionString).Database, Is.EqualTo(_Prefix + "other"));
		await using(System.Data.Common.DbCommand cmd = _Provider.Connection.CreateCommand())
		{
			cmd.CommandText = "SELECT current_database()";
			Assert.That(await cmd.ExecuteScalarAsync(), Is.EqualTo(_Prefix + "other"));
		}
		Assert.That((await _DatabaseAsync(_Prefix + "other")).IsCurrent, Is.True);

		await Assert.CatchAsync(() => _Provider.ChangeDatabaseAsync(_Prefix + "missing"));
		Assert.That(_Provider.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(_Provider.Catalog.Items[0].Name, Is.EqualTo(_Prefix + "other"));

		using(CancellationTokenSource cts = new())
		{
			void Closed(object? sender, DbProviderStateEventArgs e) { if(e.NewState == DbProviderState.CLOSED) { cts.Cancel(); } }
			_Provider.StateChanged += Closed;
			await _Provider.ChangeDatabaseAsync(home, cts.Token);
			_Provider.StateChanged -= Closed;
			Assert.That(cts.IsCancellationRequested, Is.True);
			Assert.That(_Provider.Catalog.Items[0].Name, Is.EqualTo(home), "Cancelled when closed, as the explorer does.");
			await _Provider.ChangeDatabaseAsync(_Prefix + "other");
		}

		await _Provider.BeginTransactionAsync();
		await Assert.ThrowsAsync<InvalidOperationException>(() => _Provider.ChangeDatabaseAsync(home));
		await _Provider.RollbackAsync();
		await _Provider.ChangeDatabaseAsync(home);
		Assert.That(_Provider.Catalog.Items[0].Name, Is.EqualTo(home));

		PostgreSqlProvider closed = new() { Host = "localhost", Database = "sales" };
		await closed.ChangeDatabaseAsync("stock");
		Assert.That(closed.Database, Is.EqualTo("stock"));
		Assert.That(closed.State, Is.EqualTo(DbProviderState.CLOSED));

		PostgreSqlProvider enhanced = new() { EnhancedConnectionString = "Host=localhost;DB=sales;Application Name=x" };
		await enhanced.ChangeDatabaseAsync("stock");
		Assert.That(new NpgsqlConnectionStringBuilder(enhanced.EnhancedConnectionString).Database, Is.EqualTo("stock"));
		Assert.That(enhanced.EnhancedConnectionString, Does.Contain("application name=x").IgnoreCase);
	}
}
