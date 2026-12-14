namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.History;



/// <summary>This class tests <see cref="SqlRecall"/>.</summary>
[TestFixture]
public class SqlRecallTests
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
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a history entry.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="minutes">Minutes after a fixed time.</param>
	/// <param name="error">Error message.</param>
	/// <returns>Returns the entry.</returns>
	private static SqlHistoryEntry _Entry(string text, int minutes = 0, string? error = null)
	{
		return new(text, new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero).AddMinutes(minutes), TimeSpan.FromMilliseconds(5), null, error);
	}


	/// <summary>Creates favorites in the store.</summary>
	/// <param name="favorites">Statements and names.</param>
	/// <returns>Returns the favorites.</returns>
	private async Task<IReadOnlyList<SqlFavorite>> _FavoritesAsync(params (string Text, string? Name)[] favorites)
	{
		await using SqlFavorites f = await _Store.OpenFavoritesAsync("conn1");
		foreach((string text, string? name) in favorites) { await f.AddAsync(text, name); }
		return await f.ListAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the characters of the pattern must occur in order, ignoring case and whitespace.</summary>
	[Test]
	public void Score_Matches_InOrder()
	{
		Assert.That(SqlRecall.Score("sel", "SELECT * FROM t"), Is.Not.Null);
		Assert.That(SqlRecall.Score("sft", "SELECT * FROM t"), Is.Not.Null);
		Assert.That(SqlRecall.Score("select from", "SELECT * FROM t"), Is.Not.Null);
		Assert.That(SqlRecall.Score("tfs", "SELECT * FROM t"), Is.Null);
		Assert.That(SqlRecall.Score("selectx", "SELECT"), Is.Null);
		Assert.That(SqlRecall.Score(null, "SELECT"), Is.EqualTo(0));
		Assert.That(SqlRecall.Score("   ", "SELECT"), Is.EqualTo(0));
	}


	/// <summary>Tests that matches at the start, at word starts and consecutive characters score higher.</summary>
	[Test]
	public void Score_Prefers_Starts_And_Runs()
	{
		Assert.That(SqlRecall.Score("sel", "SELECT x FROM t"), Is.GreaterThan(SqlRecall.Score("sel", "UPDATE t SET x = (SELECT 1)")!.Value));
		Assert.That(SqlRecall.Score("cust", "SELECT * FROM customers"), Is.GreaterThan(SqlRecall.Score("cust", "SELECT c, u, s, t FROM x")!.Value));
		Assert.That(SqlRecall.Score("oi", "SELECT order_id FROM o"), Is.GreaterThan(SqlRecall.Score("oi", "SELECT xoxi FROM t")!.Value));
		Assert.That(SqlRecall.Score("sfc", "SELECT * FROM customers"), Is.GreaterThan(SqlRecall.Score("sfc", "SELECT * FROM xyzcustomers")!.Value));
	}


	/// <summary>Tests that long texts are scored without excessive cost.</summary>
	[Test]
	public void Score_LongText()
	{
		string text = string.Concat(Enumerable.Repeat("SELECT a, b, c FROM table_x WHERE y = 1;\n", 500));
		Assert.That(SqlRecall.Score("select a b c from table_x where y", text), Is.Not.Null);
		Assert.That(SqlRecall.Score("zzz", text), Is.Null);
	}


	/// <summary>Tests that favorites come first, history is deduplicated and statements that are favorites are not repeated.</summary>
	[Test]
	public async Task Find_Groups_And_Deduplicates()
	{
		IReadOnlyList<SqlFavorite> favs = await _FavoritesAsync(("SELECT * FROM orders", "Orders"), ("DELETE FROM log", null));
		SqlHistoryEntry[] history = [_Entry("SELECT * FROM orders", 1), _Entry("SELECT * FROM items", 2), _Entry("SELECT * FROM items ", 5, "failed"),
									 _Entry("SELECT * FROM other", 3), _Entry("UPDATE x SET y = 1", 4)];

		IReadOnlyList<SqlRecallEntry> found = SqlRecall.Find("sel from", favs, history);

		Assert.That(found.Select(m => m.Kind), Is.EqualTo(new[] { SqlRecallKind.FAVORITE, SqlRecallKind.HISTORY, SqlRecallKind.HISTORY }));
		Assert.That(found[0].Name, Is.EqualTo("Orders"));
		Assert.That(found.Where(m => (m.Kind == SqlRecallKind.HISTORY)).Select(m => m.Text), Is.EquivalentTo(new[] { "SELECT * FROM items", "SELECT * FROM other" }));

		SqlRecallEntry items = found.Single(m => (m.Text == "SELECT * FROM items"));
		Assert.That(items.Time.Minute, Is.EqualTo(5));
		Assert.That(items.Error, Is.EqualTo("failed"));
	}


	/// <summary>Tests that history entries with the same score are listed newest first.</summary>
	[Test]
	public void Find_SameScore_NewestFirst()
	{
		IReadOnlyList<SqlRecallEntry> found = SqlRecall.Find("sel", [], [_Entry("SELECT 1", 1), _Entry("SELECT 3", 3), _Entry("SELECT 2", 2)]);

		Assert.That(found.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 3", "SELECT 2", "SELECT 1" }));
	}


	/// <summary>Tests that a clearly better statement of the history comes before a weak favorite, and a favorite before a similar
	///          statement of the history.</summary>
	[Test]
	public async Task Find_RanksByMatch()
	{
		IReadOnlyList<SqlFavorite> favs = await _FavoritesAsync(("INSERT INTO notes VALUES (1)", null), ("SELECT 2", null));
		SqlHistoryEntry[] history = [_Entry("SELECT 1", 1), _Entry("SELECT 1 SELECT * FROM customers", 2)];

		IReadOnlyList<SqlRecallEntry> found = SqlRecall.Find("sel1", favs, history);
		Assert.That(found[0].Text, Is.EqualTo("SELECT 1"));
		Assert.That(found.Last().Text, Is.EqualTo("INSERT INTO notes VALUES (1)"));

		found = SqlRecall.Find("sel", favs, history);
		Assert.That(found[0].Text, Is.EqualTo("SELECT 2"));
		Assert.That(found[0].Kind, Is.EqualTo(SqlRecallKind.FAVORITE));
	}


	/// <summary>Tests that favorites match by name.</summary>
	[Test]
	public async Task Find_MatchesFavoriteName()
	{
		IReadOnlyList<SqlFavorite> favs = await _FavoritesAsync(("SELECT 1 FROM dual", "Monthly Report"), ("SELECT 2", null));

		IReadOnlyList<SqlRecallEntry> found = SqlRecall.Find("monrep", favs, []);

		Assert.That(found, Has.Count.EqualTo(1));
		Assert.That(found[0].Name, Is.EqualTo("Monthly Report"));
	}


	/// <summary>Tests the empty pattern and the maximum count.</summary>
	[Test]
	public async Task Find_EmptyPattern_And_MaxCount()
	{
		IReadOnlyList<SqlFavorite> favs = await _FavoritesAsync(("SELECT a", "A"), ("SELECT b", "B"));
		SqlHistoryEntry[] history = Enumerable.Range(0, 100).Select(m => _Entry("SELECT " + m, m)).ToArray();

		IReadOnlyList<SqlRecallEntry> found = SqlRecall.Find(null, favs, history);
		Assert.That(found, Has.Count.EqualTo(SqlRecall.DEFAULT_MAX_COUNT));
		Assert.That(found.Take(2).Select(m => m.Name), Is.EqualTo(new[] { "A", "B" }));
		Assert.That(found[2].Text, Is.EqualTo("SELECT 99"));

		Assert.That(SqlRecall.Find("", favs, history, 1).Single().Name, Is.EqualTo("A"));
		Assert.That(SqlRecall.Find("", favs, history, 0), Is.Empty);
	}
}
