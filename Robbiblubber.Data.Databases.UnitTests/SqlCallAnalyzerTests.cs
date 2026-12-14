namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="SqlCallAnalyzer"/> and the function signatures of the languages.</summary>
[TestFixture]
public class SqlCallAnalyzerTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Analyzes a text with the cursor marked by a pipe character.</summary>
	/// <param name="text">Text with a pipe character at the cursor.</param>
	/// <returns>Returns the call, NULL if there is none.</returns>
	private static SqlCallContext? _Analyze(string text)
	{
		int pos = text.IndexOf('|');
		return SqlCallAnalyzer.Analyze(SqliteLanguage.Instance, text.Remove(pos, 1), pos);
	}


	/// <summary>Analyzes a text and describes the call.</summary>
	/// <param name="text">Text with a pipe character at the cursor.</param>
	/// <returns>Returns the string representation of the call, NULL if there is none.</returns>
	private static string? _Call(string text)
	{
		return _Analyze(text)?.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests function calls and their arguments.</summary>
	[Test]
	public void Functions()
	{
		SqlCallContext call = _Analyze("SELECT substr(name, 2, |) FROM customers")!;

		Assert.That(call.Kind, Is.EqualTo(SqlCallKind.FUNCTION));
		Assert.That(call.Name, Is.EqualTo("substr"));
		Assert.That(call.ArgumentIndex, Is.EqualTo(2));
		Assert.That(call.NameStart, Is.EqualTo(7));
		Assert.That(call.OpenIndex, Is.EqualTo(13));
		Assert.That(call.ArgumentStart, Is.EqualTo(22));

		Assert.That(_Call("SELECT substr(|"), Is.EqualTo("FUNCTION substr(#0)"));
		Assert.That(_Call("SELECT substr(name, |"), Is.EqualTo("FUNCTION substr(#1)"));
		Assert.That(_Call("SELECT substr(name, 'a,b', |"), Is.EqualTo("FUNCTION substr(#2)"));
		Assert.That(_Call("SELECT round((a + b|"), Is.EqualTo("FUNCTION round(#0)"));
		Assert.That(_Call("SELECT round(max(a, b), |"), Is.EqualTo("FUNCTION round(#1)"));
		Assert.That(_Call("SELECT round(max(a, |"), Is.EqualTo("FUNCTION max(#1)"));
		Assert.That(_Call("SELECT replace(name, 'a', |"), Is.EqualTo("FUNCTION replace(#2)"));
		Assert.That(_Call("SELECT main.f(a, |"), Is.EqualTo("FUNCTION main.f(#1)"));
		Assert.That(_Call("SELECT date('now|"), Is.EqualTo("FUNCTION date(#0)"));
		Assert.That(_Call("SELECT count(*) FROM t WHERE id IN (SELECT max(|"), Is.EqualTo("FUNCTION max(#0)"));
	}


	/// <summary>Tests positions that are not within a call.</summary>
	[Test]
	public void NoCall()
	{
		Assert.That(_Call("SELECT substr|"), Is.Null);
		Assert.That(_Call("SELECT substr(a, b)|"), Is.Null);
		Assert.That(_Call("SELECT (a + |"), Is.Null);
		Assert.That(_Call("SELECT * FROM t WHERE id IN (|"), Is.Null);
		Assert.That(_Call("SELECT f(a); SELECT |"), Is.Null);
		Assert.That(_Call("INSERT INTO customers (|"), Is.Null);
		Assert.That(_Call("CREATE TABLE t (id INTEGER, |"), Is.Null);
		Assert.That(_Call("CREATE TABLE IF NOT EXISTS t (id INTEGER, |"), Is.Null);
	}


	/// <summary>Tests CAST.</summary>
	[Test]
	public void Cast()
	{
		Assert.That(_Call("SELECT CAST(|"), Is.EqualTo("CAST CAST(#0)"));
		Assert.That(_Call("SELECT cast(a + 1 AS |"), Is.EqualTo("CAST cast(#1)"));
		Assert.That(_Call("SELECT CAST(round(a, |"), Is.EqualTo("FUNCTION round(#1)"));
		Assert.That(_Call("SELECT CAST((SELECT x AS y FROM t) |"), Is.EqualTo("CAST CAST(#0)"));
	}


	/// <summary>Tests the rows of INSERT … VALUES.</summary>
	[Test]
	public void Values()
	{
		Assert.That(_Call("INSERT INTO customers (id, name, \"e mail\") VALUES (1, 'x', |"), Is.EqualTo("VALUES customers(#2) [id, name, e mail]"));
		Assert.That(_Call("INSERT INTO main.customers VALUES (|"), Is.EqualTo("VALUES main.customers(#0)"));
		Assert.That(_Call("INSERT OR REPLACE INTO customers (id) VALUES (1), (2), (|"), Is.EqualTo("VALUES customers(#0) [id]"));
		Assert.That(_Call("INSERT INTO customers (id, name) VALUES (1, lower(|"), Is.EqualTo("FUNCTION lower(#0)"));
		Assert.That(_Call("INSERT INTO customers (id, name) VALUES (1, lower('A'), |"), Is.EqualTo("VALUES customers(#2) [id, name]"));
		Assert.That(_Call("SELECT * FROM (VALUES (1, |"), Is.Null);

		SqlCallContext call = _Analyze("INSERT INTO t VALUES (1, |")!;
		Assert.That(call.NameStart, Is.EqualTo(call.OpenIndex));
		Assert.That(call.Columns, Is.Null);
	}


	/// <summary>Tests the signatures of the SQLite functions.</summary>
	[Test]
	public void Signatures()
	{
		IReadOnlyList<SqlFunctionSignature> substr = SqliteLanguage.Instance.GetSignatures("SUBSTR");

		Assert.That(substr.Select(m => m.ToString()), Is.EqualTo(new[] { "substr(string, start) -> TEXT", "substr(string, start, length) -> TEXT" }));
		Assert.That(substr[0].Description, Does.StartWith("Returns the characters"));
		Assert.That(SqliteLanguage.Instance.GetSignatures("coalesce")[0].Parameters[^1].IsVariadic, Is.True);
		Assert.That(SqliteLanguage.Instance.GetSignatures("nothing"), Is.Empty);

		foreach(string i in SqliteLanguage.Instance.Functions)
		{
			Assert.That(SqliteLanguage.Instance.GetSignatures(i), Is.Not.Empty, i);
		}

		Assert.That(SqlFunctionSignature.Parse("# comment\n\nf(a, b...) | Does it.").Single().ToString(), Is.EqualTo("f(a, b...)"));
		Assert.Throws<FormatException>(() => SqlFunctionSignature.Parse("f a, b"));
	}
}
