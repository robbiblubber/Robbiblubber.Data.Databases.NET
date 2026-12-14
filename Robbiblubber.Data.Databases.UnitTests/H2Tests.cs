namespace Robbiblubber.Data.Databases.UnitTests;

using System.Diagnostics;
using System.Reflection;

using Robbiblubber.Data.Databases.H2;
using Robbiblubber.Data.Databases.Remote;



/// <summary>This class tests the H2 provider: settings, language, interpreter, catalog and recognition under JDBC.</summary>
/// <remarks>The tests that need a database run against in-memory and file databases of H2 through the Java host
///          (<c>rqhost.jar</c>). They need Java 21 or later on the path and the H2 driver as <c>drivers/h2.jar</c> (or <c>drivers/h2-&lt;version&gt;.jar</c>) next to
///          <c>rqhost.jar</c> in the output directory; otherwise they are ignored.</remarks>
[NonParallelizable]
public partial class H2Tests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if Java can be started, NULL until it has been checked.</summary>
	private static bool? _JavaAvailable = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Providers of the test.</summary>
	private readonly List<IDbProvider> _Providers = [];

	/// <summary>Profile file of the test.</summary>
	private string _ProfileFile = string.Empty;

	/// <summary>Directory of the test.</summary>
	private string _Directory = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="script">Script.</param>
	/// <param name="options">Execution options, NULL for the default.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(IDbProvider provider, string script, SqlExecutionOptions? options = null)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(provider.CreateInterpreter().ExecuteAsync(script, options));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Ignores the test if Java, the host or the H2 driver are not available.</summary>
	private static void _RequireH2()
	{
		if(!File.Exists(JdbcProviderBase.DefaultHostJar)) { Assert.Ignore("rqhost.jar is not in the output directory: " + JdbcProviderBase.DefaultHostJar); }

		// the host loads every jar of the drivers directory, so the jar can keep its version in the name (h2-2.3.232.jar)
		string drivers = Path.Combine(Path.GetDirectoryName(JdbcProviderBase.DefaultHostJar)!, JdbcProviderBase.DRIVERS_DIRECTORY);
		if((!Directory.Exists(drivers)) || (Directory.GetFiles(drivers, "h2*.jar").Length == 0))
		{
			Assert.Ignore("The H2 driver (" + H2Provider.DRIVER_JAR + " or h2-<version>.jar) is not in the output directory: " + drivers);
		}

		if(_JavaAvailable is null)
		{
			try
			{
				using Process p = Process.Start(new ProcessStartInfo("java", "-version") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false })!;
				p.WaitForExit(20000);
				_JavaAvailable = (p.HasExited && (p.ExitCode == 0));
			}
			catch(Exception) { _JavaAvailable = false; }
		}
		if(_JavaAvailable != true) { Assert.Ignore("Java is not on the path."); }
	}


	/// <summary>Finds a child by name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		return (await item.GetChildrenAsync()).Single(m => (m.Name == name));
	}


	/// <summary>Finds an item by its path of names below the root item.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="names">Names.</param>
	/// <returns>Returns the item.</returns>
	private static async Task<ICatalogItem> _PathAsync(IDbProvider provider, params string[] names)
	{
		ICatalogItem rval = provider.Catalog.Items[0];
		foreach(string i in names) { rval = await _ChildAsync(rval, i); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens an H2 provider for a new in-memory database.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<H2Provider> _OpenAsync()
	{
		_RequireH2();

		H2Provider rval = new() { Mode = H2ConnectionMode.MEMORY, Database = "t" + Guid.NewGuid().ToString("N")[..12] };
		_Providers.Add(rval);
		await rval.OpenAsync();
		return rval;
	}


	/// <summary>Opens a provider and creates a schema with tables, keys, an index, a view, a sequence, a function and a
	///          domain.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<H2Provider> _OpenWithSchemaAsync()
	{
		H2Provider p = await _OpenAsync();
		await _ExecuteAsync(p, """
			CREATE SCHEMA SHOP;
			CREATE DOMAIN SHOP.CODE AS VARCHAR(10) CHECK (VALUE <> '');
			CREATE TABLE SHOP.CUSTOMER (ID INT PRIMARY KEY, NAME VARCHAR(50) NOT NULL DEFAULT 'x', CODE SHOP.CODE, "Mixed" INT, CONSTRAINT UQ_NAME UNIQUE (NAME));
			COMMENT ON TABLE SHOP.CUSTOMER IS 'Customers';
			CREATE TABLE SHOP.PURCHASE (ID INT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, CUSTOMER_ID INT, AMOUNT DECIMAL(10, 2),
										CONSTRAINT FK_CUSTOMER FOREIGN KEY (CUSTOMER_ID) REFERENCES SHOP.CUSTOMER (ID) ON DELETE CASCADE,
										CONSTRAINT CK_AMOUNT CHECK (AMOUNT > 0));
			CREATE INDEX IX_AMOUNT ON SHOP.PURCHASE (AMOUNT DESC);
			CREATE VIEW SHOP.V_CUSTOMER AS SELECT ID, NAME FROM SHOP.CUSTOMER;
			CREATE SEQUENCE SHOP.NUMBERS START WITH 5 INCREMENT BY 2;
			CREATE ALIAS SHOP.TWICE AS 'int twice(int x) { return x * 2; }';
			CREATE TABLE NOKEY (A INT, B VARCHAR(10))
			""");
		p.Catalog.Invalidate();
		return p;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers and the recognizer.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new JdbcProviderDescriptor());
		DbProviders.Register(new H2ProviderDescriptor());
		if(!DbRecognizers.All.Any(m => m is H2Recognizer)) { DbRecognizers.Register(new H2Recognizer()); }
	}


	/// <summary>Gives the test a profile file and a directory of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		string id = Guid.NewGuid().ToString("N")[..12];
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + id + ".profiles");
		_Directory = Path.Combine(Path.GetTempPath(), "rqoon_h2_" + id);
		Directory.CreateDirectory(_Directory);
		_RemoteProfile._FileName = _ProfileFile;
		_RemoteProfile._Reset();
	}


	/// <summary>Closes the providers and deletes the files of the test.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		try
		{
			foreach(IDbProvider i in _Providers)
			{
				if(i.Transaction is not null) { await i.RollbackAsync(); }
				if(i is IAsyncDisposable d) { await d.DisposeAsync(); }
			}
		}
		finally
		{
			_Providers.Clear();
			_RemoteProfile._FileName = null;
			_RemoteProfile._Reset();
			if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
			try { Directory.Delete(_Directory, true); }
			catch(IOException) {}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the JDBC URL of a database file: absolute, without extension, with forward slashes.</summary>
	[Test]
	public void Target_File()
	{
		H2Provider p = new() { File = Path.Combine(_Directory, "shop.mv.db") };
		string expected = "jdbc:h2:file:" + Path.Combine(_Directory, "shop").Replace('\\', '/');

		Assert.That(new Robbiblubber.Data.Remote.Client.RemoteConnectionStringBuilder(p.ConnectionString).Target, Is.EqualTo(expected));

		p.Options = ";AUTO_SERVER=TRUE;";
		Assert.That(new Robbiblubber.Data.Remote.Client.RemoteConnectionStringBuilder(p.ConnectionString).Target, Is.EqualTo(expected + ";AUTO_SERVER=TRUE"));
	}


	/// <summary>Tests the JDBC URLs of servers, in-memory databases and given URLs.</summary>
	[Test]
	public void Target_OtherModes()
	{
		static string target(H2Provider p) => new Robbiblubber.Data.Remote.Client.RemoteConnectionStringBuilder(p.ConnectionString).Target!;

		Assert.That(target(new H2Provider() { Mode = H2ConnectionMode.SERVER, Host = "db", Port = 9093, Database = "~/shop" }), Is.EqualTo("jdbc:h2:tcp://db:9093/~/shop"));
		Assert.That(target(new H2Provider() { Mode = H2ConnectionMode.SERVER, Host = "", Port = 0, Database = "C:/Data/shop" }), Is.EqualTo("jdbc:h2:tcp://localhost/C:/Data/shop"));
		Assert.That(target(new H2Provider() { Mode = H2ConnectionMode.MEMORY, Database = "x" }), Is.EqualTo("jdbc:h2:mem:x;DB_CLOSE_DELAY=-1"));
		Assert.That(target(new H2Provider() { Mode = H2ConnectionMode.MEMORY, Database = "x", Options = "DB_CLOSE_DELAY=10" }), Is.EqualTo("jdbc:h2:mem:x;DB_CLOSE_DELAY=10"));
		Assert.That(target(new H2Provider() { Mode = H2ConnectionMode.URL, Url = " jdbc:h2:ssl://s/~/a " }), Is.EqualTo("jdbc:h2:ssl://s/~/a"));
	}


	/// <summary>Tests that settings without database fail with a message.</summary>
	[Test]
	public void Target_Missing()
	{
		Assert.Throws<InvalidOperationException>(() => _ = new H2Provider().ConnectionString);
		Assert.Throws<InvalidOperationException>(() => _ = new H2Provider() { Mode = H2ConnectionMode.SERVER }.ConnectionString);
		Assert.Throws<InvalidOperationException>(() => _ = new H2Provider() { Mode = H2ConnectionMode.MEMORY }.ConnectionString);
		Assert.Throws<InvalidOperationException>(() => _ = new H2Provider() { Mode = H2ConnectionMode.URL, Url = "jdbc:sqlite:x.db" }.ConnectionString);
	}


	/// <summary>Tests the defaults and that the provider does not offer recognition.</summary>
	[Test]
	public void Settings()
	{
		H2Provider p = new() { TreatAs = "postgresql" };
		IReadOnlyList<string> names = p.Descriptor.Settings.Select(m => m.Name).ToList();

		Assert.That(p.Username, Is.EqualTo("sa"));
		Assert.That(p.Port, Is.EqualTo(H2Provider.DEFAULT_PORT));
		Assert.That(p.TreatAs, Is.EqualTo(RemoteProviderBase.TREAT_AS_GENERIC));
		Assert.That(p.Dialect, Is.Null);
		Assert.That(names, Does.Contain("Mode").And.Contain("File").And.Contain("Java").And.Contain("Options"));
		Assert.That(names, Does.Not.Contain("TreatAs"));
		Assert.That(typeof(H2ProviderDescriptor).GetCustomAttribute<DbProviderAttribute>()!.Optional, Is.True);
	}


	/// <summary>Tests the versions the recognizer accepts.</summary>
	[Test]
	public void Recognizer_Versions()
	{
		Assert.That(H2Recognizer.IsSupported("2.3.232"), Is.True);
		Assert.That(H2Recognizer.IsSupported("2.0.202 (2021-11-25)"), Is.True);
		Assert.That(H2Recognizer.IsSupported("1.4.200"), Is.False);
		Assert.That(H2Recognizer.IsSupported(null), Is.False);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: language                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that names are quoted unless they are upper-case identifiers and no reserved words.</summary>
	[Test]
	public void Language_Quotes()
	{
		H2Language l = H2Language.Instance;

		Assert.That(l.QuoteIdentifier("CUSTOMER"), Is.EqualTo("CUSTOMER"));
		Assert.That(l.QuoteIdentifier("Customer"), Is.EqualTo("\"Customer\""));
		Assert.That(l.QuoteIdentifier("VALUE"), Is.EqualTo("\"VALUE\""));
		Assert.That(l.QuoteIdentifier("NAME"), Is.EqualTo("NAME"));
		Assert.That(l.QuoteIdentifier("A B"), Is.EqualTo("\"A B\""));
	}


	/// <summary>Tests dollar-quoted strings, parameters and session variables.</summary>
	[Test]
	public void Language_Tokens()
	{
		H2Language l = H2Language.Instance;
		string text = "CREATE ALIAS F AS $$ int f(int x) { return x; } $$; SELECT @v, :p, ?";

		List<SqlToken> tokens = l.Tokenize(text, 0).ToList();
		Assert.That(tokens.Single(m => m.Kind == SqlTokenKind.STRING).GetText(text), Is.EqualTo("$$ int f(int x) { return x; } $$"));
		Assert.That(l.Split(text), Has.Count.EqualTo(2));
		Assert.That(l.GetBindReferences(text, l.BindPrefixes).Select(m => m.Name), Is.EqualTo(new[] { "p" }));
	}


	/// <summary>Tests the classification of H2 statements and the literals.</summary>
	[Test]
	public void Language_ClassifyAndLiterals()
	{
		H2Language l = H2Language.Instance;

		Assert.That(l.Split("SHOW TABLES")[0].Kind, Is.EqualTo(SqlStatementKind.QUERY));
		Assert.That(l.Split("SCRIPT NODATA")[0].Kind, Is.EqualTo(SqlStatementKind.QUERY));
		Assert.That(l.Split("MERGE INTO T KEY (ID) VALUES (1)")[0].Kind, Is.EqualTo(SqlStatementKind.DML));
		Assert.That(l.DdlCommitsTransaction, Is.True);

		Assert.That(l.FormatLiteral(true), Is.EqualTo("TRUE"));
		Assert.That(l.FormatLiteral(new DateTime(2024, 1, 2, 3, 4, 5)), Is.EqualTo("TIMESTAMP '2024-01-02 03:04:05'"));
		Assert.That(l.FormatLiteral(new DateOnly(2024, 1, 2)), Is.EqualTo("DATE '2024-01-02'"));
		Assert.That(l.FormatLiteral(Guid.Empty), Is.EqualTo("UUID '00000000-0000-0000-0000-000000000000'"));
		Assert.That(l.GetSignatures("regexp_replace"), Has.Count.EqualTo(2));
	}


	/// <summary>Tests the plan nodes built from the text of <c>EXPLAIN</c>.</summary>
	[Test]
	public void Interpreter_BuildPlan()
	{
		List<SqlPlanNode> nodes = H2Interpreter._BuildPlan("SELECT\n    \"A\".\"X\"\nFROM \"PUBLIC\".\"A\"\n    /* PUBLIC.A.tableScan */\nWHERE \"X\" > 0");

		Assert.That(nodes.Select(m => m.Text), Is.EqualTo(new[] { "SELECT", "FROM \"PUBLIC\".\"A\"", "WHERE \"X\" > 0" }));
		Assert.That(nodes[1].Children.Single().Text, Is.EqualTo("/* PUBLIC.A.tableScan */"));
	}


	/// <summary>Tests that scripts are filtered for a table and tidied.</summary>
	[Test]
	public void Catalog_FilterScript()
	{
		string[] script =
		[
			"CREATE USER IF NOT EXISTS \"SA\" PASSWORD '' ADMIN",
			"CREATE MEMORY TABLE \"S\".\"B\"(\n    \"ID\" INTEGER NOT NULL\n)",
			"CREATE MEMORY TABLE \"S\".\"BB\"(\n    \"ID\" INTEGER NOT NULL\n)",
			"ALTER TABLE \"S\".\"B\" ADD CONSTRAINT \"S\".\"FK\" FOREIGN KEY(\"ID\") REFERENCES \"S\".\"A\"(\"ID\") NOCHECK",
			"-- 0 +/- SELECT COUNT(*) FROM S.B",
			"CREATE INDEX \"S\".\"IX\" ON \"S\".\"B\"(\"ID\" NULLS FIRST)",
			"CREATE FORCE TRIGGER \"S\".\"TR\" BEFORE INSERT ON \"S\".\"B\" FOR EACH ROW QUEUE 1024 CALL 'T'",
			"CREATE FORCE VIEW \"S\".\"V\"(\"ID\") AS SELECT \"ID\" FROM \"S\".\"B\""
		];

		IReadOnlyList<string> rval = H2Catalog._FilterScript(script, "S", "B");
		Assert.That(rval, Has.Count.EqualTo(4));
		Assert.That(rval[0], Does.StartWith("CREATE MEMORY TABLE \"S\".\"B\"("));
		Assert.That(rval[1], Does.EndWith("REFERENCES \"S\".\"A\"(\"ID\");"));
		Assert.That(rval[3], Does.StartWith("CREATE TRIGGER \"S\".\"TR\""));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: database                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a connection opens, reports H2 2.x and that the profile names the driver.</summary>
	[Test]
	public async Task Open_Memory()
	{
		H2Provider p = await _OpenAsync();

		Assert.That(p.DbmsName, Is.EqualTo("H2"));
		Assert.That(H2Recognizer.IsSupported(p.DbmsVersion), Is.True);
		Assert.That(p.DriverName, Is.EqualTo("h2"));
		Assert.That(p.Language, Is.SameAs(H2Language.Instance));
		Assert.That(p.CreateInterpreter(), Is.InstanceOf<H2Interpreter>());
		Assert.That(p.Catalog, Is.InstanceOf<H2Catalog>());
	}


	/// <summary>Tests that a database file is created and shown in the properties of the server.</summary>
	[Test]
	public async Task Open_File()
	{
		_RequireH2();
		H2Provider p = new() { File = Path.Combine(_Directory, "shop") };
		_Providers.Add(p);
		await p.OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE T (X INT)");

		Assert.That(File.Exists(Path.Combine(_Directory, "shop.mv.db")), Is.True);

		IReadOnlyList<CatalogProperty> props = await p.Catalog.Items[0].GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "path").Value?.ToString()?.Replace('\\', '/'), Does.EndWith("/shop"));
		Assert.That(props.Single(m => m.Key == "target").Value, Does.StartWith("jdbc:h2:file:"));
	}


	/// <summary>Tests that a missing database file in a missing directory fails with the error of H2, and that settings with
	///          IFEXISTS keep H2 from creating the file.</summary>
	[Test]
	public void Open_IfExists()
	{
		_RequireH2();
		H2Provider p = new() { File = Path.Combine(_Directory, "missing"), Options = "IFEXISTS=TRUE" };
		_Providers.Add(p);

		Assert.That(async () => await p.OpenAsync(), Throws.Exception);
		Assert.That(File.Exists(Path.Combine(_Directory, "missing.mv.db")), Is.False);
	}


	/// <summary>Tests the server item and the order of the schemas.</summary>
	[Test]
	public async Task Catalog_Schemas()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		ICatalogItem server = p.Catalog.Items[0];

		Assert.That(server.Kind, Is.EqualTo(CatalogKind.Server));
		Assert.That(server.Name, Does.StartWith("H2 2."));

		IReadOnlyList<ICatalogItem> schemas = await server.GetChildrenAsync();
		Assert.That(schemas.Select(m => m.Name), Is.EqualTo(new[] { "PUBLIC", "SHOP", "INFORMATION_SCHEMA" }));
		Assert.That(schemas[2].Flags.HasFlag(CatalogItemFlag.SYSTEM | CatalogItemFlag.ON_DEMAND), Is.True);
		Assert.That(schemas[1].Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop" }));
		Assert.That(schemas[0].Actions, Is.Empty);

		IReadOnlyList<ICatalogItem> folders = await schemas[1].GetChildrenAsync();
		Assert.That(folders.Select(m => ((CatalogFolder) m).ContentKind),
					Is.EqualTo(new[] { CatalogKind.Table, CatalogKind.View, CatalogKind.Sequence, CatalogKind.Function, CatalogKind.Procedure, CatalogKind.UserDefinedType }));
	}


	/// <summary>Tests tables, columns and their flags, data types and defaults.</summary>
	[Test]
	public async Task Catalog_Columns()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		ICatalogItem tables = await _PathAsync(p, "SHOP", "Tables");
		Assert.That((await tables.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "CUSTOMER", "PURCHASE" }));

		H2TableItem customer = (H2TableItem) await _ChildAsync(tables, "CUSTOMER");
		Assert.That(customer.QualifiedName, Is.EqualTo("SHOP.CUSTOMER"));
		Assert.That(customer.Remarks, Is.EqualTo("Customers"));
		Assert.That(customer.Query, Is.EqualTo("SELECT * FROM SHOP.CUSTOMER"));

		IReadOnlyList<IColumnItem> cols = await customer.GetColumnsAsync();
		Assert.That(cols.Select(m => m.Name), Is.EqualTo(new[] { "ID", "NAME", "CODE", "Mixed" }));
		Assert.That(cols[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY | CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(cols[1].DataType, Is.EqualTo("CHARACTER VARYING(50)"));
		Assert.That(cols[1].Default, Is.EqualTo("'x'"));
		Assert.That(cols[1].Flags.HasFlag(CatalogItemFlag.UNIQUE), Is.True);
		Assert.That(cols[2].DataType, Is.EqualTo("SHOP.CODE"));
		Assert.That(cols[3].QualifiedName, Is.EqualTo("SHOP.CUSTOMER.\"Mixed\""));

		H2TableItem purchase = (H2TableItem) await _ChildAsync(tables, "PURCHASE");
		IReadOnlyList<IColumnItem> pc = await purchase.GetColumnsAsync();
		Assert.That(pc[0].Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(pc[1].Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);
		Assert.That(pc[1].ReferencedTable, Is.EqualTo("SHOP.CUSTOMER"));
		Assert.That(pc[1].ReferencedColumn, Is.EqualTo("ID"));
		Assert.That(pc[2].DataType, Is.EqualTo("DECIMAL(10, 2)"));
		Assert.That(purchase.HasForeignKeys, Is.True);
		Assert.That(await ((ICatalogItem) pc[0]).GetDefinitionAsync(), Is.EqualTo("ID INTEGER GENERATED BY DEFAULT AS IDENTITY NOT NULL"));
	}


	/// <summary>Tests constraints, indexes and the references of other tables.</summary>
	[Test]
	public async Task Catalog_ConstraintsAndIndexes()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		ICatalogItem purchase = await _PathAsync(p, "SHOP", "Tables", "PURCHASE");

		List<IConstraintItem> constraints = (await (await _ChildAsync(purchase, "Constraints")).GetChildrenAsync()).Cast<IConstraintItem>().ToList();
		Assert.That(constraints.Select(m => m.ConstraintType), Is.EqualTo(new[] { CatalogConstraintType.PRIMARY_KEY, CatalogConstraintType.FOREIGN_KEY, CatalogConstraintType.CHECK }));
		Assert.That(constraints[0].IsNamed, Is.False);
		Assert.That(constraints[1].Name, Is.EqualTo("FK_CUSTOMER"));
		Assert.That(constraints[1].ReferencedColumns, Is.EqualTo(new[] { "ID" }));
		Assert.That(((H2ConstraintItem) constraints[1]).OnDelete, Is.EqualTo("CASCADE"));
		Assert.That(constraints[2].Expression, Does.Contain("AMOUNT"));
		Assert.That(await constraints[1].GetDefinitionAsync(), Is.EqualTo("ALTER TABLE \"SHOP\".\"PURCHASE\" ADD CONSTRAINT \"SHOP\".\"FK_CUSTOMER\" FOREIGN KEY(\"CUSTOMER_ID\") " +
																		  "REFERENCES \"SHOP\".\"CUSTOMER\"(\"ID\") ON DELETE CASCADE;"));

		List<H2IndexItem> indexes = (await (await _ChildAsync(purchase, "Indexes")).GetChildrenAsync()).Cast<H2IndexItem>().ToList();
		H2IndexItem ix = indexes.Single(m => m.Name == "IX_AMOUNT");
		Assert.That(ix.IsGenerated, Is.False);
		Assert.That(ix.Descending, Is.EqualTo(new[] { true }));
		Assert.That(await ix.GetDefinitionAsync(), Does.StartWith("CREATE INDEX \"SHOP\".\"IX_AMOUNT\" ON \"SHOP\".\"PURCHASE\"(\"AMOUNT\" DESC"));
		Assert.That(ix.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop" }));
		Assert.That(indexes.Where(m => m.IsGenerated).SelectMany(m => m.Actions), Is.Empty);

		ICatalogItem customer = await _PathAsync(p, "SHOP", "Tables", "CUSTOMER");
		IReferenceItem reference = (IReferenceItem) (await (await _ChildAsync(customer, "Referenced by")).GetChildrenAsync()).Single();
		Assert.That(reference.Name, Is.EqualTo("PURCHASE"));
		Assert.That((await reference.GetTargetAsync())?.QualifiedName, Is.EqualTo("SHOP.PURCHASE"));
		Assert.That(await ((ITableItem) customer).GetKeyColumnsAsync(), Is.EqualTo(new[] { "ID" }));
	}


	/// <summary>Tests the definitions of tables and views.</summary>
	[Test]
	public async Task Catalog_Definitions()
	{
		H2Provider p = await _OpenWithSchemaAsync();

		string? table = await (await _PathAsync(p, "SHOP", "Tables", "PURCHASE")).GetDefinitionAsync();
		Assert.That(table, Does.StartWith("CREATE MEMORY TABLE \"SHOP\".\"PURCHASE\"("));
		Assert.That(table, Does.Contain("FOREIGN KEY(\"CUSTOMER_ID\")").And.Contain("CREATE INDEX \"SHOP\".\"IX_AMOUNT\""));
		Assert.That(table, Does.Not.Contain("NOCHECK").And.Not.Contain("SELECT COUNT(*)").And.Not.Contain("CREATE USER"));

		ICatalogItem view = await _PathAsync(p, "SHOP", "Views", "V_CUSTOMER");
		Assert.That(view.Kind, Is.EqualTo(CatalogKind.View));
		Assert.That(await view.GetDefinitionAsync(), Does.StartWith("CREATE VIEW \"SHOP\".\"V_CUSTOMER\""));
		Assert.That(((ITableItem) view).IsUpdatable, Is.False);
		Assert.That((await view.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "Columns", "Triggers" }));
	}


	/// <summary>Tests sequences, functions and domains.</summary>
	[Test]
	public async Task Catalog_Objects()
	{
		H2Provider p = await _OpenWithSchemaAsync();

		ICatalogItem seq = (await (await _PathAsync(p, "SHOP", "Sequences")).GetChildrenAsync()).Single();
		Assert.That(seq.Name, Is.EqualTo("NUMBERS"));
		Assert.That(await seq.GetDefinitionAsync(), Does.StartWith("CREATE SEQUENCE \"SHOP\".\"NUMBERS\" START WITH 5"));
		Assert.That((await seq.GetPropertiesAsync()).Single(m => m.Key == "increment").Value, Is.EqualTo(2L));

		ICatalogItem fn = (await (await _PathAsync(p, "SHOP", "Functions")).GetChildrenAsync()).Single();
		Assert.That(fn.Name, Is.EqualTo("TWICE"));
		Assert.That(fn.Kind, Is.EqualTo(CatalogKind.Function));
		Assert.That(await fn.GetDefinitionAsync(), Does.StartWith("CREATE ALIAS \"SHOP\".\"TWICE\""));
		Assert.That(fn.Actions.Single().GetSql(fn), Is.EqualTo("DROP ALIAS SHOP.TWICE"));

		ICatalogItem domain = (await (await _PathAsync(p, "SHOP", "Domains")).GetChildrenAsync()).Single();
		Assert.That(domain.Kind, Is.EqualTo(CatalogKind.UserDefinedType));
		Assert.That(await domain.GetDefinitionAsync(), Does.StartWith("CREATE DOMAIN \"SHOP\".\"CODE\" AS CHARACTER VARYING(10);").And.Contain("ALTER DOMAIN SHOP.CODE ADD CONSTRAINT"));
	}


	/// <summary>Tests that drop and truncate change the database and refresh the catalog.</summary>
	[Test]
	public async Task Catalog_Actions()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		await _ExecuteAsync(p, "INSERT INTO SHOP.CUSTOMER (ID, NAME) VALUES (1, 'a'); INSERT INTO SHOP.PURCHASE (CUSTOMER_ID, AMOUNT) VALUES (1, 5)");

		ICatalogItem customer = await _PathAsync(p, "SHOP", "Tables", "CUSTOMER");
		await customer.Actions.Single(m => m.Key == "truncate").ExecuteAsync(customer);
		SqlTable count = (await _ExecuteAsync(p, "SELECT COUNT(*) FROM SHOP.PURCHASE")).Results.OfType<SqlTable>().Single();
		Assert.That(Convert.ToInt64(count.Rows[0][0]), Is.EqualTo(0L));

		ICatalogItem sequences = await _PathAsync(p, "SHOP", "Sequences");
		ICatalogItem seq = (await sequences.GetChildrenAsync()).Single();
		await seq.Actions.Single().ExecuteAsync(seq);
		Assert.That(await sequences.GetChildrenAsync(), Is.Empty);

		ICatalogItem view = await _PathAsync(p, "SHOP", "Views", "V_CUSTOMER");
		await view.Actions.Single().ExecuteAsync(view);
		Assert.That(await (await _PathAsync(p, "SHOP", "Views")).GetChildrenAsync(), Is.Empty);
	}


	/// <summary>Tests that the catalog cache finds tables, as the editor needs them.</summary>
	[Test]
	public async Task Catalog_Cache()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		SqlCatalogCache cache = new(p.Catalog);

		Assert.That(await cache.FindObjectAsync(["SHOP", "CUSTOMER"]), Is.InstanceOf<H2TableItem>());
		Assert.That(await cache.FindObjectAsync(["NOKEY"]), Is.InstanceOf<H2TableItem>());
		Assert.That(await cache.FindObjectAsync(["COLUMNS"]), Is.Null);
	}


	/// <summary>Tests that results of a table are editable with the key from the catalog and that changes are written.</summary>
	[Test]
	public async Task Interpreter_EditTarget()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		await _ExecuteAsync(p, "INSERT INTO SHOP.CUSTOMER (ID, NAME) VALUES (1, 'a')");

		ISqlInterpreter interpreter = p.CreateInterpreter();
		SqlCatalogCache cache = new(p.Catalog);
		SqlTable table = (await _ExecuteAsync(p, "SELECT ID, NAME FROM SHOP.CUSTOMER")).Results.OfType<SqlTable>().Single();
		SqlEditTarget target = await interpreter.GetEditTargetAsync(table, cache);
		Assert.That(target.IsEditable && target.CanInsert && target.CanDelete, Is.True);
		Assert.That(target.Columns[0].IsKey, Is.True);

		SqlTableChanges c = new(target);
		c.SetValue(c.Rows[0], 1, "b");
		SqlRun run = new(c.GetScript(interpreter.Language));
		await run.CollectAsync(interpreter.ApplyChangesAsync(c));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);

		SqlTable check = (await _ExecuteAsync(p, "SELECT NAME FROM SHOP.CUSTOMER WHERE ID = 1")).Results.OfType<SqlTable>().Single();
		Assert.That(check.Rows[0][0], Is.EqualTo("b"));
	}


	/// <summary>Tests that a table without key is edited by the values of its rows, one row at a time.</summary>
	[Test]
	public async Task Interpreter_EditWithoutKey()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		await _ExecuteAsync(p, "INSERT INTO NOKEY VALUES (1, 'a'), (1, 'a')");

		ISqlInterpreter interpreter = p.CreateInterpreter();
		SqlTable table = (await _ExecuteAsync(p, "SELECT * FROM NOKEY")).Results.OfType<SqlTable>().Single();
		SqlEditTarget target = await interpreter.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		Assert.That(target.IsEditable, Is.True);

		SqlTableChanges c = new(target);
		c.SetValue(c.Rows[0], 1, "b");
		SqlRun run = new(c.GetScript(interpreter.Language));
		await run.CollectAsync(interpreter.ApplyChangesAsync(c));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);

		SqlTable check = (await _ExecuteAsync(p, "SELECT B FROM NOKEY ORDER BY B")).Results.OfType<SqlTable>().Single();
		Assert.That(check.Rows.Select(m => m[0]), Is.EqualTo(new object[] { "a", "b" }));
	}


	/// <summary>Tests that statements are explained with the plan of H2.</summary>
	[Test]
	public async Task Interpreter_Explain()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		SqlRun run = await _ExecuteAsync(p, "SELECT * FROM SHOP.PURCHASE WHERE AMOUNT > 1", new SqlExecutionOptions() { Explain = true });

		SqlPlan plan = run.Results.OfType<SqlPlan>().Single();
		Assert.That(plan.Nodes.Select(m => m.Text), Does.Contain("SELECT"));
		Assert.That(plan.Nodes.SelectMany(m => m.Children).Select(m => m.Text), Has.Some.Contains("IX_AMOUNT"));
	}


	/// <summary>Tests that bind variables, savepoints and session variables work.</summary>
	[Test]
	public async Task Interpreter_Script()
	{
		H2Provider p = await _OpenWithSchemaAsync();

		SqlRun run = await _ExecuteAsync(p, "SET @X = 21; SELECT SHOP.TWICE(@X) AS R; SELECT $$a;b$$ AS S");
		List<SqlTable> tables = run.Results.OfType<SqlTable>().ToList();
		Assert.That(Convert.ToInt32(tables[0].Rows[0][0]), Is.EqualTo(42));
		Assert.That(tables[1].Rows[0][0], Is.EqualTo("a;b"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: guest                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the JDBC provider recognizes H2 and uses the catalog, language and interpreter of H2.</summary>
	[Test]
	public async Task Guest_Jdbc()
	{
		_RequireH2();
		JdbcProvider p = new() { Url = "jdbc:h2:mem:g" + Guid.NewGuid().ToString("N")[..12] + ";DB_CLOSE_DELAY=-1", Username = "sa" };
		_Providers.Add(p);
		await p.OpenAsync();

		Assert.That(p.Dialect, Is.EqualTo(H2ProviderDescriptor.KEY));
		Assert.That(p.GuestProduct, Does.StartWith("H2 2."));
		Assert.That(p.Language, Is.SameAs(H2Language.Instance));
		Assert.That(p.Catalog, Is.InstanceOf<H2Catalog>());
		Assert.That(p.CreateInterpreter(), Is.InstanceOf<H2Interpreter>());

		await _ExecuteAsync(p, "CREATE TABLE T (X INT PRIMARY KEY)");
		p.Catalog.Invalidate();
		Assert.That((await (await _PathAsync(p, "PUBLIC", "Tables")).GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "T" }));
	}
}
