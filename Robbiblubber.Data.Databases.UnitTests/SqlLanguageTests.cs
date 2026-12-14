namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="SqlLanguageBase"/> with ANSI SQL (<see cref="AnsiLanguage"/>) and <see cref="SqliteLanguage"/>.</summary>
[TestFixture]
public class SqlLanguageTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>ANSI language.</summary>
	private static readonly ISqlLanguage _Ansi = AnsiLanguage.Instance;

	/// <summary>SQLite language.</summary>
	private static readonly ISqlLanguage _Sqlite = SqliteLanguage.Instance;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kinds of the tokens of a text without white space.</summary>
	/// <param name="language">Language.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns the token kinds.</returns>
	private static SqlTokenKind[] _Kinds(ISqlLanguage language, string text)
	{
		return language.Tokenize(text).Where(m => m.Kind != SqlTokenKind.WHITESPACE).Select(m => m.Kind).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that tokens cover a text without gaps.</summary>
	[Test]
	public void Tokenize_CoversTextWithoutGaps()
	{
		string text = "SELECT a, 'x' FROM t -- c\n/* d */ WHERE b = ?1;\n'open";
		int pos = 0;

		foreach(SqlToken i in _Ansi.Tokenize(text))
		{
			Assert.That(i.Start, Is.EqualTo(pos));
			Assert.That(i.Length, Is.GreaterThan(0));
			pos = i.End;
		}
		Assert.That(pos, Is.EqualTo(text.Length));
	}


	/// <summary>Tests the token kinds of ANSI SQL.</summary>
	[Test]
	public void Tokenize_AnsiKinds()
	{
		SqlTokenKind[] kinds = _Kinds(_Ansi, "SELECT a, 'x''y' FROM \"q\"\"r\" WHERE b = 1.5e3 AND c = :name -- c\n/* d */;");

		Assert.That(kinds, Is.EqualTo(new SqlTokenKind[]
		{
			SqlTokenKind.KEYWORD, SqlTokenKind.IDENTIFIER, SqlTokenKind.OPERATOR, SqlTokenKind.STRING, SqlTokenKind.KEYWORD,
			SqlTokenKind.QUOTED_IDENTIFIER, SqlTokenKind.KEYWORD, SqlTokenKind.IDENTIFIER, SqlTokenKind.OPERATOR, SqlTokenKind.NUMBER,
			SqlTokenKind.KEYWORD, SqlTokenKind.IDENTIFIER, SqlTokenKind.OPERATOR, SqlTokenKind.PARAMETER, SqlTokenKind.COMMENT,
			SqlTokenKind.COMMENT, SqlTokenKind.DELIMITER
		}));
	}


	/// <summary>Tests that an unterminated string becomes an unknown token up to the end.</summary>
	[Test]
	public void Tokenize_UnterminatedString()
	{
		SqlToken last = _Ansi.Tokenize("SELECT 'abc; SELECT 1").Last();

		Assert.That(last.Kind, Is.EqualTo(SqlTokenKind.UNKNOWN));
		Assert.That(last.Start, Is.EqualTo(7));
		Assert.That(last.End, Is.EqualTo(21));
	}


	/// <summary>Tests the SQLite-specific token kinds.</summary>
	[Test]
	public void Tokenize_SqliteKinds()
	{
		SqlTokenKind[] kinds = _Kinds(_Sqlite, "SELECT [a b], `c`, X'0A1B', $p FROM t");

		Assert.That(kinds, Is.EqualTo(new SqlTokenKind[]
		{
			SqlTokenKind.KEYWORD, SqlTokenKind.QUOTED_IDENTIFIER, SqlTokenKind.OPERATOR, SqlTokenKind.QUOTED_IDENTIFIER,
			SqlTokenKind.OPERATOR, SqlTokenKind.BLOB, SqlTokenKind.OPERATOR, SqlTokenKind.PARAMETER, SqlTokenKind.KEYWORD,
			SqlTokenKind.IDENTIFIER
		}));
	}


	/// <summary>Tests splitting with delimiters in strings and comments and empty statements.</summary>
	[Test]
	public void Split_IgnoresDelimitersInStringsAndComments()
	{
		string script = ";; SELECT 'a;b' FROM t; -- x;y\n /* ; */ SELECT 2;;";
		IReadOnlyList<SqlStatement> statements = _Ansi.Split(script);

		Assert.That(statements.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 'a;b' FROM t", "SELECT 2" }));
		Assert.That(script.Substring(statements[1].Start, statements[1].Length), Is.EqualTo("SELECT 2"));
	}


	/// <summary>Tests the last statement without delimiter.</summary>
	[Test]
	public void Split_LastStatementWithoutDelimiter()
	{
		Assert.That(_Ansi.Split("SELECT 1;\nSELECT 2\n").Select(m => m.Text), Is.EqualTo(new[] { "SELECT 1", "SELECT 2" }));
	}


	/// <summary>Tests client commands.</summary>
	[Test]
	public void Split_ClientCommands()
	{
		IReadOnlyList<SqlStatement> statements = _Ansi.Split("/transactions on\n/help it's\nSELECT 1 / 2;\n/* c */ SELECT 3");

		Assert.That(statements.Select(m => m.Kind), Is.EqualTo(new[] { SqlStatementKind.CLIENT_COMMAND, SqlStatementKind.CLIENT_COMMAND,
																	   SqlStatementKind.QUERY, SqlStatementKind.QUERY }));
		Assert.That(statements[0].Text, Is.EqualTo("/transactions on"));
		Assert.That(statements[0].Verb, Is.EqualTo("transactions"));
		Assert.That(statements[1].Verb, Is.EqualTo("help"));
		Assert.That(statements[2].Text, Is.EqualTo("SELECT 1 / 2"));
	}


	/// <summary>Tests the classification of statements.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="kind">Expected kind.</param>
	/// <param name="verb">Expected verb.</param>
	[TestCase("select * from t", SqlStatementKind.QUERY, "SELECT")]
	[TestCase("WITH x AS (SELECT 1) SELECT * FROM x", SqlStatementKind.QUERY, "WITH")]
	[TestCase("WITH x AS (SELECT 1) INSERT INTO t SELECT * FROM x", SqlStatementKind.DML, "WITH")]
	[TestCase("INSERT INTO t VALUES (1)", SqlStatementKind.DML, "INSERT")]
	[TestCase("REPLACE INTO t VALUES (1)", SqlStatementKind.DML, "REPLACE")]
	[TestCase("CREATE TABLE t (a INTEGER)", SqlStatementKind.DDL, "CREATE")]
	[TestCase("DROP INDEX i", SqlStatementKind.DDL, "DROP")]
	[TestCase("COMMIT", SqlStatementKind.TRANSACTION, "COMMIT")]
	[TestCase("PRAGMA table_info(t)", SqlStatementKind.OTHER, "PRAGMA")]
	[TestCase("VACUUM", SqlStatementKind.OTHER, "VACUUM")]
	public void Split_Classifies(string sql, SqlStatementKind kind, string verb)
	{
		SqlStatement statement = _Sqlite.Split(sql).Single();

		Assert.That(statement.Kind, Is.EqualTo(kind));
		Assert.That(statement.Verb, Is.EqualTo(verb));
	}


	/// <summary>Tests that delimiters in an SQLite trigger body do not split.</summary>
	[Test]
	public void Split_SqliteTrigger()
	{
		string trigger = "CREATE TEMP TRIGGER trg AFTER INSERT ON t BEGIN INSERT INTO log VALUES (1); " +
						 "UPDATE t SET a = CASE WHEN 1 THEN 2 ELSE 3 END; END";
		IReadOnlyList<SqlStatement> statements = _Sqlite.Split(trigger + ";\nSELECT 1;");

		Assert.That(statements.Select(m => m.Text), Is.EqualTo(new[] { trigger, "SELECT 1" }));
		Assert.That(statements[0].Kind, Is.EqualTo(SqlStatementKind.DDL));
	}


	/// <summary>Tests that a transaction with BEGIN and END splits normally.</summary>
	[Test]
	public void Split_SqliteTransaction()
	{
		IReadOnlyList<SqlStatement> statements = _Sqlite.Split("BEGIN; INSERT INTO t VALUES (1); END;");

		Assert.That(statements.Select(m => m.Kind), Is.EqualTo(new[] { SqlStatementKind.TRANSACTION, SqlStatementKind.DML, SqlStatementKind.TRANSACTION }));
	}


	/// <summary>Tests finding the statement at a position.</summary>
	[Test]
	public void GetStatementAt()
	{
		string script = "  SELECT 1;\nSELECT 2;";

		Assert.That(_Ansi.GetStatementAt(script, 0), Is.Null);
		Assert.That(_Ansi.GetStatementAt(script, 3)?.Text, Is.EqualTo("SELECT 1"));
		Assert.That(_Ansi.GetStatementAt(script, 11)?.Text, Is.EqualTo("SELECT 1"));
		Assert.That(_Ansi.GetStatementAt(script, 12)?.Text, Is.EqualTo("SELECT 2"));
		Assert.That(_Ansi.GetStatementAt(script, script.Length)?.Text, Is.EqualTo("SELECT 2"));
	}


	/// <summary>Tests quoting identifiers.</summary>
	/// <param name="name">Name.</param>
	/// <param name="expected">Expected result.</param>
	[TestCase("customers", "customers")]
	[TestCase("_x1", "_x1")]
	[TestCase("Order Items", "\"Order Items\"")]
	[TestCase("select", "\"select\"")]
	[TestCase("1st", "\"1st\"")]
	[TestCase("a\"b", "\"a\"\"b\"")]
	[TestCase("", "\"\"")]
	public void QuoteIdentifier(string name, string expected)
	{
		Assert.That(_Ansi.QuoteIdentifier(name), Is.EqualTo(expected));
	}


	/// <summary>Tests quoting qualified names.</summary>
	[Test]
	public void QuoteQualifiedName()
	{
		Assert.That(_Sqlite.QuoteQualifiedName("main", "Order Items"), Is.EqualTo("main.\"Order Items\""));
	}


	/// <summary>Tests formatting literals.</summary>
	[Test]
	public void FormatLiteral()
	{
		Assert.That(_Ansi.FormatLiteral(null), Is.EqualTo("NULL"));
		Assert.That(_Ansi.FormatLiteral(DBNull.Value), Is.EqualTo("NULL"));
		Assert.That(_Ansi.FormatLiteral("O'Brien"), Is.EqualTo("'O''Brien'"));
		Assert.That(_Ansi.FormatLiteral(true), Is.EqualTo("1"));
		Assert.That(_Ansi.FormatLiteral(42), Is.EqualTo("42"));
		Assert.That(_Ansi.FormatLiteral(1.5), Is.EqualTo("1.5"));
		Assert.That(_Ansi.FormatLiteral(-2.25m), Is.EqualTo("-2.25"));
		Assert.That(_Ansi.FormatLiteral(new byte[] { 0x0A, 0x1B }), Is.EqualTo("X'0A1B'"));
		Assert.That(_Ansi.FormatLiteral(new DateTime(2026, 10, 28, 12, 30, 0)), Is.EqualTo("'2026-10-28 12:30:00'"));
		Assert.That(_Ansi.FormatLiteral(new DateOnly(2026, 10, 28)), Is.EqualTo("'2026-10-28'"));
		Assert.That(() => _Ansi.FormatLiteral(double.NaN), Throws.TypeOf<NotSupportedException>());
		Assert.That(() => _Ansi.FormatLiteral(new object()), Throws.TypeOf<NotSupportedException>());
	}


	/// <summary>Tests that tokenizing from a token start gives the same tokens as the whole text from there on.</summary>
	[Test]
	public void Tokenize_FromPosition()
	{
		string text = "SELECT a, 'x' FROM t -- c\n/* d */ WHERE b = 1e+5;";
		List<SqlToken> all = _Sqlite.Tokenize(text).ToList();

		foreach(SqlToken i in all)
		{
			Assert.That(_Sqlite.Tokenize(text, i.Start), Is.EqualTo(all.SkipWhile(m => m.Start < i.Start)));
		}
		Assert.That(_Sqlite.Tokenize(text, text.Length), Is.Empty);
		Assert.That(() => _Sqlite.Tokenize(text, text.Length + 1).ToList(), Throws.TypeOf<ArgumentOutOfRangeException>());
	}


	/// <summary>Tests the data types and functions of the languages.</summary>
	[Test]
	public void DataTypesAndFunctions()
	{
		Assert.That(_Ansi.DataTypes.Contains("varchar"), Is.True);
		Assert.That(_Ansi.Functions.Contains("Count"), Is.True);
		Assert.That(_Sqlite.DataTypes.Contains("TEXT"), Is.True);
		Assert.That(_Sqlite.DataTypes.Contains("SELECT"), Is.False);
		Assert.That(_Sqlite.Functions.Contains("SUBSTR"), Is.True);
		Assert.That(_Sqlite.Functions.Contains("json_extract"), Is.True);
		Assert.That(_Sqlite.Functions.Contains("customers"), Is.False);
	}
}
