namespace Robbiblubber.Data.Databases.UnitTests;

using Microsoft.Data.Sqlite;

using Robbiblubber.Data.Databases.History;



/// <summary>This class tests <see cref="SqlHistoryStore"/> and <see cref="SqlHistory"/>.</summary>
[TestFixture]
public class SqlHistoryTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Store.</summary>
	private SqlHistoryStore _Store = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
	}


	/// <summary>Creates the store in a temporary directory.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		_Store = new(Path.Combine(_Dir, "history.sqlite"));
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an entry.</summary>
	/// <param name="text">Text.</param>
	/// <param name="minutes">Minutes after a fixed time.</param>
	/// <param name="error">Error message.</param>
	/// <returns>Returns the entry.</returns>
	private static SqlHistoryEntry _Entry(string text, int minutes = 0, string? error = null)
	{
		return new(text, new DateTimeOffset(2026, 10, 28, 12, 0, 0, TimeSpan.Zero).AddMinutes(minutes), TimeSpan.FromMilliseconds(12), 3, error);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests adding and searching entries.</summary>
	[Test]
	public async Task AddAndSearch()
	{
		await using SqlHistory h = await _Store.OpenAsync("conn1");

		await h.AddAsync(_Entry("SELECT 1", 0));
		await h.AddAsync(_Entry("UPDATE ärger SET x = 1", 1, "kaputt"));
		await h.AddAsync(_Entry("SELECT 2", 2));

		IReadOnlyList<SqlHistoryEntry> all = await h.SearchAsync();
		Assert.That(all.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 2", "UPDATE ärger SET x = 1", "SELECT 1" }));
		Assert.That(all[1].Error, Is.EqualTo("kaputt"));
		Assert.That(all[1].Succeeded, Is.False);
		Assert.That(all[0].RowCount, Is.EqualTo(3));
		Assert.That(all[0].Elapsed, Is.EqualTo(TimeSpan.FromMilliseconds(12)));
		Assert.That(all[0].Time, Is.EqualTo(new DateTimeOffset(2026, 10, 28, 12, 2, 0, TimeSpan.Zero)));

		Assert.That((await h.SearchAsync("ÄRGER")).Single().Text, Does.StartWith("UPDATE"));
		Assert.That(await h.SearchAsync("select", 1), Has.Count.EqualTo(1));
		Assert.That(await h.SearchAsync("missing"), Is.Empty);
	}


	/// <summary>Tests that repeating the most recent statement updates its entry.</summary>
	[Test]
	public async Task Add_Repeated_UpdatesEntry()
	{
		await using SqlHistory h = await _Store.OpenAsync("conn1");

		await h.AddAsync(_Entry("SELECT 1", 0));
		await h.AddAsync(_Entry("SELECT 1", 5));
		await h.AddAsync(_Entry("SELECT 2", 6));
		await h.AddAsync(_Entry("SELECT 1", 7));

		IReadOnlyList<SqlHistoryEntry> all = await h.SearchAsync();
		Assert.That(all.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 1", "SELECT 2", "SELECT 1" }));
		Assert.That(all[2].Time.Minute, Is.EqualTo(5));
	}


	/// <summary>Tests that histories of different connections are separate.</summary>
	[Test]
	public async Task Connections_AreSeparate()
	{
		await using SqlHistory a = await _Store.OpenAsync("a");
		await using SqlHistory b = await _Store.OpenAsync("b");

		await a.AddAsync(_Entry("SELECT 'a'"));
		await b.AddAsync(_Entry("SELECT 'b'"));
		await a.ClearAsync();

		Assert.That(await a.SearchAsync(), Is.Empty);
		Assert.That(await b.SearchAsync(), Has.Count.EqualTo(1));

		await _Store.DeleteAsync("b");
		Assert.That(await b.SearchAsync(), Is.Empty);
	}


	/// <summary>Tests that encrypted entries are stored encrypted and need the key.</summary>
	[Test]
	public async Task Encrypted_NeedsKey()
	{
		byte[] key = Enumerable.Range(0, 32).Select(m => (byte) m).ToArray();
		byte[] wrong = Enumerable.Range(1, 32).Select(m => (byte) m).ToArray();

		await using(SqlHistory h = await _Store.OpenAsync("conn1", key))
		{
			Assert.That(h.IsEncrypted, Is.True);
			await h.AddAsync(_Entry("SELECT secret FROM vault", 0, "geheimer Fehler"));
		}

		await using(SqliteConnection cn = new(new SqliteConnectionStringBuilder() { DataSource = _Store.Path, Pooling = false }.ConnectionString))
		{
			await cn.OpenAsync();
			await using SqliteCommand cmd = cn.CreateCommand();
			cmd.CommandText = "SELECT typeof(text), encrypted FROM history";
			await using SqliteDataReader re = await cmd.ExecuteReaderAsync();

			Assert.That(await re.ReadAsync(), Is.True);
			Assert.That(re.GetString(0), Is.EqualTo("blob"));
			Assert.That(re.GetInt64(1), Is.EqualTo(1));
		}

		await using(SqlHistory h = await _Store.OpenAsync("conn1", key))
		{
			SqlHistoryEntry e = (await h.SearchAsync("vault")).Single();
			Assert.That(e.Text, Is.EqualTo("SELECT secret FROM vault"));
			Assert.That(e.Error, Is.EqualTo("geheimer Fehler"));
		}

		await using(SqlHistory h = await _Store.OpenAsync("conn1", wrong)) { Assert.That(await h.SearchAsync(), Is.Empty); }
		await using(SqlHistory h = await _Store.OpenAsync("conn1")) { Assert.That(await h.SearchAsync(), Is.Empty); }
	}


	/// <summary>Tests attaching a history to an interpreter.</summary>
	[Test]
	public async Task Attach_RecordsStatements()
	{
		await using TestProvider p = new();
		await p.OpenAsync();
		ISqlInterpreter interpreter = p.Descriptor.CreateInterpreter(p);
		await using SqlHistory h = await _Store.OpenAsync(p.Id);

		using(h.Attach(interpreter))
		{
			await foreach(SqlResult _ in interpreter.ExecuteAsync("CREATE TABLE t (a INTEGER); INSERT INTO t VALUES (1); SELECT * FROM missing")) {}
			await h.FlushAsync();
		}
		await foreach(SqlResult _ in interpreter.ExecuteAsync("SELECT 1")) {}
		await h.FlushAsync();

		IReadOnlyList<SqlHistoryEntry> all = await h.SearchAsync();
		Assert.That(all.Select(m => m.Text), Is.EqualTo(new[] { "SELECT * FROM missing", "INSERT INTO t VALUES (1)", "CREATE TABLE t (a INTEGER)" }));
		Assert.That(all[0].Succeeded, Is.False);
		Assert.That(all[1].RowCount, Is.EqualTo(1));
	}


	/// <summary>Tests opening histories according to the history mode.</summary>
	[Test]
	public async Task Open_FollowsHistoryMode()
	{
		ConnectionFile plainFile = ConnectionFile.Create(Path.Combine(_Dir, "plain.rqoon"));
		ConnectionFile secretFile = ConnectionFile.Create(Path.Combine(_Dir, "secret.rqoon"));
		secretFile.SetSecret("abc");

		TestProvider p = new() { HistoryMode = DbHistoryMode.NONE };
		Assert.That(await _Store.OpenAsync(p, plainFile), Is.Null);

		p.HistoryMode = DbHistoryMode.PLAIN;
		await using(SqlHistory? h = await _Store.OpenAsync(p, null))
		{
			Assert.That(h, Is.Not.Null);
			Assert.That(h!.IsEncrypted, Is.False);
			Assert.That(h.ConnectionId, Is.EqualTo(p.Id));
		}

		p.HistoryMode = DbHistoryMode.ENCRYPTED;
		Assert.That(await _Store.OpenAsync(p, plainFile), Is.Null);
		Assert.That(await _Store.OpenAsync(p, null), Is.Null);

		await using(SqlHistory? h = await _Store.OpenAsync(p, secretFile))
		{
			Assert.That(h!.IsEncrypted, Is.True);
			await h.AddAsync(_Entry("SELECT 42"));
		}
		await using(SqlHistory h = await _Store.OpenAsync(p.Id, secretFile.DeriveKey(SqlHistoryStore.KEY_PURPOSE)))
		{
			Assert.That((await h.SearchAsync()).Single().Text, Is.EqualTo("SELECT 42"));
		}
	}


	/// <summary>Tests the identifiers of entries and deleting single entries.</summary>
	[Test]
	public async Task Delete_SingleEntries()
	{
		await using SqlHistory a = await _Store.OpenAsync("a");
		await using SqlHistory b = await _Store.OpenAsync("b");

		await a.AddAsync(_Entry("SELECT 1", 0));
		await a.AddAsync(_Entry("SELECT 2", 1));
		await a.AddAsync(_Entry("SELECT 3", 2));
		await b.AddAsync(_Entry("SELECT 'b'"));

		IReadOnlyList<SqlHistoryEntry> all = await a.SearchAsync();
		Assert.That(all.Select(m => m.Id), Is.All.GreaterThan(0));
		Assert.That(all.Select(m => m.Id), Is.Unique);
		Assert.That(_Entry("x").Id, Is.Zero);

		long other = (await b.SearchAsync()).Single().Id;
		await a.DeleteAsync([all[0].Id, all[2].Id, other, 4711]);

		Assert.That((await a.SearchAsync()).Select(m => m.Text), Is.EqualTo(new[] { "SELECT 2" }));
		Assert.That(await b.SearchAsync(), Has.Count.EqualTo(1));
	}


	/// <summary>Tests that adding entries keeps at most the maximum number of entries per connection.</summary>
	[Test]
	public async Task MaxCount_DeletesOldestEntries()
	{
		await using SqlHistory a = await _Store.OpenAsync("a");
		await using SqlHistory b = await _Store.OpenAsync("b");
		Assert.That(a.MaxCount, Is.EqualTo(SqlHistory.DEFAULT_MAX_COUNT));

		a.MaxCount = 3;
		for(int i = 1; i <= 5; i++)
		{
			await a.AddAsync(_Entry($"SELECT {i}", i));
			await b.AddAsync(_Entry($"SELECT 'b{i}'", i));
		}

		Assert.That((await a.SearchAsync()).Select(m => m.Text), Is.EqualTo(new[] { "SELECT 5", "SELECT 4", "SELECT 3" }));
		Assert.That(await b.SearchAsync(), Has.Count.EqualTo(5));

		a.MaxCount = 0;
		await a.AddAsync(_Entry("SELECT 6", 6));
		Assert.That(await a.SearchAsync(), Has.Count.EqualTo(4));

		a.MaxCount = -1;
		Assert.That(a.MaxCount, Is.Zero);
	}


	/// <summary>Tests adding entries in the background and the Changed event.</summary>
	[Test]
	public async Task Enqueue_RaisesChanged()
	{
		await using SqlHistory h = await _Store.OpenAsync("a");
		int changes = 0;
		h.Changed += (s, e) => Interlocked.Increment(ref changes);

		h.Enqueue(_Entry("SELECT 1", 0));
		h.Enqueue(_Entry("SELECT 2", 1));
		await h.FlushAsync();
		Assert.That((await h.SearchAsync()).Select(m => m.Text), Is.EqualTo(new[] { "SELECT 2", "SELECT 1" }));
		Assert.That(changes, Is.EqualTo(2));

		await h.DeleteAsync([(await h.SearchAsync()).First().Id]);
		Assert.That(changes, Is.EqualTo(3));

		await h.DeleteAsync([]);
		Assert.That(changes, Is.EqualTo(3));

		await h.ClearAsync();
		Assert.That(changes, Is.EqualTo(4));
		Assert.That(await h.SearchAsync(), Is.Empty);
	}


	/// <summary>Tests getting a history without accessing the database.</summary>
	[Test]
	public async Task Open_WithoutDatabase()
	{
		TestProvider p = new() { HistoryMode = DbHistoryMode.NONE };
		Assert.That(_Store.Open(p, null), Is.Null);

		p.HistoryMode = DbHistoryMode.PLAIN;
		await using SqlHistory h = _Store.Open(p, null)!;
		Assert.That(File.Exists(_Store.Path), Is.False);

		await h.AddAsync(_Entry("SELECT 1"));
		Assert.That(File.Exists(_Store.Path), Is.True);
		Assert.That((await h.SearchAsync()).Single().Text, Is.EqualTo("SELECT 1"));
	}
}
