namespace Robbiblubber.Data.Databases.UnitTests;

using Microsoft.Data.Sqlite;

using Robbiblubber.Data.Databases.History;



/// <summary>This class tests <see cref="SqlFavorites"/>.</summary>
[TestFixture]
public class SqlFavoritesTests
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
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests adding, listing and filtering favorites.</summary>
	[Test]
	public async Task AddAndList()
	{
		await using SqlFavorites f = await _Store.OpenFavoritesAsync("conn1");

		SqlFavorite a = await f.AddAsync("  SELECT * FROM orders\nWHERE total > 100  ", "Große Bestellungen");
		SqlFavorite b = await f.AddAsync("SELECT 1");
		SqlFavorite c = await f.AddAsync("DELETE FROM log", "  ");

		Assert.That(a.Text, Is.EqualTo("SELECT * FROM orders\nWHERE total > 100"));
		Assert.That(a.Name, Is.EqualTo("Große Bestellungen"));
		Assert.That(c.Name, Is.Null);
		Assert.That(c.DisplayName, Is.EqualTo("DELETE FROM log"));
		Assert.That(new[] { a.Id, b.Id, c.Id }, Is.All.GreaterThan(0));

		IReadOnlyList<SqlFavorite> all = await f.ListAsync();
		Assert.That(all.Select(m => m.DisplayName), Is.EqualTo(new[] { "DELETE FROM log", "Große Bestellungen", "SELECT 1" }));

		Assert.That((await f.ListAsync("GROßE")).Single().Id, Is.EqualTo(a.Id));
		Assert.That((await f.ListAsync("bestellungen")).Single().Id, Is.EqualTo(a.Id));
		Assert.That((await f.ListAsync("total")).Single().Id, Is.EqualTo(a.Id));
		Assert.That(await f.ListAsync("missing"), Is.Empty);

		Assert.Throws<ArgumentException>(() => f.AddAsync(" ").GetAwaiter().GetResult());
	}


	/// <summary>Tests that adding a statement that is already a favorite keeps one favorite and renames it if a name is given.</summary>
	[Test]
	public async Task Add_Existing_Renames()
	{
		await using SqlFavorites f = await _Store.OpenFavoritesAsync("conn1");
		int changes = 0;
		f.Changed += (s, e) => Interlocked.Increment(ref changes);

		SqlFavorite a = await f.AddAsync("SELECT 1");
		SqlFavorite b = await f.AddAsync("SELECT 1 ");
		Assert.That(b.Id, Is.EqualTo(a.Id));
		Assert.That(changes, Is.EqualTo(1));

		SqlFavorite c = await f.AddAsync("SELECT 1", "Eins");
		Assert.That(c.Id, Is.EqualTo(a.Id));
		Assert.That(c.Name, Is.EqualTo("Eins"));
		Assert.That(changes, Is.EqualTo(2));

		SqlFavorite d = await f.AddAsync("SELECT 1");
		Assert.That(d.Name, Is.EqualTo("Eins"));
		Assert.That((await f.ListAsync()).Single().Name, Is.EqualTo("Eins"));
	}


	/// <summary>Tests changing and deleting favorites.</summary>
	[Test]
	public async Task UpdateAndDelete()
	{
		await using SqlFavorites a = await _Store.OpenFavoritesAsync("a");
		await using SqlFavorites b = await _Store.OpenFavoritesAsync("b");
		int changes = 0;
		a.Changed += (s, e) => Interlocked.Increment(ref changes);

		SqlFavorite one = await a.AddAsync("SELECT 1", "Eins");
		SqlFavorite two = await a.AddAsync("SELECT 2");
		SqlFavorite other = await b.AddAsync("SELECT 'b'");

		Assert.That((await a.UpdateAsync(two.Id, "SELECT 2", "Zwei"))!.Name, Is.EqualTo("Zwei"));
		SqlFavorite changed = (await a.UpdateAsync(one.Id, " SELECT 1 + 1 ", null))!;
		Assert.That(changed.Text, Is.EqualTo("SELECT 1 + 1"));
		Assert.That(changed.Time, Is.EqualTo(one.Time));
		Assert.That(await a.UpdateAsync(other.Id, "SELECT 3", "fremd"), Is.Null);
		Assert.That(await a.UpdateAsync(4711, "SELECT 3", "x"), Is.Null);
		Assert.Throws<InvalidOperationException>(() => a.UpdateAsync(one.Id, "SELECT 2", null).GetAwaiter().GetResult());
		Assert.Throws<ArgumentException>(() => a.UpdateAsync(one.Id, " ", null).GetAwaiter().GetResult());
		Assert.That((await a.ListAsync()).Select(m => m.DisplayName), Is.EqualTo(new[] { "SELECT 1 + 1", "Zwei" }));
		Assert.That((await b.ListAsync()).Single().Name, Is.Null);
		Assert.That(changes, Is.EqualTo(4));

		await a.DeleteAsync([one.Id, other.Id, 4711]);
		Assert.That((await a.ListAsync()).Single().Id, Is.EqualTo(two.Id));
		Assert.That(await b.ListAsync(), Has.Count.EqualTo(1));
		Assert.That(changes, Is.EqualTo(5));

		await a.DeleteAsync([]);
		Assert.That(changes, Is.EqualTo(5));
	}


	/// <summary>Tests that clearing the history keeps the favorites and deleting a connection deletes both.</summary>
	[Test]
	public async Task History_And_Favorites_AreSeparate()
	{
		await using SqlHistory h = await _Store.OpenAsync("a");
		await using SqlFavorites f = await _Store.OpenFavoritesAsync("a");

		await h.AddAsync(new SqlHistoryEntry("SELECT 1", DateTimeOffset.Now, TimeSpan.Zero, null, null));
		await f.AddAsync("SELECT 1");

		await h.ClearAsync();
		Assert.That(await h.SearchAsync(), Is.Empty);
		Assert.That(await f.ListAsync(), Has.Count.EqualTo(1));

		await h.AddAsync(new SqlHistoryEntry("SELECT 2", DateTimeOffset.Now, TimeSpan.Zero, null, null));
		await _Store.DeleteAsync("a");
		Assert.That(await h.SearchAsync(), Is.Empty);
		Assert.That(await f.ListAsync(), Is.Empty);
	}


	/// <summary>Tests that encrypted favorites are stored encrypted and need the key.</summary>
	[Test]
	public async Task Encrypted_NeedsKey()
	{
		byte[] key = Enumerable.Range(0, 32).Select(m => (byte) m).ToArray();
		byte[] wrong = Enumerable.Range(1, 32).Select(m => (byte) m).ToArray();

		await using(SqlFavorites f = await _Store.OpenFavoritesAsync("conn1", key))
		{
			Assert.That(f.IsEncrypted, Is.True);
			await f.AddAsync("SELECT secret FROM vault", "Tresor");
		}

		await using(SqliteConnection cn = new(new SqliteConnectionStringBuilder() { DataSource = _Store.Path, Pooling = false }.ConnectionString))
		{
			await cn.OpenAsync();
			await using SqliteCommand cmd = cn.CreateCommand();
			cmd.CommandText = "SELECT typeof(name), typeof(text), encrypted FROM favorites";
			await using SqliteDataReader re = await cmd.ExecuteReaderAsync();

			Assert.That(await re.ReadAsync(), Is.True);
			Assert.That(re.GetString(0), Is.EqualTo("blob"));
			Assert.That(re.GetString(1), Is.EqualTo("blob"));
			Assert.That(re.GetInt64(2), Is.EqualTo(1));
		}

		await using(SqlFavorites f = await _Store.OpenFavoritesAsync("conn1", key))
		{
			SqlFavorite e = (await f.ListAsync("tresor")).Single();
			Assert.That(e.Text, Is.EqualTo("SELECT secret FROM vault"));
		}

		await using(SqlFavorites f = await _Store.OpenFavoritesAsync("conn1", wrong)) { Assert.That(await f.ListAsync(), Is.Empty); }
		await using(SqlFavorites f = await _Store.OpenFavoritesAsync("conn1")) { Assert.That(await f.ListAsync(), Is.Empty); }
	}


	/// <summary>Tests getting favorites according to the connection file.</summary>
	[Test]
	public async Task OpenFavorites_FollowsConnectionFile()
	{
		ConnectionFile plainFile = ConnectionFile.Create(Path.Combine(_Dir, "plain.rqoon"));
		ConnectionFile secretFile = ConnectionFile.Create(Path.Combine(_Dir, "secret.rqoon"));
		secretFile.SetSecret("abc");

		TestProvider p = new() { HistoryMode = DbHistoryMode.NONE };

		await using(SqlFavorites f = _Store.OpenFavorites(p, null)!)
		{
			Assert.That(f.IsEncrypted, Is.False);
			Assert.That(f.ConnectionId, Is.EqualTo(p.Id));
			Assert.That(File.Exists(_Store.Path), Is.False);
		}
		await using(SqlFavorites f = _Store.OpenFavorites(p, plainFile)!) { Assert.That(f.IsEncrypted, Is.False); }

		await using(SqlFavorites f = _Store.OpenFavorites(p, secretFile)!)
		{
			Assert.That(f.IsEncrypted, Is.True);
			await f.AddAsync("SELECT 42");
		}
		await using(SqlFavorites f = await _Store.OpenFavoritesAsync(p.Id, secretFile.DeriveKey(SqlHistoryStore.FAVORITES_KEY_PURPOSE)))
		{
			Assert.That((await f.ListAsync()).Single().Text, Is.EqualTo("SELECT 42"));
		}

		await secretFile.SaveAsync();
		secretFile.Lock();
		Assert.That(_Store.OpenFavorites(p, secretFile), Is.Null);
	}
}
