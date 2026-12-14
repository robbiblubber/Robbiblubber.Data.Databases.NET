namespace Robbiblubber.Data.Databases.UnitTests;

using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class tests the text search of SQL windows: options, the order of the targets, wrapping and backward
///          searches.</summary>
[TestFixture]
public class SqlSearchTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a target with one unit, like a text box.</summary>
	/// <param name="kind">Kind of the target.</param>
	/// <param name="text">Text.</param>
	/// <param name="selection">Selection: start and length, NULL for no current position.</param>
	/// <param name="selected">Receives the selected matches.</param>
	/// <returns>Returns the target.</returns>
	private static _SearchTarget _Text(_SearchTargets kind, string text, (int Start, int Length)? selection, List<string> selected)
	{
		string key = (kind.ToString() + ":" + text);
		return new _SearchTarget(kind, key, 1, _ => text, () => ((selection is { } s) ? (0, s.Start, s.Length) : null),
								 (unit, start, length) => selected.Add(key + "@" + start + "+" + length));
	}


	/// <summary>Creates a target with a unit for every cell, like a table.</summary>
	/// <param name="cells">Cell texts.</param>
	/// <param name="current">Current cell, -1 for none.</param>
	/// <returns>Returns the target.</returns>
	private static _SearchTarget _Cells(string[] cells, int current)
	{
		return new _SearchTarget(_SearchTargets.TABLES, cells, cells.Length, unit => cells[unit],
								 () => ((current < 0) ? null : (current, 0, int.MaxValue)), (unit, start, length) => {});
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the options: upper and lower case, whole words, regular expressions and plain texts with special
	///          characters.</summary>
	[Test]
	public void TextSearch_Options()
	{
		const string TEXT = "SELECT name, Names FROM t WHERE x = 'a.b' -- name";

		Assert.That(new _TextSearch("name", false, false, false)._FindIn(TEXT, 0, false), Is.EqualTo((7, 4)));
		Assert.That(new _TextSearch("NAME", false, false, false)._FindIn(TEXT, 12, false), Is.EqualTo((13, 4)));
		Assert.That(new _TextSearch("NAME", true, false, false)._FindIn(TEXT, 0, false), Is.Null);
		Assert.That(new _TextSearch("Name", true, false, false)._FindIn(TEXT, 0, false), Is.EqualTo((13, 4)));
		Assert.That(new _TextSearch("name", false, true, false)._FindIn(TEXT, 8, false), Is.EqualTo((45, 4)));
		Assert.That(new _TextSearch("a.b", false, false, false)._FindIn(TEXT, 0, false), Is.EqualTo((37, 3)));
		Assert.That(new _TextSearch("a.b", false, false, false)._FindIn("axb", 0, false), Is.Null);
		Assert.That(new _TextSearch(@"n\w+s", false, false, true)._FindIn(TEXT, 0, false), Is.EqualTo((13, 5)));
		Assert.That(new _TextSearch("x|y", false, true, true)._FindIn("xy y", 0, false), Is.EqualTo((3, 1)));

		Assert.That(() => new _TextSearch("(", false, false, true), Throws.InstanceOf<ArgumentException>());
		Assert.That(() => new _TextSearch(string.Empty, false, false, false), Throws.InstanceOf<ArgumentException>());
		Assert.That(new _TextSearch("(", false, false, false)._FindIn("f(x)", 0, false), Is.EqualTo((1, 1)));
	}


	/// <summary>Tests searching a text backwards and skipping empty matches.</summary>
	[Test]
	public void TextSearch_Backward()
	{
		_TextSearch search = new("ab", false, false, false);

		Assert.That(search._FindIn("ab ab ab", 6, true), Is.EqualTo((3, 2)));
		Assert.That(search._FindIn("ab ab ab", 3, true), Is.EqualTo((0, 2)));
		Assert.That(search._FindIn("ab ab ab", 0, true), Is.Null);
		Assert.That(search._FindIn("ab ab ab", int.MaxValue, true), Is.EqualTo((6, 2)));

		_TextSearch empty = new("x*", false, false, true);
		Assert.That(empty._FindIn("abxxc", 0, false), Is.EqualTo((2, 2)));
		Assert.That(empty._FindIn("abc", 0, false), Is.Null);
		Assert.That(empty._FindIn("xabxxc", int.MaxValue, true), Is.EqualTo((3, 2)));
	}


	/// <summary>Tests the order of the targets: a search continues after the selection, then in the next targets, and wraps at the
	///          end.</summary>
	[Test]
	public void TextSearch_Targets()
	{
		List<string> selected = [];
		_TextSearch search = new("id", false, true, false);

		_SearchTarget editor = _Text(_SearchTargets.EDITOR, "SELECT id FROM t WHERE id = 1", (7, 2), selected);
		_SearchTarget output = _Text(_SearchTargets.OUTPUT, "id | name", null, selected);
		_SearchTarget table = _Cells(["1", "Id", "x", "id"], -1);
		List<_SearchTarget> targets = [editor, output, table];

		_SearchMatch? m = search._Find(targets, 0, false);
		Assert.That(m, Is.Not.Null);
		Assert.That((m!._Target, m._Index, m._Length, m._Wrapped), Is.EqualTo((editor, 23, 2, false)));

		m._Target._SelectMatch(m);
		Assert.That(selected, Is.EqualTo(new[] { "EDITOR:SELECT id FROM t WHERE id = 1@23+2" }));

		editor = _Text(_SearchTargets.EDITOR, "SELECT id FROM t WHERE id = 1", (23, 2), selected);
		targets = [editor, output, table];
		m = search._Find(targets, 0, false);
		Assert.That((m!._Target, m._Index, m._Wrapped), Is.EqualTo((output, 0, false)));

		m = search._Find(targets, 2, false);
		Assert.That((m!._Target, m._Unit, m._Wrapped), Is.EqualTo((table, 1, false)));

		table = _Cells(["1", "Id", "x", "id"], 3);
		targets = [editor, output, table];
		m = search._Find(targets, 2, false);
		Assert.That((m!._Target, m._Index, m._Wrapped), Is.EqualTo((editor, 7, true)));

		m = search._Find(targets, 2, true);
		Assert.That((m!._Target, m._Unit, m._Wrapped), Is.EqualTo((table, 1, false)));

		m = search._Find(targets, 0, true);
		Assert.That((m!._Target, m._Index, m._Wrapped), Is.EqualTo((editor, 7, false)));

		editor = _Text(_SearchTargets.EDITOR, "SELECT id FROM t WHERE id = 1", (7, 2), selected);
		targets = [editor, output, table];
		m = search._Find(targets, 0, true);
		Assert.That((m!._Target, m._Unit, m._Wrapped), Is.EqualTo((table, 3, true)));

		m = search._Find(targets, -1, false);
		Assert.That((m!._Target, m._Index, m._Wrapped), Is.EqualTo((editor, 7, false)));

		m = search._Find(targets, -1, true);
		Assert.That((m!._Target, m._Unit, m._Wrapped), Is.EqualTo((table, 3, false)));
	}


	/// <summary>Tests that the only match is found again, that targets without a current position are searched from their
	///          beginning, and that nothing is found in empty targets.</summary>
	[Test]
	public void TextSearch_Wrap()
	{
		List<string> selected = [];
		_TextSearch search = new("x", false, false, false);

		_SearchTarget only = _Text(_SearchTargets.EDITOR, "a x b", (2, 1), selected);
		_SearchMatch? m = search._Find([only], 0, false);
		Assert.That((m!._Index, m._Wrapped), Is.EqualTo((2, true)));

		m = search._Find([only], 0, true);
		Assert.That((m!._Index, m._Wrapped), Is.EqualTo((2, true)));

		_SearchTarget output = _Text(_SearchTargets.OUTPUT, "x and x", null, selected);
		_SearchTarget log = _Text(_SearchTargets.LOG, "y", null, selected);
		m = search._Find([log, output], 1, false);
		Assert.That((m!._Target, m._Index, m._Wrapped), Is.EqualTo((output, 0, false)));

		m = search._Find([log, output], 1, true);
		Assert.That((m!._Target, m._Index, m._Wrapped), Is.EqualTo((output, 6, false)));

		Assert.That(search._Find([], 0, false), Is.Null);
		Assert.That(search._Find([_Cells([], -1)], 0, false), Is.Null);
		Assert.That(search._Find([log], 0, false), Is.Null);
	}


	/// <summary>Tests the replacement of a single match: only a selection that is exactly a match is replaced; regular expressions
	///          can refer to groups, plain replacements are used as they are.</summary>
	[Test]
	public void TextSearch_Replacement()
	{
		_TextSearch search = new("id", false, true, false);
		Assert.That(search._GetReplacement("SELECT id FROM t", 7, 2, "$1"), Is.EqualTo("$1"));
		Assert.That(search._GetReplacement("SELECT id FROM t", 7, 1, "x"), Is.Null);
		Assert.That(search._GetReplacement("SELECT id FROM t", 0, 6, "x"), Is.Null);
		Assert.That(search._GetReplacement("SELECT id FROM t", 7, 0, "x"), Is.Null);
		Assert.That(search._GetReplacement("SELECT idx FROM t", 7, 2, "x"), Is.Null);

		_TextSearch regex = new(@"i(d)", false, false, true);
		Assert.That(regex._GetReplacement("SELECT id FROM t", 7, 2, "$1$1$$"), Is.EqualTo("dd$"));
	}


	/// <summary>Tests replacing all matches: the changed range, the replaced text and the number of matches, in the whole text and
	///          in a part of it.</summary>
	[Test]
	public void TextSearch_ReplaceAll()
	{
		Assert.That(new _TextSearch("a.b", false, false, false)._ReplaceAll("x a.b y a.b", 0, int.MaxValue, "$1"), Is.EqualTo((2, 11, "$1 y $1", 2)));
		Assert.That(new _TextSearch(@"(\w+)@(\w+)", false, false, true)._ReplaceAll("me@host, you@there", 0, 18, "$2:$1"),
					Is.EqualTo((0, 18, "host:me, there:you", 2)));

		_TextSearch search = new("id", false, true, false);
		Assert.That(search._ReplaceAll("id id id", 3, 8, "x"), Is.EqualTo((3, 8, "x x", 2)));
		Assert.That(search._ReplaceAll("id id id", 0, 4, "x"), Is.EqualTo((0, 2, "x", 1)));
		Assert.That(search._ReplaceAll("idx", 0, 3, "x"), Is.Null);
		Assert.That(new _TextSearch("x*", false, false, true)._ReplaceAll("axxb", 0, 4, "-"), Is.EqualTo((1, 3, "-", 1)));
	}


	/// <summary>Tests that a regular expression that takes too long is cancelled.</summary>
	[Test]
	public void TextSearch_Timeout()
	{
		_TextSearch search = new("(a+)+$", false, false, true);
		string text = (new string('a', 40) + "!");

		Assert.That(() => search._FindIn(text, 0, false), Throws.InstanceOf<RegexMatchTimeoutException>());
	}
}
