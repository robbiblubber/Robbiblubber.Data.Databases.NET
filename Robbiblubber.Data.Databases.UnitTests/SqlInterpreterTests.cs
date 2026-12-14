namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class tests <see cref="SqlInterpreter"/> with an SQLite database in memory.</summary>
[TestFixture]
public class SqlInterpreterTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private TestProvider _Provider = null!;

	/// <summary>Interpreter.</summary>
	private ISqlInterpreter _Interpreter = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
	}


	/// <summary>Opens the provider and creates a test table.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Provider = new();
		await _Provider.OpenAsync();
		_Interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);

		await _RunAsync("CREATE TABLE t (id INTEGER PRIMARY KEY, name TEXT, value REAL)");
	}


	/// <summary>Closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		await _Provider.DisposeAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and collects its results.</summary>
	/// <param name="script">Script.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the run.</returns>
	private async Task<SqlRun> _RunAsync(string script, SqlExecutionOptions? options = null)
	{
		SqlRun rval = new(script);

		await rval.CollectAsync(_Interpreter.ExecuteAsync(script, options));
		return rval;
	}


	/// <summary>Counts the rows of the test table.</summary>
	/// <returns>Returns the number of rows.</returns>
	private async Task<long> _CountAsync()
	{
		SqlRun run = await _RunAsync("SELECT COUNT(*) FROM t");
		return (long) run.Tables[0].Rows[0][0]!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the results of a query.</summary>
	[Test]
	public async Task Query_ReturnsTable()
	{
		await _RunAsync("INSERT INTO t (name, value) VALUES ('a', 1.5), ('b', NULL)");
		SqlRun run = await _RunAsync("SELECT id, name, value FROM t ORDER BY id");

		Assert.That(run.Results.Select(m => m.GetType()), Is.EqualTo(new[] { typeof(SqlStatementStarted), typeof(SqlTable), typeof(SqlStatementFinished) }));

		SqlTable table = run.Tables[0];
		Assert.That(table.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "value" }));
		Assert.That(table.Columns[2].Ordinal, Is.EqualTo(2));
		Assert.That(table.Rows, Has.Count.EqualTo(2));
		Assert.That(table.Rows[0][1], Is.EqualTo("a"));
		Assert.That(table.Rows[1][2], Is.Null);
		Assert.That(table.HasMoreRows, Is.False);
		Assert.That(((SqlStatementFinished) run.Results[2]).Succeeded, Is.True);
	}


	/// <summary>Tests the number of affected rows and the executed event.</summary>
	[Test]
	public async Task Dml_ReturnsRowsAffected()
	{
		List<SqlExecutedEventArgs> executed = new();
		_Interpreter.Executed += (_, e) => executed.Add(e);

		SqlRun run = await _RunAsync("INSERT INTO t (name) VALUES ('a'), ('b'); UPDATE t SET value = 1");
		SqlRowsAffected[] counts = run.Results.OfType<SqlRowsAffected>().ToArray();

		Assert.That(counts.Select(m => m.Count), Is.EqualTo(new[] { 2, 2 }));
		Assert.That(counts[0].Statement!.Verb, Is.EqualTo("INSERT"));
		Assert.That(executed.Select(m => m.RowCount), Is.EqualTo(new long?[] { 2, 2 }));
		Assert.That(executed.All(m => m.Succeeded), Is.True);
		Assert.That(run.ErrorCount, Is.EqualTo(0));
	}


	/// <summary>Tests that successful DDL statements change the catalog, other and failed statements do not.</summary>
	[Test]
	public async Task ChangesCatalog_Ddl()
	{
		List<SqlExecutedEventArgs> executed = new();
		_Interpreter.Executed += (_, e) => executed.Add(e);

		SqlRun run = await _RunAsync("CREATE TABLE u (id INTEGER); INSERT INTO u VALUES (1); SELECT * FROM u; DROP TABLE nope",
									 new SqlExecutionOptions() { StopOnError = false });

		Assert.That(executed.Select(m => m.ChangesCatalog), Is.EqualTo(new[] { true, false, false, false }));
		Assert.That(run.Results.OfType<SqlStatementFinished>().Select(m => m.ChangesCatalog), Is.EqualTo(new[] { true, false, false, false }));
	}


	/// <summary>Tests that the execution stops at the first error.</summary>
	[Test]
	public async Task Error_StopsExecution()
	{
		List<SqlExecutedEventArgs> executed = new();
		_Interpreter.Executed += (_, e) => executed.Add(e);

		SqlRun run = await _RunAsync("SELECT * FROM missing; INSERT INTO t (name) VALUES ('a')");

		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(run.Results.OfType<SqlStatementFinished>().Single().Succeeded, Is.False);
		Assert.That(executed, Has.Count.EqualTo(1));
		Assert.That(executed[0].Error, Is.Not.Null);
		Assert.That(await _CountAsync(), Is.EqualTo(0));
	}


	/// <summary>Tests that the execution continues after errors if requested.</summary>
	[Test]
	public async Task Error_ContinuesIfRequested()
	{
		SqlRun run = await _RunAsync("SELECT * FROM missing; INSERT INTO t (name) VALUES ('a')", new SqlExecutionOptions() { StopOnError = false });

		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(run.Results.OfType<SqlStatementFinished>().Select(m => m.Succeeded), Is.EqualTo(new[] { false, true }));
		Assert.That(await _CountAsync(), Is.EqualTo(1));
	}


	/// <summary>Tests the maximum number of rows.</summary>
	[Test]
	public async Task MaxRows_LimitsRows()
	{
		await _RunAsync("INSERT INTO t (name) VALUES ('a'), ('b'), ('c'), ('d'), ('e')");

		SqlTable limited = (await _RunAsync("SELECT * FROM t", new SqlExecutionOptions() { MaxRows = 2 })).Tables[0];
		SqlTable exact = (await _RunAsync("SELECT * FROM t", new SqlExecutionOptions() { MaxRows = 5 })).Tables[0];

		Assert.That(limited.Rows, Has.Count.EqualTo(2));
		Assert.That(limited.HasMoreRows, Is.True);
		Assert.That(exact.Rows, Has.Count.EqualTo(5));
		Assert.That(exact.HasMoreRows, Is.False);
	}


	/// <summary>Tests manual transactions.</summary>
	[Test]
	public async Task ManualMode_CommitAndRollback()
	{
		List<DbTransactionChange> changes = new();
		_Provider.TransactionChanged += (_, e) => changes.Add(e.Change);

		_Interpreter.TransactionMode = SqlTransactionMode.MANUAL;
		Assert.That(_Provider.Transaction, Is.Null);

		await _RunAsync("INSERT INTO t (name) VALUES ('a')");
		Assert.That(_Provider.Transaction, Is.Not.Null);
		Assert.Throws<InvalidOperationException>(() => _Interpreter.TransactionMode = SqlTransactionMode.AUTO_COMMIT);

		await _RunAsync("ROLLBACK");
		Assert.That(_Provider.Transaction, Is.Null);
		Assert.That(await _CountAsync(), Is.EqualTo(0));

		await _RunAsync("INSERT INTO t (name) VALUES ('a'); COMMIT");
		Assert.That(_Provider.Transaction, Is.Null);

		_Interpreter.TransactionMode = SqlTransactionMode.AUTO_COMMIT;
		Assert.That(await _CountAsync(), Is.EqualTo(1));

		Assert.That(changes, Is.EqualTo(new[] { DbTransactionChange.BEGUN, DbTransactionChange.ROLLED_BACK,
												DbTransactionChange.BEGUN, DbTransactionChange.COMMITTED }));
	}


	/// <summary>Tests explicit transactions in auto-commit mode.</summary>
	[Test]
	public async Task AutoCommit_ExplicitTransaction()
	{
		await _RunAsync("BEGIN; INSERT INTO t (name) VALUES ('a')");
		Assert.That(_Provider.Transaction, Is.Not.Null);

		await _RunAsync("ROLLBACK");
		Assert.That(_Provider.Transaction, Is.Null);
		Assert.That(await _CountAsync(), Is.EqualTo(0));

		SqlRun run = await _RunAsync("COMMIT");
		Assert.That(run.ErrorCount, Is.EqualTo(1));
	}


	/// <summary>Tests the client command <c>/transactions</c>.</summary>
	[Test]
	public async Task ClientCommand_Transactions()
	{
		SqlRun run = await _RunAsync("/transactions on\nINSERT INTO t (name) VALUES ('a');\n/transactions off");

		Assert.That(_Interpreter.TransactionMode, Is.EqualTo(SqlTransactionMode.MANUAL));
		Assert.That(run.Results.OfType<SqlMessage>().Count(), Is.EqualTo(1));
		Assert.That(run.ErrorCount, Is.EqualTo(1));

		run = await _RunAsync("COMMIT;\n/transactions OFF\n/transactions");
		Assert.That(run.ErrorCount, Is.EqualTo(0));
		Assert.That(_Interpreter.TransactionMode, Is.EqualTo(SqlTransactionMode.AUTO_COMMIT));
		Assert.That(run.Results.OfType<SqlMessage>().Count(), Is.EqualTo(2));

		run = await _RunAsync("/transactions maybe");
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(run.Results.OfType<SqlError>().Single().Exception, Is.InstanceOf<ArgumentException>());
	}


	/// <summary>Tests the client command <c>/help</c> and unknown commands.</summary>
	[Test]
	public async Task ClientCommand_HelpAndUnknown()
	{
		SqlRun run = await _RunAsync("/help");
		string text = run.Results.OfType<SqlMessage>().Single().Text;

		Assert.That(text, Does.Contain("/transactions [on|off]"));
		Assert.That(text, Does.Contain("/help"));

		run = await _RunAsync("/nonsense 1 2");
		Assert.That(run.ErrorCount, Is.EqualTo(1));
	}


	/// <summary>Tests that executing requires an open provider and only one script at a time.</summary>
	[Test]
	public async Task Execute_RequiresOpenAndIdle()
	{
		await using(IAsyncEnumerator<SqlResult> e = _Interpreter.ExecuteAsync("SELECT 1").GetAsyncEnumerator())
		{
			Assert.That(await e.MoveNextAsync(), Is.True);
			Assert.That(_Interpreter.IsBusy, Is.True);
			Assert.Throws<InvalidOperationException>(() => _Interpreter.ExecuteAsync("SELECT 2"));
			Assert.Throws<InvalidOperationException>(() => _Interpreter.TransactionMode = SqlTransactionMode.MANUAL);
		}
		Assert.That(_Interpreter.IsBusy, Is.False);

		await _Provider.CloseAsync();
		Assert.Throws<InvalidOperationException>(() => _Interpreter.ExecuteAsync("SELECT 1"));
	}


	/// <summary>Tests that skipped rows do not block the next statement.</summary>
	[Test]
	public async Task SkippedRows_DoNotBlock()
	{
		await _RunAsync("INSERT INTO t (name) VALUES ('a'), ('b')");
		List<SqlResult> results = new();

		await foreach(SqlResult i in _Interpreter.ExecuteAsync("SELECT * FROM t; DELETE FROM t")) { results.Add(i); }

		Assert.That(results.OfType<SqlRowsAffected>().Single().Count, Is.EqualTo(2));
	}


	/// <summary>Tests cancelling a run.</summary>
	[Test]
	public async Task Cancel_EndsRun()
	{
		using CancellationTokenSource cts = new();
		cts.Cancel();

		SqlRun run = new("SELECT 1");
		await run.CollectAsync(_Interpreter.ExecuteAsync("SELECT 1", null, cts.Token), cts.Token);

		Assert.That(run.IsCancelled, Is.True);
		Assert.That(run.IsCompleted, Is.True);
		Assert.That(_Interpreter.IsBusy, Is.False);
	}
}
