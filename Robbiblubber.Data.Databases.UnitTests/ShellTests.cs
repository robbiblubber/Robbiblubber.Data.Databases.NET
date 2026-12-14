namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.Shell;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the shell.</summary>
[TestFixture]
public class ShellTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Result output.</summary>
	private StringWriter _Output = null!;

	/// <summary>Error output.</summary>
	private StringWriter _Error = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
		DbProviders.Register(new TestSignInProviderDescriptor());
	}


	/// <summary>Creates a temporary directory and the outputs.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Output = new();
		_Error = new();
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Output.Dispose();
		_Error.Dispose();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options for a database in the temporary directory.</summary>
	/// <param name="args">Additional arguments.</param>
	/// <returns>Returns the options.</returns>
	private ShellOptions _Options(params string[] args)
	{
		return ShellOptions.Parse(["--provider", "sqlite", "--set", "File=" + Path.Combine(_Dir, "test.db"), "--set", "CreateIfMissing=true", "--no-history", .. args]);
	}


	/// <summary>Gets the options for an ad-hoc connection of <see cref="TestSignInProvider"/>.</summary>
	/// <param name="password">Password of the configuration.</param>
	/// <param name="user">User name of the configuration.</param>
	/// <param name="args">Additional arguments.</param>
	/// <returns>Returns the options.</returns>
	private static ShellOptions _SignInOptions(string password, string user = TestSignInProvider.USER, params string[] args)
	{
		return ShellOptions.Parse(["--provider", TestSignInProviderDescriptor.KEY, "--set", "User=" + user, "--set", "Password=" + password, "--no-history", .. args]);
	}


	/// <summary>Runs a session.</summary>
	/// <param name="input">Input.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the exit code.</returns>
	private Task<int> _RunAsync(IShellInput input, ShellOptions options)
	{
		return new ShellSession(input, _Output, _Error, null).RunAsync(options);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests parsing a connection file with a path.</summary>
	[Test]
	public void Options_ConnectionFile()
	{
		ShellOptions o = ShellOptions.Parse(["conn.rqoon", "Produktion/Haupt", "-c", "SELECT 1;", "--no-history", "--lang", "de"]);

		Assert.That(o.ConnectionFile, Is.EqualTo("conn.rqoon"));
		Assert.That(o.ConnectionPath, Is.EqualTo("Produktion/Haupt"));
		Assert.That(o.Command, Is.EqualTo("SELECT 1;"));
		Assert.That(o.UseHistory, Is.False);
		Assert.That(o.Language, Is.EqualTo("de"));
		Assert.That(o.ProviderKey, Is.Null);
	}


	/// <summary>Tests parsing a provider with settings.</summary>
	[Test]
	public void Options_Provider()
	{
		ShellOptions o = ShellOptions.Parse(["-p", "sqlite", "-s", "File=a=b.db", "--set", "ReadOnly=true", "-f", "script.sql"]);

		Assert.That(o.ProviderKey, Is.EqualTo("sqlite"));
		Assert.That(o.Settings, Is.EqualTo(new[] { ("File", "a=b.db"), ("ReadOnly", "true") }));
		Assert.That(o.ScriptFile, Is.EqualTo("script.sql"));
		Assert.That(o.UseHistory, Is.True);
	}


	/// <summary>Tests that invalid arguments are rejected.</summary>
	[Test]
	public void Options_Invalid()
	{
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["-s", "File=x"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["--init"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["-p", "sqlite"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["-p", "sqlite", "-s", "File"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["-p", "sqlite", "-s", "File=x", "conn.rqoon"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["conn.rqoon", "-c", "a", "-f", "b"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["conn.rqoon", "a", "b"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["conn.rqoon", "--bogus"]));
		Assert.Throws<ArgumentException>(() => ShellOptions.Parse(["conn.rqoon", "-c"]));

		Assert.That(ShellOptions.Parse(["--help"]).ShowHelp, Is.True);
	}


	/// <summary>Tests options without a connection, with an init file, and splitting a command line.</summary>
	[Test]
	public void Options_NoConnectionAndInit()
	{
		ShellOptions o = ShellOptions.Parse();
		Assert.That(o.HasConnection, Is.False);

		o = ShellOptions.Parse(["conn.rqoon", "--init", "bind.sql", "--delete-init"]);
		Assert.That(o.HasConnection, Is.True);
		Assert.That(o.InitFile, Is.EqualTo("bind.sql"));
		Assert.That(o.DeleteInitFile, Is.True);

		Assert.That(ShellOptions.SplitArguments("  \"C:\\My Files\\a.rqoon\"  Ordner/Haupt "), Is.EqualTo(new[] { "C:\\My Files\\a.rqoon", "Ordner/Haupt" }));
		Assert.That(ShellOptions.SplitArguments("--set \"Name=a \"\"b\"\"\" \"\""), Is.EqualTo(new[] { "--set", "Name=a \"b\"", "" }));
		Assert.That(ShellOptions.SplitArguments("   "), Is.Empty);
	}


	/// <summary>Tests that a semicolon in a string does not end the input.</summary>
	[Test]
	public void Collector_String()
	{
		StatementCollector c = new(SqliteLanguage.Instance);

		Assert.That(c.Add("SELECT 'a;"), Is.False);
		Assert.That(c.Add("b'"), Is.False);
		Assert.That(c.Add(";"), Is.True);
		Assert.That(c.Take(), Is.EqualTo("SELECT 'a;\nb'\n;"));
		Assert.That(c.IsEmpty, Is.True);
	}


	/// <summary>Tests that a semicolon in a trigger body does not end the input.</summary>
	[Test]
	public void Collector_Trigger()
	{
		StatementCollector c = new(SqliteLanguage.Instance);

		Assert.That(c.Add("CREATE TRIGGER trg AFTER INSERT ON t BEGIN"), Is.False);
		Assert.That(c.Add("  INSERT INTO log VALUES (1);"), Is.False);
		Assert.That(c.Add("END;"), Is.True);
	}


	/// <summary>Tests client commands, empty lines and comments.</summary>
	[Test]
	public void Collector_CommandsAndComments()
	{
		StatementCollector c = new(SqliteLanguage.Instance);

		Assert.That(c.Add("   "), Is.False);
		Assert.That(c.IsEmpty, Is.True);

		Assert.That(c.Add("  /help  "), Is.True);
		Assert.That(c.Take(), Is.EqualTo("/help"));

		Assert.That(c.Add("SELECT 1, 2"), Is.False);
		Assert.That(c.Add("  /help"), Is.False);
		Assert.That(c.Add(";"), Is.True);
		c.Clear();

		Assert.That(c.Add("/* open"), Is.False);
		Assert.That(c.Add("comment */"), Is.True);
		c.Clear();

		Assert.That(c.Add("-- only a comment"), Is.True);
		Assert.That(SqliteLanguage.Instance.Split(c.Take()), Is.Empty);
	}


	/// <summary>Tests running a script from a redirected input.</summary>
	[Test]
	public async Task Session_RunsInput()
	{
		TestShellInput input = new(false, "CREATE TABLE t (a INTEGER, b TEXT);", "INSERT INTO t VALUES (1, 'hallo;welt'),", "(2, 'zwei');", "SELECT a, b FROM t ORDER BY a;");

		Assert.That(await _RunAsync(input, _Options()), Is.Zero);
		Assert.That(_Output.ToString(), Does.Contain("hallo;welt").And.Contain("zwei"));
		Assert.That(_Error.ToString(), Is.Empty);
		Assert.That(input.Prompts, Has.All.Empty);
	}


	/// <summary>Tests that a failing statement returns 1.</summary>
	[Test]
	public async Task Session_ErrorReturnsOne()
	{
		Assert.That(await _RunAsync(new TestShellInput(false), _Options("-c", "SELECT * FROM missing;")), Is.EqualTo(1));
		Assert.That(_Output.ToString(), Does.Contain("missing"));
	}


	/// <summary>Tests that a failing connection returns 2.</summary>
	[Test]
	public async Task Session_ConnectionFailureReturnsTwo()
	{
		ShellOptions missing = ShellOptions.Parse(["-p", "sqlite", "-s", "File=" + Path.Combine(_Dir, "missing.db"), "-c", "SELECT 1;"]);
		ShellOptions unknown = ShellOptions.Parse(["-p", "nosuchprovider", "-s", "File=x", "-c", "SELECT 1;"]);

		Assert.That(await _RunAsync(new TestShellInput(false), missing), Is.EqualTo(2));
		Assert.That(await _RunAsync(new TestShellInput(false), unknown), Is.EqualTo(2));
		Assert.That(_Error.ToString(), Does.Contain("nosuchprovider"));
		Assert.That(File.Exists(Path.Combine(_Dir, "missing.db")), Is.False);
	}


	/// <summary>Tests the interactive loop with multi-line statements and transactions.</summary>
	[Test]
	public async Task Session_Interactive()
	{
		TestShellInput input = new(true, "CREATE TABLE t (a INTEGER);", "/transactions on", "INSERT INTO t", "VALUES (42);", "-- nothing", "ROLLBACK;",
								   "/transactions off", "INSERT INTO t VALUES (7);", "SELECT a FROM t;", "/exit", "SELECT 'not executed';");

		Assert.That(await _RunAsync(input, _Options()), Is.Zero);

		string output = _Output.ToString();
		Assert.That(output, Does.Contain("7").And.Not.Contain("42").And.Not.Contain("not executed"));

		Assert.That(input.Prompts, Does.Contain("sqlite> "));
		Assert.That(input.Prompts, Does.Contain("sqlite*1> "));
		Assert.That(input.Prompts, Does.Contain("     -> "));
		Assert.That(input.History, Does.Contain("INSERT INTO t\nVALUES (42);"));
		Assert.That(input.History, Does.Not.Contain("-- nothing"));
	}


	/// <summary>Tests an encrypted connection file with several connections.</summary>
	[Test]
	public async Task Session_ConnectionFile()
	{
		string path = Path.Combine(_Dir, "conn.rqoon");
		ConnectionFile file = ConnectionFile.Create(path);

		file.Root.Add(new SqliteProvider() { Name = "Eins", File = Path.Combine(_Dir, "eins.db"), CreateIfMissing = true });
		file.Root.AddFolder("Ordner").Add(new SqliteProvider() { Name = "Zwei", File = Path.Combine(_Dir, "zwei.db"), CreateIfMissing = true });
		file.SetSecret("geheim");
		await file.SaveAsync();

		TestShellInput input = new(true, "falsch", "geheim", "2", "CREATE TABLE zwei (a INTEGER);", "/exit");
		Assert.That(await _RunAsync(input, ShellOptions.Parse([path, "--no-history"])), Is.Zero);
		Assert.That(_Output.ToString(), Does.Contain("Ordner/Zwei"));
		Assert.That(input.Prompts, Does.Contain("Zwei> "));
		Assert.That(File.Exists(Path.Combine(_Dir, "zwei.db")), Is.True);
		Assert.That(File.Exists(Path.Combine(_Dir, "eins.db")), Is.False);

		Assert.That(await _RunAsync(new TestShellInput(false, "geheim"), ShellOptions.Parse([path, "Eins", "-c", "SELECT 1;", "--no-history"])), Is.Zero);
		Assert.That(await _RunAsync(new TestShellInput(false, "geheim"), ShellOptions.Parse([path, "-c", "SELECT 1;", "--no-history"])), Is.EqualTo(2));
	}


	/// <summary>Tests starting without a connection: only the shell commands work until <c>/connect</c> opens a connection; another
	///          <c>/connect</c> replaces it and keeps the bind variables and the transaction mode. Without an interactive input a
	///          connection is required.</summary>
	[Test]
	public async Task Session_Connect()
	{
		string a = Path.Combine(_Dir, "a.db");
		string b = Path.Combine(_Dir, "b b.db");

		TestShellInput input = new(true, "SELECT 1;", "/help", "/connect", "/connect --provider sqlite --set \"File=" + a + "\" --set CreateIfMissing=true;",
								   "CREATE TABLE ta (x INTEGER);", "/set v = 42", "/transactions on",
								   "/connect --provider sqlite --set \"File=" + b + "\" --set CreateIfMissing=true", "SELECT :v AS wert;", "/transactions", "/exit");
		ShellSession session = new(input, _Output, _Error, null);

		Assert.That(await session.RunAsync(ShellOptions.Parse("--no-history")), Is.EqualTo(1));
		Assert.That(input.Prompts[0], Is.EqualTo("rqsh> "));
		Assert.That(input.Prompts, Does.Contain("sqlite> "));
		Assert.That(_Error.ToString(), Does.Contain("/connect").And.Contain("--provider"));
		Assert.That(_Output.ToString(), Does.Contain("/connect <file> [<path>]").And.Contain("42").And.Contain("Manual"));
		Assert.That(File.Exists(a) && File.Exists(b), Is.True);
		Assert.That(session.Interpreter, Is.Null);
		Assert.That(session.BindVariables["v"]?.Value, Is.EqualTo(42L));

		Assert.That(await _RunAsync(new TestShellInput(false, "SELECT 1;"), ShellOptions.Parse("--no-history")), Is.EqualTo(2));
		Assert.That(await _RunAsync(new TestShellInput(true), ShellOptions.Parse("-c", "SELECT 1;")), Is.EqualTo(2));
	}


	/// <summary>Tests an init file: it is executed before the script and deleted on request.</summary>
	[Test]
	public async Task Session_Init()
	{
		string init = Path.Combine(_Dir, "init.sql");
		File.WriteAllText(init, "/set v = 'aus init'\n/transactions on\n");

		Assert.That(await _RunAsync(new TestShellInput(false), _Options("--init", init, "-c", "SELECT :v AS wert; /transactions")), Is.Zero);
		Assert.That(_Output.ToString(), Does.Contain("aus init").And.Contain("Manual"));
		Assert.That(File.Exists(init), Is.True);

		TestShellInput input = new(true, "SELECT :v AS wert;", "/exit");
		Assert.That(await _RunAsync(input, _Options("--init", init, "--delete-init")), Is.Zero);
		Assert.That(File.Exists(init), Is.False);

		Assert.That(await _RunAsync(new TestShellInput(false), _Options("--init", init, "-c", "SELECT 1;")), Is.EqualTo(1));
		Assert.That(_Error.ToString(), Does.Contain("init.sql"));
	}


	/// <summary>Tests that the settings of an ad-hoc connection survive the way rqoon passes them to the shell: every setting as
	///          <c>--set name=text</c>.</summary>
	[Test]
	public async Task Session_AdHocSettings()
	{
		string attached = Path.Combine(_Dir, "other.db");
		await using(SqliteProvider other = new() { File = attached, CreateIfMissing = true })
		{
			await other.OpenAsync();
		}

		SqliteProvider adHoc = new() { File = Path.Combine(_Dir, "adhoc db.db"), CreateIfMissing = true, ForeignKeys = false, Attachments = ["other=" + attached] };
		List<string> args = ["--provider", adHoc.Descriptor.Key, "--no-history", "-c", "PRAGMA foreign_keys; SELECT name FROM pragma_database_list ORDER BY seq;"];
		foreach(DbProviderSetting i in adHoc.Descriptor.Settings.Where(m => !m.IsSecret))
		{
			foreach(string j in i.GetInvariantTexts(adHoc)) { args.AddRange(["--set", i.Name + "=" + j]); }
		}
		Assert.That(args, Does.Contain("ForeignKeys=false").And.Contain("CreateIfMissing=true"));

		Assert.That(await _RunAsync(new TestShellInput(false), ShellOptions.Parse(args.ToArray())), Is.Zero, _Error.ToString());
		Assert.That(_Output.ToString(), Does.Contain("other"));
		Assert.That(File.Exists(adHoc.File), Is.True);
	}


	/// <summary>Tests <c>/run</c>: it executes a script file; without a file or with a file that cannot be read, it fails.</summary>
	[Test]
	public async Task Session_Run()
	{
		string script = Path.Combine(_Dir, "my script.sql");
		File.WriteAllText(script, "CREATE TABLE r (a INTEGER);\nINSERT INTO r VALUES (1), (2), (3);\n");

		TestShellInput input = new(true, "/run \"" + script + "\"", "SELECT count(*) AS anzahl FROM r;", "/run", "/run " + Path.Combine(_Dir, "missing.sql"), "/help", "/exit");
		Assert.That(await _RunAsync(input, _Options()), Is.EqualTo(1));

		Assert.That(_Output.ToString(), Does.Contain("3").And.Contain("/run <file>").And.Contain("/transactions log"));
		Assert.That(_Error.ToString(), Does.Contain("Usage: /run <file>").And.Contain("missing.sql"));
		Assert.That(input.History, Does.Contain("/run"));
	}


	/// <summary>Tests asking for undefined bind variables: interactively the value is asked for and stays; an empty input
	///          cancels. Without an interactive input, the statement fails.</summary>
	[Test]
	public async Task Session_AskBindVariables()
	{
		TestShellInput input = new(true, "SELECT :a + 1 AS r, :t AS t;", "41", "'Text'", "SELECT :a * 2 AS doppelt;", "SELECT :b;", "", "/set", "/exit");
		Assert.That(await _RunAsync(input, _Options()), Is.Zero);

		string output = _Output.ToString();
		Assert.That(output, Does.Contain("42").And.Contain("Text").And.Contain("82"));
		Assert.That(input.Prompts, Does.Contain("Value for :a: ").And.Contain("Value for :t: ").And.Contain("Value for :b: "));
		Assert.That(input.Prompts.Count(m => m == "Value for :a: "), Is.EqualTo(1));
		Assert.That(_Error.ToString(), Does.Contain("Not executed."));

		Assert.That(await _RunAsync(new TestShellInput(false), _Options("-c", "SELECT :x;")), Is.EqualTo(1));
	}


	/// <summary>Tests <c>/transactions log</c> and <c>/transactions clear</c>, and the number of changes in the prompt.</summary>
	[Test]
	public async Task Session_TransactionLog()
	{
		TestShellInput input = new(true, "CREATE TABLE t (a INTEGER);", "/transactions log", "/transactions on", "INSERT INTO t VALUES (1);", "UPDATE t SET a = a + :d;", "5",
								   "SAVEPOINT s;", "INSERT INTO t VALUES (3);", "ROLLBACK TO s;", "COMMIT;", "/transactions log", "/transactions clear", "/transactions log",
								   "/transactions", "/exit");
		Assert.That(await _RunAsync(input, _Options()), Is.Zero, _Error.ToString());

		Assert.That(input.Prompts, Does.Contain("sqlite*1> ").And.Contain("sqlite*2> ").And.Contain("sqlite*3> "));
		Assert.That(input.Prompts.IndexOf("sqlite*3> "), Is.LessThan(input.Prompts.LastIndexOf("sqlite*2> ")));

		string output = _Output.ToString();
		Assert.That(output, Does.Contain("The transaction log is empty."));
		Assert.That(output, Does.Contain("INSERT INTO t VALUES (1)").And.Contain("1 row affected").And.Contain("d = 5"));
		Assert.That(output, Does.Contain("-- Savepoint s --").And.Contain("(undone)").And.Contain("== Committed =="));
		Assert.That(output, Does.Contain("Closed transactions removed."));
		Assert.That(output.LastIndexOf("The transaction log is empty."), Is.GreaterThan(output.IndexOf("== Committed ==")));
		Assert.That(output, Does.Contain("Manual"));
	}


	/// <summary>Tests the question when the shell ends with changes: yes commits, no and the end of the input roll back; other
	///          answers ask again.</summary>
	[Test]
	public async Task Session_CommitOnExit()
	{
		Assert.That(await _RunAsync(new TestShellInput(false), _Options("-c", "CREATE TABLE c (a INTEGER);")), Is.Zero);

		TestShellInput input = new(true, "/transactions on", "INSERT INTO c VALUES (1);", "INSERT INTO c VALUES (2);", "/exit", "vielleicht", "y");
		Assert.That(await _RunAsync(input, _Options()), Is.Zero, _Error.ToString());
		Assert.That(input.Prompts.Count(m => m == "Commit 2 changes? [y/n] "), Is.EqualTo(2));
		Assert.That(_Output.ToString(), Does.Contain("Committed."));

		input = new(true, "/transactions on", "INSERT INTO c VALUES (3);", "/exit", "n");
		Assert.That(await _RunAsync(input, _Options()), Is.Zero, _Error.ToString());
		Assert.That(input.Prompts, Does.Contain("Commit 1 change? [y/n] "));
		Assert.That(_Output.ToString(), Does.Contain("Rolled back."));

		input = new(true, "/transactions on", "INSERT INTO c VALUES (4);");
		Assert.That(await _RunAsync(input, _Options()), Is.Zero, _Error.ToString());
		Assert.That(input.Prompts, Does.Contain("Commit 1 change? [y/n] "));

		input = new(true, "/transactions on", "SELECT * FROM c;", "/exit");
		Assert.That(await _RunAsync(input, _Options()), Is.Zero);
		Assert.That(input.Prompts.Any(m => m.StartsWith("Commit")), Is.False);

		_Output.GetStringBuilder().Clear();
		Assert.That(await _RunAsync(new TestShellInput(false), _Options("-c", "SELECT count(*) AS anzahl, sum(a) AS summe FROM c;")), Is.Zero);
		Assert.That(_Output.ToString(), Does.Contain(" 2 ").Or.Contain("2 "));
		Assert.That(_Output.ToString(), Does.Contain("3"));
		Assert.That(_Output.ToString(), Does.Not.Contain("10"));
	}


	/// <summary>Tests asking for the user name and the password when signing in fails: Enter keeps the user name, another user
	///          name can be entered, and the shell gives up after three attempts or at the end of the input.</summary>
	[Test]
	public async Task Session_SignIn()
	{
		ShellOptions options = _SignInOptions("wrong");
		TestShellInput input = new(true, "", "nope", " ", TestSignInProvider.PASSWORD, "SELECT 'drin' AS x;", "/exit");
		Assert.That(await _RunAsync(input, options), Is.Zero, _Error.ToString());
		Assert.That(input.Prompts.Count(m => m == "User [rqoon]: "), Is.EqualTo(2));
		Assert.That(input.Prompts.Count(m => m == "Password for rqoon: "), Is.EqualTo(2));
		Assert.That(_Error.ToString().Split("Sign-in failed: Wrong user name or password.").Length - 1, Is.EqualTo(2));
		Assert.That(_Output.ToString(), Does.Contain("drin"));

		_Error.GetStringBuilder().Clear();
		input = new(true, TestSignInProvider.USER, TestSignInProvider.PASSWORD, "/exit");
		Assert.That(await _RunAsync(input, _SignInOptions("wrong", "someone")), Is.Zero, _Error.ToString());
		Assert.That(input.Prompts, Does.Contain("User [someone]: ").And.Contain("Password for rqoon: "));

		input = new(true, "", "a", "", "b", "", "c", "/exit");
		Assert.That(await _RunAsync(input, options), Is.EqualTo(2));
		Assert.That(input.Prompts.Count(m => m.StartsWith("Password")), Is.EqualTo(3));
		Assert.That(_Error.ToString(), Does.Contain("Connection failed: Wrong user name or password."));

		input = new(true);
		Assert.That(await _RunAsync(input, options), Is.EqualTo(2));
		Assert.That(input.Prompts, Is.EqualTo(new[] { "User [rqoon]: " }));

		input = new(false, "", TestSignInProvider.PASSWORD);
		Assert.That(await _RunAsync(input, _SignInOptions("wrong", TestSignInProvider.USER, "-c", "SELECT 1;")), Is.EqualTo(2));
		Assert.That(input.Prompts, Is.Empty, "Without an interactive input, the shell does not ask.");
	}


	/// <summary>Tests that credentials entered for a connection of a connection file are used again by <c>/connect</c> to the same
	///          connection, and that the shell does not ask for providers without credentials.</summary>
	[Test]
	public async Task Session_SignInConnect()
	{
		string path = Path.Combine(_Dir, "signin.rqoon");
		ConnectionFile file = ConnectionFile.Create(path);
		file.Root.Add(new TestSignInProvider() { Name = "Login", User = TestSignInProvider.USER, Password = "wrong" });
		file.SetSecret("geheim");
		await file.SaveAsync();

		TestShellInput input = new(true, "geheim", "", TestSignInProvider.PASSWORD, "/connect " + path, "geheim", "SELECT 'zwei' AS x;", "/exit");
		Assert.That(await _RunAsync(input, ShellOptions.Parse([path, "--no-history"])), Is.Zero, _Error.ToString());
		Assert.That(input.Prompts, Does.Not.Contain("Password for Login: "), "With credentials, empty secret settings are not asked for before opening.");
		Assert.That(input.Prompts.Count(m => m == "User [rqoon]: "), Is.EqualTo(1));
		Assert.That(_Output.ToString(), Does.Contain("zwei"));

		input = new(true, "/exit");
		Assert.That(await _RunAsync(input, _Options()), Is.Zero, _Error.ToString());
		Assert.That(input.Prompts.Any(m => m.StartsWith("User") || m.StartsWith("Password")), Is.False);
	}


	/// <summary>Tests that the shell names the guest of an ODBC connection, as the client does.</summary>
	/// <remarks>Runs only if the environment variable <c>RQOON_TEST_ODBC_POSTGRESQL</c> holds an ODBC connection string of a
	///          PostgreSQL server.</remarks>
	[Test]
	public async Task Session_OdbcGuest()
	{
		string? cs = Environment.GetEnvironmentVariable("RQOON_TEST_ODBC_POSTGRESQL");
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set RQOON_TEST_ODBC_POSTGRESQL to the ODBC connection string of a PostgreSQL server."); }

		DbProviders.Register(new OdbcProviderDescriptor());
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		DbRecognizers.Register(new PostgreSqlRecognizer());

		string profiles = Path.Combine(_Dir, "odbc.profiles");
		_OdbcProfile._FileName = profiles;
		_OdbcProfile._Reset();

		TestShellInput input = new(true, "/exit");
		Assert.That(await _RunAsync(input, ShellOptions.Parse(["--provider", OdbcProviderDescriptor.KEY, "--set", "EnhancedConnectionString=" + cs, "--no-history"])), Is.Zero, _Error.ToString());
		Assert.That(_Output.ToString(), Does.Match(@"\(ODBC → PostgreSQL \d"));
	}
}
