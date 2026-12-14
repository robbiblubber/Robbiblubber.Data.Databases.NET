namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.H2;



/// <summary>This class tests the export and the import of the H2 provider (<see cref="H2Exporter"/>, <see cref="H2Importer"/>).</summary>
public partial class H2Tests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a single value.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the value of the first column of the first row.</returns>
	private static async Task<object?> _ScalarAsync(IDbProvider provider, string sql)
	{
		SqlTable table = (await _ExecuteAsync(provider, sql)).Results.OfType<SqlTable>().Single();
		return table.Rows[0][0];
	}


	/// <summary>Gets the statements of a script after its header, without comments.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the lines that start statements.</returns>
	private static List<string> _GetStatementLines(string script)
	{
		return script.Split('\n').Where(m => (m.Length > 0) && (!m.StartsWith("--", StringComparison.Ordinal)) && (!char.IsWhiteSpace(m[0])) &&
											 (!m.StartsWith("(", StringComparison.Ordinal)) && (!m.StartsWith(")", StringComparison.Ordinal))).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider with the schema of <see cref="_OpenWithSchemaAsync"/> and rows.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<H2Provider> _OpenWithRowsAsync()
	{
		H2Provider rval = await _OpenWithSchemaAsync();
		await _ExecuteAsync(rval, """
			INSERT INTO SHOP.CUSTOMER (ID, NAME, CODE) VALUES (1, 'Anna', 'A1'), (2, 'Bob;x', 'B''2');
			INSERT INTO SHOP.PURCHASE (CUSTOMER_ID, AMOUNT) VALUES (1, 9.5), (2, 3);
			INSERT INTO NOKEY VALUES (7, 'n')
			""");
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: export                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the filter of the statements: empty statements, users, owners of schemas and the data-only export.</summary>
	[Test]
	public void Export_Filter()
	{
		Assert.That(H2Exporter._Filter(";", true, true), Is.Null);
		Assert.That(H2Exporter._Filter("  ", true, true), Is.Null);
		Assert.That(H2Exporter._Filter("CREATE TABLE \"A\"(\"X\" INT);   ", true, true), Is.EqualTo("CREATE TABLE \"A\"(\"X\" INT);"));

		Assert.That(H2Exporter._Filter("CREATE USER IF NOT EXISTS \"SA\" PASSWORD '' ADMIN;", true, true), Is.Not.Null);
		Assert.That(H2Exporter._Filter("CREATE USER IF NOT EXISTS \"SA\" PASSWORD '' ADMIN;", true, false), Is.Null);
		Assert.That(H2Exporter._Filter("CREATE ROLE \"R\";", true, false), Is.Null);
		Assert.That(H2Exporter._Filter("GRANT SELECT ON \"S\".\"T\" TO \"BOB\";", true, false), Is.Null);
		Assert.That(H2Exporter._Filter("CREATE SCHEMA IF NOT EXISTS \"S\"\"x\" AUTHORIZATION \"SA\";", true, false), Is.EqualTo("CREATE SCHEMA IF NOT EXISTS \"S\"\"x\";"));
		Assert.That(H2Exporter._Filter("CREATE SCHEMA IF NOT EXISTS \"S\" AUTHORIZATION \"SA\";", true, true), Is.EqualTo("CREATE SCHEMA IF NOT EXISTS \"S\" AUTHORIZATION \"SA\";"));

		Assert.That(H2Exporter._Filter("CREATE MEMORY TABLE \"A\"(\"X\" INT);", false, true), Is.Null);
		Assert.That(H2Exporter._Filter("INSERT INTO \"A\" VALUES (1);", false, true), Is.EqualTo("INSERT INTO \"A\" VALUES (1);"));
	}


	/// <summary>Tests the SCRIPT statement of the options.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Command()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		ICatalogItem shop = await _PathAsync(p, "SHOP");
		ICatalogItem customer = await _PathAsync(p, "SHOP", "Tables", "CUSTOMER");
		ICatalogItem nokey = await _PathAsync(p, "PUBLIC", "Tables", "NOKEY");

		Assert.That(await new H2Exporter(p.Catalog)._GetCommandAsync(default), Is.EqualTo("SCRIPT NOPASSWORDS NOSETTINGS"));

		H2ExportOptions all = new() { Data = false, OneRowPerInsert = true, ColumnNames = true, Passwords = true, Settings = true, Drop = true };
		Assert.That(await new H2Exporter(p.Catalog, all)._GetCommandAsync(default), Is.EqualTo("SCRIPT NODATA SIMPLE COLUMNS DROP"));

		H2ExportOptions schema = new() { Passwords = true };
		schema.Items.Add(shop);
		Assert.That(await new H2Exporter(p.Catalog, schema)._GetCommandAsync(default), Is.EqualTo("SCRIPT NOPASSWORDS NOSETTINGS SCHEMA \"SHOP\""));

		H2ExportOptions table = new();
		table.Items.Add(customer);
		Assert.That(await new H2Exporter(p.Catalog, table)._GetCommandAsync(default), Is.EqualTo("SCRIPT NOPASSWORDS NOSETTINGS TABLE \"SHOP\".\"CUSTOMER\""));

		H2ExportOptions mixed = new();
		mixed.Items.AddRange([nokey, shop, customer]);
		Assert.That(await new H2Exporter(p.Catalog, mixed)._GetCommandAsync(default),
					Is.EqualTo("SCRIPT NOPASSWORDS NOSETTINGS TABLE \"SHOP\".\"CUSTOMER\", \"SHOP\".\"PURCHASE\", \"SHOP\".\"V_CUSTOMER\", \"PUBLIC\".\"NOKEY\""));

		H2ExportOptions structureOnly = new() { Structure = false, Drop = true, Settings = true };
		Assert.That(await new H2Exporter(p.Catalog, structureOnly)._GetCommandAsync(default), Is.EqualTo("SCRIPT NOPASSWORDS NOSETTINGS"));
	}


	/// <summary>Tests that options that export nothing throw.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Nothing()
	{
		H2Provider p = await _OpenWithSchemaAsync();
		ICatalogItem column = await _PathAsync(p, "SHOP", "Tables", "CUSTOMER", "Columns", "ID");

		await Assert.ThrowsAsync<InvalidOperationException>(() => new H2Exporter(p.Catalog, new() { Structure = false, Data = false }).GetScriptAsync());

		H2ExportOptions options = new();
		options.Items.Add(column);
		await Assert.ThrowsAsync<InvalidOperationException>(() => new H2Exporter(p.Catalog, options).GetScriptAsync());
	}


	/// <summary>Tests the export of the whole database and its import into a new database: tables, rows, view, sequence, identity
	///          and users.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Whole_RoundTrip()
	{
		H2Provider source = await _OpenWithRowsAsync();
		string script = await new H2Exporter(source.Catalog).GetScriptAsync();

		Assert.That(script, Does.StartWith("-- H2 export of database "));
		Assert.That(script, Does.Contain("CREATE USER IF NOT EXISTS \"SA\" PASSWORD '' ADMIN;"));
		Assert.That(script, Does.Contain("CREATE SCHEMA IF NOT EXISTS \"SHOP\" AUTHORIZATION \"SA\";"));
		Assert.That(script, Does.Contain("INSERT INTO \"SHOP\".\"CUSTOMER\" VALUES"));
		Assert.That(script, Does.Not.Contain("SET DB_CLOSE_DELAY"));
		Assert.That(script, Does.Not.Contain("\r"));

		H2Provider target = await _OpenAsync();
		H2ScriptResult result = await new H2Importer(target.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty);
		Assert.That(result.Executed, Is.EqualTo(result.Statements));

		Assert.That(Convert.ToInt64(await _ScalarAsync(target, "SELECT COUNT(*) FROM SHOP.CUSTOMER")), Is.EqualTo(2L));
		Assert.That(await _ScalarAsync(target, "SELECT NAME FROM SHOP.V_CUSTOMER WHERE ID = 2"), Is.EqualTo("Bob;x"));
		Assert.That(await _ScalarAsync(target, "SELECT CODE FROM SHOP.CUSTOMER WHERE ID = 2"), Is.EqualTo("B'2"));
		Assert.That(Convert.ToInt64(await _ScalarAsync(target, "SELECT COUNT(*) FROM NOKEY")), Is.EqualTo(1L));
		Assert.That(Convert.ToInt64(await _ScalarAsync(target, "SELECT NEXT VALUE FOR SHOP.NUMBERS")), Is.EqualTo(5L));
		Assert.That(Convert.ToInt64(await _ScalarAsync(target, "SELECT SHOP.TWICE(4)")), Is.EqualTo(8L));

		await _ExecuteAsync(target, "INSERT INTO SHOP.PURCHASE (CUSTOMER_ID, AMOUNT) VALUES (1, 1)");
		Assert.That(Convert.ToInt64(await _ScalarAsync(target, "SELECT MAX(ID) FROM SHOP.PURCHASE")), Is.EqualTo(3L));
	}


	/// <summary>Tests the export of a schema: no users, schema without owner, no objects of other schemas.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Schema()
	{
		H2Provider p = await _OpenWithRowsAsync();
		H2ExportOptions options = new() { Passwords = true };
		options.Items.Add(await _PathAsync(p, "SHOP"));
		string script = await new H2Exporter(p.Catalog, options).GetScriptAsync();

		Assert.That(script, Does.Not.Contain("CREATE USER"));
		Assert.That(script, Does.Contain("CREATE SCHEMA IF NOT EXISTS \"SHOP\";"));
		Assert.That(script, Does.Contain("CREATE SEQUENCE \"SHOP\".\"NUMBERS\""));
		Assert.That(script, Does.Not.Contain("NOKEY"));

		H2Provider target = await _OpenAsync();
		H2ScriptResult result = await new H2Importer(target.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty);
		Assert.That(Convert.ToInt64(await _ScalarAsync(target, "SELECT COUNT(*) FROM SHOP.PURCHASE")), Is.EqualTo(2L));
	}


	/// <summary>Tests the options of the rows and the structure: data only, structure only, DROP and one row per INSERT with
	///          column names.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Options()
	{
		H2Provider p = await _OpenWithRowsAsync();
		ICatalogItem customer = await _PathAsync(p, "SHOP", "Tables", "CUSTOMER");

		H2ExportOptions data = new() { Structure = false };
		data.Items.Add(customer);
		List<string> lines = _GetStatementLines(await new H2Exporter(p.Catalog, data).GetScriptAsync());
		Assert.That(lines, Is.Not.Empty);
		Assert.That(lines, Has.All.StartWith("INSERT INTO \"SHOP\".\"CUSTOMER\""));

		H2ExportOptions structure = new() { Data = false, Drop = true };
		structure.Items.Add(customer);
		string script = await new H2Exporter(p.Catalog, structure).GetScriptAsync();
		Assert.That(script, Does.Not.Contain("INSERT"));
		Assert.That(script, Does.Contain("DROP TABLE IF EXISTS \"SHOP\".\"CUSTOMER\" CASCADE;"));

		H2ExportOptions simple = new() { OneRowPerInsert = true, ColumnNames = true };
		simple.Items.Add(customer);
		lines = _GetStatementLines(await new H2Exporter(p.Catalog, simple).GetScriptAsync()).Where(m => m.StartsWith("INSERT", StringComparison.Ordinal)).ToList();
		Assert.That(lines, Has.Count.EqualTo(2));
		Assert.That(lines, Has.All.StartWith("INSERT INTO \"SHOP\".\"CUSTOMER\"(\"ID\", \"NAME\", \"CODE\", \"Mixed\") VALUES"));

		H2Provider target = await _OpenAsync();
		await _ExecuteAsync(target, "CREATE SCHEMA SHOP; CREATE TABLE SHOP.CUSTOMER (ID INT PRIMARY KEY, NAME VARCHAR(50), CODE VARCHAR(10), \"Mixed\" INT)");
		H2ScriptResult result = await new H2Importer(target.Catalog).ExecuteScriptAsync(await new H2Exporter(p.Catalog, data).GetScriptAsync());
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty);
		Assert.That(Convert.ToInt64(await _ScalarAsync(target, "SELECT COUNT(*) FROM SHOP.CUSTOMER")), Is.EqualTo(2L));
	}


	/// <summary>Tests that the progress gets the number of written statements.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_Progress()
	{
		H2Provider p = await _OpenWithRowsAsync();
		List<string> reports = [];
		await new H2Exporter(p.Catalog).GetScriptAsync(new _SyncProgress(reports.Add));

		Assert.That(reports, Is.Not.Empty);
		Assert.That(reports[0], Does.EndWith("statements written…"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: import                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the errors of a script: stop at the first error, or go on.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Import_Errors()
	{
		const string SCRIPT = "CREATE TABLE A (X INT);\n\n-- comment\nINSERT INTO NOPE VALUES (1);\nCREATE TABLE B (X INT);\n";
		H2Provider p = await _OpenAsync();

		H2ScriptResult stop = await new H2Importer(p.Catalog).ExecuteScriptAsync(SCRIPT);
		Assert.That(stop.Statements, Is.EqualTo(3));
		Assert.That(stop.Executed, Is.EqualTo(1));
		Assert.That(stop.Stopped, Is.True);
		Assert.That(stop.Errors, Has.Count.EqualTo(1));
		Assert.That(stop.Errors[0].Number, Is.EqualTo(2));
		Assert.That(stop.Errors[0].Line, Is.EqualTo(4));
		Assert.That(stop.Errors[0].Message, Does.Contain("NOPE"));
		Assert.That(Convert.ToInt64(await _ScalarAsync(p, "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'B'")), Is.EqualTo(0L));

		await _ExecuteAsync(p, "DROP TABLE A");
		H2ScriptResult go = await new H2Importer(p.Catalog).ExecuteScriptAsync(SCRIPT, new() { StopOnError = false });
		Assert.That(go.Executed, Is.EqualTo(2));
		Assert.That(go.Stopped, Is.False);
		Assert.That(go.Errors, Has.Count.EqualTo(1));
		Assert.That(Convert.ToInt64(await _ScalarAsync(p, "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'B'")), Is.EqualTo(1L));
	}


	/// <summary>Tests the schema of the names without schema, and that the schema of the connection is restored.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Import_Schema()
	{
		H2Provider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE SCHEMA S; CREATE SCHEMA O");
		H2Catalog catalog = (H2Catalog) p.Catalog;

		H2ScriptResult result = await new H2Importer(catalog).ExecuteScriptAsync("CREATE TABLE T (X INT);", new() { Schema = "S" });
		Assert.That(result.Errors, Is.Empty);
		Assert.That(Convert.ToInt64(await _ScalarAsync(p, "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'S' AND TABLE_NAME = 'T'")), Is.EqualTo(1L));

		await new H2Importer(catalog).ExecuteScriptAsync("SET SCHEMA O;\nCREATE TABLE U (X INT);");
		string? schema = (await catalog._QueryAsync("SELECT CURRENT_SCHEMA AS S", default)).Single()._Text("S");
		Assert.That(schema, Is.EqualTo("PUBLIC"));
	}


	/// <summary>Tests that a transaction that the script leaves open is committed at its end.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Import_OpenTransaction()
	{
		H2Provider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE T (X INT)");

		H2ScriptResult result = await new H2Importer(p.Catalog).ExecuteScriptAsync("BEGIN;\nINSERT INTO T VALUES (1);\n");
		Assert.That(result.Errors, Is.Empty);
		Assert.That(Convert.ToInt64(await _ScalarAsync(p, "SELECT COUNT(*) FROM T")), Is.EqualTo(1L));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: backup                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the backup of a database file: the path of the database, the ZIP file with the database file, and that it
	///          replaces an existing file.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Backup_File()
	{
		_RequireH2();
		H2Provider p = new() { File = Path.Combine(_Directory, "shop.mv.db") };
		_Providers.Add(p);
		await p.OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE T (X INT); INSERT INTO T VALUES (1)");

		H2Backup backup = new(p.Catalog);
		Assert.That((await backup.GetDatabasePathAsync())?.Replace('\\', '/'), Is.EqualTo(Path.Combine(_Directory, "shop").Replace('\\', '/')));

		string file = Path.Combine(_Directory, "backup", "shop.zip");
		await backup.BackupAsync(file);
		Assert.That(File.Exists(file), Is.True, "H2 creates missing directories.");
		using(System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.OpenRead(file))
		{
			Assert.That(zip.Entries.Select(m => m.FullName), Is.EqualTo(new[] { "shop.mv.db" }));
		}

		File.WriteAllText(file, "x");
		await backup.BackupAsync(file);
		Assert.That(new FileInfo(file).Length, Is.GreaterThan(1L), "An existing file is replaced.");
		await Assert.ThrowsAsync<ArgumentException>(() => backup.BackupAsync(" "));
	}


	/// <summary>Tests that in-memory databases have no path and cannot be backed up.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Backup_Memory()
	{
		H2Provider p = await _OpenAsync();
		H2Backup backup = new(p.Catalog);

		Assert.That(await backup.GetDatabasePathAsync(), Is.Null);
		System.Data.Common.DbException? ex = await Assert.CatchAsync<System.Data.Common.DbException>(() => backup.BackupAsync(Path.Combine(_Directory, "m.zip")));
		Assert.That(ex?.Message, Does.Contain("not persistent"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SyncProgress                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a progress that reports synchronously.</summary>
	/// <param name="report">Action that gets the reports.</param>
	private sealed class _SyncProgress(Action<string> report): IProgress<string>
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IProgress<string>                                                                                //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public void Report(string value)
		{
			report(value);
		}
	}
}
