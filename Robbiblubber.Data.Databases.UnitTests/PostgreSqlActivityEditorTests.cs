namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Npgsql;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the window "Server Activity…" of PostgreSQL (<see cref="_ActivityWindow"/>) and its command.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection
///          string.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlActivityEditorTests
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

	/// <summary>Sessions of the test.</summary>
	private readonly List<NpgsqlConnection> _Sessions = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		CatalogCommands.Discover(typeof(PostgreSqlVisuals).Assembly);
	}


	/// <summary>Closes the sessions and the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		foreach(NpgsqlConnection i in _Sessions) { i.Dispose(); }
		_Sessions.Clear();
		if(_Provider is null) { return; }

		_Wait(_Provider.DisposeAsync().AsTask());
		_Provider = null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task and processes the messages meanwhile.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(20);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}
		task.GetAwaiter().GetResult();
		for(int i = 0; i < 3; i++) { Application.DoEvents(); }
	}


	/// <summary>Waits for a task and processes the messages meanwhile.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		_Wait((Task) task);
		return task.Result;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the database item.</returns>
	private ICatalogItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Provider = new() { EnhancedConnectionString = cs };
		_Wait(_Provider.OpenAsync());
		return _Provider.Catalog.Items[0];
	}


	/// <summary>Opens a session of the test.</summary>
	/// <param name="sql">SQL that is run in the session.</param>
	/// <returns>Returns the process ID.</returns>
	private int _Session(string sql)
	{
		NpgsqlConnection connection = new(_ConnectionString + ";Pooling=false;Application Name=rqoon_t_activity");
		connection.Open();
		_Sessions.Add(connection);
		using NpgsqlCommand cmd = new(sql, connection);
		cmd.ExecuteNonQuery();
		return connection.ProcessID;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the formatting of durations.</summary>
	[Test]
	public void FormatDuration()
	{
		Assert.Multiple(() =>
		{
			Assert.That(_ActivityWindow._FormatDuration(TimeSpan.FromSeconds(12.7)), Is.EqualTo("12 s"));
			Assert.That(_ActivityWindow._FormatDuration(TimeSpan.FromSeconds(185)), Is.EqualTo("3:05"));
			Assert.That(_ActivityWindow._FormatDuration(new TimeSpan(2, 3, 5)), Is.EqualTo("2:03:05"));
			Assert.That(_ActivityWindow._FormatDuration(new TimeSpan(5, 2, 3, 5)), Is.EqualTo("5 d 2:03:05"));
		});
	}


	/// <summary>Tests the command: it is offered on the database only; the database also has "Statistics…" and "Send
	///          Notification…".</summary>
	[Test]
	public void Command()
	{
		ICatalogItem database = _Open();
		Assert.That(CatalogCommands.GetCommands(database).Where(m => m.Kind == CatalogCommandKind.MONITOR).Select(m => m.Key), Is.EqualTo(new[] { "activity", "statistics", "notify" }));

		ICatalogItem schemas = _Wait(database.GetChildrenAsync().AsTask()).First();
		Assert.That(CatalogCommands.GetCommands(schemas).Any(m => m.Kind == CatalogCommandKind.MONITOR), Is.False);
	}


	/// <summary>Tests the window: sessions, locks, selection and cancelling a query.</summary>
	[Test]
	public void Window()
	{
		ICatalogItem database = _Open();
		int idle = _Session("SELECT 1");
		int holder = _Session("BEGIN; SELECT pg_advisory_xact_lock(4712)");

		using Form owner = new() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false };
		owner.Show();
		List<string> copied = [];
		CatalogCommandContext context = new(database, owner) { CopyToEditor = copied.Add };

		_ActivityWindow w = _ActivityWindow._Show(database, context);
		try
		{
			w._ShowMessages = false;
			Assert.That(_Wait(w._RefreshAsync()), Is.True);
			Assert.That(w._Snapshot, Is.Not.Null);
			Assert.That(w._Sessions.Rows.Count, Is.EqualTo(w._Snapshot!.Sessions.Count));
			Assert.That(w._Status, Does.Contain(w._Snapshot.Sessions.Count.ToString()));
			Assert.That(w._SelectSession(idle), Is.True);
			Assert.That(w._SelectedPid, Is.EqualTo(idle));

			Assert.That(_Wait(w._RefreshAsync()), Is.True);
			Assert.That(w._SelectedPid, Is.EqualTo(idle), "The selection is kept.");
			Assert.That(w._Locks.Rows.Cast<DataGridViewRow>().Any(m => (m.Tag as PostgreSqlLock) is { LockType: "advisory", Target: "4712" } l && (l.Pid == holder)), Is.True);

			Assert.That(w._SelectSession(holder), Is.True);
			Assert.That(_Wait(w._CancelQueryAsync()), Is.False, "The session has no active query.");
			Assert.That(w._SelectSession(holder), Is.True);
			Assert.That(_Wait(w._TerminateAsync()), Is.True);
			for(int i = 0; (i < 20) && (w._Snapshot!.GetSession(holder) is not null); i++) { _Wait(Task.Delay(100)); _Wait(w._RefreshAsync()); }
			Assert.That(w._Snapshot!.GetSession(holder), Is.Null);
		}
		finally
		{
			w.Close();
			w.Dispose();
		}
	}
}
