namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;

using Microsoft.Data.SqlClient;

using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.SqlServer;

using SqlError = Robbiblubber.Data.Databases.SqlError;



/// <summary>This class tests the SQL Server provider, its language and its interpreter.</summary>
/// <remarks><para>The tests that need a database run only if the environment variable <c>RQOON_TEST_SQLSERVER</c> holds a
///          SqlClient connection string, for example
///          <c>Server=localhost,1433;Database=rqoon;User Id=sa;Password=…;TrustServerCertificate=True</c>; otherwise they are
///          ignored. The login needs the rights to create tables and procedures in the database. Each test works with objects of
///          its own, which are dropped afterwards.</para>
///          <para>The fixture runs twice: with SqlClient, and as guest of an ODBC connection with the connection string of the
///          ODBC driver of SQL Server in <c>RQOON_TEST_ODBC_SQLSERVER</c>, for example
///          <c>Driver={ODBC Driver 18 for SQL Server};Server=localhost,1433;Database=rqoon;UID=sa;PWD=…;TrustServerCertificate=yes</c>.
///          Tests of what only SqlClient offers are ignored as guest.</para></remarks>
[TestFixture(false)]
[TestFixture(true)]
[NonParallelizable]
public class SqlServerTests(bool odbc)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_SQLSERVER";

	/// <summary>Name of the environment variable with the ODBC connection string of the test database.</summary>
	private const string _ODBC_VARIABLE = "RQOON_TEST_ODBC_SQLSERVER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if the test needs none; as guest, the guest of <see cref="_Host"/>.</summary>
	private SqlServerProvider? _Provider = null;

	/// <summary>ODBC host of the provider, NULL if the provider works on its own.</summary>
	private OdbcProvider? _Host = null;

	/// <summary>Determines if the provider works as guest of an ODBC connection.</summary>
	private readonly bool _Odbc = odbc;

	/// <summary>Prefix of the names of the objects of the test.</summary>
	private string _Prefix = string.Empty;

	/// <summary>Objects to drop after the test, as <c>DROP</c> statements.</summary>
	private readonly List<string> _Drops = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and collects its results.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <param name="stopOnError">Determines if the script stops at the first error.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _RunAsync(ISqlInterpreter interpreter, string script, bool stopOnError = true)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(interpreter.ExecuteAsync(script, new SqlExecutionOptions() { StopOnError = stopOnError }));
		return rval;
	}


	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(ISqlInterpreter interpreter, string script)
	{
		SqlRun rval = await _RunAsync(interpreter, script);
		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Gets the rows of the results of a run.</summary>
	/// <param name="run">Run.</param>
	/// <returns>Returns the rows of all results.</returns>
	private static List<object?[]> _Rows(SqlRun run)
	{
		return run.Tables.SelectMany(m => m.Rows).ToList();
	}


	/// <summary>Gets the texts of the messages of a run.</summary>
	/// <param name="run">Run.</param>
	/// <returns>Returns the texts.</returns>
	private static List<string> _Messages(SqlRun run)
	{
		return run.Results.OfType<SqlMessage>().Select(m => m.Text).ToList();
	}


	/// <summary>Gets the statements of a script.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the statements.</returns>
	private static List<SqlStatement> _Split(string script)
	{
		return SqlServerLanguage.Instance.Split(script).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens the provider of the test, or ignores the test if no test database is configured.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<SqlServerProvider> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_Odbc ? _ODBC_VARIABLE : _ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("No test database (" + (_Odbc ? _ODBC_VARIABLE : _ENVIRONMENT_VARIABLE) + ")."); }

		if(!_Odbc)
		{
			_Provider = new() { EnhancedConnectionString = cs! };
			await _Provider.OpenAsync();
		}
		else
		{
			_Host = new() { EnhancedConnectionString = cs! };
			await _Host.OpenAsync();
			_Provider = (_Host.Guest as SqlServerProvider);
			if(_Provider is null) { Assert.Fail("The ODBC connection is no SQL Server connection (" + _Host.DbmsName + ")."); }
		}

		_Prefix = "rq" + Guid.NewGuid().ToString("N")[..8];
		return _Provider!;
	}


	/// <summary>Ignores the test as guest of an ODBC connection.</summary>
	/// <param name="reason">What only SqlClient offers.</param>
	private void _RequireSqlClient(string reason)
	{
		if(_Odbc) { Assert.Ignore("Only with SqlClient: " + reason); }
	}


	/// <summary>Creates a table of the test with an integer key and a text column.</summary>
	/// <param name="ip">Interpreter.</param>
	/// <returns>Returns the name of the table.</returns>
	private async Task<string> _CreateTableAsync(ISqlInterpreter ip)
	{
		string t = _Prefix + "_t";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int NOT NULL PRIMARY KEY, s nvarchar(50) NULL)");
		return t;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqlServerProviderDescriptor());
		DbProviders.Register(new OdbcProviderDescriptor());
		DbRecognizers.Register(new SqlServerRecognizer());
	}


	/// <summary>Drops the objects of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		try
		{
			if((_Provider is not null) && (_Provider.State == DbProviderState.OPEN))
			{
				if(_Provider.Transaction is not null) { await _Provider.RollbackAsync(); }
				ISqlInterpreter ip = _Provider.CreateInterpreter();
				await _RunAsync(ip, "IF @@TRANCOUNT > 0 ROLLBACK", false);
				foreach(string i in _Drops) { await _RunAsync(ip, i, false); }
			}
			if(_Host is not null) { await _Host.DisposeAsync(); }
			else if(_Provider is not null) { await _Provider.DisposeAsync(); }
		}
		finally
		{
			_Provider = null;
			_Host = null;
			_Drops.Clear();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the provider is discovered with its settings.</summary>
	[Test]
	public void Discover_FindsSqlServer()
	{
		Assert.That(DbProviders.Discover(typeof(SqlServerProvider).Assembly), Has.Some.InstanceOf<SqlServerProviderDescriptor>());
		Assert.That(DbProviders.Find("sqlserver")!.Language, Is.SameAs(SqlServerLanguage.Instance));
		Assert.That(DbProviders.Find("sqlserver")!.Settings.Select(m => m.Name), Does.Contain("Server").And.Contain("Database").And.Contain("Authentication")
																				  .And.Contain("Encrypt").And.Contain("TrustServerCertificate"));
	}


	/// <summary>Tests the connection string built from the settings.</summary>
	[Test]
	public void ConnectionString_Settings()
	{
		SqlServerProvider p = new() { Server = "db,1444", Database = "sales", Username = "app", Password = "x;y", Encrypt = SqlServerEncryption.STRICT };
		SqlConnectionStringBuilder b = new(p.ConnectionString);

		Assert.That(b.DataSource, Is.EqualTo("db,1444"));
		Assert.That(b.InitialCatalog, Is.EqualTo("sales"));
		Assert.That(b.UserID, Is.EqualTo("app"));
		Assert.That(b.Password, Is.EqualTo("x;y"));
		Assert.That(b.Pooling, Is.False);
		Assert.That(b.Encrypt, Is.EqualTo(SqlConnectionEncryptOption.Strict));
		Assert.That(b.ApplicationName, Is.EqualTo("rqoon"));

		p = new() { Server = "db", Authentication = SqlServerAuthentication.WINDOWS, TrustServerCertificate = true };
		b = new(p.ConnectionString);
		Assert.That(b.IntegratedSecurity, Is.True);
		Assert.That(b.TrustServerCertificate, Is.True);
		Assert.That(p.SupportsCredentials, Is.False);
	}


	/// <summary>Tests the products of versions and engine editions, and the errors of the sign-in.</summary>
	[Test]
	public void Recognizer_Product()
	{
		Assert.That(SqlServerRecognizer.GetProduct("16.0.4325.4"), Is.EqualTo("SQL Server 2022 (16.0.4325.4)"));
		Assert.That(SqlServerRecognizer.GetProduct("17.0.5065.9", 3), Is.EqualTo("SQL Server 2025 (17.0.5065.9)"));
		Assert.That(SqlServerRecognizer.GetProduct("14.0.1000.169"), Does.StartWith("SQL Server 2017"));
		Assert.That(SqlServerRecognizer.GetProduct("13.0.5026.0"), Is.Null);
		Assert.That(SqlServerRecognizer.GetProduct("12.0.2000.8", 5), Does.StartWith("Azure SQL Database"));
		Assert.That(SqlServerRecognizer.GetProduct("16.0.0.0", 8), Does.StartWith("Azure SQL Managed Instance"));
		Assert.That(SqlServerRecognizer.GetProduct("16.0.0.0", 6), Is.Null);
		Assert.That(SqlServerRecognizer.GetProduct(null), Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: language                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the tokens of T-SQL.</summary>
	[Test]
	public void Language_Tokens()
	{
		string text = "SELECT N'it''s', [a]]b], @x, @@ROWCOUNT, #t, $(v) /* a /* b */ c */ FROM t WHERE x += 1";
		List<(SqlTokenKind Kind, string Text)> tokens = SqlServerLanguage.Instance.Tokenize(text).Where(m => m.Kind != SqlTokenKind.WHITESPACE)
																				 .Select(m => (m.Kind, m.GetText(text))).ToList();

		Assert.That(tokens, Does.Contain((SqlTokenKind.STRING, "N'it''s'")));
		Assert.That(tokens, Does.Contain((SqlTokenKind.QUOTED_IDENTIFIER, "[a]]b]")));
		Assert.That(tokens, Does.Contain((SqlTokenKind.IDENTIFIER, "@x")));
		Assert.That(tokens, Does.Contain((SqlTokenKind.IDENTIFIER, "@@ROWCOUNT")));
		Assert.That(tokens, Does.Contain((SqlTokenKind.IDENTIFIER, "#t")));
		Assert.That(tokens, Does.Contain((SqlTokenKind.IDENTIFIER, "$(v)")));
		Assert.That(tokens, Does.Contain((SqlTokenKind.COMMENT, "/* a /* b */ c */")));
		Assert.That(tokens.Select(m => m.Text), Does.Contain("+="));

		string batch = "SELECT 1\nGO 2\n";
		SqlTokenKind[] kinds = SqlServerLanguage.Instance.Tokenize(batch).Where(m => m.GetText(batch) is "SELECT" or "GO").Select(m => m.Kind).ToArray();
		Assert.That(kinds, Is.EqualTo(new[] { SqlTokenKind.KEYWORD, SqlTokenKind.KEYWORD }), "GO is highlighted like a keyword.");
	}


	/// <summary>Tests splitting at <c>GO</c> and <c>;</c>, batches that need their context and sqlcmd commands.</summary>
	[Test]
	public void Language_Split()
	{
		List<SqlStatement> s = _Split("SELECT 1; SELECT 2\nGO\nDECLARE @x int = 1;\nSELECT @x;\ngo -- done\n" +
									  "CREATE PROCEDURE p AS\nBEGIN\n  SELECT 1;\n  SELECT 2;\nEND\nGO 3\n:setvar s dbo\n!!dir\n/set id = 1\nSELECT $(s)");

		Assert.That(s.Select(m => m.Verb), Is.EqualTo(new[] { "SELECT", "SELECT", "DECLARE", "CREATE", "GO", "SQLCMD", "SQLCMD", "set", "SELECT" }));
		Assert.That(s[2].Text, Does.Contain("SELECT @x"));
		Assert.That(s[3].Text, Does.EndWith("END"));
		Assert.That(s[3].Kind, Is.EqualTo(SqlStatementKind.DDL));
		Assert.That(SqlServerLanguage._GetRepeatCount(s[4]), Is.EqualTo(3));
		Assert.That(SqlServerLanguage._GetRepeatedBatch(s[4]), Is.EqualTo(new[] { s[3] }));
		Assert.That(s[5].Text, Is.EqualTo(":setvar s dbo"));
		Assert.That(s[7].Kind, Is.EqualTo(SqlStatementKind.CLIENT_COMMAND));

		Assert.That(_Split("SELECT 'GO'\nGO\nSELECT 1 AS go").Count, Is.EqualTo(2));
		Assert.That(_Split("BEGIN TRAN; SAVE TRAN sp; ROLLBACK TRAN sp; COMMIT").Select(m => (m.Kind, m.Verb)),
					Is.EqualTo(new[] { (SqlStatementKind.TRANSACTION, "BEGIN"), (SqlStatementKind.TRANSACTION, "SAVEPOINT"), (SqlStatementKind.TRANSACTION, "ROLLBACK"),
									   (SqlStatementKind.TRANSACTION, "COMMIT") }));
		Assert.That(_Split("IF 1 = 1 SELECT 1; ELSE SELECT 2;").Count, Is.EqualTo(1));
	}


	/// <summary>Tests that sqlcmd commands hold no bind variables.</summary>
	[Test]
	public void Language_BindReferences()
	{
		string text = ":setvar x 1\nSELECT :id, $(x)\n:on error exit";
		Assert.That(SqlServerLanguage.Instance.GetBindReferences(text, ":").Select(m => m.Name), Is.EqualTo(new[] { "id" }));
	}


	/// <summary>Tests the literals of values.</summary>
	[Test]
	public void Language_Literals()
	{
		SqlServerLanguage l = SqlServerLanguage.Instance;

		Assert.That(l.FormatLiteral("it's"), Is.EqualTo("'it''s'"));
		Assert.That(l.FormatLiteral("Ä€"), Is.EqualTo("N'Ä€'"));
		Assert.That(l.FormatLiteral(new byte[] { 0, 255 }), Is.EqualTo("0x00FF"));
		Assert.That(l.FormatLiteral(new DateTime(2024, 2, 29)), Is.EqualTo("'20240229'"));
		Assert.That(l.FormatLiteral(new DateTime(2024, 2, 29, 3, 4, 5, 120)), Is.EqualTo("'2024-02-29T03:04:05.120'"));
		Assert.That(l.FormatLiteral(null), Is.EqualTo("NULL"));
		Assert.That(l.GetSavepointStatement("sp"), Is.EqualTo("SAVE TRANSACTION sp"));
		Assert.That(l.GetReleaseSavepointStatement("sp"), Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: interpreter helpers                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the parsing of <c>:setvar</c>, the substitution of sqlcmd variables and the positions of lines.</summary>
	[Test]
	public void Interpreter_Helpers()
	{
		Assert.That(SqlServerInterpreter._ParseSetVar("x 1"), Is.EqualTo(("x", (string?) "1")));
		Assert.That(SqlServerInterpreter._ParseSetVar("x \"a \"\"b\"\"\""), Is.EqualTo(("x", (string?) "a \"b\"")));
		Assert.That(SqlServerInterpreter._ParseSetVar("x"), Is.EqualTo(("x", (string?) null)));
		Assert.That(SqlServerInterpreter._ParseSetVar(""), Is.Null);

		Dictionary<string, string> v = new(StringComparer.OrdinalIgnoreCase) { ["s"] = "dbo" };
		string? lookup(string name) => (v.TryGetValue(name, out string? r) ? r : null);
		Assert.That(SqlServerInterpreter._Substitute("SELECT * FROM $(S).t -- $(none)", lookup), Is.EqualTo("SELECT * FROM dbo.t -- $(none)"));
		Assert.That(SqlServerInterpreter._Substitute("SELECT '$(s) $(none)'", lookup), Is.EqualTo("SELECT 'dbo $(none)'"));
		Assert.Throws<InvalidOperationException>(() => SqlServerInterpreter._Substitute("SELECT $(none)", lookup));

		Assert.That(SqlServerInterpreter._GetLinePosition("a\n  b\nc", 2), Is.EqualTo(4));
		Assert.That(SqlServerInterpreter._GetLinePosition("a", 3), Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: database                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the connection, the recognized product and the properties of the server item.</summary>
	[Test]
	public async Task Connect_Server()
	{
		SqlServerProvider p = await _OpenAsync();
		IReadOnlyList<CatalogProperty> properties = await p.Catalog.Items[0].GetPropertiesAsync();

		Assert.That(p.Catalog.Items[0].Kind, Is.EqualTo(CatalogKind.Server));
		Assert.That(properties.Single(m => m.Key == "version").Value as string, Does.StartWith("SQL Server 20"));
		Assert.That(properties.Select(m => m.Key), Does.Contain("database").And.Contain("schema").And.Contain("collation"));
		if(_Odbc) { Assert.That(_Host!.GuestProduct, Does.StartWith("SQL Server 20")); }
	}


	/// <summary>Tests that a wrong password is an error of the sign-in.</summary>
	[Test]
	public async Task Connect_WrongPassword()
	{
		_RequireSqlClient("the connection string of SqlClient");
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("No test database."); }

		SqlConnectionStringBuilder b = new(cs) { Password = "wrong" + Guid.NewGuid().ToString("N") };
		await using SqlServerProvider p = new() { EnhancedConnectionString = b.ConnectionString };
		Exception? error = null;
		try { await p.OpenAsync(); }
		catch(Exception ex) { error = ex; }

		Assert.That(error, Is.Not.Null);
		Assert.That(p.IsAuthenticationError(error!), Is.True);
	}


	/// <summary>Tests the values of the types of SQL Server.</summary>
	/// <remarks>As guest of ODBC, <c>datetimeoffset</c> and <c>time</c>, whose SQL types System.Data.Odbc does not know, are
	///          read as text and converted.</remarks>
	[Test]
	public async Task Query_Types()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string offset = "CAST('2024-02-29 03:04:05.1234567 +02:00' AS datetimeoffset)";
		string time = "CAST('12:34:56.1234567' AS time(7))";

		List<object?[]> rows = _Rows(await _ExecuteAsync(ip, "SELECT CAST(42 AS int), CAST(12345678901234567890123456789012.5 AS decimal(38, 1)), CAST(1.5 AS decimal(10, 2)), " +
															 "CAST('2024-02-29 03:04:05.1234567' AS datetime2(7)), " + offset + ", " +
															 "CAST('6F9619FF-8B86-D011-B42D-00C04FC964FF' AS uniqueidentifier), 0x00FF, N'Ä€', CAST('<a/>' AS xml), " +
															 "CAST(1 AS bit), CAST(NULL AS int), " + time));
		object?[] r = rows[0];

		Assert.That(r[0], Is.EqualTo(42));
		Assert.That(r[1], Is.EqualTo("12345678901234567890123456789012.5"));
		Assert.That(r[2], Is.EqualTo(1.5m));
		Assert.That(r[3], Is.EqualTo(new DateTime(2024, 2, 29, 3, 4, 5).AddTicks(1234567)));
		Assert.That(r[4], Is.EqualTo(new DateTimeOffset(2024, 2, 29, 3, 4, 5, TimeSpan.FromHours(2)).AddTicks(1234567)));
		Assert.That(r[5]?.ToString(), Is.EqualTo("6f9619ff-8b86-d011-b42d-00c04fc964ff").IgnoreCase);
		Assert.That(r[6], Is.EqualTo(new byte[] { 0, 255 }));
		Assert.That(r[7], Is.EqualTo("Ä€"));
		Assert.That(r[8], Is.EqualTo("<a />").Or.EqualTo("<a/>"));
		Assert.That(r[9], Is.EqualTo(true));
		Assert.That(r[10], Is.Null.Or.EqualTo(DBNull.Value));
		Assert.That(r[11], Is.EqualTo(new TimeSpan(0, 12, 34, 56).Add(TimeSpan.FromTicks(1234567))));
	}


	/// <summary>Tests that values of CLR types are read as their bytes.</summary>
	[Test]
	public async Task Query_ClrTypes()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();

		SqlRun run = await _ExecuteAsync(ip, "SELECT hierarchyid::Parse('/1/2/'), geography::Point(47.5, 16.2, 4326), geometry::STGeomFromText('POINT(1 2)', 0)");
		object?[] r = _Rows(run)[0];

		Assert.That(r.All(m => m is byte[] b && (b.Length > 0)), Is.True, string.Join(", ", r.Select(m => m?.GetType().Name)));
		Assert.That(run.Tables[0].Columns[0].DataTypeName, Is.EqualTo(_Odbc ? "udt" : "hierarchyid"), "The ODBC driver names CLR types udt.");
	}

	/// <summary>Tests that errors read the same with SqlClient and as guest of ODBC: without SQL state and driver name, and
	///          without the repetition of the ODBC driver.</summary>
	[Test]
	public async Task Error_Messages()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_em";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int CONSTRAINT " + t + "_pk PRIMARY KEY)");

		SqlRun run = await _RunAsync(ip, "SELECT * FROM " + _Prefix + "_none");
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Is.EqualTo("Invalid object name '" + _Prefix + "_none'."));

		run = await _RunAsync(ip, "INSERT INTO " + t + " VALUES (1), (1)");
		Assert.That(run.Results.OfType<SqlError>().Single().Message.Replace("\r\n", "\n"),
					Is.EqualTo("Violation of PRIMARY KEY constraint '" + t + "_pk'. Cannot insert duplicate key in object 'dbo." + t + "'. The duplicate key value is (1).\n" +
							   "The statement has been terminated."));

		run = await _RunAsync(ip, "PRINT 'hello'");
		Assert.That(_Messages(run), Has.Some.EqualTo("hello"));

		run = await _RunAsync(ip, "SELECT * FROM " + _Prefix + "_none");
		Assert.That(SqlServerCatalog._IsError(run.Results.OfType<SqlError>().Single().Exception, 208), Is.True, "The number of the error is still known.");
	}


	/// <summary>Tests the types that SQL Server 2025 adds: <c>json</c> and <c>vector</c>.</summary>
	[Test]
	public async Task Query_Types2025()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		List<object?[]> version = _Rows(await _ExecuteAsync(ip, "SELECT CAST(SERVERPROPERTY('ProductMajorVersion') AS int)"));
		if(Convert.ToInt32(version[0][0]) < 17) { Assert.Ignore("Needs SQL Server 2025."); }

		object?[] r = _Rows(await _ExecuteAsync(ip, "SELECT CAST('{\"a\":1}' AS json), CAST('[1,2,3]' AS vector(3))"))[0];
		Assert.That(r[0]?.ToString(), Does.Contain("\"a\""));
		if(_Odbc) { Assert.That(r[1]?.ToString(), Does.StartWith("[1")); }
		else { Assert.That(r[1], Is.EqualTo("[1,2,3]")); }
	}


	/// <summary>Tests the messages of <c>PRINT</c>, <c>RAISERROR</c> and <c>USE</c>.</summary>
	[Test]
	public async Task Messages_Server()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string db = p.Connection.Database;

		SqlRun run = await _ExecuteAsync(ip, "PRINT 'hello'; RAISERROR('progress %d', 10, 1, 5) WITH NOWAIT; SELECT 1\nGO\nUSE " + db);
		List<string> messages = _Messages(run);

		Assert.That(messages, Has.Some.Contains("hello"));
		Assert.That(messages, Has.Some.Contains("progress 5"));
		Assert.That(messages, Has.Some.Contains(db));
		if(!_Odbc) { Assert.That(messages.Single(m => m.Contains("progress 5")), Does.Contain("Msg 50000")); }
	}


	/// <summary>Tests the position of an error in a batch and of an error in a created procedure.</summary>
	[Test]
	public async Task Error_Position()
	{
		_RequireSqlClient("line numbers of errors");
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();

		string script = "DECLARE @x int = 1;\nSELECT @x;\n  SELECT * FROM " + _Prefix + "_none;";
		SqlRun run = await _RunAsync(ip, script);
		SqlError error = run.Results.OfType<SqlError>().Single();
		Assert.That(error.Position, Is.EqualTo(script.IndexOf("SELECT *", StringComparison.Ordinal)));

		string proc = _Prefix + "_p";
		_Drops.Add("DROP PROCEDURE IF EXISTS " + proc);
		script = "CREATE PROCEDURE " + proc + " AS\nBEGIN\n  SELECT 1;\n  SELEC 2;\nEND";
		run = await _RunAsync(ip, script);
		error = run.Results.OfType<SqlError>().Single();
		Assert.That(error.Position, Is.EqualTo(script.IndexOf("SELEC 2", StringComparison.Ordinal)));
	}


	/// <summary>Tests bind variables.</summary>
	[Test]
	public async Task Bind_Variables()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		ip.BindVariables.Set(SqlBindVariable.Parse("id", SqlBindType.AUTO, "7"), SqlBindVariable.Parse("name", SqlBindType.TEXT, "Ä€"));

		List<object?[]> rows = _Rows(await _ExecuteAsync(ip, "SELECT :id + 1, :name, :ID"));
		Assert.That(rows[0][0], Is.EqualTo(8));
		Assert.That(rows[0][1], Is.EqualTo("Ä€"));
		Assert.That(rows[0][2], Is.EqualTo(7));
	}


	/// <summary>Tests <c>GO n</c>.</summary>
	[Test]
	public async Task Go_Repeat()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip);

		SqlRun run = await _ExecuteAsync(ip, "INSERT INTO " + t + " (id) SELECT COALESCE(MAX(id), 0) + 1 FROM " + t + "\nGO 4\nSELECT COUNT(*) FROM " + t);
		Assert.That(_Rows(run).Last()[0], Is.EqualTo(4));
		Assert.That(run.Results.OfType<SqlRowsAffected>().Select(m => m.Count), Does.Contain(3));

		run = await _RunAsync(ip, "BEGIN TRAN\nGO 2");
		Assert.That(run.Results.OfType<SqlError>(), Is.Not.Empty);
	}


	/// <summary>Tests the sqlcmd commands.</summary>
	[Test]
	public async Task SqlCmd_Commands()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();

		SqlRun run = await _ExecuteAsync(ip, ":setvar v \"a b\"\nSELECT '$(v)', N'$(SQLCMDDBNAME)'\n:r other.sql\n:connect x\n!!dir");
		object?[] r = _Rows(run)[0];
		Assert.That(r[0], Is.EqualTo("a b"));
		Assert.That(r[1], Is.EqualTo(p.Connection.Database));
		Assert.That(run.Results.OfType<SqlMessage>().Count(m => m.Severity == SqlMessageSeverity.WARNING), Is.EqualTo(3));

		run = await _ExecuteAsync(ip, ":setvar s dbo;\n:setvar sep \";\";\nSELECT '$(sep)', SCHEMA_ID('$(s)'), COUNT(*) FROM $(s).sysobjects WHERE 1 = 0;");
		Assert.That(_Rows(run)[0], Is.EqualTo(new object[] { ";", 1, 0 }));

		run = await _RunAsync(ip, ":setvar n 5\nSELECT $(n);\nSELECT $(undefined);\nSELECT 2;", false);
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("undefined"));
		Assert.That(_Rows(run).Select(m => m[0]), Is.EqualTo(new object[] { 5, 2 }));

		run = await _RunAsync(ip, "SELECT 1/0\nGO\nSELECT 2", false);
		Assert.That(_Rows(run), Has.Count.EqualTo(1));

		run = await _RunAsync(ip, ":on error exit\nSELECT 1/0\nGO\nSELECT 2", false);
		Assert.That(_Rows(run), Is.Empty);

		run = await _RunAsync(ip, ":on error ignore\nSELECT 1/0\nGO\nSELECT 2", true);
		Assert.That(_Rows(run).Select(m => m[0]), Is.EqualTo(new object[] { 2 }));

		run = await _ExecuteAsync(ip, "SELECT $(n)");
		Assert.That(_Rows(run)[0][0], Is.EqualTo(5), "sqlcmd variables are kept for the next scripts.");
		await _ExecuteAsync(ip, ":setvar n");
		run = await _RunAsync(ip, "SELECT $(n)");
		Assert.That(run.Results.OfType<SqlError>(), Is.Not.Empty, ":setvar without value removes the variable.");
	}


	/// <summary>Tests the transactions of the client, savepoints and the comparison with the transaction of the server.</summary>
	[Test]
	public async Task Transactions()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip);

		await _ExecuteAsync(ip, "BEGIN TRAN; INSERT INTO " + t + " VALUES (1, 'a'); SAVE TRAN sp; INSERT INTO " + t + " VALUES (2, 'b'); ROLLBACK TRAN sp");
		Assert.That(p.Transaction, Is.Not.Null);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(1));
		await _ExecuteAsync(ip, "ROLLBACK");
		Assert.That(p.Transaction, Is.Null);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(0));

		if(!_Odbc)
		{
			await _ExecuteAsync(ip, "BEGIN TRAN");
			SqlRun run = await _ExecuteAsync(ip, "DECLARE @x int = 1;\nINSERT INTO " + t + " VALUES (@x, 'x');\nCOMMIT;");
			Assert.That(p.Transaction, Is.Null);
			Assert.That(_Messages(run), Has.Some.Contains("committed"));
			Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(1));

			await _ExecuteAsync(ip, "BEGIN TRAN");
			run = await _RunAsync(ip, "SET XACT_ABORT ON;\nINSERT INTO " + t + " VALUES (1, 'dup');");
			Assert.That(run.Results.OfType<SqlError>(), Is.Not.Empty);
			Assert.That(p.Transaction, Is.Null);
			Assert.That(_Messages(run), Has.Some.Contains("rolled back"));
			await _ExecuteAsync(ip, "SET XACT_ABORT OFF");
		}

		SqlRun open = await _ExecuteAsync(ip, "DECLARE @y int = 2;\nBEGIN TRAN;\nINSERT INTO " + t + " VALUES (@y, 'y');");
		Assert.That(p.Transaction, Is.Null);
		Assert.That(open.Results.OfType<SqlMessage>().Where(m => m.Severity == SqlMessageSeverity.WARNING).Select(m => m.Text), Has.Some.Contains("@@TRANCOUNT 1"));
		await _ExecuteAsync(ip, "ROLLBACK");
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT @@TRANCOUNT"))[0][0], Is.EqualTo(0));
	}


	/// <summary>Tests the transaction log of savepoints.</summary>
	[Test]
	public async Task Transactions_Log()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip);

		await _ExecuteAsync(ip, "BEGIN TRAN; INSERT INTO " + t + " VALUES (1, 'a'); SAVE TRAN sp; INSERT INTO " + t + " VALUES (2, 'b')");
		Assert.That(ip.TransactionLog.Entries.Count(m => m.Statement?.Kind == SqlStatementKind.DML), Is.EqualTo(2));
		await _ExecuteAsync(ip, "ROLLBACK TRANSACTION sp");
		Assert.That(ip.TransactionLog.Entries.Count(m => (m.Statement?.Kind == SqlStatementKind.DML) && (m.State == SqlTransactionLogEntryState.OPEN)), Is.EqualTo(1));
		await _ExecuteAsync(ip, "COMMIT");
	}


	/// <summary>Tests the bulk insert with more rows and parameters than one statement takes.</summary>
	[Test]
	public async Task BulkInsert()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip);

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["id", "s"], new SqlBulkOptions() { BatchSize = 5000 }))
		{
			for(int i = 1; i <= 2500; i++) { await bulk.WriteAsync([i, "row " + i]); }
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(2500));
		}
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*), MAX(s) FROM " + t))[0], Is.EqualTo(new object[] { 2500, "row 999" }));
		Assert.That(p.Supports(SqlServerCapabilities.BULK_COPY), Is.EqualTo(!_Odbc));
	}


	/// <summary>Tests the bulk insert of values of several types, as values of their types and as text, with an identity column,
	///          a trigger and a check constraint.</summary>
	[Test]
	public async Task BulkInsert_Types()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_bt";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int IDENTITY(1, 1) PRIMARY KEY, n decimal(10, 2) NULL, d date NULL, ts datetime2(3) NULL, b bit NULL, " +
								"g uniqueidentifier NULL, v varbinary(10) NULL, s nvarchar(20) NULL DEFAULT 'default', c int NULL CHECK (c >= 0), x int NULL)");
		await _ExecuteAsync(ip, "CREATE TRIGGER " + _Prefix + "_btr ON " + t + " AFTER INSERT AS UPDATE " + t + " SET x = 1 WHERE id IN (SELECT id FROM inserted)");

		Guid g = Guid.NewGuid();
		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["id", "n", "d", "ts", "b", "g", "v", "s", "c"]))
		{
			Assert.That(((SqlServerBulkInsert) bulk).UsesBulkCopy, Is.EqualTo(!_Odbc));
			await bulk.WriteAsync([10, 1.25m, new DateTime(2024, 2, 29), new DateTime(2024, 1, 2, 3, 4, 5, 678), true, g, new byte[] { 1, 2 }, "a", 1]);
			await bulk.WriteAsync([11, "2.5", "2024-03-01", "2024-01-02 03:04:05.678", "1", g.ToString(), new byte[] { 3 }, null, null]);
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(2));
		}
		List<object?[]> rows = _Rows(await _ExecuteAsync(ip, "SELECT id, n, CONVERT(char(10), d, 23), CONVERT(char(23), ts, 121), b, g, v, s, c, x FROM " + t + " ORDER BY id"));
		Assert.That(rows[0], Is.EqualTo(new object?[] { 10, 1.25m, "2024-02-29", "2024-01-02 03:04:05.678", true, g, new byte[] { 1, 2 }, "a", 1, 1 }));
		Assert.That(rows[1], Is.EqualTo(new object?[] { 11, 2.5m, "2024-03-01", "2024-01-02 03:04:05.678", true, g, new byte[] { 3 }, null, null, 1 }));

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["n"]))
		{
			await bulk.WriteAsync([3m]);
			await bulk.CompleteAsync();
		}
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT id, s, x FROM " + t + " WHERE n = 3"))[0], Is.EqualTo(new object?[] { 12, "default", 1 }));

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["c"]))
		{
			await bulk.WriteAsync([-1]);
			Assert.That(async () => await bulk.CompleteAsync(), Throws.InstanceOf<SqlBulkInsertException>());
		}
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(3));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT is_not_trusted FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID('" + t + "')"))[0][0], Is.False);
	}


	/// <summary>Tests that a failed batch in a transaction of the caller inserts none of its rows and the transaction goes on.</summary>
	[Test]
	public async Task BulkInsert_FailedBatch()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip);

		await p.BeginTransactionAsync();
		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["id", "s"], new SqlBulkOptions() { BatchSize = 10 }))
		{
			Assert.That(bulk.OwnsTransaction, Is.False);
			for(int i = 1; i <= 10; i++) { await bulk.WriteAsync([i, "a"]); }
			for(int i = 11; i <= 15; i++) { await bulk.WriteAsync([i, "b"]); }
			await bulk.WriteAsync([3, "dup"]);
			SqlBulkInsertException? ex = await Assert.ThrowsAsync<SqlBulkInsertException>(async () => await bulk.FlushAsync());
			Assert.That(ex!.FirstRow, Is.EqualTo(10));
			Assert.That(ex.Count, Is.EqualTo(6));
		}
		Assert.That(p.Transaction, Is.Not.Null);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(10));
		await p.CommitAsync();
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*), @@TRANCOUNT FROM " + t))[0], Is.EqualTo(new object[] { 10, 0 }));
	}


	/// <summary>Tests the bulk insert into a table with a column of a CLR type, which inserts with INSERT statements: texts and bytes as
	///          text for CLR types, texts for binary columns, NULL in binary columns and the fractions of datetime2.</summary>
	[Test]
	public async Task BulkInsert_ClrType()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_bh";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int PRIMARY KEY, h hierarchyid NULL, bin varbinary(10) NULL, dt datetime2 NULL)");

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["id", "h", "bin", "dt"]))
		{
			Assert.That(((SqlServerBulkInsert) bulk).UsesBulkCopy, Is.False);
			Assert.That(bulk.Columns.Select(m => m.Type), Is.EqualTo(new[] { typeof(int), typeof(string), typeof(byte[]), typeof(DateTime) }), "CLR types are written as text.");
			await bulk.WriteAsync([1, "/1/2/", null, new DateTime(2024, 1, 2, 3, 4, 5).AddTicks(1234567)]);
			await bulk.WriteAsync([2, null, "0x0102", null]);
			await bulk.WriteAsync([3, "0x58", null, null]);
			await bulk.CompleteAsync();
		}
		List<object?[]> rows = _Rows(await _ExecuteAsync(ip, "SELECT h.ToString(), CONVERT(varchar(20), bin, 1), CONVERT(varchar(30), dt, 121) FROM " + t + " ORDER BY id"));
		Assert.That(rows[0], Is.EqualTo(new object?[] { "/1/2/", null, "2024-01-02 03:04:05.1234567" }), "Seven digits of the fraction, also as guest.");
		Assert.That(rows[1], Is.EqualTo(new object?[] { null, "0x0102", null }), "NULL in binary columns, binary values as text.");
		Assert.That(rows[2][0], Is.EqualTo("/1/"), "The bytes of a CLR value as text, as the CSV export writes them.");
	}


	/// <summary>Creates the objects of a schema for the tests of the export.</summary>
	/// <param name="ip">Interpreter.</param>
	/// <returns>Returns the name of the schema.</returns>
	private async Task<string> _CreateExportSchemaAsync(ISqlInterpreter ip)
	{
		string s = _Prefix + "_x";
		foreach(string i in new[] { "SYNONYM " + s + ".syn", "VIEW " + s + ".v", "PROCEDURE " + s + ".p", "TABLE " + s + ".b", "TABLE " + s + ".a", "FUNCTION " + s + ".f",
									"TYPE " + s + ".tt", "TYPE " + s + ".code", "SEQUENCE " + s + ".seq" })
		{
			_Drops.Add("DROP " + i.Split(' ')[0] + " IF EXISTS " + i.Split(' ')[1]);
		}
		_Drops.Add("DROP SCHEMA IF EXISTS " + s);

		await _ExecuteAsync(ip, "CREATE SCHEMA " + s);
		await _ExecuteAsync(ip, "CREATE TYPE " + s + ".code FROM nvarchar(10) NOT NULL");
		await _ExecuteAsync(ip, "CREATE TYPE " + s + ".tt AS TABLE (k int PRIMARY KEY, c " + s + ".code)");
		await _ExecuteAsync(ip, "CREATE SEQUENCE " + s + ".seq AS int START WITH 10 INCREMENT BY 5");
		await _ExecuteAsync(ip, "CREATE FUNCTION " + s + ".f (@x int) RETURNS int AS BEGIN RETURN @x * 2 END");
		await _ExecuteAsync(ip, "CREATE TABLE " + s + ".a (id int IDENTITY(1, 1) CONSTRAINT pk_a PRIMARY KEY, name nvarchar(100) NULL, c " + s + ".code NULL, " +
								"n decimal(12, 4) NULL, m money NULL, fl float NULL, d datetime2(3) NULL, dt datetime NULL, dto datetimeoffset NULL, t time NULL, " +
								"bin varbinary(20) NULL, g uniqueidentifier NULL, h hierarchyid NULL, geo geometry NULL, var sql_variant NULL, x xml NULL, " +
								"dbl AS (" + s + ".f(id)), nr int NULL DEFAULT (NEXT VALUE FOR " + s + ".seq), rv rowversion, CONSTRAINT ck_a_n CHECK (n >= 0))");
		await _ExecuteAsync(ip, "CREATE TABLE " + s + ".b (id int PRIMARY KEY, a int NULL CONSTRAINT fk_b_a REFERENCES " + s + ".a (id), note varchar(20) NULL)");
		await _ExecuteAsync(ip, "CREATE INDEX ix_b_note ON " + s + ".b (note) INCLUDE (a)");
		await _ExecuteAsync(ip, "CREATE VIEW " + s + ".v AS SELECT id, " + s + ".f(id) AS f2, name FROM " + s + ".a");
		await _ExecuteAsync(ip, "CREATE PROCEDURE " + s + ".p AS SELECT COUNT(*) FROM " + s + ".v");
		await _ExecuteAsync(ip, "CREATE TRIGGER " + s + ".tr_b ON " + s + ".b AFTER INSERT AS UPDATE " + s + ".b SET note = 'trigger' WHERE id IN (SELECT id FROM inserted)");
		await _ExecuteAsync(ip, "DISABLE TRIGGER " + s + ".tr_b ON " + s + ".b");
		await _ExecuteAsync(ip, "CREATE SYNONYM " + s + ".syn FOR " + s + ".a");
		await _ExecuteAsync(ip, "EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Table A', @level0type = N'SCHEMA', @level0name = N'" + s + "', " +
								"@level1type = N'TABLE', @level1name = N'a'");
		await _ExecuteAsync(ip, "EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Name', @level0type = N'SCHEMA', @level0name = N'" + s + "', " +
								"@level1type = N'TABLE', @level1name = N'a', @level2type = N'COLUMN', @level2name = N'name'");
		await _ExecuteAsync(ip, "GRANT SELECT ON " + s + ".a TO public");
		await _ExecuteAsync(ip, "INSERT INTO " + s + ".a (name, c, n, m, fl, d, dt, dto, t, bin, g, h, geo, var, x) VALUES " +
								"(N'Zeile' + CHAR(13) + CHAR(10) + N'zwei ''x'' ä€', N'A1', 12.3456, 1.25, 0.1, '2024-02-29 13:14:15.123', '2024-01-02 03:04:05.677', " +
								"'2024-01-02 03:04:05.1234567 +01:30', '23:59:59.1234567', 0x00FF10, '6F9619FF-8B86-D011-B42D-00C04FC964FF', '/1/2/', " +
								"geometry::STGeomFromText('POINT (1 2)', 4326), CAST(12.5 AS decimal(5, 2)), N'<r a=\"1\">x</r>'), " +
								"(NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL)");
		await _ExecuteAsync(ip, "INSERT INTO " + s + ".a (var) VALUES (N'text')");
		await _ExecuteAsync(ip, "INSERT INTO " + s + ".a (name) VALUES (N'deleted'); DELETE FROM " + s + ".a WHERE name = N'deleted'");
		await _ExecuteAsync(ip, "INSERT INTO " + s + ".b (id, a, note) VALUES (1, 1, 'eins'), (2, NULL, NULL)");
		return s;
	}


	/// <summary>Gets the contents of the schema of the export tests, to compare them before and after an import.</summary>
	/// <param name="ip">Interpreter.</param>
	/// <param name="s">Schema.</param>
	/// <returns>Returns the rows, the next values, the trigger state, the descriptions and the permissions as text.</returns>
	private static async Task<string> _ExportSnapshotAsync(ISqlInterpreter ip, string s)
	{
		string sql = "SELECT id, name, c, n, m, CONVERT(varchar(30), fl, 3), d, dt, CONVERT(varchar(40), dto, 126), CONVERT(varchar(20), t), bin, g, h.ToString(), geo.ToString(), geo.STSrid, var, " +
					 "CONVERT(varchar(30), SQL_VARIANT_PROPERTY(var, 'BaseType')), CONVERT(nvarchar(max), x), dbl, nr FROM " + s + ".a ORDER BY id;\n" +
					 "SELECT id, a, note FROM " + s + ".b ORDER BY id;\n" +
					 "SELECT IDENT_CURRENT('" + s + ".a'), (SELECT CONVERT(int, ISNULL(CONVERT(int, last_used_value) + CONVERT(int, increment), CONVERT(int, current_value))) FROM sys.sequences WHERE object_id = OBJECT_ID('" + s + ".seq'));\n" +
					 "SELECT name, is_disabled FROM sys.triggers WHERE parent_id = OBJECT_ID('" + s + ".b');\n" +
					 "SELECT name, is_disabled FROM sys.indexes WHERE object_id = OBJECT_ID('" + s + ".b') AND is_primary_key = 0 ORDER BY name;\n" +
					 "SELECT minor_id, CONVERT(nvarchar(100), value) FROM sys.extended_properties WHERE major_id = OBJECT_ID('" + s + ".a') ORDER BY minor_id;\n" +
					 "SELECT USER_NAME(grantee_principal_id), permission_name FROM sys.database_permissions WHERE major_id = OBJECT_ID('" + s + ".a');\n" +
					 "SELECT name, is_disabled, is_not_trusted FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID('" + s + ".b');\n" +
					 "SELECT " + s + ".f(21), (SELECT COUNT(*) FROM " + s + ".v), (SELECT COUNT(*) FROM " + s + ".syn);";
		SqlRun run = await _ExecuteAsync(ip, sql);
		return string.Join("\n", run.Tables.Select(m => string.Join("\n", m.Rows.Select(n => string.Join("|", n.Select(o => (o is byte[] b) ? Convert.ToHexString(b) :
																															  Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture)))))));
	}


	/// <summary>Tests the export of a schema with its rows, and the import of the script, which drops and creates the objects
	///          again.</summary>
	[Test]
	public async Task Export_Import_RoundTrip()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string s = await _CreateExportSchemaAsync(ip);
		string before = await _ExportSnapshotAsync(ip, s);

		ICatalogItem schema = await _FindAsync(p, s, CatalogKind.Schema);
		SqlServerExportOptions options = new() { Drop = true, RowsPerInsert = 1 };
		options.Items.Add(schema);
		string script = await new SqlServerExporter(p.Catalog, options).GetScriptAsync();

		Assert.That(script, Does.Contain("SET IDENTITY_INSERT " + s + ".a ON;"));
		Assert.That(script, Does.Contain("DROP TABLE IF EXISTS " + s + ".a;"));
		Assert.That(script, Does.Contain("(CAST(N'Zeile' AS nvarchar(max)) + NCHAR(13) + NCHAR(10) + N'zwei ''x'' ä€')"));
		Assert.That(script, Does.Contain("geometry::STGeomFromText(N'POINT (1 2)', 4326)"));
		Assert.That(script, Does.Contain("CAST(12.50 AS decimal(5, 2))"));
		Assert.That(script.IndexOf("CREATE FUNCTION", StringComparison.Ordinal), Is.LessThan(script.IndexOf("CREATE TABLE " + s + ".a", StringComparison.Ordinal)));
		Assert.That(script.IndexOf("INSERT INTO " + s + ".b", StringComparison.Ordinal), Is.LessThan(script.IndexOf("ADD CONSTRAINT fk_b_a", StringComparison.Ordinal)));
		Assert.That(script, Does.Contain("INSERT INTO " + s + ".a (id, name, c, n, m, fl, d, dt, dto, t, bin, g, h, geo, var, x, nr) VALUES"));

		SqlServerScriptResult result = await new SqlServerImporter(p.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Line + ": " + m.Message), Is.Empty);
		Assert.That(result.RolledBack, Is.False);
		p.Catalog.Invalidate();
		Assert.That(await _ExportSnapshotAsync(ip, s), Is.EqualTo(before));

		result = await new SqlServerImporter(p.Catalog).ExecuteScriptAsync(script, new SqlServerScriptOptions() { Transaction = false });
		Assert.That(result.Errors.Select(m => m.Line + ": " + m.Message), Is.Empty);
		Assert.That(await _ExportSnapshotAsync(ip, s), Is.EqualTo(before));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT @@TRANCOUNT, DB_NAME()"))[0][0], Is.EqualTo(0));
	}


	/// <summary>Tests the options of the export: structure only, data only, without permissions and descriptions.</summary>
	[Test]
	public async Task Export_Options()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string s = await _CreateExportSchemaAsync(ip);
		ICatalogItem table = await _FindAsync(p, s + ".b", CatalogKind.Table);

		SqlServerExportOptions options = new() { Data = false, Transaction = false, Triggers = false, Indexes = false };
		options.Items.Add(table);
		string script = await new SqlServerExporter(p.Catalog, options).GetScriptAsync();
		Assert.That(script, Does.Contain("CREATE TABLE " + s + ".b"));
		Assert.That(script, Does.Contain("IF SCHEMA_ID(N'" + s + "') IS NULL EXEC(N'CREATE SCHEMA " + s + "');"));
		Assert.That(script, Does.Not.Contain("INSERT INTO").And.Not.Contain("BEGIN TRANSACTION").And.Not.Contain("ix_b_note").And.Not.Contain("tr_b").And.Not.Contain("DROP"));
		Assert.That(script, Does.Contain("WITH CHECK ADD CONSTRAINT fk_b_a FOREIGN KEY"));

		options = new() { Structure = false, RowsPerInsert = 5000 };
		options.Items.Add(table);
		script = await new SqlServerExporter(p.Catalog, options).GetScriptAsync();
		Assert.That(script, Does.Not.Contain("CREATE"));
		Assert.That(script, Does.Contain("INSERT INTO " + s + ".b (id, a, note) VALUES\n    (1, 1, N'eins'),\n    (2, NULL, NULL);\nGO\n"));
		Assert.That(script, Does.Contain("BEGIN TRANSACTION;").And.Contain("COMMIT TRANSACTION;"));
	}


	/// <summary>Tests the import of a script with errors: in one transaction, without transaction, and without stop.</summary>
	[Test]
	public async Task Import_Errors()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip);
		string script = "INSERT INTO " + t + " VALUES (1, 'a');\nGO\n:setvar x 1\nINSERT INTO " + t + " VALUES (1, 'dup');\nGO\nBEGIN TRANSACTION;\nINSERT INTO " + t + " VALUES (2, 'b');\nGO\n" +
						"PRINT 'x'\nGO 3\n";

		SqlServerScriptResult result = await new SqlServerImporter(p.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Stopped && result.RolledBack, Is.True);
		Assert.That(result.Errors.Single().Line, Is.EqualTo(4));
		Assert.That(result.Errors.Single().Number, Is.EqualTo(3));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(0));

		result = await new SqlServerImporter(p.Catalog).ExecuteScriptAsync(script, new SqlServerScriptOptions() { StopOnError = false });
		Assert.That(result.Stopped || result.RolledBack, Is.False);
		Assert.That(result.Errors.Count, Is.EqualTo(1));
		Assert.That(result.Skipped, Is.EqualTo(2));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(2));

		await _ExecuteAsync(ip, "DELETE FROM " + t);
		result = await new SqlServerImporter(p.Catalog).ExecuteScriptAsync(script, new SqlServerScriptOptions() { Transaction = false, StopOnError = false });
		Assert.That(result.Errors.Count, Is.EqualTo(1));
		Assert.That(result.CommittedOpenTransaction, Is.True);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*), @@TRANCOUNT FROM " + t))[0], Is.EqualTo(new object[] { 2, 0 }));

		result = await new SqlServerImporter(p.Catalog).ExecuteScriptAsync("SET XACT_ABORT ON;\nINSERT INTO " + t + " VALUES (3, 'c');\nINSERT INTO " + t + " VALUES (3, 'c');\n" +
																		  "INSERT INTO " + t + " VALUES (4, 'd');", new SqlServerScriptOptions() { StopOnError = false });
		Assert.That(result.Stopped && result.RolledBack, Is.True);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(2));
	}

	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods: catalog and editing                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a child of a catalog item by its name or display name and fails if it does not exist.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name or display name of the child.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		IReadOnlyList<ICatalogItem> children = await item.GetChildrenAsync();
		ICatalogItem? rval = children.FirstOrDefault(m => (m.Name == name) || (m.DisplayName == name));
		Assert.That(rval, Is.Not.Null, name + " is not a child of " + item.DisplayName + ": " + string.Join(", ", children.Select(m => m.DisplayName)));
		return rval!;
	}


	/// <summary>Gets the names of the children of a folder of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="folder">Display name of the folder.</param>
	/// <returns>Returns the names.</returns>
	private static async Task<string[]> _NamesAsync(ICatalogItem item, string folder)
	{
		return (await (await _ChildAsync(item, folder)).GetChildrenAsync()).Select(m => m.Name).ToArray();
	}


	/// <summary>Finds a catalog item and fails if it does not exist.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="name">Qualified name.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the item.</returns>
	private static async Task<ICatalogItem> _FindAsync(SqlServerProvider provider, string name, CatalogKind kind)
	{
		ICatalogItem? rval = await provider.Catalog.FindAsync(name, kind);
		Assert.That(rval, Is.Not.Null, kind.Key + " " + name + " not found.");
		return rval!;
	}


	/// <summary>Applies the changes of an edited result.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="changes">Changes.</param>
	/// <returns>Returns the script of the changes and the errors.</returns>
	private static async Task<(string Script, List<string> Errors)> _TryApplyAsync(ISqlInterpreter interpreter, SqlTableChanges changes)
	{
		string script = changes.GetScript(interpreter.Language);
		SqlRun run = new(script);
		await run.CollectAsync(interpreter.ApplyChangesAsync(changes));
		return (script, run.Results.OfType<SqlError>().Select(m => m.Message).ToList());
	}


	/// <summary>Applies the changes of an edited result and fails on errors.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="changes">Changes.</param>
	/// <returns>Returns the script of the changes.</returns>
	private static async Task<string> _ApplyAsync(ISqlInterpreter interpreter, SqlTableChanges changes)
	{
		(string script, List<string> errors) = await _TryApplyAsync(interpreter, changes);
		Assert.That(errors, Is.Empty, script);
		return script;
	}


	/// <summary>Reads a query and determines its edit target.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="query">Query.</param>
	/// <returns>Returns the target.</returns>
	private static async Task<SqlEditTarget> _TargetAsync(SqlServerProvider provider, ISqlInterpreter interpreter, string query)
	{
		SqlTable table = (await _ExecuteAsync(interpreter, query)).Tables.Single();
		return await interpreter.GetEditTargetAsync(table, new SqlCatalogCache(provider.Catalog));
	}


	/// <summary>Analyzes a text in Transact-SQL with the cursor marked by a pipe character.</summary>
	/// <param name="text">Text with a pipe character at the cursor.</param>
	/// <returns>Returns the context.</returns>
	private static SqlCompletionContext _Analyze(string text)
	{
		int pos = text.IndexOf('|');
		return SqlCompletionAnalyzer.Analyze(SqlServerLanguage.Instance, text.Remove(pos, 1), pos);
	}


	/// <summary>Creates the tables of the catalog tests: a parent table, a table with identity, foreign key, default, unique and
	///          check constraints, computed and <c>rowversion</c> columns, an index and a trigger, and a view.</summary>
	/// <param name="ip">Interpreter.</param>
	/// <returns>Returns the names of the parent table, the table, the view, the trigger and the index.</returns>
	private async Task<(string D, string T, string V, string G, string X)> _CreateCatalogTablesAsync(ISqlInterpreter ip)
	{
		string d = _Prefix + "_d", t = _Prefix + "_t", v = _Prefix + "_v", g = _Prefix + "_g", x = _Prefix + "_x";
		_Drops.AddRange(["DROP VIEW IF EXISTS " + v, "DROP TABLE IF EXISTS " + t, "DROP TABLE IF EXISTS " + d]);
		await _ExecuteAsync(ip, "CREATE TABLE " + d + " (id int NOT NULL CONSTRAINT " + d + "_pk PRIMARY KEY);\n" +
								"CREATE TABLE " + t + " (id int IDENTITY(1,1) NOT NULL CONSTRAINT " + t + "_pk PRIMARY KEY, " +
								"d_id int NULL CONSTRAINT " + t + "_fk REFERENCES " + d + " ON DELETE CASCADE, " +
								"name nvarchar(50) NOT NULL CONSTRAINT " + t + "_df DEFAULT N'n' CONSTRAINT " + t + "_uk UNIQUE, " +
								"price decimal(8,2) NULL CONSTRAINT " + t + "_ck CHECK (price >= 0), total AS (price * 2), rv rowversion);\n" +
								"CREATE INDEX " + x + " ON " + t + " (d_id) INCLUDE (price);\n" +
								"GO\nCREATE TRIGGER " + g + " ON " + t + " AFTER INSERT AS SET NOCOUNT ON;\nGO\n" +
								"CREATE VIEW " + v + " AS SELECT id, name FROM dbo." + t + ";");
		return (d, t, v, g, x);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: catalog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the tree of the server: databases with the home database first, the server folders, the schemas and
	///          folders of the home database and the folders of a schema.</summary>
	[Test]
	public async Task Catalog_Tree()
	{
		SqlServerProvider p = await _OpenAsync();
		SqlServerCatalog catalog = (SqlServerCatalog) p.Catalog;
		ICatalogItem server = catalog.Items[0];
		IReadOnlyList<ICatalogItem> children = await server.GetChildrenAsync();
		Assert.That(children.Select(m => m.DisplayName), Is.EqualTo(new[] { "Databases", "Logins", "Server Roles", "Credentials", "Linked Servers", "Server Triggers",
																			 "SQL Server Agent Jobs" }));

		IReadOnlyList<ICatalogItem> databases = await children[0].GetChildrenAsync();
		Assert.That(databases[0].Name, Is.EqualTo(await catalog.GetHomeDatabaseAsync()));
		Assert.That(databases[0].Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.False);
		ICatalogItem master = databases.Single(m => m.Name == "master");
		Assert.That(master.Flags.HasFlag(CatalogItemFlag.SYSTEM) && master.Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.True);
		Assert.That(master.QualifiedName, Is.EqualTo("master"));
		Assert.That(databases[0].QualifiedName, Is.Empty);

		IReadOnlyList<ICatalogItem> home = await databases[0].GetChildrenAsync();
		Assert.That(home[0].Name, Is.EqualTo("dbo"));
		Assert.That(home.Select(m => m.DisplayName), Does.Contain("Database Triggers").And.Contain("Security").And.Contain("Storage"));
		ICatalogItem sys = home.Single(m => m.Name == "sys");
		Assert.That(sys.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That((await sys.GetChildrenAsync()).Select(m => m.DisplayName), Is.EqualTo(new[] { "Views", "Procedures", "Functions" }));
		Assert.That((await home[0].GetChildrenAsync()).Select(m => m.DisplayName),
					Is.EqualTo(new[] { "Tables", "Views", "Synonyms", "Sequences", "Procedures", "Functions", "Types", "Other Objects" }));

		Assert.That(await _NamesAsync(home.Single(m => m.DisplayName == "Security"), "Users"), Does.Contain("dbo"));
	}


	/// <summary>Tests the columns, constraints, indexes, triggers and references of tables and views.</summary>
	[Test]
	public async Task Catalog_Tables()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		(string d, string t, string v, string g, string x) = await _CreateCatalogTablesAsync(ip);

		ICatalogItem table = await _FindAsync(p, t, CatalogKind.Table);
		Assert.That(table, Is.InstanceOf<SqlServerTableItem>());
		Assert.That(table.QualifiedName, Is.EqualTo("dbo." + t));
		Assert.That((await table.GetChildrenAsync()).Select(m => m.DisplayName),
					Is.EqualTo(new[] { "Columns", "Constraints", "Indexes", "Triggers", "Statistics", "Referenced by" }));

		IReadOnlyList<ICatalogItem> columns = await (await _ChildAsync(table, "Columns")).GetChildrenAsync();
		Assert.That(columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "d_id", "name", "price", "total", "rv" }));
		Assert.That(columns[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY) && columns[0].Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(columns[1].Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);
		Assert.That(columns[2].Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(columns[4].Flags.HasFlag(CatalogItemFlag.GENERATED) && columns[5].Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(((IColumnItem) columns[2]).DataType, Is.EqualTo("nvarchar(50)"));
		Assert.That(((IColumnItem) columns[3]).DataType, Is.EqualTo("decimal(8, 2)"));
		Assert.That(((IColumnItem) columns[5]).DataType, Is.EqualTo("rowversion"));

		string[] constraints = await _NamesAsync(table, "Constraints");
		Assert.That(constraints, Is.SupersetOf(new[] { t + "_pk", t + "_fk", t + "_uk", t + "_ck", t + "_df" }));
		Assert.That(await _NamesAsync(table, "Indexes"), Is.SupersetOf(new[] { t + "_pk", t + "_uk", x }));
		Assert.That(await _NamesAsync(table, "Triggers"), Is.EqualTo(new[] { g }));
		Assert.That(await ((ITableItem) table).GetKeyColumnsAsync(), Is.EqualTo(new[] { "id" }));
		Assert.That(((ITableItem) table).IsUpdatable, Is.True);

		ICatalogItem parent = await _FindAsync(p, d, CatalogKind.Table);
		Assert.That((await (await _ChildAsync(parent, "Referenced by")).GetChildrenAsync()).Select(m => m.DisplayName), Has.Some.Contains(t));
		ICatalogItem view = await _FindAsync(p, v, CatalogKind.View);
		Assert.That((await view.GetChildrenAsync()).Select(m => m.DisplayName), Does.Contain("Columns").And.Contain("Uses"));
		Assert.That((await (await _ChildAsync(view, "Uses")).GetChildrenAsync()).Select(m => m.DisplayName), Has.Some.Contains(t));
	}


	/// <summary>Tests that items are found by one, two and three part names, in other databases and through synonyms.</summary>
	[Test]
	public async Task Catalog_Find()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string home = await ((SqlServerCatalog) p.Catalog).GetHomeDatabaseAsync();
		string t = await _CreateTableAsync(ip), y = _Prefix + "_y";
		_Drops.Insert(0, "DROP SYNONYM IF EXISTS " + y);
		await _ExecuteAsync(ip, "CREATE SYNONYM " + y + " FOR dbo." + t);

		ICatalogItem table = await _FindAsync(p, t, CatalogKind.Table);
		Assert.That(await p.Catalog.FindAsync("dbo." + t, CatalogKind.Table), Is.SameAs(table));
		Assert.That(await p.Catalog.FindAsync("[" + home + "].[dbo].[" + t + "]", CatalogKind.Table), Is.SameAs(table));
		Assert.That(await p.Catalog.FindAsync("dbo." + t + ".s", CatalogKind.Column), Is.Not.Null);
		Assert.That((await _FindAsync(p, "master", CatalogKind.Database)).Name, Is.EqualTo("master"));
		Assert.That((await _FindAsync(p, "dbo", CatalogKind.Schema)).Name, Is.EqualTo("dbo"));

		ICatalogItem other = await _FindAsync(p, "master.sys.objects", CatalogKind.View);
		Assert.That(other.QualifiedName, Is.EqualTo("master.sys.objects"));

		ISynonymItem synonym = (ISynonymItem) await _FindAsync(p, y, CatalogKind.Synonym);
		Assert.That(synonym.TargetKind, Is.EqualTo(CatalogKind.Table));
		Assert.That(await synonym.GetTargetAsync(), Is.SameAs(table));
		Assert.That(await synonym.GetDefinitionAsync(), Does.Contain("CREATE SYNONYM").And.Contain(" FOR "));
	}


	/// <summary>Tests the definitions of tables, views, procedures, functions, sequences, types and schemas.</summary>
	[Test]
	public async Task Catalog_Definitions()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		(string d, string t, string v, string g, string x) = await _CreateCatalogTablesAsync(ip);
		string r = _Prefix + "_r", f = _Prefix + "_f", s = _Prefix + "_s", y = _Prefix + "_ty";
		_Drops.InsertRange(0, ["DROP PROCEDURE IF EXISTS " + r, "DROP FUNCTION IF EXISTS " + f, "DROP SEQUENCE IF EXISTS " + s, "DROP TYPE IF EXISTS " + y]);
		await _ExecuteAsync(ip, "CREATE PROCEDURE " + r + " @a int AS SELECT @a;\nGO\nCREATE FUNCTION " + f + " (@a int) RETURNS int AS BEGIN RETURN @a * 2; END;\nGO\n" +
								"CREATE SEQUENCE " + s + " START WITH 5 INCREMENT BY 2;\nCREATE TYPE " + y + " AS TABLE (k int NOT NULL PRIMARY KEY, n nvarchar(10));");

		string table = (await (await _FindAsync(p, t, CatalogKind.Table)).GetDefinitionAsync())!;
		Assert.That(table, Does.StartWith("CREATE TABLE dbo." + t + "\n(\n"));
		Assert.That(table, Does.Contain("    id int IDENTITY(1, 1) NOT NULL,\n"));
		Assert.That(table, Does.Contain("CONSTRAINT " + t + "_fk FOREIGN KEY").And.Contain("ON DELETE CASCADE"));
		Assert.That(table, Does.Contain("CONSTRAINT " + t + "_ck CHECK").And.Contain("AS ([price]*(2))").And.Contain("rowversion"));
		Assert.That(table, Does.Contain("CREATE NONCLUSTERED INDEX " + x).And.Contain("INCLUDE"));
		Assert.That(table, Does.Contain("\nGO\n\nCREATE TRIGGER " + g));
		Assert.That(SqlServerLanguage.Instance.Split(table).Count(m => m.Kind != SqlStatementKind.OTHER), Is.GreaterThanOrEqualTo(3));

		Assert.That(await (await _FindAsync(p, v, CatalogKind.View)).GetDefinitionAsync(), Does.Contain("CREATE VIEW " + v));
		Assert.That(await (await _FindAsync(p, r, CatalogKind.Procedure)).GetDefinitionAsync(), Does.Contain("CREATE PROCEDURE " + r));
		Assert.That(await (await _FindAsync(p, f, CatalogKind.Function)).GetDefinitionAsync(), Does.Contain("RETURN @a * 2"));
		Assert.That(await (await _FindAsync(p, s, CatalogKind.Sequence)).GetDefinitionAsync(), Does.Contain("CREATE SEQUENCE").And.Contain("START WITH 5").And.Contain("INCREMENT BY 2"));
		Assert.That(await (await _FindAsync(p, y, CatalogKind.UserDefinedType)).GetDefinitionAsync(), Does.Contain("AS TABLE").And.Contain("PRIMARY KEY"));
		Assert.That(await (await _FindAsync(p, "dbo", CatalogKind.Schema)).GetDefinitionAsync(), Is.Null, "Built-in schemas have no definition.");
		string c = _Prefix + "_sc";
		_Drops.Add("DROP SCHEMA IF EXISTS " + c);
		await _ExecuteAsync(ip, "CREATE SCHEMA " + c + " AUTHORIZATION dbo");
		p.Catalog.Invalidate();
		Assert.That(await (await _FindAsync(p, c, CatalogKind.Schema)).GetDefinitionAsync(), Is.EqualTo("CREATE SCHEMA " + c + " AUTHORIZATION dbo;\n"));
		Assert.That(await (await _FindAsync(p, "dbo." + t + "." + t + "_ck", CatalogKind.Constraint)).GetDefinitionAsync(), Does.Contain("CHECK"));
	}


	/// <summary>Tests the actions of tables, triggers, indexes and constraints, and renaming.</summary>
	[Test]
	public async Task Catalog_Actions()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		(string d, string t, string v, string g, string x) = await _CreateCatalogTablesAsync(ip);

		ICatalogItem parent = await _FindAsync(p, d, CatalogKind.Table);
		Assert.That(parent.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "truncate", "rebuild" }));
		Assert.That(await parent.Actions[0].GetNoticeAsync(parent), Does.Contain(t));
		Assert.That(((CatalogSqlAction) parent.Actions[1]).GetSql(parent), Is.EqualTo("TRUNCATE TABLE dbo." + d));
		await parent.Actions.Single(m => m.Key == "rebuild").ExecuteAsync(parent);

		ICatalogItem trigger = await _FindAsync(p, "dbo." + g, CatalogKind.Trigger);
		Assert.That(trigger.Actions.Select(m => m.Key), Does.Contain("disable").And.Not.Contain("enable"));
		await trigger.Actions.Single(m => m.Key == "disable").ExecuteAsync(trigger);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT is_disabled FROM sys.triggers WHERE name = '" + g + "'"))[0][0], Is.EqualTo(true));
		trigger = await _FindAsync(p, "dbo." + g, CatalogKind.Trigger);
		Assert.That(trigger.Actions.Select(m => m.Key), Does.Contain("enable"));

		ICatalogItem index = await _FindAsync(p, "dbo." + t + "." + x, CatalogKind.Index);
		Assert.That(index.Actions.Select(m => m.Key), Is.SupersetOf(new[] { "drop", "rebuild", "disable" }));
		await index.Actions.Single(m => m.Key == "disable").ExecuteAsync(index);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT is_disabled FROM sys.indexes WHERE name = '" + x + "'"))[0][0], Is.EqualTo(true));
		index = await _FindAsync(p, "dbo." + t + "." + x, CatalogKind.Index);
		await index.Actions.Single(m => m.Key == "enable").ExecuteAsync(index);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT is_disabled FROM sys.indexes WHERE name = '" + x + "'"))[0][0], Is.EqualTo(false));

		ICatalogItem fk = await _FindAsync(p, "dbo." + t + "." + t + "_fk", CatalogKind.Constraint);
		await fk.Actions.Single(m => m.Key == "disable").ExecuteAsync(fk);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT is_disabled FROM sys.foreign_keys WHERE name = '" + t + "_fk'"))[0][0], Is.EqualTo(true));

		IRenameableItem column = (IRenameableItem) await _FindAsync(p, "dbo." + t + ".name", CatalogKind.Column);
		IReadOnlyList<string> rename = await column.GetRenameStatementsAsync("title");
		Assert.That(rename, Is.EqualTo(new[] { "EXEC sys.sp_rename N'dbo." + t + ".name', N'title', N'COLUMN'" }));
		await column.RenameAsync("title");
		p.Catalog.Invalidate();
		Assert.That(await p.Catalog.FindAsync("dbo." + t + ".title", CatalogKind.Column), Is.Not.Null);
	}


	/// <summary>Tests the server folders: logins, server roles and jobs of the SQL Server Agent.</summary>
	[Test]
	public async Task Catalog_ServerFolders()
	{
		SqlServerProvider p = await _OpenAsync();
		ICatalogItem server = p.Catalog.Items[0];

		ICatalogItem logins = await _ChildAsync(server, "Logins");
		ICatalogItem sa = await _ChildAsync(logins, "sa");
		Assert.That(sa.Kind, Is.EqualTo(SqlServerKinds.Login));
		Assert.That(await sa.GetDefinitionAsync(), Does.Contain("CREATE LOGIN [sa]").Or.Contain("CREATE LOGIN sa"));
		Assert.That(await _NamesAsync(server, "Server Roles"), Does.Contain("sysadmin"));
		Assert.That(await (await _ChildAsync(server, "SQL Server Agent Jobs")).GetChildrenAsync(), Is.Not.Null);
		Assert.That(await (await _ChildAsync(server, "Linked Servers")).GetChildrenAsync(), Is.Not.Null);
	}

	/// <summary>Loads the children, properties and definitions of all items below an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="depth">Maximum depth.</param>
	/// <param name="errors">Errors, as path and message.</param>
	/// <param name="path">Path of the item.</param>
	/// <returns>Returns the number of items.</returns>
	private static async Task<int> _WalkAsync(ICatalogItem item, int depth, List<string> errors, string path = "")
	{
		int rval = 1;
		path += "/" + item.DisplayName;
		try
		{
			await item.GetPropertiesAsync();
			await item.GetDefinitionAsync();
			if((depth == 0) || (!item.HasChildren)) { return rval; }
			foreach(ICatalogItem i in await item.GetChildrenAsync()) { rval += await _WalkAsync(i, depth - 1, errors, path); }
		}
		catch(Exception ex) when (!item.Flags.HasFlag(CatalogItemFlag.INVALID)) { errors.Add(path + ": " + ex.Message); }
		catch(Exception) {}
		return rval;
	}


	/// <summary>Tests the special tables (system-versioned with history, partitioned, graph), an encrypted procedure, and that
	///          the properties and definitions of all folders of the home database and the server load without errors.</summary>
	[Test]
	public async Task Catalog_SpecialObjects()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_tp", h = _Prefix + "_th", f = _Prefix + "_pf", s = _Prefix + "_ps", r = _Prefix + "_pt", n = _Prefix + "_n", e = _Prefix + "_pe",
			   x = _Prefix + "_xc";
		_Drops.AddRange(["IF OBJECT_ID('" + t + "') IS NOT NULL ALTER TABLE " + t + " SET (SYSTEM_VERSIONING = OFF)", "DROP TABLE IF EXISTS " + t, "DROP TABLE IF EXISTS " + h,
						 "DROP TABLE IF EXISTS " + r, "DROP PARTITION SCHEME " + s, "DROP PARTITION FUNCTION " + f, "DROP TABLE IF EXISTS " + n,
						 "DROP PROCEDURE IF EXISTS " + e, "DROP XML SCHEMA COLLECTION " + x]);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int PRIMARY KEY, s nvarchar(10), vf datetime2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL, " +
								"vt datetime2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL, PERIOD FOR SYSTEM_TIME (vf, vt)) " +
								"WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = dbo." + h + "));\n" +
								"CREATE PARTITION FUNCTION " + f + " (int) AS RANGE RIGHT FOR VALUES (10, 20);\n" +
								"CREATE PARTITION SCHEME " + s + " AS PARTITION " + f + " ALL TO ([PRIMARY]);\n" +
								"CREATE TABLE " + r + " (id int NOT NULL PRIMARY KEY, v int) ON " + s + " (id);\n" +
								"INSERT INTO " + r + " VALUES (1, 1), (15, 2), (25, 3);\n" +
								"CREATE TABLE " + n + " (id int PRIMARY KEY, name nvarchar(10)) AS NODE;\n" +
								"GO\nCREATE PROCEDURE " + e + " WITH ENCRYPTION AS SELECT 1;\nGO\n" +
								"CREATE XML SCHEMA COLLECTION " + x + " AS N'<xsd:schema xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\"><xsd:element name=\"a\" type=\"xsd:string\"/></xsd:schema>';");

		ICatalogItem temporal = await _FindAsync(p, t, CatalogKind.Table);
		Assert.That((await temporal.GetChildrenAsync()).Select(m => m.DisplayName), Has.Some.Contains(h));
		string definition = (await temporal.GetDefinitionAsync())!;
		Assert.That(definition, Does.Contain("PERIOD FOR SYSTEM_TIME (vf, vt)").And.Contain("SYSTEM_VERSIONING = ON"));
		Assert.That(((ITableItem) await _FindAsync(p, h, CatalogKind.Table)).IsUpdatable, Is.False, "History tables are read only.");

		ICatalogItem partitioned = await _FindAsync(p, r, CatalogKind.Table);
		Assert.That(await _NamesAsync(partitioned, "Partitions"), Has.Length.EqualTo(3));
		Assert.That(await partitioned.GetDefinitionAsync(), Does.Contain("ON " + s + " (id)"));
		ICatalogItem partition = (await (await _ChildAsync(partitioned, "Partitions")).GetChildrenAsync())[1];
		Assert.That(((CatalogSqlAction) partition.Actions.Single(m => m.Key == "truncate")).GetSql(partition), Does.Contain("WITH (PARTITIONS (2))"));

		ICatalogItem node = await _FindAsync(p, n, CatalogKind.Table);
		Assert.That(await node.GetDefinitionAsync(), Does.Contain("AS NODE"));
		Assert.That(await (await _FindAsync(p, e, CatalogKind.Procedure)).GetDefinitionAsync(), Does.StartWith("-- "));

		List<string> errors = [];
		ICatalogItem server = p.Catalog.Items[0];
		ICatalogItem home = (await (await _ChildAsync(server, "Databases")).GetChildrenAsync())[0];
		int count = 0;
		foreach(ICatalogItem i in (await home.GetChildrenAsync()).Where(m => (m.Name == "dbo") || (m is CatalogFolder))) { count += await _WalkAsync(i, 5, errors); }
		foreach(ICatalogItem i in (await server.GetChildrenAsync()).Skip(1)) { count += await _WalkAsync(i, 2, errors); }
		count += await _WalkAsync(await _FindAsync(p, "master", CatalogKind.Database), 2, errors);
		Assert.That(errors, Is.Empty);
		Assert.That(count, Is.GreaterThan(50));
		Assert.That((await (await _FindAsync(p, "dbo", CatalogKind.Schema)).GetChildrenAsync()).Select(m => m.DisplayName), Does.Contain("Other Objects"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: editing                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that rows are written with <c>OUTPUT INSERTED</c>: identities, computed columns, defaults and
	///          <c>rowversion</c> are read back, and generated columns cannot be edited.</summary>
	[Test]
	public async Task Edit_Output()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_e";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int IDENTITY PRIMARY KEY, price decimal(8,2) NULL, total AS (price * 2), s nvarchar(20) NOT NULL DEFAULT N'd', rv rowversion);\n" +
								"INSERT INTO " + t + " (price, s) VALUES (1, N'a');");

		ITableItem item = (ITableItem) await _FindAsync(p, t, CatalogKind.Table);
		SqlEditTarget target = await _TargetAsync(p, ip, await ip.GetTableQueryAsync(item, order: "id"));
		Assert.That(target.Columns.Select(m => m.Restriction), Is.EqualTo(new[] { SqlEditRestriction.GENERATED, SqlEditRestriction.NONE, SqlEditRestriction.GENERATED,
																			   SqlEditRestriction.NONE, SqlEditRestriction.GENERATED }));
		Assert.That(target.CanInsert && target.CanDelete, Is.True);

		SqlTableChanges changes = new(target);
		byte[] rv = (byte[]) changes.Rows[0][4]!;
		changes.SetValue(changes.Rows[0], 1, 5m);
		SqlEditRow added = changes.AddRow();
		changes.SetValue(added, 1, 3m);
		await _ApplyAsync(ip, changes);

		Assert.That(changes.Rows[0].GetValues()[2], Is.EqualTo(10m), "The computed column is read back.");
		Assert.That(changes.Rows[0].GetValues()[4], Is.Not.EqualTo(rv), "The new rowversion is read back.");
		object?[] inserted = changes.Rows[1].GetValues();
		Assert.That(inserted[0], Is.EqualTo(2));
		Assert.That(inserted[2], Is.EqualTo(6m));
		Assert.That(inserted[3], Is.EqualTo("d"));

		changes.DeleteRow(changes.Rows[0]);
		await _ApplyAsync(ip, changes);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT id FROM " + t)).Select(m => m[0]), Is.EqualTo(new object[] { 2 }));
	}

	/// <summary>Tests editing <c>datetimeoffset</c>, <c>time</c> and <c>datetime2</c> with all digits, also as guest of ODBC,
	///          which sends such values as text.</summary>
	[Test]
	public async Task Edit_DateTimeTypes()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_dt";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int PRIMARY KEY, dto datetimeoffset NULL, tm time NULL, d2 datetime2 NULL, dt datetime NULL);\n" +
								"INSERT INTO " + t + " VALUES (1, '2024-01-02 03:04:05.1234567 +02:00', '10:11:12.1234567', '2024-01-02 03:04:05.1234567', '2024-01-02 03:04:05.123');");

		ITableItem item = (ITableItem) await _FindAsync(p, t, CatalogKind.Table);
		SqlEditTarget target = await _TargetAsync(p, ip, await ip.GetTableQueryAsync(item, order: "id"));
		SqlTableChanges changes = new(target);
		Assert.That(changes.Rows[0].GetValues()[1], Is.EqualTo(new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.FromHours(2)).AddTicks(1234567)));
		Assert.That(changes.Rows[0].GetValues()[2], Is.EqualTo(new TimeSpan(10, 11, 12).Add(TimeSpan.FromTicks(1234567))));

		changes.SetValue(changes.Rows[0], 1, new DateTimeOffset(2025, 6, 7, 8, 9, 10, TimeSpan.FromHours(-3)).AddTicks(7654321));
		changes.SetValue(changes.Rows[0], 2, new TimeSpan(23, 59, 58).Add(TimeSpan.FromTicks(7654321)));
		changes.SetValue(changes.Rows[0], 3, new DateTime(2025, 6, 7, 8, 9, 10).AddTicks(7654321));
		changes.SetValue(changes.Rows[0], 4, new DateTime(2025, 6, 7, 8, 9, 10, 500));
		SqlEditRow added = changes.AddRow();
		changes.SetValue(added, 0, 2);
		changes.SetValue(added, 1, new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
		changes.SetValue(added, 2, new TimeSpan(1, 2, 3));
		(_, List<string> errors) = await _TryApplyAsync(ip, changes);
		Assert.That(errors, Is.Empty);

		List<object?[]> rows = _Rows(await _ExecuteAsync(ip, "SELECT CONVERT(varchar(40), dto, 121), CONVERT(varchar(20), tm), " +
															 "CONVERT(varchar(30), d2, 121), CONVERT(varchar(30), dt, 121) FROM " + t + " ORDER BY id"));
		Assert.That(rows[0], Is.EqualTo(new object?[] { "2025-06-07 08:09:10.7654321 -03:00", "23:59:58.7654321", "2025-06-07 08:09:10.7654321", "2025-06-07 08:09:10.500" }));
		Assert.That(rows[1], Is.EqualTo(new object?[] { "2025-01-01 00:00:00.0000000 +00:00", "01:02:03.0000000", null, null }));
	}


	/// <summary>Tests that a <c>rowversion</c> column detects changes of other sessions when original values are checked.</summary>
	[Test]
	public async Task Edit_RowVersionConflict()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_e";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int PRIMARY KEY, s nvarchar(20) NULL, b varbinary(10) NULL, rv rowversion);\nINSERT INTO " + t + " (id, s) VALUES (1, N'a');");

		SqlEditTarget target = await _TargetAsync(p, ip, "SELECT * FROM " + t);
		SqlTableChanges changes = new(target) { CheckOriginalValues = true };
		await _ExecuteAsync(p.CreateInterpreter(), "UPDATE " + t + " SET b = 0x01");
		changes.SetValue(changes.Rows[0], 1, "b");
		(string script, List<string> errors) = await _TryApplyAsync(ip, changes);
		Assert.That(errors, Has.Count.EqualTo(1), script);
		Assert.That(changes.Rows[0].IsConflict, Is.True, "Only the rowversion has changed; binary columns are not compared.");

		target = await _TargetAsync(p, ip, "SELECT * FROM " + t);
		changes = new(target) { CheckOriginalValues = true };
		changes.SetValue(changes.Rows[0], 1, "c");
		await _ApplyAsync(ip, changes);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT s FROM " + t))[0][0], Is.EqualTo("c"));
	}


	/// <summary>Tests editing a table with triggers, where <c>OUTPUT</c> is not allowed: the rows of the trigger are not
	///          counted, and the identity of an inserted row is read in the same batch.</summary>
	[Test]
	public async Task Edit_Triggers()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_e", l = _Prefix + "_l", g = _Prefix + "_g";
		_Drops.AddRange(["DROP TABLE IF EXISTS " + t, "DROP TABLE IF EXISTS " + l]);
		await _ExecuteAsync(ip, "CREATE TABLE " + l + " (n int IDENTITY(100, 1) PRIMARY KEY, s nvarchar(20));\n" +
								"CREATE TABLE " + t + " (id int IDENTITY PRIMARY KEY, s nvarchar(20) NULL);\nGO\n" +
								"CREATE TRIGGER " + g + " ON " + t + " AFTER INSERT, UPDATE AS INSERT INTO " + l + " (s) SELECT s FROM inserted UNION ALL SELECT N'x';\nGO\n" +
								"INSERT INTO " + t + " (s) VALUES (N'a');");

		SqlEditTarget target = await _TargetAsync(p, ip, "SELECT * FROM " + t);
		SqlTableChanges changes = new(target);
		changes.SetValue(changes.Rows[0], 1, "b");
		SqlEditRow added = changes.AddRow();
		changes.SetValue(added, 1, "c");
		await _ApplyAsync(ip, changes);
		Assert.That(changes.Rows[1].GetValues(), Is.EqualTo(new object?[] { 2, "c" }), "SCOPE_IDENTITY gives the row of the table, not of the trigger.");
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + l))[0][0], Is.EqualTo(6));
	}


	/// <summary>Tests that a table without key is edited by the values of its columns, limited to one row with
	///          <c>TOP (1)</c>.</summary>
	[Test]
	public async Task Edit_Keyless()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_e";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (a int, b nvarchar(10));\nINSERT INTO " + t + " VALUES (1, N'one'), (1, N'one'), (2, N'two');");

		SqlEditTarget target = await _TargetAsync(p, ip, "SELECT * FROM " + t + " ORDER BY a");
		Assert.That(target.IsEditable, Is.True, target.RestrictionText);
		SqlTableChanges changes = new(target);
		changes.SetValue(changes.Rows[0], 1, "eins");
		changes.DeleteRow(changes.Rows[2]);
		string script = await _ApplyAsync(ip, changes);
		Assert.That(script, Does.Contain("/* TOP (1) */"));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT b FROM " + t + " ORDER BY b")).Select(m => m[0]), Is.EqualTo(new[] { "eins", "one" }));
	}


	/// <summary>Tests that the home database is used after <c>USE</c>, and that tables with three-part names are edited in the
	///          database they name.</summary>
	[Test]
	public async Task Edit_OtherDatabase()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string home = await ((SqlServerCatalog) p.Catalog).GetHomeDatabaseAsync();
		string t = await _CreateTableAsync(ip);
		await _ExecuteAsync(ip, "INSERT INTO " + t + " VALUES (1, N'a')");

		SqlEditTarget target = await _TargetAsync(p, ip, "SELECT * FROM " + t);
		await _ExecuteAsync(ip, "USE tempdb");
		try
		{
			SqlTableChanges changes = new(target);
			changes.SetValue(changes.Rows[0], 1, "b");
			await _ApplyAsync(ip, changes);
			Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT s FROM " + home + ".dbo." + t))[0][0], Is.EqualTo("b"));

			target = await _TargetAsync(p, ip, "SELECT * FROM " + home + ".dbo." + t);
			Assert.That(target.IsEditable, Is.True, target.RestrictionText);
			changes = new(target);
			changes.SetValue(changes.Rows[0], 1, "c");
			await _ApplyAsync(ip, changes);
			Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT s FROM " + home + ".dbo." + t))[0][0], Is.EqualTo("c"));
		}
		finally { await _ExecuteAsync(ip, "USE " + home); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: auto completion                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the dialect of Transact-SQL.</summary>
	[Test]
	public void Completion_Dialect()
	{
		Assert.That(SqlServerLanguage.Instance.CompletionDialect, Is.Not.SameAs(SqlCompletionDialect.Default));

		SqlCompletionContext ctx = _Analyze("SELECT * FROM emp e |");
		Assert.That(ctx.Keywords, Does.Contain("CROSS APPLY").And.Contain("OUTER APPLY").And.Contain("EXCEPT"));
		Assert.That(ctx.Keywords, Does.Not.Contain("LIMIT").And.Not.Contain("NATURAL JOIN"));
		Assert.That(_Analyze("CREATE |").Keywords, Does.Contain("PROCEDURE").And.Contain("OR ALTER").And.Contain("NONCLUSTERED INDEX"));
		Assert.That(_Analyze("CREATE OR ALTER |").Keywords, Does.Contain("PROCEDURE").And.Contain("VIEW").And.Not.Contain("TABLE"));
		Assert.That(_Analyze("ALTER TABLE emp |").Keywords, Does.Contain("ALTER COLUMN").And.Contain("NOCHECK CONSTRAINT").And.Contain("SWITCH TO"));
		Assert.That(_Analyze("BEGIN |").Keywords, Does.Contain("TRAN").And.Contain("TRY"));
		Assert.That(_Analyze("EXEC |").Kinds.HasFlag(SqlCompletionKinds.PROCEDURES), Is.True);
		Assert.That(_Analyze("GRANT |").Keywords, Does.Contain("VIEW DEFINITION"));
		Assert.That(_Analyze("SELECT * FROM emp ORDER BY id |").Keywords, Does.Contain("OFFSET"));
		Assert.That(_Analyze("ALTER TABLE emp DROP COLUMN |").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
	}


	/// <summary>Tests the catalog cache: tables of the default schema and of <c>dbo</c> without schema, and synonyms.</summary>
	[Test]
	public async Task Completion_Cache()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), y = _Prefix + "_y";
		_Drops.Insert(0, "DROP SYNONYM IF EXISTS " + y);
		await _ExecuteAsync(ip, "CREATE SYNONYM " + y + " FOR dbo." + t);

		SqlCatalogCache cache = new(p.Catalog);
		await cache.LoadAsync();
		Assert.That((await cache.FindObjectAsync([t]))?.Name, Is.EqualTo(t));
		Assert.That((await cache.FindObjectAsync(["dbo", t]))?.Name, Is.EqualTo(t));
		ICatalogItem? synonym = await cache.FindObjectAsync([y]);
		Assert.That(synonym is not null && SqlCatalogCache.IsRelation(synonym), Is.True);
		Assert.That((await SqlCatalogCache.ResolveAsync(synonym!))?.Name, Is.EqualTo(t));
		Assert.That((await cache.GetObjectsAsync()).Any(m => m.Name == "objects"), Is.False, "System schemas are loaded on demand.");
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: explain                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests building plans from XML: operators with their object, cost share, seek and predicate, warnings, missing
	///          indexes, statements of procedures and merging plans.</summary>
	[Test]
	public void Explain_Build()
	{
		const string NS = "xmlns=\"http://schemas.microsoft.com/sqlserver/2004/07/showplan\"";
		string doc(string statements) => "<ShowPlanXML " + NS + "><BatchSequence><Batch><Statements>" + statements + "</Statements></Batch></BatchSequence></ShowPlanXML>";
		string seek = "<RelOp NodeId=\"1\" PhysicalOp=\"Clustered Index Seek\" LogicalOp=\"Clustered Index Seek\" EstimateRows=\"2\" EstimatedTotalSubtreeCost=\"0.003\" Parallel=\"0\" EstimateRebinds=\"0\" EstimateRewinds=\"9\">" +
					  "<RunTimeInformation><RunTimeCountersPerThread Thread=\"0\" ActualRows=\"5000\" ActualExecutions=\"10\" ActualElapsedms=\"4\" ActualLogicalReads=\"20\" /></RunTimeInformation>" +
					  "<IndexScan Ordered=\"1\"><Object Database=\"[rqoon]\" Schema=\"[dbo]\" Table=\"[orders]\" Index=\"[PK_orders]\" Alias=\"[o]\" />" +
					  "<SeekPredicates><SeekPredicateNew><SeekKeys><Prefix ScanType=\"EQ\"><RangeColumns><ColumnReference Database=\"[rqoon]\" Schema=\"[dbo]\" Table=\"[orders]\" Alias=\"[o]\" Column=\"id\" /></RangeColumns>" +
					  "<RangeExpressions><ScalarOperator ScalarString=\"[Expr1002]\" /></RangeExpressions></Prefix></SeekKeys></SeekPredicateNew></SeekPredicates>" +
					  "<Predicate><ScalarOperator ScalarString=\"[rqoon].[dbo].[orders].[total] as [o].[total]&gt;(5)\" /></Predicate></IndexScan></RelOp>";
		string loop = "<RelOp NodeId=\"0\" PhysicalOp=\"Nested Loops\" LogicalOp=\"Inner Join\" EstimateRows=\"20\" EstimatedTotalSubtreeCost=\"0.004\">" +
					  "<Warnings NoJoinPredicate=\"true\" /><NestedLoops Optimized=\"0\">" + seek + "</NestedLoops></RelOp>";
		string select = "<StmtSimple StatementText=\"SELECT *\r\n  FROM orders o\" StatementType=\"SELECT\" StatementSubTreeCost=\"0.004\" StatementEstRows=\"20\" StatementOptmLevel=\"FULL\" QueryPlanHash=\"0x1\">" +
						"<QueryPlan DegreeOfParallelism=\"1\" CompileTime=\"3\"><MissingIndexes><MissingIndexGroup Impact=\"87.5\"><MissingIndex Database=\"[rqoon]\" Schema=\"[dbo]\" Table=\"[orders]\">" +
						"<ColumnGroup Usage=\"EQUALITY\"><Column Name=\"[customer]\" /></ColumnGroup><ColumnGroup Usage=\"INCLUDE\"><Column Name=\"[total]\" /></ColumnGroup></MissingIndex></MissingIndexGroup></MissingIndexes>" +
						loop + "</QueryPlan></StmtSimple>";

		IReadOnlyList<SqlPlanNode> nodes = _SqlServerPlan._Build([doc("<StmtSimple StatementText=\"DECLARE @x int\" StatementType=\"ASSIGN\" />" + select)], "rqoon");
		Assert.That(nodes, Has.Count.EqualTo(1), "Statements without plan are left out.");
		SqlPlanNode statement = nodes[0], join = statement.Children.Single(), index = join.Children.Single();
		Assert.Multiple(() =>
		{
			Assert.That(statement.Text, Is.EqualTo("SELECT"));
			Assert.That(statement.Properties.Select(m => m.Key), Does.Not.Contain("Statement"), "One statement shows no text.");
			Assert.That(statement.Properties.Select(m => m.Key), Does.Contain("Optimization").And.Contain("Plan hash").And.Contain("Compile time (ms)"));
			Assert.That(statement.Warning, Does.Contain("88%").And.Contain("dbo.orders (customer) INCLUDE (total)"));
			Assert.That(join.Text, Is.EqualTo("Nested Loops (Inner Join)"));
			Assert.That(join.Warning, Does.Contain("join predicate"));
			Assert.That(join.Properties.Single(m => m.Key == "Cost %").Value, Is.EqualTo(25));
			Assert.That(index.Text, Is.EqualTo("Clustered Index Seek on dbo.orders.PK_orders"));
			Assert.That(index.Properties.Single(m => m.Key == "Seek").Value, Is.EqualTo("o.id = [Expr1002]"));
			Assert.That(index.Properties.Single(m => m.Key == "Predicate").Value, Is.EqualTo("[o].[total]>(5)"));
			Assert.That(index.Properties.Single(m => m.Key == "Estimated executions").Value, Is.EqualTo(10L));
			Assert.That(index.Properties.Single(m => m.Key == "Actual rows").Value, Is.EqualTo(5000L));
			Assert.That(index.Properties.Single(m => m.Key == "Executions").Value, Is.EqualTo(10L));
			Assert.That(index.Properties.Single(m => m.Key == "Alias").Value, Is.EqualTo("o"));
			Assert.That(index.Warning, Does.Contain("20 estimated, 5000 actual"));
		});

		Assert.That(_SqlServerPlan._Build([doc(select)], "other")[0].Children[0].Children[0].Text, Is.EqualTo("Clustered Index Seek on rqoon.dbo.orders.PK_orders"));

		string proc = "<StmtSimple StatementText=\"EXEC p\" StatementType=\"EXECUTE PROC\"><StoredProc ProcName=\"p\"><Statements>" + select +
					  "<StmtCond StatementText=\"IF 1 = 1\" StatementType=\"COND\"><Condition /><Then><Statements>" + select + "</Statements></Then></StmtCond></Statements></StoredProc></StmtSimple>";
		SqlPlanNode exec = _SqlServerPlan._Build([doc(proc)], "rqoon").Single();
		Assert.Multiple(() =>
		{
			Assert.That(exec.Text, Is.EqualTo("EXECUTE PROC"));
			Assert.That(exec.Children.Select(m => m.Text), Is.EqualTo(new[] { "SELECT", "IF" }));
			Assert.That(exec.Children[0].Properties[0], Is.EqualTo(new KeyValuePair<string, object?>("Statement", "SELECT * FROM orders o")));
			Assert.That(exec.Children[1].Children.Single().Text, Is.EqualTo("THEN"));
		});

		string merged = _SqlServerPlan._Merge([doc(select), doc(proc)])!;
		Assert.That(System.Xml.Linq.XDocument.Parse(merged).Descendants().Count(m => m.Name.LocalName == "Batch"), Is.EqualTo(1));
		Assert.That(_SqlServerPlan._Build([merged], "rqoon"), Has.Count.EqualTo(2));
		Assert.That(_SqlServerPlan._Merge([]), Is.Null);
	}


	/// <summary>Tests estimated plans: queries with bind variables, DML that is not executed, DDL without plan, batches with
	///          several statements, the XML for SQL Server Management Studio and plans in an open transaction.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain_Estimated()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), c = _Prefix + "_c";
		_Drops.Add("DROP TABLE IF EXISTS " + c);
		await _ExecuteAsync(ip, "INSERT INTO " + t + " SELECT TOP (2000) ROW_NUMBER() OVER (ORDER BY (SELECT 1)), N'x' FROM sys.all_columns a CROSS JOIN sys.all_columns b");
		Assert.That(ip.CanExplain, Is.True);

		ip.BindVariables.Set(SqlBindVariable.Parse("id", SqlBindType.AUTO, "5"));
		SqlRun run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("SELECT * FROM " + t + " WHERE id = :id", new SqlExecutionOptions() { Explain = true }));
		SqlPlan plan = run.Results.OfType<SqlPlan>().Single();
		SqlPlanNode select = plan.Nodes.Single(), seek = select.Children.Single();
		Assert.Multiple(() =>
		{
			Assert.That(run.Tables, Is.Empty);
			Assert.That(select.Text, Is.EqualTo("SELECT"));
			Assert.That(seek.Text, Does.StartWith("Clustered Index Seek on dbo." + t + ".PK"));
			Assert.That(seek.Properties.Single(m => m.Key == "Seek").Value as string, Does.Contain(".id = "));
			Assert.That(seek.Properties.Select(m => m.Key), Does.Not.Contain("Actual rows"));
			Assert.That(plan.Document?.Extension, Is.EqualTo(".sqlplan"));
			Assert.That(plan.Document?.Text, Does.Contain("ShowPlanXML"));
		});

		run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("DELETE FROM " + t + " WHERE id > 10;\nCREATE TABLE " + c + " (a int)", new SqlExecutionOptions() { Explain = true }));
		SqlPlan[] plans = run.Results.OfType<SqlPlan>().ToArray();
		Assert.That(plans, Has.Length.EqualTo(2));
		Assert.That(plans[0].Nodes.Single().Text, Is.EqualTo("DELETE"));
		Assert.That(plans[1].Nodes, Is.Empty, "DDL has no plan.");
		Assert.That(plans[1].Document, Is.Not.Null);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*), OBJECT_ID('" + c + "') FROM " + t))[0], Is.EqualTo(new object?[] { 2000, null }));

		run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("DECLARE @n int = 3;\nSELECT s FROM " + t + " WHERE id < @n;\nIF @n > 1 SELECT COUNT(*) FROM " + t + ";",
											   new SqlExecutionOptions() { Explain = true }));
		SqlPlanNode[] batch = run.Results.OfType<SqlPlan>().Single().Nodes.ToArray();
		Assert.That(batch.Select(m => m.Text), Is.EqualTo(new[] { "SELECT", "IF" }));
		Assert.That(batch[0].Properties[0].Value as string, Does.StartWith("SELECT s FROM"));

		ip.TransactionMode = SqlTransactionMode.MANUAL;
		await _ExecuteAsync(ip, "DELETE FROM " + t + " WHERE id = 1");
		run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("SELECT COUNT(*) FROM " + t, new SqlExecutionOptions() { Explain = true }));
		Assert.That(run.Results.OfType<SqlPlan>().Single().Nodes, Has.Count.EqualTo(1));
		Assert.That(p.Transaction, Is.Not.Null);
		await p.RollbackAsync();
		ip.TransactionMode = SqlTransactionMode.AUTO_COMMIT;

		run = new(string.Empty);
		await run.CollectAsync(ip.ExecuteAsync("SELECT * FROM " + _Prefix + "_missing", new SqlExecutionOptions() { Explain = true, StopOnError = false }));
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain(_Prefix + "_missing"));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(2000), "SHOWPLAN_XML is off again.");
	}


	/// <summary>Tests actual plans (<see cref="SqlServerOptions.ExplainAnalyze"/>): queries and DML are executed and rolled back,
	///          with and without an open transaction, the plan shows actual values and the deviation of outdated statistics, and
	///          DDL returns the estimated plan with a notice.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain_Analyze()
	{
		SqlServerProvider p = await _OpenAsync();
		SqlServerOptions options = (SqlServerOptions) p.Descriptor.Options!;
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), c = _Prefix + "_c";
		_Drops.Add("DROP TABLE IF EXISTS " + c);
		await _ExecuteAsync(ip, "INSERT INTO " + t + " SELECT TOP (10) ROW_NUMBER() OVER (ORDER BY (SELECT 1)), N'y' FROM sys.all_columns;\n" +
								"CREATE STATISTICS st_s ON " + t + " (s) WITH FULLSCAN, NORECOMPUTE;\n" +
								"INSERT INTO " + t + " SELECT TOP (5000) 100 + ROW_NUMBER() OVER (ORDER BY (SELECT 1)), N'x' FROM sys.all_columns a CROSS JOIN sys.all_columns b");

		options.ExplainAnalyze = true;
		try
		{
			SqlRun run = new(string.Empty);
			await run.CollectAsync(ip.ExecuteAsync("SELECT * FROM " + t + " WHERE s = N'x'", new SqlExecutionOptions() { Explain = true }));
			SqlPlanNode select = run.Results.OfType<SqlPlan>().Single().Nodes.Single();
			SqlPlanNode scan = select.Children.Single();
			Assert.Multiple(() =>
			{
				Assert.That(run.Results.OfType<SqlMessage>(), Is.Empty);
				Assert.That(run.Tables, Is.Empty);
				Assert.That(select.Properties.Select(m => m.Key), Does.Contain("Elapsed time (ms)"));
				Assert.That(scan.Properties.Single(m => m.Key == "Actual rows").Value, Is.EqualTo(5000L));
				Assert.That(scan.Properties.Single(m => m.Key == "Executions").Value, Is.EqualTo(1L));
				Assert.That(scan.Properties.Select(m => m.Key), Does.Contain("Logical reads"));
				Assert.That(scan.Warning, Does.Contain("5000 actual"), "The statistics know no 'x'.");
			});

			run = new(string.Empty);
			await run.CollectAsync(ip.ExecuteAsync("INSERT INTO " + t + " VALUES (-1, N'z');\nDELETE FROM " + t + " WHERE id <= 10", new SqlExecutionOptions() { Explain = true }));
			SqlPlan[] plans = run.Results.OfType<SqlPlan>().ToArray();
			Assert.That(plans.Select(m => m.Nodes.Single().Text), Is.EqualTo(new[] { "INSERT", "DELETE" }));
			Assert.That(plans[1].ToText(), Does.Contain("Actual rows: 10"));
			Assert.That(p.Transaction, Is.Null);
			Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*), MIN(id) FROM " + t))[0], Is.EqualTo(new object?[] { 5010, 1 }));

			ip.TransactionMode = SqlTransactionMode.MANUAL;
			await _ExecuteAsync(ip, "DELETE FROM " + t + " WHERE id = 1");
			run = new(string.Empty);
			await run.CollectAsync(ip.ExecuteAsync("DELETE FROM " + t + " WHERE id = 2", new SqlExecutionOptions() { Explain = true }));
			Assert.That(run.Results.OfType<SqlPlan>().Single().ToText(), Does.Contain("Actual rows: 1"));
			Assert.That(p.Transaction, Is.Not.Null);
			Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t + " WHERE id IN (1, 2)"))[0][0], Is.EqualTo(1));
			await p.RollbackAsync();
			ip.TransactionMode = SqlTransactionMode.AUTO_COMMIT;
			Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(5010));

			run = new(string.Empty);
			await run.CollectAsync(ip.ExecuteAsync("CREATE TABLE " + c + " (a int)", new SqlExecutionOptions() { Explain = true }));
			Assert.That(run.Results.OfType<SqlMessage>().Single().Severity, Is.EqualTo(SqlMessageSeverity.INFO));
			Assert.That(run.Results.OfType<SqlPlan>().Single().Nodes, Is.Empty);
			Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT OBJECT_ID('" + c + "')"))[0][0], Is.Null);

			run = new(string.Empty);
			await run.CollectAsync(ip.ExecuteAsync("SELECT * FROM " + _Prefix + "_missing", new SqlExecutionOptions() { Explain = true, StopOnError = false }));
			Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain(_Prefix + "_missing"));
		}
		finally { options.ExplainAnalyze = false; }

		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(5010), "STATISTICS XML is off again.");
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT @@TRANCOUNT"))[0][0], Is.EqualTo(0));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods: activity and statistics																		 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens another SqlClient connection to the test database, or ignores the test if none is configured.</summary>
	/// <param name="change">Changes the connection string, NULL for none.</param>
	/// <returns>Returns the provider; the caller disposes it.</returns>
	private static async Task<SqlServerProvider> _OpenOtherAsync(Action<SqlConnectionStringBuilder>? change = null)
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("No SqlClient test database (" + _ENVIRONMENT_VARIABLE + ")."); }

		SqlConnectionStringBuilder b = new(cs) { Pooling = false };
		change?.Invoke(b);
		SqlServerProvider rval = new() { EnhancedConnectionString = b.ConnectionString };
		await rval.OpenAsync();
		return rval;
	}


	/// <summary>Gets the session ID of a connection.</summary>
	/// <param name="ip">Interpreter.</param>
	/// <returns>Returns the session ID.</returns>
	private static async Task<int> _SessionIdAsync(ISqlInterpreter ip)
	{
		return Convert.ToInt32(_Rows(await _ExecuteAsync(ip, "SELECT @@SPID"))[0][0]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: activity																						   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the sessions and locks: a session with an open transaction blocks another one, which is ended with KILL.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Activity_Blocking()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip);
		await _ExecuteAsync(ip, "INSERT INTO " + t + " VALUES (1, N'a'), (2, N'b')");
		string db = (string) _Rows(await _ExecuteAsync(ip, "SELECT DB_NAME()"))[0][0]!;

		await using SqlServerProvider holder = await _OpenOtherAsync(), waiter = await _OpenOtherAsync();
		ISqlInterpreter hp = holder.CreateInterpreter(), wp = waiter.CreateInterpreter();
		int h = await _SessionIdAsync(hp), w = await _SessionIdAsync(wp);

		hp.TransactionMode = SqlTransactionMode.MANUAL;
		await _ExecuteAsync(hp, "UPDATE " + t + " SET s = N'h' WHERE id = 1");
		Task<SqlRun> waiting = _RunAsync(wp, "UPDATE " + t + " SET s = N'w' WHERE id = 1", false);

		SqlServerActivity? a = null;
		for(int i = 0; i < 50; i++)
		{
			a = await SqlServerActivity.LoadAsync(p.Catalog);
			if(a.GetSession(w)?.BlockingSession == h) break;
			await Task.Delay(200);
		}
		SqlServerSession hs = a!.GetSession(h)!, ws = a.GetSession(w)!;
		Assert.Multiple(() =>
		{
			Assert.That(ws, Is.Not.Null);
			Assert.That(ws.BlockingSession, Is.EqualTo(h));
			Assert.That(ws.IsWaiting, Is.True);
			Assert.That(ws.IsActive, Is.True);
			Assert.That(ws.WaitType, Does.StartWith("LCK_M_"));
			Assert.That(ws.Query, Does.StartWith("UPDATE").And.Contain(t), "Simple statements show the parameterized text.");
			Assert.That(ws.Database, Is.EqualTo(db));
			Assert.That(hs.BlockingSession, Is.Null);
			Assert.That(hs.OpenTransactions, Is.GreaterThanOrEqualTo(1));
			Assert.That(hs.TransactionStart, Is.Not.Null);
			Assert.That(hs.IsUserProcess, Is.True);
			Assert.That(a.GetBlockingChain(w), Is.EqualTo(new[] { h }));
			Assert.That(a.GetHeadBlockers(), Does.Contain(h));
			Assert.That(a.BlockedCount, Is.GreaterThanOrEqualTo(1));
			Assert.That(a.ActiveCount, Is.GreaterThanOrEqualTo(1));
			Assert.That(a.AreLocksComplete, Is.True);
			Assert.That(a.Locks.Where(m => m.Session == w && !m.Granted).Select(m => m.ResourceType), Does.Contain("KEY"));
			Assert.That(a.Locks.Where(m => m.Session == h && m.IsBlocking).Select(m => m.ObjectName), Has.Some.Contains(t));
			Assert.That(hs.LockCount, Is.GreaterThanOrEqualTo(1));
		});

		SqlServerActivity busy = await SqlServerActivity.LoadAsync(p.Catalog, idle: false, currentLogin: true);
		Assert.That(busy.Sessions.Select(m => m.Id), Does.Contain(h).And.Contain(w), "Open transactions are no idle sessions.");
		Assert.That(busy.Sessions.All(m => m.IsUserProcess), Is.True);
		Assert.That((await SqlServerActivity.LoadAsync(p.Catalog, system: true)).Sessions.Any(m => !m.IsUserProcess), Is.True);

		Assert.That(await SqlServerActivity.KillAsync(p.Catalog, ws), Is.True);
		try { await waiting; }
		catch(Exception) { /* the connection has been ended */ }
		for(int i = 0; (i < 50) && ((await SqlServerActivity.LoadAsync(p.Catalog)).GetSession(w) is not null); i++) { await Task.Delay(200); }
		Assert.That(await SqlServerActivity.KillAsync(p.Catalog, ws), Is.False, "The session is gone.");

		await holder.RollbackAsync();
		Assert.That((await SqlServerActivity.LoadAsync(p.Catalog)).Locks.Where(m => m.Session == h).Select(m => m.ResourceType), Does.Not.Contain("KEY"));
	}


	/// <summary>Tests a login without the permission to read the state of the server: the activity reports the missing permission,
	///		  the statistics leave out what needs the permission.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Activity_Permission()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), login = _Prefix + "_l", password = "Rq#" + Guid.NewGuid().ToString("N");
		_Drops.Add("DROP USER IF EXISTS " + login);
		_Drops.Add("IF SUSER_ID('" + login + "') IS NOT NULL DROP LOGIN " + login);
		await _ExecuteAsync(ip, "CREATE LOGIN " + login + " WITH PASSWORD = '" + password + "', CHECK_POLICY = OFF;\n" +
								"CREATE USER " + login + " FOR LOGIN " + login + ";\nGRANT SELECT ON " + t + " TO " + login);
		await _ExecuteAsync(ip, "INSERT INTO " + t + " VALUES (1, N'a')");

		await using(SqlServerProvider r = await _OpenOtherAsync(m => { m.UserID = login; m.Password = password; }))
		{
			Exception? error = null;
			try { await SqlServerActivity.LoadAsync(r.Catalog); }
			catch(Exception ex) { error = ex; }
			Assert.That(error, Is.InstanceOf<UnauthorizedAccessException>());
			Assert.That(error!.Message, Does.Contain("VIEW SERVER STATE"));

			SqlServerStatistics s = await SqlServerStatistics.LoadAsync(r.Catalog);
			Assert.Multiple(() =>
			{
				Assert.That(s.Tables.Select(m => m.Name), Is.EqualTo(new[] { t }));
				Assert.That(s.Tables[0].Rows, Is.EqualTo(1));
				Assert.That(s.IsUsageKnown, Is.False);
				Assert.That(s.IsFragmentationKnown, Is.False);
				Assert.That(s.ServerStart, Is.Null);
				Assert.That(s.Indexes.Single().IsUsageKnown, Is.False);
				Assert.That(s.Indexes.Single().IsUnused, Is.False, "Unknown usage is no unused index.");
			});
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: statistics																						 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statistics of tables and indexes: sizes, outdated statistics, usage, fragmentation, maintenance and
	///		  the filters.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Statistics_Tables()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), g = _Prefix + "_g";
		_Drops.Add("DROP TABLE IF EXISTS " + g);
		await _ExecuteAsync(ip, "INSERT INTO " + t + " SELECT TOP (1000) ROW_NUMBER() OVER (ORDER BY (SELECT 1)), N'a' FROM sys.all_columns a CROSS JOIN sys.all_columns b;\n" +
								"CREATE INDEX ix_s ON " + t + " (s);\nCREATE STATISTICS st_n ON " + t + " (s) WITH FULLSCAN, NORECOMPUTE;\n" +
								"INSERT INTO " + t + " SELECT TOP (5000) 1000 + ROW_NUMBER() OVER (ORDER BY (SELECT 1)), N'b' FROM sys.all_columns a CROSS JOIN sys.all_columns b;\n" +
								"CREATE TABLE " + g + " (id uniqueidentifier NOT NULL DEFAULT NEWID() PRIMARY KEY, pad char(800) NOT NULL DEFAULT 'x');\n" +
								"DECLARE @i int = 0; WHILE @i < 150 BEGIN INSERT INTO " + g + " (pad) SELECT TOP (100) 'x' FROM sys.all_columns; SET @i += 1; END");
		_Rows(await _ExecuteAsync(ip, "SELECT s FROM " + t + " WHERE id = 5"));
		string db = (string) _Rows(await _ExecuteAsync(ip, "SELECT DB_NAME()"))[0][0]!;

		SqlServerStatistics s = await SqlServerStatistics.LoadAsync(p.Catalog, schema: "dbo");
		SqlServerTableStatistics ts = s.Tables.Single(m => m.Name == t), gs = s.Tables.Single(m => m.Name == g);
		SqlServerIndexStatistics pk = s.Indexes.Single(m => (m.Table == t) && m.IsPrimary), ix = s.Indexes.Single(m => (m.Table == t) && (m.Name == "ix_s"));
		SqlServerIndexStatistics gk = s.Indexes.Single(m => m.Table == g);
		Assert.Multiple(() =>
		{
			Assert.That(s.Schema, Is.EqualTo("dbo"));
			Assert.That(s.IsUsageKnown, Is.True);
			Assert.That(s.IsFragmentationKnown, Is.True);
			Assert.That(s.ServerStart, Is.Not.Null);
			Assert.That(s.DataSize, Is.GreaterThan(0));
			Assert.That(s.LogSize, Is.GreaterThan(0));
			Assert.That(s.TotalSize, Is.GreaterThanOrEqualTo((ts.TotalSize ?? 0) + (gs.TotalSize ?? 0)));

			Assert.That(ts.Schema, Is.EqualTo("dbo"));
			Assert.That(ts.QualifiedName, Does.EndWith(t));
			Assert.That(ts.Rows, Is.EqualTo(6000));
			Assert.That(ts.TableSize, Is.GreaterThan(0));
			Assert.That(ts.IndexSize, Is.GreaterThan(0));
			Assert.That(ts.IsHeap, Is.False);
			Assert.That(ts.IsPartitioned, Is.False);
			Assert.That(ts.StatisticsCount, Is.GreaterThanOrEqualTo(3));
			Assert.That(ts.NoRecomputeCount, Is.EqualTo(1));
			Assert.That(ts.StaleCount, Is.GreaterThanOrEqualTo(1));
			Assert.That(ts.NeedsStatistics, Is.True);
			Assert.That(ts.Modified, Is.GreaterThanOrEqualTo(5000));

			Assert.That(pk.IsClustered, Is.True);
			Assert.That(pk.IsConstraint, Is.True);
			Assert.That(pk.Seeks, Is.GreaterThanOrEqualTo(1));
			Assert.That(pk.IsUnused, Is.False);
			Assert.That(ix.IsClustered, Is.False);
			Assert.That(ix.Reads, Is.EqualTo(0));
			Assert.That(ix.Updates, Is.GreaterThanOrEqualTo(1));
			Assert.That(ix.IsUnused, Is.True);
			Assert.That(ix.HasProblem, Is.True);
			Assert.That(ix.Rows, Is.EqualTo(6000));

			Assert.That(gk.Pages, Is.GreaterThanOrEqualTo(SqlServerIndexStatistics.MIN_PAGES));
			Assert.That(gk.Fragmentation, Is.GreaterThanOrEqualTo(SqlServerIndexStatistics.REBUILD_THRESHOLD));
			Assert.That(gk.NeedsRebuild, Is.True);
			Assert.That(gk.NeedsReorganize, Is.False);
			Assert.That(gk.CanMaintain, Is.True);
			Assert.That(s.MaintenanceCount, Is.GreaterThanOrEqualTo(1));
			Assert.That(s.UnusedCount, Is.GreaterThanOrEqualTo(1));
			Assert.That(s.StaleCount, Is.GreaterThanOrEqualTo(1));
		});

		Assert.Multiple(() =>
		{
			Assert.That(SqlServerStatistics.GetUpdateStatement(ts), Is.EqualTo("UPDATE STATISTICS " + ts.QualifiedName));
			Assert.That(SqlServerStatistics.GetRebuildStatement(gk), Does.StartWith("ALTER INDEX ").And.EndWith(" ON " + gk.QualifiedTable + " REBUILD"));
			Assert.That(SqlServerStatistics.GetReorganizeStatement(ix), Is.EqualTo("ALTER INDEX ix_s ON " + ix.QualifiedTable + " REORGANIZE"));
			Assert.That(SqlServerStatistics.GetDropStatement(ix), Is.EqualTo("DROP INDEX ix_s ON " + ix.QualifiedTable));
			Assert.That(SqlServerStatistics.GetDropStatement(pk), Is.Null);
			Assert.That(SqlServerStatistics.FormatSize(512), Is.EqualTo("512 bytes"));
			Assert.That(SqlServerStatistics.FormatSize(2048), Is.EqualTo("2 kB"));
			Assert.That(SqlServerStatistics.FormatSize(5L * 1024 * 1024 * 1024), Is.EqualTo((5.0).ToString("0.0") + " GB"));
		});

		await SqlServerStatistics.UpdateStatisticsAsync(p.Catalog, null, ts);
		await SqlServerStatistics.RebuildAsync(p.Catalog, db, gk);
		await SqlServerStatistics.ReorganizeAsync(p.Catalog, null, ix);
		s = await SqlServerStatistics.LoadAsync(p.Catalog, db, "dbo");
		ts = s.Tables.Single(m => m.Name == t);
		gk = s.Indexes.Single(m => m.Table == g);
		Assert.Multiple(() =>
		{
			Assert.That(s.Database, Is.EqualTo(db));
			Assert.That(ts.StaleCount, Is.EqualTo(0));
			Assert.That(ts.NeedsStatistics, Is.False);
			Assert.That(ts.LastUpdated, Is.Not.Null);
			Assert.That(gk.Fragmentation, Is.LessThan(SqlServerIndexStatistics.REORGANIZE_THRESHOLD));
			Assert.That(gk.NeedsRebuild, Is.False);
		});

		s = await SqlServerStatistics.LoadAsync(p.Catalog, schema: _Prefix, fragmentation: false);
		Assert.That(s.Tables, Is.Empty);
		Assert.That(s.Indexes, Is.Empty);
		Assert.That(s.IsFragmentationKnown, Is.False);
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: switching the database																			 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests switching the connection to another database: the catalog is created again, the connection keeps its
	///		  database if the other one cannot be opened, open transactions prevent it, guests do not support it, and closed
	///		  providers only change their settings.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ChangeDatabase()
	{
		SqlServerProvider p = await _OpenAsync();
		if(_Odbc)
		{
			Assert.That(p.Supports(SqlServerCapabilities.CHANGE_DATABASE), Is.False);
			Assert.That(() => p.ChangeDatabaseAsync("master"), Throws.InstanceOf<NotSupportedException>());
			return;
		}
		Assert.That(p.Supports(SqlServerCapabilities.CHANGE_DATABASE), Is.True);
		ISqlInterpreter ip = p.CreateInterpreter();
		string home = (string) _Rows(await _ExecuteAsync(ip, "SELECT DB_NAME()"))[0][0]!;

		async Task<string> homeAsync()
		{
			ICatalogItem server = p.Catalog.Items[0];
			return (await (await _ChildAsync(server, "Databases")).GetChildrenAsync()).OfType<SqlServerDatabaseItem>().Single(m => m.IsHome).Name;
		}
		async Task<string> currentAsync()
		{
			await using DbCommand cmd = p.Connection.CreateCommand();
			cmd.CommandText = "SELECT DB_NAME()";
			return (string) (await cmd.ExecuteScalarAsync())!;
		}

		ICatalog before = p.Catalog;
		await p.ChangeDatabaseAsync("master");
		Assert.Multiple(async () =>
		{
			Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
			Assert.That(p.Catalog, Is.Not.SameAs(before));
			Assert.That(await currentAsync(), Is.EqualTo("master"));
			Assert.That(await homeAsync(), Is.EqualTo("master"));
			Assert.That(new SqlConnectionStringBuilder(p.EnhancedConnectionString).InitialCatalog, Is.EqualTo("master"));
		});

		await Assert.CatchAsync(() => p.ChangeDatabaseAsync(_Prefix + "missing"));
		Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(await currentAsync(), Is.EqualTo("master"));

		before = p.Catalog;
		await p.ChangeDatabaseAsync("MASTER");
		Assert.That(p.Catalog, Is.SameAs(before), "The connection works with the database.");

		await p.BeginTransactionAsync();
		await Assert.ThrowsAsync<InvalidOperationException>(() => p.ChangeDatabaseAsync(home));
		await p.RollbackAsync();
		await p.ChangeDatabaseAsync(home);
		Assert.That(await currentAsync(), Is.EqualTo(home));
		Assert.That(await homeAsync(), Is.EqualTo(home));

		await _ExecuteAsync(p.CreateInterpreter(), "USE master");
		await p.ChangeDatabaseAsync(home);
		Assert.That(await currentAsync(), Is.EqualTo(home), "After USE, the connection works with another database.");

		SqlServerProvider closed = new() { Server = "localhost", Database = "sales" };
		await closed.ChangeDatabaseAsync("stock");
		Assert.That(closed.Database, Is.EqualTo("stock"));
		Assert.That(closed.State, Is.EqualTo(DbProviderState.CLOSED));

		SqlServerProvider enhanced = new() { EnhancedConnectionString = "Server=localhost;Initial Catalog=sales;Application Name=x" };
		await enhanced.ChangeDatabaseAsync("stock");
		Assert.That(new SqlConnectionStringBuilder(enhanced.EnhancedConnectionString).InitialCatalog, Is.EqualTo("stock"));
		Assert.That(enhanced.EnhancedConnectionString, Does.Contain("application name=x").IgnoreCase);
		Assert.That(enhanced.EnhancedConnectionString, Does.Not.Contain("Initial Catalog").IgnoreCase);
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: definitions of the object editors																  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the definition of sequences: creating, reading, changing, restarting and renaming, and the errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Sequence()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string s = _Prefix + "_s";
		_Drops.Add("DROP SEQUENCE IF EXISTS dbo." + s);
		_Drops.Add("DROP SEQUENCE IF EXISTS dbo." + s + "2");

		SqlServerSequenceDefinition d = new(null, "dbo", s) { Start = 1, Increment = 5, MaxValue = 1000, Cache = 0, DataType = "int" };
		Assert.That(d.GetError(null), Is.Null);
		IReadOnlyList<string> st = d.GetStatements(null);
		Assert.That(st.Single(), Is.EqualTo("CREATE SEQUENCE dbo." + s + "\n    AS int\n    START WITH 1\n    INCREMENT BY 5\n    MAXVALUE 1000\n    NO CACHE"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);

		SqlServerSequenceDefinition o = (await SqlServerSequenceDefinition.LoadAsync(p.Catalog, null, "dbo", s))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.DataType, Is.EqualTo("int"));
			Assert.That(o.Start, Is.EqualTo(1));
			Assert.That(o.Increment, Is.EqualTo(5));
			Assert.That(o.MinValue, Is.Null, "The limit of the type.");
			Assert.That(o.MaxValue, Is.EqualTo(1000));
			Assert.That(o.Cache, Is.EqualTo(0));
			Assert.That(o.Cycle, Is.False);
			Assert.That(o.GetStatements(o), Is.Empty);
		});

		SqlServerSequenceDefinition c = o.Clone();
		c.Restart = 50;
		c.Cycle = true;
		c.Cache = null;
		c.MaxValue = null;
		c.Name = s + "2";
		st = c.GetStatements(o);
		Assert.That(st, Has.Count.EqualTo(2));
		Assert.That(st[0], Is.EqualTo("ALTER SEQUENCE dbo." + s + "\n    RESTART WITH 50\n    NO MAXVALUE\n    CYCLE\n    CACHE"));
		Assert.That(st[1], Does.StartWith("EXEC sp_rename N'dbo." + s + "', N'" + s + "2'"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT NEXT VALUE FOR dbo." + s + "2"))[0][0], Is.EqualTo(50));
		o = (await SqlServerSequenceDefinition.LoadAsync(p.Catalog, null, "dbo", s + "2"))!;
		Assert.That((o.Cycle, o.Cache, o.MaxValue, o.CurrentValue), Is.EqualTo((true, (int?) null, (decimal?) null, (decimal?) 50)));
		Assert.That(await SqlServerSequenceDefinition.LoadAsync(p.Catalog, null, "dbo", s), Is.Null);

		c = o.Clone();
		Assert.Multiple(() =>
		{
			c.Increment = 0; Assert.That(c.GetError(o), Does.Contain("0"));
			c.Increment = 1; c.DataType = "bigint"; Assert.That(c.GetError(o), Does.Contain("data type"));
			c.DataType = "int"; c.Restart = 5000000000; Assert.That(c.GetError(o), Does.Contain("restart"));
			c.Restart = null; c.MinValue = 10; c.MaxValue = 5; Assert.That(c.GetError(o), Does.Contain("minimum"));
			c.MaxValue = null; c.DataType = "varchar(10)"; Assert.That(c.GetError(null), Does.Contain("data type"));
			c.DataType = "decimal(5, 0)"; c.MaxValue = 100000; Assert.That(c.GetError(null), Does.Contain("fit"));
			c.MaxValue = 99999; c.Name = " "; Assert.That(c.GetError(null), Does.Contain("name"));
		});
	}


	/// <summary>Tests the definition of synonyms: targets of one to four parts, changing the target and renaming.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Synonym()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), y = _Prefix + "_y";
		_Drops.Add("DROP SYNONYM IF EXISTS dbo." + y);
		_Drops.Add("DROP SYNONYM IF EXISTS dbo." + y + "2");

		SqlServerSynonymDefinition d = new(null, "dbo", y) { TargetObject = t };
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE SYNONYM dbo." + y + " FOR " + t));
		d.TargetSchema = "dbo";
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, d.GetStatements(null));

		SqlServerSynonymDefinition o = (await SqlServerSynonymDefinition.LoadAsync(p.Catalog, null, "dbo", y))!;
		Assert.That((o.TargetServer, o.TargetDatabase, o.TargetSchema, o.TargetObject, o.Target), Is.EqualTo(((string?) null, (string?) null, "dbo", t, "dbo." + t)));
		Assert.That(o.GetStatements(o), Is.Empty);

		SqlServerSynonymDefinition c = o.Clone();
		c.TargetDatabase = "master";
		c.TargetSchema = "sys";
		c.TargetObject = "objects";
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { "DROP SYNONYM dbo." + y, "CREATE SYNONYM dbo." + y + " FOR master.sys.objects" }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM dbo." + y))[0][0], Is.GreaterThan(0));

		o = (await SqlServerSynonymDefinition.LoadAsync(p.Catalog, null, "dbo", y))!;
		c = o.Clone();
		c.Name = y + "2";
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { "CREATE SYNONYM dbo." + y + "2 FOR master.sys.objects", "DROP SYNONYM dbo." + y }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That(await SqlServerSynonymDefinition.LoadAsync(p.Catalog, null, "dbo", y), Is.Null);

		c.TargetSchema = null;
		Assert.That(c.Target, Is.EqualTo("master..objects"));
		c.TargetServer = "remote";
		c.TargetDatabase = null;
		Assert.That(c.GetError(null), Does.Contain("database"));
		c.TargetObject = "";
		Assert.That(c.GetError(null), Does.Contain("target"));
	}


	/// <summary>Tests the definition of schemas: creating with an owner, changing the owner, system schemas and renaming.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Schema()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string s = _Prefix + "_sc", r = _Prefix + "_r";
		_Drops.Add("DROP SCHEMA IF EXISTS " + s);
		_Drops.Add("DROP ROLE IF EXISTS " + r);
		await _ExecuteAsync(ip, "CREATE ROLE " + r);

		SqlServerSchemaDefinition d = (await SqlServerSchemaDefinition.LoadAsync(p.Catalog, null, null))!;
		Assert.That(d.Principals, Does.Contain("dbo").And.Contain(r).And.Not.Contain("public"));
		d.Name = s;
		d.Owner = "dbo";
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE SCHEMA " + s + " AUTHORIZATION dbo"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, d.GetStatements(null));

		SqlServerSchemaDefinition o = (await SqlServerSchemaDefinition.LoadAsync(p.Catalog, null, s))!;
		Assert.That((o.Owner, o.ReadOnlyReason), Is.EqualTo(("dbo", (string?) null)));
		SqlServerSchemaDefinition c = o.Clone();
		c.Owner = r;
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("ALTER AUTHORIZATION ON SCHEMA::" + s + " TO " + r));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That((await SqlServerSchemaDefinition.LoadAsync(p.Catalog, null, s))!.Owner, Is.EqualTo(r));

		c.Name = s + "x";
		Assert.That(c.GetError(o), Does.Contain("rename"));
		Assert.That((await SqlServerSchemaDefinition.LoadAsync(p.Catalog, null, "dbo"))!.ReadOnlyReason, Is.Not.Null);
		Assert.That((await SqlServerSchemaDefinition.LoadAsync(p.Catalog, null, "db_owner"))!.ReadOnlyReason, Is.Not.Null);
		Assert.That(await SqlServerSchemaDefinition.LoadAsync(p.Catalog, null, _Prefix + "_missing"), Is.Null);
	}


	/// <summary>Tests the definition of views: reading the parts of the statement, changing, renaming and encrypted views.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_View()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), v = _Prefix + "_v", e = _Prefix + "_e";
		_Drops.Insert(0, "DROP VIEW IF EXISTS dbo." + v);
		_Drops.Insert(0, "DROP VIEW IF EXISTS dbo." + v + "2");
		_Drops.Insert(0, "DROP VIEW IF EXISTS dbo." + e);

		SqlServerViewDefinition d = new(null, "dbo", v) { Columns = "a, b", Query = "SELECT id, s FROM dbo." + t + " WHERE id > 0;", SchemaBinding = true, CheckOption = true };
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE VIEW dbo." + v + " (a, b) WITH SCHEMABINDING\nAS\nSELECT id, s FROM dbo." + t + " WHERE id > 0\nWITH CHECK OPTION"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, d.GetStatements(null));

		SqlServerViewDefinition o = (await SqlServerViewDefinition.LoadAsync(p.Catalog, null, "dbo", v))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.ReadOnlyReason, Is.Null);
			Assert.That(o.Columns, Is.EqualTo("a, b"));
			Assert.That(o.Query, Is.EqualTo("SELECT id, s FROM dbo." + t + " WHERE id > 0"));
			Assert.That((o.SchemaBinding, o.ViewMetadata, o.CheckOption), Is.EqualTo((true, false, true)));
			Assert.That(o.GetStatements(o), Is.Empty);
		});

		SqlServerViewDefinition c = o.Clone();
		c.CheckOption = false;
		c.ViewMetadata = true;
		c.Query = "SELECT id, s FROM dbo." + t;
		Assert.That(c.GetStatements(o).Single(), Does.StartWith("CREATE OR ALTER VIEW dbo." + v + " (a, b) WITH SCHEMABINDING, VIEW_METADATA\nAS\n"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		await _ExecuteAsync(ip, "INSERT INTO dbo." + v + " (a, b) VALUES (-1, N'x')");

		o = (await SqlServerViewDefinition.LoadAsync(p.Catalog, null, "dbo", v))!;
		c = o.Clone();
		c.Name = v + "2";
		Assert.That(c.GetStatements(o), Has.Count.EqualTo(2));
		Assert.That(c.GetStatements(o)[1], Is.EqualTo("DROP VIEW dbo." + v));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That(await SqlServerViewDefinition.LoadAsync(p.Catalog, null, "dbo", v), Is.Null);
		Assert.That((await SqlServerViewDefinition.LoadAsync(p.Catalog, null, "dbo", v + "2"))!.ViewMetadata, Is.True);

		await _ExecuteAsync(ip, "CREATE VIEW dbo." + e + " WITH ENCRYPTION AS SELECT 1 AS x");
		o = (await SqlServerViewDefinition.LoadAsync(p.Catalog, null, "dbo", e))!;
		Assert.That(o.ReadOnlyReason, Does.Contain("encrypted"));
		Assert.That(o.GetError(o), Is.EqualTo(o.ReadOnlyReason));
		Assert.That(new SqlServerViewDefinition(null, "dbo", "x").GetError(null), Does.Contain("query"));
	}


	/// <summary>Tests the definition of triggers: events, INSTEAD OF on views, the body, enabling and disabling and renaming.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Trigger()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), g = _Prefix + "_g", v = _Prefix + "_v";
		_Drops.Insert(0, "DROP VIEW IF EXISTS dbo." + v);
		await _ExecuteAsync(ip, "CREATE VIEW dbo." + v + " AS SELECT id, s FROM dbo." + t);

		SqlServerTriggerDefinition d = new(null, "dbo", t, false, g) { OnInsert = true, OnUpdate = true, Body = "SET NOCOUNT ON;\nUPDATE x SET s = UPPER(x.s) FROM dbo." + t + " x JOIN inserted i ON i.id = x.id;" };
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE TRIGGER dbo." + g + " ON dbo." + t + "\nAFTER INSERT, UPDATE\nAS\n" + d.Body));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, d.GetStatements(null));
		await _ExecuteAsync(ip, "INSERT INTO " + t + " VALUES (1, N'x')");
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT s FROM " + t))[0][0], Is.EqualTo("X"));

		SqlServerTriggerDefinition o = (await SqlServerTriggerDefinition.LoadAsync(p.Catalog, null, "dbo", g))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.ReadOnlyReason, Is.Null);
			Assert.That((o.Table, o.IsView, o.InsteadOf, o.OnInsert, o.OnUpdate, o.OnDelete, o.Enabled), Is.EqualTo((t, false, false, true, true, false, true)));
			Assert.That(o.Body, Is.EqualTo(d.Body.TrimEnd(';')));
			Assert.That(o.GetStatements(o), Is.Empty);
		});

		SqlServerTriggerDefinition c = o.Clone();
		c.Enabled = false;
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("DISABLE TRIGGER dbo." + g + " ON dbo." + t));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		o = (await SqlServerTriggerDefinition.LoadAsync(p.Catalog, null, "dbo", g))!;
		Assert.That(o.Enabled, Is.False);

		c = o.Clone();
		c.OnDelete = true;
		c.NotForReplication = true;
		Assert.That(c.GetStatements(o), Has.Count.EqualTo(2));
		Assert.That(c.GetStatements(o)[0], Does.StartWith("CREATE OR ALTER TRIGGER dbo." + g + " ON dbo." + t + "\nAFTER INSERT, UPDATE, DELETE NOT FOR REPLICATION\nAS\n"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		o = (await SqlServerTriggerDefinition.LoadAsync(p.Catalog, null, "dbo", g))!;
		Assert.That((o.OnDelete, o.NotForReplication, o.Enabled), Is.EqualTo((true, true, false)), "Still disabled after CREATE OR ALTER.");

		c = o.Clone();
		c.Enabled = true;
		c.Name = g + "2";
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { c.GetStatements(o)[0], "DROP TRIGGER dbo." + g }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That((await SqlServerTriggerDefinition.LoadAsync(p.Catalog, null, "dbo", g + "2"))!.Enabled, Is.True);
		Assert.That(await SqlServerTriggerDefinition.LoadAsync(p.Catalog, null, "dbo", g), Is.Null);

		SqlServerTriggerDefinition w = new(null, "dbo", v, true, g + "v") { OnInsert = true, Body = "INSERT INTO dbo." + t + " SELECT id + 100, s FROM inserted" };
		Assert.That(w.InsteadOf, Is.True);
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, w.GetStatements(null));
		await _ExecuteAsync(ip, "INSERT INTO dbo." + v + " VALUES (1, N'y')");
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t + " WHERE id = 101"))[0][0], Is.EqualTo(1));
		o = (await SqlServerTriggerDefinition.LoadAsync(p.Catalog, null, "dbo", g + "v"))!;
		Assert.That((o.IsView, o.InsteadOf, o.Body), Is.EqualTo((true, true, w.Body)));

		w.InsteadOf = false;
		Assert.That(w.GetError(null), Does.Contain("INSTEAD OF"));
		w.InsteadOf = true; w.OnInsert = false;
		Assert.That(w.GetError(null), Does.Contain("event"));
	}


	/// <summary>Tests the definition of procedures and functions: parameters, options, permissions, CREATE OR ALTER, renaming,
	///		  a change of the function type, reading table functions and the errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Routine()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string q = _Prefix + "_p", f = _Prefix + "_f", u = _Prefix + "_u";
		_Drops.AddRange(["DROP PROCEDURE IF EXISTS " + q, "DROP PROCEDURE IF EXISTS " + q + "2", "DROP PROCEDURE IF EXISTS " + q + "e", "DROP PROCEDURE IF EXISTS " + q + "x",
						 "DROP FUNCTION IF EXISTS " + f, "DROP FUNCTION IF EXISTS " + f + "t", "DROP USER IF EXISTS " + u]);
		await _ExecuteAsync(ip, "CREATE USER " + u + " WITHOUT LOGIN");
		IReadOnlyList<string> principals = await SqlServerRoutineDefinition.LoadPrincipalsAsync(p.Catalog, null);
		Assert.That(principals, Does.Contain(u).And.Contain("public").And.Not.Contain("sys"));

		SqlServerRoutineDefinition n = SqlServerRoutineDefinition.CreateNew(null, "dbo", q, SqlServerRoutineDefinition.PROCEDURE, principals);
		Assert.That(n.GetSource(), Is.EqualTo("CREATE OR ALTER PROCEDURE dbo." + q + "\nAS\nBEGIN\n    SET NOCOUNT ON;\nEND"));
		n.Parameters.Add(new SqlServerRoutineParameter("@a", "int") { Default = "2" });
		n.Parameters.Add(new SqlServerRoutineParameter("@r", "int") { Output = true });
		n.Body = "BEGIN\n    SET @r = @a * 3;\nEND";
		n.Permissions.Add(new SqlServerPermission(u, "EXECUTE", SqlServerPermission.GRANT));
		Assert.That(n.GetError(null), Is.Null);
		Assert.That(n.GetStatements(null), Is.EqualTo(new[] { "CREATE PROCEDURE dbo." + q + "\n    @a int = 2,\n    @r int OUTPUT\nAS\nBEGIN\n    SET @r = @a * 3;\nEND",
																"GRANT EXECUTE ON OBJECT::dbo." + q + " TO " + u }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, n.GetStatements(null));
		Assert.That(_Rows(await _ExecuteAsync(ip, "DECLARE @x int;\nEXEC " + q + " @r = @x OUTPUT;\nSELECT @x"))[0][0], Is.EqualTo(6));

		SqlServerRoutineDefinition o = (await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", q))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.ReadOnlyReason, Is.Null);
			Assert.That(o.Parameters.Select(m => (m.Name, m.DataType, m.Default, m.Output)), Is.EqualTo(new[] { ("@a", "int", (string?) "2", false), ("@r", "int", (string?) null, true) }));
			Assert.That(o.Body, Is.EqualTo("BEGIN\n    SET @r = @a * 3;\nEND"));
			Assert.That(o.Permissions, Is.EqualTo(new[] { new SqlServerPermission(u, "EXECUTE", SqlServerPermission.GRANT) }));
			Assert.That(o.Clone().GetStatements(o), Is.Empty);
		});

		SqlServerRoutineDefinition c = o.Clone();
		c.Recompile = true;
		c.ExecuteAs = "OWNER";
		c.Permissions = [new SqlServerPermission(u, "EXECUTE", SqlServerPermission.DENY), new SqlServerPermission(u, "VIEW DEFINITION", SqlServerPermission.GRANT_WITH_GRANT_OPTION)];
		IReadOnlyList<string> st = c.GetStatements(o);
		Assert.That(st, Is.EqualTo(new[] { "CREATE OR ALTER PROCEDURE dbo." + q + "\n    @a int = 2,\n    @r int OUTPUT\nWITH RECOMPILE, EXECUTE AS OWNER\nAS\nBEGIN\n    SET @r = @a * 3;\nEND",
										   "DENY EXECUTE ON OBJECT::dbo." + q + " TO " + u, "GRANT VIEW DEFINITION ON OBJECT::dbo." + q + " TO " + u + " WITH GRANT OPTION" }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		o = (await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", q))!;
		Assert.That((o.Recompile, o.ExecuteAs, o.Permissions.Count), Is.EqualTo((true, (string?) "OWNER", 2)));

		c = o.Clone();
		c.Permissions = [new SqlServerPermission(u, "VIEW DEFINITION", SqlServerPermission.GRANT)];
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { "REVOKE EXECUTE ON OBJECT::dbo." + q + " FROM " + u,
														   "REVOKE GRANT OPTION FOR VIEW DEFINITION ON OBJECT::dbo." + q + " FROM " + u + " CASCADE" }));
		c.Name = q + "2";
		st = c.GetStatements(o);
		Assert.That(st[0], Does.StartWith("CREATE PROCEDURE dbo." + q + "2"));
		Assert.That(st[^1], Is.EqualTo("DROP PROCEDURE dbo." + q));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		Assert.That(await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", q), Is.Null);
		Assert.That((await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", q + "2"))!.Permissions,
					Is.EqualTo(new[] { new SqlServerPermission(u, "VIEW DEFINITION", SqlServerPermission.GRANT) }));

		SqlServerRoutineDefinition fn = SqlServerRoutineDefinition.CreateNew(null, "dbo", f, SqlServerRoutineDefinition.FUNCTION);
		fn.SchemaBinding = fn.ReturnsNullOnNullInput = true;
		Assert.That(fn.GetStatements(null).Single(), Is.EqualTo("CREATE FUNCTION dbo." + f + "\n(\n    @value int\n)\nRETURNS int\nWITH SCHEMABINDING, RETURNS NULL ON NULL INPUT\nAS\n" +
																 "BEGIN\n    RETURN @value;\nEND"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, fn.GetStatements(null));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT dbo." + f + "(5)"))[0][0], Is.EqualTo(5));
		o = (await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", f))!;
		Assert.That((o.FunctionType, o.ReturnType, o.SchemaBinding, o.ReturnsNullOnNullInput), Is.EqualTo((SqlServerRoutineDefinition.SCALAR, "int", true, true)));
		Assert.That(o.AvailablePermissions, Does.Contain("EXECUTE"));

		c = o.Clone();
		c.FunctionType = SqlServerRoutineDefinition.INLINE;
		c.Body = "RETURN SELECT @value AS v";
		Assert.That(c.IsRecreated(o), Is.True);
		st = c.GetStatements(o);
		Assert.That(st[0], Is.EqualTo("DROP FUNCTION dbo." + f));
		Assert.That(st[1], Is.EqualTo("CREATE FUNCTION dbo." + f + "\n(\n    @value int\n)\nRETURNS TABLE\nWITH SCHEMABINDING\nAS\nRETURN SELECT @value AS v"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT v FROM dbo." + f + "(7)"))[0][0], Is.EqualTo(7));
		Assert.That((await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", f))!.AvailablePermissions, Does.Contain("SELECT").And.Not.Contain("EXECUTE"));

		await _ExecuteAsync(ip, "CREATE FUNCTION dbo." + f + "t (@n int) RETURNS @r TABLE (i int NOT NULL, s nvarchar(10)) AS BEGIN INSERT @r VALUES (@n, N'x'); RETURN; END");
		o = (await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", f + "t"))!;
		Assert.That((o.ReadOnlyReason, o.FunctionType, o.ReturnVariable, o.ReturnTable, o.Parameters.Single().Name),
					Is.EqualTo(((string?) null, SqlServerRoutineDefinition.TABLE, "@r", "i int NOT NULL, s nvarchar(10)", "@n")));
		Assert.That(o.Body, Does.StartWith("BEGIN INSERT @r"));
		c = o.Clone();
		c.Body += " ";
		Assert.That(c.GetStatements(o), Is.Empty, "The body is compared without white space at the end.");

		await _ExecuteAsync(ip, "CREATE PROC dbo." + q + "x (@a int, @b nvarchar(10) = N'x,y') WITH EXECUTE AS CALLER AS SELECT @a, @b");
		o = (await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", q + "x"))!;
		Assert.That(o.Parameters.Select(m => m.Default), Is.EqualTo(new[] { null, "N'x,y'" }));
		Assert.That((o.ExecuteAs, o.Body), Is.EqualTo(((string?) "CALLER", "SELECT @a, @b")));

		c = o.Clone();
		c.Parameters[0].Name = "a";
		Assert.That(c.GetError(o), Does.Contain("@"));
		c.Parameters[0].Name = "@b";
		Assert.That(c.GetError(o), Does.Contain("twice"));
		c.Parameters[0].Name = "@a";
		c.Body = "SELECT 1\nGO\nSELECT 2";
		Assert.That(c.GetError(o), Does.Contain("GO"));
		fn.Parameters[0].Output = true;
		Assert.That(fn.GetError(null), Does.Contain("OUTPUT"));

		await _ExecuteAsync(ip, "CREATE PROCEDURE " + q + "e WITH ENCRYPTION AS SELECT 1");
		Assert.That((await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "dbo", q + "e"))!.ReadOnlyReason, Does.Contain("encrypted"));
		Assert.That((await SqlServerRoutineDefinition.LoadAsync(p.Catalog, null, "sys", "sp_help"))!.ReadOnlyReason, Is.Not.Null);
	}


	/// <summary>Tests the definition of indexes: creating with sort order, included columns, filter and fill factor, changing
	///		  with DROP_EXISTING, rebuilding, renaming, indexes of constraints and indexes in another database.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Index()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), x = _Prefix + "_x";

		SqlServerIndexDefinition n = (await SqlServerIndexDefinition.LoadAsync(p.Catalog, null, "dbo", t, null))!;
		Assert.That(n.TableColumns, Is.EqualTo(new[] { "id", "s" }));
		n.Name = x;
		n.Columns.Add(("s", true));
		n.Included.Add("id");
		n.Filter = "s IS NOT NULL";
		n.FillFactor = 80;
		Assert.That(n.GetError(null), Is.Null);
		Assert.That(n.GetStatements(null).Single(), Is.EqualTo("CREATE NONCLUSTERED INDEX " + x + " ON dbo." + t + " (s DESC)\n    INCLUDE (id)\n    WHERE s IS NOT NULL\n    WITH (FILLFACTOR = 80)"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, n.GetStatements(null));

		SqlServerIndexDefinition o = (await SqlServerIndexDefinition.LoadAsync(p.Catalog, null, "dbo", t, x))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.Columns, Is.EqualTo(new[] { ("s", true) }));
			Assert.That(o.Included, Is.EqualTo(new[] { "id" }));
			Assert.That(o.Filter, Is.EqualTo("[s] IS NOT NULL"));
			Assert.That((o.FillFactor, o.Unique, o.Clustered, o.IsConstraint, o.ReadOnlyReason), Is.EqualTo(((int?) 80, false, false, false, (string?) null)));
			Assert.That(o.GetStatements(o), Is.Empty);
		});

		SqlServerIndexDefinition c = o.Clone();
		c.FillFactor = null;
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("ALTER INDEX " + x + " ON dbo." + t + " REBUILD WITH (FILLFACTOR = 0)"));
		c.Unique = true;
		c.Filter = null;
		c.Included.Clear();
		c.Columns.Add(("id", false));
		c.Name = x + "2";
		IReadOnlyList<string> st = c.GetStatements(o);
		Assert.That(st[0], Is.EqualTo("CREATE UNIQUE NONCLUSTERED INDEX " + x + " ON dbo." + t + " (s DESC, id)\n    WITH (DROP_EXISTING = ON)"));
		Assert.That(st[1], Is.EqualTo("EXEC sp_rename N'dbo." + t + "." + x + "', N'" + x + "2', N'INDEX'"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		o = (await SqlServerIndexDefinition.LoadAsync(p.Catalog, null, "dbo", t, x + "2"))!;
		Assert.That((o.Unique, o.Columns.Count, o.Included.Count, o.Filter, o.FillFactor), Is.EqualTo((true, 2, 0, (string?) null, (int?) null)));

		string pk = (string) _Rows(await _ExecuteAsync(ip, "SELECT name FROM sys.indexes WHERE object_id = OBJECT_ID('" + t + "') AND is_primary_key = 1"))[0][0]!;
		SqlServerIndexDefinition k = (await SqlServerIndexDefinition.LoadAsync(p.Catalog, null, "dbo", t, pk))!;
		Assert.That((k.IsPrimaryKey, k.Clustered, k.Unique), Is.EqualTo((true, true, true)));
		SqlServerIndexDefinition kc = k.Clone();
		kc.Columns.Add(("s", false));
		Assert.That(kc.GetError(k), Does.Contain("constraint"));
		kc = k.Clone();
		kc.Clustered = false;
		Assert.That(kc.GetError(k), Does.Contain("constraint"));
		kc = k.Clone();
		kc.FillFactor = 90;
		Assert.That(kc.GetError(k), Is.Null);

		c = o.Clone();
		c.Clustered = true;
		Assert.That(c.GetStatements(o)[0], Is.EqualTo("DROP INDEX " + x + "2 ON dbo." + t));
		c.Columns.RemoveAt(1);
		c.Included.Add("id");
		Assert.That(c.GetError(o), Does.Contain("included"));
		c.Included.Clear();
		c.Columns.Add(("s", false));
		Assert.That(c.GetError(o), Does.Contain("twice"));
		c.Columns.Clear();
		Assert.That(c.GetError(o), Does.Contain("one column"));

		string tt = _Prefix + "_tt";
		_Drops.Add("IF OBJECT_ID('tempdb.dbo." + tt + "') IS NOT NULL DROP TABLE tempdb.dbo." + tt);
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, "tempdb", ["CREATE TABLE dbo." + tt + " (a int, b int)"]);
		SqlServerIndexDefinition other = (await SqlServerIndexDefinition.LoadAsync(p.Catalog, "tempdb", "dbo", tt, null))!;
		other.Name = "ix_b";
		other.Columns.Add(("b", false));
		st = other.GetStatements(null);
		Assert.That(st[0], Is.EqualTo("USE tempdb"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, "tempdb", st);
		Assert.That((await SqlServerIndexDefinition.LoadAsync(p.Catalog, "tempdb", "dbo", tt, "ix_b"))!.Columns.Single().Name, Is.EqualTo("b"));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT DB_NAME()"))[0][0], Is.Not.EqualTo("tempdb"));

		object?[] shipped = _Rows(await _ExecuteAsync(ip, "SELECT TOP 1 i.name FROM msdb.sys.indexes i WHERE i.object_id = OBJECT_ID('msdb.dbo.sysjobs') AND i.type IN (1, 2)"))[0];
		Assert.That((await SqlServerIndexDefinition.LoadAsync(p.Catalog, "msdb", "dbo", "sysjobs", (string) shipped[0]!))!.ReadOnlyReason, Does.Contain("SQL Server"));
	}


	/// <summary>Tests editing <c>SELECT *</c> on a table with a <c>text</c> column: without key information SQL Server reports
	///          the base table only for that column, the other columns are taken from the statement.</summary>
	[Test]
	public async Task Edit_TextColumn()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix.ToUpperInvariant() + "_TABT1";
		_Drops.Add("DROP TABLE IF EXISTS " + t);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (N INT PRIMARY KEY, A TEXT);\nINSERT INTO " + t + " VALUES (1, 'a');\nINSERT INTO " + t + " VALUES (2, 'b');");
		string u = _Prefix + "_star";
		_Drops.Add("DROP TABLE IF EXISTS " + u);
		await _ExecuteAsync(ip, "CREATE TABLE " + u + " (id int PRIMARY KEY, s nvarchar(10) NULL);\nINSERT INTO " + u + " VALUES (1, N'a');");

		SqlEditTarget target = await _TargetAsync(p, ip, "SELECT * FROM " + t + ";");
		Assert.That(target.Restriction, Is.EqualTo(SqlEditRestriction.NONE));
		Assert.That(target.Columns.Select(m => m.Restriction), Is.All.EqualTo(SqlEditRestriction.NONE));
		Assert.That(target.Tables.Single().KeyOrdinals, Is.EqualTo(new[] { 0 }));

		SqlTableChanges changes = new(target) { CheckOriginalValues = true };
		changes.SetValue(changes.Rows[0], 1, "x");
		changes.SetValue(changes.Rows[1], 0, 20);
		await _ApplyAsync(ip, changes);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT N, CAST(A AS varchar(10)) FROM " + t + " ORDER BY N")).Select(m => (Convert.ToInt32(m[0]), (string?) m[1])),
					Is.EqualTo(new[] { (1, (string?) "x"), (20, (string?) "b") }));

		target = await _TargetAsync(p, ip, "SELECT A, N FROM " + t);
		Assert.That(target.Restriction, Is.EqualTo(SqlEditRestriction.NONE));
		target = await _TargetAsync(p, ip, "SELECT N + 1 AS M, A FROM " + t);
		Assert.That(target.Columns[0].Restriction, Is.EqualTo(SqlEditRestriction.EXPRESSION));

		foreach(string query in new[] { "SELECT *, 'Wurst' FROM " + t, "SELECT 'Wurst', * FROM " + t, "SELECT N, 'Wurst', * FROM " + t })
		{
			target = await _TargetAsync(p, ip, query);
			Assert.That(target.Restriction, Is.EqualTo(SqlEditRestriction.NONE), query);
			Assert.That(target.Columns.Count(m => m.Restriction == SqlEditRestriction.EXPRESSION), Is.EqualTo(1), query);
		}
		target = await _TargetAsync(p, ip, "SELECT N, 'Wurst', * FROM " + t);
		Assert.That(target.Columns[2].Restriction, Is.EqualTo(SqlEditRestriction.DUPLICATE));

		target = await _TargetAsync(p, ip, "SELECT *, 'Wurst' AS w FROM " + u);
		Assert.That(target.Columns.Select(m => m.Restriction), Is.EqualTo(new[] { SqlEditRestriction.NONE, SqlEditRestriction.NONE, SqlEditRestriction.EXPRESSION }));
		SqlTableChanges changes2 = new(target);
		changes2.SetValue(changes2.Rows[0], 1, "b");
		await _ApplyAsync(ip, changes2);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT s FROM " + u))[0][0], Is.EqualTo("b"));
	}


	/// <summary>Tests creating a table with the table definition, reading it back and changing it with ALTER TABLE.</summary>
	[Test]
	public async Task Definition_Table()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string parent = _Prefix + "_tp", t = _Prefix + "_tc";
		_Drops.InsertRange(0, ["DROP TABLE IF EXISTS " + t + "2", "DROP TABLE IF EXISTS " + t, "DROP TABLE IF EXISTS " + parent]);

		SqlServerTableDefinition pd = SqlServerTableDefinition.CreateNew(null, "dbo", parent);
		pd.PrimaryKeyName = "PK_" + parent;
		pd.Columns.Add(new SqlServerColumnDefinition("code", "nvarchar(10)") { IsNotNull = true });
		pd.Uniques.Add(new SqlServerUniqueConstraint(["code"], "UQ_" + parent));
		Assert.That(pd.GetError(null), Is.Null);
		Assert.That(pd.GetStatements(null).Single(), Is.EqualTo("CREATE TABLE dbo." + parent + "\n(\n    id int IDENTITY(1, 1) NOT NULL,\n    code nvarchar(10) NOT NULL,\n" +
																 "    CONSTRAINT PK_" + parent + " PRIMARY KEY CLUSTERED (id),\n    CONSTRAINT UQ_" + parent + " UNIQUE NONCLUSTERED (code)\n)"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, pd.GetStatements(null));

		SqlServerTableDefinition n = SqlServerTableDefinition.CreateNew(null, "dbo", t);
		n.Comment = "Orders";
		n.Columns.Add(new SqlServerColumnDefinition("name", "nvarchar(50)") { IsNotNull = true, Default = "N'x'", Comment = "Name of the order" });
		n.Columns.Add(new SqlServerColumnDefinition("amount", "decimal(10, 2)"));
		n.Columns.Add(new SqlServerColumnDefinition("total", string.Empty) { Computed = "amount * 2", IsPersisted = true });
		n.Columns.Add(new SqlServerColumnDefinition("parent", "int"));
		n.Columns.Add(new SqlServerColumnDefinition("gone", "int") { Default = "7" });
		n.Uniques.Add(new SqlServerUniqueConstraint(["name"], "UQ_" + t));
		n.Checks.Add(new SqlServerCheckConstraint("amount >= 0", "CK_" + t));
		n.ForeignKeys.Add(new SqlServerForeignKey(["parent"], "dbo." + parent, [], "FK_" + t) { OnDelete = SqlServerForeignKey.SET_NULL });
		Assert.That(n.GetError(null), Is.Null);
		IReadOnlyList<string> st = n.GetStatements(null);
		Assert.That(st[0], Is.EqualTo("CREATE TABLE dbo." + t + "\n(\n    id int IDENTITY(1, 1) NOT NULL,\n    name nvarchar(50) NOT NULL DEFAULT N'x',\n    amount decimal(10, 2) NULL,\n" +
									  "    total AS amount * 2 PERSISTED,\n    parent int NULL,\n    gone int NULL DEFAULT 7,\n    PRIMARY KEY CLUSTERED (id),\n" +
									  "    CONSTRAINT UQ_" + t + " UNIQUE NONCLUSTERED (name),\n    CONSTRAINT CK_" + t + " CHECK (amount >= 0),\n" +
									  "    CONSTRAINT FK_" + t + " FOREIGN KEY (parent) REFERENCES dbo." + parent + " ON DELETE SET NULL\n)"));
		Assert.That(st[1], Is.EqualTo("EXEC sys.sp_addextendedproperty N'MS_Description', N'Orders', N'SCHEMA', N'dbo', N'TABLE', N'" + t + "'"));
		Assert.That(st[2], Is.EqualTo("EXEC sys.sp_addextendedproperty N'MS_Description', N'Name of the order', N'SCHEMA', N'dbo', N'TABLE', N'" + t + "', N'COLUMN', N'name'"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		await _ExecuteAsync(ip, "INSERT INTO " + t + " (name, amount) VALUES (N'a', 1.5)");

		SqlServerTableDefinition o = (await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", t))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "amount", "total", "parent", "gone" }));
			Assert.That(o.Columns.Select(m => m.ColumnId), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
			Assert.That((o.Columns[0].Identity, o.Columns[0].IsNotNull), Is.EqualTo(("1, 1", true)));
			Assert.That((o.Columns[1].DataType, o.Columns[1].Default, o.Columns[1].Comment), Is.EqualTo(("nvarchar(50)", "N'x'", "Name of the order")));
			Assert.That((o.Columns[3].Computed, o.Columns[3].IsPersisted, o.Columns[3].DataType), Is.EqualTo(("[amount]*(2)", true, string.Empty)));
			Assert.That(o.Columns[5].Default, Is.EqualTo("(7)").Or.EqualTo("7"));
			Assert.That((o.Comment, o.PrimaryKey.Single(), o.PrimaryKeyClustered), Is.EqualTo(("Orders", "id", true)));
			Assert.That(o.Uniques.Single().Columns.Single(), Is.EqualTo("name"));
			Assert.That(o.Checks.Single().Expression, Is.EqualTo("[amount]>=(0)"));
			Assert.That((o.ForeignKeys.Single().Table, o.ForeignKeys.Single().OnDelete, o.ForeignKeys.Single().ReferencedColumns.Single()), Is.EqualTo(("dbo." + parent, "SET NULL", "id")));
			Assert.That(o.ReadOnlyReason, Is.Null);
			Assert.That(o.GetStatements(o), Is.Empty);
		});

		SqlServerTableDefinition c = o.Clone();
		c.Name = t + "2";
		c.Columns[2].Name = "price";
		c.Columns[1].DataType = "nvarchar(100)";
		c.Columns.RemoveAt(5);
		c.Columns.Add(new SqlServerColumnDefinition("note", "nvarchar(20)") { Default = "N'-'" });
		c.Checks[0].Expression = "[price]>=(0) AND [price]<(1000)";
		c.Comment = null;
		c.Columns[1].Comment = "Name";
		c.PrimaryKeyName = "PK_" + t;
		Assert.That(c.GetError(o), Is.Null);
		st = c.GetStatements(o);
		Assert.That(st, Is.EqualTo(new[]
		{
			"EXEC sp_rename N'dbo." + t + "', N'" + t + "2', N'OBJECT'",
			"ALTER TABLE dbo." + t + "2 DROP CONSTRAINT CK_" + t,
			"ALTER TABLE dbo." + t + "2 DROP CONSTRAINT UQ_" + t,
			"ALTER TABLE dbo." + t + "2 DROP CONSTRAINT " + o.Columns[5]._DefaultName,
			"ALTER TABLE dbo." + t + "2 DROP CONSTRAINT " + o.Columns[1]._DefaultName,
			"ALTER TABLE dbo." + t + "2 DROP COLUMN gone, total",
			"EXEC sp_rename N'dbo." + t + "2.amount', N'price', N'COLUMN'",
			"EXEC sp_rename N'dbo." + o.PrimaryKeyName + "', N'PK_" + t + "', N'OBJECT'",
			"ALTER TABLE dbo." + t + "2 ALTER COLUMN name nvarchar(100) NOT NULL",
			"ALTER TABLE dbo." + t + "2 ADD total AS [price]*(2) PERSISTED",
			"ALTER TABLE dbo." + t + "2 ADD note nvarchar(20) NULL DEFAULT N'-' WITH VALUES",
			"ALTER TABLE dbo." + t + "2 ADD DEFAULT N'x' FOR name",
			"ALTER TABLE dbo." + t + "2 ADD CONSTRAINT CK_" + t + " CHECK ([price]>=(0) AND [price]<(1000))",
			"ALTER TABLE dbo." + t + "2 ADD CONSTRAINT UQ_" + t + " UNIQUE NONCLUSTERED (name)",
			"EXEC sys.sp_dropextendedproperty N'MS_Description', N'SCHEMA', N'dbo', N'TABLE', N'" + t + "2'",
			"EXEC sys.sp_updateextendedproperty N'MS_Description', N'Name', N'SCHEMA', N'dbo', N'TABLE', N'" + t + "2', N'COLUMN', N'name'"
		}));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		o = (await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", t + "2"))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "price", "parent", "total", "note" }));
			Assert.That((o.Columns[1].DataType, o.Columns[1].Default, o.Columns[1].Comment), Is.EqualTo(("nvarchar(100)", "N'x'", "Name")));
			Assert.That(o.Columns[4].Computed, Is.EqualTo("[price]*(2)"));
			Assert.That((o.Comment, o.PrimaryKeyName), Is.EqualTo(((string?) null, "PK_" + t)));
			Assert.That(o.Uniques.Single().Name, Is.EqualTo("UQ_" + t));
			Assert.That(o.GetStatements(o), Is.Empty);
		});
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT name, price, total, note FROM " + t + "2"))[0], Is.EqualTo(new object?[] { "a", 1.5m, 3.0m, "-" }));

		// computed column, primary key and foreign key
		c = o.Clone();
		c.Columns[4].Computed = "price * 3";
		c.Columns[4].IsPersisted = false;
		c.PrimaryKey = ["id", "name"];
		c.ForeignKeys[0].OnDelete = null;
		st = c.GetStatements(o);
		Assert.That(st, Is.EqualTo(new[]
		{
			"ALTER TABLE dbo." + t + "2 DROP CONSTRAINT FK_" + t,
			"ALTER TABLE dbo." + t + "2 DROP CONSTRAINT PK_" + t,
			"ALTER TABLE dbo." + t + "2 DROP COLUMN total",
			"ALTER TABLE dbo." + t + "2 ADD total AS price * 3",
			"ALTER TABLE dbo." + t + "2 ADD CONSTRAINT PK_" + t + " PRIMARY KEY CLUSTERED (id, name)",
			"ALTER TABLE dbo." + t + "2 ADD CONSTRAINT FK_" + t + " FOREIGN KEY (parent) REFERENCES dbo." + parent + " (id)"
		}));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		o = (await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", t + "2"))!;
		Assert.That((o.Columns.Last().Name, o.Columns.Last().Computed, o.PrimaryKey.Count, o.ForeignKeys[0].OnDelete), Is.EqualTo(("total", "[price]*(3)", 2, (string?) null)));
		Assert.That(o.GetStatements(o), Is.Empty);

		// one transaction: the error of the last statement undoes the rename
		c = o.Clone();
		c.RenameColumn(c.Columns[1], "title");
		c.Columns.Add(new SqlServerColumnDefinition("must", "int") { IsNotNull = true });
		Assert.That(c.GetError(o), Is.Null);
		Assert.That(async () => await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o)), Throws.Exception);
		Assert.That((await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", t + "2"))!.Columns[1].Name, Is.EqualTo("name"));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT @@TRANCOUNT"))[0][0], Is.EqualTo(0));

		// errors
		c = o.Clone();
		c.Columns.Insert(1, new SqlServerColumnDefinition("x", "int"));
		Assert.That(c.GetError(o), Does.Contain("order"));
		c = o.Clone();
		c.Columns[2].Identity = "1, 1";
		Assert.That(c.GetError(o), Does.Contain("identity"));
		c = o.Clone();
		c.Columns[2].Computed = "1";
		c.Columns[2].DataType = string.Empty;
		Assert.That(c.GetError(o), Does.Contain("computed column"));
		c = o.Clone();
		c.Columns[2].Name = "NAME";
		Assert.That(c.GetError(o), Does.Contain("two columns"));
		c = o.Clone();
		c.PrimaryKey = ["price"];
		Assert.That(c.GetError(o), Does.Contain("NOT NULL"));
		c = o.Clone();
		c.Columns.RemoveAt(2);
		Assert.That(c.GetError(o), Does.Contain("CHECK constraint CK_" + t));
		c = o.Clone();
		c.Uniques[0].Clustered = true;
		Assert.That(c.GetError(o), Does.Contain("clustered"));
		c = o.Clone();
		c.Columns.Add(new SqlServerColumnDefinition("x", "int") { Computed = "1" });
		Assert.That(c.GetError(o), Does.Contain("no data type"));
		c = o.Clone();
		c.ForeignKeys[0].OnUpdate = "RESTRICT";
		Assert.That(c.GetError(o), Does.Contain("RESTRICT"));

		// another database
		string tt = _Prefix + "_tt";
		_Drops.Add("IF OBJECT_ID('tempdb.dbo." + tt + "') IS NOT NULL DROP TABLE tempdb.dbo." + tt);
		SqlServerTableDefinition other = SqlServerTableDefinition.CreateNew("tempdb", "dbo", tt);
		st = other.GetStatements(null);
		Assert.That(st[0], Is.EqualTo("USE tempdb"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, "tempdb", st);
		Assert.That((await SqlServerTableDefinition.LoadAsync(p.Catalog, "tempdb", "dbo", tt))!.Columns.Single().Name, Is.EqualTo("id"));

		Assert.That((await SqlServerTableDefinition.LoadAsync(p.Catalog, "msdb", "dbo", "sysjobs"))!.ReadOnlyReason, Does.Contain("SQL Server"));
		Assert.That(await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", _Prefix + "_none"), Is.Null);
	}


	/// <summary>Tests the table definition of a system-versioned table: the period columns are fixed, other columns can be
	///          changed, the history table is read-only.</summary>
	[Test]
	public async Task Definition_TemporalTable()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_tv", h = _Prefix + "_tvh";
		_Drops.InsertRange(0, ["IF OBJECT_ID('" + t + "') IS NOT NULL ALTER TABLE " + t + " SET (SYSTEM_VERSIONING = OFF)", "DROP TABLE IF EXISTS " + t, "DROP TABLE IF EXISTS " + h]);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (id int NOT NULL PRIMARY KEY, a int NULL, vf datetime2 GENERATED ALWAYS AS ROW START NOT NULL, " +
								"vt datetime2 GENERATED ALWAYS AS ROW END NOT NULL, PERIOD FOR SYSTEM_TIME (vf, vt)) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = dbo." + h + "))");

		SqlServerTableDefinition o = (await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", t))!;
		Assert.That(o.IsSystemVersioned, Is.True);
		Assert.That(o.Columns.Select(m => m.IsFixed), Is.EqualTo(new[] { false, false, true, true }));
		Assert.That(o.GetStatements(o), Is.Empty);
		SqlServerTableDefinition c = o.Clone();
		c.Columns.RemoveAt(2);
		Assert.That(c.GetError(o), Does.Contain("vf"));
		c = o.Clone();
		c.Columns[1].DataType = "bigint";
		c.Columns.Add(new SqlServerColumnDefinition("b", "int"));
		Assert.That(c.GetError(o), Is.Null);
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		o = (await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", t))!;
		Assert.That(o.Columns.Select(m => m.Name + " " + m.DataType), Is.EqualTo(new[] { "id int", "a bigint", "vf datetime2", "vt datetime2", "b int" }));

		Assert.That((await SqlServerTableDefinition.LoadAsync(p.Catalog, null, "dbo", h))!.ReadOnlyReason, Does.Contain("history"));
	}


	/// <summary>Tests the definition of logins: creating with defaults, server roles and a user, changing the name, the password
	///          options, the roles and the user, removing the user, and the errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Login()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string l = _Prefix + "_lg", password = "Rq#" + Guid.NewGuid().ToString("N");
		string db = (string) _Rows(await _ExecuteAsync(ip, "SELECT DB_NAME()"))[0][0]!;
		_Drops.Add("DROP USER IF EXISTS " + l + "u");
		_Drops.Add("DROP USER IF EXISTS " + l + "u2");
		_Drops.Add("IF SUSER_ID('" + l + "') IS NOT NULL DROP LOGIN " + l);
		_Drops.Add("IF SUSER_ID('" + l + "2') IS NOT NULL DROP LOGIN " + l + "2");

		SqlServerLoginDefinition d = (await SqlServerLoginDefinition.LoadAsync(p.Catalog, null))!;
		Assert.Multiple(() =>
		{
			Assert.That(d.AvailableServerRoles, Does.Contain("sysadmin").And.Contain("dbcreator").And.Not.Contain("public"));
			Assert.That(d.Databases, Does.Contain(db).And.Contain("master").And.Not.Contain("tempdb"));
			Assert.That(d.Languages, Does.Contain("Deutsch").And.Contain("us_english"));
		});

		d.Name = l;
		d.CheckPolicy = false;
		Assert.That(d.GetError(null), Does.Contain("password"));
		d.Password = password;
		d.CheckExpiration = true;
		Assert.That(d.GetError(null), Does.Contain("expire"));
		d.CheckExpiration = false;
		d.MustChange = true;
		Assert.That(d.GetError(null), Does.Contain("policy"));
		d.MustChange = false;
		d.DefaultDatabase = db;
		d.DefaultLanguage = "Deutsch";
		d.IsEnabled = false;
		d.ServerRoles.Add("dbcreator");
		d.Mappings.Add(new SqlServerUserMapping(db, l + "u", "dbo"));
		Assert.That(d.GetError(null), Is.Null);
		IReadOnlyList<string> st = d.GetStatements(null);
		Assert.That(st, Is.EqualTo(new[] { "CREATE LOGIN " + l + " WITH PASSWORD = N'" + password + "', DEFAULT_DATABASE = " + db + ", DEFAULT_LANGUAGE = Deutsch, " +
										   "CHECK_EXPIRATION = OFF, CHECK_POLICY = OFF",
										   "ALTER LOGIN " + l + " DISABLE",
										   "ALTER SERVER ROLE dbcreator ADD MEMBER " + l,
										   "EXEC " + db + ".sys.sp_executesql N'CREATE USER " + l + "u FOR LOGIN " + l + " WITH DEFAULT_SCHEMA = dbo'" }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);

		SqlServerLoginDefinition o = (await SqlServerLoginDefinition.LoadAsync(p.Catalog, l))!;
		Assert.Multiple(() =>
		{
			Assert.That((o.Type, o.IsEnabled, o.CheckPolicy, o.CheckExpiration, o.MustChange, o.IsLocked, o.IsCurrentLogin),
						Is.EqualTo((SqlServerLoginDefinition.SQL, false, false, false, false, false, false)));
			Assert.That((o.DefaultDatabase, o.DefaultLanguage, o.Password, o.ReadOnlyReason), Is.EqualTo((db, "Deutsch", (string?) null, (string?) null)));
			Assert.That(o.ServerRoles, Is.EqualTo(new[] { "dbcreator" }));
			Assert.That(o.Mappings, Is.EqualTo(new[] { new SqlServerUserMapping(db, l + "u", "dbo") }));
			Assert.That(o.GetStatements(o), Is.Empty);
		});

		SqlServerLoginDefinition c = o.Clone();
		c.Name = l + "2";
		c.IsEnabled = true;
		c.CheckPolicy = c.CheckExpiration = true;
		c.MustChange = true;
		Assert.That(c.GetError(o), Does.Contain("new password"));
		c.Password = password + "a";
		c.ServerRoles = ["securityadmin"];
		c.Mappings = [new SqlServerUserMapping(db, l + "u2", null)];
		Assert.That(c.GetError(o), Is.Null);
		st = c.GetStatements(o);
		Assert.That(st, Is.EqualTo(new[] { "ALTER LOGIN " + l + " WITH NAME = " + l + "2",
										   "ALTER LOGIN " + l + "2 WITH CHECK_EXPIRATION = ON, CHECK_POLICY = ON",
										   "ALTER LOGIN " + l + "2 WITH PASSWORD = N'" + password + "a' MUST_CHANGE",
										   "ALTER LOGIN " + l + "2 ENABLE",
										   "ALTER SERVER ROLE dbcreator DROP MEMBER " + l + "2",
										   "ALTER SERVER ROLE securityadmin ADD MEMBER " + l + "2",
										   "EXEC " + db + ".sys.sp_executesql N'ALTER USER " + l + "u WITH NAME = " + l + "u2'" }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		Assert.That(await SqlServerLoginDefinition.LoadAsync(p.Catalog, l), Is.Null);

		o = (await SqlServerLoginDefinition.LoadAsync(p.Catalog, l + "2"))!;
		Assert.Multiple(() =>
		{
			Assert.That((o.IsEnabled, o.CheckPolicy, o.CheckExpiration, o.MustChange), Is.EqualTo((true, true, true, true)));
			Assert.That(o.ServerRoles, Is.EqualTo(new[] { "securityadmin" }));
			Assert.That(o.Mappings, Is.EqualTo(new[] { new SqlServerUserMapping(db, l + "u2", "dbo") }));
		});

		c = o.Clone();
		c.Mappings.Clear();
		c.CheckPolicy = false;
		Assert.That(c.GetError(o), Does.Contain("policy"));
		c.CheckPolicy = true;
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("EXEC " + db + ".sys.sp_executesql N'DROP USER " + l + "u2'"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That((await SqlServerLoginDefinition.LoadAsync(p.Catalog, l + "2"))!.Mappings, Is.Empty);

		c.Type = SqlServerLoginDefinition.WINDOWS;
		Assert.That(c.GetError(o), Does.Contain("type"));
		SqlServerLoginDefinition w = new("Rqoon", SqlServerLoginDefinition.WINDOWS) { DefaultDatabase = "master" };
		Assert.That(w.GetError(null), Does.Contain("DOMAIN"));
		w.Name = "RQOON\\Test";
		Assert.That(w.GetError(null), Is.Null);
		Assert.That(w.GetStatements(null).Single(), Is.EqualTo("CREATE LOGIN [RQOON\\Test] FROM WINDOWS WITH DEFAULT_DATABASE = master"));

		SqlServerLoginDefinition sa = (await SqlServerLoginDefinition.LoadAsync(p.Catalog, "sa"))!;
		Assert.That((sa.IsCurrentLogin, sa.ReadOnlyReason), Is.EqualTo((true, (string?) null)));
		c = sa.Clone();
		c.IsEnabled = false;
		Assert.That(c.GetError(sa), Does.Contain("connection"));
		Assert.That((await SqlServerLoginDefinition.LoadAsync(p.Catalog, "##MS_PolicyEventProcessingLogin##"))!.ReadOnlyReason, Is.Not.Null);
		Assert.That((await SqlServerLoginDefinition.LoadAsync(p.Catalog, "##MS_AgentSigningCertificate##"))!.ReadOnlyReason, Is.Not.Null);
		Assert.That(await SqlServerLoginDefinition.LoadAsync(p.Catalog, _Prefix + "_missing"), Is.Null);
	}


	/// <summary>Tests the definition of database users: users of a login and without login, renaming, the default schema, the
	///          roles, the users of SQL Server and the errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_User()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string u = _Prefix + "_us", l = _Prefix + "_ul", r = _Prefix + "_ur";
		_Drops.Add("DROP USER IF EXISTS " + u);
		_Drops.Add("DROP USER IF EXISTS " + u + "2");
		_Drops.Add("DROP USER IF EXISTS " + u + "n");
		_Drops.Add("DROP ROLE IF EXISTS " + r);
		_Drops.Add("IF SUSER_ID('" + l + "') IS NOT NULL DROP LOGIN " + l);
		await _ExecuteAsync(ip, "CREATE LOGIN " + l + " WITH PASSWORD = '" + "Rq#" + Guid.NewGuid().ToString("N") + "', CHECK_POLICY = OFF;\nCREATE ROLE " + r);

		SqlServerUserDefinition d = (await SqlServerUserDefinition.LoadAsync(p.Catalog, null, null))!;
		Assert.Multiple(() =>
		{
			Assert.That(d.AvailableRoles, Does.Contain("db_datareader").And.Contain(r).And.Not.Contain("public"));
			Assert.That(d.Logins, Does.Contain(l).And.Contain("sa").And.Not.Contain("##MS_PolicyEventProcessingLogin##"));
			Assert.That(d.Schemas, Does.Contain("dbo"));
		});

		d.Name = u;
		Assert.That(d.GetError(null), Does.Contain("login"));
		d.Login = _Prefix + "_missing";
		Assert.That(d.GetError(null), Does.Contain("login"));
		d.Login = l;
		d.DefaultSchema = "dbo";
		d.Roles = ["db_datareader", r];
		Assert.That(d.GetError(null), Is.Null);
		IReadOnlyList<string> st = d.GetStatements(null);
		Assert.That(st, Is.EqualTo(new[] { "CREATE USER " + u + " FOR LOGIN " + l + " WITH DEFAULT_SCHEMA = dbo", "ALTER ROLE db_datareader ADD MEMBER " + u, "ALTER ROLE " + r + " ADD MEMBER " + u }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);

		SqlServerUserDefinition o = (await SqlServerUserDefinition.LoadAsync(p.Catalog, null, u))!;
		Assert.Multiple(() =>
		{
			Assert.That((o.Type, o.Login, o.DefaultSchema, o.ReadOnlyReason), Is.EqualTo((SqlServerUserDefinition.LOGIN, l, "dbo", (string?) null)));
			Assert.That(o.Roles, Is.EqualTo(new[] { "db_datareader", r }));
			Assert.That(o.GetStatements(o), Is.Empty);
		});

		SqlServerUserDefinition c = o.Clone();
		c.Name = u + "2";
		c.DefaultSchema = "sys";
		c.Roles = [r];
		st = c.GetStatements(o);
		Assert.That(st, Is.EqualTo(new[] { "ALTER USER " + u + " WITH NAME = " + u + "2, DEFAULT_SCHEMA = sys", "ALTER ROLE db_datareader DROP MEMBER " + u + "2" }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		Assert.That(await SqlServerUserDefinition.LoadAsync(p.Catalog, null, u), Is.Null);
		o = (await SqlServerUserDefinition.LoadAsync(p.Catalog, null, u + "2"))!;
		Assert.That((o.DefaultSchema, o.Roles.Single()), Is.EqualTo(("sys", r)));

		SqlServerUserDefinition n = new(null, u + "n", SqlServerUserDefinition.WITHOUT_LOGIN);
		Assert.That(n.GetStatements(null).Single(), Is.EqualTo("CREATE USER " + u + "n WITHOUT LOGIN"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, n.GetStatements(null));
		n = (await SqlServerUserDefinition.LoadAsync(p.Catalog, null, u + "n"))!;
		Assert.That((n.Type, n.Login), Is.EqualTo((SqlServerUserDefinition.WITHOUT_LOGIN, (string?) null)));

		Assert.Multiple(() =>
		{
			c = o.Clone(); c.Type = SqlServerUserDefinition.WITHOUT_LOGIN; Assert.That(c.GetError(o), Does.Contain("type"));
			c = o.Clone(); c.DefaultSchema = _Prefix + "_missing"; Assert.That(c.GetError(o), Does.Contain("schema"));
			c = o.Clone(); c.Roles.Add(_Prefix + "_missing"); Assert.That(c.GetError(o), Does.Contain("role"));
			c = o.Clone(); c.Name = ""; Assert.That(c.GetError(o), Does.Contain("name"));
		});
		Assert.That((await SqlServerUserDefinition.LoadAsync(p.Catalog, null, "dbo"))!.ReadOnlyReason, Is.Not.Null);
		Assert.That((await SqlServerUserDefinition.LoadAsync(p.Catalog, null, "guest"))!.ReadOnlyReason, Is.Not.Null);
	}


	/// <summary>Tests the definition of database roles and server roles: creating with members, renaming, changing the owner and
	///          the members, fixed roles, <c>public</c> and the errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Role()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string r = _Prefix + "_ro", u = _Prefix + "_ru", s = _Prefix + "_sr", l = _Prefix + "_rl";
		_Drops.Add("DROP ROLE IF EXISTS " + r);
		_Drops.Add("DROP ROLE IF EXISTS " + r + "2");
		_Drops.Add("DROP USER IF EXISTS " + u);
		foreach(string i in new[] { s, s + "2" })
		{
			_Drops.Add("IF EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'" + i + "') BEGIN ALTER SERVER ROLE " + i + " DROP MEMBER " + l + "; DROP SERVER ROLE " + i + " END");
		}
		_Drops.Add("IF SUSER_ID('" + l + "') IS NOT NULL DROP LOGIN " + l);
		await _ExecuteAsync(ip, "CREATE USER " + u + " WITHOUT LOGIN;\nCREATE LOGIN " + l + " WITH PASSWORD = '" + "Rq#" + Guid.NewGuid().ToString("N") + "', CHECK_POLICY = OFF");

		SqlServerRoleDefinition d = (await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, null, false))!;
		Assert.Multiple(() =>
		{
			Assert.That(d.AvailableMembers, Does.Contain(u).And.Not.Contain("dbo").And.Not.Contain("db_owner").And.Not.Contain("public"));
			Assert.That(d.Owners, Does.Contain("dbo").And.Contain(u));
		});
		d.Name = r;
		d.Owner = "dbo";
		d.Members = [u];
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null), Is.EqualTo(new[] { "CREATE ROLE " + r + " AUTHORIZATION dbo", "ALTER ROLE " + r + " ADD MEMBER " + u }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, d.GetStatements(null));

		SqlServerRoleDefinition o = (await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, r, false))!;
		Assert.That((o.Owner, o.IsFixed, o.ReadOnlyReason, o.Members.Single()), Is.EqualTo(("dbo", false, (string?) null, u)));
		Assert.That(o.AvailableMembers, Does.Not.Contain(r));
		Assert.That(o.GetStatements(o), Is.Empty);
		SqlServerRoleDefinition c = o.Clone();
		c.Name = r + "2";
		c.Owner = u;
		c.Members.Clear();
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { "ALTER ROLE " + r + " WITH NAME = " + r + "2", "ALTER AUTHORIZATION ON ROLE::" + r + "2 TO " + u, "ALTER ROLE " + r + "2 DROP MEMBER " + u }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		o = (await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, r + "2", false))!;
		Assert.That((o.Owner, o.Members.Count), Is.EqualTo((u, 0)));
		Assert.Multiple(() =>
		{
			c = o.Clone(); c.Members.Add("dbo"); Assert.That(c.GetError(o), Does.Contain("member"));
			c = o.Clone(); c.Members.Add(r + "2"); Assert.That(c.GetError(o), Does.Contain("itself"));
			c = o.Clone(); c.Owner = null; Assert.That(c.GetError(o), Does.Contain("owner"));
		});

		SqlServerRoleDefinition f = (await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, "db_datareader", false))!;
		Assert.That((f.IsFixed, f.ReadOnlyReason), Is.EqualTo((true, (string?) null)));
		c = f.Clone();
		c.Name = "x";
		Assert.That(c.GetError(f), Does.Contain("renamed"));
		c = f.Clone();
		c.Members.Add(u);
		Assert.That(c.GetError(f), Is.Null);
		Assert.That(c.GetStatements(f).Single(), Is.EqualTo("ALTER ROLE db_datareader ADD MEMBER " + u));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(f));
		Assert.That((await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, "db_datareader", false))!.Members, Does.Contain(u));
		Assert.That((await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, "public", false))!.ReadOnlyReason, Is.Not.Null);

		d = (await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, null, true))!;
		Assert.That(d.AvailableMembers, Does.Contain(l).And.Contain("sa").And.Not.Contain("sysadmin").And.Not.Contain("public"));
		d.Name = s;
		d.Members = [l];
		Assert.That(d.GetStatements(null), Is.EqualTo(new[] { "CREATE SERVER ROLE " + s, "ALTER SERVER ROLE " + s + " ADD MEMBER " + l }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, d.GetStatements(null));
		o = (await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, s, true))!;
		Assert.That((o.IsServerRole, o.Owner, o.Members.Single(), o.IsFixed), Is.EqualTo((true, "sa", l, false)));
		c = o.Clone();
		c.Name = s + "2";
		c.Owner = l;
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { "ALTER SERVER ROLE " + s + " WITH NAME = " + s + "2", "ALTER AUTHORIZATION ON SERVER ROLE::" + s + "2 TO " + l }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That((await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, s + "2", true))!.Owner, Is.EqualTo(l));
		Assert.That((await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, "sysadmin", true))!.IsFixed, Is.True);
		Assert.That(await SqlServerRoleDefinition.LoadAsync(p.Catalog, null, s, true), Is.Null);
	}


	/// <summary>Tests the permissions on a table, a schema, the database and the server: granting, denying, revoking, the grant
	///          option and the errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_Permissions()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), u = _Prefix + "_pu", r = _Prefix + "_pr", l = _Prefix + "_pl";
		_Drops.Add("DROP USER IF EXISTS " + u);
		_Drops.Add("DROP ROLE IF EXISTS " + r);
		_Drops.Add("IF SUSER_ID('" + l + "') IS NOT NULL DROP LOGIN " + l);
		await _ExecuteAsync(ip, "CREATE USER " + u + " WITHOUT LOGIN;\nCREATE ROLE " + r + ";\nCREATE LOGIN " + l + " WITH PASSWORD = '" + "Rq#" + Guid.NewGuid().ToString("N") + "', CHECK_POLICY = OFF");

		SqlServerPermissionSet table = new(null, SqlServerPermissionSet.OBJECT, "dbo", t, CatalogKind.Table);
		Assert.That(table.Securable, Is.EqualTo("OBJECT::dbo." + t));
		SqlServerPermissionSet o = (await SqlServerPermissionSet.LoadAsync(p.Catalog, table))!;
		Assert.Multiple(() =>
		{
			Assert.That(o.Permissions, Is.Empty);
			Assert.That(o.Principals, Does.Contain(u).And.Contain(r).And.Contain("public").And.Not.Contain("dbo").And.Not.Contain("db_owner"));
			Assert.That(o.AvailablePermissions, Does.Contain("SELECT").And.Not.Contain("EXECUTE"));
		});

		SqlServerPermissionSet c = o.Clone();
		c.Permissions = [new(u, "SELECT", SqlServerPermission.GRANT), new(r, "UPDATE", SqlServerPermission.GRANT_WITH_GRANT_OPTION), new(u, "DELETE", SqlServerPermission.DENY)];
		Assert.That(c.GetError(), Is.Null);
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { "GRANT SELECT ON OBJECT::dbo." + t + " TO " + u, "GRANT UPDATE ON OBJECT::dbo." + t + " TO " + r + " WITH GRANT OPTION",
														   "DENY DELETE ON OBJECT::dbo." + t + " TO " + u }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		o = (await SqlServerPermissionSet.LoadAsync(p.Catalog, table))!;
		Assert.That(o.Permissions, Is.EquivalentTo(c.Permissions));

		c = o.Clone();
		c.Permissions = [new(r, "UPDATE", SqlServerPermission.GRANT)];
		Assert.That(c.GetStatements(o), Is.EquivalentTo(new[] { "REVOKE DELETE ON OBJECT::dbo." + t + " FROM " + u, "REVOKE SELECT ON OBJECT::dbo." + t + " FROM " + u,
																"REVOKE GRANT OPTION FOR UPDATE ON OBJECT::dbo." + t + " FROM " + r + " CASCADE" }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		o = (await SqlServerPermissionSet.LoadAsync(p.Catalog, table))!;
		Assert.That(o.Permissions, Is.EqualTo(c.Permissions));
		Assert.Multiple(() =>
		{
			c = o.Clone(); c.Permissions.Add(new(u, "EXECUTE", SqlServerPermission.GRANT)); Assert.That(c.GetError(), Does.Contain("EXECUTE"));
			c = o.Clone(); c.Permissions.Add(new(r, "update", SqlServerPermission.DENY)); Assert.That(c.GetError(), Does.Contain("more than once"));
			c = o.Clone(); c.Permissions.Add(new("", "SELECT", SqlServerPermission.GRANT)); Assert.That(c.GetError(), Does.Contain("user or role"));
		});

		SqlServerPermissionSet schema = new(null, SqlServerPermissionSet.SCHEMA, "dbo", null, CatalogKind.Schema);
		o = (await SqlServerPermissionSet.LoadAsync(p.Catalog, schema))!;
		c = o.Clone();
		c.Permissions.Add(new(u, "CREATE SEQUENCE", SqlServerPermission.GRANT));
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("GRANT CREATE SEQUENCE ON SCHEMA::dbo TO " + u));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That((await SqlServerPermissionSet.LoadAsync(p.Catalog, schema))!.Permissions, Does.Contain(new SqlServerPermission(u, "CREATE SEQUENCE", SqlServerPermission.GRANT)));

		SqlServerPermissionSet database = new(null, SqlServerPermissionSet.DATABASE, null, null, CatalogKind.Database);
		o = (await SqlServerPermissionSet.LoadAsync(p.Catalog, database))!;
		Assert.That(o.Permissions, Does.Contain(new SqlServerPermission(u, "CONNECT", SqlServerPermission.GRANT)));
		c = o.Clone();
		c.Permissions.Add(new(r, "CREATE TABLE", SqlServerPermission.GRANT));
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("GRANT CREATE TABLE TO " + r));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, c.GetStatements(o));
		Assert.That((await SqlServerPermissionSet.LoadAsync(p.Catalog, database))!.Permissions, Does.Contain(new SqlServerPermission(r, "CREATE TABLE", SqlServerPermission.GRANT)));

		SqlServerPermissionSet server = new(null, SqlServerPermissionSet.SERVER, null, null, CatalogKind.Server);
		o = (await SqlServerPermissionSet.LoadAsync(p.Catalog, server))!;
		Assert.That(o.Principals, Does.Contain(l).And.Contain("public").And.Not.Contain("sa").And.Not.Contain("sysadmin"));
		Assert.That(o.Permissions, Does.Contain(new SqlServerPermission(l, "CONNECT SQL", SqlServerPermission.GRANT)));
		c = o.Clone();
		c.Permissions.Add(new(l, "VIEW SERVER STATE", SqlServerPermission.DENY));
		Assert.That(c.GetStatements(o), Is.EqualTo(new[] { "USE master", "DENY VIEW SERVER STATE TO " + l }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, c.Database, c.GetStatements(o));
		Assert.That((await SqlServerPermissionSet.LoadAsync(p.Catalog, server))!.Permissions, Does.Contain(new SqlServerPermission(l, "VIEW SERVER STATE", SqlServerPermission.DENY)));

		Assert.That(await SqlServerPermissionSet.LoadAsync(p.Catalog, new SqlServerPermissionSet(null, SqlServerPermissionSet.OBJECT, "dbo", _Prefix + "_missing", CatalogKind.Table)), Is.Null);
		Assert.That(new SqlServerPermissionSet(null, SqlServerPermissionSet.OBJECT, "dbo", "f", CatalogKind.Function, "FN").AvailablePermissions, Does.Contain("EXECUTE").And.Not.Contain("SELECT"));
		Assert.That(new SqlServerPermissionSet(null, SqlServerPermissionSet.OBJECT, "dbo", "f", CatalogKind.Function, "IF").AvailablePermissions, Does.Contain("SELECT").And.Not.Contain("EXECUTE"));
	}


	/// <summary>Tests the grant wizard: the objects of a schema, granting with grant option, revoking only the grant option, denying,
	///          revoking and the errors.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Definition_GrantWizard()
	{
		SqlServerProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = await _CreateTableAsync(ip), v = _Prefix + "_gv", f = _Prefix + "_gf", q = _Prefix + "_gq", u = _Prefix + "_gu", r = _Prefix + "_gr";
		_Drops.Add("DROP VIEW IF EXISTS " + v);
		_Drops.Add("DROP PROCEDURE IF EXISTS " + q);
		_Drops.Add("DROP FUNCTION IF EXISTS " + f);
		_Drops.Add("DROP USER IF EXISTS " + u);
		_Drops.Add("DROP ROLE IF EXISTS " + r);
		await _ExecuteAsync(ip, "CREATE USER " + u + " WITHOUT LOGIN;\nCREATE ROLE " + r);
		await _ExecuteAsync(ip, "CREATE VIEW " + v + " AS SELECT id FROM " + t);
		await _ExecuteAsync(ip, "CREATE PROCEDURE " + q + " AS SELECT 1");
		await _ExecuteAsync(ip, "CREATE FUNCTION " + f + "() RETURNS TABLE AS RETURN SELECT 1 AS a");

		SqlServerGrantWizard w = await SqlServerGrantWizard.LoadAsync(p.Catalog, null, "dbo");
		List<SqlServerGrantObject> objects = w.Objects.Where(m => m.Name.StartsWith(_Prefix, StringComparison.Ordinal)).ToList();
		Assert.That(objects.Select(m => (m.ObjectType, m.Name)), Is.EqualTo(new[] { (SqlServerGrantWizard.TABLE, v), (SqlServerGrantWizard.TABLE, t),
																					(SqlServerGrantWizard.TABLE_FUNCTION, f), (SqlServerGrantWizard.ROUTINE, q) }));
		Assert.That(objects[0].Kind, Is.EqualTo(CatalogKind.View));
		Assert.That(w.Principals, Does.Contain(u).And.Contain(r).And.Contain("public").And.Not.Contain("dbo"));

		Dictionary<string, IReadOnlyCollection<string>> permissions = new() { [SqlServerGrantWizard.TABLE] = ["SELECT", "INSERT"], [SqlServerGrantWizard.ROUTINE] = ["EXECUTE"] };
		Assert.Multiple(() =>
		{
			Assert.That(w.GetError([], [u], permissions, SqlServerGrantWizard.GRANT, false), Does.Contain("object"));
			Assert.That(w.GetError(objects, [], permissions, SqlServerGrantWizard.GRANT, false), Does.Contain("user or role"));
			Assert.That(w.GetError(objects.Skip(2).Take(1), [u], permissions, SqlServerGrantWizard.GRANT, false), Does.Contain("permission"));
			Assert.That(w.GetError(objects, [u], new Dictionary<string, IReadOnlyCollection<string>>() { [SqlServerGrantWizard.ROUTINE] = ["SELECT"] }, SqlServerGrantWizard.GRANT, false),
						Does.Contain("SELECT"));
			Assert.That(w.GetError(objects, [u, r], permissions, SqlServerGrantWizard.GRANT, true), Is.Null);
		});

		IReadOnlyList<string> st = w.GetStatements(objects, [u, r], permissions, SqlServerGrantWizard.GRANT, true);
		Assert.That(st, Is.EqualTo(new[] { "GRANT SELECT, INSERT ON OBJECT::dbo." + v + " TO " + u + ", " + r + " WITH GRANT OPTION",
										   "GRANT SELECT, INSERT ON OBJECT::dbo." + t + " TO " + u + ", " + r + " WITH GRANT OPTION",
										   "GRANT EXECUTE ON OBJECT::dbo." + q + " TO " + u + ", " + r + " WITH GRANT OPTION" }));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		SqlServerPermissionSet table = new(null, SqlServerPermissionSet.OBJECT, "dbo", t, CatalogKind.Table);
		Assert.That((await SqlServerPermissionSet.LoadAsync(p.Catalog, table))!.Permissions.Select(m => m.State).Distinct(), Is.EqualTo(new[] { SqlServerPermission.GRANT_WITH_GRANT_OPTION }));

		st = w.GetStatements(objects.Where(m => m.Name == t), [u], new Dictionary<string, IReadOnlyCollection<string>>() { [SqlServerGrantWizard.TABLE] = ["INSERT"] }, SqlServerGrantWizard.REVOKE, true);
		Assert.That(st.Single(), Is.EqualTo("REVOKE GRANT OPTION FOR INSERT ON OBJECT::dbo." + t + " FROM " + u + " CASCADE"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		st = w.GetStatements(objects.Where(m => m.Name == t), [r], new Dictionary<string, IReadOnlyCollection<string>>() { [SqlServerGrantWizard.TABLE] = ["SELECT"] }, SqlServerGrantWizard.DENY, false);
		Assert.That(st.Single(), Is.EqualTo("DENY SELECT ON OBJECT::dbo." + t + " TO " + r + " CASCADE"));
		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, st);
		List<SqlServerPermission> list = (await SqlServerPermissionSet.LoadAsync(p.Catalog, table))!.Permissions;
		Assert.That(list, Does.Contain(new SqlServerPermission(u, "INSERT", SqlServerPermission.GRANT)).And.Contain(new SqlServerPermission(r, "SELECT", SqlServerPermission.DENY)));

		await SqlServerDefinitions.ExecuteAsync(p.Catalog, null, w.GetStatements(objects, [u, r], permissions, SqlServerGrantWizard.REVOKE, false));
		Assert.That((await SqlServerPermissionSet.LoadAsync(p.Catalog, table))!.Permissions, Is.Empty);
	}
}
