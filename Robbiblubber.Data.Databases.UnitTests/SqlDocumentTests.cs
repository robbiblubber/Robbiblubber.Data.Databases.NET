namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="SqlDocument"/>.</summary>
[TestFixture]
public class SqlDocumentTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Text fragments for random changes.</summary>
	private static readonly string[] _Fragments =
	[
		"SELECT", " ", "'", "\"", "--", "/*", "*/", "\n", "1e+5", "0x1F", "x'", "a", "b1", ";", "(", ")", "<", "=", ".", "?", ":p",
		"@", "$v", "[", "]", "`", "1", "e", "+", "-", "/", "*", "/help ", "BEGIN", "END", "CREATE TRIGGER"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the tokens after random changes are the same as the tokens of the whole text.</summary>
	[Test]
	public void Update_RandomChanges()
	{
		Random random = new(1);
		SqlDocument doc = new(SqliteLanguage.Instance);
		string text = string.Empty;

		for(int i = 0; i < 20000; i++)
		{
			int pos = random.Next(text.Length + 1);
			int op = random.Next(3);

			if((op == 0) || (text.Length < 5))
			{
				text = text.Insert(pos, _Fragments[random.Next(_Fragments.Length)]);
			}
			else
			{
				text = text.Remove(pos, Math.Min(random.Next(1, 6), text.Length - pos));
				if(op == 2) { text = text.Insert(pos, _Fragments[random.Next(_Fragments.Length)]); }
			}
			if(text.Length > 400) { text = text[..200]; }

			doc.Update(text);
			Assert.That(doc.Tokens, Is.EqualTo(SqliteLanguage.Instance.Tokenize(text).ToList()), $"Step {i}: {text}");
		}
	}


	/// <summary>Tests the change returned by an update.</summary>
	[Test]
	public void Update_Change()
	{
		SqlDocument doc = new(SqliteLanguage.Instance, "SELECT a FROM t;\nSELECT b FROM u;");

		Assert.That(doc.Update(doc.Text), Is.Null);

		SqlDocumentChange change = doc.Update("SELECT a FROM t;\nSELECT bc FROM u;")!;
		Assert.That(change.Position, Is.EqualTo(25));
		Assert.That(change.RemovedLength, Is.EqualTo(0));
		Assert.That(change.InsertedLength, Is.EqualTo(1));
		Assert.That(change.Start, Is.LessThanOrEqualTo(24));
		Assert.That(change.End, Is.GreaterThanOrEqualTo(26));
		Assert.That(change.End, Is.LessThan(34));
		Assert.That(change.Map(10), Is.EqualTo(10));
		Assert.That(change.Map(30), Is.EqualTo(31));
	}


	/// <summary>Tests that an unterminated string changes the tokens up to the end.</summary>
	[Test]
	public void Update_UnterminatedString()
	{
		SqlDocument doc = new(SqliteLanguage.Instance, "SELECT 1;\nSELECT 2;\nSELECT 3;");

		SqlDocumentChange change = doc.Update("SELECT '1;\nSELECT 2;\nSELECT 3;")!;
		Assert.That(change.End, Is.EqualTo(doc.Text.Length));
		Assert.That(doc.Tokens[^1].Kind, Is.EqualTo(SqlTokenKind.UNKNOWN));
	}


	/// <summary>Tests the statements and the token index at a position.</summary>
	[Test]
	public void Statements()
	{
		SqlDocument doc = new(SqliteLanguage.Instance, "SELECT 1;\nSELECT 2;");

		Assert.That(doc.HasStatements, Is.False);
		Assert.That(doc.Statements.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 1", "SELECT 2" }));
		Assert.That(doc.HasStatements, Is.True);
		Assert.That(doc.GetStatementAt(3)!.Text, Is.EqualTo("SELECT 1"));
		Assert.That(doc.GetStatementAt(9)!.Text, Is.EqualTo("SELECT 1"));
		Assert.That(doc.GetStatementAt(12)!.Text, Is.EqualTo("SELECT 2"));

		doc.Update("SELECT 1;\nSELECT 2;\nSELECT 3;");
		Assert.That(doc.HasStatements, Is.False);
		Assert.That(doc.Statements, Has.Count.EqualTo(3));

		Assert.That(doc.Tokens[doc.GetTokenIndexAt(2)].Kind, Is.EqualTo(SqlTokenKind.KEYWORD));
		Assert.That(doc.GetTokenIndexAt(doc.Text.Length), Is.EqualTo(doc.Tokens.Count - 1));
		Assert.That(new SqlDocument(SqliteLanguage.Instance).GetTokenIndexAt(0), Is.EqualTo(-1));
	}
}
