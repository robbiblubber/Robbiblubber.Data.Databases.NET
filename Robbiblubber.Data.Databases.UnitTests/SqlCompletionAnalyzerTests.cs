namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="SqlCompletionAnalyzer"/>.</summary>
[TestFixture]
public class SqlCompletionAnalyzerTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Analyzes a text with the cursor marked by a pipe character.</summary>
	/// <param name="text">Text with a pipe character at the cursor.</param>
	/// <returns>Returns the context.</returns>
	private static SqlCompletionContext _Analyze(string text)
	{
		int pos = text.IndexOf('|');
		return SqlCompletionAnalyzer.Analyze(SqliteLanguage.Instance, text.Remove(pos, 1), pos);
	}


	/// <summary>Gets the names of the tables in scope.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns the reference names.</returns>
	private static string[] _Tables(SqlCompletionContext context)
	{
		return context.Tables.Select(m => m.ReferenceName + (m.IsOuter ? "*" : string.Empty)).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a statement start offers statement keywords.</summary>
	[Test]
	public void StatementStart()
	{
		SqlCompletionContext ctx = _Analyze("SEL|");

		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.KEYWORDS));
		Assert.That(ctx.Prefix, Is.EqualTo("SEL"));
		Assert.That(ctx.ReplaceStart, Is.EqualTo(0));
		Assert.That(ctx.ReplaceLength, Is.EqualTo(3));
		Assert.That(ctx.Keywords, Does.Contain("SELECT").And.Contain("INSERT INTO"));

		ctx = _Analyze("SELECT 1; |");
		Assert.That(ctx.Keywords, Does.Contain("SELECT"));
	}


	/// <summary>Tests that nothing is offered in strings and comments.</summary>
	[Test]
	public void StringsAndComments()
	{
		Assert.That(_Analyze("SELECT 'abc|' FROM kunden").IsEmpty, Is.True);
		Assert.That(_Analyze("SELECT a -- comm|").IsEmpty, Is.True);
		Assert.That(_Analyze("SELECT a /* x| */").IsEmpty, Is.True);
		Assert.That(_Analyze("SELECT a /* x */ |").IsEmpty, Is.False);
	}


	/// <summary>Tests the select list with tables that follow the cursor.</summary>
	[Test]
	public void SelectList()
	{
		SqlCompletionContext ctx = _Analyze("SELECT a, | FROM kunden k JOIN bestellungen b ON b.kunde_id = k.id");

		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True);
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.ALIASES), Is.True);
		Assert.That(_Tables(ctx), Is.EqualTo(new[] { "k", "b" }));
		Assert.That(ctx.Keywords, Does.Contain("CASE"));

		Assert.That(_Analyze("SELECT |").Keywords, Does.Contain("DISTINCT"));
	}


	/// <summary>Tests columns after a qualifier.</summary>
	[Test]
	public void Qualifier()
	{
		SqlCompletionContext ctx = _Analyze("SELECT k.na| FROM kunden k");

		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(ctx.Prefix, Is.EqualTo("na"));
		Assert.That(ctx.ReplaceStart, Is.EqualTo(9));
		Assert.That(ctx.ReplaceLength, Is.EqualTo(2));
		Assert.That(ctx.Qualifier, Is.EqualTo(new[] { "k" }));
		Assert.That(ctx.QualifierTable!.Name, Is.EqualTo("kunden"));
	}


	/// <summary>Tests objects after FROM, JOIN, INTO and a schema qualifier.</summary>
	[Test]
	public void Objects()
	{
		SqlCompletionKinds objects = SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS;

		Assert.That(_Analyze("SELECT * FROM ku|").Kinds, Is.EqualTo(objects));
		Assert.That(_Analyze("SELECT * FROM kunden k JOIN |").Kinds, Is.EqualTo(objects));
		Assert.That(_Analyze("INSERT INTO |").Kinds, Is.EqualTo(objects));
		Assert.That(_Analyze("DELETE FROM |").Kinds, Is.EqualTo(objects));

		SqlCompletionContext ctx = _Analyze("SELECT * FROM main.|");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS));
		Assert.That(ctx.Qualifier, Is.EqualTo(new[] { "main" }));
	}


	/// <summary>Tests keywords after a table.</summary>
	[Test]
	public void AfterTable()
	{
		SqlCompletionContext ctx = _Analyze("SELECT * FROM kunden k |");

		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.KEYWORDS));
		Assert.That(ctx.Keywords, Does.Contain("WHERE").And.Contain("LEFT JOIN").And.Contain("ORDER BY"));
		Assert.That(_Analyze("SELECT * FROM kunden k JOIN bestellungen b |").Keywords, Does.Contain("ON").And.Contain("USING"));
		Assert.That(_Analyze("SELECT * FROM kunden k LEFT |").Keywords, Is.EqualTo(new[] { "JOIN", "OUTER JOIN" }));
	}


	/// <summary>Tests the position right after JOIN, where a join with its condition can be suggested.</summary>
	[Test]
	public void JoinTarget()
	{
		Assert.That(_Analyze("SELECT * FROM kunden k JOIN |").IsJoinTarget, Is.True);
		Assert.That(_Analyze("SELECT * FROM kunden k LEFT OUTER JOIN |").IsJoinTarget, Is.True);
		Assert.That(_Analyze("SELECT * FROM kunden k JOIN be|").IsJoinTarget, Is.True);
		Assert.That(_Analyze("SELECT * FROM kunden k CROSS JOIN |").IsJoinTarget, Is.False);
		Assert.That(_Analyze("SELECT * FROM kunden k NATURAL JOIN |").IsJoinTarget, Is.False);
		Assert.That(_Analyze("SELECT * FROM kunden k NATURAL LEFT JOIN |").IsJoinTarget, Is.False);
		Assert.That(_Analyze("SELECT * FROM |").IsJoinTarget, Is.False);
		Assert.That(_Analyze("SELECT * FROM kunden k, |").IsJoinTarget, Is.False);
		Assert.That(_Analyze("SELECT * FROM kunden k JOIN bestellungen b ON |").IsJoinTarget, Is.False);
	}


	/// <summary>Tests join conditions.</summary>
	[Test]
	public void JoinCondition()
	{
		SqlCompletionContext ctx = _Analyze("SELECT * FROM kunden k JOIN bestellungen b ON |");

		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.JOINS), Is.True);
		Assert.That(ctx.JoinTable!.ReferenceName, Is.EqualTo("b"));

		ctx = _Analyze("SELECT * FROM kunden k JOIN bestellungen b ON b.kunde_id = k.id |");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.KEYWORDS));
		Assert.That(ctx.Keywords, Does.Contain("AND").And.Contain("WHERE"));

		Assert.That(_Analyze("SELECT * FROM kunden k JOIN bestellungen b USING (|)").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
	}


	/// <summary>Tests expressions and the keywords after operands.</summary>
	[Test]
	public void Expressions()
	{
		Assert.That(_Analyze("SELECT * FROM kunden WHERE |").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(_Analyze("SELECT * FROM kunden WHERE name |").Keywords, Does.Contain("LIKE").And.Contain("IS NOT NULL"));
		Assert.That(_Analyze("SELECT * FROM kunden WHERE name = 'x' |").Keywords, Does.Contain("AND").And.Contain("ORDER BY"));
		Assert.That(_Analyze("SELECT * FROM kunden WHERE name IS |").Keywords, Does.Contain("NOT NULL"));
		Assert.That(_Analyze("SELECT * FROM kunden WHERE name LIKE 'a%' AND |").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(_Analyze("SELECT * FROM kunden GROUP |").Keywords, Is.EqualTo(new[] { "BY" }));
		Assert.That(_Analyze("SELECT * FROM kunden ORDER BY name |").Keywords, Does.Contain("DESC"));
		Assert.That(_Analyze("SELECT CASE WHEN a = 1 |").Keywords, Does.Contain("THEN"));
		Assert.That(_Analyze("SELECT count(|) FROM kunden").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(_Analyze("SELECT * FROM kunden WHERE id IN (|)").Keywords, Does.Contain("SELECT"));
	}


	/// <summary>Tests data types after CAST.</summary>
	[Test]
	public void Cast()
	{
		Assert.That(_Analyze("SELECT CAST(x AS |) FROM kunden").Kinds, Is.EqualTo(SqlCompletionKinds.DATA_TYPES));
	}


	/// <summary>Tests subqueries and outer tables.</summary>
	[Test]
	public void Subqueries()
	{
		Assert.That(_Tables(_Analyze("SELECT * FROM kunden WHERE id IN (SELECT | FROM bestellungen)")), Is.EqualTo(new[] { "bestellungen", "kunden*" }));

		SqlCompletionContext ctx = _Analyze("SELECT k.name, (SELECT count(*) FROM bestellungen b WHERE b.kunde_id = k.|) FROM kunden k");
		Assert.That(ctx.QualifierTable!.Name, Is.EqualTo("kunden"));
		Assert.That(ctx.QualifierTable.IsOuter, Is.True);

		ctx = _Analyze("SELECT s.| FROM (SELECT id, name n, k.* FROM kunden k) s");
		Assert.That(ctx.QualifierTable!.Source, Is.EqualTo(SqlTableSource.SUBQUERY));
		Assert.That(ctx.QualifierTable.Columns, Is.EqualTo(new[] { "id", "n" }));
		Assert.That(ctx.QualifierTable.StarTables.Single().Name, Is.EqualTo("kunden"));

		Assert.That(_Tables(_Analyze("SELECT a FROM t UNION SELECT | FROM u")), Is.EqualTo(new[] { "u" }));
	}


	/// <summary>Tests common table expressions.</summary>
	[Test]
	public void CommonTables()
	{
		SqlCompletionContext ctx = _Analyze("WITH x AS (SELECT id, name AS n FROM kunden) SELECT x.| FROM x");

		Assert.That(ctx.QualifierTable!.Source, Is.EqualTo(SqlTableSource.CTE));
		Assert.That(ctx.QualifierTable.Columns, Is.EqualTo(new[] { "id", "n" }));
		Assert.That(ctx.CommonTables.Select(m => m.Name), Is.EqualTo(new[] { "x" }));

		ctx = _Analyze("WITH x(a, b) AS (SELECT id, name FROM kunden) SELECT | FROM x");
		Assert.That(ctx.Tables.Single().Columns, Is.EqualTo(new[] { "a", "b" }));
	}


	/// <summary>Tests column lists of INSERT, UPDATE and CREATE INDEX.</summary>
	[Test]
	public void ColumnLists()
	{
		SqlCompletionContext ctx = _Analyze("INSERT INTO kunden (id, |)");

		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(ctx.ExcludedColumns, Is.EquivalentTo(new[] { "id" }));
		Assert.That(_Tables(ctx), Is.EqualTo(new[] { "kunden" }));

		ctx = _Analyze("INSERT INTO kunden (id, name) VALUES (|)");
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.False);
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True);

		Assert.That(_Analyze("UPDATE kunden SET |").Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_Analyze("UPDATE kunden SET name = 'a', |").Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_Analyze("UPDATE kunden SET name = |").Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True);
		Assert.That(_Analyze("CREATE INDEX ix ON kunden (|)").Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_Analyze("ALTER TABLE kunden DROP COLUMN |").Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
	}


	/// <summary>Tests DDL statements.</summary>
	[Test]
	public void Ddl()
	{
		Assert.That(_Analyze("CREATE |").Keywords, Does.Contain("TABLE").And.Contain("TRIGGER"));
		Assert.That(_Analyze("CREATE TABLE x (|").Keywords, Does.Contain("PRIMARY KEY"));
		Assert.That(_Analyze("CREATE TABLE x (id |").Kinds, Is.EqualTo(SqlCompletionKinds.DATA_TYPES));
		Assert.That(_Analyze("CREATE TABLE x (id INTEGER |").Keywords, Does.Contain("NOT NULL").And.Contain("REFERENCES"));
		Assert.That(_Analyze("DROP TABLE |").Kinds, Is.EqualTo(SqlCompletionKinds.KEYWORDS | SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS));
		Assert.That(_Analyze("ALTER TABLE kunden |").Keywords, Does.Contain("ADD COLUMN"));
		Assert.That(_Analyze("CREATE TRIGGER tr AFTER UPDATE |").Keywords, Is.EqualTo(new[] { "ON", "OF" }));
	}


	/// <summary>Tests foreign keys in CREATE TABLE: referenced tables and columns, actions and deferral.</summary>
	[Test]
	public void ForeignKeys()
	{
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES |").Kinds, Is.EqualTo(SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES peo|)").Kinds, Is.EqualTo(SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES main.|").Kinds, Is.EqualTo(SqlCompletionKinds.TABLES));
		Assert.That(_Analyze("CREATE TABLE lovers (a INTEGER, FOREIGN KEY (a) REFERENCES |").Kinds,
					Is.EqualTo(SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS));

		SqlCompletionContext ctx = _Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(|");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_Tables(ctx), Is.EqualTo(new[] { "people" }));

		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id) |").Keywords,
					Does.Contain("ON DELETE").And.Contain("DEFERRABLE").And.Contain("NOT NULL"));
		Assert.That(_Analyze("CREATE TABLE lovers (a INTEGER, FOREIGN KEY (a) REFERENCES people(id) |").Keywords,
					Does.Contain("ON UPDATE").And.Not.Contain("NOT NULL"));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id) ON |").Keywords, Is.EqualTo(new[] { "DELETE", "UPDATE" }));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id) ON DELETE |").Keywords,
					Is.EqualTo(new[] { "CASCADE", "SET NULL", "SET DEFAULT", "RESTRICT", "NO ACTION" }));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id) ON DELETE SET |").Keywords,
					Is.EqualTo(new[] { "NULL", "DEFAULT" }));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id) ON DELETE CASCADE |").Keywords, Does.Contain("ON UPDATE"));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id) DEFERRABLE |").Keywords,
					Does.Contain("INITIALLY DEFERRED"));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id) NOT NULL |").Keywords, Does.Not.Contain("ON DELETE"));
		Assert.That(_Analyze("CREATE TABLE lovers (lover1 INTEGER REFERENCES people(id), lover2 |").Kinds, Is.EqualTo(SqlCompletionKinds.DATA_TYPES));
	}


	/// <summary>Tests that FROM in the arguments of EXTRACT and SUBSTRING does not start a FROM clause.</summary>
	[Test]
	public void FromInFunctions()
	{
		SqlCompletionContext ctx = SqlCompletionAnalyzer.Analyze(PostgreSqlLanguage.Instance, "SELECT EXTRACT(", 15);
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.KEYWORDS));
		Assert.That(ctx.Keywords, Is.EqualTo(new[] { "YEAR", "MONTH", "DAY", "HOUR", "MINUTE", "SECOND" }));

		Assert.That(SqlCompletionAnalyzer.Analyze(PostgreSqlLanguage.Instance, "SELECT EXTRACT(MONTH ", 21).Keywords, Is.EqualTo(new[] { "FROM" }));
		Assert.That(SqlCompletionAnalyzer.Analyze(PostgreSqlLanguage.Instance, "SELECT EXTRACT(MONTH FROM ", 26).Kinds.HasFlag(SqlCompletionKinds.COLUMNS),
					Is.True);
		Assert.That(SqlCompletionAnalyzer.Analyze(PostgreSqlLanguage.Instance, "SELECT SUBSTRING(name FROM ", 27).Kinds.HasFlag(SqlCompletionKinds.TABLES),
					Is.False);
	}


	/// <summary>Tests NEW and OLD in triggers and excluded in upserts.</summary>
	[Test]
	public void PseudoTables()
	{
		SqlCompletionContext ctx = _Analyze("CREATE TRIGGER tr AFTER UPDATE ON kunden BEGIN UPDATE x SET a = new.| ; END");

		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(ctx.QualifierTable!.Name, Is.EqualTo("kunden"));

		ctx = _Analyze("INSERT INTO t (a) VALUES (1) ON CONFLICT (a) DO UPDATE SET a = excluded.|");
		Assert.That(ctx.QualifierTable!.Name, Is.EqualTo("t"));
	}


	/// <summary>Tests client commands.</summary>
	[Test]
	public void ClientCommands()
	{
		SqlCompletionContext ctx = _Analyze("/he|");

		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.CLIENT_COMMANDS));
		Assert.That(ctx.Prefix, Is.EqualTo("he"));
		Assert.That(ctx.ReplaceStart, Is.EqualTo(1));
	}


	/// <summary>Tests the SQL part of <c>/set</c>: after <c>=</c> the expression or query is completed like SQL; before it, the
	///          command is a client command.</summary>
	[Test]
	public void SetCommandSql()
	{
		SqlStatement set = SqliteLanguage.Instance.Split("/set x = 1;\n/set (a, b) ?= SELECT 1, 2;\n/set;\n/set x 1;\nSELECT 1;").ToArray()[0];
		Assert.That(set.SqlOffset, Is.EqualTo(8));
		Assert.That(SqliteLanguage.Instance.Split("/set (a, b) ?= SELECT 1, 2;").Single().SqlOffset, Is.EqualTo(14));
		Assert.That(SqliteLanguage.Instance.Split("/set").Single().SqlOffset, Is.EqualTo(-1));
		Assert.That(SqliteLanguage.Instance.Split("/set x 1").Single().SqlOffset, Is.EqualTo(-1));
		Assert.That(SqliteLanguage.Instance.Split("/help").Single().SqlOffset, Is.EqualTo(-1));
		Assert.That(SqliteLanguage.Instance.Split("SELECT 1").Single().SqlOffset, Is.Zero);

		Assert.That(_Analyze("/se|t x = 1").Kinds, Is.EqualTo(SqlCompletionKinds.CLIENT_COMMANDS));
		Assert.That(_Analyze("/set x| = 1").Kinds, Is.EqualTo(SqlCompletionKinds.NONE));

		SqlCompletionContext ctx = _Analyze("/set x = |");
		Assert.That(ctx.Keywords, Does.Contain("SELECT").And.Contain("CASE"));
		Assert.That(ctx.Kinds & SqlCompletionKinds.FUNCTIONS, Is.EqualTo(SqlCompletionKinds.FUNCTIONS));

		ctx = _Analyze("/set x = SELECT name FROM kunden WHERE |");
		Assert.That(ctx.Kinds & SqlCompletionKinds.COLUMNS, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_Tables(ctx), Is.EqualTo(new[] { "kunden" }));

		ctx = _Analyze("/set x ?= (SELECT MAX(id) FROM |");
		Assert.That(ctx.Kinds & SqlCompletionKinds.TABLES, Is.EqualTo(SqlCompletionKinds.TABLES));
	}


	/// <summary>Tests quoted identifiers.</summary>
	[Test]
	public void Quoted()
	{
		SqlCompletionContext ctx = _Analyze("SELECT * FROM [Order |");

		Assert.That(ctx.IsQuoted, Is.True);
		Assert.That(ctx.Prefix, Is.EqualTo("Order "));
		Assert.That(ctx.ReplaceStart, Is.EqualTo(14));
		Assert.That(ctx.ReplaceLength, Is.EqualTo(7));
		Assert.That(SqlCompletionAnalyzer.Unquote("\"a\"\"b\""), Is.EqualTo("a\"b"));
		Assert.That(SqlCompletionAnalyzer.Unquote("[x y]"), Is.EqualTo("x y"));
	}


	/// <summary>Tests that clause keywords end unclosed parentheses which are no subqueries.</summary>
	[Test]
	public void UnclosedParentheses()
	{
		SqlCompletionContext ctx = _Analyze("SELECT count(i| FROM kunden k WHERE k.id = 1");

		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(_Tables(ctx), Is.EqualTo(new[] { "k" }));
		Assert.That(_Tables(_Analyze("SELECT max(a, (i| FROM kunden k")), Is.EqualTo(new[] { "k" }));
		Assert.That(_Tables(_Analyze("SELECT count(id FROM kunden k WHERE |")), Is.EqualTo(new[] { "k" }));
		Assert.That(_Analyze("INSERT INTO kunden (id, na| VALUES (1, 'x')").Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_Tables(_Analyze("SELECT * FROM kunden k WHERE k.id IN (SELECT i| FROM bestellungen b")), Does.Contain("b"));
	}


	/// <summary>Tests keywords after a column list of INSERT and in transaction statements with savepoints.</summary>
	[Test]
	public void InsertAndSavepointKeywords()
	{
		Assert.That(_Analyze("INSERT INTO customers (name) V|").Keywords, Does.Contain("VALUES").And.Contain("SELECT").And.Not.Contain("DEFAULT VALUES"));
		Assert.That(_Analyze("INSERT INTO customers |").Keywords, Does.Contain("DEFAULT VALUES"));

		Assert.That(_Analyze("ROLLBACK |").Keywords, Is.EquivalentTo(new[] { "TRANSACTION", "TO SAVEPOINT", "TO" }));
		Assert.That(_Analyze("ROLLBACK TRANSACTION |").Keywords, Is.EquivalentTo(new[] { "TO SAVEPOINT", "TO" }));
		Assert.That(_Analyze("ROLLBACK TO |").Keywords, Is.EqualTo(new[] { "SAVEPOINT" }));
		Assert.That(_Analyze("ROLLBACK TO SAVEPOINT |").Keywords, Is.Empty);
		Assert.That(_Analyze("RELEASE |").Keywords, Is.EqualTo(new[] { "SAVEPOINT" }));
		Assert.That(_Analyze("COMMIT |").Keywords, Is.EqualTo(new[] { "TRANSACTION" }));
	}


	/// <summary>Tests that the default dialect keeps the keywords of SQLite and that <c>MERGE</c> and <c>TABLE(</c> are
	///          analyzed in every dialect.</summary>
	[Test]
	public void DefaultDialect()
	{
		Assert.That(SqliteLanguage.Instance.CompletionDialect, Is.SameAs(SqlCompletionDialect.Default));

		SqlCompletionContext ctx = _Analyze("SELECT * FROM kunden k |");
		Assert.That(ctx.Keywords, Does.Contain("LIMIT"));
		Assert.That(ctx.Keywords, Does.Not.Contain("FETCH FIRST").And.Not.Contain("CONNECT BY").And.Not.Contain("MINUS"));
		Assert.That(_Analyze("BEGIN |").Keywords, Does.Contain("TRANSACTION"));
		Assert.That(_Analyze("CREATE |").Keywords, Does.Contain("VIRTUAL TABLE"));
		Assert.That(_Analyze("SELECT | FROM kunden").Keywords, Does.Not.Contain("ROWNUM"));

		Assert.That(_Tables(_Analyze("MERGE INTO kunden t USING bestellungen s ON (|")), Is.EqualTo(new[] { "t", "s" }));
		Assert.That(_Analyze("SELECT * FROM TABLE(|").Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True);
		Assert.That(((ISqlLanguage) SqliteLanguage.Instance).QuoteScriptName("k"), Is.EqualTo("k"));
	}


	/// <summary>Tests the texts that the fields and grid cells of the object editors of PostgreSQL, MySQL, MariaDB and SQLite
	///          analyze before their text.</summary>
	[Test]
	public void EditorPrefixes()
	{
		foreach(ISqlLanguage i in new ISqlLanguage[] { PostgreSqlLanguage.Instance, MySqlLanguage.Instance, MariaDbLanguage.Instance, SqliteLanguage.Instance })
		{
			SqlCompletionContext _Analyze(string prefix, string text)
			{
				return SqlCompletionAnalyzer.Analyze(new SqlDocument(i, prefix + text), (prefix + text).Length);
			}

			string name = i.GetType().Name;
			Assert.That(_Analyze("CREATE TABLE T (C ", "VARCH").Kinds, Is.EqualTo(SqlCompletionKinds.DATA_TYPES), name);
			Assert.That(_Analyze("SELECT ", "COAL").Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True, name);
			Assert.That(_Analyze("SELECT * FROM ", "kun").Kinds.HasFlag(SqlCompletionKinds.TABLES), Is.True, name);

			string table = i.QuoteIdentifier("New t");
			SqlCompletionContext c = _Analyze("WITH " + table + " AS (SELECT NULL AS id, NULL AS " + i.QuoteIdentifier("Qty") + ") SELECT * FROM " + table + " WHERE ", "id, Q");
			Assert.That(c.Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True, name);
			Assert.That(c.Tables.Single().Columns, Is.EqualTo(new[] { "id", "Qty" }), name);
			Assert.That(_Analyze("SELECT * FROM kunden WHERE ", "na").Tables.Single().ReferenceName, Is.EqualTo("kunden"), name);
		}
	}


	/// <summary>Tests that the analyzer does not fail on random texts.</summary>
	[Test]
	public void RandomTexts()
	{
		string[] fragments = [ "SELECT ", "FROM ", "t ", "a.", "(", ")", ",", "WHERE ", "JOIN ", "ON ", "=", "'", "\"", "WITH ", "AS ",
							   "INSERT INTO ", "VALUES ", "CREATE ", "TRIGGER ", "BEGIN ", "END", ";", "CASE ", "/", "--", "\n", "[" ];
		Random random = new(7);

		for(int i = 0; i < 5000; i++)
		{
			string text = string.Concat(Enumerable.Range(0, random.Next(1, 15)).Select(_ => fragments[random.Next(fragments.Length)]));
			int pos = random.Next(text.Length + 1);

			Assert.DoesNotThrow(() => SqlCompletionAnalyzer.Analyze(SqliteLanguage.Instance, text, pos), text);
		}
	}
}
