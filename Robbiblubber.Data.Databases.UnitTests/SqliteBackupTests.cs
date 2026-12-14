namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the backup and restore of SQLite databases.</summary>
[TestFixture]
public class SqliteBackupTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema: about 2 MB, so the copy takes several steps.</summary>
	private const string _SCHEMA = """
		CREATE TABLE item (id INTEGER PRIMARY KEY, data BLOB);
		WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 2000) INSERT INTO item SELECT i, randomblob(1000) FROM n;
		CREATE VIEW v_count AS SELECT count(*) AS c FROM item;
		PRAGMA user_version = 4;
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

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await _Provider.OpenAsync();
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


	/// <summary>Gets the first value of a query.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="sql">Query.</param>
	/// <returns>Returns the value as text.</returns>
	private static async Task<string?> _ValueAsync(SqliteProvider provider, string sql)
	{
		return Convert.ToString((await _ExecuteAsync(provider, sql)).Tables[0].Rows[0][0], CultureInfo.InvariantCulture);
	}


	/// <summary>Gets the backup of the main database.</summary>
	/// <returns>Returns the backup.</returns>
	private SqliteBackup _Backup()
	{
		return new((SqliteDatabaseItem) _Provider.Catalog.Items[0]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests a backup: content, settings, progress, an existing file is replaced.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Backup()
	{
		string file = Path.Combine(_Dir, "backup.db");
		File.WriteAllText(file, "old");

		List<string> progress = new();
		int pages = await _Backup().BackupAsync(file, true, new SyncProgress<string>(progress.Add));
		Assert.That(pages.ToString(CultureInfo.InvariantCulture), Is.EqualTo(await _ValueAsync(_Provider, "PRAGMA page_count")));
		Assert.That(progress, Has.Some.Matches<string>(m => m!.Contains("% copied")).And.Some.EqualTo("Checking the backup…"));
		Assert.That(progress.Count(m => m.Contains("% copied")), Is.GreaterThan(1));
		Assert.That(File.Exists(file + ".tmp"), Is.False);

		await using SqliteProvider copy = new() { File = file };
		await copy.OpenAsync();
		Assert.That(await _ValueAsync(copy, "SELECT c FROM v_count"), Is.EqualTo("2000"));
		Assert.That(await _ValueAsync(copy, "PRAGMA user_version"), Is.EqualTo("4"));
		Assert.That(await _ValueAsync(copy, "SELECT hex(data) FROM item WHERE id = 7"), Is.EqualTo(await _ValueAsync(_Provider, "SELECT hex(data) FROM item WHERE id = 7")));

		Assert.That(async () => await _Backup().BackupAsync(_Provider.File), Throws.InvalidOperationException.With.Message.EqualTo("The backup cannot replace the database itself."));
	}


	/// <summary>Tests a backup in WAL mode, with changes that are still in the WAL file.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Backup_Wal()
	{
		await _ExecuteAsync(_Provider, "PRAGMA journal_mode = WAL");
		await _ExecuteAsync(_Provider, "INSERT INTO item (id) VALUES (5000)");

		string file = Path.Combine(_Dir, "backup.db");
		await _Backup().BackupAsync(file);

		await using SqliteProvider copy = new() { File = file };
		await copy.OpenAsync();
		Assert.That(await _ValueAsync(copy, "SELECT c FROM v_count"), Is.EqualTo("2001"));
	}


	/// <summary>Tests a backup and a restore of a shared database in memory.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Backup_Memory()
	{
		string name = "file:rqoon" + Guid.NewGuid().ToString("N") + "?mode=memory&cache=shared";
		await using SqliteProvider memory = new() { EnhancedConnectionString = "Data Source=" + name };
		await memory.OpenAsync();
		await _ExecuteAsync(memory, "CREATE TABLE m (x); INSERT INTO m VALUES (42);");

		string file = Path.Combine(_Dir, "memory.db");
		SqliteBackup backup = new((SqliteDatabaseItem) memory.Catalog.Items[0]);
		await backup.BackupAsync(file);

		await _ExecuteAsync(memory, "DELETE FROM m");
		await backup.RestoreAsync(file);
		Assert.That(await _ValueAsync(memory, "SELECT x FROM m"), Is.EqualTo("42"));
	}


	/// <summary>Tests a restore: the content of the backup replaces the database; a wrong file changes nothing.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Restore()
	{
		string file = Path.Combine(_Dir, "backup.db");
		await _Backup().BackupAsync(file);

		await _ExecuteAsync(_Provider, "DELETE FROM item WHERE id > 10; CREATE TABLE later (x); PRAGMA user_version = 9;");
		List<string> progress = new();
		await _Backup().RestoreAsync(file, true, new SyncProgress<string>(progress.Add));
		Assert.That(progress[0], Is.EqualTo("Checking the file…"));

		Assert.That(await _ValueAsync(_Provider, "SELECT c FROM v_count"), Is.EqualTo("2000"));
		Assert.That(await _ValueAsync(_Provider, "SELECT count(*) FROM sqlite_master WHERE name = 'later'"), Is.EqualTo("0"));
		Assert.That(await _ValueAsync(_Provider, "PRAGMA user_version"), Is.EqualTo("4"));

		string bad = Path.Combine(_Dir, "bad.db");
		File.WriteAllText(bad, "This is no database, but long enough to be read as one. " + new string('x', 200));
		Assert.That(async () => await _Backup().RestoreAsync(bad), Throws.InvalidOperationException.With.Message.StartsWith(bad + " is no SQLite database"));
		Assert.That(async () => await _Backup().RestoreAsync(bad, false), Throws.InvalidOperationException.With.Message.StartsWith(bad + " is no SQLite database"));
		Assert.That(async () => await _Backup().RestoreAsync(Path.Combine(_Dir, "missing.db")), Throws.InstanceOf<FileNotFoundException>());
		Assert.That(async () => await _Backup().RestoreAsync(_Provider.File), Throws.InvalidOperationException);
		Assert.That(await _ValueAsync(_Provider, "SELECT c FROM v_count"), Is.EqualTo("2000"));
	}


	/// <summary>Tests stopping a backup and a restore: nothing is changed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Cancel()
	{
		string file = Path.Combine(_Dir, "backup.db");
		await _Backup().BackupAsync(file);
		long size = new FileInfo(file).Length;

		await _ExecuteAsync(_Provider, "DELETE FROM item WHERE id > 10");
		using(CancellationTokenSource cts = new())
		{
			Assert.That(async () => await _Backup().BackupAsync(file, true, new SyncProgress<string>(m => cts.Cancel()), cts.Token), Throws.InstanceOf<OperationCanceledException>());
		}
		Assert.That(new FileInfo(file).Length, Is.EqualTo(size), "A stopped backup keeps the old file.");
		Assert.That(File.Exists(file + ".tmp"), Is.False);

		using(CancellationTokenSource cts = new())
		{
			Assert.That(async () => await _Backup().RestoreAsync(file, false, new SyncProgress<string>(m => cts.Cancel()), cts.Token), Throws.InstanceOf<OperationCanceledException>());
		}
		Assert.That(await _ValueAsync(_Provider, "SELECT c FROM v_count"), Is.EqualTo("10"), "A stopped restore changes nothing.");

		await _Backup().RestoreAsync(file);
		Assert.That(await _ValueAsync(_Provider, "SELECT c FROM v_count"), Is.EqualTo("2000"));
	}
}
