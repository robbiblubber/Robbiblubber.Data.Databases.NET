namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the import into SQLite databases: scripts and database files.</summary>
[TestFixture]
public class SqliteImportTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the schema of the source database.</summary>
	private const string _SOURCE = """
		CREATE TABLE item (id INTEGER PRIMARY KEY, owner_id INTEGER REFERENCES owner (id), name TEXT);
		CREATE TABLE owner (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL);
		CREATE TABLE log (msg TEXT);
		INSERT INTO owner (name) VALUES ('Ann'), ('Bob'), ('Cid');
		DELETE FROM owner WHERE id = 3;
		INSERT INTO item (id, owner_id, name) VALUES (10, 1, 'pen'), (11, 2, 'cup');
		CREATE INDEX ix_item_owner ON item (owner_id);
		CREATE VIEW v_item AS SELECT i.name AS item, o.name AS owner FROM item i JOIN owner o ON o.id = i.owner_id;
		CREATE TRIGGER tr_item AFTER INSERT ON item BEGIN INSERT INTO log VALUES ('insert'); END;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider of the target database.</summary>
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


	/// <summary>Creates the target database with foreign keys on.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Provider = await _OpenAsync("main.db");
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


	/// <summary>Creates the source database file.</summary>
	/// <returns>Returns the file.</returns>
	private async Task<string> _CreateSourceAsync()
	{
		await using SqliteProvider source = await _OpenAsync("source.db");
		await _ExecuteAsync(source, _SOURCE);

		return source.File;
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


	/// <summary>Gets the values of a query on the catalog connection, one string per row with the values separated by commas.</summary>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the rows.</returns>
	/// <remarks>The catalog connection is the connection of the import, so this also shows its state, for example foreign keys.</remarks>
	private async Task<string[]> _RowsAsync(string sql)
	{
		return await ((SqliteCatalog) _Provider.Catalog).UseConnectionAsync(async (connection, n) =>
		{
			List<string> rval = [];
			await using System.Data.Common.DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = sql;
			await using System.Data.Common.DbDataReader re = await cmd.ExecuteReaderAsync(n);
			while(await re.ReadAsync(n))
			{
				rval.Add(string.Join(",", Enumerable.Range(0, re.FieldCount).Select(m => re.IsDBNull(m) ? "NULL" : Convert.ToString(re.GetValue(m), CultureInfo.InvariantCulture))));
			}
			return rval.ToArray();
		});
	}


	/// <summary>Gets the importer of the main database.</summary>
	/// <returns>Returns the importer.</returns>
	private SqliteImporter _Importer()
	{
		return new((SqliteDatabaseItem) _Provider.Catalog.Items[0]);
	}


	/// <summary>Gets options that import all objects of the source.</summary>
	/// <param name="existing">Handling of existing objects.</param>
	/// <returns>Returns the options.</returns>
	private static SqliteImportOptions _All(SqliteImportExisting existing = SqliteImportExisting.ERROR)
	{
		SqliteImportOptions rval = new() { Existing = existing };
		rval.Tables.AddRange(["item", "owner", "log"]);
		rval.Views.Add("v_item");

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests running an exported script in one transaction: transaction statements are skipped, pragmas run outside.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_Export()
	{
		await using SqliteProvider source = await _OpenAsync("source.db");
		await _ExecuteAsync(source, _SOURCE);
		SqliteExportOptions export = new();
		export.Tables.AddRange(["item", "owner", "log"]);
		export.Views.Add("v_item");
		string script = await new SqliteExporter((SqliteDatabaseItem) source.Catalog.Items[0], export).GetScriptAsync();

		List<string> progress = new();
		SqliteScriptResult result = await _Importer().ExecuteScriptAsync(script, null, new SyncProgress<string>(progress.Add));
		Assert.That(result.Errors.Select(m => m.Message), Is.Empty);
		Assert.That(result.Skipped, Is.EqualTo(2), "BEGIN and COMMIT");
		Assert.That(result.Executed, Is.EqualTo(result.Statements - 2));
		Assert.That(result.Stopped || result.RolledBack || result.CommittedOpenTransaction, Is.False);
		Assert.That(progress, Has.Some.StartsWith("Statement 1 of "));

		Assert.That(await _RowsAsync("SELECT item, owner FROM v_item ORDER BY item"), Is.EqualTo(new[] { "cup,Bob", "pen,Ann" }));
		Assert.That(await _RowsAsync("SELECT seq FROM sqlite_sequence WHERE name = 'owner'"), Is.EqualTo(new[] { "3" }));
		Assert.That(await _RowsAsync("SELECT count(*) FROM log"), Is.EqualTo(new[] { "0" }));
		Assert.That(await _RowsAsync("PRAGMA foreign_keys"), Is.EqualTo(new[] { "1" }));
	}


	/// <summary>Tests errors in one transaction: a stop rolls back everything, continuing commits the rest.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_Single_Errors()
	{
		const string script = "CREATE TABLE a (x);\nINSERT INTO a VALUES (1);\n\nINSERT INTO missing VALUES (1);\nINSERT INTO a VALUES (2);\n";

		SqliteScriptResult result = await _Importer().ExecuteScriptAsync(script);
		Assert.That(result.Stopped && result.RolledBack, Is.True);
		Assert.That(result.Executed, Is.EqualTo(2));
		SqliteScriptError error = result.Errors.Single();
		Assert.That(error.Number, Is.EqualTo(3));
		Assert.That(error.Line, Is.EqualTo(4));
		Assert.That(error.Statement, Is.EqualTo("INSERT INTO missing VALUES (1)"));
		Assert.That(error.Message, Does.Contain("no such table: missing"));
		Assert.That(await _RowsAsync("SELECT count(*) FROM sqlite_master WHERE name = 'a'"), Is.EqualTo(new[] { "0" }));

		result = await _Importer().ExecuteScriptAsync(script, new() { StopOnError = false });
		Assert.That(result.Stopped || result.RolledBack, Is.False);
		Assert.That(result.Executed, Is.EqualTo(3));
		Assert.That(result.Errors.Count, Is.EqualTo(1));
		Assert.That(await _RowsAsync("SELECT x FROM a ORDER BY x"), Is.EqualTo(new[] { "1", "2" }));
	}


	/// <summary>Tests statement by statement: a stop keeps the statements before, a transaction of the script is not left open.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_PerStatement()
	{
		SqliteScriptOptions options = new() { Transaction = false };

		SqliteScriptResult result = await _Importer().ExecuteScriptAsync("CREATE TABLE a (x); INSERT INTO a VALUES (1); INSERT INTO missing VALUES (1); INSERT INTO a VALUES (2);", options);
		Assert.That(result.Stopped, Is.True);
		Assert.That(result.RolledBack, Is.False);
		Assert.That(await _RowsAsync("SELECT x FROM a"), Is.EqualTo(new[] { "1" }));

		result = await _Importer().ExecuteScriptAsync("BEGIN; CREATE TABLE b (x); INSERT INTO b VALUES (1);", options);
		Assert.That(result.CommittedOpenTransaction, Is.True);
		Assert.That(result.Skipped, Is.Zero);
		Assert.That(await _RowsAsync("SELECT x FROM b"), Is.EqualTo(new[] { "1" }));

		result = await _Importer().ExecuteScriptAsync("BEGIN; CREATE TABLE c (x); INSERT INTO missing VALUES (1); COMMIT;", options);
		Assert.That(result.Stopped && result.RolledBack, Is.True);
		Assert.That(await _RowsAsync("SELECT count(*) FROM sqlite_master WHERE name = 'c'"), Is.EqualTo(new[] { "0" }));

		result = await _Importer().ExecuteScriptAsync("PRAGMA foreign_keys = OFF; BEGIN; CREATE TABLE d (x); COMMIT;", options);
		Assert.That(result.Errors, Is.Empty, "The connection is in no transaction after the scripts before.");
		Assert.That(await _RowsAsync("PRAGMA foreign_keys"), Is.EqualTo(new[] { "1" }), "Foreign keys are restored.");
	}


	/// <summary>Tests cancelling a script in one transaction: nothing is changed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Script_Cancel()
	{
		using CancellationTokenSource cts = new();
		string script = "CREATE TABLE a (x);\n" + string.Concat(Enumerable.Range(1, 500).Select(m => "INSERT INTO a VALUES (" + m + ");\n"));

		Assert.That(async () => await _Importer().ExecuteScriptAsync(script, null, new SyncProgress<string>(m => cts.Cancel()), cts.Token), Throws.InstanceOf<OperationCanceledException>());
		Assert.That(await _RowsAsync("SELECT count(*) FROM sqlite_master WHERE name = 'a'"), Is.EqualTo(new[] { "0" }));
	}


	/// <summary>Tests importing a database file into an empty database.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_Import()
	{
		string file = await _CreateSourceAsync();

		List<string> progress = new();
		await _Importer().ImportDatabaseAsync(file, _All(), new SyncProgress<string>(progress.Add));
		Assert.That(progress, Is.EqualTo(new[] { "Importing owner…", "Importing item…", "Importing log…", "Importing v_item…" }));

		Assert.That(await _RowsAsync("SELECT item, owner FROM v_item ORDER BY item"), Is.EqualTo(new[] { "cup,Bob", "pen,Ann" }));
		Assert.That(await _RowsAsync("SELECT seq FROM sqlite_sequence WHERE name = 'owner'"), Is.EqualTo(new[] { "3" }));
		Assert.That(await _RowsAsync("SELECT type, name FROM sqlite_master WHERE type IN ('index', 'trigger') ORDER BY name"),
					Is.EqualTo(new[] { "index,ix_item_owner", "trigger,tr_item" }));
		Assert.That(await _RowsAsync("SELECT count(*) FROM log"), Is.EqualTo(new[] { "0" }));
		Assert.That(await _RowsAsync("SELECT name FROM pragma_database_list"), Is.EqualTo(new[] { "main" }));
		Assert.That(await _RowsAsync("PRAGMA foreign_keys"), Is.EqualTo(new[] { "1" }));

		Assert.That(async () => await _Importer().ImportDatabaseAsync(file, _All()), Throws.InvalidOperationException.With.Message.EqualTo(
					"These objects exist already: owner, item, log, ix_item_owner, v_item, tr_item."));
		Assert.That(await _RowsAsync("SELECT name FROM pragma_database_list"), Is.EqualTo(new[] { "main" }));
		Assert.That(async () => await _Importer().ImportDatabaseAsync(Path.Combine(_Dir, "missing.db"), _All()), Throws.InstanceOf<FileNotFoundException>());
		Assert.That(async () => await _Importer().ImportDatabaseAsync(_Provider.File, _All()), Throws.InvalidOperationException);
	}


	/// <summary>Tests importing into existing tables: skip, replace and append.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Database_Existing()
	{
		string file = await _CreateSourceAsync();
		await _ExecuteAsync(_Provider, "CREATE TABLE owner (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, extra TEXT); INSERT INTO owner (id, name) VALUES (7, 'Old');" +
									   "CREATE TABLE log (msg TEXT); INSERT INTO log VALUES ('old');");

		await _Importer().ImportDatabaseAsync(file, _All(SqliteImportExisting.SKIP));
		Assert.That(await _RowsAsync("SELECT id, name FROM owner"), Is.EqualTo(new[] { "7,Old" }));
		Assert.That(await _RowsAsync("SELECT id, name FROM item ORDER BY id"), Is.EqualTo(new[] { "10,pen", "11,cup" }));
		Assert.That(await _RowsAsync("SELECT msg FROM log"), Is.EqualTo(new[] { "old" }));

		Assert.That(async () => await _Importer().ImportDatabaseAsync(file, _All(SqliteImportExisting.APPEND)), Throws.Exception.With.Message.Contains("UNIQUE constraint failed: item.id"));
		Assert.That(await _RowsAsync("SELECT id, name FROM owner"), Is.EqualTo(new[] { "7,Old" }), "A failed import changes nothing.");

		SqliteImportOptions append = new() { Existing = SqliteImportExisting.APPEND };
		append.Tables.Add("owner");
		await _Importer().ImportDatabaseAsync(file, append);
		Assert.That(await _RowsAsync("SELECT id, name FROM owner ORDER BY id"), Is.EqualTo(new[] { "1,Ann", "2,Bob", "7,Old" }));
		Assert.That(await _RowsAsync("SELECT seq FROM sqlite_sequence WHERE name = 'owner'"), Is.EqualTo(new[] { "7" }));

		await _Importer().ImportDatabaseAsync(file, _All(SqliteImportExisting.REPLACE));
		Assert.That(await _RowsAsync("SELECT id, name FROM owner ORDER BY id"), Is.EqualTo(new[] { "1,Ann", "2,Bob" }));
		Assert.That(await _RowsAsync("SELECT seq FROM sqlite_sequence WHERE name = 'owner'"), Is.EqualTo(new[] { "3" }));
		Assert.That(await _RowsAsync("SELECT count(*) FROM pragma_table_info('owner')"), Is.EqualTo(new[] { "2" }));
		Assert.That(await _RowsAsync("SELECT count(*) FROM log"), Is.EqualTo(new[] { "0" }));
		Assert.That(await _RowsAsync("SELECT item, owner FROM v_item ORDER BY item"), Is.EqualTo(new[] { "cup,Bob", "pen,Ann" }));
	}
}
