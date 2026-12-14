namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the export of SQLite databases to scripts and database files.</summary>
[TestFixture]
public class SqliteExportTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	/// <remarks>The child table is created before its parent table and the view v_base is created again after v_top, so the order of
	///          the database is not the order of the dependencies. The second owner is deleted, so the sequence is ahead of the rows.</remarks>
	private const string _SCHEMA = """
		CREATE TABLE item (id INTEGER PRIMARY KEY, owner_id INTEGER REFERENCES owner (id), price REAL, data BLOB, note TEXT, total REAL GENERATED ALWAYS AS (price * 2));
		CREATE TABLE owner (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL);
		CREATE TABLE log (msg TEXT);
		INSERT INTO owner (name) VALUES ('O''Brien'), ('Smith');
		DELETE FROM owner WHERE id = 2;
		INSERT INTO item (id, owner_id, price, data, note) VALUES (1, 1, 3, X'00FF', NULL), (2, 1, 2.5, NULL, 'a;b'), (3, NULL, 1e20, NULL, 'x');
		CREATE INDEX ix_item_owner ON item (owner_id);
		CREATE VIEW v_base AS SELECT 1 AS one;
		CREATE VIEW v_top AS SELECT one FROM v_base;
		DROP VIEW v_base;
		CREATE VIEW v_base AS SELECT id AS one FROM owner;
		CREATE TRIGGER tr_item AFTER INSERT ON item BEGIN INSERT INTO log VALUES ('insert'); END;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider.</summary>
	private SqliteProvider _Provider = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the test database.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Provider = await _OpenAsync("main.db");
		await _ExecuteAsync(_Provider, _SCHEMA);
	}


	/// <summary>Closes the provider and deletes the temporary directory.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		await _Provider.DisposeAsync();
		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a database in the temporary directory.</summary>
	/// <param name="file">File name.</param>
	/// <returns>Returns the provider.</returns>
	private async Task<SqliteProvider> _OpenAsync(string file)
	{
		SqliteProvider rval = new() { File = Path.Combine(_Dir, file), CreateIfMissing = true };
		await rval.OpenAsync();

		return rval;
	}


	/// <summary>Executes a script.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(SqliteProvider provider, string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(script));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Gets the values of a query, one string per row with the values separated by commas.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the rows.</returns>
	private static async Task<string[]> _RowsAsync(SqliteProvider provider, string sql)
	{
		return (await _ExecuteAsync(provider, sql)).Tables[0].Rows.Select(m => string.Join(",", m.Select(n => (n is byte[] b) ? Convert.ToHexString(b)
																															  : (((n is null) || (n is DBNull)) ? "NULL" : Convert.ToString(n, CultureInfo.InvariantCulture))))).ToArray();
	}


	/// <summary>Gets the main database of the test database.</summary>
	/// <returns>Returns the database.</returns>
	private SqliteDatabaseItem _Database()
	{
		return (SqliteDatabaseItem) _Provider.Catalog.Items[0];
	}


	/// <summary>Gets options that export all objects of the test schema.</summary>
	/// <returns>Returns the options.</returns>
	private static SqliteExportOptions _All()
	{
		SqliteExportOptions rval = new();
		rval.Tables.AddRange(["item", "owner", "log"]);
		rval.Views.AddRange(["v_base", "v_top"]);

		return rval;
	}


	/// <summary>Checks that a database has the content of the test schema.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _CheckContentAsync(SqliteProvider provider)
	{
		Assert.That(await _RowsAsync(provider, "SELECT id, owner_id, price, data, note, total FROM item ORDER BY id"),
					Is.EqualTo(new[] { "1,1,3,00FF,NULL,6", "2,1,2.5,NULL,a;b,5", "3,NULL,1E+20,NULL,x,2E+20" }));
		Assert.That(await _RowsAsync(provider, "SELECT typeof(price) FROM item ORDER BY id"), Is.EqualTo(new[] { "real", "real", "real" }));
		Assert.That(await _RowsAsync(provider, "SELECT id, name FROM owner"), Is.EqualTo(new[] { "1,O'Brien" }));
		Assert.That(await _RowsAsync(provider, "SELECT seq FROM sqlite_sequence WHERE name = 'owner'"), Is.EqualTo(new[] { "2" }));
		Assert.That(await _RowsAsync(provider, "SELECT count(*) FROM log"), Is.EqualTo(new[] { "0" }), "Triggers must not fire while the data is inserted.");
		Assert.That(await _RowsAsync(provider, "SELECT one FROM v_top"), Is.EqualTo(new[] { "1" }));
		Assert.That(await _RowsAsync(provider, "SELECT type, name FROM sqlite_master WHERE type IN ('index', 'trigger') ORDER BY name"),
					Is.EqualTo(new[] { "index,ix_item_owner", "trigger,tr_item" }));

		await _ExecuteAsync(provider, "INSERT INTO owner (name) VALUES ('New')");
		Assert.That(await _RowsAsync(provider, "SELECT id FROM owner WHERE name = 'New'"), Is.EqualTo(new[] { "3" }));
		await _ExecuteAsync(provider, "INSERT INTO item (id) VALUES (4)");
		Assert.That(await _RowsAsync(provider, "SELECT count(*) FROM log"), Is.EqualTo(new[] { "1" }));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the layout of a script: order of the objects, pragmas, transaction and literals.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_Layout()
	{
		string script = await new SqliteExporter(_Database(), _All()).GetScriptAsync();
		string[] lines = script.Split('\n');

		Assert.That(lines[0], Does.StartWith("-- SQLite export of database main.db"));
		Assert.That(script, Does.Contain("\nPRAGMA foreign_keys = OFF;\nBEGIN;\n"));
		Assert.That(script, Does.EndWith("COMMIT;\nPRAGMA foreign_keys = ON;\n"));
		Assert.That(script, Does.Not.Contain("\r"));

		int owner = script.IndexOf("CREATE TABLE owner", StringComparison.Ordinal);
		int item = script.IndexOf("CREATE TABLE item", StringComparison.Ordinal);
		int insert = script.IndexOf("INSERT INTO item", StringComparison.Ordinal);
		int index = script.IndexOf("CREATE INDEX ix_item_owner", StringComparison.Ordinal);
		int vBase = script.IndexOf("CREATE VIEW v_base", StringComparison.Ordinal);
		int vTop = script.IndexOf("CREATE VIEW v_top", StringComparison.Ordinal);
		int trigger = script.IndexOf("CREATE TRIGGER tr_item", StringComparison.Ordinal);
		Assert.That(new[] { owner, item, insert, index, vBase, vTop, trigger }, Is.All.GreaterThan(0));
		Assert.That(new[] { owner, item, insert, index, vBase, vTop, trigger }, Is.Ordered);

		Assert.That(script, Does.Contain("INSERT INTO item (id, owner_id, price, data, note) VALUES\n" +
										 "\t(1, 1, 3.0, X'00FF', NULL),\n\t(2, 1, 2.5, NULL, 'a;b'),\n\t(3, NULL, 1E+20, NULL, 'x');\n"));
		Assert.That(script, Does.Contain("\t(1, 'O''Brien');\n"));
		Assert.That(script, Does.Contain("DELETE FROM sqlite_sequence WHERE name = 'owner';\nINSERT INTO sqlite_sequence (name, seq) VALUES ('owner', 2);\n"));
		Assert.That(script, Does.Contain("CREATE TRIGGER tr_item AFTER INSERT ON item BEGIN INSERT INTO log VALUES ('insert'); END;\n"));
		Assert.That(script, Does.Not.Contain("DROP"));
		Assert.That(script, Does.Not.Contain("INSERT INTO log (msg)"), "Empty tables have no INSERT.");
	}


	/// <summary>Tests that a script creates the same content in a new database.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_RoundTrip()
	{
		string script = await new SqliteExporter(_Database(), _All()).GetScriptAsync();

		await using SqliteProvider copy = await _OpenAsync("copy.db");
		await _ExecuteAsync(copy, script);
		await _CheckContentAsync(copy);
	}


	/// <summary>Tests the options for existing objects, rows per INSERT, structure and data.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_Options()
	{
		SqliteExportOptions options = _All();
		options.RowsPerInsert = 2;
		options.Transaction = false;
		options.Drop = SqliteExportDrop.DROP_IF_EXISTS;
		string script = await new SqliteExporter(_Database(), options).GetScriptAsync();

		Assert.That(script, Does.Not.Contain("BEGIN;\n").And.Contain("PRAGMA foreign_keys = OFF;\n"));
		Assert.That(script.Split("INSERT INTO item").Length - 1, Is.EqualTo(2));
		Assert.That(script, Does.Contain("DROP TABLE IF EXISTS owner;\nCREATE TABLE owner"));
		Assert.That(script, Does.Contain("DROP VIEW IF EXISTS v_top;\nCREATE VIEW v_top"));

		await _ExecuteAsync(_Provider, script);
		await _CheckContentAsync(_Provider);

		options = _All();
		options.Drop = SqliteExportDrop.IF_NOT_EXISTS;
		options.Data = false;
		script = await new SqliteExporter(_Database(), options).GetScriptAsync();
		Assert.That(script, Does.Contain("CREATE TABLE IF NOT EXISTS owner").And.Contain("CREATE INDEX IF NOT EXISTS ix_item_owner")
								.And.Contain("CREATE VIEW IF NOT EXISTS v_top").And.Contain("CREATE TRIGGER IF NOT EXISTS tr_item"));
		Assert.That(script, Does.Not.Contain("INSERT INTO item (").And.Not.Contain("INSERT INTO owner (").And.Not.Contain("sqlite_sequence"));
		await _ExecuteAsync(_Provider, script);

		options = _All();
		options.Structure = false;
		script = await new SqliteExporter(_Database(), options).GetScriptAsync();
		Assert.That(script, Does.Not.Contain("CREATE "));
		Assert.That(script, Does.Contain("INSERT INTO owner"));
	}


	/// <summary>Tests exporting selected objects: indexes and triggers follow their tables.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_Selection()
	{
		SqliteExportOptions options = new();
		options.Tables.Add("ITEM");
		string script = await new SqliteExporter(_Database(), options).GetScriptAsync();

		Assert.That(script, Does.Contain("CREATE TABLE item").And.Contain("CREATE INDEX ix_item_owner").And.Contain("CREATE TRIGGER tr_item"));
		Assert.That(script, Does.Not.Contain("CREATE TABLE owner").And.Not.Contain("CREATE VIEW").And.Not.Contain("sqlite_sequence"));

		options.Indexes = false;
		options.Triggers = false;
		script = await new SqliteExporter(_Database(), options).GetScriptAsync();
		Assert.That(script, Does.Contain("CREATE TABLE item").And.Not.Contain("CREATE INDEX").And.Not.Contain("CREATE TRIGGER"));
	}


	/// <summary>Tests that line breaks in data survive a script with other line endings.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_LineBreaks()
	{
		await _ExecuteAsync(_Provider, "INSERT INTO log (msg) VALUES ('a' || char(13, 10) || 'b' || char(10) || 'c' || char(13))");
		SqliteExportOptions options = new();
		options.Tables.Add("log");

		using StringWriter writer = new() { NewLine = "\r\n" };
		await new SqliteExporter(_Database(), options).WriteScriptAsync(writer);
		string script = writer.ToString();
		Assert.That(script, Does.Contain("\t('a' || char(13) || '' || char(10) || 'b' || char(10) || 'c' || char(13) || '');\r\n"));
		Assert.That(script.Replace("\r\n", string.Empty), Does.Not.Contain("\n").And.Not.Contain("\r"));

		await using SqliteProvider copy = await _OpenAsync("copy.db");
		await _ExecuteAsync(copy, script.ReplaceLineEndings("\n"));
		Assert.That(await _RowsAsync(copy, "SELECT hex(msg) FROM log"), Is.EqualTo(new[] { "610D0A620A630D" }));
	}


	/// <summary>Tests the export to a new database file.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_File()
	{
		await _ExecuteAsync(_Provider, "PRAGMA user_version = 12");
		string file = Path.Combine(_Dir, "export.db");
		File.WriteAllText(file, "not a database");

		List<string> progress = new();
		await new SqliteExporter(_Database(), _All()).ExportDatabaseAsync(file, new _SyncProgress(progress.Add));
		Assert.That(progress, Has.Some.Contains("owner").And.Some.Contains("v_top"));

		Assert.That(await _RowsAsync(_Provider, "SELECT name FROM pragma_database_list"), Is.EqualTo(new[] { "main" }), "The file must be detached.");
		Assert.That(await _RowsAsync(_Provider, "PRAGMA foreign_keys"), Is.EqualTo(new[] { "1" }), "Foreign keys must be on again.");

		await using SqliteProvider copy = new() { File = file };
		await copy.OpenAsync();
		Assert.That(await _RowsAsync(copy, "PRAGMA user_version"), Is.EqualTo(new[] { "12" }));
		await _CheckContentAsync(copy);
	}


	/// <summary>Tests the export to a new database file on a connection that cannot create files.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_File_NoCreate()
	{
		await _Provider.DisposeAsync();
		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = false };
		await _Provider.OpenAsync();

		string file = Path.Combine(_Dir, "export.db");
		await new SqliteExporter(_Database(), _All()).ExportDatabaseAsync(file);

		await using SqliteProvider copy = new() { File = file };
		await copy.OpenAsync();
		await _CheckContentAsync(copy);
	}


	/// <summary>Tests that a cancelled export to a file deletes the file and leaves the connection usable.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_File_Cancel()
	{
		string file = Path.Combine(_Dir, "export.db");
		using CancellationTokenSource cts = new();

		Assert.That(async () => await new SqliteExporter(_Database(), _All()).ExportDatabaseAsync(file, new _SyncProgress(m => cts.Cancel()), cts.Token),
					Throws.InstanceOf<OperationCanceledException>());
		Assert.That(File.Exists(file), Is.False);
		Assert.That(await _RowsAsync(_Provider, "SELECT name FROM pragma_database_list"), Is.EqualTo(new[] { "main" }));
		Assert.That(await _RowsAsync(_Provider, "SELECT count(*) FROM owner"), Is.EqualTo(new[] { "1" }));

		Assert.That(async () => await new SqliteExporter(_Database(), _All()).ExportDatabaseAsync(Path.Combine(_Dir, "missing", "export.db")), Throws.Exception);
		Assert.That(await _RowsAsync(_Provider, "SELECT name FROM pragma_database_list"), Is.EqualTo(new[] { "main" }));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SyncProgress                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class reports progress synchronously.</summary>
	/// <param name="report">Report action.</param>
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
