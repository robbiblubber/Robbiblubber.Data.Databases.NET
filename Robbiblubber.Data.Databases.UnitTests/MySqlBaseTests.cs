namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;

using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Spellbook;



/// <summary>This class tests a provider of the MySQL family, its language and its interpreter; <see cref="MySqlTests"/> and
///          <see cref="MariaDbTests"/> run the tests for MySQL and MariaDB.</summary>
/// <remarks>The tests that need a server run only if the environment variable of the provider holds a connection string, for
///          example <c>Server=localhost;User ID=rqoon;Password=…</c>; otherwise they are ignored. The user needs the right to
///          create databases. Each test works in a database of its own, which is dropped afterwards.</remarks>
[NonParallelizable]
public abstract class MySqlBaseTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if no test server is configured or the test needs none.</summary>
	private MySqlBaseProvider? _Provider = null;

	/// <summary>Database of the test.</summary>
	private string _Database = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the environment variable with the connection string of the test server.</summary>
	protected abstract string _EnvironmentVariable
	{
		get;
	}


	/// <summary>Gets the language.</summary>
	protected abstract MySqlBaseLanguage _Language
	{
		get;
	}


	/// <summary>Gets the product.</summary>
	protected abstract MySqlBaseFlavor _Flavor
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a provider.</summary>
	/// <returns>Returns the provider.</returns>
	protected abstract MySqlBaseProvider _CreateProvider();


	/// <summary>Opens a provider for the test server in a new database, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the provider.</returns>
	protected async Task<MySqlBaseProvider> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_EnvironmentVariable);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _EnvironmentVariable + " to the connection string of a test server."); }

		_Database = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		MySqlBaseProvider admin = _CreateProvider();
		admin.EnhancedConnectionString = cs!;
		await admin.OpenAsync();
		try { await _ExecuteAsync(admin, "CREATE DATABASE " + _Database); }
		finally { await admin.DisposeAsync(); }

		_Provider = _CreateProvider();
		_Provider.EnhancedConnectionString = cs + ";Database=" + _Database;
		await _Provider.OpenAsync();
		return _Provider;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Drops the database of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			if(_Provider.Transaction is not null) { await _Provider.RollbackAsync(); }
			if((_Database.Length > 0) && (_Provider.State == DbProviderState.OPEN)) { await _ExecuteAsync(_Provider, "DROP DATABASE IF EXISTS " + _Database); }
		}
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
			_Database = string.Empty;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	protected static async Task<SqlRun> _ExecuteAsync(IDbProvider provider, string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(script));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Executes a script with an interpreter.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _RunAsync(ISqlInterpreter interpreter, string script, SqlExecutionOptions? options = null)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(interpreter.ExecuteAsync(script, options));
		return rval;
	}


	/// <summary>Gets a child of a folder of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="folder">Name of the folder.</param>
	/// <param name="name">Name of the child.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string folder, string name)
	{
		return (await (await item.GetChildrenAsync()).Single(m => m.Name == folder).GetChildrenAsync()).Single(m => m.Name == name);
	}


	/// <summary>Gets the action of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="key">Key.</param>
	/// <returns>Returns the action.</returns>
	private static ICatalogAction _Action(ICatalogItem item, string key)
	{
		return item.Actions.Single(m => m.Key == key);
	}


	/// <summary>Gets the user of a connection string.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the user name.</returns>
	private static string _GetUser(string connectionString)
	{
		System.Data.Common.DbConnectionStringBuilder b = new() { ConnectionString = connectionString };
		foreach(string i in new[] { "User ID", "UserID", "User", "Username", "Uid", "User Name" })
		{
			if(b.TryGetValue(i, out object? rval)) { return (Convert.ToString(rval) ?? string.Empty); }
		}
		return string.Empty;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the texts of the statements of a script.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the texts.</returns>
	private string[] _Split(string script)
	{
		return _Language.Split(script).Select(m => m.Text).ToArray();
	}




	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the settings survive saving and loading.</summary>
	[Test]
	public void SaveLoad_Settings()
	{
		MySqlBaseProvider p = _CreateProvider();
		p.Name = "Test";
		p.Host = "db.example.org";
		p.Port = 3307;
		p.Database = "sales";
		p.Username = "alex";
		p.SslMode = MySqlBaseSslMode.VERIFY_FULL;
		p.CaCertificate = "ca.pem";
		p.Protocol = MySqlBaseProtocol.NAMED_PIPE;
		p.PipeName = "MARIA";
		p.CharacterSet = "latin1";
		p.Timeout = 30;
		p.CommandTimeout = 60;

		DdnElement e = Ddn.Create();
		p.Save(e);

		MySqlBaseProvider q = (MySqlBaseProvider) DbProviders.Load(e);
		Assert.That(q.GetType(), Is.EqualTo(p.GetType()));
		Assert.That(q.Host, Is.EqualTo("db.example.org"));
		Assert.That(q.Port, Is.EqualTo(MySqlBaseProvider.DEFAULT_PORT));
		Assert.That(q.Database, Is.EqualTo("sales"));
		Assert.That(q.Username, Is.EqualTo("alex"));
		Assert.That(q.SslMode, Is.EqualTo(MySqlBaseSslMode.VERIFY_FULL));
		Assert.That(q.CaCertificate, Is.EqualTo("ca.pem"));
		Assert.That(q.Protocol, Is.EqualTo(MySqlBaseProtocol.NAMED_PIPE));
		Assert.That(q.PipeName, Is.EqualTo("MARIA"));
		Assert.That(q.CharacterSet, Is.EqualTo("latin1"));
		Assert.That(q.Timeout, Is.EqualTo(30));
		Assert.That(q.CommandTimeout, Is.EqualTo(60));
	}


	/// <summary>Tests the connection string built from the settings.</summary>
	[Test]
	public void ConnectionString_FromSettings()
	{
		MySqlBaseProvider p = _CreateProvider();
		p.Host = "db.example.org";
		p.Port = 3307;
		p.Database = "sales";
		p.Username = "alex";
		p.Password = "se;cret";
		p.SslMode = MySqlBaseSslMode.VERIFY_CA;

		string cs = p.ConnectionString;
		Assert.That(cs, Does.Contain("db.example.org").And.Contain("3307").And.Contain("sales").And.Contain("alex"));
		Assert.That(cs, Does.Contain("\"se;cret\"").Or.Contain("'se;cret'"));
		Assert.That(cs, Does.Contain("VerifyCA"));
		Assert.That(cs.ToLowerInvariant(), Does.Contain("pooling=false").And.Contain("allow user variables=true"));
		Assert.That(cs, Does.Contain("utf8mb4").And.Contain("rqoon"));

		p.Protocol = MySqlBaseProtocol.UNIX_SOCKET;
		p.Host = "/run/mysqld/mysqld.sock";
		Assert.That(p.ConnectionString.ToLowerInvariant(), Does.Contain("unix").And.Not.Contain("port="));
	}


	/// <summary>Tests that an enhanced connection string keeps its keywords and gets the ones the provider needs.</summary>
	[Test]
	public void ConnectionString_Enhanced()
	{
		MySqlBaseProvider p = _CreateProvider();
		p.Host = "ignored";
		p.EnhancedConnectionString = "Server=other;User ID=x;Pooling=true";

		string cs = p.ConnectionString.ToLowerInvariant();
		Assert.That(cs, Does.Contain("other").And.Not.Contain("ignored"));
		Assert.That(cs, Does.Contain("pooling=true").And.Contain("allow user variables=true"));
	}


	/// <summary>Tests the features read from version texts.</summary>
	[Test]
	public void Features_Parse()
	{
		MySqlBaseServerFeatures m = MySqlBaseServerFeatures.Parse("8.0.46-0ubuntu0.24.04.5", "(Ubuntu)");
		Assert.That(m.Flavor, Is.EqualTo(MySqlBaseFlavor.MYSQL));
		Assert.That(m.Version, Is.EqualTo(new Version(8, 0, 46)));
		Assert.That(m.IsSupported, Is.True);
		Assert.That(m.SupportsCheckConstraints && m.SupportsInvisibleIndexes && m.SupportsJsonOperators && m.SupportsExplainAnalyze, Is.True);
		Assert.That(m.SupportsSequences || m.SupportsReturning || m.SupportsVectorType, Is.False);

		MySqlBaseServerFeatures a = MySqlBaseServerFeatures.Parse("5.5.5-10.11.14-MariaDB-0ubuntu0.24.04.1");
		Assert.That(a.Flavor, Is.EqualTo(MySqlBaseFlavor.MARIADB));
		Assert.That(a.Version, Is.EqualTo(new Version(10, 11, 14)));
		Assert.That(a.ToString(), Is.EqualTo("MariaDB 10.11.14"));
		Assert.That(a.SupportsSequences && a.SupportsSystemVersioning && a.SupportsReturning && a.SupportsUuidType, Is.True);
		Assert.That(a.SupportsInvisibleIndexes || a.SupportsJsonOperators || a.SupportsVectorType, Is.False);

		Assert.That(MySqlBaseServerFeatures.Parse("5.7.44").IsSupported, Is.False);
		Assert.That(MySqlBaseServerFeatures.Parse("10.5.2-MariaDB").IsSupported, Is.False);
		Assert.That(MySqlBaseServerFeatures.Parse("11.8.1", "mariadb.org binary distribution").Flavor, Is.EqualTo(MySqlBaseFlavor.MARIADB));
		Assert.That(MySqlBaseServerFeatures.Parse("9.1.0").SupportsVectorType, Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: language                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests splitting with strings, identifiers and comments of MySQL.</summary>
	[Test]
	public void Split_StringsAndComments()
	{
		Assert.That(_Split("SELECT 'a;b'; SELECT \"c;d\"; SELECT `e;f`; # x; y\nSELECT 'it\\'s; ok'"),
					Is.EqualTo(new[] { "SELECT 'a;b'", "SELECT \"c;d\"", "SELECT `e;f`", "SELECT 'it\\'s; ok'" }));
		Assert.That(_Split("SELECT 5--3;\n-- comment; here\nSELECT 2"), Is.EqualTo(new[] { "SELECT 5--3", "SELECT 2" }));
		Assert.That(_Split("/*!40101 SET NAMES utf8mb4 */; /*M!100100 SET x = 1 */; SELECT 1"),
					Is.EqualTo(new[] { "/*!40101 SET NAMES utf8mb4 */", "/*M!100100 SET x = 1 */", "SELECT 1" }));
		Assert.That(_Language.Split("/*!40101 SET NAMES utf8mb4 */")[0].Verb, Is.EqualTo("SET"));
	}


	/// <summary>Tests that the body of a routine is kept together without <c>DELIMITER</c>.</summary>
	[Test]
	public void Split_RoutineBlocks()
	{
		string proc = "CREATE DEFINER = CURRENT_USER PROCEDURE p(x INT)\nBEGIN\n  DECLARE y INT DEFAULT 0;\n  IF x > 0 THEN SET y = 1; ELSE SET y = 2; END IF;\n" +
					  "  lbl: WHILE y < 5 DO SET y = y + 1; END WHILE lbl;\n  CASE y WHEN 1 THEN SELECT 1; ELSE SELECT 2; END CASE;\n" +
					  "  SELECT CASE WHEN y > 1 THEN 'a' ELSE 'b' END, IF(y, 1, 2);\n  BEGIN SELECT 3; END;\nEND";
		Assert.That(_Split(proc + ";\nSELECT 4"), Is.EqualTo(new[] { proc, "SELECT 4" }));

		string trigger = "CREATE TRIGGER t BEFORE INSERT ON a FOR EACH ROW BEGIN SET NEW.x = 1; SET NEW.y = 2; END";
		Assert.That(_Split(trigger + "; SELECT 1"), Is.EqualTo(new[] { trigger, "SELECT 1" }));
		Assert.That(_Split("CREATE TRIGGER t BEFORE INSERT ON a FOR EACH ROW SET NEW.x = 1; SELECT 1"), Has.Length.EqualTo(2));
		Assert.That(_Split("BEGIN NOT ATOMIC SELECT 1; SELECT 2; END; SELECT 3"), Is.EqualTo(new[] { "BEGIN NOT ATOMIC SELECT 1; SELECT 2; END", "SELECT 3" }));

		IReadOnlyList<SqlStatement> s = _Language.Split("BEGIN; INSERT INTO t VALUES (1); COMMIT");
		Assert.That(s.Select(m => m.Kind), Is.EqualTo(new[] { SqlStatementKind.TRANSACTION, SqlStatementKind.DML, SqlStatementKind.TRANSACTION }));
	}


	/// <summary>Tests the <c>DELIMITER</c> command.</summary>
	[Test]
	public void Split_Delimiter()
	{
		string script = "SELECT 1;\nDELIMITER //\nCREATE PROCEDURE p() BEGIN SELECT 1; SELECT 2; END//\nSELECT '//'//\n/set x = 1\nDELIMITER ;\nSELECT 3; SELECT 4";
		IReadOnlyList<SqlStatement> s = _Language.Split(script);

		Assert.That(s.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 1", "DELIMITER //", "CREATE PROCEDURE p() BEGIN SELECT 1; SELECT 2; END", "SELECT '//'", "/set x = 1",
																"DELIMITER ;", "SELECT 3", "SELECT 4" }));
		Assert.That(s[1].Verb, Is.EqualTo(MySqlBaseLanguage.DELIMITER_VERB));
		Assert.That(s[1].Start, Is.EqualTo(script.IndexOf("DELIMITER")));
		Assert.That(s[2].Start, Is.EqualTo(script.IndexOf("CREATE")));
		Assert.That(s[2].Kind, Is.EqualTo(SqlStatementKind.DDL));
		Assert.That(s[4].Kind, Is.EqualTo(SqlStatementKind.CLIENT_COMMAND));
		Assert.That(_Split("DELIMITER $$\nSELECT 1; SELECT 2$$\nSELECT 3"), Is.EqualTo(new[] { "DELIMITER $$", "SELECT 1; SELECT 2", "SELECT 3" }));
		Assert.That(_Split("DELIMITER //\nSELECT 1\nDELIMITER ;\nSELECT 2"), Is.EqualTo(new[] { "DELIMITER //", "SELECT 1", "DELIMITER ;", "SELECT 2" }));
		Assert.That(_Split("DELIMITER $$\nCREATE PROCEDURE p() BEGIN SELECT 1; END$$\nSELECT `a$$b`, '$$' /* $$ */$$\nDELIMITER ;"),
					Is.EqualTo(new[] { "DELIMITER $$", "CREATE PROCEDURE p() BEGIN SELECT 1; END", "SELECT `a$$b`, '$$'", "DELIMITER ;" }), "The delimiter ends a word, but not a string, a name or a comment.");
		Assert.That(_Split("DELIMITER ;;\nCREATE PROCEDURE p() BEGIN SELECT 1; END;;\nDELIMITER ;"), Is.EqualTo(new[] { "DELIMITER ;;", "CREATE PROCEDURE p() BEGIN SELECT 1; END", "DELIMITER ;" }));
	}


	/// <summary>Tests the keywords that auto completion offers at the start of a statement.</summary>
	[Test]
	public void Completion_StatementKeywords()
	{
		SqlCompletionContext ctx = SqlCompletionAnalyzer.Analyze(_Language, "SELECT 1;\nSTA", "SELECT 1;\nSTA".Length);
		Assert.That(ctx.Keywords, Does.Contain("START TRANSACTION").And.Contain("SET").And.Contain("USE").And.Contain("SHOW").And.Contain("DELIMITER"));
		Assert.That(ctx.Keywords, Does.Not.Contain("PRAGMA").And.Not.Contain("VACUUM"));
	}


	/// <summary>Tests that databases are suggested after <c>USE</c> and that the analyzer knows the database a <c>USE</c> statement
	///          selects.</summary>
	[Test]
	public void Completion_Use()
	{
		SqlCompletionContext ctx = SqlCompletionAnalyzer.Analyze(_Language, "SELECT 1;\nUSE ", "SELECT 1;\nUSE ".Length);
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.SCHEMAS));

		ctx = SqlCompletionAnalyzer.Analyze(_Language, "USE my", "USE my".Length);
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.SCHEMAS));
		Assert.That(ctx.Database, Is.Null);

		const string script = "USE my2;\nSELECT 1;\nUSE `my 2b` /* x */;\nSELECT * FROM ";
		Assert.That(SqlCompletionAnalyzer.Analyze(_Language, script, script.Length).Database, Is.EqualTo("my 2b"));
		Assert.That(SqlCompletionAnalyzer.Analyze(_Language, script, script.IndexOf("SELECT 1") + 7).Database, Is.EqualTo("my2"));
		Assert.That(SqlCompletionAnalyzer.Analyze(_Language, script, 2).Database, Is.Null);
	}


	/// <summary>Analyzes the end of a text for auto completion.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the context.</returns>
	private SqlCompletionContext _AnalyzeEnd(string text)
	{
		return SqlCompletionAnalyzer.Analyze(_Language, text, text.Length);
	}


	/// <summary>Tests that the completion prefix of a trigger body offers <c>NEW</c> and <c>OLD</c> and the columns of the table
	///          after them, in a single statement and in a compound statement.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Completion_TriggerBody()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseTriggerDefinition d = new((MySqlBaseCatalog) p.Catalog, "shop", "article", "trg") { Timing = "before", Event = "update" };
		Assert.That(d.CompletionPrefix, Is.EqualTo("CREATE TRIGGER t BEFORE UPDATE ON shop.article FOR EACH ROW\n"));

		foreach(string i in new[] { "SET NEW.|", "BEGIN\r\n    SET NEW.price = 1;\r\n    IF OLD.| > 0 THEN SET NEW.price = 2; END IF;\r\nEND" })
		{
			string text = (d.CompletionPrefix + i.Replace("|", string.Empty));
			int pos = (d.CompletionPrefix.Length + i.IndexOf('|'));
			SqlCompletionContext ctx = SqlCompletionAnalyzer.Analyze(_Language, text, pos);

			Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS), i);
			Assert.That(ctx.QualifierTable!.Name, Is.EqualTo("article"), i);
			Assert.That(ctx.QualifierTable.Parts, Is.EqualTo(new[] { "shop", "article" }), i);
		}

		foreach(string b in new[] { "SET ", "BEGIN\r\n    SET ", "BEGIN\r\n    SET NEW.a = 1;\r\n    SET ", "BEGIN\r\n    SET NEW.a = 1, " })
		{
			SqlCompletionContext x = _AnalyzeEnd(d.CompletionPrefix + b);
			Assert.That(x.Kinds, Is.EqualTo(SqlCompletionKinds.ALIASES), b);
			Assert.That(x.Tables.Select(m => m.ReferenceName), Is.EqualTo(new[] { "NEW", "OLD" }), b);
		}

		foreach((string b, string? follow) in new (string, string?)[] { ("BEGIN\r\n    SET NEW.a = ", null), ("BEGIN\r\n    IF ", null), ("BEGIN\r\n    IF NEW.a > 0 AND ", null),
													 ("BEGIN\r\n    IF NEW.a > 0 THEN SET NEW.a = 0;\r\n    ELSEIF ", null), ("BEGIN\r\n    WHILE ", null),
													 ("BEGIN\r\n    INSERT INTO log VALUES (", null), ("BEGIN\r\n    DECLARE n INT DEFAULT ", null),
													 ("BEGIN\r\n    IF NEW.a > 0 ", "THEN"), ("BEGIN\r\n    WHILE n < 3 ", "DO"), ("IF NEW.a <> OLD.a ", "THEN") })
		{
			SqlCompletionContext x = _AnalyzeEnd(d.CompletionPrefix + b);
			if(follow is null)
			{
				Assert.That(x.Kinds, Is.EqualTo(SqlCompletionKinds.ALIASES | SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.KEYWORDS), b);
				Assert.That(x.Tables.Select(m => m.ReferenceName), Does.Contain("NEW").And.Contain("OLD"), b);
			}
			else { Assert.That(x.Keywords, Does.Contain(follow), b); }
		}

		foreach(string b in new[] { "", "BEGIN\r\n    ", "BEGIN\r\n    SET NEW.a = 1;\r\n    ", "IF NEW.a > 0 THEN ", "BEGIN\r\n    IF NEW.a > 0 THEN\r\n        SET NEW.a = 1;\r\n    ELSE " })
		{
			SqlCompletionContext x = _AnalyzeEnd(d.CompletionPrefix + b);
			Assert.That(x.Kinds, Is.EqualTo(SqlCompletionKinds.KEYWORDS), b);
			Assert.That(x.Keywords, Does.Contain("SET").And.Contain("IF").And.Contain("UPDATE").And.Contain("DECLARE"), b);
		}

		Assert.That(_AnalyzeEnd(d.CompletionPrefix + "BEGIN\r\n    DECLARE n ").Kinds, Is.EqualTo(SqlCompletionKinds.DATA_TYPES));
		Assert.That(_AnalyzeEnd(d.CompletionPrefix + "BEGIN\r\n    UPDATE log SET ").Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_AnalyzeEnd(d.CompletionPrefix + "BEGIN\r\n    IF EXISTS (SELECT * FROM log WHERE ").Tables.Select(m => m.ReferenceName), Does.Contain("log"));

		d.Event = MySqlBaseTriggerDefinition.INSERT;
		Assert.That(_AnalyzeEnd(d.CompletionPrefix + "SET NEW.a = ").Tables.Select(m => m.ReferenceName), Is.EqualTo(new[] { "NEW" }));
		d.Event = MySqlBaseTriggerDefinition.DELETE;
		Assert.That(_AnalyzeEnd(d.CompletionPrefix + "INSERT INTO log VALUES (").Tables.Select(m => m.ReferenceName), Is.EqualTo(new[] { "log", "OLD" }));

		Assert.That(_Language.QuoteIdentifier("NEW"), Is.EqualTo("NEW"));
		Assert.That(_Language.QuoteIdentifier("OLD"), Is.EqualTo("OLD"));
	}


	/// <summary>Tests the classification of statements of MySQL.</summary>
	[Test]
	public void Classify_Statements()
	{
		IReadOnlyList<SqlStatement> s = _Language.Split("START TRANSACTION; START REPLICA; LOAD DATA INFILE 'x' INTO TABLE t; REPLACE INTO t VALUES (1); SHOW TABLES");
		Assert.That(s.Select(m => m.Kind), Is.EqualTo(new[] { SqlStatementKind.TRANSACTION, SqlStatementKind.OTHER, SqlStatementKind.DML, SqlStatementKind.DML, SqlStatementKind.OTHER }));
	}


	/// <summary>Tests user variables, bind variables and operators.</summary>
	[Test]
	public void BindReferences_Variables()
	{
		string text = "SELECT @a := :x, @@sql_mode, @@session.time_zone, $y, a$b, 5 - -3 FROM t WHERE c = :x";
		IReadOnlyList<SqlBindReference> refs = _Language.GetBindReferences(text, ":$@");
		Assert.That(refs.Select(m => m.Text), Is.EqualTo(new[] { ":x", "$y", ":x" }));

		SqlToken[] tokens = _Language.Tokenize("@a @@session.sql_mode j->>'$.x'").Where(m => m.Kind != SqlTokenKind.WHITESPACE).ToArray();
		Assert.That(tokens.Select(m => m.Kind), Is.EqualTo(new[] { SqlTokenKind.IDENTIFIER, SqlTokenKind.IDENTIFIER, SqlTokenKind.IDENTIFIER, SqlTokenKind.OPERATOR, SqlTokenKind.STRING }));
		Assert.That(_Language.BindPrefixes, Is.EqualTo(":$"));
		Assert.That(_Language.DefaultBindPrefixes, Is.EqualTo(":"));
	}


	/// <summary>Tests quoting of identifiers.</summary>
	[Test]
	public void QuoteIdentifier_Backticks()
	{
		Assert.That(_Language.QuoteIdentifier("name"), Is.EqualTo("name"));
		Assert.That(_Language.QuoteIdentifier("Name$1"), Is.EqualTo("Name$1"));
		Assert.That(_Language.QuoteIdentifier("order"), Is.EqualTo("`order`"));
		Assert.That(_Language.QuoteIdentifier("my table"), Is.EqualTo("`my table`"));
		Assert.That(_Language.QuoteIdentifier("a`b"), Is.EqualTo("`a``b`"));
		Assert.That(_Language.QuoteIdentifier("1st"), Is.EqualTo("`1st`"));
		Assert.That(_Language.QuoteQualifiedName("sales", "order"), Is.EqualTo("sales.`order`"));
	}


	/// <summary>Tests literals.</summary>
	[Test]
	public void FormatLiteral_Types()
	{
		Assert.That(_Language.FormatLiteral("it's a \\ test"), Is.EqualTo("'it''s a \\\\ test'"));
		Assert.That(_Language.FormatLiteral(true), Is.EqualTo("TRUE"));
		Assert.That(_Language.FormatLiteral(new DateTime(2026, 11, 12, 13, 14, 15, 123).AddTicks(4567)), Is.EqualTo("'2026-11-12 13:14:15.123456'"));
		Assert.That(_Language.FormatLiteral(new DateTime(2026, 11, 12)), Is.EqualTo("'2026-11-12 00:00:00'"));
		Assert.That(_Language.FormatLiteral(new TimeSpan(1, 2, 3, 4)), Is.EqualTo("'26:03:04'"));
		Assert.That(_Language.FormatLiteral(-new TimeSpan(0, 0, 1, 2, 500)), Is.EqualTo("'-0:01:02.5'"));
		Assert.That(_Language.FormatLiteral(new byte[] { 1, 171 }), Is.EqualTo("X'01AB'"));
		Assert.That(_Language.FormatLiteral(null), Is.EqualTo("NULL"));
		Assert.That(_Language.DdlCommitsTransaction, Is.True);
		Assert.That(_Language.SupportsReturning, Is.False);
	}


	/// <summary>Tests the position of syntax errors from the message.</summary>
	[Test]
	public void ErrorPosition_FromMessage()
	{
		string text = "SELECT 1,\n  FROM t1 WHER x";
		Assert.That(MySqlBaseInterpreter._GetErrorPosition(text, "You have an error in your SQL syntax; check the manual that corresponds to your MySQL server version for the right syntax to use near 'FROM t1 WHER x' at line 2"),
					Is.EqualTo(text.IndexOf("FROM")));
		Assert.That(MySqlBaseInterpreter._GetErrorPosition("SELECT (1", "… to use near '' at line 1"), Is.EqualTo(9));
		Assert.That(MySqlBaseInterpreter._GetErrorPosition("SELECT 1", "Table 'x.y' doesn't exist"), Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: server                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the provider reads the features of the server and has the right product.</summary>
	[Test]
	public async Task Open_Features()
	{
		MySqlBaseProvider p = await _OpenAsync();
		List<DbMessageEventArgs> messages = [];

		Assert.That(p.Features, Is.Not.Null);
		Assert.That(p.Features!.Flavor, Is.EqualTo(_Flavor));
		Assert.That(p.Features.IsSupported, Is.True);

		string? cs = Environment.GetEnvironmentVariable(_EnvironmentVariable);
		MySqlBaseProvider other = ((_Flavor == MySqlBaseFlavor.MYSQL) ? new MariaDb.MariaDbProvider() : new MySql.MySqlProvider());
		other.EnhancedConnectionString = cs!;
		other.MessageReceived += (s, e) => messages.Add(e);
		await other.OpenAsync();
		await other.DisposeAsync();
		Assert.That(messages.Single().Message.Severity, Is.EqualTo(SqlMessageSeverity.WARNING));
	}


	/// <summary>Tests a query and the metadata of its columns.</summary>
	[Test]
	public async Task Execute_Query()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE customer (id int PRIMARY KEY, name varchar(50) NOT NULL, active tinyint(1), price decimal(10, 2), n int unsigned);" +
							   "INSERT INTO customer VALUES (1, 'Alice', 1, 9.5, 7)");

		SqlRun run = await _ExecuteAsync(p, "SELECT id, name, active, price, n, id + 1 AS next FROM customer");
		SqlTable t = run.Tables.Single();

		Assert.That(t.Rows[0][0], Is.EqualTo(1));
		Assert.That(t.Rows[0][1], Is.EqualTo("Alice"));
		Assert.That(t.Rows[0][2], Is.EqualTo(true));
		Assert.That(t.Rows[0][3], Is.EqualTo(9.5m));
		Assert.That(t.Rows[0][4], Is.EqualTo(7u));
		Assert.That(t.Columns[0].BaseTableName, Is.EqualTo("customer"));
		Assert.That(t.Columns[0].BaseSchemaName, Is.EqualTo(_Database));
		Assert.That(t.Columns[0].IsKey, Is.True);
		Assert.That(t.Columns[1].AllowDbNull, Is.False);
		Assert.That(t.Columns[5].IsExpression, Is.True);
	}


	/// <summary>Tests bind variables and user variables in one statement.</summary>
	[Test]
	public async Task Execute_BindVariables()
	{
		MySqlBaseProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ip.BindVariables.Prefixes = ":$";

		SqlRun run = await _RunAsync(ip, "/set x = 5\n/set y = 'a'\nSET @u = 10;\nSELECT :x + @u, $y, :x, @u := @u + 1");
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join(", ", run.Results.OfType<SqlError>().Select(m => m.Message)));
		object?[] row = run.Tables.Single().Rows[0];
		Assert.That(Convert.ToInt64(row[0], CultureInfo.InvariantCulture), Is.EqualTo(15));
		Assert.That(row[1], Is.EqualTo("a"));
		Assert.That(Convert.ToInt64(row[2], CultureInfo.InvariantCulture), Is.EqualTo(5));
		Assert.That(Convert.ToInt64(row[3], CultureInfo.InvariantCulture), Is.EqualTo(11));
	}


	/// <summary>Tests that warnings are returned as messages, for statements with and without result sets.</summary>
	[Test]
	public async Task Execute_Warnings()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (u int unsigned)");

		SqlRun run = await _ExecuteAsync(p, "SELECT CAST('abc' AS SIGNED); SET SESSION sql_mode = ''; INSERT INTO t VALUES (-5); DROP TABLE IF EXISTS nothing; SELECT 1");
		SqlMessage[] m = run.Results.OfType<SqlMessage>().ToArray();

		Assert.That(m.Select(n => n.Statement!.Verb), Is.EqualTo(new[] { "SELECT", "INSERT", "DROP" }));
		Assert.That(m[0].Severity, Is.EqualTo(SqlMessageSeverity.WARNING));
		Assert.That(m[0].Text, Does.StartWith("1292: "));
		Assert.That(m[1].Text, Does.StartWith("1264: "));
		Assert.That(m[2].Severity, Is.EqualTo(SqlMessageSeverity.NOTICE));
	}


	/// <summary>Tests the position of errors.</summary>
	[Test]
	public async Task Execute_ErrorPosition()
	{
		MySqlBaseProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);

		SqlRun run = await _RunAsync(ip, "/set v = 5\nSELECT :v,\n  FROM dual WHER x");
		SqlError e = run.Results.OfType<SqlError>().Single();
		Assert.That(e.Position, Is.EqualTo(e.Statement!.Text.IndexOf("FROM")));

		run = await _RunAsync(ip, "SELECT * FROM missing_table");
		Assert.That(run.Results.OfType<SqlError>().Single().Position, Is.Null);
	}


	/// <summary>Tests routines with and without <c>DELIMITER</c>.</summary>
	[Test]
	public async Task Execute_Routines()
	{
		MySqlBaseProvider p = await _OpenAsync();
		SqlRun setup = await _ExecuteAsync(p, "CREATE PROCEDURE p1(x INT) BEGIN DECLARE y INT DEFAULT 0; IF x > 0 THEN SET y = x * 2; END IF; SELECT y; END;\n" +
											 "DELIMITER //\nCREATE FUNCTION f1(x INT) RETURNS INT DETERMINISTIC BEGIN RETURN x + 1; END//\nDELIMITER ;\n");
		SqlMessage[] m = setup.Results.OfType<SqlMessage>().ToArray();
		Assert.That(m.Select(n => n.Severity), Is.EqualTo(new[] { SqlMessageSeverity.INFO, SqlMessageSeverity.INFO }));
		Assert.That(m[0].Text, Does.Contain("//"));
		Assert.That(m[1].Statement!.Text, Is.EqualTo("DELIMITER ;"));

		SqlRun alone = await _ExecuteAsync(p, "DELIMITER $$");
		Assert.That(alone.Results.OfType<SqlMessage>().Single().Text, Does.Contain("$$"));

		SqlRun run = await _ExecuteAsync(p, "CALL p1(4); SELECT f1(1)");
		Assert.That(run.Tables.Select(m => Convert.ToInt64(m.Rows[0][0], CultureInfo.InvariantCulture)), Is.EqualTo(new[] { 8L, 2L }));
	}


	/// <summary>Tests transactions and the implicit commit of DDL.</summary>
	[Test]
	public async Task Execute_Transactions()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY) ENGINE = InnoDB");

		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		SqlRun run = await _RunAsync(ip, "START TRANSACTION; INSERT INTO t VALUES (1); INSERT INTO t VALUES (1); INSERT INTO t VALUES (2); ROLLBACK", new() { StopOnError = false });
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(run.Results.OfType<SqlStatementFinished>().Count(), Is.EqualTo(5));
		Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(0L));

		await _RunAsync(ip, "BEGIN; INSERT INTO t VALUES (3); COMMIT");
		Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(1L));
	}


	/// <summary>Tests explaining statements.</summary>
	[Test]
	public async Task Explain_Plan()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY, a varchar(10), KEY ix_a (a)); INSERT INTO t VALUES (1, 'x'), (2, 'y')");

		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		await _RunAsync(ip, "/set k = 1");
		SqlRun run = await _RunAsync(ip, "SELECT * FROM t a JOIN t b ON a.id = b.id WHERE a.a = 'x' ORDER BY b.a; CREATE TABLE u (id int); DELETE FROM t WHERE id = :k",
									 new() { Explain = true });

		SqlPlan[] plans = run.Results.OfType<SqlPlan>().ToArray();
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join(", ", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(plans, Has.Length.EqualTo(3));
		Assert.That(plans[0].Nodes[0].Text, Is.EqualTo("query block #1"));

		List<string> texts = [];
		void collect(SqlPlanNode n) { texts.Add(n.Text); foreach(SqlPlanNode i in n.Children) { collect(i); } }
		foreach(SqlPlanNode i in plans[0].Nodes) { collect(i); }
		Assert.That(texts, Has.Some.StartsWith("a (").And.Some.StartsWith("b ("), string.Join(" | ", texts));
		Assert.That(plans[1].Nodes, Is.Empty);
		Assert.That(plans[2].Nodes, Is.Not.Empty);
		Assert.That((await _ExecuteAsync(p, "SELECT count(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(2L));
	}


	/// <summary>Tests that a running statement is cancelled.</summary>
	[Test]
	public async Task Execute_Cancel()
	{
		MySqlBaseProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(500));

		SqlRun run = new("SELECT SLEEP(30)");
		System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
		try { await run.CollectAsync(ip.ExecuteAsync("SELECT SLEEP(30)"), cts.Token); }
		catch(OperationCanceledException) {}

		Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
		Assert.That(Convert.ToInt64((await _ExecuteAsync(p, "SELECT 1")).Tables[0].Rows[0][0], CultureInfo.InvariantCulture), Is.EqualTo(1L));
	}


	/// <summary>Tests the catalog: the server with its databases.</summary>
	[Test]
	public async Task Catalog_Databases()
	{
		MySqlBaseProvider p = await _OpenAsync();
		ICatalogItem server = p.Catalog.Items[0];
		Assert.That(server.Kind, Is.EqualTo(CatalogKind.Server));

		IReadOnlyList<ICatalogItem> dbs = await server.GetChildrenAsync();
		Assert.That(dbs.Select(m => m.Name), Does.Contain(_Database).And.Contain("information_schema"));
		Assert.That(dbs.Single(m => m.Name == "mysql").Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(dbs.Single(m => m.Name == _Database).Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.False);
	}



	/// <summary>Tests the server item and the flags of the databases.</summary>
	[Test]
	public async Task Catalog_Server()
	{
		MySqlBaseProvider p = await _OpenAsync();
		ICatalogItem server = p.Catalog.Items[0];
		Assert.That(p.Catalog.Items.Select(m => m.Kind), Is.EqualTo(new[] { CatalogKind.Server, CatalogKind.Folder, CatalogKind.Folder }), "The server, Users and Roles.");
		Assert.That(server.QualifiedName, Is.Empty);
		Assert.That((await server.GetPropertiesAsync()).Single(m => m.Key == "product").Value, Is.EqualTo(p.Features!.ToString()));

		IReadOnlyList<ICatalogItem> dbs = await server.GetChildrenAsync();
		Assert.That(dbs.Single(m => m.Name == _Database).Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.False);
		Assert.That(dbs.Single(m => m.Name == "mysql").Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.True);
		Assert.That(dbs.Single(m => m.Name == _Database).QualifiedName, Is.EqualTo(_Database));
		Assert.That(await p.Catalog.FindAsync(_Database, CatalogKind.Database), Is.SameAs(dbs.Single(m => m.Name == _Database)));

		ICatalogItem db = dbs.Single(m => m.Name == _Database);
		Assert.That(await db.GetDefinitionAsync(), Does.StartWith("CREATE DATABASE `" + _Database + "`").And.EndWith(";\n"));
		Assert.That((await db.GetPropertiesAsync()).Single(m => m.Key == "default").Value, Is.EqualTo(true));
	}


	/// <summary>Tests the folders and objects of a database.</summary>
	[Test]
	public async Task Catalog_Objects()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		ICatalogItem db = (await p.Catalog.FindAsync(_Database, CatalogKind.Database))!;
		IReadOnlyList<ICatalogItem> folders = await db.GetChildrenAsync();

		List<string> expected = ["Tables", "Views", "Functions", "Procedures", "Events"];
		if(_Flavor == MySqlBaseFlavor.MARIADB) { expected.Insert(2, "Sequences"); }
		Assert.That(folders.Select(m => m.Name), Is.EqualTo(expected));

		Assert.That((await folders[0].GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "c", "nopk", "p", "pt", "uk" }));
		Assert.That((await folders[1].GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "v" }));
		Assert.That((await folders.Single(m => m.Name == "Functions").GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "f" }));
		Assert.That((await folders.Single(m => m.Name == "Procedures").GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "pr" }));

		ICatalogItem ev = (await folders.Single(m => m.Name == "Events").GetChildrenAsync()).Single();
		Assert.That(ev.Kind, Is.EqualTo(MySqlBaseKinds.Event));
		Assert.That(ev.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		Assert.That((await ev.GetPropertiesAsync()).Single(m => m.Key == "schedule").Value, Is.EqualTo("EVERY 1 DAY"));
		Assert.That(await ev.GetDefinitionAsync(), Does.Contain("EVENT `ev`").And.Contain("DELETE FROM nopk").And.EndWith(";\n"));

		ITableItem c = (ITableItem) (await p.Catalog.FindAsync("c", CatalogKind.Table))!;
		Assert.That(c.QualifiedName, Is.EqualTo(_Database + ".c"));
		Assert.That(c.HasForeignKeys, Is.True);
		Assert.That(((ITableItem) (await p.Catalog.FindAsync("`" + _Database + "`.p", CatalogKind.Table))!).HasForeignKeys, Is.False);
		Assert.That(c.IsUpdatable, Is.True);
		Assert.That(c.Query, Is.EqualTo("SELECT * FROM " + _Database + ".c"));
		Assert.That((await c.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "Columns", "Constraints", "Indexes", "Triggers", "Referenced by" }));
		Assert.That((await ((ICatalogItem) (await p.Catalog.FindAsync("pt", CatalogKind.Table))!).GetChildrenAsync()).Select(m => m.Name), Does.Contain("Partitions"));

		ITableItem v = (ITableItem) (await p.Catalog.FindAsync(_Database + ".v", CatalogKind.View))!;
		Assert.That(v.IsUpdatable, Is.False);
		Assert.That((await v.GetColumnsAsync()).Select(m => m.Name), Is.EqualTo(new[] { "id", "code", "cid" }));

		Assert.That((await p.Catalog.FindAsync("trg", CatalogKind.Trigger))!.Parent!.Parent, Is.SameAs(c));
		Assert.That((await p.Catalog.FindAsync("f", CatalogKind.Function))!.QualifiedName, Is.EqualTo(_Database + ".f"));
		Assert.That((await p.Catalog.FindAsync("c.pid", CatalogKind.Column))!.QualifiedName, Is.EqualTo(_Database + ".c.pid"));
		Assert.That(await p.Catalog.FindAsync("nothing", CatalogKind.Table), Is.Null);
	}


	/// <summary>Tests the columns of a table: flags, defaults, generated columns and foreign keys.</summary>
	[Test]
	public async Task Catalog_Columns()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		IReadOnlyList<IColumnItem> cols = await ((ITableItem) (await p.Catalog.FindAsync("p", CatalogKind.Table))!).GetColumnsAsync();

		Assert.That(cols.Select(m => m.Name), Is.EqualTo(new[] { "id", "code", "n", "s", "d", "z", "g", "u" }));
		Assert.That(cols.Select(m => m.Ordinal), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
		Assert.That(cols[0].Flags, Is.EqualTo(CatalogItemFlag.PRIMARY_KEY | CatalogItemFlag.NOT_NULL | CatalogItemFlag.GENERATED));
		Assert.That(cols[1].Flags, Is.EqualTo(CatalogItemFlag.UNIQUE | CatalogItemFlag.NOT_NULL));
		Assert.That(cols[1].DataType, Is.EqualTo("varchar(10)"));
		Assert.That(cols.Select(m => m.Default), Is.EqualTo(new[] { null, null, "5", "'it''s'", (maria ? "current_timestamp()" : "CURRENT_TIMESTAMP"), null,
																	(maria ? "`n` * 2" : "(`n` * 2)"), (maria ? "uuid()" : "(uuid())") }));
		Assert.That(cols[6].Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(((MySqlBaseColumnItem) cols[6]).Generated, Is.EqualTo("STORED"));
		Assert.That(((MySqlBaseColumnItem) cols[0]).IsAutoIncrement, Is.True);

		Assert.That(await cols[3].GetDefinitionAsync(), Is.EqualTo("ALTER TABLE " + _Database + ".p\n    ADD COLUMN `s` varchar(20) DEFAULT 'it''s';\n"));
		Assert.That((await cols[3].GetPropertiesAsync()).Single(m => m.Key == "default").Value, Is.EqualTo("'it''s'"));

		IColumnItem pid = (await ((ITableItem) (await p.Catalog.FindAsync("c", CatalogKind.Table))!).GetColumnsAsync()).Single(m => m.Name == "pid");
		Assert.That(pid.Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);
		Assert.That(pid.ReferencedTable, Is.EqualTo(_Database + ".p"));
		Assert.That(pid.ReferencedColumn, Is.EqualTo("id"));
		Assert.That(await p.Catalog.FindAsync(pid.ReferencedTable!, CatalogKind.Table), Is.Not.Null);
	}


	/// <summary>Tests the constraints of tables.</summary>
	[Test]
	public async Task Catalog_Constraints()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		ICatalogItem table = (await p.Catalog.FindAsync("p", CatalogKind.Table))!;
		List<IConstraintItem> items = (await (await table.GetChildrenAsync()).Single(m => m.Name == "Constraints").GetChildrenAsync()).Cast<IConstraintItem>().ToList();

		Assert.That(items.Select(m => m.Name), Is.EqualTo(new[] { "PRIMARY", "uq_code", "ck_n" }));
		Assert.That(items.Select(m => m.ConstraintType), Is.EqualTo(new[] { CatalogConstraintType.PRIMARY_KEY, CatalogConstraintType.UNIQUE, CatalogConstraintType.CHECK }));
		Assert.That(items[0].IsNamed, Is.False);
		Assert.That(items[0].Columns, Is.EqualTo(new[] { "id" }));
		Assert.That(items[2].Expression, Is.EqualTo("`n` > 0"));
		Assert.That(await items[0].GetDefinitionAsync(), Is.EqualTo("ALTER TABLE " + _Database + ".p\n    ADD PRIMARY KEY (`id`);\n"));
		Assert.That(await items[1].GetDefinitionAsync(), Is.EqualTo("ALTER TABLE " + _Database + ".p\n    ADD UNIQUE KEY `uq_code` (`code`);\n"));
		Assert.That(await items[2].GetDefinitionAsync(), Does.StartWith("ALTER TABLE " + _Database + ".p\n    ADD CONSTRAINT `ck_n` CHECK ("));

		ICatalogItem c = (await p.Catalog.FindAsync("c", CatalogKind.Table))!;
		IConstraintItem fk = (await (await c.GetChildrenAsync()).Single(m => m.Name == "Constraints").GetChildrenAsync()).Cast<IConstraintItem>()
							 .Single(m => m.ConstraintType == CatalogConstraintType.FOREIGN_KEY);
		Assert.That(fk.Name, Is.EqualTo("fk_c_p"));
		Assert.That(fk.Columns, Is.EqualTo(new[] { "pid" }));
		Assert.That(fk.ReferencedTable, Is.EqualTo(_Database + ".p"));
		Assert.That(fk.ReferencedColumns, Is.EqualTo(new[] { "id" }));
		Assert.That((await fk.GetPropertiesAsync()).Single(m => m.Key == "ondelete").Value, Is.EqualTo("CASCADE"));
		Assert.That(await fk.GetDefinitionAsync(), Does.StartWith("ALTER TABLE " + _Database + ".c\n    ADD CONSTRAINT `fk_c_p` FOREIGN KEY (`pid`) REFERENCES `p` (`id`) ON DELETE CASCADE"));
	}


	/// <summary>Tests the indexes, triggers and partitions of tables.</summary>
	[Test]
	public async Task Catalog_IndexesTriggersPartitions()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		ICatalogItem c = (await p.Catalog.FindAsync("c", CatalogKind.Table))!;
		IReadOnlyList<ICatalogItem> folders = await c.GetChildrenAsync();

		IReadOnlyList<ICatalogItem> indexes = await folders.Single(m => m.Name == "Indexes").GetChildrenAsync();
		Assert.That(indexes.Select(m => m.Name), Is.EqualTo(new[] { "PRIMARY", "ix_pid" }));
		Assert.That(indexes[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY) && indexes[0].Flags.HasFlag(CatalogItemFlag.UNIQUE), Is.True);
		Assert.That(indexes[1].Flags, Is.EqualTo(CatalogItemFlag.NONE));
		Assert.That(indexes[1].QualifiedName, Is.EqualTo(_Database + ".c.ix_pid"));
		Assert.That(await indexes[1].GetDefinitionAsync(), Is.EqualTo("ALTER TABLE " + _Database + ".c\n    ADD KEY `ix_pid` (`pid`);\n"));
		Assert.That((await indexes[1].GetPropertiesAsync()).Single(m => m.Key == "columns").Value, Is.EqualTo("`pid`"));

		ICatalogItem trigger = (await folders.Single(m => m.Name == "Triggers").GetChildrenAsync()).Single();
		Assert.That(trigger.QualifiedName, Is.EqualTo(_Database + ".trg"));
		Assert.That((await trigger.GetPropertiesAsync()).Single(m => m.Key == "timing").Value, Is.EqualTo("BEFORE"));
		string? sql = await trigger.GetDefinitionAsync();
		Assert.That(sql, Does.StartWith("DELIMITER //\nCREATE DEFINER=").And.EndWith("END//\nDELIMITER ;\n"));
		Assert.That(await c.GetDefinitionAsync(), Does.StartWith("CREATE TABLE `c` (").And.Contain(";\n\nDELIMITER //\nCREATE DEFINER=").And.EndWith("DELIMITER ;\n"));

		ICatalogItem pt = (await p.Catalog.FindAsync("pt", CatalogKind.Table))!;
		IReadOnlyList<ICatalogItem> parts = await (await pt.GetChildrenAsync()).Single(m => m.Name == "Partitions").GetChildrenAsync();
		Assert.That(parts.Select(m => m.Name), Is.EqualTo(new[] { "p0", "p1" }));
		Assert.That(parts[0].Kind, Is.EqualTo(MySqlBaseKinds.Partition));
		Assert.That(await parts[1].GetDefinitionAsync(), Does.EndWith("PARTITION `p1` VALUES LESS THAN MAXVALUE\n"));
		Assert.That((await parts[0].GetPropertiesAsync()).Single(m => m.Key == "values").Value, Is.EqualTo("2000"));
	}


	/// <summary>Tests the definitions of views and routines.</summary>
	[Test]
	public async Task Catalog_Definitions()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();

		Assert.That(await (await p.Catalog.FindAsync("v", CatalogKind.View))!.GetDefinitionAsync(), Does.StartWith("CREATE ").And.Contain("VIEW `v` AS select").And.EndWith(";\n"));
		Assert.That(await (await p.Catalog.FindAsync("f", CatalogKind.Function))!.GetDefinitionAsync(), Does.Contain("FUNCTION `f`(x INT)").And.EndWith("RETURN x + 1;\n"));
		Assert.That(await (await p.Catalog.FindAsync("pr", CatalogKind.Procedure))!.GetDefinitionAsync(), Does.StartWith("DELIMITER //\n").And.Contain("PROCEDURE `pr`"));

		IReadOnlyList<CatalogProperty> props = await (await p.Catalog.FindAsync("pr", CatalogKind.Procedure))!.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "parameters").Value, Does.StartWith("IN x int").And.Contain(", OUT y int"));
		props = await (await p.Catalog.FindAsync("f", CatalogKind.Function))!.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "returns").Value, Does.StartWith("int"));
		Assert.That(props.Single(m => m.Key == "deterministic").Value, Is.EqualTo(true));

		props = await (await p.Catalog.FindAsync("p", CatalogKind.Table))!.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "engine").Value, Is.EqualTo("InnoDB"));
		Assert.That(props.Single(m => m.Key == "comment").Value, Is.EqualTo("parent"));
	}


	/// <summary>Tests the references between tables and views and the key columns.</summary>
	[Test]
	public async Task Catalog_References()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		bool usage = p.Features!.SupportsViewTableUsage;

		ICatalogItem table = (await p.Catalog.FindAsync("p", CatalogKind.Table))!;
		IReadOnlyList<IReferenceItem> refs = (await (await table.GetChildrenAsync()).Single(m => m.Name == "Referenced by").GetChildrenAsync()).Cast<IReferenceItem>().ToList();
		Assert.That(refs.Select(m => m.TargetQualifiedName), Is.EqualTo(usage ? new[] { _Database + ".v", _Database + ".c" } : new[] { _Database + ".c" }));
		Assert.That(((MySqlBaseReferenceItem) refs[^1]).Constraint, Is.EqualTo("fk_c_p"));
		Assert.That(await refs[^1].GetTargetAsync(), Is.SameAs(await p.Catalog.FindAsync("c", CatalogKind.Table)));

		ICatalogItem view = (await p.Catalog.FindAsync("v", CatalogKind.View))!;
		IReadOnlyList<ICatalogItem> folders = await view.GetChildrenAsync();
		if(usage)
		{
			Assert.That((await folders.Single(m => m.Name == "Uses").GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "c", "p" }));
		}
		else { Assert.That(folders.Select(m => m.Name), Is.EqualTo(new[] { "Columns" })); }

		Assert.That(await ((ITableItem) table).GetKeyColumnsAsync(), Is.EqualTo(new[] { "id" }));
		Assert.That(await ((ITableItem) (await p.Catalog.FindAsync("uk", CatalogKind.Table))!).GetKeyColumnsAsync(), Is.EqualTo(new[] { "a", "c" }));
		Assert.That(await ((ITableItem) (await p.Catalog.FindAsync("nopk", CatalogKind.Table))!).GetKeyColumnsAsync(), Is.Empty);
		Assert.That(await ((ITableItem) view).GetKeyColumnsAsync(), Is.Empty);
	}


	/// <summary>Tests the auto completion cache: other databases are only read when a qualified name names them.</summary>
	[Test]
	public async Task Catalog_CompletionOnDemand()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		string other = (_Database + "_b");
		await _ExecuteAsync(p, "CREATE DATABASE " + other + "; CREATE TABLE " + other + ".remote (x int)");
		try
		{
			SqlCatalogCache cache = new(p.Catalog);
			IReadOnlyList<ICatalogItem> objects = await cache.GetObjectsAsync();
			Assert.That(objects.Select(m => m.Name), Does.Contain("p").And.Contain("v").And.Contain("f").And.Not.Contain("remote"));
			Assert.That((await cache.GetContainersAsync()).Select(m => m.Name), Does.Contain(other));
			Assert.That(await cache.FindObjectAsync(["remote"]), Is.Null);

			ICatalogItem? remote = await cache.FindObjectAsync([other, "remote"], SqlCatalogCache.IsRelation);
			Assert.That(remote!.QualifiedName, Is.EqualTo(other + ".remote"));
			Assert.That((await cache.GetColumnsAsync(remote)).Select(m => m.Name), Is.EqualTo(new[] { "x" }));
			Assert.That(await cache.FindObjectAsync(["remote"]), Is.SameAs(remote));

			ICatalogItem mysql = (await cache.FindContainerAsync(["mysql"]))!;
			Assert.That((await cache.GetObjectsAsync(mysql)).Select(m => m.Name), Does.Contain("user"));
		}
		finally { await _ExecuteAsync(p, "DROP DATABASE " + other); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: editing                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the conversion of edited texts.</summary>
	[Test]
	public void Edit_ParseValue()
	{
		CultureInfo de = CultureInfo.GetCultureInfo("de-AT");
		SqlColumn time = new(0, "t", "TIME", typeof(TimeSpan));
		SqlColumn bit = new(0, "b", "BIT", typeof(ulong));

		Assert.That(_Language.ParseValue("-12:30", time, de), Is.EqualTo(new TimeSpan(-12, -30, 0)));
		Assert.That(_Language.ParseValue("838:59:59", time, de), Is.EqualTo(new TimeSpan(838, 59, 59)));
		Assert.That(_Language.ParseValue("1 02:00:00.5", time, de), Is.EqualTo(new TimeSpan(0, 26, 0, 0, 500)));
		Assert.That(() => _Language.ParseValue("839:00:00", time, de), Throws.InstanceOf<FormatException>());
		Assert.That(() => _Language.ParseValue("10:60", time, de), Throws.InstanceOf<FormatException>());
		Assert.That(_Language.ParseValue("b'101'", bit, de), Is.EqualTo(5UL));
		Assert.That(_Language.ParseValue("0b11", bit, de), Is.EqualTo(3UL));
		Assert.That(_Language.ParseValue("0x1F", bit, de), Is.EqualTo(31UL));
		Assert.That(_Language.ParseValue("7", bit, de), Is.EqualTo(7UL));
		Assert.That(() => _Language.ParseValue("b'102'", bit, de), Throws.InstanceOf<FormatException>());
		Assert.That(_Language.ParseValue("18446744073709551615", new SqlColumn(0, "u", "BIGINT", typeof(ulong)), de), Is.EqualTo(ulong.MaxValue));
		Assert.That(() => _Language.ParseValue("-1", new SqlColumn(0, "u", "SMALLINT", typeof(ushort)), de), Throws.InstanceOf<FormatException>());
		Assert.That(_Language.ParseValue("1,25", new SqlColumn(0, "d", "DECIMAL", typeof(decimal)), de), Is.EqualTo(1.25m));
		Assert.That(_Language.ParseValue("03.04.2024", new SqlColumn(0, "d", "DATE", typeof(DateTime)), de), Is.EqualTo(new DateTime(2024, 4, 3)));
		Assert.That(_Language.ParseValue("1", new SqlColumn(0, "b", "BOOL", typeof(bool)), de), Is.True);
		Assert.That(_Language.ParseValue("x,y", new SqlColumn(0, "s", "SET", typeof(string)), de), Is.EqualTo("x,y"));
	}


	/// <summary>Tests editing a table with a primary key: values of many types, a row inserted without its
	///          <c>AUTO_INCREMENT</c> key and generated columns.</summary>
	[Test]
	public async Task Edit_Types()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int AUTO_INCREMENT PRIMARY KEY, n int DEFAULT 7, u bigint unsigned, de decimal(10,2), f double, bt bit(3), " +
							   "dt date, ts datetime(3), tm time, yr year, s varchar(20), e enum('a','b'), st set('x','y'), b varbinary(4), d int AS (n * 2)); " +
							   "INSERT INTO t (n, u, de, f, bt, dt, ts, tm, yr, s, e, st, b) VALUES (1, 1, 1.25, 0.5, b'101', '2024-01-02', '2024-01-02 03:04:05.678', " +
							   "'-12:30:00', 2024, 'one', 'a', 'x', x'0102')");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		SqlTable table = (await _RunAsync(ip, "SELECT * FROM t")).Tables.Single();
		SqlEditTarget target = await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		Assert.That(target.IsEditable && target.CanInsert, Is.True, target.RestrictionText);
		Assert.That(target.Note, Is.Null);
		Assert.That(target.Columns[^1].Restriction, Is.EqualTo(SqlEditRestriction.GENERATED));
		Assert.That(target.Columns.Take(14).All(m => m.Restriction == SqlEditRestriction.NONE), Is.True);

		CultureInfo de = CultureInfo.GetCultureInfo("de-AT");
		SqlTableChanges changes = new(target);
		void set(SqlEditRow r, string column, string text)
		{
			int i = table.Columns.Single(m => m.Name == column).Ordinal;
			changes.SetValue(r, i, ip.Language.ParseValue(text, table.Columns[i], de));
		}
		SqlEditRow row = changes.Rows[0];
		set(row, "n", "3");
		set(row, "u", "18446744073709551615");
		set(row, "de", "2,5");
		set(row, "f", "0,25");
		set(row, "bt", "b'011'");
		set(row, "dt", "03.04.2024");
		set(row, "ts", "2024-04-03 10:11:12.5");
		set(row, "tm", "100:00:01");
		set(row, "yr", "2025");
		set(row, "s", "O'Brien \\ x");
		set(row, "e", "b");
		set(row, "st", "x,y");
		set(row, "b", "0x0a0b");
		SqlEditRow added = changes.AddRow();
		set(added, "s", "two");

		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(changes.HasChanges, Is.False);
		Assert.That(changes.Rows[0][^1], Is.EqualTo(6), "The generated column is read back.");
		Assert.That(changes.Rows[1][0], Is.EqualTo(2), "The key of the inserted row is read back.");
		Assert.That(changes.Rows[1][1], Is.EqualTo(7), "The default of the inserted row is read back.");
		Assert.That(changes.Rows[1][^1], Is.EqualTo(14));

		SqlTable check = (await _RunAsync(ip, "SELECT n, u, de, f, bt + 0, dt, ts, tm, yr, s, e, st, HEX(b) FROM t WHERE id = 1")).Tables.Single();
		object?[] values = check.Rows[0];
		Assert.That(values[..4], Is.EqualTo(new object?[] { 3, ulong.MaxValue, 2.5m, 0.25 }));
		Assert.That(Convert.ToInt64(values[4]), Is.EqualTo(3));
		Assert.That(values[5..9], Is.EqualTo(new object?[] { new DateTime(2024, 4, 3), new DateTime(2024, 4, 3, 10, 11, 12, 500), new TimeSpan(100, 0, 1), 2025 }));
		Assert.That(values[9..], Is.EqualTo(new object?[] { "O'Brien \\ x", "b", "x,y", "0A0B" }));

		changes.DeleteRow(changes.Rows[1]);
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That((await _RunAsync(ip, "SELECT COUNT(*) FROM t")).Tables[0].Rows[0][0], Is.EqualTo(1L));
	}


	/// <summary>Tests editing a table without key by the values of its rows, with <c>LIMIT 1</c>.</summary>
	[Test]
	public async Task Edit_WithoutKey()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE heap (a int, b varchar(10), f double, j json); " +
							   "INSERT INTO heap VALUES (1, 'x', 0.1, '{}'), (1, 'x', 0.1, '{}'), (2, NULL, NULL, NULL)");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		SqlCatalogCache cache = new(p.Catalog);

		SqlTable part = (await _RunAsync(ip, "SELECT a FROM heap")).Tables.Single();
		Assert.That((await ip.GetEditTargetAsync(part, cache)).Restriction, Is.EqualTo(SqlEditRestriction.NO_KEY));

		SqlTable table = (await _RunAsync(ip, "SELECT * FROM heap ORDER BY a")).Tables.Single();
		SqlEditTarget target = await ip.GetEditTargetAsync(table, cache);
		Assert.That(target.IsEditable && target.CanInsert && target.CanDelete, Is.True, target.RestrictionText);
		Assert.That(target.Note, Is.Not.Null);
		Assert.That(target.Tables[0].LimitClause, Is.EqualTo("LIMIT 1"));
		string[] compared = ((_Flavor == MySqlBaseFlavor.MARIADB) ? ["a", "b", "j"] : ["a", "b"]);
		Assert.That(target.Tables[0].KeyColumns, Is.EqualTo(compared), "Floating point columns and JSON of MySQL are not compared; JSON of MariaDB is text.");

		SqlTableChanges changes = new(target);
		changes.SetValue(changes.Rows[0], 1, "y");
		changes.SetValue(changes.Rows[2], 1, "z");
		Assert.That(changes.GetScript(ip.Language), Does.Contain("WHERE a = 1 AND b = 'x'").And.Contain("WHERE a = 2 AND b IS NULL").And.Not.Contain("f = ").And.Contain(" LIMIT 1;" + Environment.NewLine));
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That((await _RunAsync(ip, "SELECT GROUP_CONCAT(b ORDER BY b) FROM heap")).Tables[0].Rows[0][0], Is.EqualTo("x,y,z"));

		changes.DeleteRow(changes.Rows[1]);
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That((await _RunAsync(ip, "SELECT GROUP_CONCAT(b ORDER BY b) FROM heap")).Tables[0].Rows[0][0], Is.EqualTo("y,z"));
	}


	/// <summary>Tests that a row changed since it has been read is a conflict, and that it is read again.</summary>
	[Test]
	public async Task Edit_Conflict()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY, s varchar(10)); INSERT INTO t VALUES (1, 'one')");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		SqlTable table = (await _RunAsync(ip, "SELECT * FROM t")).Tables.Single();
		SqlTableChanges changes = new(await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog)));

		await _RunAsync(ip, "UPDATE t SET s = 'other'");
		changes.SetValue(changes.Rows[0], 1, "mine");
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(changes.Rows[0].IsConflict, Is.True);

		Assert.That(await ip.ResolveConflictsAsync(changes, true), Is.EqualTo(1));
		Assert.That(changes.Rows[0].Original![1], Is.EqualTo("other"));
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That((await _RunAsync(ip, "SELECT s FROM t")).Tables[0].Rows[0][0], Is.EqualTo("mine"));
	}


	/// <summary>Tests that results of views and of expressions cannot be edited.</summary>
	[Test]
	public async Task Edit_ViewsAndExpressions()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (id int PRIMARY KEY, s varchar(10)); CREATE VIEW v AS SELECT * FROM t; INSERT INTO t VALUES (1, 'one')");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		SqlCatalogCache cache = new(p.Catalog);

		Assert.That((await ip.GetEditTargetAsync((await _RunAsync(ip, "SELECT * FROM v")).Tables.Single(), cache)).Restriction, Is.EqualTo(SqlEditRestriction.VIEW));
		Assert.That((await ip.GetEditTargetAsync((await _RunAsync(ip, "SELECT 1 + 1")).Tables.Single(), cache)).Restriction, Is.EqualTo(SqlEditRestriction.EXPRESSION));

		SqlEditTarget target = await ip.GetEditTargetAsync((await _RunAsync(ip, "SELECT id, UPPER(s) AS u, s FROM t")).Tables.Single(), cache);
		Assert.That(target.Columns.Select(m => m.Restriction), Is.EqualTo(new[] { SqlEditRestriction.NONE, SqlEditRestriction.EXPRESSION, SqlEditRestriction.NONE }));
	}


	/// <summary>Tests the bulk insert with <c>INSERT</c> statements of many rows.</summary>
	[Test]
	public async Task Bulk_Insert()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE target (x int, n decimal(10,1), tm time, s text, ts datetime, b varbinary(4))");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);

		System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync("target", ["x", "n", "tm", "s", "ts", "b"]))
		{
			Assert.That(bulk, Is.InstanceOf<MySqlBaseBulkInsert>());
			for(int i = 0; i < 20000; i++)
			{
				await bulk.WriteAsync([i, (i + 0.5m), TimeSpan.FromHours(i % 30), ((i == 7) ? "it's a \\ \"test\"\n" : null), new DateTime(2024, 1, 2, 3, 4, 5), new byte[] { 1, 2 }]);
			}
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(20000));
		}
		watch.Stop();
		TestContext.Out.WriteLine("20,000 rows in " + watch.ElapsedMilliseconds + " ms");
		Assert.That(p.Transaction, Is.Null);

		SqlTable check = (await _RunAsync(ip, "SELECT COUNT(*), SUM(n), MAX(tm), (SELECT s FROM target WHERE x = 7), COUNT(s), MIN(ts), HEX(MIN(b)) FROM target")).Tables.Single();
		Assert.That(check.Rows[0], Is.EqualTo(new object?[] { 20000L, 200000000m, new TimeSpan(29, 0, 0), "it's a \\ \"test\"\n", 1L, new DateTime(2024, 1, 2, 3, 4, 5), "0102" }));
	}


	/// <summary>Tests that a failed batch of a bulk insert in an open transaction does not end the transaction.</summary>
	[Test]
	public async Task Bulk_FailedBatch()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE target (x int PRIMARY KEY)");
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		ip.TransactionMode = SqlTransactionMode.MANUAL;
		await _RunAsync(ip, "INSERT INTO target VALUES (100)");

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync("target", ["x"], new SqlBulkOptions() { BatchSize = 2 }))
		{
			await bulk.WriteAsync([1]);
			await bulk.WriteAsync([2]);
			await bulk.WriteAsync([3]);
			Assert.That(async () => await bulk.WriteAsync([100]), Throws.InstanceOf<SqlBulkInsertException>());
			Assert.That(bulk.RowCount, Is.EqualTo(2));
		}

		Assert.That(p.Transaction, Is.Not.Null);
		Assert.That((await _RunAsync(ip, "SELECT COUNT(*) FROM target")).Tables[0].Rows[0][0], Is.EqualTo(3L));
		await p.RollbackAsync();
		Assert.That((await _RunAsync(ip, "SELECT COUNT(*) FROM target")).Tables[0].Rows[0][0], Is.EqualTo(0L));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: export and import                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a database exported and imported into another database has the same objects and rows: strings with
	///          escapes, binary values, bits, JSON, dates, times stamps in UTC, negative times, numbers, ENUM, SET, spatial values,
	///          zero dates, a zero auto increment value, generated and invisible columns; triggers do not change the rows; views are
	///          created after the views they use.</summary>
	[Test]
	public async Task Export_RoundTrip()
	{
		MySqlBaseProvider p = await _OpenAsync();
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		await _ExecuteAsync(p, "SET SESSION sql_mode = 'NO_AUTO_VALUE_ON_ZERO';\n" +
							   "CREATE TABLE d (id INT AUTO_INCREMENT PRIMARY KEY, s VARCHAR(50), t TEXT, b VARBINARY(10), bt BIT(5), j JSON, dt DATETIME(3), ts TIMESTAMP NULL, " +
							   "tm TIME, dc DECIMAL(12,3), db DOUBLE, fl FLOAT, e ENUM('a','b'), st SET('x','y'), g POINT, gen DECIMAL(13,3) AS (dc * 2) STORED, inv INT INVISIBLE DEFAULT 7, z DATE);\n" +
							   "INSERT INTO d (id, s, t, b, bt, j, dt, ts, tm, dc, db, fl, e, st, g, inv, z) VALUES " +
							   "(0, 'it''s \\\\ \"q\" ä€😀', 'line1\\nline2\\r\\0end\\Z', 0x00FF275C, b'10101', '{\"a\": [1, 2]}', '2024-02-03 04:05:06.789', '2024-06-01 12:00:00', '-838:59:59', " +
							   "-123456789.125, 0.1, 1.5, 'b', 'x,y', ST_GeomFromText('POINT(1 2)'), 9, '0000-00-00'),\n" +
							   "(NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL),\n" +
							   "(5, '', '', X'', b'0', '[]', '1000-01-01 00:00:00', '1970-01-02 00:00:00', '838:59:59', 0, 1e300, -2.5e-5, 'a', '', NULL, DEFAULT, '9999-12-31');\n" +
							   "CREATE TABLE c (id INT PRIMARY KEY, did INT, CONSTRAINT fk_c_d FOREIGN KEY (did) REFERENCES d (id));\n" +
							   "INSERT INTO c VALUES (1, 0), (2, 5);\n" +
							   "CREATE TRIGGER trg BEFORE INSERT ON d FOR EACH ROW SET NEW.s = CONCAT(NEW.s, '!');\n" +
							   "CREATE VIEW b AS SELECT id, s FROM d;\n" +
							   "CREATE VIEW a AS SELECT id FROM b;\n" +
							   "CREATE FUNCTION f(x INT) RETURNS INT DETERMINISTIC RETURN x + 1;\n" +
							   "DELIMITER //\n" +
							   "CREATE PROCEDURE pr(IN x INT) BEGIN DECLARE y INT; SET y = x * 2; SELECT y; END//\n" +
							   "DELIMITER ;\n" +
							   "CREATE EVENT ev ON SCHEDULE EVERY 1 DAY DISABLE DO DELETE FROM c" +
							   (maria ? ";\nCREATE SEQUENCE sq START WITH 10;\nSELECT NEXTVAL(sq)" : string.Empty));

		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		MySqlBaseExportOptions options = new();
		options.Items.Add((await p.Catalog.FindAsync(_Database, CatalogKind.Database))!);
		string script = await new MySqlBaseExporter(p.Catalog, options).GetScriptAsync();
		TestContext.Out.WriteLine(script);

		Assert.That(script, Does.Not.Contain("USE ").And.Not.Contain("DEFINER=").And.Not.Contain("CREATE DATABASE"));
		Assert.That(script.IndexOf("CREATE ALGORITHM", StringComparison.Ordinal), Is.LessThan(script.IndexOf("VIEW `a`", StringComparison.Ordinal)));
		Assert.That(script.IndexOf("VIEW `b`", StringComparison.Ordinal), Is.LessThan(script.IndexOf("VIEW `a`", StringComparison.Ordinal)));
		Assert.That(script.IndexOf("INSERT INTO `d`", StringComparison.Ordinal), Is.LessThan(System.Text.RegularExpressions.Regex.Match(script, "TRIGGER `?trg`? ").Index));
		Assert.That(script, Does.Contain("INSERT INTO `d` (`id`, `s`, `t`, `b`, `bt`, `j`, `dt`, `ts`, `tm`, `dc`, `db`, `fl`, `e`, `st`, `g`, `inv`, `z`) VALUES"));
		Assert.That(script, Does.Contain("'line1\\nline2\\r\\0end\\Z'").And.Contain("X'00FF275C'").And.Contain("b'10101'"));

		object?[] before = (await catalog._QueryAsync("SELECT @@SESSION.sql_mode, @@SESSION.time_zone, @@SESSION.foreign_key_checks, DATABASE()", CancellationToken.None))[0];
		string target = (_Database + "_import");
		await _ExecuteAsync(p, "CREATE DATABASE " + target);
		try
		{
			MySqlBaseScriptResult result = await new MySqlBaseImporter(p.Catalog).ExecuteScriptAsync(script, new() { Database = target });
			Assert.That(result.Errors.Select(m => m.Message), Is.Empty);
			Assert.That(result.Stopped, Is.False);
			Assert.That(result.Skipped, Is.GreaterThan(0));
			Assert.That((await catalog._QueryAsync("SELECT @@SESSION.sql_mode, @@SESSION.time_zone, @@SESSION.foreign_key_checks, DATABASE()", CancellationToken.None))[0], Is.EqualTo(before));

			string _Rows(string database) => ("SELECT id, s, t, HEX(b), BIN(bt + 0), CAST(j AS CHAR), CAST(dt AS CHAR), CAST(ts AS CHAR), CAST(tm AS CHAR), CAST(dc AS CHAR), " +
											  "CAST(db AS CHAR), CAST(fl AS CHAR), e, st, ST_AsText(g), gen, inv, CAST(z AS CHAR) FROM " + database + ".d ORDER BY id");
			List<object?[]> expected = await catalog._QueryAsync(_Rows(_Database), CancellationToken.None);
			Assert.That(expected, Has.Count.EqualTo(3));
			Assert.That(await catalog._QueryAsync(_Rows(target), CancellationToken.None), Is.EqualTo(expected));
			Assert.That(await catalog._QueryAsync("SELECT * FROM " + target + ".c ORDER BY id", CancellationToken.None), Is.EqualTo(await catalog._QueryAsync("SELECT * FROM " + _Database + ".c ORDER BY id", CancellationToken.None)));

			string _Objects(string database) => ("SELECT (SELECT GROUP_CONCAT(TABLE_NAME, ':', TABLE_TYPE ORDER BY TABLE_NAME) FROM information_schema.TABLES WHERE TABLE_SCHEMA = '" + database + "'), " +
												 "(SELECT GROUP_CONCAT(ROUTINE_NAME ORDER BY ROUTINE_NAME) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = '" + database + "'), " +
												 "(SELECT GROUP_CONCAT(TRIGGER_NAME) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA = '" + database + "'), " +
												 "(SELECT GROUP_CONCAT(EVENT_NAME, ':', STATUS) FROM information_schema.EVENTS WHERE EVENT_SCHEMA = '" + database + "')");
			Assert.That((await catalog._QueryAsync(_Objects(target), CancellationToken.None))[0], Is.EqualTo((await catalog._QueryAsync(_Objects(_Database), CancellationToken.None))[0]));

			if(maria) { Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT NEXTVAL(" + target + ".sq)", CancellationToken.None))[0][0]), Is.GreaterThan(10)); }

			await _ExecuteAsync(p, "INSERT INTO " + target + ".d (s) VALUES ('x')");
			Assert.That((await catalog._QueryAsync("SELECT s FROM " + target + ".d WHERE s LIKE 'x%'", CancellationToken.None))[0][0], Is.EqualTo("x!"));
		}
		finally { await _ExecuteAsync(p, "DROP DATABASE IF EXISTS " + target); }
	}


	/// <summary>Tests the options of the export: structure, data, DROP, definers, CREATE DATABASE, rows per INSERT and single
	///          objects.</summary>
	[Test]
	public async Task Export_Options()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		await _ExecuteAsync(p, "INSERT INTO nopk VALUES (1, 'a'), (2, 'b'), (3, 'c'), (4, 'd'), (5, 'e')");
		ICatalogItem db = (await p.Catalog.FindAsync(_Database, CatalogKind.Database))!;

		async Task<string> _ExportAsync(Action<MySqlBaseExportOptions> setup, params ICatalogItem[] items)
		{
			MySqlBaseExportOptions options = new();
			options.Items.AddRange(items);
			setup(options);
			return await new MySqlBaseExporter(p.Catalog, options).GetScriptAsync();
		}

		string structure = await _ExportAsync(m => m.Data = false, db);
		Assert.That(structure, Does.Contain("CREATE TABLE `p`").And.Contain("CREATE TABLE `pt`").And.Contain("PROCEDURE `pr`").And.Contain("EVENT `ev`").And.Match("TRIGGER `?trg`? "));
		Assert.That(structure, Does.Not.Contain("INSERT INTO").And.Not.Contain("DROP "));
		Assert.That(structure, Does.Contain("DELIMITER ;;\n").And.Contain("END;;\nDELIMITER ;\n"));
		Assert.That(structure, Does.Contain("SET SESSION sql_mode = @rqoon_sql_mode"));

		string data = await _ExportAsync(m => { m.Structure = false; m.RowsPerInsert = 2; }, db);
		Assert.That(data, Does.Not.Contain("CREATE "));
		Assert.That(data.Split("INSERT INTO `nopk`").Length - 1, Is.EqualTo(3));
		Assert.That(data, Does.Contain("    (5, 'e');"));

		string drop = await _ExportAsync(m => { m.Drop = true; m.Definers = true; m.CreateDatabase = true; m.Triggers = false; }, db);
		Assert.That(drop, Does.Contain("CREATE DATABASE IF NOT EXISTS `" + _Database + "`").And.Contain("USE `" + _Database + "`;"));
		Assert.That(drop, Does.Contain("DROP TABLE IF EXISTS `p`;").And.Contain("DROP VIEW IF EXISTS `v`;").And.Contain("DROP EVENT IF EXISTS `ev`;"));
		Assert.That(drop.IndexOf("DROP VIEW IF EXISTS `v`", StringComparison.Ordinal), Is.LessThan(drop.IndexOf("DROP TABLE IF EXISTS `p`", StringComparison.Ordinal)));
		Assert.That(drop, Does.Contain("DEFINER=").And.Not.Match("TRIGGER `?trg`? "));

		string one = await _ExportAsync(m => {}, (await p.Catalog.FindAsync("nopk", CatalogKind.Table))!);
		Assert.That(one, Does.Contain("CREATE TABLE `nopk`").And.Contain("INSERT INTO `nopk`").And.Not.Contain("CREATE TABLE `p`"));
		Assert.That(one, Does.StartWith("-- " + (_Flavor == MySqlBaseFlavor.MARIADB ? "MariaDB" : "MySQL") + " export of `" + _Database + "`"));
	}


	/// <summary>Tests the import of scripts: errors with and without stop, DELIMITER, user variables, question marks in strings,
	///          transactions that the script leaves open, and the restored settings.</summary>
	[Test]
	public async Task Import_Script()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		MySqlBaseImporter importer = new(p.Catalog);
		object?[] before = (await catalog._QueryAsync("SELECT @@SESSION.sql_mode, @@SESSION.foreign_key_checks, @@SESSION.autocommit", CancellationToken.None))[0];

		string script = "CREATE TABLE t (x INT PRIMARY KEY, s VARCHAR(20));\n" +
						"SET @v := 3;\n" +
						"INSERT INTO t VALUES (1, '?'), (2, 'a?b'), (@v, NULL);\n" +
						"INSERT INTO t VALUES (1, 'duplicate');\n" +
						"-- comment\n" +
						"DELIMITER $$\n" +
						"CREATE PROCEDURE pr() BEGIN INSERT INTO t VALUES (10, 'p'); END$$\n" +
						"DELIMITER ;\n" +
						"CALL pr();\n" +
						"SET SESSION sql_mode = 'ANSI_QUOTES', foreign_key_checks = 0, autocommit = 0;\n" +
						"INSERT INTO t VALUES (20, 'open');\n";

		MySqlBaseScriptResult stop = await importer.ExecuteScriptAsync(script);
		Assert.That(stop.Stopped, Is.True);
		Assert.That(stop.Executed, Is.EqualTo(3));
		Assert.That(stop.Errors.Single().Number, Is.EqualTo(4));
		Assert.That(stop.Errors.Single().Line, Is.EqualTo(4));
		Assert.That(stop.Errors.Single().Message, Does.Contain("Duplicate"));
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT COUNT(*) FROM t", CancellationToken.None))[0][0]), Is.EqualTo(3));

		await _ExecuteAsync(p, "DROP TABLE t");
		MySqlBaseScriptResult all = await importer.ExecuteScriptAsync(script, new() { StopOnError = false });
		Assert.That(all.Stopped, Is.False);
		Assert.That(all.Statements, Is.EqualTo(10));
		Assert.That(all.Skipped, Is.EqualTo(2));
		foreach(MySqlBaseScriptError i in all.Errors) { TestContext.Out.WriteLine(i.Number + ": " + i.Message + " / " + i.Statement); }
		Assert.That(all.Executed, Is.EqualTo(7));
		Assert.That(all.Errors, Has.Count.EqualTo(1));
		Assert.That((await catalog._QueryAsync("SELECT x, s FROM t ORDER BY x", CancellationToken.None)).Select(m => MySqlBaseCatalog._String(m[1])),
					Is.EqualTo(new[] { "?", "a?b", null, "p", "open" }));
		Assert.That((await catalog._QueryAsync("SELECT @@SESSION.sql_mode, @@SESSION.foreign_key_checks, @@SESSION.autocommit", CancellationToken.None))[0], Is.EqualTo(before));

		MySqlBaseScriptResult rolledBack = await importer.ExecuteScriptAsync("START TRANSACTION;\nINSERT INTO t VALUES (30, 'x');\nINSERT INTO t VALUES (30, 'y');\n");
		Assert.That(rolledBack.Stopped, Is.True);
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT COUNT(*) FROM t WHERE x = 30", CancellationToken.None))[0][0]), Is.EqualTo(0));

		await _ExecuteAsync(p, "CREATE DATABASE " + _Database + "_other");
		try
		{
			MySqlBaseScriptResult other = await importer.ExecuteScriptAsync("CREATE TABLE o (x INT);", new() { Database = _Database + "_other" });
			Assert.That(other.Errors, Is.Empty);
			Assert.That(await catalog._QueryAsync("SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = '" + _Database + "_other'", CancellationToken.None),
						Has.Count.EqualTo(1));
			Assert.That(MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT DATABASE()", CancellationToken.None))[0][0]), Is.EqualTo(_Database));
		}
		finally { await _ExecuteAsync(p, "DROP DATABASE IF EXISTS " + _Database + "_other"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: actions                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which actions the items have and their statements.</summary>
	[Test]
	public async Task Actions_Available()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		ICatalog catalog = p.Catalog;
		string db = _Database;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);

		ICatalogItem database = (await catalog.Items[0].GetChildrenAsync()).Single(m => m.Name == db);
		Assert.That(database.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop" }));
		Assert.That(database.Actions[0].GetSql(database), Is.EqualTo("DROP DATABASE " + db));
		Assert.That((await catalog.Items[0].GetChildrenAsync()).Single(m => m.Name == "mysql").Actions, Is.Empty);
		Assert.That((await catalog.FindAsync("information_schema.TABLES", CatalogKind.View))!.Actions, Is.Empty);

		ICatalogItem t = (await catalog.FindAsync("p", CatalogKind.Table))!;
		Assert.That(t.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "truncate", "analyze", "optimize", "check" }));
		Assert.That(_Action(t, "drop").GetSql(t), Is.EqualTo("DROP TABLE " + db + ".p"));
		Assert.That(_Action(t, "truncate").GetSql(t), Is.EqualTo("TRUNCATE TABLE " + db + ".p"));
		Assert.That(_Action(t, "optimize").GetSql(t), Is.EqualTo("OPTIMIZE TABLE " + db + ".p"));
		Assert.That(_Action(t, "drop").Options.HasFlag(CatalogActionOption.DESTRUCTIVE | CatalogActionOption.CONFIRM), Is.True);

		ICatalogItem v = (await catalog.FindAsync("v", CatalogKind.View))!;
		Assert.That(v.Actions.Select(m => m.GetSql(v)), Is.EqualTo(new[] { "DROP VIEW " + db + ".v" }));
		Assert.That((await _ChildAsync(v, "Columns", "code")).Actions, Is.Empty);

		Assert.That(_Action(await _ChildAsync(t, "Columns", "code"), "drop").GetSql(await _ChildAsync(t, "Columns", "code")), Is.EqualTo("ALTER TABLE " + db + ".p DROP COLUMN `code`"));

		ICatalogItem c = (await catalog.FindAsync("c", CatalogKind.Table))!;
		ICatalogItem fk = await _ChildAsync(c, "Constraints", "fk_c_p");
		Assert.That(fk.Actions.Single().GetSql(fk), Is.EqualTo("ALTER TABLE " + db + ".c DROP FOREIGN KEY `fk_c_p`"));
		ICatalogItem ck = await _ChildAsync(t, "Constraints", "ck_n");
		Assert.That(ck.Actions.Single().GetSql(ck), Is.EqualTo("ALTER TABLE " + db + ".p " + (maria ? "DROP CONSTRAINT" : "DROP CHECK") + " `ck_n`"));
		ICatalogItem uq = await _ChildAsync(t, "Constraints", "uq_code");
		Assert.That(uq.Actions.Single().GetSql(uq), Is.EqualTo("ALTER TABLE " + db + ".p DROP INDEX `uq_code`"));

		ICatalogItem pk = await _ChildAsync(c, "Indexes", "PRIMARY");
		Assert.That(pk.Actions.Select(m => m.GetSql(pk)), Is.EqualTo(new[] { "ALTER TABLE " + db + ".c DROP PRIMARY KEY" }));
		ICatalogItem ix = await _ChildAsync(c, "Indexes", "ix_pid");
		Assert.That(ix.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", (maria ? "ignore" : "invisible") }));
		Assert.That(ix.Actions[1].GetSql(ix), Is.EqualTo("ALTER TABLE " + db + ".c ALTER INDEX `ix_pid` " + (maria ? "IGNORED" : "INVISIBLE")));

		ICatalogItem trg = await _ChildAsync(c, "Triggers", "trg");
		Assert.That(trg.Actions.Select(m => m.GetSql(trg)), Is.EqualTo(new[] { "DROP TRIGGER " + db + ".trg" }));

		ICatalogItem ev = (await catalog.FindAsync("ev", MySqlBaseKinds.Event))!;
		Assert.That(ev.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "enable" }));
		Assert.That(ev.Actions[1].GetSql(ev), Is.EqualTo("ALTER EVENT " + db + ".ev ENABLE"));

		ICatalogItem f = (await catalog.FindAsync("f", CatalogKind.Function))!;
		Assert.That(f.Actions.Select(m => m.GetSql(f)), Is.EqualTo(new[] { "DROP FUNCTION " + db + ".f" }));
		ICatalogItem pr = (await catalog.FindAsync("pr", CatalogKind.Procedure))!;
		Assert.That(pr.Actions.Select(m => m.GetSql(pr)), Is.EqualTo(new[] { "DROP PROCEDURE " + db + ".pr" }));

		ICatalogItem part = await _ChildAsync((await catalog.FindAsync("pt", CatalogKind.Table))!, "Partitions", "p0");
		Assert.That(part.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "truncate", "analyze", "optimize", "check", "rebuild" }));
		Assert.That(_Action(part, "drop").GetSql(part), Is.EqualTo("ALTER TABLE " + db + ".pt DROP PARTITION `p0`"));
		Assert.That(_Action(part, "rebuild").GetSql(part), Is.EqualTo("ALTER TABLE " + db + ".pt REBUILD PARTITION `p0`"));
	}


	/// <summary>Tests executing actions and their notices.</summary>
	[Test]
	public async Task Actions_Execute()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		await _ExecuteAsync(p, "INSERT INTO p (code) VALUES ('a'); INSERT INTO c VALUES (1, 1); INSERT INTO nopk VALUES (1, 'x'); INSERT INTO pt VALUES (1, 1500), (2, 2500)");

		ICatalogItem t = (await catalog.FindAsync("p", CatalogKind.Table))!;
		string? notice = await _Action(t, "drop").GetNoticeAsync(t);
		Assert.That(notice, Does.Contain("• " + _Database + ".c"));
		if(maria) { Assert.That(notice, Does.Not.Contain(".v")); } else { Assert.That(notice, Does.Contain("• " + _Database + ".v")); }
		Assert.That(await _Action((await catalog.FindAsync("nopk", CatalogKind.Table))!, "drop").GetNoticeAsync((await catalog.FindAsync("nopk", CatalogKind.Table))!), Is.Null);

		ICatalogItem database = (await catalog.Items[0].GetChildrenAsync()).Single(m => m.Name == _Database);
		Assert.That(await database.Actions[0].GetNoticeAsync(database), Does.Contain(": 5 tables, 1 views, 2 functions and procedures, 1 events.").And.Contain("default database"));

		foreach(string i in new[] { "analyze", "optimize", "check" }) { await _Action(t, i).ExecuteAsync(t); }

		ICatalogItem nopk = (await catalog.FindAsync("nopk", CatalogKind.Table))!;
		await _Action(nopk, "truncate").ExecuteAsync(nopk);
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT COUNT(*) FROM nopk", CancellationToken.None))[0][0]), Is.EqualTo(0));

		ICatalogItem ev = (await catalog.FindAsync("ev", MySqlBaseKinds.Event))!;
		await _Action(ev, "enable").ExecuteAsync(ev);
		ev = (await catalog.FindAsync("ev", MySqlBaseKinds.Event))!;
		Assert.That(ev.Flags.HasFlag(CatalogItemFlag.INVALID), Is.False);
		Assert.That(ev.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "disable" }));

		ICatalogItem c = (await catalog.FindAsync("c", CatalogKind.Table))!;
		ICatalogItem ix = await _ChildAsync(c, "Indexes", "ix_pid");
		await ix.Actions[1].ExecuteAsync(ix);
		ix = await _ChildAsync(c, "Indexes", "ix_pid");
		Assert.That(ix.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		Assert.That(ix.Actions[1].Key, Is.EqualTo(maria ? "unignore" : "visible"));

		ICatalogItem pt = (await catalog.FindAsync("pt", CatalogKind.Table))!;
		ICatalogItem part = await _ChildAsync(pt, "Partitions", "p0");
		foreach(string i in new[] { "analyze", "check", "optimize", "rebuild", "truncate" }) { await _Action(part, i).ExecuteAsync(part); }
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT COUNT(*) FROM pt", CancellationToken.None))[0][0]), Is.EqualTo(1));
		await _Action(await _ChildAsync(pt, "Partitions", "p0"), "drop").ExecuteAsync(await _ChildAsync(pt, "Partitions", "p0"));
		Assert.That((await (await pt.GetChildrenAsync()).Single(m => m.Name == "Partitions").GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "p1" }));

		ICatalogItem trg = await _ChildAsync(c, "Triggers", "trg");
		await trg.Actions[0].ExecuteAsync(trg);
		Assert.That(await (await c.GetChildrenAsync()).Single(m => m.Name == "Triggers").GetChildrenAsync(), Is.Empty);

		Assert.That(await Assert.CatchAsync(async () => await _Action(t, "drop").ExecuteAsync(t)), Is.Not.Null);

		foreach((string Folder, string Name) i in new[] { ("Constraints", "fk_c_p"), ("Constraints", "ck_n"), ("Constraints", "uq_code"), ("Columns", "z") })
		{
			ICatalogItem owner = (i.Name == "fk_c_p") ? (await catalog.FindAsync("c", CatalogKind.Table))! : (await catalog.FindAsync("p", CatalogKind.Table))!;
			ICatalogItem item = await _ChildAsync(owner, i.Folder, i.Name);
			await item.Actions[0].ExecuteAsync(item);
			Assert.That((await (await owner.GetChildrenAsync()).Single(m => m.Name == i.Folder).GetChildrenAsync()).Select(m => m.Name), Does.Not.Contain(i.Name));
		}

		ICatalogItem v = (await catalog.FindAsync("v", CatalogKind.View))!;
		await v.Actions[0].ExecuteAsync(v);
		ICatalogItem f = (await catalog.FindAsync("f", CatalogKind.Function))!;
		await f.Actions[0].ExecuteAsync(f);
		Assert.That(await catalog.FindAsync("v", CatalogKind.View), Is.Null);
		Assert.That(await catalog.FindAsync("f", CatalogKind.Function), Is.Null);

		t = (await catalog.FindAsync("p", CatalogKind.Table))!;
		c = (await catalog.FindAsync("c", CatalogKind.Table))!;
		await _Action(c, "drop").ExecuteAsync(c);
		await _Action(t, "drop").ExecuteAsync(t);
		Assert.That(await catalog.FindAsync("p", CatalogKind.Table), Is.Null);
	}


	/// <summary>Tests that maintenance actions fail with the errors the server reports.</summary>
	[Test]
	public void Actions_MaintenanceErrors()
	{
		Assert.That(_MySqlBaseMaintenanceAction._GetErrors([["db.t", "check", "status", "OK"], ["db.t", "optimize", "note", "Table does not support optimize, doing recreate + analyze instead"]]),
					Is.Empty);
		Assert.That(_MySqlBaseMaintenanceAction._GetErrors([["db.t", "check", "Error", "Table 'db.t' doesn't exist"], ["db.t", "check", "status", "Operation failed"]]),
					Is.EqualTo(new[] { "Table 'db.t' doesn't exist", "Operation failed" }));
		Assert.That(_MySqlBaseMaintenanceAction._GetErrors([["db.t", "check", "warning", "1 client is using or hasn't closed the table properly"], ["db.t", "check", "status", "Corrupt"]]),
					Is.EqualTo(new[] { "Corrupt" }));
	}


	/// <summary>Tests renaming.</summary>
	[Test]
	public async Task Actions_Rename()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		ICatalog catalog = p.Catalog;
		string db = _Database;
		if(_Flavor == MySqlBaseFlavor.MARIADB) { await _ExecuteAsync(p, "CREATE SEQUENCE sq"); }

		Assert.That(((IRenameableItem) await _ChildAsync((await catalog.FindAsync("v", CatalogKind.View))!, "Columns", "code")).CanRename, Is.False);

		IRenameableItem t = (IRenameableItem) (await catalog.FindAsync("p", CatalogKind.Table))!;
		Assert.That(await t.GetRenameStatementsAsync("p2"), Is.EqualTo(new[] { "RENAME TABLE " + db + ".p TO " + db + ".p2" }));
		Assert.That(await t.GetRenameStatementsAsync("p"), Is.Empty);
		Assert.That(await t.GetRenameStatementsAsync("order items"), Is.EqualTo(new[] { "RENAME TABLE " + db + ".p TO " + db + ".`order items`" }));
		await t.RenameAsync("p2");
		catalog.Invalidate();
		Assert.That(await catalog.FindAsync("p2", CatalogKind.Table), Is.Not.Null);

		IRenameableItem v = (IRenameableItem) (await catalog.FindAsync("v", CatalogKind.View))!;
		await v.RenameAsync("v2");
		catalog.Invalidate();
		IRenameableItem ev = (IRenameableItem) (await catalog.FindAsync("ev", MySqlBaseKinds.Event))!;
		Assert.That(await ev.GetRenameStatementsAsync("ev2"), Is.EqualTo(new[] { "ALTER EVENT " + db + ".ev RENAME TO " + db + ".ev2" }));
		await ev.RenameAsync("ev2");

		ICatalogItem c = (await catalog.FindAsync("c", CatalogKind.Table))!;
		IRenameableItem col = (IRenameableItem) await _ChildAsync(c, "Columns", "pid");
		Assert.That(await col.GetRenameStatementsAsync("parent"), Is.EqualTo(new[] { "ALTER TABLE " + db + ".c RENAME COLUMN `pid` TO parent" }));
		await col.RenameAsync("parent");
		IRenameableItem ix = (IRenameableItem) await _ChildAsync(c, "Indexes", "ix_pid");
		Assert.That(await ix.GetRenameStatementsAsync("ix_parent"), Is.EqualTo(new[] { "ALTER TABLE " + db + ".c RENAME INDEX `ix_pid` TO ix_parent" }));
		await ix.RenameAsync("ix_parent");

		Assert.That(((IRenameableItem) await _ChildAsync(c, "Indexes", "PRIMARY")).CanRename, Is.False);
		Assert.That(((IRenameableItem) await _ChildAsync(c, "Triggers", "trg")).CanRename, Is.False);
		Assert.That(((IRenameableItem) (await catalog.FindAsync("f", CatalogKind.Function))!).CanRename, Is.False);
		Assert.That(((IRenameableItem) (await catalog.FindAsync("information_schema.TABLES", CatalogKind.View))!).CanRename, Is.False);
		Assert.That((await catalog.Items[0].GetChildrenAsync()).Single(m => m.Name == db), Is.Not.InstanceOf<IRenameableItem>());
		await Assert.ThrowsAsync<InvalidOperationException>(async () => await ((IRenameableItem) (await catalog.FindAsync("f", CatalogKind.Function))!).GetRenameStatementsAsync("g"));
		await Assert.ThrowsAsync<ArgumentException>(async () => await t.GetRenameStatementsAsync(" "));

		if(_Flavor == MySqlBaseFlavor.MARIADB)
		{
			IRenameableItem sq = (IRenameableItem) (await catalog.FindAsync("sq", CatalogKind.Sequence))!;
			Assert.That(await sq.GetRenameStatementsAsync("sq2"), Is.EqualTo(new[] { "RENAME TABLE " + db + ".sq TO " + db + ".sq2" }));
			await sq.RenameAsync("sq2");
		}

		List<object?[]> names = await ((MySqlBaseCatalog) catalog)._QueryAsync("SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d ORDER BY 1", CancellationToken.None, ("d", db));
		Assert.That(names.Select(m => MySqlBaseCatalog._String(m[0])), Is.SupersetOf(new[] { "p2", "v2" }).And.Not.Contains("p"));
		Assert.That(await ((MySqlBaseCatalog) catalog)._QueryAsync("SELECT 1 FROM information_schema.EVENTS WHERE EVENT_SCHEMA = @d AND EVENT_NAME = 'ev2'", CancellationToken.None, ("d", db)), Has.Count.EqualTo(1));
		Assert.That(await ((MySqlBaseCatalog) catalog)._QueryAsync("SELECT 1 FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = @d AND INDEX_NAME = 'ix_parent' AND COLUMN_NAME = 'parent'",
																   CancellationToken.None, ("d", db)), Has.Count.EqualTo(1));
		if(_Flavor == MySqlBaseFlavor.MARIADB) { Assert.That(names.Select(m => MySqlBaseCatalog._String(m[0])), Does.Contain("sq2")); }
	}


	/// <summary>Tests the process list: transactions, lock waits, filters and killing.</summary>
	[Test]
	public async Task ProcessList_Kill()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE lw (id INT PRIMARY KEY, v INT); INSERT INTO lw VALUES (1, 0)");

		MySqlBaseProvider q = _CreateProvider();
		q.EnhancedConnectionString = Environment.GetEnvironmentVariable(_EnvironmentVariable) + ";Database=" + _Database;
		await q.OpenAsync();
		try
		{
			long holder = await ((MySqlBaseCatalog) q.Catalog).UseConnectionAsync(async (m, n) =>
			{
				await MySqlBaseCatalog._ReadAsync(m, "START TRANSACTION", n);
				await MySqlBaseCatalog._ReadAsync(m, "UPDATE lw SET v = v + 1 WHERE id = 1", n);
				return (MySqlBaseCatalog._Long((await MySqlBaseCatalog._ReadAsync(m, "SELECT CONNECTION_ID()", n))[0][0]) ?? 0);
			});

			SqlRun waiting = new("UPDATE lw SET v = v + 10 WHERE id = 1 AND 'rqoon_wait' <> ''");
			Task run = waiting.CollectAsync(p.Descriptor.CreateInterpreter(p).ExecuteAsync(waiting.Script));

			MySqlBaseProcessList? list = null;
			MySqlBaseProcess? waiter = null;
			for(int i = 0; i < 50; i++)
			{
				list = await MySqlBaseProcessList.LoadAsync(p.Catalog);
				waiter = list.Processes.FirstOrDefault(m => m.Query.Contains("rqoon_wait") && (m.BlockedBy.Count > 0));
				if(waiter is not null) { break; }
				await Task.Delay(100);
			}
			Assert.That(waiter, Is.Not.Null);
			Assert.That(list!.LocksAvailable, Is.True);
			Assert.That(waiter!.BlockedBy, Is.EqualTo(new[] { holder }));
			Assert.That(waiter.TransactionState, Is.EqualTo("LOCK WAIT"));
			Assert.That(waiter.Database, Is.EqualTo(_Database));
			Assert.That(list.GetBlockingChain(waiter.Id), Is.EqualTo(new[] { holder }));
			Assert.That(list.BlockedCount, Is.GreaterThanOrEqualTo(1));

			MySqlBaseProcess h = list.GetProcess(holder)!;
			Assert.That(h.IsIdle, Is.True);
			Assert.That(h.RowsModified, Is.EqualTo(1));
			Assert.That(h.TransactionStart, Is.Not.Null);
			Assert.That(h.TransactionDuration, Is.Not.Null);
			Assert.That((await MySqlBaseProcessList.LoadAsync(p.Catalog, idle: false)).GetProcess(holder), Is.Not.Null);
			Assert.That((await MySqlBaseProcessList.LoadAsync(p.Catalog, system: true)).Processes.Any(m => m.IsSystem), Is.EqualTo(true).Or.EqualTo(false));
			Assert.That((await MySqlBaseProcessList.LoadAsync(p.Catalog)).Processes.Any(m => m.IsSystem), Is.False);

			Assert.That(await MySqlBaseProcessList.KillQueryAsync(p.Catalog, waiter.Id), Is.True);
			await run.WaitAsync(TimeSpan.FromSeconds(10));
			Assert.That(waiting.Results.OfType<SqlError>(), Is.Not.Empty);

			MySqlBaseProcessList after = await MySqlBaseProcessList.LoadAsync(p.Catalog, idle: false, database: _Database);
			Assert.That(after.GetProcess(holder), Is.Null);
			Assert.That((await MySqlBaseProcessList.LoadAsync(p.Catalog, database: "rqoon_no_such_db")).Processes, Is.Empty);

			Assert.That(await MySqlBaseProcessList.KillConnectionAsync(p.Catalog, holder), Is.True);
			await Task.Delay(300);
			Assert.That((await MySqlBaseProcessList.LoadAsync(p.Catalog)).GetProcess(holder), Is.Null);
			Assert.That(await MySqlBaseProcessList.KillQueryAsync(p.Catalog, holder), Is.False);
			Assert.That(MySqlBaseCatalog._Long((await ((MySqlBaseCatalog) p.Catalog)._QueryAsync("SELECT v FROM lw", CancellationToken.None))[0][0]), Is.EqualTo(0));
		}
		finally
		{
			try { await q.DisposeAsync(); } catch(Exception) {}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: table definition                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a table read from the database has no changes, for tables of the test schema and a table with all kinds
	///          of columns.</summary>
	[Test]
	public async Task TableDefinition_RoundTrip()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		await _ExecuteAsync(p, "CREATE TABLE allcols (id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT, doc JSON, n INT CHECK (n > 0), " +
							   "t TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP, h INT INVISIBLE, g INT AS (n * 2) VIRTUAL, " +
							   "s VARCHAR(5) COLLATE utf8mb4_bin DEFAULT 'a''b' COMMENT 'it''s', e ENUM('x','y') NOT NULL DEFAULT 'x', d DATE DEFAULT (CURRENT_DATE), " +
							   "b BIT(3) DEFAULT b'101', f DECIMAL(10,2) DEFAULT 1.50, PRIMARY KEY (id), UNIQUE KEY u_e (e, s), KEY ix_n (n), UNIQUE KEY u_pre (s(2))) " +
							   "ENGINE = InnoDB COMMENT = 'all'");

		foreach(string i in new[] { "p", "c", "nopk", "uk", "pt", "allcols" })
		{
			MySqlBaseTableDefinition d = (await MySqlBaseTableDefinition.LoadAsync(p.Catalog, _Database, i))!;
			Assert.That(d, Is.Not.Null, i);
			Assert.That(d.GetError(d), Is.Null, i);
			Assert.That(d.Clone().GetStatements(d), Is.Empty, i);
		}

		MySqlBaseTableDefinition a = (await MySqlBaseTableDefinition.LoadAsync(p.Catalog, _Database, "allcols"))!;
		Assert.That(a.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "doc", "n", "t", "h", "g", "s", "e", "d", "b", "f" }));
		Assert.That(a.Columns[0].IsAutoIncrement && a.Columns[0].IsNotNull, Is.True);
		Assert.That(a.Columns[0].Type, Is.EqualTo(maria ? "bigint(20) unsigned" : "bigint unsigned"));
		Assert.That(a.Columns[3].OnUpdate!.ToUpperInvariant(), Does.StartWith("CURRENT_TIMESTAMP"));
		Assert.That(a.Columns[4].IsInvisible, Is.True);
		Assert.That(a.Columns[5].Generated, Is.EqualTo("`n` * 2"));
		Assert.That(a.Columns[5].IsStored, Is.False);
		Assert.That(a.Columns[6].Collation, Is.EqualTo("utf8mb4_bin"));
		Assert.That(a.Columns[6].Default, Is.EqualTo("'a''b'"));
		Assert.That(a.Columns[6].Comment, Is.EqualTo("it's"));
		Assert.That(a.Columns[7].Collation, Is.Null);
		Assert.That(a.PrimaryKey, Is.EqualTo(new[] { "id" }));
		Assert.That(a.Uniques.Select(m => m.Name), Is.EqualTo(new[] { "u_e" }));
		Assert.That(a.OtherUniqueIndexes, Is.EqualTo(new[] { "u_pre" }));
		Assert.That(a.Comment, Is.EqualTo("all"));
		Assert.That(a.Engine, Is.EqualTo("InnoDB"));
		if(maria)
		{
			Assert.That(a.Columns[1].Check, Is.EqualTo("json_valid(`doc`)"));
			Assert.That(a.Columns[2].Check, Is.EqualTo("`n` > 0"));
			Assert.That(a.Checks, Is.Empty);
		}
		else { Assert.That(a.Checks.Select(m => m.Expression), Is.EqualTo(new[] { "`n` > 0" })); }

		MySqlBaseTableDefinition c = (await MySqlBaseTableDefinition.LoadAsync(p.Catalog, _Database, "c"))!;
		Assert.That(c.ForeignKeys.Single().Table, Is.EqualTo("p"));
		Assert.That(c.ForeignKeys.Single().ReferencedColumns, Is.EqualTo(new[] { "id" }));
		Assert.That(c.ForeignKeys.Single().OnDelete, Is.EqualTo("CASCADE"));
		Assert.That(c.ForeignKeys.Single().OnUpdate, Is.Null);

		Assert.That(await MySqlBaseTableDefinition.LoadAsync(p.Catalog, _Database, "v"), Is.Null);
		Assert.That(await MySqlBaseTableDefinition.LoadAsync(p.Catalog, _Database, "missing"), Is.Null);
		Assert.That(await MySqlBaseTableDefinition.GetEnginesAsync(p.Catalog), Does.Contain("InnoDB"));
		Assert.That((await MySqlBaseTableDefinition.GetEnginesAsync(p.Catalog))[0], Is.EqualTo("InnoDB"));
		Assert.That(await MySqlBaseTableDefinition.GetCollationsAsync(p.Catalog), Does.Contain("utf8mb4_bin"));
	}


	/// <summary>Tests creating a table.</summary>
	[Test]
	public async Task TableDefinition_Create()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;

		MySqlBaseTableDefinition d = new(catalog, _Database, "orders") { Comment = "Orders", Engine = "InnoDB", Collation = "utf8mb4_bin" };
		d.Columns.Add(new MySqlBaseColumnDefinition("id", "int") { IsNotNull = true, IsAutoIncrement = true });
		d.Columns.Add(new MySqlBaseColumnDefinition("pid", "int"));
		d.Columns.Add(new MySqlBaseColumnDefinition("code", "varchar(20)") { IsNotNull = true, Default = "'new'", Comment = "Code" });
		d.Columns.Add(new MySqlBaseColumnDefinition("qty", "int") { Default = "1" });
		d.Columns.Add(new MySqlBaseColumnDefinition("total", "int") { Generated = "`qty` * 10", IsStored = true });
		d.Columns.Add(new MySqlBaseColumnDefinition("changed", "timestamp") { IsNotNull = true, Default = "CURRENT_TIMESTAMP", OnUpdate = "CURRENT_TIMESTAMP" });
		d.Columns.Add(new MySqlBaseColumnDefinition("secret", "varchar(10)") { IsInvisible = true, Collation = "utf8mb4_general_ci" });
		d.PrimaryKey.Add("id");
		d.Uniques.Add(new MySqlBaseUniqueConstraint(["code"], "uq_orders_code"));
		d.Checks.Add(new MySqlBaseCheckConstraint("`qty` > 0", "ck_orders_qty"));
		d.ForeignKeys.Add(new MySqlBaseForeignKey(["pid"], d.GetTableReference("p"), ["id"], "fk_orders_p") { OnDelete = "SET NULL" });
		Assert.That(d.GetError(null), Is.Null);

		IReadOnlyList<string> sql = d.GetStatements(null);
		Assert.That(sql, Has.Count.EqualTo(1));
		Assert.That(sql[0], Does.StartWith("CREATE TABLE " + _Database + ".orders (\n    id int NOT NULL AUTO_INCREMENT,\n"));
		Assert.That(sql[0], Does.EndWith(") ENGINE = InnoDB COLLATE = utf8mb4_bin COMMENT = 'Orders'"));
		await catalog.ExecuteScriptAsync(sql);

		MySqlBaseTableDefinition r = (await MySqlBaseTableDefinition.LoadAsync(catalog, _Database, "orders"))!;
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "pid", "code", "qty", "total", "changed", "secret" }));
		Assert.That(r.Columns[2].Default, Is.EqualTo("'new'"));
		Assert.That(r.Columns[2].Comment, Is.EqualTo("Code"));
		Assert.That(r.Columns[4].Generated, Is.EqualTo("`qty` * 10"));
		Assert.That(r.Columns[4].IsStored, Is.True);
		Assert.That(r.Columns[6].IsInvisible, Is.True);
		Assert.That(r.Columns[6].Collation, Is.EqualTo("utf8mb4_general_ci"));
		Assert.That(r.Columns[2].Collation, Is.Null);
		Assert.That(r.Collation, Is.EqualTo("utf8mb4_bin"));
		Assert.That(r.Comment, Is.EqualTo("Orders"));
		Assert.That(r.Uniques.Single().Columns, Is.EqualTo(new[] { "code" }));
		Assert.That(r.Checks.Single().Name, Is.EqualTo("ck_orders_qty"));
		Assert.That(r.ForeignKeys.Single().OnDelete, Is.EqualTo("SET NULL"));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);
	}


	/// <summary>Tests changing a table: renaming, moving, changing, adding and dropping columns and changing the keys, constraints
	///          and options.</summary>
	[Test]
	public async Task TableDefinition_Alter()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		await _ExecuteAsync(p, "CREATE TABLE a (id INT NOT NULL, x INT, y VARCHAR(10), z INT, pid INT, g INT AS (x + 1), PRIMARY KEY (id), UNIQUE KEY u_y (y), " +
							   "CONSTRAINT ck_x CHECK (x > 0), CONSTRAINT fk_a_p FOREIGN KEY (pid) REFERENCES p (id));\n" +
							   "INSERT INTO a (id, x, y, z, pid) VALUES (1, 5, 'one', 7, NULL), (2, 6, 'two', 8, NULL)");

		MySqlBaseTableDefinition original = (await MySqlBaseTableDefinition.LoadAsync(catalog, _Database, "a"))!;
		MySqlBaseTableDefinition d = original.Clone();
		d.Name = "a2";
		d.RenameColumn(d.Columns[1], "xx");
		Assert.That(d.Checks.Single().Expression, Is.EqualTo("`xx` > 0"));
		Assert.That(d.Columns[5].Generated, Is.EqualTo("`xx` + 1"));

		MySqlBaseColumnDefinition z = d.Columns[3];
		d.Columns.Remove(z);
		d.Columns.Insert(0, z);
		d.Columns[2].IsNotNull = true;
		d.Columns.RemoveAt(d.Columns.FindIndex(m => m.Name == "y"));
		d.Uniques.Clear();
		d.Columns.Insert(2, new MySqlBaseColumnDefinition("w", "varchar(5)") { Default = "'w'" });
		d.Columns.Add(new MySqlBaseColumnDefinition("last", "int"));
		d.Uniques.Add(new MySqlBaseUniqueConstraint(["w", "z"], "u_wz"));
		d.PrimaryKey.Add("z");
		d.ForeignKeys[0].OnDelete = "CASCADE";
		d.Comment = "changed";
		Assert.That(d.GetError(original), Is.Null);

		IReadOnlyList<string> sql = d.GetStatements(original);
		Assert.That(sql[0], Is.EqualTo("RENAME TABLE " + _Database + ".a TO " + _Database + ".a2"));
		Assert.That(sql[1], Is.EqualTo("ALTER TABLE " + _Database + ".a2 DROP FOREIGN KEY fk_a_p"));
		Assert.That(sql.Last(), Does.StartWith("ALTER TABLE " + _Database + ".a2 ADD CONSTRAINT fk_a_p FOREIGN KEY (pid) REFERENCES p (id) ON DELETE CASCADE"));
		await catalog.ExecuteScriptAsync(sql);

		MySqlBaseTableDefinition r = (await MySqlBaseTableDefinition.LoadAsync(catalog, _Database, "a2"))!;
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "z", "id", "w", "xx", "pid", "g", "last" }));
		Assert.That(r.Columns[1].IsNotNull, Is.True);
		Assert.That(r.Columns[2].Default, Is.EqualTo("'w'"));
		Assert.That(r.Columns[5].Generated, Is.EqualTo("`xx` + 1"));
		Assert.That(r.PrimaryKey, Is.EqualTo(new[] { "id", "z" }));
		Assert.That(r.Uniques.Select(m => m.Name + ":" + string.Join(",", m.Columns)), Is.EqualTo(new[] { "u_wz:w,z" }));
		Assert.That(r.Checks.Single().Expression, Is.EqualTo("`xx` > 0"));
		Assert.That(r.ForeignKeys.Single().OnDelete, Is.EqualTo("CASCADE"));
		Assert.That(r.Comment, Is.EqualTo("changed"));
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT SUM(xx) FROM a2", CancellationToken.None))[0][0]), Is.EqualTo(11));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		MySqlBaseTableDefinition e = r.Clone();
		e.Uniques[0].Name = "u_renamed";
		e.Checks[0].Name = "ck_renamed";
		e.Comment = null;
		e.Collation = "utf8mb4_bin";
		sql = e.GetStatements(r);
		Assert.That(sql, Has.Count.EqualTo(2));
		Assert.That(sql[0], Does.Contain("RENAME INDEX u_wz TO u_renamed"));
		await catalog.ExecuteScriptAsync(sql);
		r = (await MySqlBaseTableDefinition.LoadAsync(catalog, _Database, "a2"))!;
		Assert.That(r.Uniques.Single().Name, Is.EqualTo("u_renamed"));
		Assert.That(r.Checks.Single().Name, Is.EqualTo("ck_renamed"));
		Assert.That(r.Comment, Is.Null);
		Assert.That(r.Collation, Is.EqualTo("utf8mb4_bin"));
		Assert.That(r.Columns[2].Collation, Is.Not.Null);
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		MySqlBaseTableDefinition f = r.Clone();
		f.PrimaryKey.Clear();
		f.Checks.Clear();
		f.ForeignKeys.Clear();
		f.Columns.RemoveAll(m => m.Name is "xx" or "g");
		await catalog.ExecuteScriptAsync(f.GetStatements(r));
		r = (await MySqlBaseTableDefinition.LoadAsync(catalog, _Database, "a2"))!;
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "z", "id", "w", "pid", "last" }));
		Assert.That(r.PrimaryKey, Is.Empty);
		Assert.That(r.Checks.Concat<MySqlBaseTableConstraint>(r.ForeignKeys), Is.Empty);
	}


	/// <summary>Tests the errors of table definitions.</summary>
	[Test]
	public async Task TableDefinition_Errors()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseTableDefinition original = (await MySqlBaseTableDefinition.LoadAsync(p.Catalog, _Database, "p"))!;

		string? error(Action<MySqlBaseTableDefinition> change)
		{
			MySqlBaseTableDefinition d = original.Clone();
			change(d);
			return d.GetError(original);
		}

		Assert.That(error(m => m.Name = " "), Is.Not.Null);
		Assert.That(error(m => m.Columns.Clear()), Is.Not.Null);
		Assert.That(error(m => m.Columns[1].Name = "ID"), Does.Contain("ID"));
		Assert.That(error(m => m.Columns[1].Type = string.Empty), Is.Not.Null);
		Assert.That(error(m => m.Columns[1].IsAutoIncrement = true), Is.Not.Null);
		Assert.That(error(m => m.Columns[6].Default = "1"), Is.Not.Null);
		Assert.That(error(m => m.Columns.ForEach(n => n.IsInvisible = true)), Is.Not.Null);
		Assert.That(error(m => m.PrimaryKey.Add("nope")), Does.Contain("nope"));
		Assert.That(error(m => m.Uniques.Add(new MySqlBaseUniqueConstraint([]))), Is.Not.Null);
		Assert.That(error(m => m.Uniques.Add(new MySqlBaseUniqueConstraint(["n"], "PRIMARY"))), Is.Not.Null);
		Assert.That(error(m => m.Checks.Add(new MySqlBaseCheckConstraint(" "))), Is.Not.Null);
		Assert.That(error(m => m.Checks.Add(new MySqlBaseCheckConstraint("n > 1", "uq_code"))), Does.Contain("uq_code"));
		Assert.That(error(m => m.ForeignKeys.Add(new MySqlBaseForeignKey(["n"], "c", []))), Is.Not.Null);
		Assert.That(error(m => m.ForeignKeys.Add(new MySqlBaseForeignKey(["n"], " ", ["id"]))), Is.Not.Null);
		Assert.That(error(m => m.ForeignKeys.Add(new MySqlBaseForeignKey(["nope"], "c", ["id"]))), Does.Contain("nope"));
		Assert.That(error(m => m.ForeignKeys.Add(new MySqlBaseForeignKey(["n"], "c", ["id"]))), Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: index definition                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests reading, creating and changing indexes.</summary>
	[Test]
	public async Task IndexDefinition_Apply()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);

		MySqlBaseIndexDefinition pk = (await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "c", "PRIMARY"))!;
		Assert.That(pk.ReadOnlyReason, Is.Not.Null);
		Assert.That(pk.GetError(pk), Is.EqualTo(pk.ReadOnlyReason));
		Assert.That(await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "c", "missing"), Is.Null);

		MySqlBaseIndexDefinition ix = (await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "c", "ix_pid"))!;
		Assert.That(ix.Kind, Is.EqualTo(MySqlBaseIndexDefinition.INDEX));
		Assert.That(ix.Method, Is.EqualTo("BTREE"));
		Assert.That(ix.Columns.Single().Name, Is.EqualTo("pid"));
		Assert.That(ix.Clone().GetStatements(ix), Is.Empty);

		MySqlBaseIndexDefinition d = new(catalog, _Database, "p", "ix_p");
		d.Columns.Add(new MySqlBaseIndexColumn("s") { Length = 3 });
		d.Columns.Add(new MySqlBaseIndexColumn("n") { IsDescending = true });
		d.Comment = "test";
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE INDEX ix_p ON " + _Database + ".p (s(3), n DESC) COMMENT 'test'"));
		await catalog.ExecuteScriptAsync(d.GetStatements(null));

		MySqlBaseIndexDefinition r = (await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "p", "ix_p"))!;
		Assert.That(r.Columns.Select(m => m.Name + ":" + m.Length + ":" + m.IsDescending), Is.EqualTo(new[] { "s:3:False", "n::True" }));
		Assert.That(r.Comment, Is.EqualTo("test"));
		Assert.That(r.IsInvisible, Is.False);
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		MySqlBaseIndexDefinition e = r.Clone();
		e.Name = "ix_p2";
		e.IsInvisible = true;
		IReadOnlyList<string> sql = e.GetStatements(r);
		Assert.That(sql, Is.EqualTo(new[] { "ALTER TABLE " + _Database + ".p RENAME INDEX ix_p TO ix_p2",
											"ALTER TABLE " + _Database + ".p ALTER INDEX ix_p2 " + (maria ? "IGNORED" : "INVISIBLE") }));
		await catalog.ExecuteScriptAsync(sql);
		r = (await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "p", "ix_p2"))!;
		Assert.That(r.IsInvisible, Is.True);

		e = r.Clone();
		e.Kind = MySqlBaseIndexDefinition.UNIQUE;
		e.Columns.RemoveAt(1);
		e.Columns[0].Length = null;
		e.Columns.Add(new MySqlBaseIndexColumn("id"));
		e.Comment = null;
		sql = e.GetStatements(r);
		Assert.That(sql.Single(), Does.StartWith("ALTER TABLE " + _Database + ".p DROP INDEX ix_p2,\n    ADD UNIQUE INDEX ix_p2 (s, id) USING BTREE"));
		await catalog.ExecuteScriptAsync(sql);
		r = (await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "p", "ix_p2"))!;
		Assert.That(r.Kind, Is.EqualTo(MySqlBaseIndexDefinition.UNIQUE));
		Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "s", "id" }));
		Assert.That(r.IsInvisible, Is.True);
		Assert.That(r.Comment, Is.Null);

		MySqlBaseIndexDefinition x = new(catalog, _Database, "p", "ix_expr");
		x.Columns.Add(new MySqlBaseIndexColumn("n + 1", true));
		if(maria) { Assert.That(x.GetError(null), Is.Not.Null); }
		else
		{
			Assert.That(x.GetError(null), Is.Null);
			await catalog.ExecuteScriptAsync(x.GetStatements(null));
			r = (await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "p", "ix_expr"))!;
			Assert.That(r.Columns.Single().IsExpression, Is.True);
			Assert.That(r.Columns.Single().Name, Is.EqualTo("`n` + 1"));
			Assert.That(r.Clone().GetStatements(r), Is.Empty);
		}

		await _ExecuteAsync(p, "CREATE TABLE ft (id INT PRIMARY KEY, body TEXT, FULLTEXT KEY ft_body (body))");
		MySqlBaseIndexDefinition ft = (await MySqlBaseIndexDefinition.LoadAsync(catalog, _Database, "ft", "ft_body"))!;
		Assert.That(ft.Kind, Is.EqualTo(MySqlBaseIndexDefinition.FULLTEXT));
		Assert.That(ft.Method, Is.Null);
		Assert.That(ft.Clone().GetStatements(ft), Is.Empty);
	}


	/// <summary>Tests the errors of index definitions.</summary>
	[Test]
	public async Task IndexDefinition_Errors()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseIndexDefinition d = new((MySqlBaseCatalog) p.Catalog, "db", "t", "ix");
		Assert.That(d.GetError(null), Is.Not.Null);
		d.Columns.Add(new MySqlBaseIndexColumn("a"));
		Assert.That(d.GetError(null), Is.Null);

		string? error(Action<MySqlBaseIndexDefinition> change)
		{
			MySqlBaseIndexDefinition e = d.Clone();
			change(e);
			return e.GetError(null);
		}

		Assert.That(error(m => m.Name = " "), Is.Not.Null);
		Assert.That(error(m => m.Name = "primary"), Is.Not.Null);
		Assert.That(error(m => m.Kind = "OTHER"), Is.Not.Null);
		Assert.That(error(m => m.Method = "RTREE"), Is.Not.Null);
		Assert.That(error(m => m.Columns.Add(new MySqlBaseIndexColumn("A"))), Does.Contain("A"));
		Assert.That(error(m => m.Columns.Add(new MySqlBaseIndexColumn(" "))), Is.Not.Null);
		Assert.That(error(m => m.Columns[0].Length = 0), Is.Not.Null);
		Assert.That(error(m => { m.Kind = MySqlBaseIndexDefinition.FULLTEXT; m.Columns[0].IsDescending = true; }), Is.Not.Null);
		Assert.That(error(m => { m.Kind = MySqlBaseIndexDefinition.FULLTEXT; m.Columns.Add(new MySqlBaseIndexColumn("x + 1", true)); }), Is.Not.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: object definitions                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests reading, creating, previewing and changing views.</summary>
	[Test]
	public async Task ViewDefinition_Apply()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);

		Assert.That(await MySqlBaseViewDefinition.LoadAsync(catalog, _Database, "missing"), Is.Null);
		MySqlBaseViewDefinition v = (await MySqlBaseViewDefinition.LoadAsync(catalog, _Database, "v"))!;
		Assert.That(v.ReadOnlyReason, Is.Null);
		Assert.That(v.Algorithm, Is.EqualTo(MySqlBaseViewDefinition.UNDEFINED));
		Assert.That(v.Security, Is.EqualTo(MySqlBaseViewDefinition.DEFINER));
		Assert.That(v.Definer, Does.Contain("@"));
		Assert.That(v.Columns, Is.Empty);
		Assert.That(v.Query, Does.StartWith("select "));
		Assert.That(v.Clone().GetStatements(v), Is.Empty);

		MySqlBaseViewDefinition d = new(catalog, _Database, "v_new") { Query = "SELECT id, code FROM p WHERE n > 0;", Algorithm = MySqlBaseViewDefinition.MERGE,
																		Security = MySqlBaseViewDefinition.INVOKER, CheckOption = "LOCAL" };
		d.Columns.AddRange(["pid", "pcode"]);
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE ALGORITHM=MERGE SQL SECURITY INVOKER VIEW " + _Database + ".v_new (pid, pcode) AS\n" +
																"SELECT id, code FROM p WHERE n > 0\nWITH LOCAL CHECK OPTION"));
		await _ExecuteAsync(p, "INSERT INTO p (id, code) VALUES (1, 'a'), (2, 'b')");
		(string[] columns, List<object?[]> rows) = await MySqlBaseViewDefinition.PreviewAsync(catalog, d, 1);
		Assert.That(columns, Is.EqualTo(new[] { "pid", "pcode" }));
		Assert.That(rows.Count, Is.EqualTo(1));
		d.Columns.Add("extra");
		Assert.That(async () => await MySqlBaseViewDefinition.PreviewAsync(catalog, d, 1), Throws.InvalidOperationException);
		d.Columns.RemoveAt(2);

		await catalog.ExecuteScriptAsync(d.GetStatements(null));
		MySqlBaseViewDefinition r = (await MySqlBaseViewDefinition.LoadAsync(catalog, _Database, "v_new"))!;
		Assert.That(r.Algorithm, Is.EqualTo(MySqlBaseViewDefinition.MERGE));
		Assert.That(r.Security, Is.EqualTo(MySqlBaseViewDefinition.INVOKER));
		Assert.That(r.CheckOption, Is.EqualTo("LOCAL"));
		Assert.That(r.IsUpdatable, Is.True);
		Assert.That(r.Columns, Is.EqualTo(maria ? Array.Empty<string>() : new[] { "pid", "pcode" }));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);
		Assert.That((await MySqlBaseViewDefinition.PreviewAsync(catalog, r, 10)).Columns, Is.EqualTo(new[] { "pid", "pcode" }));

		MySqlBaseViewDefinition e = r.Clone();
		e.Name = "v_renamed";
		IReadOnlyList<string> sql = e.GetStatements(r);
		Assert.That(sql.Single(), Is.EqualTo("RENAME TABLE " + _Database + ".v_new TO " + _Database + ".v_renamed"));
		await catalog.ExecuteScriptAsync(sql);

		r = (await MySqlBaseViewDefinition.LoadAsync(catalog, _Database, "v_renamed"))!;
		e = r.Clone();
		e.Name = "v_final";
		e.Query = "SELECT id AS pid, code AS pcode FROM p";
		e.Columns.Clear();
		e.CheckOption = null;
		e.Security = MySqlBaseViewDefinition.DEFINER;
		sql = e.GetStatements(r);
		Assert.That(sql.Count, Is.EqualTo(2));
		Assert.That(sql[1], Does.StartWith("CREATE OR REPLACE ALGORITHM=MERGE DEFINER='"));
		await catalog.ExecuteScriptAsync(sql);
		r = (await MySqlBaseViewDefinition.LoadAsync(catalog, _Database, "v_final"))!;
		Assert.That(r.CheckOption, Is.Null);
		Assert.That(r.Security, Is.EqualTo(MySqlBaseViewDefinition.DEFINER));
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT COUNT(*) FROM " + _Database + ".v_final", CancellationToken.None))[0][0]), Is.EqualTo(2));
		Assert.That(await MySqlBaseViewDefinition.LoadAsync(catalog, _Database, "v_renamed"), Is.Null);

		MySqlBaseViewDefinition bad = new(catalog, _Database, "x") { Query = "SELECT 1" };
		Assert.That(bad.GetError(null), Is.Null);
		Assert.That(_Clone(bad, m => m.Name = " ").GetError(null), Is.Not.Null);
		Assert.That(_Clone(bad, m => m.Query = " ; ").GetError(null), Is.Not.Null);
		Assert.That(_Clone(bad, m => m.Columns.AddRange(["a", "A"])).GetError(null), Is.Not.Null);
		Assert.That(_Clone(bad, m => m.Algorithm = "FAST").GetError(null), Is.Not.Null);
		Assert.That(_Clone(bad, m => m.CheckOption = "ALL").GetError(null), Is.Not.Null);
		Assert.That(_Clone(bad, m => { m.Algorithm = MySqlBaseViewDefinition.TEMPTABLE; m.CheckOption = "LOCAL"; }).GetError(null), Is.Not.Null);
		Assert.That(_Clone(bad, m => m.Definer = "nohost").GetError(null), Is.Not.Null);

		await catalog._QueryAsync("USE information_schema", CancellationToken.None);
		MySqlBaseViewDefinition other = new(catalog, _Database, "v_other") { Query = "SELECT * FROM p" };
		await catalog.ExecuteInDatabaseAsync(_Database, other.GetStatements(null), CancellationToken.None);
		Assert.That(await MySqlBaseViewDefinition.LoadAsync(catalog, _Database, "v_other"), Is.Not.Null);
		Assert.That(MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT DATABASE()", CancellationToken.None))[0][0]), Is.EqualTo("information_schema"));
		await catalog._QueryAsync("USE " + _Database, CancellationToken.None);
	}


	/// <summary>Tests reading, creating and changing triggers.</summary>
	[Test]
	public async Task TriggerDefinition_Apply()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);

		Assert.That(await MySqlBaseTriggerDefinition.LoadAsync(catalog, _Database, "missing"), Is.Null);
		MySqlBaseTriggerDefinition t = (await MySqlBaseTriggerDefinition.LoadAsync(catalog, _Database, "trg"))!;
		Assert.That(t.Table, Is.EqualTo("c"));
		Assert.That(t.Timing, Is.EqualTo(MySqlBaseTriggerDefinition.BEFORE));
		Assert.That(t.Event, Is.EqualTo(MySqlBaseTriggerDefinition.INSERT));
		Assert.That(t.Body, Does.StartWith("BEGIN IF NEW.pid IS NULL"));
		Assert.That(t.Clone().GetStatements(t), Is.Empty);

		MySqlBaseTriggerDefinition d = new(catalog, _Database, "p", "trg_p") { Timing = MySqlBaseTriggerDefinition.BEFORE, Event = MySqlBaseTriggerDefinition.UPDATE,
																			 Body = "BEGIN\n    SET NEW.z = 'upd';\nEND;" };
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE TRIGGER " + _Database + ".trg_p BEFORE UPDATE ON " + _Database + ".p FOR EACH ROW\nBEGIN\n    SET NEW.z = 'upd';\nEND"));
		await catalog.ExecuteScriptAsync(d.GetStatements(null));
		await _ExecuteAsync(p, "INSERT INTO p (id, code) VALUES (1, 'a'); UPDATE p SET n = 7 WHERE id = 1");
		Assert.That(MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT z FROM " + _Database + ".p WHERE id = 1", CancellationToken.None))[0][0]), Is.EqualTo("upd"));

		MySqlBaseTriggerDefinition r = (await MySqlBaseTriggerDefinition.LoadAsync(catalog, _Database, "trg_p"))!;
		Assert.That(r.Clone().GetStatements(r), Is.Empty);
		MySqlBaseTriggerDefinition e = r.Clone();
		e.Body = "SET NEW.z = 'two'";
		IReadOnlyList<string> sql = e.GetStatements(r);
		if(maria) { Assert.That(sql.Single(), Does.StartWith("CREATE OR REPLACE DEFINER='")); }
		else { Assert.That(sql, Has.Count.EqualTo(2).And.Some.EqualTo("DROP TRIGGER " + _Database + ".trg_p")); }
		await catalog.ExecuteScriptAsync(sql);

		r = (await MySqlBaseTriggerDefinition.LoadAsync(catalog, _Database, "trg_p"))!;
		e = r.Clone();
		e.Name = "trg_p2";
		e.Timing = MySqlBaseTriggerDefinition.AFTER;
		e.Event = MySqlBaseTriggerDefinition.DELETE;
		e.Body = "SET @deleted = OLD.id";
		sql = e.GetStatements(r);
		Assert.That(sql[0], Is.EqualTo("DROP TRIGGER " + _Database + ".trg_p"));
		await catalog.ExecuteScriptAsync(sql);
		Assert.That(await MySqlBaseTriggerDefinition.LoadAsync(catalog, _Database, "trg_p"), Is.Null);
		r = (await MySqlBaseTriggerDefinition.LoadAsync(catalog, _Database, "trg_p2"))!;
		Assert.That(r.Timing + " " + r.Event, Is.EqualTo("AFTER DELETE"));

		Assert.That(_Clone(d, m => m.Name = "").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Timing = "INSTEAD OF").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Event = "TRUNCATE").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Body = ";").GetError(null), Is.Not.Null);
	}


	/// <summary>Tests reading, creating and changing events.</summary>
	[Test]
	public async Task EventDefinition_Apply()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;

		Assert.That(await MySqlBaseEventDefinition.GetSchedulerAsync(catalog), Is.AnyOf("ON", "OFF", "DISABLED"));
		Assert.That(await MySqlBaseEventDefinition.LoadAsync(catalog, _Database, "missing"), Is.Null);
		MySqlBaseEventDefinition ev = (await MySqlBaseEventDefinition.LoadAsync(catalog, _Database, "ev"))!;
		Assert.That(ev.IsRecurring, Is.True);
		Assert.That(ev.IntervalValue + " " + ev.IntervalUnit, Is.EqualTo("1 DAY"));
		Assert.That(ev.Status, Is.EqualTo(MySqlBaseEventDefinition.DISABLED));
		Assert.That(ev.Starts, Is.Not.Null);
		Assert.That(ev.Body, Is.EqualTo("DELETE FROM nopk"));
		Assert.That(ev.Clone().GetStatements(ev), Is.Empty);

		MySqlBaseEventDefinition d = new(catalog, _Database, "ev_new") { IsRecurring = false, ExecuteAt = "2037-06-01 12:00:00", IsPreserved = true,
																		  Status = MySqlBaseEventDefinition.DISABLED, Comment = "it's", Body = "DELETE FROM nopk WHERE a = 1;" };
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE EVENT " + _Database + ".ev_new\n    ON SCHEDULE AT '2037-06-01 12:00:00'\n    ON COMPLETION PRESERVE\n" +
																"    DISABLE\n    COMMENT 'it''s'\nDO\nDELETE FROM nopk WHERE a = 1"));
		await catalog.ExecuteScriptAsync(d.GetStatements(null));
		MySqlBaseEventDefinition r = (await MySqlBaseEventDefinition.LoadAsync(catalog, _Database, "ev_new"))!;
		Assert.That(r.IsRecurring, Is.False);
		Assert.That(r.ExecuteAt, Is.EqualTo("2037-06-01 12:00:00"));
		Assert.That(r.IsPreserved, Is.True);
		Assert.That(r.Comment, Is.EqualTo("it's"));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		MySqlBaseEventDefinition e = r.Clone();
		e.Name = "ev_renamed";
		e.IsRecurring = true;
		e.IntervalValue = "1:30";
		e.IntervalUnit = "HOUR_MINUTE";
		e.Starts = "2036-01-01 00:00:00";
		e.Ends = "CURRENT_TIMESTAMP + INTERVAL 10 YEAR";
		e.Comment = null;
		e.Body = "DELETE FROM nopk";
		IReadOnlyList<string> sql = e.GetStatements(r);
		Assert.That(sql.Single(), Is.EqualTo("ALTER EVENT " + _Database + ".ev_new\n    ON SCHEDULE EVERY '1:30' HOUR_MINUTE STARTS '2036-01-01 00:00:00' ENDS CURRENT_TIMESTAMP + INTERVAL 10 YEAR\n" +
											 "    RENAME TO " + _Database + ".ev_renamed\n    COMMENT ''\n    DO\nDELETE FROM nopk"));
		await catalog.ExecuteScriptAsync(sql);
		Assert.That(await MySqlBaseEventDefinition.LoadAsync(catalog, _Database, "ev_new"), Is.Null);
		r = (await MySqlBaseEventDefinition.LoadAsync(catalog, _Database, "ev_renamed"))!;
		Assert.That(r.IsRecurring, Is.True);
		Assert.That(r.IntervalValue + " " + r.IntervalUnit, Is.EqualTo("1:30 HOUR_MINUTE"));
		Assert.That(r.Starts, Is.EqualTo("2036-01-01 00:00:00"));
		Assert.That(r.Ends, Is.Not.Null);
		Assert.That(r.Comment, Is.Null);
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		e = r.Clone();
		e.Status = MySqlBaseEventDefinition.ENABLED;
		Assert.That(e.GetStatements(r).Single(), Is.EqualTo("ALTER EVENT " + _Database + ".ev_renamed\n    ENABLE"));
		await catalog.ExecuteScriptAsync(e.GetStatements(r));
		Assert.That((await MySqlBaseEventDefinition.LoadAsync(catalog, _Database, "ev_renamed"))!.Status, Is.EqualTo(MySqlBaseEventDefinition.ENABLED));

		Assert.That(_Clone(d, m => m.Name = "").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.ExecuteAt = " ").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => { m.IsRecurring = true; m.IntervalValue = ""; }).GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => { m.IsRecurring = true; m.IntervalUnit = "DECADE"; }).GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Status = "PAUSED").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Body = "").GetError(null), Is.Not.Null);
	}


	/// <summary>Tests reading, creating and changing functions and procedures.</summary>
	[Test]
	public async Task RoutineDefinition_Apply()
	{
		MySqlBaseProvider p = await _CreateSchemaAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);

		Assert.That(await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "f", false), Is.Null);
		MySqlBaseRoutineDefinition f = (await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "f", true))!;
		Assert.That(f.ReadOnlyReason, Is.Null);
		Assert.That(f.Parameters.Select(m => m.Name + " " + m.Type), Is.EqualTo(new[] { "x INT" }));
		Assert.That(f.Returns, Is.EqualTo(maria ? "int(11)" : "int"));
		Assert.That(f.IsDeterministic, Is.True);
		Assert.That(f.Body, Is.EqualTo("RETURN x + 1"));
		Assert.That(f.Clone().GetStatements(f), Is.Empty);

		MySqlBaseRoutineDefinition pr = (await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "pr", false))!;
		Assert.That(pr.Parameters.Select(m => m.Mode + " " + m.Name + " " + m.Type), Is.EqualTo(new[] { "IN x INT", "OUT y INT" }));
		Assert.That(pr.Clone().GetStatements(pr), Is.Empty);

		MySqlBaseRoutineDefinition d = new(catalog, _Database, "f_new", true) { Returns = "VARCHAR(20) CHARSET utf8mb4", IsDeterministic = true,
																			   DataAccess = MySqlBaseRoutineDefinition.NO_SQL, Comment = "doubles", Body = "BEGIN\n    RETURN CONCAT(s, s);\nEND" };
		d.Parameters.Add(new MySqlBaseRoutineParameter("s", "VARCHAR(10) CHARSET utf8mb4"));
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE FUNCTION " + _Database + ".f_new(s VARCHAR(10) CHARSET utf8mb4)\n    RETURNS VARCHAR(20) CHARSET utf8mb4\n" +
																"    DETERMINISTIC\n    NO SQL\n    COMMENT 'doubles'\nBEGIN\n    RETURN CONCAT(s, s);\nEND"));
		await catalog.ExecuteScriptAsync(d.GetStatements(null));
		Assert.That(MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT " + _Database + ".f_new('ab')", CancellationToken.None))[0][0]), Is.EqualTo("abab"));

		MySqlBaseRoutineDefinition r = (await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "f_new", true))!;
		Assert.That(r.Parameters.Single().Type, Is.EqualTo("VARCHAR(10) CHARSET utf8mb4"));
		Assert.That(r.Returns, Does.StartWith("varchar(20) CHARSET utf8mb4"));
		Assert.That(r.Comment, Is.EqualTo("doubles"));
		Assert.That(r.DataAccess, Is.EqualTo(MySqlBaseRoutineDefinition.NO_SQL));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		MySqlBaseRoutineDefinition e = r.Clone();
		e.Comment = "other";
		e.Security = MySqlBaseRoutineDefinition.INVOKER;
		Assert.That(e.IsRecreated(r), Is.False);
		Assert.That(e.GetStatements(r).Single(), Is.EqualTo("ALTER FUNCTION " + _Database + ".f_new COMMENT 'other' SQL SECURITY INVOKER"));
		await catalog.ExecuteScriptAsync(e.GetStatements(r));
		r = (await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "f_new", true))!;
		Assert.That(r.Comment, Is.EqualTo("other"));
		Assert.That(r.Security, Is.EqualTo(MySqlBaseRoutineDefinition.INVOKER));

		e = r.Clone();
		e.Comment = null;
		Assert.That(e.IsRecreated(r), Is.EqualTo(!maria));
		await catalog.ExecuteScriptAsync(e.GetStatements(r));
		r = (await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "f_new", true))!;
		Assert.That(r.Comment, Is.Null);
		Assert.That(r.Security, Is.EqualTo(MySqlBaseRoutineDefinition.INVOKER));

		e = r.Clone();
		e.Body = "RETURN CONCAT(s, '!')";
		Assert.That(e.IsRecreated(r), Is.True);
		IReadOnlyList<string> sql = e.GetStatements(r);
		if(maria) { Assert.That(sql.Single(), Does.StartWith("CREATE OR REPLACE DEFINER='")); }
		else { Assert.That(sql[0], Is.EqualTo("DROP FUNCTION " + _Database + ".f_new")); }
		await catalog.ExecuteScriptAsync(sql);
		Assert.That(MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT " + _Database + ".f_new('ab')", CancellationToken.None))[0][0]), Is.EqualTo("ab!"));

		MySqlBaseRoutineDefinition q = new(catalog, _Database, "pr_new", false) { DataAccess = MySqlBaseRoutineDefinition.READS_SQL_DATA,
																				 Body = "BEGIN\n    SELECT COUNT(*) INTO total FROM p WHERE n >= low;\nEND" };
		q.Parameters.Add(new MySqlBaseRoutineParameter("low", "INT"));
		q.Parameters.Add(new MySqlBaseRoutineParameter("total", "BIGINT", MySqlBaseRoutineParameter.OUT));
		await catalog.ExecuteScriptAsync(q.GetStatements(null));
		r = (await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "pr_new", false))!;
		Assert.That(r.Parameters.Select(m => m.Mode + " " + m.Name + " " + m.Type), Is.EqualTo(new[] { "IN low INT", "OUT total BIGINT" }));
		e = r.Clone();
		e.Name = "pr_renamed";
		sql = e.GetStatements(r);
		Assert.That(sql[0], Is.EqualTo("DROP PROCEDURE " + _Database + ".pr_new"));
		await catalog.ExecuteScriptAsync(sql);
		Assert.That(await MySqlBaseRoutineDefinition.LoadAsync(catalog, _Database, "pr_renamed", false), Is.Not.Null);

		Assert.That(_Clone(d, m => m.Name = "").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Returns = "").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Parameters.Add(new MySqlBaseRoutineParameter("S", "INT"))).GetError(null), Does.Contain("S"));
		Assert.That(_Clone(d, m => m.Parameters.Add(new MySqlBaseRoutineParameter("t", " "))).GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.DataAccess = "SOME SQL").GetError(null), Is.Not.Null);
		Assert.That(_Clone(d, m => m.Body = "").GetError(null), Is.Not.Null);
		Assert.That(_Clone(q, m => m.Parameters[0].Mode = "REF").GetError(null), Is.Not.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: accounts                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the password hashes: the test vector of SHA-256 crypt and the hash of mysql_native_password.</summary>
	[Test]
	public void Password_Hashes()
	{
		Assert.That(_MySqlBasePassword._Sha256Crypt("Hello world!"u8.ToArray(), "saltstring"u8.ToArray(), 5000), Is.EqualTo("5B8vYYiY.CVt1RlTTf8KbXBH3hsxY/GNooZaBBGWEc5"));
		Assert.That(_MySqlBasePassword._Native("x1"), Is.EqualTo("*6891F9D51EB5A38D1BB310DDBC6379A189A4F575"));

		string hash = _MySqlBasePassword._CachingSha2("secret");
		Assert.That(hash, Does.StartWith("$A$005$"));
		Assert.That(hash.Length, Is.EqualTo(7 + 20 + 43));
		Assert.That(_MySqlBasePassword._CachingSha2("secret", hash[7..27]), Is.EqualTo(hash));
	}


	/// <summary>Tests the folders Users and Roles: kinds, properties, the definition without password, finding, renaming and the
	///          notice before an account that is a definer is dropped.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Accounts_Catalog()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		string s = _Database[^6..];
		string role = ("r_" + s), user = ("u_" + s), renamed = ("v_" + s);
		string r = (maria ? ("`" + role + "`") : ("`" + role + "`@`%`"));

		try
		{
			await _ExecuteAsync(p, "CREATE ROLE " + role + "; CREATE USER " + user + "@localhost IDENTIFIED BY 'pw1' WITH MAX_QUERIES_PER_HOUR 5; GRANT " + role + " TO " + user + "@localhost; " +
								   (maria ? ("SET DEFAULT ROLE " + role + " FOR ") : ("SET DEFAULT ROLE " + role + " TO ")) + user + "@localhost; " +
								   "CREATE DEFINER = " + user + "@localhost VIEW " + _Database + ".dv AS SELECT 1 AS x");

			CatalogFolder users = p.Catalog.Items.OfType<CatalogFolder>().Single(m => m.ContentKind == CatalogKind.User);
			CatalogFolder roles = p.Catalog.Items.OfType<CatalogFolder>().Single(m => m.ContentKind == CatalogKind.Role);
			Assert.That(p.Catalog.Items[0], Is.InstanceOf<MySqlBaseServerItem>());

			MySqlBaseAccountItem u = (await users.GetChildrenAsync()).OfType<MySqlBaseAccountItem>().Single(m => m.User == user);
			MySqlBaseAccountItem ro = (await roles.GetChildrenAsync()).OfType<MySqlBaseAccountItem>().Single(m => m.User == role);
			string self = _GetUser(Environment.GetEnvironmentVariable(_EnvironmentVariable)!);
			Assert.That((await users.GetChildrenAsync()).Count(m => ((MySqlBaseAccountItem) m).IsCurrentUser), Is.EqualTo(1));
			Assert.That((await users.GetChildrenAsync()).Single(m => ((MySqlBaseAccountItem) m).IsCurrentUser).Name, Does.StartWith(self + "@").IgnoreCase);
			Assert.That((await users.GetChildrenAsync()).Where(m => m.Flags.HasFlag(CatalogItemFlag.SYSTEM)).Select(m => m.Name), Is.Not.Empty);
			Assert.That((await roles.GetChildrenAsync()).Any(m => ((MySqlBaseAccountItem) m).User == user), Is.False);

			Assert.That(u.Name, Is.EqualTo(user + "@localhost"));
			Assert.That(u.Kind, Is.EqualTo(CatalogKind.User));
			Assert.That(u.QualifiedName, Is.EqualTo("`" + user + "`@`localhost`"));
			Assert.That(ro.Name, Is.EqualTo(role));
			Assert.That(ro.Kind, Is.EqualTo(CatalogKind.Role));
			Assert.That(ro.QualifiedName, Is.EqualTo(r));

			Dictionary<string, object?> props = (await u.GetPropertiesAsync()).ToDictionary(m => m.Key, m => m.Value);
			Assert.That(props["host"], Is.EqualTo("localhost"));
			Assert.That(props["maxqueries"], Is.EqualTo(5L));
			Assert.That(props["haspassword"], Is.EqualTo(true));
			Assert.That(props["memberof"], Is.EqualTo(r));
			Assert.That(props["defaultroles"], Is.EqualTo(r));
			Assert.That((await ro.GetPropertiesAsync()).Single(m => m.Key == "members").Value as string, Does.Contain("`" + user + "`@`localhost`"));

			string definition = (await u.GetDefinitionAsync())!;
			Assert.That(definition, Does.StartWith("CREATE USER `" + user + "`@`localhost`"));
			Assert.That(definition, Does.Contain("GRANT " + r + " TO `" + user + "`@`localhost`"));
			Assert.That(definition, Does.Not.Contain("IDENTIFIED BY PASSWORD").And.Not.Contain("$A$").And.Not.Contain(" AS '"), "The definition has no password hash.");
			Assert.That(await ro.GetDefinitionAsync(), Does.StartWith("CREATE ROLE " + r + ";\n"));

			Assert.That(await p.Catalog.FindAsync(user + "@localhost", CatalogKind.User), Is.SameAs(u));
			Assert.That(await p.Catalog.FindAsync("`" + user + "`@`localhost`", CatalogKind.User), Is.SameAs(u));
			Assert.That(await p.Catalog.FindAsync(role, CatalogKind.Role), Is.SameAs(ro));
			Assert.That(await p.Catalog.FindAsync(role, CatalogKind.User), Is.Null);

			Assert.That(ro.CanRename, Is.False);
			Assert.That(u.CanRename, Is.True);
			Assert.That(await u.GetRenameStatementsAsync(renamed), Is.EqualTo(new[] { "RENAME USER `" + user + "`@`localhost` TO `" + renamed + "`@`localhost`" }));
			Assert.That(await u.GetRenameStatementsAsync(renamed + "@'%'"), Is.EqualTo(new[] { "RENAME USER `" + user + "`@`localhost` TO `" + renamed + "`@`%`" }));
			Assert.That(await u.GetRenameStatementsAsync(user + "@localhost"), Is.Empty);

			CatalogSqlAction drop = (CatalogSqlAction) u.Actions.Single(m => m.Key == "drop");
			Assert.That(drop.GetSql(u), Is.EqualTo("DROP USER `" + user + "`@`localhost`"));
			Assert.That(await drop.GetNoticeAsync(u), Does.Contain(_Database + ".dv"));
			Assert.That(((CatalogSqlAction) ro.Actions.Single(m => m.Key == "drop")).GetSql(ro), Is.EqualTo("DROP ROLE " + r));
			Assert.That(await ((CatalogSqlAction) ro.Actions.Single(m => m.Key == "drop")).GetNoticeAsync(ro), Is.Null);

			await u.RenameAsync(renamed);
			Assert.That(await MySqlBaseAccountDefinition.LoadAsync(catalog, renamed, "localhost"), Is.Not.Null);
			Assert.That(await MySqlBaseAccountDefinition.LoadAsync(catalog, user, "localhost"), Is.Null);
		}
		finally
		{
			await _ExecuteAsync(p, "DROP USER IF EXISTS " + user + "@localhost, " + renamed + "@localhost; DROP ROLE IF EXISTS " + role);
		}
	}


	/// <summary>Tests the account definition: a new user whose password is sent as hash and who can log in with it, changes of
	///          its settings and roles, and a new role with members.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task AccountDefinition_Apply()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		string s = _Database[^6..];
		string role = ("r_" + s), role2 = ("q_" + s), user = ("u_" + s), renamed = ("v_" + s);
		string r = (maria ? ("`" + role + "`") : ("`" + role + "`@`%`"));
		string r2 = (maria ? ("`" + role2 + "`") : ("`" + role2 + "`@`%`"));

		try
		{
			MySqlBaseAccountDefinition nr = new(catalog, role, "%", true);
			Assert.That(nr.Host, Is.EqualTo(maria ? string.Empty : "%"));
			Assert.That(nr.GetError(null), Is.Null);
			Assert.That(nr.GetStatements(null), Is.EqualTo(new[] { "CREATE ROLE " + r }));
			await catalog.ExecuteScriptAsync(nr.GetStatements(null));
			await catalog.ExecuteScriptAsync(new MySqlBaseAccountDefinition(catalog, role2, "%", true).GetStatements(null));

			MySqlBaseAccountDefinition d = new(catalog, user, "%", false) { Password = "S3cret-pw", MaxQueries = 100, PasswordLifetime = 30, Comment = "test user" };
			d.Roles.Add(new(r, true));
			d.DefaultRoles.Add(r);
			Assert.That(d.Plugin, Is.EqualTo(maria ? "mysql_native_password" : "caching_sha2_password"));
			Assert.That(d.GetError(null), Is.Null);

			IReadOnlyList<string> sql = d.GetStatements(null);
			Assert.That(string.Join("\n", sql), Does.Not.Contain("S3cret-pw"), "The password is sent as hash.");
			Assert.That(sql[0], Does.StartWith("CREATE USER `" + user + "`@`%` IDENTIFIED " + (maria ? "VIA mysql_native_password USING '*" : "WITH caching_sha2_password AS '$A$005$")));
			Assert.That(sql[0], Does.Contain(" WITH MAX_QUERIES_PER_HOUR 100").And.Contain(" PASSWORD EXPIRE INTERVAL 30 DAY"));
			Assert.That(sql.Skip(1), Is.EqualTo(new[] { "GRANT " + r + " TO `" + user + "`@`%` WITH ADMIN OPTION",
														maria ? ("SET DEFAULT ROLE " + r + " FOR `" + user + "`@`%`") : ("SET DEFAULT ROLE " + r + " TO `" + user + "`@`%`") }));
			await catalog.ExecuteScriptAsync(sql);

			string cs = Environment.GetEnvironmentVariable(_EnvironmentVariable)!;
			System.Data.Common.DbConnectionStringBuilder b = new() { ConnectionString = cs };
			// the connection string can name user and password with any of their synonyms
			foreach(string i in new[] { "Database", "Initial Catalog", "User ID", "UserID", "Uid", "User", "Username", "User Name", "Password", "Pwd" }) { b.Remove(i); }
			b["User ID"] = user;
			b["Password"] = "S3cret-pw";
			MySqlBaseProvider login = _CreateProvider();
			login.EnhancedConnectionString = b.ConnectionString;
			await login.OpenAsync();
			await login.DisposeAsync();

			MySqlBaseAccountDefinition l = (await MySqlBaseAccountDefinition.LoadAsync(catalog, user, "%"))!;
			Assert.That(l.HasPassword, Is.True);
			Assert.That(l.MaxQueries, Is.EqualTo(100));
			Assert.That(l.PasswordLifetime, Is.EqualTo(30));
			Assert.That(l.Comment, Is.EqualTo(maria ? null : "test user"));
			Assert.That(l.Roles, Is.EqualTo(new[] { new MySqlBaseRoleGrant(r, true) }));
			Assert.That(l.DefaultRoles, Is.EqualTo(new[] { r }));
			Assert.That(l.Clone().GetStatements(l), Is.Empty);

			MySqlBaseAccountDefinition e = l.Clone();
			e.IsLocked = true;
			e.PasswordLifetime = 0;
			e.MaxQueries = 0;
			e.MaxUserConnections = 3;
			e.SslType = MySqlBaseAccountDefinition.SSL_ANY;
			e.Comment = null;
			e.Roles.Clear();
			e.Roles.Add(new(r, false));
			e.Roles.Add(new(r2, false));
			e.DefaultRoles.Add(r2);
			Assert.That(e.GetError(l), maria ? Is.Not.Null : Is.Null);
			if(maria) { e.DefaultRoles.Remove(r); }
			Assert.That(e.GetError(l), Is.Null);

			sql = e.GetStatements(l);
			Assert.That(sql[0], Is.EqualTo("ALTER USER `" + user + "`@`%` REQUIRE SSL WITH MAX_QUERIES_PER_HOUR 0 MAX_USER_CONNECTIONS 3" +
										   (maria ? " ACCOUNT LOCK PASSWORD EXPIRE NEVER" : " PASSWORD EXPIRE NEVER ACCOUNT LOCK ATTRIBUTE '{\"comment\": null}'")));
			await catalog.ExecuteScriptAsync(sql);

			l = (await MySqlBaseAccountDefinition.LoadAsync(catalog, user, "%"))!;
			Assert.That(l.IsLocked, Is.True);
			Assert.That(l.PasswordLifetime, Is.EqualTo(0));
			Assert.That(l.SslType, Is.EqualTo(MySqlBaseAccountDefinition.SSL_ANY));
			Assert.That(l.MaxQueries, Is.EqualTo(0));
			Assert.That(l.MaxUserConnections, Is.EqualTo(3));
			Assert.That(l.Comment, Is.Null);
			Assert.That(l.Roles.OrderBy(m => m.Account), Is.EqualTo(new[] { new MySqlBaseRoleGrant(r2), new MySqlBaseRoleGrant(r) }.OrderBy(m => m.Account)));
			Assert.That(l.DefaultRoles, Is.EquivalentTo(maria ? new[] { r2 } : new[] { r, r2 }));
			Assert.That(l.Clone().GetStatements(l), Is.Empty);

			MySqlBaseAccountDefinition n = l.Clone();
			n.User = renamed;
			n.IsLocked = false;
			n.IsPasswordExpired = true;
			n.Roles.RemoveAll(m => m.Account == r);
			n.DefaultRoles.Clear();
			n.DefaultRoles.Add(r2);
			sql = n.GetStatements(l);
			Assert.That(sql[0], Is.EqualTo("RENAME USER `" + user + "`@`%` TO `" + renamed + "`@`%`"));
			await catalog.ExecuteScriptAsync(sql);
			l = (await MySqlBaseAccountDefinition.LoadAsync(catalog, renamed, "%"))!;
			Assert.That(l.IsLocked, Is.False);
			Assert.That(l.IsPasswordExpired, Is.True);
			Assert.That(l.Roles, Is.EqualTo(new[] { new MySqlBaseRoleGrant(r2) }));
			Assert.That(l.DefaultRoles, Is.EqualTo(new[] { r2 }));

			MySqlBaseAccountDefinition x = l.Clone();
			x.IsPasswordExpired = false;
			Assert.That(x.GetError(l), Is.Not.Null, "An expired password is renewed by a new password.");
			x.Plugin = (maria ? "unix_socket" : "auth_socket");
			Assert.That(x.GetError(l), Is.Not.Null);
			x.Plugin = l.Plugin;
			x.Password = "other";
			Assert.That(x.GetError(l), Is.Null);
			Assert.That(x.GetStatements(l).Single(), Does.StartWith("ALTER USER `" + renamed + "`@`%` IDENTIFIED "));

			MySqlBaseAccountDefinition ro = (await MySqlBaseAccountDefinition.LoadAsync(catalog, role2, maria ? string.Empty : "%"))!;
			Assert.That(ro.IsRole, Is.True);
			Assert.That(ro.Members.Select(m => m.Account), Does.Contain("`" + renamed + "`@`%`"));
			MySqlBaseAccountDefinition rm = ro.Clone();
			rm.Members.RemoveAll(m => m.Account == "`" + renamed + "`@`%`");
			rm.Roles.Add(new(r));
			Assert.That(rm.GetStatements(ro), Is.EqualTo(new[] { "GRANT " + r + " TO " + r2, "REVOKE " + r2 + " FROM `" + renamed + "`@`%`" }));
			await catalog.ExecuteScriptAsync(rm.GetStatements(ro));
			ro = (await MySqlBaseAccountDefinition.LoadAsync(catalog, role2, maria ? string.Empty : "%"))!;
			Assert.That(ro.Roles, Is.EqualTo(new[] { new MySqlBaseRoleGrant(r) }));
			Assert.That(ro.Members.Any(m => m.Account.Contains(renamed)), Is.False);

			MySqlBaseAccountDefinition bad = ro.Clone();
			bad.User = "other";
			Assert.That(bad.GetError(ro), Is.Not.Null, "Roles cannot be renamed.");
			Assert.That(new MySqlBaseAccountDefinition(catalog, "", "%", false).GetError(null), Is.Not.Null);
			Assert.That(new MySqlBaseAccountDefinition(catalog, "a", "", false).GetError(null), Is.Not.Null);
			Assert.That(_Clone(new MySqlBaseAccountDefinition(catalog, "a", "%", false), m => m.DefaultRoles.Add(r)).GetError(null), Is.Not.Null);
			Assert.That(_Clone(new MySqlBaseAccountDefinition(catalog, "a", "%", false), m => m.SslType = MySqlBaseAccountDefinition.SSL_SPECIFIED).GetError(null), Is.Not.Null);
			Assert.That(_Clone(new MySqlBaseAccountDefinition(catalog, "a", "%", false), m => { m.SslType = MySqlBaseAccountDefinition.SSL_SPECIFIED; m.X509Issuer = "/CN=ca"; m.SslCipher = "AES"; })
						.GetStatements(null).Single(), Is.EqualTo("CREATE USER `a`@`%` IDENTIFIED " + (maria ? "VIA mysql_native_password" : "WITH caching_sha2_password") +
																   " REQUIRE ISSUER '/CN=ca' AND CIPHER 'AES'"));
			Assert.That(MySqlBaseAccountDefinition.GetDisplayName("`app`@`%`"), Is.EqualTo("app"));
			Assert.That(MySqlBaseAccountDefinition.GetDisplayName("`app`@`localhost`"), Is.EqualTo("app@localhost"));
			Assert.That(MySqlBaseAccountDefinition.QuoteAccount("app@localhost", "%"), Is.EqualTo("`app`@`localhost`"));
			Assert.That(MySqlBaseAccountDefinition.QuoteAccount("app", "%"), Is.EqualTo("`app`@`%`"));
		}
		finally
		{
			await _ExecuteAsync(p, "DROP USER IF EXISTS " + user + "@'%', " + renamed + "@'%'; DROP ROLE IF EXISTS " + role + ", " + role2);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: privileges                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the privileges of the server, a database, a table, a column and a procedure: reading them, the statements
	///          that change them and the grants of a database with an escaped name.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Privileges_Objects()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		string s = _Database[^6..];
		string role = ("r_" + s), user = ("u_" + s);
		string r = (maria ? ("`" + role + "`") : ("`" + role + "`@`%`")), u = ("`" + user + "`@`%`");
		string db = ("`" + _Database + "`"), t = (db + ".`t`");

		try
		{
			await _ExecuteAsync(p, "CREATE TABLE " + _Database + ".t (id INT, note TEXT); CREATE PROCEDURE " + _Database + ".pr() BEGIN END; CREATE ROLE " + role + "; CREATE USER " + user + "@'%'; " +
								   "GRANT SELECT, INSERT ON " + _Database + ".* TO " + role + " WITH GRANT OPTION; GRANT UPDATE (note), DELETE ON " + _Database + ".t TO " + user + "@'%'; " +
								   "GRANT EXECUTE ON PROCEDURE " + _Database + ".pr TO " + user + "@'%'; GRANT PROCESS ON *.* TO " + user + "@'%'");

			ICatalogItem server = p.Catalog.Items[0];
			ICatalogItem database = (await p.Catalog.FindAsync(_Database, CatalogKind.Database))!;
			MySqlBaseTableItem table = (MySqlBaseTableItem) (await p.Catalog.FindAsync(_Database + ".t", CatalogKind.Table))!;
			ICatalogItem column = (ICatalogItem) (await table.GetColumnsAsync()).Single(m => m.Name == "note");
			ICatalogItem procedure = (await p.Catalog.FindAsync(_Database + ".pr", CatalogKind.Procedure))!;
			Assert.That(new[] { server, database, table, column, procedure }.All(MySqlBasePrivileges.HasPrivileges));
			Assert.That(MySqlBasePrivileges.HasPrivileges((await p.Catalog.FindAsync("mysql", CatalogKind.Database))!), Is.False);
			Assert.That(MySqlBasePrivileges.GetDisplayName(column), Is.EqualTo("t.note"));

			MySqlBasePrivileges global = (await MySqlBasePrivileges.LoadAsync(server))!;
			Assert.That(global.ObjectType, Is.EqualTo(MySqlBasePrivileges.SERVER));
			Assert.That(global.Available, Does.Contain("PROCESS").And.Contain("SELECT").And.Contain("CREATE TEMPORARY TABLES").And.Not.Contain("USAGE").And.Not.Contain("GRANT OPTION"));
			Assert.That(global.Available, Does.Contain(maria ? "BINLOG ADMIN" : "BACKUP_ADMIN"));
			Assert.That(global.Grants.Single(m => m.Account == u).Privileges, Is.EquivalentTo(new[] { "PROCESS" }));
			Assert.That(global.Grants.Any(m => m.Account.StartsWith("`mysql.") || m.Account.StartsWith("`mariadb.sys`")), Is.False);

			MySqlBasePrivileges dp = (await MySqlBasePrivileges.LoadAsync(database))!;
			Assert.That(dp.Available, maria ? Does.Contain("DELETE HISTORY") : Does.Not.Contain("DELETE HISTORY"));
			Assert.That(dp.Available, Does.Contain("CREATE ROUTINE").And.Contain("EVENT"));
			MySqlBaseGrant rg = dp.Grants.Single(m => m.Account == r);
			Assert.That(rg.Privileges, Is.EquivalentTo(new[] { "SELECT", "INSERT" }));
			Assert.That(rg.GrantOption, Is.True);

			MySqlBasePrivileges tp = (await MySqlBasePrivileges.LoadAsync(table))!;
			Assert.That(tp.ObjectType, Is.EqualTo(MySqlBasePrivileges.TABLE));
			Assert.That(tp.Grants.Single().Privileges, Is.EquivalentTo(new[] { "DELETE" }));
			MySqlBasePrivileges cp = (await MySqlBasePrivileges.LoadAsync(column))!;
			Assert.That(cp.HasGrantOption, Is.False);
			Assert.That(cp.Available, Is.EqualTo(new[] { "SELECT", "INSERT", "UPDATE", "REFERENCES" }));
			Assert.That(cp.Grants.Single().Privileges, Is.EquivalentTo(new[] { "UPDATE" }));
			MySqlBasePrivileges pp = (await MySqlBasePrivileges.LoadAsync(procedure))!;
			Assert.That(pp.Available, Is.EqualTo(new[] { "EXECUTE", "ALTER ROUTINE" }));
			Assert.That(pp.Grants.Single().Privileges, Is.EquivalentTo(new[] { "EXECUTE" }));
			Assert.That(pp.IsRestricted, Is.False);

			MySqlBasePrivileges changed = tp.Clone();
			changed.Grants[0].Privileges.Clear();
			changed.Grants[0].Privileges.UnionWith(["INSERT", "SELECT"]);
			changed.Grants[0].GrantOption = true;
			MySqlBaseGrant added = new(r);
			added.Privileges.Add("SELECT");
			changed.Grants.Add(added);
			Assert.That(tp.Grants[0].Privileges, Is.EquivalentTo(new[] { "DELETE" }), "The clone is a copy.");
			Assert.That(changed.GetStatements(tp), Is.EqualTo(new[] { "REVOKE DELETE ON " + t + " FROM " + u, "GRANT SELECT, INSERT ON " + t + " TO " + u + " WITH GRANT OPTION",
																	  "GRANT SELECT ON " + t + " TO " + r }));
			await catalog.ExecuteScriptAsync(changed.GetStatements(tp));
			tp = (await MySqlBasePrivileges.LoadAsync(table))!;
			Assert.That(tp.Grants.Select(m => m.Account), Is.EqualTo(new[] { r, u }));
			Assert.That(tp.Grants[1].Privileges, Is.EquivalentTo(new[] { "SELECT", "INSERT" }));
			Assert.That(tp.Grants[1].GrantOption, Is.True);
			Assert.That(tp.GetStatements(tp), Is.Empty);

			changed = tp.Clone();
			changed.Grants.RemoveAt(0);
			changed.Grants[0].GrantOption = false;
			Assert.That(changed.GetStatements(tp), Is.EqualTo(new[] { "REVOKE SELECT ON " + t + " FROM " + r, "REVOKE GRANT OPTION ON " + t + " FROM " + u }));
			await catalog.ExecuteScriptAsync(changed.GetStatements(tp));
			Assert.That((await MySqlBasePrivileges.LoadAsync(table))!.Grants.Single().GrantOption, Is.False);

			changed = cp.Clone();
			added = new(r);
			added.Privileges.Add("SELECT");
			changed.Grants.Add(added);
			changed.Grants[0].Privileges.Add("REFERENCES");
			Assert.That(changed.GetStatements(cp), Is.EqualTo(new[] { "GRANT REFERENCES (`note`) ON " + t + " TO " + u, "GRANT SELECT (`note`) ON " + t + " TO " + r }));
			await catalog.ExecuteScriptAsync(changed.GetStatements(cp));
			Assert.That((await MySqlBasePrivileges.LoadAsync(column))!.Grants.Count, Is.EqualTo(2));

			changed = dp.Clone();
			changed.Grants.Single(m => m.Account == r).Privileges.Remove("INSERT");
			Assert.That(changed.GetStatements(dp), Is.EqualTo(new[] { "REVOKE INSERT ON " + db + ".* FROM " + r }));

			changed = pp.Clone();
			changed.Grants.Clear();
			Assert.That(changed.GetStatements(pp), Is.EqualTo(new[] { "REVOKE EXECUTE ON PROCEDURE " + db + ".`pr` FROM " + u }));
			await catalog.ExecuteScriptAsync(changed.GetStatements(pp));
			Assert.That((await MySqlBasePrivileges.LoadAsync(procedure))!.Grants, Is.Empty);

			changed = pp.Clone();
			changed.Grants.Add(new(" "));
			Assert.That(changed.GetError(), Is.EqualTo("Every row of the privileges needs an account."));
			changed = pp.Clone();
			changed.Grants.Add(pp.Grants[0].Clone());
			Assert.That(changed.GetError(), Is.EqualTo("The privileges of " + user + " are listed more than once."));
			Assert.Throws<InvalidOperationException>(() => changed.GetStatements(pp));

			string escaped = _Database.Replace("_", "\\_");
			await _ExecuteAsync(p, "GRANT SELECT ON `" + escaped + "`.* TO " + user + "@'%'");
			dp = (await MySqlBasePrivileges.LoadAsync(database))!;
			MySqlBaseGrant eg = dp.Grants.Single(m => m.Account == u);
			Assert.That(eg.Database, Is.EqualTo(escaped));
			changed = dp.Clone();
			changed.Grants.RemoveAll(m => m.Account == u);
			Assert.That(changed.GetStatements(dp), Is.EqualTo(new[] { "REVOKE SELECT ON `" + escaped + "`.* FROM " + u }));
			await catalog.ExecuteScriptAsync(changed.GetStatements(dp));
			Assert.That((await MySqlBasePrivileges.LoadAsync(database))!.Grants.Any(m => m.Account == u), Is.False);

			global = (await MySqlBasePrivileges.LoadAsync(server))!;
			changed = global.Clone();
			changed.Grants.Single(m => m.Account == u).Privileges.Remove("PROCESS");
			Assert.That(changed.GetStatements(global), Is.EqualTo(new[] { "REVOKE PROCESS ON *.* FROM " + u }));
		}
		finally
		{
			await _ExecuteAsync(p, "DROP USER IF EXISTS " + user + "@'%'; DROP ROLE IF EXISTS " + role);
		}
	}


	/// <summary>Tests the grant wizard: the objects and accounts, the errors, GRANT on several objects to several accounts, and
	///          REVOKE of the privileges and of the grant option the accounts have.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task GrantWizard_Statements()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);
		string s = _Database[^6..];
		string role = ("r_" + s), user = ("u_" + s);
		string r = (maria ? ("`" + role + "`") : ("`" + role + "`@`%`")), u = ("`" + user + "`@`%`");
		string db = ("`" + _Database + "`");

		try
		{
			await _ExecuteAsync(p, "CREATE TABLE " + _Database + ".t (id INT); CREATE VIEW " + _Database + ".v AS SELECT 1 AS x; CREATE FUNCTION " + _Database + ".f() RETURNS INT DETERMINISTIC RETURN 1; " +
								   "CREATE PROCEDURE " + _Database + ".pr() BEGIN END; CREATE ROLE " + role + "; CREATE USER " + user + "@'%'; GRANT INSERT ON " + _Database + ".t TO " + user + "@'%'");

			MySqlBaseGrantWizard wizard = await MySqlBaseGrantWizard.LoadAsync(catalog, _Database);
			Assert.That(wizard.Objects.Select(m => m.ToString()), Is.EqualTo(new[] { db + ".`t`", db + ".`v`", "FUNCTION " + db + ".`f`", "PROCEDURE " + db + ".`pr`" }));
			Assert.That(wizard.Objects.Select(m => m.Kind), Is.EqualTo(new[] { CatalogKind.Table, CatalogKind.View, CatalogKind.Function, CatalogKind.Procedure }));
			Assert.That(wizard.Accounts, Does.Contain(r).And.Contain(u));
			Assert.That(wizard.Accounts.ToList().IndexOf(r), Is.LessThan(wizard.Accounts.ToList().IndexOf(u)), "Roles come first.");
			Assert.That(wizard.Accounts.Any(m => m.StartsWith("`mysql.")), Is.False);
			Assert.That(wizard.Available[MySqlBasePrivileges.FUNCTION], Is.EqualTo(new[] { "EXECUTE", "ALTER ROUTINE" }));

			List<MySqlBaseGrantObject> tables = wizard.Objects.Where(m => m.ObjectType == MySqlBasePrivileges.TABLE).ToList();
			MySqlBaseGrantObject f = wizard.Objects.Single(m => m.Name == "f"), pr = wizard.Objects.Single(m => m.Name == "pr");
			Dictionary<string, IReadOnlyCollection<string>> none = [];
			Dictionary<string, IReadOnlyCollection<string>> chosen = new() { [MySqlBasePrivileges.TABLE] = ["INSERT", "SELECT"], [MySqlBasePrivileges.FUNCTION] = ["EXECUTE"] };

			Assert.That(wizard.GetError([], [r], chosen), Is.EqualTo("Select at least one object."));
			Assert.That(wizard.GetError(tables, [], chosen), Is.EqualTo("Select at least one account."));
			Assert.That(wizard.GetError(tables, [r], none), Is.EqualTo("Select at least one privilege for the selected objects."));
			Assert.That(wizard.GetError([pr], [r], chosen), Is.EqualTo("Select at least one privilege for the selected objects."));

			List<MySqlBaseGrantObject> objects = [.. tables, f, pr];
			Assert.That(wizard.GetStatements(objects, [r, u], chosen, grantOption: true),
						Is.EqualTo(new[] { "GRANT SELECT, INSERT ON " + db + ".`t` TO " + r + ", " + u + " WITH GRANT OPTION", "GRANT SELECT, INSERT ON " + db + ".`v` TO " + r + ", " + u + " WITH GRANT OPTION",
										   "GRANT EXECUTE ON FUNCTION " + db + ".`f` TO " + r + ", " + u + " WITH GRANT OPTION" }));
			Assert.That(wizard.GetStatements([f], [r], chosen), Is.EqualTo(new[] { "GRANT EXECUTE ON FUNCTION " + db + ".`f` TO " + r }));
			await catalog.ExecuteScriptAsync(wizard.GetStatements(objects, [r, u], chosen, grantOption: true));
			await wizard.ReloadAsync();

			Dictionary<string, IReadOnlyCollection<string>> select = new() { [MySqlBasePrivileges.TABLE] = ["SELECT", "DELETE"] };
			Assert.That(wizard.GetStatements(tables, [r, u], select, true), Is.EqualTo(new[] { "REVOKE SELECT ON " + db + ".`t` FROM " + r + ", " + u, "REVOKE SELECT ON " + db + ".`v` FROM " + r + ", " + u }));
			Assert.That(wizard.GetStatements(tables, [u], chosen, true), Is.EqualTo(new[] { "REVOKE SELECT, INSERT ON " + db + ".`t` FROM " + u, "REVOKE SELECT, INSERT ON " + db + ".`v` FROM " + u }));
			Assert.That(wizard.GetStatements([f, pr], [r, u], none, true, true), Is.EqualTo(new[] { "REVOKE GRANT OPTION ON FUNCTION " + db + ".`f` FROM " + r + ", " + u }));
			Assert.That(wizard.GetError([pr], [r], new Dictionary<string, IReadOnlyCollection<string>> { [MySqlBasePrivileges.PROCEDURE] = ["EXECUTE"] }, true),
						Is.EqualTo("None of the selected accounts has these privileges on the selected objects."));
			Assert.That(wizard.GetError([pr], [r], none, true, true), Is.EqualTo("None of the selected accounts has the grant option on the selected objects."));

			await catalog.ExecuteScriptAsync([.. wizard.GetStatements(tables, [r, u], select, true), .. wizard.GetStatements([f, pr], [r, u], none, true, true)]);
			await wizard.ReloadAsync();
			Assert.That(wizard.GetError([f], [r, u], none, true, true), Is.Not.Null, "The grant option is gone.");
			MySqlBasePrivileges tp = await MySqlBasePrivileges.LoadAsync(catalog, MySqlBasePrivileges.TABLE, _Database, "t", null);
			Assert.That(tp.Grants.Single(m => m.Account == u).Privileges, Is.EquivalentTo(new[] { "INSERT" }));
			Assert.That(tp.Grants.Single(m => m.Account == u).GrantOption, Is.True, "Revoking privileges keeps the grant option.");
		}
		finally
		{
			await _ExecuteAsync(p, "DROP USER IF EXISTS " + user + "@'%'; DROP ROLE IF EXISTS " + role);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: statistics                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the formatting of sizes and the rule for tables that are worth optimizing.</summary>
	[Test]
	public void Statistics_Format()
	{
		Assert.That(MySqlBaseStatistics.FormatSize(812), Is.EqualTo(812.ToString(System.Globalization.CultureInfo.CurrentCulture) + " bytes"));
		Assert.That(MySqlBaseStatistics.FormatSize(12 * 1024), Is.EqualTo("12 kB"));
		Assert.That(MySqlBaseStatistics.FormatSize(3 * 1024 * 1024 + 400 * 1024), Is.EqualTo(3.4.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture) + " MB"));
		Assert.That(MySqlBaseTableStatistics._NeedsOptimize(20L * 1024 * 1024, 50L * 1024 * 1024), Is.True);
		Assert.That(MySqlBaseTableStatistics._NeedsOptimize(20L * 1024 * 1024, 500L * 1024 * 1024), Is.False, "Less than 20 %.");
		Assert.That(MySqlBaseTableStatistics._NeedsOptimize(4L * 1024 * 1024, 1024 * 1024), Is.False, "Less than 10 MB.");
	}


	/// <summary>Tests the statistics of a database: sizes, rows, indexes, the use counted by performance_schema (MySQL), ANALYZE and
	///          OPTIMIZE, and the statistics of all user databases.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Statistics_Load()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		bool maria = (_Flavor == MySqlBaseFlavor.MARIADB);

		await _ExecuteAsync(p, "CREATE TABLE " + _Database + ".big (id INT PRIMARY KEY, code INT, note VARCHAR(100), UNIQUE KEY big_code (code), KEY big_note (note)) ENGINE = InnoDB; " +
							   "CREATE TABLE " + _Database + ".small (id INT PRIMARY KEY) ENGINE = InnoDB; CREATE VIEW " + _Database + ".v AS SELECT id FROM " + _Database + ".small; " +
							   "INSERT INTO " + _Database + ".big WITH RECURSIVE n (i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 1000) SELECT i + 1000 * j.k, i + 1000 * j.k, REPEAT('x', 80) FROM n, " +
							   "(SELECT 0 AS k UNION SELECT 1 UNION SELECT 2 UNION SELECT 3 UNION SELECT 4) j; " +
							   "ANALYZE TABLE " + _Database + ".big; SELECT note FROM " + _Database + ".big WHERE id = 42");

		MySqlBaseStatistics s = await MySqlBaseStatistics.LoadAsync(catalog, _Database);
		Assert.That(s.Database, Is.EqualTo(_Database));
		Assert.That(s.Tables.Select(m => m.Name), Is.EqualTo(new[] { "big", "small" }), "The largest first, no views.");
		MySqlBaseTableStatistics big = s.Tables[0];
		Assert.That(big.QualifiedName, Is.EqualTo("`" + _Database + "`.`big`"));
		Assert.That(big.Engine, Is.EqualTo("InnoDB"));
		Assert.That(big.Rows, Is.GreaterThan(1000));
		Assert.That(big.DataSize, Is.GreaterThan(100000));
		Assert.That(big.IndexSize, Is.GreaterThan(0));
		Assert.That(big.TotalSize, Is.EqualTo(big.DataSize + big.IndexSize));
		Assert.That(big.LastAnalyze, Is.Not.Null);
		Assert.That(s.TotalSize, Is.EqualTo(s.Tables.Sum(m => m.TotalSize)));
		Assert.That(s.ServerStart, Is.LessThan(s.Time));

		MySqlBaseIndexStatistics primary = s.Indexes.Single(m => (m.Table == "big") && m.IsPrimary);
		MySqlBaseIndexStatistics code = s.Indexes.Single(m => m.Name == "big_code"), note = s.Indexes.Single(m => m.Name == "big_note");
		Assert.That(code.IsUnique, Is.True);
		Assert.That(note.Columns, Is.EqualTo("note"));
		Assert.That(note.IndexType, Is.EqualTo("BTREE"));
		Assert.That(note.Size, Is.GreaterThan(0));
		Assert.That(primary.DropStatement, Is.Null);
		Assert.That(code.DropStatement, Is.Null);
		Assert.That(note.DropStatement, Is.EqualTo("ALTER TABLE `" + _Database + "`.`big` DROP INDEX `big_note`"));

		if(maria)
		{
			Assert.That(s.UsageSource, Is.Null, "performance_schema and userstat are off on the test server.");
			Assert.That(big.RowsRead, Is.Null);
			Assert.That(note.IsUnused, Is.False);
		}
		else
		{
			Assert.That(s.UsageSource, Is.EqualTo(MySqlBaseStatistics.PERFORMANCE_SCHEMA));
			Assert.That(primary.RowsRead, Is.GreaterThan(0));
			Assert.That(note.RowsRead, Is.EqualTo(0));
			Assert.That(note.IsUnused, Is.True);
			Assert.That(code.IsUnused, Is.False, "Unique indexes are not unused.");
			Assert.That(big.RowsChanged, Is.GreaterThanOrEqualTo(5000));
			Assert.That(big.FullScanRows, Is.Not.Null);
			Assert.That(s.UnusedCount, Is.GreaterThanOrEqualTo(1));
		}

		await MySqlBaseStatistics.MaintainAsync(catalog, big, false);
		await MySqlBaseStatistics.MaintainAsync(catalog, big, true);
		await _ExecuteAsync(p, "DROP TABLE " + _Database + ".small");
		Assert.That(async () => await MySqlBaseStatistics.MaintainAsync(catalog, s.Tables[1], false), Throws.InstanceOf<InvalidOperationException>());

		MySqlBaseStatistics all = await MySqlBaseStatistics.LoadAsync(catalog);
		Assert.That(all.Database, Is.Null);
		Assert.That(all.Tables.Any(m => (m.Database == _Database) && (m.Name == "big")), Is.True);
		Assert.That(all.Tables.Any(m => m.Database is "mysql" or "sys" or "performance_schema" or "information_schema"), Is.False);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods: object definitions                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a changed copy of a definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <param name="change">Change.</param>
	/// <returns>Returns the copy.</returns>
	private static MySqlBaseAccountDefinition _Clone(MySqlBaseAccountDefinition definition, Action<MySqlBaseAccountDefinition> change)
	{
		MySqlBaseAccountDefinition rval = definition.Clone();
		change(rval);
		return rval;
	}


	/// <summary>Gets a changed copy of a definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <param name="change">Change.</param>
	/// <returns>Returns the copy.</returns>
	private static MySqlBaseViewDefinition _Clone(MySqlBaseViewDefinition definition, Action<MySqlBaseViewDefinition> change)
	{
		MySqlBaseViewDefinition rval = definition.Clone();
		change(rval);
		return rval;
	}


	/// <summary>Gets a changed copy of a definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <param name="change">Change.</param>
	/// <returns>Returns the copy.</returns>
	private static MySqlBaseTriggerDefinition _Clone(MySqlBaseTriggerDefinition definition, Action<MySqlBaseTriggerDefinition> change)
	{
		MySqlBaseTriggerDefinition rval = definition.Clone();
		change(rval);
		return rval;
	}


	/// <summary>Gets a changed copy of a definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <param name="change">Change.</param>
	/// <returns>Returns the copy.</returns>
	private static MySqlBaseEventDefinition _Clone(MySqlBaseEventDefinition definition, Action<MySqlBaseEventDefinition> change)
	{
		MySqlBaseEventDefinition rval = definition.Clone();
		change(rval);
		return rval;
	}


	/// <summary>Gets a changed copy of a definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <param name="change">Change.</param>
	/// <returns>Returns the copy.</returns>
	private static MySqlBaseRoutineDefinition _Clone(MySqlBaseRoutineDefinition definition, Action<MySqlBaseRoutineDefinition> change)
	{
		MySqlBaseRoutineDefinition rval = definition.Clone();
		change(rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods: catalog                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider and creates the test schema: tables <c>p</c>, <c>c</c>, <c>nopk</c>, <c>uk</c> and the
	///          partitioned table <c>pt</c>, the view <c>v</c>, the function <c>f</c>, the procedure <c>pr</c>, the trigger
	///          <c>trg</c> and the disabled event <c>ev</c>.</summary>
	/// <returns>Returns the provider.</returns>
	protected async Task<MySqlBaseProvider> _CreateSchemaAsync()
	{
		MySqlBaseProvider rval = await _OpenAsync();
		await _ExecuteAsync(rval, "CREATE TABLE p (id INT AUTO_INCREMENT PRIMARY KEY, code VARCHAR(10) NOT NULL, n INT DEFAULT 5, s VARCHAR(20) DEFAULT 'it''s', " +
								  "d DATETIME DEFAULT CURRENT_TIMESTAMP, z VARCHAR(5) DEFAULT NULL, g INT AS (n * 2) STORED, u VARCHAR(40) DEFAULT (uuid()), " +
								  "CONSTRAINT uq_code UNIQUE (code), CONSTRAINT ck_n CHECK (n > 0)) COMMENT = 'parent';\n" +
								  "CREATE TABLE c (id INT PRIMARY KEY, pid INT, CONSTRAINT fk_c_p FOREIGN KEY (pid) REFERENCES p (id) ON DELETE CASCADE, KEY ix_pid (pid));\n" +
								  "CREATE TABLE nopk (a INT, b TEXT);\n" +
								  "CREATE TABLE uk (a INT NOT NULL, b INT NULL, c INT NOT NULL, UNIQUE KEY u_ab (a, b), UNIQUE KEY u_ac (a, c));\n" +
								  "CREATE VIEW v AS SELECT p.id, p.code, c.id AS cid FROM p JOIN c ON c.pid = p.id;\n" +
								  "CREATE TABLE pt (id INT, y INT) PARTITION BY RANGE (y) (PARTITION p0 VALUES LESS THAN (2000), PARTITION p1 VALUES LESS THAN MAXVALUE);\n" +
								  "CREATE FUNCTION f(x INT) RETURNS INT DETERMINISTIC RETURN x + 1;\n" +
								  "DELIMITER //\n" +
								  "CREATE PROCEDURE pr(IN x INT, OUT y INT) BEGIN SET y = x * 2; SELECT y; END//\n" +
								  "CREATE TRIGGER trg BEFORE INSERT ON c FOR EACH ROW BEGIN IF NEW.pid IS NULL THEN SET NEW.pid = 1; END IF; END//\n" +
								  "DELIMITER ;\n" +
								  "CREATE EVENT ev ON SCHEDULE EVERY 1 DAY DISABLE DO DELETE FROM nopk");
		return rval;
	}
}
