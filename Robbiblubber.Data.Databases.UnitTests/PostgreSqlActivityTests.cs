namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests the server activity of PostgreSQL (<see cref="PostgreSqlActivity"/>): sessions, locks, blocking,
///          cancelling queries and terminating sessions.</summary>
/// <remarks>The tests run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string. Each test works
///          in a schema of its own and opens sessions of its own (application name <c>rqoon_t_…</c>), which it closes again.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlActivityTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Connection string of the test server.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;

	/// <summary>Application name of the sessions of the test.</summary>
	private string _Application = string.Empty;

	/// <summary>Sessions of the test.</summary>
	private readonly List<NpgsqlConnection> _Sessions = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the PostgreSQL provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
	}


	/// <summary>Closes the sessions, drops the schema and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTestAsync()
	{
		foreach(NpgsqlConnection i in _Sessions)
		{
			try { await i.DisposeAsync(); } catch(Exception) {}
		}
		_Sessions.Clear();
		if(_Provider is null) { return; }

		try
		{
			await _ExecuteAsync(null, "DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
		}
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server with a new schema and a table, or ignores the test if no server is configured.</summary>
	/// <returns>Returns a task.</returns>
	private async Task _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		string id = Guid.NewGuid().ToString("N")[..10];
		_Schema = "rqoon_test_" + id;
		_Application = "rqoon_t_" + id;
		await _ExecuteAsync(null, "CREATE SCHEMA " + _Schema + "; CREATE TABLE " + _Schema + ".t (id int PRIMARY KEY, v text); INSERT INTO " + _Schema + ".t VALUES (1, 'a'), (2, 'b')");

		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		await _Provider.OpenAsync();
	}


	/// <summary>Opens a session of the test.</summary>
	/// <returns>Returns the connection and its process ID.</returns>
	private async Task<(NpgsqlConnection Connection, int Pid)> _SessionAsync()
	{
		NpgsqlConnection rval = new(_ConnectionString + ";Pooling=false;Application Name=" + _Application);
		await rval.OpenAsync();
		_Sessions.Add(rval);
		return (rval, rval.ProcessID);
	}


	/// <summary>Runs SQL on a session, or on a connection of its own.</summary>
	/// <param name="connection">Session, NULL for a connection of its own.</param>
	/// <param name="sql">SQL.</param>
	/// <returns>Returns a task.</returns>
	private async Task _ExecuteAsync(NpgsqlConnection? connection, string sql)
	{
		if(connection is null)
		{
			await using NpgsqlConnection own = new(_ConnectionString + ";Pooling=false");
			await own.OpenAsync();
			await using NpgsqlCommand c = new(sql, own);
			await c.ExecuteNonQueryAsync();
			return;
		}

		await using NpgsqlCommand cmd = new(sql, connection);
		await cmd.ExecuteNonQueryAsync();
	}


	/// <summary>Reads the activity until a condition is met.</summary>
	/// <param name="condition">Condition.</param>
	/// <param name="idle">Determines if idle sessions are read.</param>
	/// <returns>Returns the snapshot that meets the condition.</returns>
	private async Task<PostgreSqlActivity> _WaitForAsync(Func<PostgreSqlActivity, bool> condition, bool idle = true)
	{
		PostgreSqlActivity rval = await PostgreSqlActivity.LoadAsync(_Provider!.Catalog, idle);
		for(int i = 0; (i < 100) && (!condition(rval)); i++)
		{
			await Task.Delay(50);
			rval = await PostgreSqlActivity.LoadAsync(_Provider!.Catalog, idle);
		}
		Assert.That(condition(rval), Is.True, "The condition has not been met.");
		return rval;
	}


	/// <summary>Gets the sessions of the test.</summary>
	/// <param name="activity">Snapshot.</param>
	/// <returns>Returns the sessions.</returns>
	private IEnumerable<PostgreSqlSession> _Own(PostgreSqlActivity activity)
	{
		return activity.Sessions.Where(m => m.ApplicationName == _Application);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the sessions: states, options and the connection of the explorer, which is left out.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Sessions()
	{
		await _OpenAsync();
		(_, int idlePid) = await _SessionAsync();
		(NpgsqlConnection busy, int busyPid) = await _SessionAsync();
		await _ExecuteAsync(busy, "BEGIN; SELECT 1");

		PostgreSqlActivity activity = await _WaitForAsync(m => _Own(m).Count() == 2);
		PostgreSqlSession i = activity.GetSession(idlePid)!, b = activity.GetSession(busyPid)!;
		Assert.Multiple(() =>
		{
			Assert.That(i.State, Is.EqualTo("idle"));
			Assert.That(i.User, Is.Not.Empty);
			Assert.That(i.Database, Is.Not.Empty);
			Assert.That(i.IsCurrentDatabase, Is.True);
			Assert.That(i.IsClient, Is.True);
			Assert.That(i.BackendStart, Is.Not.Null);
			Assert.That(i.SessionDuration, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
			Assert.That(i.TransactionStart, Is.Null);
			Assert.That(i.Client, Is.Not.Empty);
			Assert.That(b.State, Is.EqualTo("idle in transaction"));
			Assert.That(b.IsIdleInTransaction, Is.True);
			Assert.That(b.TransactionStart, Is.Not.Null);
			Assert.That(b.TransactionDuration, Is.Not.Null);
			Assert.That(b.Query, Is.EqualTo("SELECT 1"));
			Assert.That(b.BlockedBy, Is.Empty);
			Assert.That(activity.Sessions.Select(m => m.Pid), Is.Ordered);
			Assert.That(activity.Sessions.All(m => m.IsClient), Is.True);
		});

		int own = Convert.ToInt32(await ((PostgreSqlCatalog) _Provider!.Catalog)._ScalarAsync("SELECT pg_backend_pid()", default));
		Assert.That(activity.GetSession(own), Is.Null);

		PostgreSqlActivity active = await PostgreSqlActivity.LoadAsync(_Provider.Catalog, idle: false);
		Assert.That(active.GetSession(idlePid), Is.Null);
		Assert.That(active.GetSession(busyPid), Is.Not.Null);

		PostgreSqlActivity background = await PostgreSqlActivity.LoadAsync(_Provider.Catalog, background: true);
		Assert.That(background.Sessions.Any(m => !m.IsClient), Is.True);
		Assert.That((await PostgreSqlActivity.LoadAsync(_Provider.Catalog, currentDatabase: true)).Sessions.All(m => m.IsCurrentDatabase), Is.True);
	}


	/// <summary>Tests the locks and blocking, and cancelling the blocked query.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Locks_Blocking()
	{
		await _OpenAsync();
		(NpgsqlConnection holder, int holderPid) = await _SessionAsync();
		(NpgsqlConnection waiter, int waiterPid) = await _SessionAsync();
		(NpgsqlConnection third, int thirdPid) = await _SessionAsync();

		await _ExecuteAsync(holder, "BEGIN; UPDATE " + _Schema + ".t SET v = 'x' WHERE id = 1; SELECT pg_advisory_lock(4711)");
		Task blocked = _ExecuteAsync(waiter, "BEGIN; LOCK TABLE " + _Schema + ".t IN SHARE MODE");
		await _WaitForAsync(m => m.GetSession(waiterPid)?.BlockedBy.Count > 0);
		Task chained = _ExecuteAsync(third, "UPDATE " + _Schema + ".t SET v = 'y' WHERE id = 2");

		PostgreSqlActivity activity = await _WaitForAsync(m => (m.GetSession(waiterPid)?.BlockedBy.Count > 0) && (m.GetSession(thirdPid)?.BlockedBy.Count > 0));
		PostgreSqlSession w = activity.GetSession(waiterPid)!, t = activity.GetSession(thirdPid)!;
		Assert.Multiple(() =>
		{
			Assert.That(w.BlockedBy, Is.EqualTo(new[] { holderPid }));
			Assert.That(w.State, Is.EqualTo("active"));
			Assert.That(w.WaitEventType, Is.EqualTo("Lock"));
			Assert.That(w.Wait, Does.StartWith("Lock: "));
			Assert.That(t.BlockedBy, Does.Contain(waiterPid));
			Assert.That(activity.GetBlockingChain(thirdPid), Does.Contain(waiterPid).And.Contains(holderPid));
			Assert.That(activity.GetBlockingChain(holderPid), Is.Empty);
			Assert.That(activity.BlockedCount, Is.GreaterThanOrEqualTo(2));
			Assert.That(activity.ActiveCount, Is.GreaterThanOrEqualTo(2));
		});

		string table = _Schema + ".t";
		Assert.Multiple(() =>
		{
			Assert.That(activity.Locks.Any(m => (m.Pid == holderPid) && m.Granted && (m.LockType == "relation") && (m.Target == table) && (m.Mode == "RowExclusiveLock")), Is.True);
			Assert.That(activity.Locks.Any(m => (m.Pid == holderPid) && m.Granted && (m.LockType == "advisory") && (m.Target == "4711")), Is.True);
			Assert.That(activity.Locks.Any(m => (m.Pid == holderPid) && m.Granted && (m.LockType == "transactionid") && (m.Target.Length > 0)), Is.True);
			Assert.That(activity.Locks.Any(m => (m.Pid == waiterPid) && (!m.Granted) && (m.Relation == table) && (m.Mode == "ShareLock")), Is.True);
			Assert.That(activity.Locks.Where(m => m.LockType == "relation" && m.Relation is not null).All(m => m.Database is not null), Is.True);
			Assert.That(activity.GetSession(holderPid)!.LockCount, Is.EqualTo(activity.Locks.Count(m => m.Pid == holderPid)));
		});

		Assert.That(await PostgreSqlActivity.CancelQueryAsync(_Provider!.Catalog, waiterPid), Is.True);
		PostgresException? error = await Assert.ThrowsAsync<PostgresException>(async () => await blocked);
		Assert.That(error!.SqlState, Is.EqualTo("57014"));

		await _ExecuteAsync(holder, "ROLLBACK");
		await chained;
		await _ExecuteAsync(waiter, "ROLLBACK");
		activity = await _WaitForAsync(m => _Own(m).All(n => n.BlockedBy.Count == 0));
		Assert.That(activity.Locks.Any(m => m.Pid == holderPid && m.LockType == "relation" && m.Relation == table), Is.False);
	}


	/// <summary>Tests terminating a session and signalling a session that does not exist.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Terminate()
	{
		await _OpenAsync();
		(NpgsqlConnection victim, int pid) = await _SessionAsync();
		await _ExecuteAsync(victim, "BEGIN; UPDATE " + _Schema + ".t SET v = 'z' WHERE id = 1");

		Assert.That(await PostgreSqlActivity.TerminateAsync(_Provider!.Catalog, pid), Is.True);
		await _WaitForAsync(m => m.GetSession(pid) is null);
		await Assert.CatchAsync<Exception>(async () => await _ExecuteAsync(victim, "SELECT 1"));

		PostgreSqlCatalog cat = (PostgreSqlCatalog) _Provider.Catalog;
		Assert.That(Convert.ToString(await cat._ScalarAsync("SELECT v FROM " + _Schema + ".t WHERE id = 1", default)), Is.EqualTo("a"));
		Assert.That(await PostgreSqlActivity.CancelQueryAsync(_Provider.Catalog, pid), Is.False);
		Assert.That(await PostgreSqlActivity.TerminateAsync(_Provider.Catalog, pid), Is.False);
	}


	/// <summary>Tests that a provider whose session has been terminated becomes broken, and that it can be opened again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Terminate_ProviderBroken()
	{
		await _OpenAsync();
		PostgreSqlProvider other = new() { EnhancedConnectionString = _ConnectionString };
		try
		{
			await other.OpenAsync();
			List<DbProviderState> states = [];
			other.StateChanged += (s, e) => states.Add(e.NewState);

			int pid = ((Npgsql.NpgsqlConnection) other.Connection).ProcessID;
			Assert.That(await PostgreSqlActivity.TerminateAsync(_Provider!.Catalog, pid), Is.True);
			await _WaitForAsync(m => m.GetSession(pid) is null);
			Assert.That(other.State, Is.EqualTo(DbProviderState.OPEN), "The provider does not know before it uses the connection.");

			await using(System.Data.Common.DbCommand cmd = other.Connection.CreateCommand())
			{
				cmd.CommandText = "SELECT 1";
				await Assert.CatchAsync<Exception>(async () => await cmd.ExecuteScalarAsync());
			}
			Assert.That(other.State, Is.EqualTo(DbProviderState.BROKEN));
			Assert.That(states, Is.EqualTo(new[] { DbProviderState.BROKEN }));

			await other.CloseAsync();
			await other.OpenAsync();
			Assert.That(other.State, Is.EqualTo(DbProviderState.OPEN));
			await using System.Data.Common.DbCommand again = other.Connection.CreateCommand();
			again.CommandText = "SELECT 1";
			Assert.That(Convert.ToInt32(await again.ExecuteScalarAsync()), Is.EqualTo(1));
			Assert.That(states, Is.EqualTo(new[] { DbProviderState.BROKEN, DbProviderState.CLOSED, DbProviderState.OPENING, DbProviderState.OPEN }));
		}
		finally
		{
			await other.DisposeAsync();
		}
	}
}
