namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the transaction log of the interpreter: changes, commit and rollback, savepoints, statements that
///          are not recorded and closing the connection.</summary>
[TestFixture]
public class SqlTransactionLogTests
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


	/// <summary>Creates the test database with a table.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await _Provider.OpenAsync();
		_Interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);

		SqlRun run = await _RunAsync("CREATE TABLE t (id INTEGER PRIMARY KEY, name TEXT); INSERT INTO t (name) VALUES ('a'), ('b');");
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


	/// <summary>Describes the entries of the log in a compact form, for example <c>1:OPEN</c>, <c>SP x:OPEN</c> or
	///          <c>END COMMITTED</c>.</summary>
	/// <returns>Returns the descriptions.</returns>
	private string[] _Describe()
	{
		return _Interpreter.TransactionLog.Entries.Select(m => m.Kind switch
		{
			SqlTransactionLogEntryKind.CHANGE => $"{m.Number}:{m.State}",
			SqlTransactionLogEntryKind.SAVEPOINT => $"SP {m.Savepoint}:{m.State}{(m.Released ? " released" : string.Empty)}",
			_ => $"END {m.End}"
		}).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that nothing is recorded in auto-commit mode, and that changes in a transaction are recorded with their
	///          rows and bind variables until the transaction is committed.</summary>
	[Test]
	public async Task Log_Commit()
	{
		SqlTransactionLog log = _Interpreter.TransactionLog;
		int changed = 0;
		log.Changed += (sender, e) => changed++;
		Assert.That(log.Entries, Is.Empty);

		_Interpreter.BindVariables.Set(SqlBindVariable.Parse("n", SqlBindType.TEXT, "c"));
		Assert.That((await _RunAsync("BEGIN; INSERT INTO t (name) VALUES (:n); SELECT * FROM t; UPDATE t SET name = 'x'; PRAGMA table_info(t); /help")).ErrorCount, Is.Zero);
		Assert.That(_Describe(), Is.EqualTo(new[] { "1:OPEN", "2:OPEN" }));
		Assert.That(log.OpenCount, Is.EqualTo(2));
		Assert.That(log.Entries[0].RowsAffected, Is.EqualTo(1));
		Assert.That(log.Entries[0].BindValues.Select(m => m.Name), Is.EqualTo(new[] { "n" }));
		Assert.That(log.Entries[1].RowsAffected, Is.EqualTo(3));
		Assert.That(log.Entries[1].Statement?.Text, Does.StartWith("UPDATE"));

		Assert.That((await _RunAsync("INSERT INTO t (id) VALUES (1);")).ErrorCount, Is.EqualTo(1));
		Assert.That(log.OpenCount, Is.EqualTo(2));

		Assert.That((await _RunAsync("COMMIT;")).ErrorCount, Is.Zero);
		Assert.That(_Describe(), Is.EqualTo(new[] { "1:COMMITTED", "2:COMMITTED", "END COMMITTED" }));
		Assert.That(log.OpenCount, Is.Zero);
		Assert.That(changed, Is.EqualTo(3));

		Assert.That((await _RunAsync("DELETE FROM t WHERE id = 1;")).ErrorCount, Is.Zero);
		Assert.That(log.Entries, Has.Count.EqualTo(3));

		_Interpreter.TransactionMode = SqlTransactionMode.MANUAL;
		Assert.That((await _RunAsync("SELECT 1;")).ErrorCount, Is.Zero);
		await _Provider.CommitAsync();
		Assert.That(log.Entries, Has.Count.EqualTo(3));

		Assert.That((await _RunAsync("CREATE TABLE u (a INTEGER); DROP TABLE u;")).ErrorCount, Is.Zero);
		Assert.That(log.Entries[3].RowsAffected, Is.Null);
		await _Provider.RollbackAsync();
		Assert.That(_Describe().Skip(3), Is.EqualTo(new[] { "3:ROLLED_BACK", "4:ROLLED_BACK", "END ROLLED_BACK" }));

		log.Clear();
		Assert.That(log.Entries, Is.Empty);
	}


	/// <summary>Tests savepoints: rolling back to a savepoint undoes the changes and savepoints after it, releasing keeps the
	///          changes; a savepoint without a transaction is an error.</summary>
	[Test]
	public async Task Log_Savepoints()
	{
		SqlRun run = await _RunAsync("SAVEPOINT a;");
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(_Provider.Transaction, Is.Null);
		Assert.That(_Interpreter.TransactionLog.Entries, Is.Empty);

		run = await _RunAsync("BEGIN; INSERT INTO t (name) VALUES ('c'); SAVEPOINT a; INSERT INTO t (name) VALUES ('d'); SAVEPOINT \"B\"; " +
							  "DELETE FROM t; ROLLBACK TO b;");
		Assert.That(run.ErrorCount, Is.Zero);
		Assert.That(_Describe(), Is.EqualTo(new[] { "1:OPEN", "SP a:OPEN", "2:OPEN", "SP B:OPEN", "3:UNDONE" }));
		Assert.That(_Interpreter.TransactionLog.OpenCount, Is.EqualTo(2));

		run = await _RunAsync("ROLLBACK TO SAVEPOINT a; INSERT INTO t (name) VALUES ('e'); RELEASE a; ROLLBACK TO nothing;");
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(_Describe(), Is.EqualTo(new[] { "1:OPEN", "SP a:OPEN released", "2:UNDONE", "SP B:UNDONE", "3:UNDONE", "4:OPEN" }));

		run = await _RunAsync("COMMIT;");
		Assert.That(run.ErrorCount, Is.Zero);
		Assert.That(_Describe(), Is.EqualTo(new[] { "1:COMMITTED", "SP a:COMMITTED released", "2:UNDONE", "SP B:UNDONE", "3:UNDONE", "4:COMMITTED", "END COMMITTED" }));

		run = await _RunAsync("SELECT name FROM t ORDER BY id;");
		Assert.That(run.Tables[0].Rows.Select(m => m[0]), Is.EqualTo(new object?[] { "a", "b", "c", "e" }));
	}


	/// <summary>Tests that closing the connection ends the transaction as rolled back, and that the log can be passed on to
	///          another interpreter.</summary>
	[Test]
	public async Task Log_ConnectionClosed()
	{
		SqlTransactionLog log = _Interpreter.TransactionLog;
		Assert.That((await _RunAsync("BEGIN; DELETE FROM t;")).ErrorCount, Is.Zero);

		await _Provider.CloseAsync();
		Assert.That(_Describe(), Is.EqualTo(new[] { "1:ROLLED_BACK", "END CONNECTION_CLOSED" }));

		await _Provider.OpenAsync();
		ISqlInterpreter other = _Provider.Descriptor.CreateInterpreter(_Provider);
		other.TransactionLog = log;
		other.TransactionMode = SqlTransactionMode.MANUAL;
		SqlRun run = new("DELETE FROM t;");
		await run.CollectAsync(other.ExecuteAsync("DELETE FROM t;"));
		Assert.That(log.Entries.Select(m => m.Number), Is.EqualTo(new[] { 1, 0, 2 }));
		Assert.That(log.OpenCount, Is.EqualTo(1));

		Assert.That(() => other.TransactionLog = null!, Throws.ArgumentNullException);
		Assert.That(SqliteLanguage.Instance.DdlCommitsTransaction, Is.False);
	}
}
