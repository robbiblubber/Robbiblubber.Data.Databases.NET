namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;
using System.Runtime.CompilerServices;



/// <summary>This class tests <see cref="SqlResultSet"/>, <see cref="SqlRun"/> and <see cref="TextResultWriter"/>.</summary>
[TestFixture]
public class SqlResultTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Query statement.</summary>
	private static readonly SqlStatement _Query = new("SELECT id, name FROM t", 0, 22, SqlStatementKind.QUERY, "SELECT");

	/// <summary>Insert statement.</summary>
	private static readonly SqlStatement _Insert = new("INSERT INTO t VALUES (1)", 0, 24, SqlStatementKind.DML, "INSERT");

	/// <summary>Columns.</summary>
	private static readonly SqlColumn[] _Columns = [new(0, "id", "INTEGER", typeof(long)), new(1, "name", "TEXT", typeof(string))];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an asynchronous sequence.</summary>
	/// <typeparam name="T">Item type.</typeparam>
	/// <param name="items">Items.</param>
	/// <param name="error">Exception thrown after the items, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the sequence.</returns>
	private static async IAsyncEnumerable<T> _Async<T>(IEnumerable<T> items, Exception? error = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		foreach(T i in items)
		{
			await Task.Yield();
			yield return i;
		}
		if(error is not null) { throw error; }
	}


	/// <summary>Creates rows.</summary>
	/// <param name="count">Number of rows.</param>
	/// <returns>Returns the rows.</returns>
	private static IEnumerable<object?[]> _Rows(int count)
	{
		return Enumerable.Range(1, count).Select(m => new object?[] { (long) m, "n" + m.ToString(CultureInfo.InvariantCulture) });
	}


	/// <summary>Writes results to a string.</summary>
	/// <param name="results">Results.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the lines.</returns>
	private static async Task<string[]> _WriteAsync(IEnumerable<SqlResult> results, TextResultOptions? options = null)
	{
		StringWriter w = new();
		await new TextResultWriter(w, options ?? new TextResultOptions() { ShowElapsed = false, Culture = CultureInfo.InvariantCulture }).WriteAsync(_Async(results));

		return w.ToString().Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that rows can be enumerated once.</summary>
	[Test]
	public async Task ResultSet_EnumeratesOnce()
	{
		SqlResultSet rs = new(_Query, _Columns, _Async(_Rows(3)));
		int n = 0;

		await foreach(object?[] _ in rs.Rows) { n++; }

		Assert.That(n, Is.EqualTo(3));
		Assert.That(rs.RowCount, Is.EqualTo(3));
		Assert.That(rs.HasMoreRows, Is.False);
		await Assert.ThrowsAsync<InvalidOperationException>(async () => { await foreach(object?[] _ in rs.Rows) {} });
	}


	/// <summary>Tests the maximum number of rows of a result set.</summary>
	[Test]
	public async Task ResultSet_MaxRows()
	{
		SqlResultSet rs = new(_Query, _Columns, _Async(_Rows(5)), 3);
		List<object?[]> rows = new();

		await foreach(object?[] i in rs.Rows) { rows.Add(i); }

		Assert.That(rows, Has.Count.EqualTo(3));
		Assert.That(rs.HasMoreRows, Is.True);
	}


	/// <summary>Tests collecting a run.</summary>
	[Test]
	public async Task Run_CollectsResults()
	{
		SqlRun run = new("script");
		int changed = 0;
		run.Changed += (_, _) => Interlocked.Increment(ref changed);

		SqlResult[] results = [new SqlStatementStarted(_Query, DateTimeOffset.Now), new SqlResultSet(_Query, _Columns, _Async(_Rows(2))),
							   new SqlError(_Query, new InvalidOperationException("x")), new SqlStatementFinished(_Query, TimeSpan.Zero, false)];
		await run.CollectAsync(_Async(results));

		Assert.That(run.IsCompleted, Is.True);
		Assert.That(run.IsCancelled, Is.False);
		Assert.That(run.Results, Has.Count.EqualTo(4));
		Assert.That(run.Tables.Single().Rows, Has.Count.EqualTo(2));
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(changed, Is.EqualTo(5));
		await Assert.ThrowsAsync<InvalidOperationException>(() => run.CollectAsync(_Async(results)));
	}


	/// <summary>Tests that exceptions of the stream are collected as errors.</summary>
	[Test]
	public async Task Run_CollectsExceptions()
	{
		SqlRun run = new("script");

		await run.CollectAsync(_Async(new SqlResult[] { new SqlStatementStarted(_Query, DateTimeOffset.Now) }, new InvalidOperationException("broken")));

		Assert.That(run.IsCompleted, Is.True);
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Is.EqualTo("broken"));
	}


	/// <summary>Tests writing a table.</summary>
	[Test]
	public async Task Writer_WritesTable()
	{
		string[] lines = await _WriteAsync([new SqlResultSet(_Query, _Columns, _Async(new[] { new object?[] { 1L, "a" }, new object?[] { 100L, null } }))]);

		Assert.That(lines[0], Is.EqualTo("id  | name"));
		Assert.That(lines[1], Is.EqualTo("----+-----"));
		Assert.That(lines[2], Is.EqualTo("  1 | a"));
		Assert.That(lines[3], Is.EqualTo("100 | NULL"));
		Assert.That(lines[4], Does.Contain("2"));
	}


	/// <summary>Tests multi-line and cut cells.</summary>
	[Test]
	public async Task Writer_MultiLineAndCut()
	{
		TextResultOptions options = new() { ShowElapsed = false, MaxColumnWidth = 5, Culture = CultureInfo.InvariantCulture };
		string[] lines = await _WriteAsync([new SqlTable(_Query, _Columns, [new object?[] { 1L, "ab\ncdefghij" }], false)], options);

		Assert.That(lines[2], Is.EqualTo(" 1 | ab"));
		Assert.That(lines[3], Is.EqualTo("   | cdef…"));
	}


	/// <summary>Tests that streamed widths are taken from the first rows and that later, wider values grow their column instead of
	///          being cut, up to the maximum column width.</summary>
	[Test]
	public async Task Writer_StreamWidthsFromFirstRows()
	{
		TextResultOptions options = new() { ShowElapsed = false, WidthRows = 1, MaxColumnWidth = 8, Culture = CultureInfo.InvariantCulture };
		string[] lines = await _WriteAsync([new SqlResultSet(_Query, _Columns, _Async(new[] { new object?[] { 1L, "a" }, new object?[] { 2L, "abcdef" },
																						 new object?[] { 1000L, "b" }, new object?[] { 4L, "abcdefghijk" } }))], options);

		Assert.That(lines[2], Is.EqualTo(" 1 | a"));
		Assert.That(lines[3], Is.EqualTo(" 2 | abcdef"));
		Assert.That(lines[4], Is.EqualTo("1000 | b"));
		Assert.That(lines[5], Is.EqualTo("   4 | abcdefg…"));
		Assert.That(lines[6], Is.EqualTo("(4 rows)"));
	}


	/// <summary>Tests writing row counts, messages and errors.</summary>
	[Test]
	public async Task Writer_WritesSentences()
	{
		string[] lines = await _WriteAsync([new SqlRowsAffected(_Insert, 3), new SqlRowsAffected(_Insert, -1),
											new SqlMessage(null, SqlMessageSeverity.INFO, "info"), new SqlError(_Insert, new Exception("kaputt"), 4)]);

		Assert.That(lines[0], Does.Contain("3"));
		Assert.That(lines[1], Is.Not.Empty);
		Assert.That(lines[2], Is.EqualTo("info"));
		Assert.That(lines[3], Does.Contain("kaputt").And.Contain("5"));
	}


	/// <summary>Tests plans: the tree as indented text, values of the steps, writing a plan.</summary>
	[Test]
	public async Task Plan_Text()
	{
		SqlPlan plan = new(_Insert, [new SqlPlanNode("SCAN a", [new SqlPlanNode("USE INDEX i", properties: [new("Cost", 2), new("Rows", null)])]), new SqlPlanNode("SORT")]);

		Assert.That(plan.Nodes, Has.Count.EqualTo(2));
		Assert.That(plan.Nodes[0].Children.Single().GetDisplayText(), Is.EqualTo("USE INDEX i (Cost: 2, Rows: NULL)"));
		Assert.That(plan.ToText().Replace("\r\n", "\n"), Is.EqualTo("SCAN a\n  USE INDEX i (Cost: 2, Rows: NULL)\nSORT\n"));
		Assert.That(new SqlPlan(null, []).ToText(), Is.Empty);

		string[] lines = await _WriteAsync([plan, new SqlRowsAffected(_Insert, 3)]);
		Assert.That(lines.Take(3), Is.EqualTo(new[] { "SCAN a", "  USE INDEX i (Cost: 2, Rows: NULL)", "SORT" }));
		Assert.That(lines[3], Does.Contain("3"));
	}


	/// <summary>Tests that collected tables take their column widths from all rows.</summary>
	[Test]
	public async Task Writer_TableWidthsFromAllRows()
	{
		TextResultOptions options = new() { ShowElapsed = false, WidthRows = 1, Culture = CultureInfo.InvariantCulture };
		string[] lines = await _WriteAsync([new SqlTable(_Query, _Columns, _Rows(1500).ToList(), false)], options);

		Assert.That(lines[1501], Is.EqualTo("1500 | n1500"));
		Assert.That(lines, Has.None.Contain("…"));
	}


	/// <summary>Tests that values are not cut without a maximum column width.</summary>
	[Test]
	public async Task Writer_NoMaxColumnWidth()
	{
		string text = new('x', 500);
		TextResultOptions options = new() { ShowElapsed = false, MaxColumnWidth = 0, Culture = CultureInfo.InvariantCulture };
		string[] lines = await _WriteAsync([new SqlTable(_Query, _Columns, [new object?[] { 1L, text }], false)], options);

		Assert.That(lines[2], Is.EqualTo(" 1 | " + text));
	}


	/// <summary>Tests tables without vertical column separators.</summary>
	[Test]
	public async Task Writer_NoColumnSeparators()
	{
		TextResultOptions options = new() { ShowElapsed = false, ColumnSeparators = false, Culture = CultureInfo.InvariantCulture };
		string[] lines = await _WriteAsync([new SqlTable(_Query, _Columns, [new object?[] { 1L, "a" }], false)], options);

		Assert.That(lines[0], Is.EqualTo("id  name"));
		Assert.That(lines[1], Is.EqualTo("--  ----"));
		Assert.That(lines[2], Is.EqualTo(" 1  a"));
	}


	/// <summary>Tests tables without column names.</summary>
	[Test]
	public async Task Writer_NoColumnNames()
	{
		TextResultOptions options = new() { ShowElapsed = false, ColumnNames = false, Culture = CultureInfo.InvariantCulture };
		string[] lines = await _WriteAsync([new SqlTable(_Query, _Columns, [new object?[] { 1L, "a" }, new object?[] { 22L, "bcd" }], false)], options);

		Assert.That(lines[0], Is.EqualTo(" 1 | a"));
		Assert.That(lines[1], Is.EqualTo("22 | bcd"));
		Assert.That(lines, Has.None.Contain("id"));
		Assert.That(lines, Has.None.Contain("--"));
	}


	/// <summary>Tests echoing statements and elapsed times.</summary>
	[Test]
	public async Task Writer_EchoAndElapsed()
	{
		TextResultOptions options = new() { EchoStatements = true, ShowElapsed = true, Culture = CultureInfo.InvariantCulture };
		string[] lines = await _WriteAsync([new SqlStatementStarted(_Insert, DateTimeOffset.Now), new SqlStatementFinished(_Insert, TimeSpan.FromMilliseconds(1500), true)], options);

		Assert.That(lines[0], Is.EqualTo(_Insert.Text));
		Assert.That(lines, Does.Contain("(1.500 s)"));
	}


	/// <summary>Tests that streamed result sets cannot be written synchronously.</summary>
	[Test]
	public void Writer_Write_RejectsStreams()
	{
		TextResultWriter w = new(new StringWriter());

		Assert.Throws<NotSupportedException>(() => w.Write([new SqlResultSet(_Query, _Columns, _Async(_Rows(1)))]));
		Assert.DoesNotThrow(() => w.Write([new SqlTable(_Query, _Columns, _Rows(1).ToList(), false)]));
	}
}
