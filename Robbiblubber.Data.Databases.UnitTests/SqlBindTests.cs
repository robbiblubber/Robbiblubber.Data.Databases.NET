namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests bind variables: values, references, binding and the client commands <c>/set</c> and
///          <c>/unset</c>.</summary>
[TestFixture]
public class SqlBindTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider.</summary>
	private SqliteProvider _Provider = null!;

	/// <summary>Interpreter.</summary>
	private ISqlInterpreter _Interpreter = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the test database.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await _Provider.OpenAsync();
		_Interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);

		SqlRun run = await _RunAsync("CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT, email TEXT); " +
									 "INSERT INTO customer (name, email) VALUES ('Alice', 'alice@example.org'), ('Bob', NULL)");
		Assert.That(run.ErrorCount, Is.Zero);
	}


	/// <summary>Closes the provider and deletes the temporary directory.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		await _Provider.DisposeAsync();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private async Task<SqlRun> _RunAsync(string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(_Interpreter.ExecuteAsync(script, new SqlExecutionOptions() { StopOnError = false }));
		return rval;
	}


	/// <summary>Gets the errors of a run.</summary>
	/// <param name="run">Run.</param>
	/// <returns>Returns the error messages.</returns>
	private static string[] _Errors(SqlRun run)
	{
		return run.Results.OfType<SqlError>().Select(m => m.Message).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that "Auto" recognizes NULL, numbers, quoted text, blobs and plain text.</summary>
	[Test]
	public void Parse_Auto()
	{
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "null").Value, Is.Null);
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, " 42 ").Value, Is.EqualTo(42L));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "-1.5e2").Value, Is.EqualTo(-150.0));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "'007'").Value, Is.EqualTo("007"));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "'it''s'").Value, Is.EqualTo("it's"));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "X'0aFF'").Value, Is.EqualTo(new byte[] { 0x0A, 0xFF }));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "Alice").Value, Is.EqualTo("Alice"));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "1st").Value, Is.EqualTo("1st"));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.AUTO, "").Value, Is.EqualTo(string.Empty));
	}


	/// <summary>Tests explicit types and invalid values.</summary>
	[Test]
	public void Parse_Typed()
	{
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.TEXT, "42").Value, Is.EqualTo("42"));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.INTEGER, "42").Value, Is.EqualTo(42L));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.REAL, "42").Value, Is.EqualTo(42.0));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.BLOB, "01 02").Value, Is.EqualTo(new byte[] { 1, 2 }));
		Assert.That(SqlBindVariable.Parse("a", SqlBindType.NULL, "x").Value, Is.Null);

		Assert.Throws<FormatException>(() => SqlBindVariable.Parse("a", SqlBindType.INTEGER, "4.2"));
		Assert.Throws<FormatException>(() => SqlBindVariable.Parse("a", SqlBindType.BLOB, "XYZ"));
		Assert.Throws<ArgumentException>(() => SqlBindVariable.Parse("1a", SqlBindType.AUTO, "1"));
		Assert.Throws<ArgumentException>(() => SqlBindVariable.Parse(":a", SqlBindType.AUTO, "1"));
	}


	/// <summary>Tests that values read from a query get their type.</summary>
	[Test]
	public void FromValue_Types()
	{
		Assert.That(SqlBindVariable.FromValue("a", DBNull.Value).Type, Is.EqualTo(SqlBindType.NULL));
		Assert.That(SqlBindVariable.FromValue("a", 5).Value, Is.EqualTo(5L));
		Assert.That(SqlBindVariable.FromValue("a", 5).Type, Is.EqualTo(SqlBindType.INTEGER));
		Assert.That(SqlBindVariable.FromValue("a", 1.5f).Value, Is.EqualTo(1.5));
		Assert.That(SqlBindVariable.FromValue("a", "x").Type, Is.EqualTo(SqlBindType.TEXT));
		Assert.That(SqlBindVariable.FromValue("a", new byte[] { 0xAB }).Text, Is.EqualTo("AB"));
	}


	/// <summary>Tests the variable set: names ignoring case, removing and the changed event.</summary>
	[Test]
	public void Variables_SetRemove()
	{
		SqlBindVariables v = new();
		int changed = 0;
		v.Changed += (s, e) => changed++;

		v.Set(SqlBindVariable.Parse("Id", SqlBindType.AUTO, "1"), SqlBindVariable.Parse("name", SqlBindType.AUTO, "x"));
		v.Set(SqlBindVariable.Parse("ID", SqlBindType.AUTO, "2"));

		Assert.That(v.Count, Is.EqualTo(2));
		Assert.That(v["id"]?.Value, Is.EqualTo(2L));
		Assert.That(v["id"]?.Name, Is.EqualTo("ID"));
		Assert.That(v.ToList().Select(m => m.Name), Is.EqualTo(new[] { "ID", "name" }));
		Assert.That(v.Remove("NAME", "missing"), Is.EqualTo(1));
		Assert.That(v.Remove("missing"), Is.Zero);
		v.Clear();
		Assert.That(v.Count, Is.Zero);
		Assert.That(changed, Is.EqualTo(4));
	}


	/// <summary>Tests that references are found with the selected prefixes only, not in literals or comments.</summary>
	[Test]
	public void References_Prefixes()
	{
		ISqlLanguage language = _Provider.Descriptor.Language;
		const string SQL = "SELECT :a, @b, $c, ?, ?1, ':x', \"@y\" /* :z */ FROM t WHERE x = :a -- @w";

		Assert.That(language.BindPrefixes, Is.EqualTo(":@$"));
		Assert.That(language.GetBindReferences(SQL, ":@$").Select(m => m.Text), Is.EqualTo(new[] { ":a", "@b", "$c", ":a" }));
		Assert.That(language.GetBindReferences(SQL, ":").Select(m => m.Name), Is.EqualTo(new[] { "a", "a" }));

		SqlBindVariables v = new() { Prefixes = ":?" };
		Assert.That(v.GetPrefixes(language), Is.EqualTo(":"));
		v.Prefixes = null;
		Assert.That(v.GetPrefixes(language), Is.EqualTo(":@$"));
	}


	/// <summary>Tests binding with different prefixes and types.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Execute_Binds()
	{
		_Interpreter.BindVariables.Set(SqlBindVariable.Parse("id", SqlBindType.AUTO, "1"), SqlBindVariable.Parse("t", SqlBindType.TEXT, "007"),
									   SqlBindVariable.Parse("r", SqlBindType.AUTO, "1.5"), SqlBindVariable.Parse("b", SqlBindType.BLOB, "00FF"),
									   SqlBindVariable.Parse("n", SqlBindType.AUTO, "NULL"));

		SqlRun run = await _RunAsync("SELECT name FROM customer WHERE id = :id AND id = @ID AND id = $Id; " +
									 "SELECT typeof(:id), typeof(:t), typeof(:r), typeof(:b), typeof(:n), :t");

		Assert.That(_Errors(run), Is.Empty);
		Assert.That(run.Tables[0].Rows.Single()[0], Is.EqualTo("Alice"));
		Assert.That(run.Tables[1].Rows[0], Is.EqualTo(new object?[] { "integer", "text", "real", "blob", "null", "007" }));

		SqlStatementStarted[] started = run.Results.OfType<SqlStatementStarted>().ToArray();
		Assert.That(started[0].BindValues.Select(m => m.Name), Is.EqualTo(new[] { "id" }));
		Assert.That(started[1].BindValues.Select(m => m.Name), Is.EqualTo(new[] { "id", "t", "r", "b", "n" }));
	}


	/// <summary>Tests that nothing is executed when variables are undefined.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Execute_Undefined()
	{
		const string SCRIPT = "DELETE FROM customer; SELECT :x, @y, :x";

		Assert.That(_Interpreter.GetUndefinedBindVariables(SCRIPT), Is.EqualTo(new[] { "x", "y" }));
		InvalidOperationException? ex = Assert.Throws<InvalidOperationException>(() => _Interpreter.ExecuteAsync(SCRIPT));
		Assert.That(ex!.Message, Does.Contain("x, y"));
		Assert.That(_Interpreter.IsBusy, Is.False);

		SqlRun run = await _RunAsync("SELECT COUNT(*) FROM customer");
		Assert.That(run.Tables[0].Rows[0][0], Is.EqualTo(2L));

		_Interpreter.BindVariables.Prefixes = ":";
		Assert.That(_Interpreter.GetUndefinedBindVariables(SCRIPT), Is.EqualTo(new[] { "x" }));
	}


	/// <summary>Tests that the check follows <c>/set</c> and <c>/unset</c> in the script.</summary>
	[Test]
	public void Undefined_FollowsScript()
	{
		const string SCRIPT = "SELECT :a;\n/set a = :b + 1\nSELECT :a, :c;\n/unset :a\nSELECT :a;\n/set (d, e) ?= SELECT 1, 2\nSELECT :d + :e";

		Assert.That(_Interpreter.GetUndefinedBindVariables(SCRIPT), Is.EqualTo(new[] { "a", "b", "c" }));
		_Interpreter.BindVariables.Set(SqlBindVariable.Parse("a", SqlBindType.AUTO, "1"));
		Assert.That(_Interpreter.GetUndefinedBindVariables(SCRIPT), Is.EqualTo(new[] { "b", "c", "a" }));
		Assert.That(_Interpreter.GetUndefinedBindVariables("/unset *\nSELECT :a"), Is.EqualTo(new[] { "a" }));

		Assert.That(_Interpreter.GetBindVariableNames(SCRIPT), Is.EqualTo(new[] { "a", "b", "c" }));
		Assert.That(_Interpreter.GetBindVariableNames("/set x = 1\nSELECT :x, :y;\n/unset x\nSELECT :x"), Is.EqualTo(new[] { "y", "x" }));
		Assert.That(_Interpreter.GetBindVariableNames("SELECT 1"), Is.Empty);
	}


	/// <summary>Tests <c>/set</c> with an expression and a query, values typed by the database.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Set_Expression()
	{
		SqlRun run = await _RunAsync("/set id = 1 + 1\n/set :name = SELECT name FROM customer WHERE id = :id\n/set x = 'it''s'\nSELECT :name, :id");

		Assert.That(_Errors(run), Is.Empty);
		Assert.That(run.Tables[0].Rows[0], Is.EqualTo(new object?[] { "Bob", 2L }));
		Assert.That(_Interpreter.BindVariables["id"]?.Type, Is.EqualTo(SqlBindType.INTEGER));
		Assert.That(_Interpreter.BindVariables["x"]?.Value, Is.EqualTo("it's"));

		string[] messages = run.Results.OfType<SqlMessage>().Select(m => m.Text).ToArray();
		Assert.That(messages, Is.EqualTo(new[] { "id = 2", "name = 'Bob'", "x = 'it''s'" }));
	}


	/// <summary>Tests <c>/set</c> with several variables.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Set_Tuple()
	{
		SqlRun run = await _RunAsync("/set (n, e) = SELECT name, email FROM customer WHERE name = 'Bob'");

		Assert.That(_Errors(run), Is.Empty);
		Assert.That(_Interpreter.BindVariables["n"]?.Value, Is.EqualTo("Bob"));
		Assert.That(_Interpreter.BindVariables["e"]?.Type, Is.EqualTo(SqlBindType.NULL));
		Assert.That(run.Results.OfType<SqlMessage>().Single().Text, Is.EqualTo("n = 'Bob'" + Environment.NewLine + "e = NULL"));
	}


	/// <summary>Tests the row rules of <c>=</c> and <c>?=</c>.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Set_Rows()
	{
		SqlRun run = await _RunAsync("/set a = SELECT id FROM customer WHERE id < 0\n/set b = SELECT id FROM customer ORDER BY id\n" +
									 "/set c ?= SELECT id FROM customer WHERE id < 0\n/set d ?= SELECT id FROM customer ORDER BY id DESC\n" +
									 "/set (f, g) = SELECT 1");

		Assert.That(_Errors(run), Has.Length.EqualTo(3));
		Assert.That(_Errors(run)[0], Does.Contain("no rows"));
		Assert.That(_Errors(run)[1], Does.Contain("more than one row"));
		Assert.That(_Errors(run)[2], Does.Contain("1 columns for 2 variables"));
		Assert.That(_Interpreter.BindVariables.Contains("a"), Is.False);
		Assert.That(_Interpreter.BindVariables.Contains("b"), Is.False);
		Assert.That(_Interpreter.BindVariables["c"]?.Type, Is.EqualTo(SqlBindType.NULL));
		Assert.That(_Interpreter.BindVariables["d"]?.Value, Is.EqualTo(2L));
	}


	/// <summary>Tests listing, invalid syntax and <c>/unset</c>.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Set_ListUnset()
	{
		SqlRun run = await _RunAsync("/set\n/set b = 2\n/set a = 'x'\n/set\n/unset a, :zz\n/set\n/set x\n/set (a, a) = SELECT 1, 2\n/unset\n/unset *\n/set");

		string[] messages = run.Results.OfType<SqlMessage>().Select(m => m.Text).ToArray();
		Assert.That(messages, Is.EqualTo(new[] { "No bind variables are set.", "b = 2", "a = 'x'", "a = 'x'" + Environment.NewLine + "b = 2",
												 "Bind variables removed: 1", "b = 2", "Bind variables removed: 1", "No bind variables are set." }));
		Assert.That(_Errors(run), Has.Length.EqualTo(3));
		Assert.That(_Errors(run)[0], Does.Contain("/set [name"));
		Assert.That(_Errors(run)[2], Does.Contain("/unset name"));
	}
}
