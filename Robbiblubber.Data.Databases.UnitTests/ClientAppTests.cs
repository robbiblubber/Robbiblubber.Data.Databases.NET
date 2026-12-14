namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Client;
using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.History;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class contains tests for the application rqoon: command line options and SQL windows.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class ClientAppTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Temporary database file.</summary>
	private string _File = null!;

	/// <summary>Connection the windows are opened for.</summary>
	private SqliteProvider _Connection = null!;

	/// <summary>Recent list file of the windows.</summary>
	private static readonly string _RecentFile = Path.Combine(Path.GetTempPath(), "rqoon-test.recent");

	/// <summary>Temporary history database.</summary>
	private string _HistoryFile = null!;

	/// <summary>Temporary script files.</summary>
	private readonly List<string> _Scripts = new();

	/// <summary>Synchronization context before the test.</summary>
	private SynchronizationContext? _Context = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the application context and the connection.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Context = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

		_File = Path.Combine(Path.GetTempPath(), $"rqoon-test-{Guid.NewGuid():N}.db");
		_Connection = new SqliteProvider() { Name = "Test", File = _File, CreateIfMissing = true };
		_HistoryFile = Path.Combine(Path.GetTempPath(), $"rqoon-test-{Guid.NewGuid():N}.history.sqlite");
		_Program._HistoryStore = new SqlHistoryStore(_HistoryFile);
		_Program._Context = new MultiFormApplicationContext() { ExitOnLastFormClosed = false };
	}


	/// <summary>Closes the windows and deletes the database.</summary>
	/// <returns>Returns a task that completes when the connection has been disposed.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		foreach(_SqlWindow i in _Program._SqlWindows.ToArray()) { _Close(i); }
		_Program._Context.Dispose();

		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		foreach(string i in _Scripts.Append(_File).Append(_RecentFile).Append(_HistoryFile).Append(_HistoryFile + "-wal").Append(_HistoryFile + "-shm"))
		{
			try
			{
				File.Delete(i);
			}
			catch(Exception) {}
		}
		_Scripts.Clear();

		SynchronizationContext.SetSynchronizationContext(_Context);
		await _Connection.DisposeAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Processes the pending messages.</summary>
	private static void _Pump()
	{
		for(int i = 0; i < 3; i++) { Application.DoEvents(); }
	}


	/// <summary>Waits until a condition is met, processing messages.</summary>
	/// <param name="condition">Condition.</param>
	/// <returns>Returns TRUE if the condition has been met within 10 seconds, otherwise returns FALSE.</returns>
	private static bool _WaitFor(Func<bool> condition)
	{
		DateTime end = DateTime.Now.AddSeconds(10);

		while(!condition())
		{
			if(DateTime.Now > end) { return false; }
			Application.DoEvents();
			Thread.Sleep(5);
		}
		return true;
	}


	/// <summary>Closes a SQL window and waits until it is closed.</summary>
	/// <param name="window">Window.</param>
	private static void _Close(_SqlWindow window)
	{
		window._SaveAnswer = DialogResult.No;
		window.Close();
		Assert.That(_WaitFor(() => window.IsDisposed || (!window.Visible)), Is.True);
		_Pump();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Opens a SQL window off screen and waits until it is connected.</summary>
	/// <param name="connection">Connection, NULL for the test connection.</param>
	/// <returns>Returns the window.</returns>
	private _SqlWindow _Open(IDbProvider? connection = null)
	{
		_SqlWindow rval = _Show(connection ?? _Connection);

		Assert.That(_WaitFor(() => rval._Provider?.State == DbProviderState.OPEN), Is.True);
		_Pump();
		return rval;
	}


	/// <summary>Shows a SQL window off screen.</summary>
	/// <param name="connection">Connection, NULL for a window without a connection.</param>
	/// <returns>Returns the window.</returns>
	private static _SqlWindow _Show(IDbProvider? connection)
	{
		// NUnit may run the test with another synchronization context than the one set up: continuations of the window would
		// then run on thread pool threads and access controls from there
		if(SynchronizationContext.Current is not WindowsFormsSynchronizationContext)
		{
			SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
		}
		_SqlWindow rval = new(connection, null) { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false };
		rval._IsolateForTest(_RecentFile);
		_Program._Context.ShowForm(rval);
		_Pump();

		return rval;
	}


	/// <summary>Writes a temporary script file, which is deleted after the test.</summary>
	/// <param name="bytes">Content.</param>
	/// <returns>Returns the full path.</returns>
	private string _WriteScript(byte[] bytes)
	{
		string rval = Path.Combine(Path.GetTempPath(), $"rqoon-test-{Guid.NewGuid():N}.sql");
		File.WriteAllBytes(rval, bytes);
		_Scripts.Add(rval);

		return rval;
	}


	/// <summary>Waits for a task, processing messages.</summary>
	/// <param name="task">Task.</param>
	private static void _Await(Task task)
	{
		Assert.That(_WaitFor(() => task.IsCompleted), Is.True);
		task.GetAwaiter().GetResult();
	}


	/// <summary>Waits for a task, processing messages.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result of the task.</returns>
	private static T _Await<T>(Task<T> task)
	{
		Assert.That(_WaitFor(() => task.IsCompleted), Is.True);
		return task.Result;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Tests the options with a connection file and path.</summary>
	[Test]
	public void Options_ConnectionFile()
	{
		_StartOptions o = _StartOptions.Parse(["conn.rqoon", "Produktion/Haupt", "--lang", "de"]);

		Assert.That(o.ConnectionFile, Is.EqualTo("conn.rqoon"));
		Assert.That(o.ConnectionPath, Is.EqualTo("Produktion/Haupt"));
		Assert.That(o.ProviderKey, Is.Null);
		Assert.That(o.Language, Is.EqualTo("de"));
		Assert.That(o.ShowHelp, Is.False);

		o = _StartOptions.Parse(["conn.rqoon"]);
		Assert.That(o.ConnectionFile, Is.EqualTo("conn.rqoon"));
		Assert.That(o.ConnectionPath, Is.Null);

		o = o._WithFullPaths(m => @"C:\data\" + m);
		Assert.That(o.ConnectionFile, Is.EqualTo(@"C:\data\conn.rqoon"));
	}


	/// <summary>Tests the options with scripts.</summary>
	[Test]
	public void Options_Scripts()
	{
		_StartOptions o = _StartOptions.Parse(["conn.rqoon", "a.sql", "Produktion/Haupt", "B.SQL"]);

		Assert.That(o.ConnectionFile, Is.EqualTo("conn.rqoon"));
		Assert.That(o.ConnectionPath, Is.EqualTo("Produktion/Haupt"));
		Assert.That(o.Scripts, Is.EqualTo(new[] { "a.sql", "B.SQL" }));

		o = _StartOptions.Parse(["a.sql"]);
		Assert.That(o.ConnectionFile, Is.Null);
		Assert.That(o.Scripts, Is.EqualTo(new[] { "a.sql" }));

		o = _StartOptions.Parse(["--provider", "sqlite", "--set", "File=x.db", "q.sql"]);
		Assert.That(o.ProviderKey, Is.EqualTo("sqlite"));
		Assert.That(o.Scripts, Is.EqualTo(new[] { "q.sql" }));

		o = o._WithFullPaths(m => @"C:\data\" + m);
		Assert.That(o.Scripts, Is.EqualTo(new[] { @"C:\data\q.sql" }));
		Assert.That(_StartOptions._Usage, Does.Contain("script"));
	}


	/// <summary>Tests reading and writing scripts in their encoding and with their line breaks.</summary>
	[Test]
	public void ScriptFile_Encodings()
	{
		byte[][] files =
		[
			[0xEF, 0xBB, 0xBF, .. "SELECT 'ä';\r\nSELECT 2;"u8.ToArray()],
			[.. "SELECT 'ä';\nSELECT 2;"u8.ToArray()],
			[0xFF, 0xFE, .. System.Text.Encoding.Unicode.GetBytes("SELECT 'ä';\r\nSELECT 2;")],
			[.. "SELECT 'x';\r\nSELECT 2;"u8.ToArray(), 0xE4]
		];

		foreach(byte[] i in files)
		{
			string path = _WriteScript(i);
			_ScriptFile f = _ScriptFile._Read(path, out string text);

			Assert.That(text, Does.Not.Contain("\r"));
			Assert.That(text, Does.Contain("\nSELECT 2;"));
			f._Write(text);
			Assert.That(File.ReadAllBytes(path), Is.EqualTo(i));
		}

		_ScriptFile._Read(_WriteScript([.. "SELECT 'ä';"u8.ToArray()]), out string utf8);
		Assert.That(utf8, Is.EqualTo("SELECT 'ä';"));

		Assert.That(() => _ScriptFile._Read(Path.Combine(Path.GetTempPath(), $"rqoon-missing-{Guid.NewGuid():N}.sql"), out _),
					Throws.InstanceOf<FileNotFoundException>());

		string created = _WriteScript([]);
		new _ScriptFile(created)._Write("SELECT 1;\nSELECT 2;");
		Assert.That(File.ReadAllBytes(created), Is.EqualTo("SELECT 1;\r\nSELECT 2;"u8.ToArray()));
	}


	/// <summary>Tests the options without arguments and with help.</summary>
	[Test]
	public void Options_EmptyAndHelp()
	{
		_StartOptions o = _StartOptions.Parse([]);

		Assert.That(o.ConnectionFile, Is.Null);
		Assert.That(o.ProviderKey, Is.Null);
		Assert.That(o.ShowHelp, Is.False);

		Assert.That(_StartOptions.Parse(["-h"]).ShowHelp, Is.True);
		Assert.That(_StartOptions.Parse(["--help", "--set", "x=1"]).ShowHelp, Is.True);
		Assert.That(_StartOptions._Usage, Does.Contain("--provider"));
	}


	/// <summary>Tests the options with a connection that is not saved.</summary>
	[Test]
	public void Options_Provider()
	{
		_StartOptions o = _StartOptions.Parse(["-p", "sqlite", "-s", "File=a=b.db", "--set", "ReadOnly=true"]);

		Assert.That(o.ProviderKey, Is.EqualTo("sqlite"));
		Assert.That(o.ConnectionFile, Is.Null);
		Assert.That(o.Settings, Is.EqualTo(new[] { ("File", "a=b.db"), ("ReadOnly", "true") }));

		IDbProvider p = o._CreateProvider();
		Assert.That(p, Is.InstanceOf<SqliteProvider>());
		Assert.That(p.Name, Is.EqualTo("sqlite"));
		Assert.That(((SqliteProvider) p).File, Is.EqualTo("a=b.db"));
		Assert.That(((SqliteProvider) p).ReadOnly, Is.True);

		Assert.Throws<InvalidOperationException>(() => _StartOptions.Parse(["-p", "unknown", "-s", "a=b"])._CreateProvider());
	}


	/// <summary>Tests invalid options.</summary>
	[Test]
	public void Options_Invalid()
	{
		Assert.Throws<ArgumentException>(() => _StartOptions.Parse(["--unknown"]));
		Assert.Throws<ArgumentException>(() => _StartOptions.Parse(["a", "b", "c"]));
		Assert.Throws<ArgumentException>(() => _StartOptions.Parse(["--set", "a=b"]));
		Assert.Throws<ArgumentException>(() => _StartOptions.Parse(["-p", "sqlite"]));
		Assert.Throws<ArgumentException>(() => _StartOptions.Parse(["conn.rqoon", "-p", "sqlite", "-s", "a=b"]));
		Assert.Throws<ArgumentException>(() => _StartOptions.Parse(["-p", "sqlite", "-s", "novalue"]));
		Assert.Throws<ArgumentException>(() => _StartOptions.Parse(["--lang"]));
	}


	/// <summary>Tests that every SQL window works with its own clone of the connection.</summary>
	[Test]
	public void SqlWindow_OwnConnection()
	{
		_SqlWindow a = _Open();
		_SqlWindow b = _Open();

		Assert.That(a._Connection, Is.SameAs(_Connection));
		Assert.That(b._Connection, Is.SameAs(_Connection));
		Assert.That(a._Provider, Is.Not.SameAs(_Connection));
		Assert.That(b._Provider, Is.Not.SameAs(a._Provider));
		Assert.That(a._Provider!.Id, Is.EqualTo(_Connection.Id));
		Assert.That(b._Provider!.Id, Is.EqualTo(_Connection.Id));
		Assert.That(a._Provider.Connection, Is.Not.SameAs(b._Provider.Connection));
		Assert.That(_Connection.State, Is.EqualTo(DbProviderState.CLOSED));
	}


	/// <summary>Tests the numbers and titles of the windows of a connection.</summary>
	[Test]
	public void SqlWindow_Numbers()
	{
		_SqlWindow a = _Open();
		_SqlWindow b = _Open();

		Assert.That(a._Number, Is.EqualTo(1));
		Assert.That(b._Number, Is.EqualTo(2));
		Assert.That(a._Caption, Is.EqualTo("Test"));
		Assert.That(b._Caption, Is.EqualTo("Test (2)"));
		Assert.That(a.Text, Is.EqualTo("Test (Script 1) - rqoon"));
		Assert.That(b.Text, Is.EqualTo("Test (2): Script 1 - rqoon"));

		_Close(a);
		Assert.That(_Program._GetWindowNumber(_Connection), Is.EqualTo(1));

		_SqlWindow c = _Open();
		Assert.That(c._Number, Is.EqualTo(1));
		Assert.That(_Program._GetWindowNumber(_Connection), Is.EqualTo(3));
	}


	/// <summary>Tests that closing a window closes its connection, and that it can be disconnected and connected again.</summary>
	[Test]
	public void SqlWindow_ConnectAndClose()
	{
		_SqlWindow a = _Open();
		IDbProvider p = a._Provider!;

		_ = a._DisconnectAsync();
		Assert.That(_WaitFor(() => p.State == DbProviderState.CLOSED), Is.True);

		Assert.That(_Await(a._ConnectAsync()), Is.True);
		Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));

		_Close(a);
		Assert.That(a.IsDisposed, Is.True);
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
		Assert.That(_Program._SqlWindows, Is.Empty);
	}


	/// <summary>Tests windows without a connection and connecting them.</summary>
	[Test]
	public void SqlWindow_NoConnection()
	{
		_SqlWindow a = _Show(null);
		_SqlWindow b = _Show(null);

		Assert.That(a._Connection, Is.Null);
		Assert.That(a._Provider, Is.Null);
		Assert.That(a._Number, Is.EqualTo(1));
		Assert.That(b._Number, Is.EqualTo(2));
		Assert.That(b._Caption, Does.EndWith(" (2)"));
		Assert.That(_Await(a._ConnectAsync()), Is.False);

		Assert.That(_Await(b._SetConnectionAsync(_Connection)), Is.True);
		Assert.That(b._Connection, Is.SameAs(_Connection));
		Assert.That(b._Provider!.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(b._Number, Is.EqualTo(1));
		Assert.That(b._Caption, Is.EqualTo("Test"));
		Assert.That(_Program._GetWindowNumber(null), Is.EqualTo(2));

		_Close(a);
		Assert.That(a.IsDisposed, Is.True);
	}


	/// <summary>Tests connecting a window to another connection.</summary>
	[Test]
	public void SqlWindow_SwitchConnection()
	{
		SqliteProvider other = new() { Name = "Other", File = _File };

		_SqlWindow a = _Open();
		_SqlWindow b = _Open(other);
		IDbProvider old = a._Provider!;

		Assert.That(_Await(a._SetConnectionAsync(other)), Is.True);
		Assert.That(old.State, Is.EqualTo(DbProviderState.CLOSED));
		Assert.That(a._Connection, Is.SameAs(other));
		Assert.That(a._Provider, Is.Not.SameAs(old));
		Assert.That(a._Provider, Is.Not.SameAs(b._Provider));
		Assert.That(a._Provider!.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(a._Number, Is.EqualTo(2));
		Assert.That(a._Caption, Is.EqualTo("Other (2)"));
		Assert.That(_Program._GetWindowNumber(_Connection), Is.EqualTo(1));

		_Close(a);
		_Close(b);
		Assert.That(_Program._SqlWindows, Is.Empty);
		Task dispose = other.DisposeAsync().AsTask();
		Assert.That(_WaitFor(() => dispose.IsCompleted), Is.True);
	}


	/// <summary>Tests executing the text of the editor: one table tab per result, text and information.</summary>
	[Test]
	public void SqlWindow_Execute()
	{
		_SqlWindow a = _Open();

		a._SqlEditor.Text = "CREATE TABLE customers (id INTEGER, name TEXT);\nINSERT INTO customers VALUES (1, 'Alice'), (2, 'Bob');\n" +
							"SELECT * FROM customers;\nSELECT COUNT(*) AS n FROM customers;";
		SqlRun? run = _Await(a._ExecuteAsync());
		_Pump();

		Assert.That(run, Is.Not.Null);
		Assert.That(run!.ErrorCount, Is.EqualTo(0));
		Assert.That(run.Tables, Has.Count.EqualTo(2));
		Assert.That(a._ResultView.TableCount, Is.EqualTo(2));
		Assert.That(a._ResultView.OutputText, Does.Contain("Alice"));
		Assert.That(a._ResultView.OutputText, Does.Contain("SELECT COUNT(*)"));
		Assert.That(a._IsRunning, Is.False);
		Assert.That(a._HasTransaction, Is.False);
	}


	/// <summary>Tests executing the selection and the statement at the cursor.</summary>
	[Test]
	public void SqlWindow_ExecuteStatement()
	{
		_SqlWindow a = _Open();

		a._SqlEditor.Text = "SELECT 1 AS first;\nSELECT 2 AS second;";
		a._SqlEditor.Select(a._SqlEditor.Text.IndexOf("second"), 0);
		SqlRun? run = _Await(a._ExecuteStatementAsync());
		_Pump();

		Assert.That(run!.Tables, Has.Count.EqualTo(1));
		Assert.That(run.Tables[0].Columns[0].Name, Is.EqualTo("second"));

		a._SqlEditor.Select(0, a._SqlEditor.Text.IndexOf(';'));
		run = _Await(a._ExecuteAsync());
		_Pump();

		Assert.That(run!.Tables, Has.Count.EqualTo(1));
		Assert.That(run.Tables[0].Columns[0].Name, Is.EqualTo("first"));
	}


	/// <summary>Tests Query › Explain: the statement at the cursor or the selection is explained, the plan is shown as a tree in a
	///          tab; nothing is executed or recorded.</summary>
	[Test]
	public void SqlWindow_Explain()
	{
		_SqlWindow a = _Open();

		a._SqlEditor.Text = "SELECT 1 AS first;\nSELECT 2 AS second;\nSELECT * FROM sqlite_master WHERE name IN (SELECT name FROM sqlite_master);";
		a._SqlEditor.Select(a._SqlEditor.Text.IndexOf("IN (SELECT"), 0);
		SqlRun? run = _Await(a._ExplainAsync());
		_Pump();

		Assert.That(run!.ErrorCount, Is.EqualTo(0));
		Assert.That(run.Tables, Is.Empty);
		SqlPlan plan = run.Results.OfType<SqlPlan>().Single();
		Assert.That(plan.Statement!.Text, Does.StartWith("SELECT * FROM sqlite_master"));

		TabPage page = a._ResultView._TablePages.Single();
		Assert.That(page.Tag, Is.SameAs(plan));
		Assert.That(page.Text.TrimEnd(), Is.EqualTo("Plan 1"));
		TreeView tree = page.Controls.OfType<TreeView>().Single();
		Assert.That(tree.Nodes.Count, Is.EqualTo(plan.Nodes.Count));
		Assert.That(tree.Nodes.Cast<TreeNode>().Any(m => m.Nodes.Count > 0), Is.True, "The subquery is a child step.");
		Assert.That(tree.Nodes[0].IsExpanded || (tree.Nodes[0].Nodes.Count == 0), Is.True);

		a._SqlEditor.Select(0, a._SqlEditor.Text.IndexOf("second;") + 6);
		run = _Await(a._ExplainAsync());
		_Pump();
		Assert.That(run!.Results.OfType<SqlPlan>().Count(), Is.EqualTo(2));
		Assert.That(a._ResultView._TablePages.Select(m => m.Text.TrimEnd()), Is.EqualTo(new[] { "Plan 1", "Plan 2" }));
	}


	/// <summary>Tests attaching and detaching a database for the window: the explorer and idle tabs at once, a tab with a transaction
	///          before its next script after the transaction, new tabs when they connect; the saved connection stays unchanged; a
	///          failing change is not kept.</summary>
	[Test]
	public void SqlWindow_AttachDatabase()
	{
		string file = Path.Combine(Path.GetTempPath(), $"rqoon-test-{Guid.NewGuid():N}.attached.db");
		try
		{
			_SqlWindow a = _Open();
			_ScriptPage first = a._Page;
			Assert.That(_Await(a._RunAsync("SELECT 1;"))!.ErrorCount, Is.Zero);

			_ScriptPage second = a._NewTab();
			a._SetMode(SqlTransactionMode.MANUAL);
			Assert.That(_Await(a._RunAsync("CREATE TABLE IF NOT EXISTS attach_t (a INTEGER); INSERT INTO attach_t VALUES (1);"))!.ErrorCount, Is.Zero);
			Assert.That(a._HasTransaction, Is.True);

			using(File.Create(file)) {}
			_Await(a._ConfigureConnectionsAsync((p, n) => ((SqliteProvider) p).AttachAsync("att", file, n), false, CancellationToken.None));
			Assert.That(a._Provider!.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { "main", "att" }));
			Assert.That(((SqliteProvider) first._Provider!).Attachments, Is.EqualTo(new[] { "att=" + file }), "Idle tabs attach it at once.");
			Assert.That(((SqliteProvider) second._Provider!).Attachments, Is.Empty, "Tabs with a transaction wait.");
			Assert.That(((SqliteProvider) a._Connection!).Attachments, Is.Empty, "The saved connection is not changed.");

			a._Page = first;
			Assert.That(_Await(a._RunAsync("CREATE TABLE att.x (b INTEGER);"))!.ErrorCount, Is.Zero);

			a._Page = second;
			Assert.That(_Await(a._CommitAsync()), Is.True);
			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) FROM att.x;"))!.ErrorCount, Is.Zero, "The tab attaches it before its next script.");
			Assert.That(_Await(a._CommitAsync()), Is.True);

			a._NewTab();
			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) FROM att.x;"))!.ErrorCount, Is.Zero, "New tabs attach it when they connect.");

			_Await(a._ConfigureConnectionsAsync((p, n) => ((SqliteProvider) p).DetachAsync("att", n), false, CancellationToken.None));
			Assert.That(a._Provider.Catalog.Items.Select(m => m.Name), Is.EqualTo(new[] { "main" }));
			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) FROM att.x;"))!.ErrorCount, Is.EqualTo(1));

			Task failed = a._ConfigureConnectionsAsync((p, n) => ((SqliteProvider) p).AttachAsync("main", file, n), false, CancellationToken.None);
			Assert.That(_WaitFor(() => failed.IsCompleted), Is.True);
			Assert.That(failed.Exception?.InnerException, Is.TypeOf<FormatException>());
			Assert.That(a._ConnectionChanges._Count, Is.EqualTo(2), "A failing change is not kept.");
		}
		finally
		{
			try { File.Delete(file); }
			catch(IOException) {}
		}
	}


	/// <summary>Tests references in the explorer: the folder Uses of a view lists its table, the reference goes to the table, its
	///          context menu starts with Go to; the search of the explorer leaves references out.</summary>
	[Test]
	public void SqlWindow_GoToReference()
	{
		_SqlWindow a = _Open();

		Assert.That(_Await(a._RunAsync("CREATE TABLE ref_base (id INTEGER); CREATE VIEW ref_view AS SELECT id FROM ref_base;"))!.ErrorCount, Is.Zero);
		CatalogTreeView explorer = a._ExplorerTree;
		Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "ref_view")), Is.True);

		List<ICatalogItem> items = _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).ToList();
		Assert.That(items.OfType<IReferenceItem>(), Is.Empty);
		Assert.That(items.Count(m => m.Name == "ref_base"), Is.EqualTo(1));

		ICatalogItem view = items.Single(m => m.Name == "ref_view");
		CatalogFolder uses = _Await(view.GetChildrenAsync().AsTask()).OfType<CatalogFolder>().Single(m => m.ContentKind == CatalogKind.Reference && m.Name == "Uses");
		IReferenceItem reference = _Await(uses.GetChildrenAsync().AsTask()).Cast<IReferenceItem>().Single();
		Assert.That(reference.Name, Is.EqualTo("ref_base"));

		Assert.That(_Await(explorer.SelectItemAsync(reference)), Is.True);
		explorer._PrepareMenu();
		ToolStripMenuItem first = explorer._DefaultMenu.Items.OfType<ToolStripMenuItem>().First();
		Assert.That(first.Text, Is.EqualTo("Go to Table"));
		Assert.That(first.Font.Bold, Is.True);

		Assert.That(_Await(a._GoToAsync(reference)), Is.True);
		Assert.That(explorer.SelectedItem?.Name, Is.EqualTo("ref_base"));
		Assert.That(explorer.SelectedItem?.Kind, Is.EqualTo(CatalogKind.Table));
	}


	/// <summary>Tests that the cursor moves to the statement that has failed.</summary>
	[Test]
	public void SqlWindow_ErrorPosition()
	{
		_SqlWindow a = _Open();

		a._SqlEditor.Text = "SELECT 1;\nSELECT * FROM missing;\nSELECT 3;";
		SqlRun? run = _Await(a._ExecuteAsync());
		_Pump();

		Assert.That(run!.ErrorCount, Is.EqualTo(1));
		Assert.That(run.Tables, Has.Count.EqualTo(1));
		Assert.That(a._SqlEditor.SelectionStart, Is.GreaterThanOrEqualTo(a._SqlEditor.Text.IndexOf("SELECT *")));
		Assert.That(a._SqlEditor.SelectionStart, Is.LessThan(a._SqlEditor.Text.IndexOf("SELECT 3")));
	}


	/// <summary>Tests the transaction log of a tab: the tab appears with the first change, shows undone changes struck out and
	///          the end of the transaction, can be closed until the next transaction, and the status counts the open changes.</summary>
	[Test]
	public void SqlWindow_TransactionLog()
	{
		_SqlWindow a = _Open();
		SqlResultView results = a._Page._Results;
		ListView list = results._TransactionList;

		Assert.That(_Await(a._RunAsync("CREATE TABLE t (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(results.TabPages.Contains(results._TransactionPage), Is.False);
		Assert.That(results.TransactionLog, Is.SameAs(a._Page._TransactionLog));

		a._SetMode(SqlTransactionMode.MANUAL);
		Assert.That(_Await(a._RunAsync("INSERT INTO t VALUES (1); SAVEPOINT s; INSERT INTO t VALUES (2); ROLLBACK TO s; UPDATE t SET a = 3;"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(_WaitFor(() => list.Items.Count == 4), Is.True);
		Assert.That(results.TabPages.Contains(results._TransactionPage), Is.True);
		Assert.That(list.Items.Cast<ListViewItem>().Select(m => m.Text), Is.EqualTo(new[] { "1", "", "2", "3" }));
		Assert.That(list.Items[2].Font.Strikeout, Is.True);
		Assert.That(list.Items[3].Font.Strikeout, Is.False);
		Assert.That(a._Page._ChangeCount, Is.EqualTo(2));
		Assert.That(a._HasChanges, Is.True);

		results.SelectedTab = results._TransactionPage;
		Assert.That(results.CloseSelected(), Is.True);
		Assert.That(results.TabPages.Contains(results._TransactionPage), Is.False);

		Assert.That(_Await(a._CommitAsync()), Is.True);
		Assert.That(_WaitFor(() => list.Items.Count == 5), Is.True);
		Assert.That(((SqlTransactionLogEntry) list.Items[4].Tag!).End, Is.EqualTo(SqlTransactionEnd.COMMITTED));
		Assert.That(results.TabPages.Contains(results._TransactionPage), Is.False);
		Assert.That(a._HasChanges, Is.False);

		Assert.That(_Await(a._RunAsync("DELETE FROM t;"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(_WaitFor(() => list.Items.Count == 6), Is.True);
		Assert.That(results.TabPages.Contains(results._TransactionPage), Is.True);
		Assert.That(a._Page._ChangeCount, Is.EqualTo(1));

		a._Page._TransactionLog.Clear();
		Assert.That(_WaitFor(() => list.Items.Count == 1), Is.True);
		Assert.That(_Await(a._RollbackAsync()), Is.True);
		Assert.That(_WaitFor(() => list.Items.Count == 2), Is.True);
		a._Page._TransactionLog.Clear();
		Assert.That(_WaitFor(() => list.Items.Count == 0), Is.True);
		Assert.That(results.TabPages.Contains(results._TransactionPage), Is.False);

		results.ShowTransactionLog();
		Assert.That(results.SelectedTab, Is.SameAs(results._TransactionPage));
	}


	/// <summary>Tests the context menu of the transaction log: the script of the selected or all changes, and clearing the closed
	///          transactions.</summary>
	[Test]
	public void SqlWindow_TransactionLogMenu()
	{
		_SqlWindow a = _Open();
		SqlResultView results = a._Page._Results;
		ListView list = results._TransactionList;
		ContextMenuStrip menu = results._TransactionMenuStrip;
		string nl = Environment.NewLine;

		Assert.That(_Await(a._RunAsync("CREATE TABLE t (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
		a._SetMode(SqlTransactionMode.MANUAL);
		Assert.That(_Await(a._RunAsync("INSERT INTO t VALUES (1); SAVEPOINT s; INSERT INTO t\nVALUES (2); ROLLBACK TO s;"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(_Await(a._CommitAsync()), Is.True);
		Assert.That(_Await(a._RunAsync("UPDATE t SET a = 3;"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(_WaitFor(() => list.Items.Count == 5), Is.True);

		IReadOnlyList<SqlTransactionLogEntry> entries = a._Page._TransactionLog.Entries;
		Assert.That(SqlResultView._GetTransactionScript(entries, false), Is.EqualTo("INSERT INTO t VALUES (1);" + nl + "UPDATE t SET a = 3;" + nl));
		Assert.That(SqlResultView._GetTransactionScript(entries.Take(3), true), Is.EqualTo("INSERT INTO t VALUES (1);" + nl + "INSERT INTO t\nVALUES (2);" + nl));
		Assert.That(SqlResultView._GetTransactionScript([entries[1], entries[3]], true), Is.Empty);

		menu.Show(list, Point.Empty);
		Assert.That(menu.Items[0].Enabled, Is.False);
		Assert.That(menu.Items[1].Enabled, Is.True);
		Assert.That(menu.Items[3].Enabled, Is.True);
		menu.Items[3].PerformClick();
		menu.Close();
		Assert.That(_WaitFor(() => list.Items.Count == 1), Is.True);
		Assert.That(((SqlTransactionLogEntry) list.Items[0].Tag!).Number, Is.EqualTo(3));

		list.Items[0].Selected = true;
		menu.Show(list, Point.Empty);
		Assert.That(menu.Items[0].Enabled, Is.True);
		Assert.That(menu.Items[3].Enabled, Is.False);
		menu.Close();
		Assert.That(_Await(a._RollbackAsync()), Is.True);
	}


	/// <summary>Tests manual transactions: changes, rollback, commit and switching back to auto-commit.</summary>
	[Test]
	public void SqlWindow_ManualTransaction()
	{
		_SqlWindow a = _Open();

		Assert.That(a._Mode, Is.EqualTo(SqlTransactionMode.AUTO_COMMIT));
		Assert.That(_Await(a._RunAsync("CREATE TABLE t (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(a._HasTransaction, Is.False);

		a._SetMode(SqlTransactionMode.MANUAL);
		Assert.That(_Await(a._RunAsync("SELECT * FROM t;"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(a._HasTransaction, Is.True);
		Assert.That(a._HasChanges, Is.False);

		Assert.That(_Await(a._RunAsync("INSERT INTO t VALUES (1);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(a._HasChanges, Is.True);
		Assert.Throws<InvalidOperationException>(() => a._SetMode(SqlTransactionMode.AUTO_COMMIT));

		Assert.That(_Await(a._RollbackAsync()), Is.True);
		Assert.That(a._HasTransaction, Is.False);
		Assert.That(a._HasChanges, Is.False);
		Assert.That(_Await(a._RunAsync("SELECT COUNT(*) FROM t;"))!.Tables[0].Rows[0][0], Is.EqualTo(0L));

		Assert.That(_Await(a._RunAsync("INSERT INTO t VALUES (2);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(_Await(a._CommitAsync()), Is.True);
		Assert.That(a._HasChanges, Is.False);

		a._SetMode(SqlTransactionMode.AUTO_COMMIT);
		Assert.That(_Await(a._RunAsync("SELECT COUNT(*) FROM t;"))!.Tables[0].Rows[0][0], Is.EqualTo(1L));
		Assert.That(a._HasTransaction, Is.False);
	}


	/// <summary>Tests that the output shows a single statement and all rows with full values.</summary>
	[Test]
	public void SqlWindow_OutputFull()
	{
		_SqlWindow a = _Open();

		SqlRun? run = _Await(a._RunAsync("WITH RECURSIVE c(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM c WHERE n < 1000) SELECT n FROM c;"));
		_Pump();

		Assert.That(run!.Tables[0].Rows, Has.Count.EqualTo(1000));
		Assert.That(a._ResultView.OutputText, Does.StartWith("WITH RECURSIVE"));
		Assert.That(a._ResultView.OutputText, Does.Contain("1000"));
		Assert.That(a._ResultView.OutputText, Does.Not.Contain("…"));
	}


	/// <summary>Tests continuing after errors.</summary>
	[Test]
	public void SqlWindow_ContinueOnError()
	{
		_SqlWindow a = _Open();

		_Settings._StopOnError = false;
		try
		{
			SqlRun? run = _Await(a._RunAsync("SELECT 1;\nSELECT * FROM missing;\nSELECT 3;"));
			_Pump();

			Assert.That(run!.ErrorCount, Is.EqualTo(1));
			Assert.That(run.Tables, Has.Count.EqualTo(2));
		}
		finally { _Settings._StopOnError = true; }
	}


	/// <summary>Tests that a cancelled script is reported in the output.</summary>
	[Test]
	public void SqlWindow_CancelOutput()
	{
		_SqlWindow a = _Open();

		Task<SqlRun?> task = a._RunAsync("WITH RECURSIVE c(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM c) SELECT COUNT(*) FROM c;");
		Assert.That(_WaitFor(() => a._IsRunning), Is.True);
		Thread.Sleep(200);
		Assert.That(a._Cancel(), Is.True);
		Assert.That(_WaitFor(() => task.IsCompleted), Is.True);
		_Pump();

		SqlRun run = task.Result!;
		string text = "dbclient:results.cancelledafter".LookUp("Execution cancelled after $time s.",
															  ("time", run.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture)));
		Assert.That(run.IsCancelled, Is.True);
		Assert.That(a._ResultView.OutputText.TrimEnd(), Does.EndWith(text));
	}


	/// <summary>Tests reconnecting automatically when a script is executed in a disconnected window.</summary>
	[Test]
	public void SqlWindow_AutoReconnect()
	{
		_SqlWindow a = _Open();

		Task disconnect = a._DisconnectAsync();
		Assert.That(_WaitFor(() => disconnect.IsCompleted), Is.True);
		Assert.That(a._Provider!.State, Is.EqualTo(DbProviderState.CLOSED));

		_Settings._AutoReconnect = true;
		try
		{
			SqlRun? run = _Await(a._RunAsync("SELECT 1;"));
			_Pump();

			Assert.That(run, Is.Not.Null);
			Assert.That(a._Provider.State, Is.EqualTo(DbProviderState.OPEN));
		}
		finally { _Settings._AutoReconnect = false; }
	}


	/// <summary>Tests the definition tab: showing, pinning and hiding definitions.</summary>
	[Test]
	public void SqlWindow_Definition()
	{
		_SqlWindow a = _Open();

		Assert.That(_Await(a._RunAsync("CREATE TABLE t (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
		ICatalogItem? item = _Await(a._Provider!.Catalog.FindAsync("t", CatalogKind.Table).AsTask());
		Assert.That(item, Is.Not.Null);

		Assert.That(_Await(a._ResultView.ShowDefinitionAsync(item)), Is.True);
		Assert.That(a._ResultView.DefinitionItem, Is.SameAs(item));
		Assert.That(a._ResultView.DefinitionText, Does.Contain("CREATE TABLE"));
		Assert.That(a._ResultView.CanPinDefinition, Is.True);

		_Await(a._RunAsync("SELECT 1;"));
		_Pump();
		Assert.That(a._ResultView.DefinitionItem, Is.SameAs(item));

		Assert.That(a._ResultView.PinDefinition(), Is.True);
		Assert.That(a._ResultView.PinnedCount, Is.EqualTo(1));
		Assert.That(a._ResultView.CanPinDefinition, Is.False);
		Assert.That(a._ResultView.PinDefinition(), Is.False);

		_Await(a._RunAsync("SELECT 2;"));
		_Pump();
		Assert.That(a._ResultView.PinnedCount, Is.EqualTo(1));

		Assert.That(_Await(a._ResultView.ShowDefinitionAsync(item)), Is.True);
		Assert.That(_Await(a._ResultView.ShowDefinitionAsync(null)), Is.False);
		Assert.That(a._ResultView.DefinitionItem, Is.Null);

		a._ResultView.ClosePinned();
		Assert.That(a._ResultView.PinnedCount, Is.EqualTo(0));
	}


	/// <summary>Tests editing a result in a script tab: edit mode, pending changes, Show SQL, apply, errors and the question
	///          before an execution replaces results with pending changes.</summary>
	[Test]
	public void SqlWindow_EditData()
	{
		_SqlWindow a = _Open();
		SqlResultView v = a._ResultView;
		try
		{
			Assert.That(_Await(a._RunAsync("CREATE TABLE edit_test (id INTEGER PRIMARY KEY, name TEXT); INSERT INTO edit_test VALUES (1, 'a'), (2, 'b');"))!.ErrorCount, Is.Zero);
			CatalogTreeView explorer = a._ExplorerTree;
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "edit_test")), Is.True);

			Assert.That(_Await(a._RunAsync("SELECT id, name FROM edit_test ORDER BY id;"))!.ErrorCount, Is.Zero);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(v.SelectedRowCount, Is.EqualTo(2));
			Assert.That(a._StatusEditsText, Does.StartWith("2 rows"));
			Assert.That(v._TablePages[0].Text.TrimEnd(), Is.EqualTo("edit_test"));
			Assert.That(_WaitFor(() => v.SelectedEditTarget is not null), Is.True);
			Assert.That(v.SelectedEditTarget!.IsEditable, Is.True, v.SelectedEditRestrictionText);
			Assert.That(v.CanEditSelected, Is.True);
			Assert.That(v.IsEditingSelected, Is.False);

			Assert.That(_Await(v.EditSelectedAsync()), Is.True);
			Assert.That(v.IsEditingSelected, Is.True);
			Assert.That(v._SelectedGrid!.RowHeadersVisible, Is.True);
			SqlTableChanges changes = v.SelectedChanges!;
			changes.SetValue(changes.Rows[0], 1, "x");
			changes.DeleteRow(changes.Rows[1]);
			SqlEditRow added = changes.AddRow();
			changes.SetValue(added, 0, 3L);
			changes.SetValue(added, 1, "c");
			_Pump();
			Assert.That(v.HasPendingChanges, Is.True);
			Assert.That(v.PendingChangeCount, Is.EqualTo(3));
			Assert.That(v._TablePages[0].Text.TrimEnd(), Does.EndWith("*"));
			Assert.That(v._SelectedGrid!.RowCount, Is.EqualTo(3));
			Assert.That(v.EndEditSelected(), Is.False);

			string? shown = null;
			a._ShowSqlForTest = m => { shown = m; return false; };
			a._ShowChangesSql(v);
			Assert.That(shown, Does.Contain("DELETE").And.Contain("UPDATE").And.Contain("INSERT"));

			a._EditAnswer = DialogResult.Cancel;
			Assert.That(_Await(a._RunAsync("SELECT 1 AS y;")), Is.Null);
			Assert.That(v.PendingChangeCount, Is.EqualTo(3));

			SqlRun run = _Await(a._ApplyChangesAsync(a._Page, changes))!;
			_Pump();
			Assert.That(run.ErrorCount, Is.Zero);
			if(a._StatementHistoryForTest is SqlHistory history)
			{
				_Await(history.FlushAsync());
				Assert.That(_Await(history.SearchAsync()).Any(m => m.Text.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)), Is.False);
			}
			Assert.That(v.HasPendingChanges, Is.False);
			Assert.That(v.IsEditingSelected, Is.False);
			Assert.That(v.SelectedTable!.Rows.Select(m => m[1]), Is.EqualTo(new object[] { "x", "c" }));
			Assert.That(v._TablePages[0].Text.TrimEnd(), Does.Not.EndWith("*"));

			Assert.That(_Await(a._RunAsync("SELECT id, name FROM edit_test ORDER BY id;"))!.Tables[0].Rows.Select(m => m[1]), Is.EqualTo(new object[] { "x", "c" }));
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.SelectedEditTarget is not null), Is.True);
			Assert.That(_Await(v.EditSelectedAsync()), Is.True);
			changes = v.SelectedChanges!;
			changes.SetValue(changes.Rows[0], 0, 3L);
			run = _Await(a._ApplyChangesAsync(a._Page, changes))!;
			_Pump();
			Assert.That(run.ErrorCount, Is.EqualTo(1));
			Assert.That(changes.Rows[0].Error, Is.Not.Null);
			Assert.That(v.IsEditingSelected, Is.True);
			Assert.That(v.HasPendingChanges, Is.True);

			Assert.That(v.RevertSelected() || changes.RevertRow(changes.Rows[0]), Is.True);
			Assert.That(v.HasPendingChanges, Is.False);
			Assert.That(v.DiscardSelected(), Is.True);
			Assert.That(v.IsEditingSelected, Is.False);

			v._SelectedGrid!.CurrentCell = v._SelectedGrid.Rows[0].Cells[1];
			Assert.That(_Await(v.EditSelectedAsync()), Is.True);
			Assert.That(v._SelectedGrid.IsCurrentCellInEditMode, Is.True);
			Assert.That(v.DeleteSelectedRows(), Is.True);
			Assert.That(v.SelectedChanges!.Rows[0].State, Is.EqualTo(SqlEditRowState.DELETED));
			Assert.That(v.DeleteSelectedRows(), Is.False);
			Assert.That(v.SelectedChanges!.Rows[0].State, Is.EqualTo(SqlEditRowState.DELETED));
			Assert.That(v.RevertSelected(), Is.True);
			Assert.That(v.SelectedChanges!.Rows[0].State, Is.EqualTo(SqlEditRowState.UNCHANGED));

			Assert.That(_Await(v.EditSelectedAsync()), Is.True);
			v.SelectedChanges!.SetValue(v.SelectedChanges.Rows[1], 1, "y");
			a._EditAnswer = DialogResult.No;
			Assert.That(_Await(a._RunAsync("SELECT name FROM edit_test ORDER BY id;")), Is.Not.Null);
			Assert.That(v.HasPendingChanges, Is.False);
			Assert.That(a._ResultView.Run!.Tables[0].Rows.Select(m => m[0]), Is.EqualTo(new object[] { "x", "c" }));

			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) AS n FROM edit_test;")), Is.Not.Null);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.SelectedEditTarget is not null), Is.True);
			Assert.That(v._TablePages[0].Text.TrimEnd(), Is.EqualTo("edit_test"));
			Assert.That(v.CanEditSelected, Is.False);
			Assert.That(v.SelectedEditRestrictionText, Is.Not.Null);
			Assert.That(_Await(v.EditSelectedAsync()), Is.False);

			Assert.That(_Await(a._RunAsync("CREATE VIEW edit_view AS SELECT * FROM edit_test;"))!.ErrorCount, Is.Zero);
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "edit_view")), Is.True);
			Assert.That(_Await(a._RunAsync("SELECT * FROM edit_view v WHERE id > 0;")), Is.Not.Null);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(v._TablePages[0].Text.TrimEnd(), Is.EqualTo("edit_view"));
			Assert.That(_WaitFor(() => v.SelectedEditTarget is not null), Is.True);
			Assert.That(v.SelectedEditTarget!.Restriction, Is.EqualTo(SqlEditRestriction.VIEW));

			Assert.That(_Await(a._RunAsync("SELECT t.id, v.name FROM edit_test t JOIN edit_view v ON v.id = t.id;")), Is.Not.Null);
			_Pump();
			Assert.That(v._TablePages[0].Text.TrimEnd(), Does.StartWith("Result"));
		}
		finally
		{
			a._EditAnswer = null;
			a._ShowSqlForTest = null;
		}
	}


	/// <summary>Tests the hints on tables that cannot be edited (status bar, typing) and the alternating row colors.</summary>
	[Test]
	public void SqlWindow_ReadOnlyAndAlternatingRows()
	{
		_SqlWindow a = _Open();
		SqlResultView v = a._ResultView;
		try
		{
			Assert.That(_Await(a._RunAsync("CREATE TABLE ro_test (id INTEGER PRIMARY KEY, name TEXT); INSERT INTO ro_test VALUES (1, 'a'), (2, 'b'), (3, 'c');"))!.ErrorCount,
						Is.Zero);
			CatalogTreeView explorer = a._ExplorerTree;
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "ro_test")), Is.True);

			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) AS n FROM ro_test;")), Is.Not.Null);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.SelectedEditTarget is not null), Is.True);
			string reason = v.SelectedEditRestrictionText!;
			Assert.That(reason, Is.Not.Null);
			Assert.That(_WaitFor(() => a._StatusEditsText.Contains("Read-only")), Is.True, a._StatusEditsText);
			Assert.That(a._StatusEditsText, Does.StartWith("1 row"));
			Assert.That(_SqlWindow._GetEditStateText(v).Tip, Does.EndWith(reason));
			Assert.That(v._AttemptEditSelectedForTest(), Is.EqualTo(reason));

			Assert.That(_Await(a._RunAsync("SELECT id, name FROM ro_test ORDER BY id;")), Is.Not.Null);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.SelectedEditTarget is not null), Is.True);
			Assert.That(v.SelectedEditTarget!.IsEditable, Is.True, v.SelectedEditRestrictionText);
			_Pump();
			Assert.That(a._StatusEditsText, Does.Not.Contain("Read-only"));
			Assert.That(v._AttemptEditSelectedForTest(), Does.Contain("F2"));

			v.AlternatingRowColors = false;
			Assert.That(v._GetRowBackColorForTest(1).ToArgb(), Is.EqualTo(v._GetRowBackColorForTest(0).ToArgb()));
			v.AlternatingRowColors = true;
			Assert.That(v._GetRowBackColorForTest(1).ToArgb(), Is.Not.EqualTo(v._GetRowBackColorForTest(0).ToArgb()));
			Assert.That(v._GetRowBackColorForTest(2).ToArgb(), Is.EqualTo(v._GetRowBackColorForTest(0).ToArgb()));

			Assert.That(_Await(v.EditSelectedAsync()), Is.True);
			Assert.That(v._AttemptEditSelectedForTest(), Is.Null);
			Assert.That(v.DiscardSelected(), Is.True);
		}
		finally { v.AlternatingRowColors = false; }
	}


	/// <summary>Tests the zoom factors: limits, scaled tables, and that a change in one window applies to the others and to new
	///          windows.</summary>
	[Test]
	public void SqlWindow_Zoom()
	{
		(float script, float output, float tables) = (_Settings._ScriptZoom, _Settings._OutputZoom, _Settings._TableZoom);
		_Settings._SetZoom(1f, 1f, 1f, false);
		_SqlWindow a = _Open();
		_SqlWindow? b = null;
		try
		{
			SqlEditor editor = a._Page._Editor;
			int changed = 0;
			editor.ZoomChanged += (s, e) => changed++;
			editor.Zoom = 10f;
			Assert.That(editor.Zoom, Is.EqualTo(4f));
			editor.Zoom = 0.1f;
			Assert.That(editor.Zoom, Is.EqualTo(0.5f));
			editor.Zoom = 0.5f;
			Assert.That(changed, Is.EqualTo(2));
			editor.Zoom = 1.26f;
			Assert.That(editor.Zoom, Is.EqualTo(1.3f));
			Assert.That(_Settings._ScriptZoom, Is.EqualTo(1.3f));

			SqlResultView v = a._ResultView;
			Assert.That(_Await(a._RunAsync("SELECT 1 AS a, 'text' AS b UNION ALL SELECT 2, 'more';")), Is.Not.Null);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			DataGridView grid = v._SelectedGrid!;
			float size = grid.Font.SizeInPoints;
			int width = grid.Columns[1].Width;
			int height = grid.Rows.GetRowsHeight(DataGridViewElementStates.None);

			v.TableZoom = 1.5f;
			_Pump();
			Assert.That(_Settings._TableZoom, Is.EqualTo(1.5f));
			Assert.That(grid.Font.SizeInPoints, Is.EqualTo(size * 1.5f).Within(0.1f));
			Assert.That(grid.Columns[1].Width, Is.EqualTo((int) Math.Round(width * 1.5)).Within(1));
			Assert.That(grid.Rows.GetRowsHeight(DataGridViewElementStates.None), Is.GreaterThan(height));

			v.OutputZoom = 2f;
			Assert.That(_Settings._OutputZoom, Is.EqualTo(2f));

			b = _Open();
			Assert.That(b._Page._Editor.Zoom, Is.EqualTo(1.3f));
			Assert.That(b._ResultView.TableZoom, Is.EqualTo(1.5f));
			Assert.That(b._ResultView.OutputZoom, Is.EqualTo(2f));

			b._ResultView.TableZoom = 1f;
			Assert.That(v.TableZoom, Is.EqualTo(1f));
			Assert.That(grid.Font.SizeInPoints, Is.EqualTo(size).Within(0.1f));
			Assert.That(grid.Columns[1].Width, Is.EqualTo(width).Within(2));
		}
		finally
		{
			if(b is not null) { _Close(b); }
			_Settings._SetZoom(script, output, tables, false);
		}
	}


	/// <summary>Tests the table editor: it opens once per table, edits a table without primary key by its rowid at once, applies,
	///          filters, sorts and limits, rejects a second statement in the filter, and asks for pending and uncommitted changes when
	///          it is closed.</summary>
	[Test]
	public void TableEditor_EditData()
	{
		_SqlWindow a = _Open();
		_TableEditorWindow? w = null;
		try
		{
			Assert.That(_Await(a._RunAsync("CREATE TABLE editor_test (a TEXT); INSERT INTO editor_test VALUES ('x'), ('y'), ('z');"))!.ErrorCount, Is.Zero);
			CatalogTreeView explorer = a._ExplorerTree;
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "editor_test")), Is.True);
			ITableItem item = (ITableItem) _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).First(m => m.Name == "editor_test");

			w = a._OpenTableEditor(item)!;
			Assert.That(w, Is.Not.Null);
			Assert.That(a._OpenTableEditor(item), Is.SameAs(w));
			Assert.That(a._TableEditorWindows, Has.Count.EqualTo(1));
			Assert.That(w.Text, Does.StartWith("editor_test - "));
			Assert.That(_WaitFor(() => w._LoadTask is not null), Is.True);
			Assert.That(_Await(w._LoadTask!), Is.True, w._StatusText);

			SqlResultView v = w._ResultView;
			Assert.That(_WaitFor(() => v.IsEditingSelected), Is.True, v.SelectedEditRestrictionText);
			Assert.That(v.SelectedRowCount, Is.EqualTo(3));
			Assert.That(w._StatusEditsText, Does.StartWith("3 rows"));
			Assert.That(v._TablePages[0].Text.TrimEnd(), Is.EqualTo("editor_test"));
			Assert.That(v.CanPinSelected, Is.False);

			SqlTableChanges changes = v.SelectedChanges!;
			changes.SetValue(changes.Rows[0], 1, "x2");
			Assert.That(_Await(w._ApplyAsync()), Is.True, w._StatusText);
			Assert.That(v.HasPendingChanges, Is.False);
			Assert.That(v.IsEditingSelected, Is.True);

			w._Filter = "a <> 'y'";
			w._Order = "a DESC";
			Assert.That(_Await(w._RefreshAsync()), Is.True, w._StatusText);
			Assert.That(v.SelectedTable!.Rows.Select(m => m[1]), Is.EqualTo(new object[] { "z", "x2" }));

			string? error = null;
			w._ErrorForTest = m => error = m;
			w._Filter = "1 = 1; DELETE FROM editor_test";
			Assert.That(_Await(w._RefreshAsync()), Is.False);
			Assert.That(error, Is.Not.Null);

			w._Filter = string.Empty;
			w._Order = string.Empty;
			w._Limit = 2;
			Assert.That(_Await(w._RefreshAsync()), Is.True, w._StatusText);
			Assert.That(v.SelectedTable!.Rows, Has.Count.EqualTo(2));
			Assert.That(_WaitFor(() => w._OrderSuggestions.Count > 0), Is.True);
			Assert.That(w._OrderSuggestions, Does.Contain("a").And.Contain("a DESC"));

			w._Filter = "nme = 1";
			Assert.That(_Await(w._RefreshAsync()), Is.False);
			_Pump();
			Assert.That(v.SelectedTab, Is.SameAs(v._LogPage));
			w._Filter = string.Empty;
			w._Limit = 0;
			Assert.That(_Await(w._RefreshAsync()), Is.True, w._StatusText);
			_Pump();
			Assert.That(v.SelectedTab, Is.SameAs(v._TablePages[0]));
			Assert.That(_WaitFor(() => v.IsEditingSelected), Is.True);

			_ISearchWindow search = w;
			Assert.That(search._SearchableTargets, Is.EqualTo(_SearchTargets.TABLES | _SearchTargets.LOG));
			Assert.That(_Await(search._FindAsync(new _TextSearch("y", false, true, false), _SearchTargets.TABLES, false, null, CancellationToken.None)), Is.Not.Null);
			Assert.That(v._SelectedGrid!.CurrentCell!.RowIndex, Is.EqualTo(1));
			Assert.That(search._ReplaceAll(new _TextSearch("z", false, true, false), "zz", false), Is.EqualTo(1));
			Assert.That(v.SelectedChanges!.Rows[2][1], Is.EqualTo("zz"));
			Assert.That(v.PendingChangeCount, Is.EqualTo(1));

			Assert.That(_Await(w._ToggleModeAsync()), Is.True);
			Assert.That(w._TransactionMode, Is.EqualTo(SqlTransactionMode.MANUAL));
			changes = v.SelectedChanges!;
			changes.SetValue(changes.Rows[1], 1, "y2");
			Assert.That(_Await(w._ApplyAsync()), Is.True, w._StatusText);
			Assert.That(w._HasChanges, Is.True);
			changes.SetValue(changes.Rows[2], 1, "z2");
			Assert.That(v.HasPendingChanges, Is.True);

			w._AnswerForTest = DialogResult.No;
			Assert.That(_Await(w._CloseAsync()), Is.True);
			_Pump();
			Assert.That(w.IsDisposed, Is.True);
			Assert.That(a._TableEditorWindows, Is.Empty);

			Assert.That(_Await(a._RunAsync("SELECT a FROM editor_test ORDER BY rowid;"))!.Tables[0].Rows.Select(m => m[0]), Is.EqualTo(new object[] { "x2", "y", "z" }));
		}
		finally
		{
			if((w is not null) && (!w.IsDisposed))
			{
				w._AnswerForTest = DialogResult.No;
				_Await(w._CloseAsync());
			}
		}
	}


	/// <summary>Tests the date and time pickers of the value dialog.</summary>
	[Test]
	public void ValueDialog_DatePickers()
	{
		static string format(object? v) => v switch
		{
			DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
			DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			TimeOnly t => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
			_ => (v?.ToString() ?? string.Empty)
		};

		using(_ValueDialog d = new("ts", new DateTime(2024, 1, 2, 10, 30, 0, DateTimeKind.Utc), format, m => DateTime.Parse(m, CultureInfo.InvariantCulture), null, typeof(DateTime)))
		{
			Assert.That((d._HasDatePicker, d._HasTimePicker), Is.EqualTo((true, true)));
			Assert.That(d._PickerValue, Is.EqualTo(new DateTime(2024, 1, 2, 10, 30, 0)));
			d._PickerValue = new DateTime(2025, 3, 4, 5, 6, 7);
			Assert.That(d._ValueText, Is.EqualTo("2025-03-04 05:06:07"));
			Assert.That(d._TryAccept() && d._Changed, Is.True);
			Assert.That(d._Value, Is.EqualTo(new DateTime(2025, 3, 4, 5, 6, 7)));
			d._ValueText = "2026-11-11 12:00:00";
			Assert.That(d._PickerValue, Is.EqualTo(new DateTime(2026, 11, 11, 12, 0, 0)));
			d._ValueText = "no date";
			Assert.That(d._PickerValue, Is.EqualTo(new DateTime(2026, 11, 11, 12, 0, 0)));
		}

		using(_ValueDialog d = new("day", null, format, m => DateOnly.Parse(m, CultureInfo.InvariantCulture), null, typeof(DateOnly)))
		{
			Assert.That((d._HasDatePicker, d._HasTimePicker), Is.EqualTo((true, false)));
			Assert.That(d._ValueText, Is.Empty);
			d._IsNull = false;
			Assert.That(d._ValueText, Is.EqualTo(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
		}

		using(_ValueDialog d = new("at", new TimeOnly(8, 15), format, m => TimeOnly.Parse(m, CultureInfo.InvariantCulture), null, typeof(TimeOnly)))
		{
			Assert.That((d._HasDatePicker, d._HasTimePicker), Is.EqualTo((false, true)));
			Assert.That(d._PickerValue.TimeOfDay, Is.EqualTo(new TimeSpan(8, 15, 0)));
		}

		using(_ValueDialog d = new("ts", DateTime.Today, format, null, null, typeof(DateTime))) { Assert.That(d._HasDatePicker || d._HasTimePicker, Is.False); }
		using(_ValueDialog d = new("s", "text", format, m => m, null, typeof(string))) { Assert.That(d._HasDatePicker || d._HasTimePicker, Is.False); }
	}


	/// <summary>Tests Edit Value, Load from File and Save to File, and a run that edits its tables at once (Show Data with the
	///          setting "Show Data opens the data for editing").</summary>
	[Test]
	public void SqlWindow_EditValue()
	{
		_SqlWindow a = _Open();
		SqlResultView v = a._ResultView;
		string dir = Path.Combine(Path.GetTempPath(), "rqoon.value." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			Assert.That(_Await(a._RunAsync("CREATE TABLE value_test (id INTEGER PRIMARY KEY, txt TEXT, bin BLOB); INSERT INTO value_test VALUES (1, 'line1' || char(10) || 'line2', X'0102');"))!.ErrorCount, Is.Zero);
			Assert.That(_Await(a._RunAsync("SELECT id, txt, bin FROM value_test;", record: false, edit: true))!.ErrorCount, Is.Zero);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.IsEditingSelected), Is.True, v.SelectedEditRestrictionText);
			DataGridView grid = v._SelectedGrid!;
			SqlTableChanges changes = v.SelectedChanges!;

			grid.CurrentCell = grid.Rows[0].Cells[1];
			Assert.That(v.HasCurrentCellSelected && v.HasValueSelected && v.CanChangeValueSelected, Is.True);
			bool readOnly = true;
			string? text = null;
			v._ValueDialogForTest = d =>
			{
				readOnly = d._ReadOnly;
				text = d._ValueText;
				d._ValueText = "a\r\nb";
				return (d._TryAccept() ? DialogResult.OK : DialogResult.Cancel);
			};
			Assert.That(v.EditValueSelected(), Is.True);
			Assert.That(readOnly, Is.False);
			Assert.That(text, Is.EqualTo("line1\r\nline2"));
			Assert.That(changes.Rows[0][1], Is.EqualTo("a\nb"));

			string? error = null;
			grid.CurrentCell = grid.Rows[0].Cells[0];
			v._ValueDialogForTest = d =>
			{
				d._ValueText = "abc";
				bool ok = d._TryAccept();
				error = d._ErrorText;
				return (ok ? DialogResult.OK : DialogResult.Cancel);
			};
			Assert.That(v.EditValueSelected(), Is.False);
			Assert.That(error, Is.Not.Empty);
			Assert.That(changes.Rows[0][0], Is.EqualTo(1L));

			grid.CurrentCell = grid.Rows[0].Cells[2];
			string file = Path.Combine(dir, "value.bin");
			_ValueFiles._FileForTest = m => file;
			Assert.That(_ValueFiles._Save(a, v, a._ShowMessage), Is.True);
			Assert.That(File.ReadAllBytes(file), Is.EqualTo(new byte[] { 1, 2 }));
			File.WriteAllBytes(file, [0xFF, 0x00, 0x7F]);
			Assert.That(_ValueFiles._Load(a, v, a._ShowMessage), Is.True);
			Assert.That(changes.Rows[0][2], Is.EqualTo(new byte[] { 0xFF, 0x00, 0x7F }));
			v._ValueDialogForTest = d => { text = d._ValueText; return DialogResult.Cancel; };
			Assert.That(v.EditValueSelected(), Is.False);
			Assert.That(text, Is.EqualTo("0xFF007F"));

			grid.CurrentCell = grid.Rows[0].Cells[1];
			file = Path.Combine(dir, "value.txt");
			File.WriteAllText(file, "Grüße");
			Assert.That(_ValueFiles._Load(a, v, a._ShowMessage), Is.True);
			Assert.That(changes.Rows[0][1], Is.EqualTo("Grüße"));
			v._ValueDialogForTest = d => { d._IsNull = true; return (d._TryAccept() ? DialogResult.OK : DialogResult.Cancel); };
			Assert.That(v.EditValueSelected(), Is.True);
			Assert.That(changes.Rows[0][1], Is.Null);
			Assert.That(v.HasValueSelected, Is.False);
			Assert.That(_ValueFiles._Save(a, v, a._ShowMessage), Is.False);
			Assert.That(v.RevertSelected(), Is.True);

			error = null;
			_ValueFiles._ErrorForTest = m => error = m;
			_ValueFiles._FileForTest = m => Path.Combine(dir, "missing.txt");
			Assert.That(_ValueFiles._Load(a, v, a._ShowMessage), Is.False);
			Assert.That(error, Is.Not.Null);

			SqlRun run = _Await(a._ApplyChangesAsync(a._Page, changes))!;
			_Pump();
			Assert.That(run.ErrorCount, Is.Zero);
			Assert.That(_Await(a._RunAsync("SELECT hex(bin) FROM value_test;"))!.Tables[0].Rows[0][0], Is.EqualTo("FF007F"));
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.SelectedEditTarget is not null), Is.True);
			Assert.That(v.IsEditingSelected, Is.False);
			Assert.That(v.CanChangeValueSelected, Is.False);
			v._SelectedGrid!.CurrentCell = v._SelectedGrid.Rows[0].Cells[0];
			v._ValueDialogForTest = d => { readOnly = d._ReadOnly; text = d._ValueText; return DialogResult.Cancel; };
			Assert.That(v.EditValueSelected(), Is.False);
			Assert.That(readOnly, Is.True);
			Assert.That(text, Is.EqualTo("FF007F"));
		}
		finally
		{
			v._ValueDialogForTest = null;
			_ValueFiles._FileForTest = null;
			_ValueFiles._ErrorForTest = null;
			Directory.Delete(dir, true);
		}
	}


	/// <summary>Tests the edit commands of an edited table (Delete clears cells or marks rows, Undo is not available), Ctrl+S
	///          without changes, Refresh Data, and the question after a conflict: Overwrite applies again, Reload discards.</summary>
	[Test]
	public void SqlWindow_ConflictAndRefresh()
	{
		_SqlWindow a = _Open();
		_SqlWindow b = _Open();
		SqlResultView v = a._ResultView;
		try
		{
			Assert.That(_Await(a._RunAsync("CREATE TABLE conflict_test (id INTEGER PRIMARY KEY, name TEXT, n INTEGER); INSERT INTO conflict_test VALUES (1, 'a', 1), (2, 'b', 2);"))!.ErrorCount, Is.Zero);
			Assert.That(_Await(a._RunAsync("SELECT id, name, n FROM conflict_test ORDER BY id;", record: false, edit: true))!.ErrorCount, Is.Zero);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.IsEditingSelected), Is.True, v.SelectedEditRestrictionText);
			DataGridView grid = v._SelectedGrid!;
			IEditable edit = (IEditable) grid;
			SqlTableChanges changes = v.SelectedChanges!;

			grid.ClearSelection();
			grid.CurrentCell = grid.Rows[0].Cells[1];
			grid.Rows[0].Cells[2].Selected = true;
			Assert.That(edit.CanExecute(EditCommand.DELETE), Is.True);
			Assert.That(edit.CanExecute(EditCommand.UNDO), Is.False);
			edit.Execute(EditCommand.DELETE);
			Assert.That(changes.Rows[0][1], Is.EqualTo(string.Empty));
			Assert.That(changes.Rows[0][2], Is.Null);
			Assert.That(changes.Rows[0].State, Is.EqualTo(SqlEditRowState.MODIFIED));
			Assert.That(edit.CanExecute(EditCommand.DELETE), Is.False);

			grid.ClearSelection();
			grid.Rows[1].Selected = true;
			Assert.That(edit.CanExecute(EditCommand.DELETE), Is.True);
			edit.Execute(EditCommand.DELETE);
			Assert.That(changes.Rows[1].State, Is.EqualTo(SqlEditRowState.DELETED));
			changes.Discard();
			Assert.That(edit.CanExecute(EditCommand.COPY), Is.True);

			Assert.That(_Await(b._RunAsync("UPDATE conflict_test SET name = 'other' WHERE id = 1;"))!.ErrorCount, Is.Zero);
			changes.SetValue(changes.Rows[0], 1, "mine");
			_ConflictPrompt._AnswerForTest = DialogResult.Yes;
			SqlRun run = _Await(a._ApplyChangesAsync(a._Page, changes))!;
			_Pump();
			Assert.That(run.ErrorCount, Is.Zero);
			Assert.That(changes.HasChanges, Is.False);
			Assert.That(_Await(b._RunAsync("SELECT name FROM conflict_test WHERE id = 1;"))!.Tables[0].Rows[0][0], Is.EqualTo("mine"));

			Assert.That(_Await(a._RunAsync("SELECT id, name, n FROM conflict_test ORDER BY id;", record: false, edit: true))!.ErrorCount, Is.Zero);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(_WaitFor(() => v.IsEditingSelected), Is.True);
			changes = v.SelectedChanges!;
			Assert.That(_Await(b._RunAsync("UPDATE conflict_test SET name = 'theirs' WHERE id = 2;"))!.ErrorCount, Is.Zero);
			changes.SetValue(changes.Rows[1], 1, "lost");
			_ConflictPrompt._AnswerForTest = DialogResult.No;
			_Await(a._ApplyChangesAsync(a._Page, changes));
			_Pump();
			Assert.That(changes.HasChanges, Is.False);
			Assert.That(v.SelectedTable!.Rows[1][1], Is.EqualTo("theirs"));
			Assert.That(v.IsEditingSelected, Is.False);

			Assert.That(_Await(b._RunAsync("UPDATE conflict_test SET n = 42 WHERE id = 2;"))!.ErrorCount, Is.Zero);
			Assert.That(_Await(a._RefreshDataAsync(v)), Is.Not.Null);
			_Pump();
			v.SelectedTab = v._TablePages[0];
			Assert.That(v.SelectedTable!.Rows[1][2], Is.EqualTo(42L));
		}
		finally
		{
			_ConflictPrompt._AnswerForTest = null;
		}
	}


	/// <summary>Tests which tab is shown after an execution.</summary>
	[Test]
	public void SqlWindow_Activation()
	{
		_SqlWindow a = _Open();
		SqlResultView v = a._ResultView;

		_Await(a._RunAsync("SELECT 1 AS x;"));
		_Pump();
		Assert.That(v.SelectedTab, Is.SameAs(v._TablePages[0]));

		v.SelectedTab = v._OutputPage;
		_Await(a._RunAsync("SELECT 1 AS x;"));
		_Pump();
		Assert.That(v.SelectedTab, Is.SameAs(v._OutputPage));

		v.SelectedTab = v._LogPage;
		_Await(a._RunAsync("SELECT 1 AS x;"));
		_Pump();
		Assert.That(v.SelectedTab, Is.SameAs(v._LogPage));

		v.SelectedTab = v._TablePages[0];
		_Await(a._RunAsync("CREATE TABLE t (a INTEGER);"));
		_Pump();
		Assert.That(v.SelectedTab, Is.SameAs(v._LogPage));

		v.Activation = SqlResultActivation.OUTPUT;
		_Await(a._RunAsync("SELECT 1 AS x;"));
		_Pump();
		Assert.That(v.SelectedTab, Is.SameAs(v._OutputPage));

		v.Activation = SqlResultActivation.TABLE;
		_Await(a._RunAsync("SELECT 1 AS x;"));
		_Pump();
		Assert.That(v.SelectedTab, Is.SameAs(v._TablePages[0]));

		v.Activation = SqlResultActivation.LOG;
		_Await(a._RunAsync("SELECT 1 AS x;"));
		_Pump();
		Assert.That(v.SelectedTab, Is.SameAs(v._LogPage));

		v.Activation = SqlResultActivation.OUTPUT;
		v.OutputVisible = false;
		Assert.That(v.TabPages.Contains(v._OutputPage), Is.False);
		_Await(a._RunAsync("SELECT 1 AS x;"));
		_Pump();
		Assert.That(v.OutputVisible, Is.True);
		Assert.That(v.SelectedTab, Is.SameAs(v._OutputPage));
	}


	/// <summary>Tests closing and pinning result tabs.</summary>
	[Test]
	public void SqlWindow_CloseAndPinTabs()
	{
		_SqlWindow a = _Open();
		SqlResultView v = a._ResultView;

		_Await(a._RunAsync("SELECT 1 AS x; SELECT 2 AS y;"));
		_Pump();
		Assert.That(v.TableCount, Is.EqualTo(2));
		Assert.That(v.PinTable(0), Is.True);
		Assert.That(v.PinnedCount, Is.EqualTo(1));
		Assert.That(v.TableCount, Is.EqualTo(1));

		_Await(a._RunAsync("SELECT 3 AS z;"));
		_Pump();
		Assert.That(v.TableCount, Is.EqualTo(1));
		Assert.That(v.PinnedCount, Is.EqualTo(1));

		v.SelectedTab = v._TablePages[0];
		Assert.That(v.CanPinSelected, Is.True);
		Assert.That(v.CloseSelected(), Is.True);
		Assert.That(v.TableCount, Is.EqualTo(0));

		v.SelectedTab = v._LogPage;
		Assert.That(v.CanPinSelected, Is.False);
		Assert.That(v.CloseSelected(), Is.True);
		Assert.That(v.LogVisible, Is.False);
		Assert.That(v.TabPages.Contains(v._LogPage), Is.False);

		v.ShowLog();
		Assert.That(v.LogVisible, Is.True);
		Assert.That(v.SelectedTab, Is.SameAs(v._LogPage));

		v.ClosePinned();
		Assert.That(v.PinnedCount, Is.EqualTo(0));
	}


	/// <summary>Tests that closing a tab shows the tab shown last before it.</summary>
	[Test]
	public void SqlWindow_CloseShowsPreviousTab()
	{
		_SqlWindow a = _Open();
		SqlResultView v = a._ResultView;

		_Await(a._RunAsync("SELECT 1 AS x; SELECT 2 AS y;"));
		_Pump();
		Assert.That(v.PinTable(1), Is.True);
		TabPage pinned = v.TabPages[v.TabCount - 1];

		v.SelectedTab = v._OutputPage;
		v.SelectedTab = pinned;
		Assert.That(v.CloseSelected(), Is.True);
		Assert.That(v.SelectedTab, Is.SameAs(v._OutputPage));

		v.SelectedTab = v._TablePages[0];
		v.SelectedTab = v._LogPage;
		Assert.That(v.CloseSelected(), Is.True);
		Assert.That(v.SelectedTab, Is.SameAs(v._TablePages[0]));
	}


	/// <summary>Tests opening, changing and saving scripts.</summary>
	[Test]
	public void SqlWindow_Scripts()
	{
		_SqlWindow a = _Open();
		string path = _WriteScript("SELECT 1;\r\n"u8.ToArray());
		string name = Path.GetFileName(path);

		Assert.That(a._IsModified, Is.False);
		a._SqlEditor.Text = "  \n";
		Assert.That(a._IsModified, Is.False);
		Assert.That(a._Page._IsBlank, Is.True);
		Assert.That(a._OpenScript(path), Is.True);
		Assert.That(a._Pages.Count(), Is.EqualTo(1));
		Assert.That(a._SqlEditor.Text, Is.EqualTo("SELECT 1;\n"));
		Assert.That(a._ScriptPath, Is.EqualTo(path));
		Assert.That(a._IsModified, Is.False);
		Assert.That(a.Text, Is.EqualTo($"Test ({name}) - rqoon"));
		Assert.That(a._Page.Text.TrimEnd(), Is.EqualTo(name));
		Assert.That(_Program._FindScriptWindow(path), Is.SameAs(a));

		a._SqlEditor.Text = "SELECT 2;\n";
		Assert.That(a._IsModified, Is.True);
		Assert.That(a.Text, Is.EqualTo($"Test ({name}*) - rqoon"));
		Assert.That(a._Page.Text.TrimEnd(), Is.EqualTo(name + "*"));
		a._SqlEditor.Text = "SELECT 1;\n";
		Assert.That(a._IsModified, Is.False);

		a._SqlEditor.Text = "SELECT 3;\n";
		a._SaveAnswer = DialogResult.Cancel;
		Assert.That(a._ConfirmSave(), Is.False);
		a._SaveAnswer = DialogResult.Yes;
		Assert.That(a._ConfirmSave(), Is.True);
		Assert.That(File.ReadAllText(path), Is.EqualTo("SELECT 3;\r\n"));
		Assert.That(a._IsModified, Is.False);

		string other = _WriteScript([]);
		Assert.That(a._SaveScript(other), Is.True);
		Assert.That(a._ScriptPath, Is.EqualTo(other));
		Assert.That(File.ReadAllText(other), Is.EqualTo("SELECT 3;\r\n"));
		Assert.That(_Program._FindScriptWindow(path), Is.Null);

		Assert.That(a._OpenScript(path), Is.True);
		Assert.That(a._Pages.Count(), Is.EqualTo(2));
		Assert.That(a._ScriptPath, Is.EqualTo(path));
		Assert.That(a._FindPage(other), Is.Not.Null);

		File.WriteAllText(path, "SELECT 5;\r\n");
		Assert.That(a._ReopenScript(path), Is.True);
		Assert.That(a._ScriptPath, Is.EqualTo(path));
		Assert.That(a._SqlEditor.Text, Is.EqualTo("SELECT 5;\n"));
		a._SqlEditor.Text = "SELECT 6;\n";
		a._ReloadAnswer = DialogResult.No;
		Assert.That(a._ReopenScript(path), Is.True);
		Assert.That(a._SqlEditor.Text, Is.EqualTo("SELECT 6;\n"));
		a._ReloadAnswer = DialogResult.Yes;
		Assert.That(a._ReopenScript(path), Is.True);
		Assert.That(a._SqlEditor.Text, Is.EqualTo("SELECT 5;\n"));
		Assert.That(a._IsModified, Is.False);

		_SqlWindow b = _Open();
		Assert.That(b._SelectScript(path), Is.False);
		Assert.That(b._ReopenScript(path), Is.False);
		Assert.That(a._SelectScript(other), Is.True);
		Assert.That(a._ScriptPath, Is.EqualTo(other));
	}


	/// <summary>Tests the script tabs: names, results per tab, closing and the tab selected after closing.</summary>
	[Test]
	public void SqlWindow_Tabs()
	{
		_SqlWindow a = _Open();
		_ScriptPage first = a._Page;

		Assert.That(first._Title, Is.EqualTo("Script 1"));
		a._SqlEditor.Text = "SELECT 1 AS one;";
		Assert.That(a.Text, Is.EqualTo("Test (Script 1*) - rqoon"));

		_ScriptPage second = a._NewTab();
		Assert.That(second._Title, Is.EqualTo("Script 2"));
		Assert.That(a._Page, Is.SameAs(second));
		Assert.That(a.Text, Is.EqualTo("Test (Script 2) - rqoon"));
		Assert.That(second._Results.Visible, Is.True);
		Assert.That(first._Results.Visible, Is.False);

		Assert.That(_Await(a._RunAsync("SELECT 2 AS two;")), Is.Not.Null);
		Assert.That(second._Results.TableCount, Is.EqualTo(1));
		Assert.That(first._Results.TableCount, Is.EqualTo(0));

		_ScriptPage third = a._NewTab();
		Assert.That(third._Title, Is.EqualTo("Script 3"));
		Assert.That(_Await(a._CloseTabAsync(second)), Is.True);
		Assert.That(second.IsDisposed, Is.True);
		Assert.That(a._Page, Is.SameAs(third));
		Assert.That(third._Results.Visible, Is.True);

		_ScriptPage fourth = a._NewTab();
		Assert.That(fourth._Title, Is.EqualTo("Script 2"));

		a._Page = first;
		Assert.That(a.Text, Is.EqualTo("Test (Script 1*) - rqoon"));
		_Settings._AskSave = _SavePrompt.ALWAYS;
		try
		{
			a._SaveAnswer = DialogResult.Cancel;
			Assert.That(_Await(a._CloseTabAsync(first)), Is.False);
			Assert.That(a._Pages, Does.Contain(first));
			a._SaveAnswer = DialogResult.No;
			Assert.That(_Await(a._CloseTabAsync(first)), Is.True);
		}
		finally { _Settings._AskSave = _SavePrompt.FILES; }
		Assert.That(a._Page, Is.SameAs(fourth));

		Assert.That(_Await(a._CloseTabAsync(third)), Is.True);
		Assert.That(_Await(a._CloseTabAsync(fourth)), Is.True);
		Assert.That(a._Pages.Count(), Is.EqualTo(1));
		Assert.That(a._Page, Is.Not.SameAs(fourth));
		Assert.That(a._Page._Title, Is.EqualTo("Script 1"));
		Assert.That(a.Text, Is.EqualTo("Test (Script 1) - rqoon"));
	}


	/// <summary>Tests the info bar below the editor: position, selection, statement, size and format.</summary>
	[Test]
	public void SqlWindow_InfoBar()
	{
		_SqlWindow a = _Open();
		_ScriptInfoBar info = a._Page._Info;

		a._SqlEditor.Text = "SELECT 1;\n\tSELECT 2;";
		a._SqlEditor.Select(14, 0);
		info._Update();
		Assert.That(info._LabelPosition.Text, Is.EqualTo("Ln 2, Col 8"));
		Assert.That(info._LabelSelection.Visible, Is.False);
		Assert.That(info._LabelStatement.Text, Is.EqualTo("Statement 2 of 2"));
		Assert.That(info._LabelSize.Text, Is.EqualTo("2 lines, 20 characters"));
		Assert.That(info._LabelEncoding.Text, Is.EqualTo("UTF-8"));
		Assert.That(info._LabelNewLine.Text, Is.EqualTo("CRLF"));

		a._SqlEditor.Select(0, 12);
		Assert.That(_WaitFor(() => info._LabelSelection.Text == "12 selected (2 lines)"), Is.True);
		Assert.That(info._LabelPosition.Text, Is.EqualTo("Ln 1, Col 1"));
		Assert.That(info._LabelStatement.Text, Is.EqualTo("Statement 1 of 2"));

		a._SqlEditor.Select(3, 2);
		info._Update();
		Assert.That(info._LabelSelection.Text, Is.EqualTo("2 selected"));

		Assert.That(a._OpenScript(_WriteScript([0xEF, 0xBB, 0xBF, .. "SELECT 1;\nSELECT 2;\n"u8.ToArray()])), Is.True);
		info = a._Page._Info;
		Assert.That(info._LabelEncoding.Text, Is.EqualTo("UTF-8 BOM"));
		Assert.That(info._LabelNewLine.Text, Is.EqualTo("LF"));
		Assert.That(info._LabelSize.Text, Is.EqualTo("3 lines, 20 characters"));

		Assert.That(_ScriptInfoBar._GetEncodingName(new System.Text.UnicodeEncoding(true, true)), Is.EqualTo("UTF-16 BE"));
		Assert.That(_ScriptInfoBar._GetEncodingName(System.Text.Encoding.Latin1), Is.EqualTo("ANSI 28591"));
	}


	/// <summary>Tests the setting which scripts are asked to be saved, and saving several scripts with one answer.</summary>
	[Test]
	public void SqlWindow_AskSave()
	{
		_SqlWindow a = _Open();
		string one = _WriteScript("SELECT 1;"u8.ToArray());
		string two = _WriteScript("SELECT 2;"u8.ToArray());

		Assert.That(_Settings._AskSave, Is.EqualTo(_SavePrompt.FILES));
		a._SqlEditor.Text = "SELECT 0;";
		a._SaveAnswer = DialogResult.Cancel;
		Assert.That(a._ConfirmSave(), Is.True);

		Assert.That(a._OpenScript(one), Is.True);
		a._SqlEditor.Text = "SELECT 11;";
		Assert.That(a._OpenScript(two), Is.True);
		a._SqlEditor.Text = "SELECT 22;";
		Assert.That(a._Pages.Count(), Is.EqualTo(3));
		Assert.That(a._ConfirmSave(), Is.False);

		a._SaveAnswer = DialogResult.Yes;
		Assert.That(a._ConfirmSave(), Is.True);
		Assert.That(File.ReadAllText(one), Is.EqualTo("SELECT 11;"));
		Assert.That(File.ReadAllText(two), Is.EqualTo("SELECT 22;"));
		Assert.That(a._Pages.Count(m => m._Modified), Is.EqualTo(1));

		a._SqlEditor.Text = "SELECT 33;";
		a._SaveAnswer = DialogResult.Cancel;
		_Settings._AskSave = _SavePrompt.NEVER;
		try
		{
			Assert.That(a._ConfirmSave(), Is.True);
			_Settings._AskSave = _SavePrompt.ALWAYS;
			Assert.That(a._ConfirmSave(), Is.False);
		}
		finally { _Settings._AskSave = _SavePrompt.FILES; }
		Assert.That(File.ReadAllText(two), Is.EqualTo("SELECT 22;"));
	}


	/// <summary>Tests the sessions of the script tabs: own connections, transactions and transaction modes, and scripts running at
	///          the same time.</summary>
	[Test]
	public void SqlWindow_TabSessions()
	{
		_SqlWindow a = _Open();
		_ScriptPage first = a._Page;

		Assert.That(first._Provider, Is.Not.Null);
		Assert.That(first._Provider, Is.Not.SameAs(a._Provider));
		Assert.That(first._Provider!.Id, Is.EqualTo(_Connection.Id));
		Assert.That(first._Provider.State, Is.EqualTo(DbProviderState.CLOSED));

		Assert.That(_Await(a._RunAsync("CREATE TABLE t (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(first._Provider.State, Is.EqualTo(DbProviderState.OPEN));
		a._SetMode(SqlTransactionMode.MANUAL);
		Assert.That(_Await(a._RunAsync("INSERT INTO t VALUES (1);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(a._HasChanges, Is.True);

		_ScriptPage second = a._NewTab();
		Assert.That(second._Provider, Is.Not.SameAs(first._Provider));
		Assert.That(a._Mode, Is.EqualTo(SqlTransactionMode.AUTO_COMMIT));
		Assert.That(a._HasTransaction, Is.False);
		Assert.That(a._HasChanges, Is.False);

		Task<SqlRun?> task = a._RunAsync("WITH RECURSIVE c(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM c) SELECT COUNT(*) FROM c;");
		Assert.That(_WaitFor(() => a._IsRunning), Is.True);

		a._Page = first;
		Assert.That(a._IsRunning, Is.False);
		Assert.That(a._Mode, Is.EqualTo(SqlTransactionMode.MANUAL));
		Assert.That(a._HasChanges, Is.True);
		Assert.That(_Await(a._RunAsync("SELECT COUNT(*) FROM t;"))!.Tables[0].Rows[0][0], Is.EqualTo(1L));
		Assert.That(_Await(a._RollbackAsync()), Is.True);
		Assert.That(a._HasChanges, Is.False);

		a._Page = second;
		Assert.That(a._Cancel(), Is.True);
		Assert.That(_WaitFor(() => task.IsCompleted), Is.True);
		Assert.That(task.Result!.IsCancelled, Is.True);

		IDbProvider p = second._Provider!;
		Assert.That(_Await(a._CloseTabAsync(second)), Is.True);
		Assert.That(second._Provider, Is.Null);
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
		Assert.That(first._Provider.State, Is.EqualTo(DbProviderState.OPEN));
	}


	/// <summary>Tests that successful DDL statements refresh the explorers of all windows with the connection.</summary>
	[Test]
	public void SqlWindow_AutoRefresh()
	{
		_SqlWindow a = _Open();
		_SqlWindow b = _Open();

		async Task<string[]> namesAsync(IDbProvider p)
		{
			return (await (await p.Catalog.Items[0].GetChildrenAsync())[0].GetChildrenAsync()).Select(m => m.Name).ToArray();
		}
		string[] tables(_SqlWindow w) => _Await(namesAsync(w._Provider!));

		string diagnose(_SqlWindow w)
		{
			bool same = ReferenceEquals(w._ExplorerCatalog, w._Provider!.Catalog);

			IDbProvider fresh = _Connection.Clone();
			string freshTables;
			try
			{
				freshTables = string.Join(" ", _Await(openAndReadAsync()));
			}
			finally { _Await(disposeAsync()); }

			async Task<string[]> openAndReadAsync()
			{
				await fresh.OpenAsync();
				return await namesAsync(fresh);
			}
			async Task<bool> disposeAsync()
			{
				await fresh.DisposeAsync();
				return true;
			}

			w._Provider!.Catalog.Invalidate();
			return $"{w._ExplorerState}; explorer catalog is provider catalog: {same}; new connection: {freshTables}; after invalidating: {string.Join(" ", tables(w))}";
		}

		Assert.That(tables(b), Does.Not.Contain("t1"));
		Assert.That(_Await(a._RunAsync("CREATE TABLE t1 (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(tables(a), Does.Contain("t1"));
		Assert.That(tables(b), Does.Contain("t1"));
		Assert.That(ReferenceEquals(a._ExplorerCatalog, a._Provider!.Catalog), Is.True, () => a._ExplorerState);
		Assert.That(ReferenceEquals(b._ExplorerCatalog, b._Provider!.Catalog), Is.True, () => b._ExplorerState);

		a._SetMode(SqlTransactionMode.MANUAL);
		Assert.That(_Await(a._RunAsync("CREATE TABLE t2 (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
		Assert.That(a._Page._HasTransaction, Is.True);
		Assert.That(tables(b), Does.Not.Contain("t2"));
		int refreshes = b._AutoRefreshes;
		Assert.That(_Await(a._CommitAsync()), Is.True);
		Assert.That(a._Page._HasTransaction, Is.False);
		Assert.That(b._AutoRefreshes, Is.EqualTo(refreshes + 1), "The explorer of the other window has not been refreshed.");
		string[] names = tables(a);
		Assert.That(names, Does.Contain("t2"), () => diagnose(a));
		Assert.That(tables(b), Does.Contain("t2"));
		a._SetMode(SqlTransactionMode.AUTO_COMMIT);

		_Settings._AutoRefresh = false;
		try
		{
			Assert.That(_Await(a._RunAsync("CREATE TABLE t3 (a INTEGER);"))!.ErrorCount, Is.EqualTo(0));
			Assert.That(tables(b), Does.Not.Contain("t3"));
		}
		finally { _Settings._AutoRefresh = true; }
	}


	/// <summary>Tests that a window without a connection executes nothing.</summary>
	[Test]
	public void SqlWindow_RunWithoutConnection()
	{
		_SqlWindow a = _Show(null);

		Assert.That(_Await(a._RunAsync("SELECT 1;")), Is.Null);
		Assert.That(a._IsRunning, Is.False);
		_Close(a);
	}


	/// <summary>Tests recording statements in the history and the history tab: filter, preview, inserting into the editor,
	///          deleting, clearing, the position of new script tabs and hiding the tab.</summary>
	[Test]
	public void SqlWindow_History()
	{
		_SqlWindow a = _Open();
		_HistoryPage h = a._HistoryPage;
		TabControl tabs = (TabControl) h.Parent!;
		SqlHistory history = a._StatementHistoryForTest!;

		Assert.That(a._HistoryVisible, Is.True);
		Assert.That(history, Is.Not.Null);
		Assert.That(tabs.TabPages[tabs.TabCount - 2], Is.SameAs(h));
		Assert.That(tabs.TabPages[tabs.TabCount - 1], Is.SameAs(a._FavoritesPage));

		a._SqlEditor.Text = "CREATE TABLE t (a INTEGER);\nINSERT INTO t VALUES (1);\nSELECT * FROM missing;";
		_Await(a._ExecuteAsync());
		_Await(a._RunAsync("SELECT * FROM t", record: false));
		_Await(history.FlushAsync());

		IReadOnlyList<SqlHistoryEntry> all = _Await(history.SearchAsync());
		Assert.That(all.Select(m => m.Text), Is.EqualTo(new[] { "SELECT * FROM missing", "INSERT INTO t VALUES (1)", "CREATE TABLE t (a INTEGER)" }));
		Assert.That(all[0].Succeeded, Is.False);

		_ScriptPage first = a._Page;
		tabs.SelectedTab = h;
		Assert.That(_WaitFor(() => h._Entries.Count == 3), Is.True);
		Assert.That(a._Page, Is.SameAs(first));
		Assert.That(h._MessageText, Is.Empty);

		h._FilterText = "insert";
		Assert.That(_WaitFor(() => h._Entries.Count == 1), Is.True);
		h._Select(0);
		h._ShowPreview(0);
		Assert.That(h._PreviewVisible, Is.True);
		Assert.That(h._Preview.Text, Is.EqualTo("INSERT INTO t VALUES (1)"));
		h._HidePreview();
		Assert.That(h._PreviewVisible, Is.False);
		h._TogglePreview();
		Assert.That(h._PreviewVisible, Is.True);
		h._TogglePreview();
		Assert.That(h._PreviewVisible, Is.False);

		first._Editor.Text = string.Empty;
		h._InsertSelected();
		Assert.That(tabs.SelectedTab, Is.SameAs(first));
		Assert.That(first._Editor.Text, Is.EqualTo("INSERT INTO t VALUES (1);\n"));

		_ScriptPage second = a._NewTab();
		Assert.That(tabs.TabPages.IndexOf(second), Is.EqualTo(1));
		Assert.That(tabs.TabPages[tabs.TabCount - 2], Is.SameAs(h));

		tabs.SelectedTab = h;
		h._FilterText = string.Empty;
		Assert.That(_WaitFor(() => h._Entries.Count == 3), Is.True);
		Assert.That(h._GetScript(h._Entries), Is.EqualTo("CREATE TABLE t (a INTEGER);\nINSERT INTO t VALUES (1);\nSELECT * FROM missing;\n"));

		h._Select(0);
		_Await(h._DeleteSelectedAsync());
		Assert.That(h._Entries.Select(m => m.Text), Is.EqualTo(new[] { "INSERT INTO t VALUES (1)", "CREATE TABLE t (a INTEGER)" }));

		_Await(h._ClearAsync());
		Assert.That(h._Entries, Is.Empty);
		Assert.That(h._MessageText, Is.Not.Empty);

		a._HistoryVisible = false;
		Assert.That(tabs.TabPages.Contains(h), Is.False);
		Assert.That(tabs.SelectedTab, Is.InstanceOf<_ScriptPage>());
		a._HistoryVisible = true;
		Assert.That(tabs.TabPages[tabs.TabCount - 2], Is.SameAs(h));
		Assert.That(tabs.TabPages[tabs.TabCount - 1], Is.SameAs(a._FavoritesPage));
	}


	/// <summary>Tests the favorites tab: adding, sorting, filtering, inserting into the editor, renaming, deleting, the position
	///          of the tab and hiding it.</summary>
	[Test]
	public void SqlWindow_Favorites()
	{
		_SqlWindow a = _Open();
		_FavoritesPage f = a._FavoritesPage;
		TabControl tabs = (TabControl) f.Parent!;
		SqlFavorites favorites = a._StatementFavoritesForTest!;

		Assert.That(a._FavoritesVisible, Is.True);
		Assert.That(favorites, Is.Not.Null);
		Assert.That(favorites.IsEncrypted, Is.False);
		Assert.That(tabs.TabPages[tabs.TabCount - 1], Is.SameAs(f));

		SqlFavorite? one = _Await(a._AddToFavoritesAsync("  SELECT 1  ", false));
		Assert.That(one, Is.Not.Null);
		Assert.That(one!.Text, Is.EqualTo("SELECT 1"));
		Assert.That(_Await(a._AddToFavoritesAsync(" ", false)), Is.Null);
		_Await(favorites.AddAsync("SELECT * FROM t\nWHERE a = 1", "Alpha"));

		_ScriptPage first = a._Page;
		tabs.SelectedTab = f;
		Assert.That(_WaitFor(() => f._Entries.Count == 2), Is.True);
		Assert.That(f._Entries.Select(m => m.DisplayName), Is.EqualTo(new[] { "Alpha", "SELECT 1" }));
		Assert.That(a._Page, Is.SameAs(first));
		Assert.That(f._MessageText, Is.Empty);

		f._FilterText = "where";
		Assert.That(_WaitFor(() => f._Entries.Count == 1), Is.True);
		f._Select(0);
		f._ShowPreview(0);
		Assert.That(f._Preview.Text, Is.EqualTo("SELECT * FROM t\nWHERE a = 1"));
		f._HidePreview();

		first._Editor.Text = string.Empty;
		f._InsertSelected();
		Assert.That(tabs.SelectedTab, Is.SameAs(first));
		Assert.That(first._Editor.Text, Is.EqualTo("SELECT * FROM t\nWHERE a = 1;\n"));

		tabs.SelectedTab = f;
		f._FilterText = string.Empty;
		Assert.That(_WaitFor(() => f._Entries.Count == 2), Is.True);
		Assert.That(_Await(f._UpdateAsync(f._Entries[1], "SELECT 1 + 1", "Eins")), Is.True);
		Assert.That(f._Entries.Select(m => m.DisplayName), Is.EqualTo(new[] { "Alpha", "Eins" }));
		Assert.That(f._SelectedEntries.Single().Name, Is.EqualTo("Eins"));
		Assert.That(f._CanEdit, Is.True);

		f._Select(0);
		_Await(f._DeleteSelectedAsync());
		Assert.That(f._Entries.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 1 + 1" }));

		f._Select(0);
		_Await(f._DeleteSelectedAsync());
		Assert.That(f._Entries, Is.Empty);
		Assert.That(f._MessageText, Is.Not.Empty);

		a._FavoritesVisible = false;
		Assert.That(tabs.TabPages.Contains(f), Is.False);
		Assert.That(tabs.SelectedTab, Is.InstanceOf<_ScriptPage>());
		a._HistoryVisible = false;
		a._FavoritesVisible = true;
		a._HistoryVisible = true;
		Assert.That(tabs.TabPages[tabs.TabCount - 2], Is.SameAs(a._HistoryPage));
		Assert.That(tabs.TabPages[tabs.TabCount - 1], Is.SameAs(f));
	}


	/// <summary>Tests that the commands of Tools &gt; History and Tools &gt; Favorites are enabled only while their tab is selected,
	///          and that they do nothing otherwise.</summary>
	[Test]
	public void SqlWindow_ToolsMenus()
	{
		_SqlWindow a = _Open();
		_HistoryPage h = a._HistoryPage;
		_FavoritesPage f = a._FavoritesPage;
		TabControl tabs = (TabControl) h.Parent!;

		static string[] enabled(ToolStripMenuItem menu)
		{
			return menu.DropDownItems.OfType<ToolStripMenuItem>().Where(m => m.Enabled).Select(m => m.Name ?? string.Empty).ToArray();
		}

		_Await(a._RunAsync("SELECT 1;"));
		_Await(a._StatementHistoryForTest!.FlushAsync());
		_Await(a._AddToFavoritesAsync("SELECT 2", false));

		tabs.SelectedTab = h;
		Assert.That(_WaitFor(() => h._Entries.Count == 1), Is.True);
		h._Select(0);
		tabs.SelectedTab = f;
		Assert.That(_WaitFor(() => f._Entries.Count == 1), Is.True);
		f._Select(0);

		ToolStripMenuItem history = a._ToolsHistoryMenuForTest;
		ToolStripMenuItem favorites = a._ToolsFavoritesMenuForTest;

		tabs.SelectedTab = a._Page;
		a._UpdateToolsHistory();
		a._UpdateToolsFavorites();
		Assert.That(enabled(history), Is.Empty);
		Assert.That(enabled(favorites), Is.Empty);

		tabs.SelectedTab = h;
		a._UpdateToolsHistory();
		a._UpdateToolsFavorites();
		Assert.That(enabled(history), Has.Length.EqualTo(4));
		Assert.That(enabled(favorites), Is.Empty);

		tabs.SelectedTab = f;
		a._UpdateToolsHistory();
		a._UpdateToolsFavorites();
		Assert.That(enabled(history), Is.Empty);
		Assert.That(enabled(favorites), Has.Length.EqualTo(3));

		f._Select();
		a._UpdateToolsFavorites();
		Assert.That(enabled(favorites), Is.Empty);
		_Close(a);
	}


	/// <summary>Tests the list that recalls favorites and statements of the history in the editor (Ctrl+Alt+Space).</summary>
	[Test]
	public void SqlWindow_Recall()
	{
		_SqlWindow a = _Open();
		_Recall r = a._RecallForTest;
		r._IgnoreFocusForTest = true;
		SqlHistory history = a._StatementHistoryForTest!;
		SqlFavorites favorites = a._StatementFavoritesForTest!;
		SqlEditor e = a._SqlEditor;

		e.Text = "CREATE TABLE orders (a INTEGER);\nINSERT INTO orders VALUES (1);\nSELECT a FROM orders;";
		_Await(a._ExecuteAsync());
		_Await(history.FlushAsync());
		_Await(favorites.AddAsync("SELECT * FROM orders WHERE a > 0", "Open Orders"));

		e.Text = "SELECT 1;\nsel ord";
		e.Select(e.TextLength, 0);
		_Await(a._RecallAsync());
		Assert.That(r._IsOpen, Is.True, r._CloseReason ?? string.Empty);
		Assert.That(r._CurrentPattern, Is.EqualTo("sel ord"));
		Assert.That(r._Entries.Select(m => m.Kind), Is.EqualTo(new[] { SqlRecallKind.FAVORITE, SqlRecallKind.HISTORY }),
					string.Join(" | ", r._Entries.Select(m => $"{m.Kind} {m.Score} {m.Text}")));
		Assert.That(r._Entries[1].Text, Is.EqualTo("SELECT a FROM orders"));

		e.Select(e.TextLength - 4, 0);
		Assert.That(r._CurrentPattern, Is.EqualTo("sel"));

		e.Select(e.TextLength - 3, 0);
		Assert.That(r._IsOpen, Is.True, r._CloseReason ?? string.Empty);
		Assert.That(r._CurrentPattern, Is.EqualTo("sel "));

		e.Select(e.TextLength, 0);
		Assert.That(r._ProcessKey(Keys.Down), Is.True);
		Assert.That(r._SelectedIndex, Is.EqualTo(1));
		Assert.That(r._ProcessKey(Keys.Tab), Is.True);
		Assert.That(r._IsOpen, Is.False);
		Assert.That(e.Text, Is.EqualTo("SELECT 1;\nSELECT a FROM orders;"));
		e.Undo();
		Assert.That(e.Text, Is.EqualTo("SELECT 1;\nsel ord"));

		e.Text = "SELECT 1;\nopen;\nSELECT 2;";
		e.Select(e.Text.IndexOf("open;") + 4, 0);
		_Await(a._RecallAsync());
		Assert.That(r._Entries.First().Name, Is.EqualTo("Open Orders"));
		Assert.That(r._ProcessKey(Keys.Enter), Is.True);
		Assert.That(e.Text, Is.EqualTo("SELECT 1;\nSELECT * FROM orders WHERE a > 0;\nSELECT 2;"));

		e.Text = "SELECT 1;\n";
		e.Select(e.TextLength, 0);
		_Await(a._RecallAsync());
		Assert.That(r._IsOpen, Is.True, r._CloseReason ?? string.Empty);
		Assert.That(r._CurrentPattern, Is.Empty);
		Assert.That(r._Entries.Count, Is.EqualTo(4));
		Assert.That(r._ProcessKey(Keys.Escape), Is.True);
		Assert.That(r._IsOpen, Is.False);
		Assert.That(r._ProcessKey(Keys.Escape), Is.False);

		_Await(a._RecallAsync());
		e.Select(0, 0);
		Assert.That(r._IsOpen, Is.False);

		e.Select(e.TextLength, 0);
		_Await(a._RecallAsync());
		Assert.That(r._ProcessKey(Keys.Enter), Is.True);
		Assert.That(e.Text, Is.EqualTo("SELECT 1;\nSELECT * FROM orders WHERE a > 0;"));

		e.Text = "zzzz";
		e.Select(e.TextLength, 0);
		_Await(a._RecallAsync());
		Assert.That(r._Entries, Is.Empty);
		Assert.That(r._ProcessKey(Keys.Tab), Is.False);
		Assert.That(r._IsOpen, Is.False);
	}


	/// <summary>Tests that no history is recorded for a connection without history.</summary>
	[Test]
	public void SqlWindow_HistoryOff()
	{
		_Connection.HistoryMode = DbHistoryMode.NONE;
		_SqlWindow a = _Open();

		Assert.That(a._StatementHistoryForTest, Is.Null);
		Assert.That(a._HistoryPage._History, Is.Null);
		Assert.That(a._HistoryPage._MessageText, Does.Contain("Test"));

		Assert.That(_Await(a._RunAsync("SELECT 1")), Is.Not.Null);
		_Pump();
		Assert.That(_Await(_Program._HistoryStore.OpenAsync(_Connection.Id).ContinueWith(m => m.Result.SearchAsync()).Unwrap()), Is.Empty);
	}


	/// <summary>Tests the bind variables of a window: the tab and its position, editing in the grid, sharing between script tabs,
	///          <c>/set</c> and <c>/unset</c> in the tab, asking before executing, the prefixes, "Add from Script" and the run log.</summary>
	[Test]
	public void SqlWindow_BindVariables()
	{
		_SqlWindow a = _Open();
		_BindVariablesPage b = a._BindVariablesPage;
		TabControl tabs = (TabControl) b.Parent!;
		SqlBindVariables v = a._WindowBindVariables;

		Assert.That(a._BindVariablesVisible, Is.True);
		Assert.That(tabs.TabPages[tabs.TabCount - 3], Is.SameAs(b));
		Assert.That(b._Language, Is.Not.Null);
		Assert.That(b._CheckedPrefixes, Is.EqualTo(":@$"));
		Assert.That(a._Page._Interpreter!.BindVariables, Is.SameAs(v));

		b._Ask = _BindAsk.NEVER;
		Assert.That(_Await(a._RunAsync("SELECT :x;")), Is.Null);
		Assert.That(a._StatusText, Does.EndWith(": x"));
		Assert.That(tabs.SelectedTab, Is.InstanceOf<_ScriptPage>());

		DataGridViewRow row = b._Grid._AddRow("x", null);
		Assert.That(v.Contains("x"), Is.False);
		b._Grid._SetEntry(row, SqlBindType.AUTO, "42");
		Assert.That(v["x"]?.Value, Is.EqualTo(42L));

		SqlRun run = _Await(a._RunAsync("SELECT :x, @x;"))!;
		Assert.That(run.Tables[0].Rows[0], Is.EqualTo(new object?[] { 42L, 42L }));
		Assert.That(run.Results.OfType<SqlStatementStarted>().Single().BindValues.Select(m => m.Name), Is.EqualTo(new[] { "x" }));

		_ScriptPage second = a._NewTab();
		Assert.That(tabs.TabPages.IndexOf(second), Is.EqualTo(1));
		Assert.That(tabs.TabPages[tabs.TabCount - 3], Is.SameAs(b));
		Assert.That(second._Interpreter!.BindVariables, Is.SameAs(v));

		run = _Await(a._RunAsync("/set y = :x + 1"))!;
		Assert.That(run.ErrorCount, Is.Zero);
		Assert.That(v["y"]?.Value, Is.EqualTo(43L));
		Assert.That(_WaitFor(() => b._Grid._Names.Contains("y")), Is.True);

		run = _Await(a._RunAsync("/unset x"))!;
		Assert.That(_WaitFor(() => !b._Grid._Names.Contains("x")), Is.True);

		b._Ask = _BindAsk.MISSING;
		int asked = 0;
		a._BindDialogForTest = dlg =>
		{
			asked++;
			Assert.That(dlg._Grid._Names, Is.EqualTo(new[] { "y", "z" }));
			Assert.That(dlg._Accept(), Is.False);
			Assert.That(dlg._ErrorText, Is.Not.Empty);

			dlg._Grid._SetEntry(dlg._Grid._EntryRows.Last(), SqlBindType.TEXT, "abc");
			Assert.That(dlg._Accept(), Is.True);
			return dlg.DialogResult;
		};
		run = _Await(a._RunAsync("SELECT :y, :z;"))!;
		Assert.That(asked, Is.EqualTo(1));
		Assert.That(run.Tables[0].Rows[0], Is.EqualTo(new object?[] { 43L, "abc" }));
		Assert.That(v["z"]?.Type, Is.EqualTo(SqlBindType.TEXT));
		Assert.That(_WaitFor(() => b._Grid._Names.Contains("z")), Is.True);

		Assert.That(_Await(a._RunAsync("SELECT :z;")), Is.Not.Null);
		Assert.That(_Await(a._RunAsync("/set w = 1\nSELECT :w;")), Is.Not.Null);
		Assert.That(asked, Is.EqualTo(1));

		b._Ask = _BindAsk.ALWAYS;
		a._BindDialogForTest = dlg =>
		{
			asked++;
			return DialogResult.Cancel;
		};
		Assert.That(_Await(a._RunAsync("SELECT :z;")), Is.Null);
		Assert.That(asked, Is.EqualTo(2));
		Assert.That(_Await(a._RunAsync("SELECT 1;")), Is.Not.Null);
		Assert.That(asked, Is.EqualTo(2));
		a._BindDialogForTest = null;
		b._Ask = _BindAsk.NEVER;

		b._CheckPrefix('@', false);
		Assert.That(v.Prefixes, Is.EqualTo(":$"));
		Assert.That(a._Page._Interpreter!.GetBindVariableNames("SELECT @q, :z"), Is.EqualTo(new[] { "z" }));
		b._CheckPrefix('@', true);
		Assert.That(v.Prefixes, Is.Null);

		a._Page._Editor.Text = "SELECT :a, :z, @b;";
		Assert.That(a._AddBindVariablesFromScript(), Is.EqualTo(2));
		Assert.That(b._Grid._Names, Does.Contain("a").And.Contain("b"));
		Assert.That(v.Contains("a"), Is.False);
		Assert.That(a._AddBindVariablesFromScript(), Is.Zero);

		tabs.SelectedTab = b;
		_Pump();
		b._Grid.CurrentCell = b._Grid._EntryRows.First(m => b._Grid._GetName(m) == "z").Cells[0];
		b._DeleteSelected();
		Assert.That(v.Contains("z"), Is.False);
		b._Clear();
		Assert.That(v.Count, Is.Zero);
		Assert.That(b._Grid._Names, Is.Empty);

		Assert.That(SqlResultView._GetBindText([SqlBindVariable.FromValue("id", 1), SqlBindVariable.FromValue("n", "it's"),
												 SqlBindVariable.FromValue("b", new byte[] { 0, 255 }), SqlBindVariable.FromValue("z", null)]),
					Is.EqualTo("id = 1, n = 'it''s', b = X'00FF', z = NULL"));

		a._BindVariablesVisible = false;
		Assert.That(tabs.TabPages.Contains(b), Is.False);
		a._BindVariablesVisible = true;
		Assert.That(tabs.TabPages[tabs.TabCount - 3], Is.SameAs(b));
		a._HistoryVisible = false;
		a._BindVariablesVisible = false;
		a._BindVariablesVisible = true;
		Assert.That(tabs.TabPages[tabs.TabCount - 2], Is.SameAs(b));
		a._HistoryVisible = true;
		Assert.That(tabs.TabPages[tabs.TabCount - 3], Is.SameAs(b));
	}


	/// <summary>Tests exporting the bind variables as a script of <c>/set</c> statements and importing them again: the types are
	///          kept, statements other than <c>/set</c> and <c>/unset</c> are left out.</summary>
	[Test]
	public void SqlWindow_BindVariablesExport()
	{
		_SqlWindow a = _Open();
		_BindVariablesPage b = a._BindVariablesPage;
		TabControl tabs = (TabControl) b.Parent!;
		SqlBindVariables v = a._WindowBindVariables;
		b._Ask = _BindAsk.NEVER;

		SqlRun run = _Await(a._RunAsync("/set (id, code, data, gone, r) = SELECT 42, '007', X'00FF', NULL, 1.5"))!;
		Assert.That(run.ErrorCount, Is.Zero);
		Assert.That(_WaitFor(() => b._Grid._Names.Count == 5), Is.True);
		b._Grid._AddRow("pending", null);

		const string SCRIPT = "/set code = '007'\n/set data = X'00FF'\n/set gone = NULL\n/set id = 42\n/set r = 1.5\n";
		Assert.That(b._GetScript(false), Is.EqualTo(SCRIPT));

		tabs.SelectedTab = b;
		_Pump();
		b._Grid.CurrentCell = b._Grid._EntryRows.First(m => b._Grid._GetName(m) == "id").Cells[2];
		Assert.That(b._GetScript(true), Is.EqualTo("/set id = 42\n"));

		string file = Path.Combine(Path.GetTempPath(), $"rqoon-test-{Guid.NewGuid():N}.sql");
		_Scripts.Add(file);
		b._Export(file, false);
		Assert.That(File.ReadAllText(file), Is.EqualTo(SCRIPT.Replace("\n", "\r\n")));

		b._Clear();
		Assert.That(v.Count, Is.Zero);

		Assert.That(_Await(a._ImportBindVariablesAsync("SELECT 1;\nDELETE FROM missing;")), Is.Null);
		Assert.That(a._StatusText, Does.Contain("/set"));

		run = _Await(a._ImportBindVariablesAsync("SELECT 1;\n" + File.ReadAllText(file) + "DELETE FROM missing;\n/unset r\n"))!;
		Assert.That(run.ErrorCount, Is.Zero);
		Assert.That(run.Results.OfType<SqlStatementStarted>().Count(), Is.EqualTo(6));
		Assert.That(v["code"]?.Value, Is.EqualTo("007"));
		Assert.That(v["data"]?.Value, Is.EqualTo(new byte[] { 0, 255 }));
		Assert.That(v["gone"]?.Type, Is.EqualTo(SqlBindType.NULL));
		Assert.That(v["id"]?.Value, Is.EqualTo(42L));
		Assert.That(v.Contains("r"), Is.False);
		Assert.That(_WaitFor(() => b._Grid._Names.Count == 4), Is.True);
	}

	/// <summary>Tests finding text in a SQL window: the editor, the output, the tables and the run log, in this order, wrapping at the
	///          end; Find Next without the find window and the suggested search text.</summary>
	[Test]
	public void SqlWindow_Find()
	{
		_SqlWindow a = _Open();
		SqlEditor editor = a._Page._Editor;
		editor.Text = "SELECT 'apple' AS fruit;\n-- apple pie";
		editor.Select(0, 0);
		a.ActiveControl = editor;

		_TextSearch search = new("apple", false, false, false);
		_SearchMatch? m = _Await(a._FindAsync(search, _SearchTargets.EDITOR, false));
		Assert.That((m?._Target._Kind, m?._Index, m?._Wrapped), Is.EqualTo((_SearchTargets.EDITOR, 8, false)));
		Assert.That((editor.SelectionStart, editor.SelectionLength), Is.EqualTo((8, 5)));

		m = _Await(a._FindAsync(search, _SearchTargets.EDITOR, false));
		Assert.That((m?._Index, m?._Wrapped), Is.EqualTo((28, false)));
		m = _Await(a._FindAsync(search, _SearchTargets.EDITOR, false));
		Assert.That((m?._Index, m?._Wrapped), Is.EqualTo((8, true)));
		m = _Await(a._FindAsync(search, _SearchTargets.EDITOR, true));
		Assert.That((m?._Index, m?._Wrapped), Is.EqualTo((28, true)));
		Assert.That(_Await(a._FindAsync(new _TextSearch("APPLE", true, false, false), _SearchTargets.EDITOR, false)), Is.Null);

		editor.Select(8, 5);
		a.ActiveControl = editor;
		Assert.That(a._GetSearchSuggestion(), Is.EqualTo("apple"));
		editor.Select(8, 20);
		Assert.That(a._GetSearchSuggestion(), Is.Null);

		SqlRun run = _Await(a._RunAsync("SELECT 'apple' AS fruit, 'pear' AS other UNION ALL SELECT 'banana', 'apple';"))!;
		Assert.That(run.ErrorCount, Is.Zero);
		_Pump();

		SqlResultView results = a._ResultView;
		m = _Await(a._FindAsync(search, (_SearchTargets.OUTPUT | _SearchTargets.TABLES), false));
		Assert.That(m?._Target._Kind, Is.EqualTo(_SearchTargets.OUTPUT));
		Assert.That(results.SelectedTab, Is.SameAs(results._OutputPage));

		for(int i = 0; (i < 10) && (m?._Target._Kind == _SearchTargets.OUTPUT); i++) { m = _Await(a._FindAsync(search, (_SearchTargets.OUTPUT | _SearchTargets.TABLES), false)); }
		Assert.That(m?._Target._Kind, Is.EqualTo(_SearchTargets.TABLES));
		Assert.That(results.SelectedTab, Is.SameAs(results._TablePages[0]));
		DataGridView grid = results._TablePages[0].Controls.OfType<DataGridView>().Single();
		Assert.That((grid.CurrentCell?.RowIndex, grid.CurrentCell?.ColumnIndex), Is.EqualTo((0, 0)));

		m = _Await(a._FindAsync(search, (_SearchTargets.OUTPUT | _SearchTargets.TABLES), false));
		Assert.That((grid.CurrentCell?.RowIndex, grid.CurrentCell?.ColumnIndex), Is.EqualTo((1, 1)));
		m = _Await(a._FindAsync(search, (_SearchTargets.OUTPUT | _SearchTargets.TABLES), false));
		Assert.That((m?._Target._Kind, m?._Wrapped), Is.EqualTo((_SearchTargets.OUTPUT, true)));

		m = _Await(a._FindAsync(new _TextSearch("banana", false, true, false), _SearchTargets.LOG, false));
		Assert.That(m?._Target._Kind, Is.EqualTo(_SearchTargets.LOG));
		Assert.That(results.SelectedTab, Is.SameAs(results._LogPage));
		Assert.That(results._LogPage.Controls.OfType<ListView>().Single().SelectedIndices.Cast<int>(), Is.EqualTo(new[] { m!._Unit }));

		Assert.That(_Await(a._FindAsync(search, _SearchTargets.NONE, false)), Is.Null);

		Assert.That(_Await(a._RunAsync("CREATE TABLE fruits (id INTEGER, apple_count INTEGER);"))!.ErrorCount, Is.Zero);
		CatalogTreeView explorer = a._ExplorerTree;
		Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "fruits")), Is.True);
		explorer.CollapseAll();
		explorer.SelectedNode = null;

		_TextSearch column = new("apple_count", false, false, false);
		m = _Await(a._FindAsync(column, _SearchTargets.EXPLORER, false));
		Assert.That(m?._Target._Kind, Is.EqualTo(_SearchTargets.EXPLORER));
		Assert.That(explorer.SelectedItem?.Name, Is.EqualTo("apple_count"));
		Assert.That(explorer.SelectedNode?.Parent?.IsExpanded, Is.True);

		m = _Await(a._FindAsync(new _TextSearch("fruits", false, true, false), (_SearchTargets.EDITOR | _SearchTargets.EXPLORER), false));
		Assert.That(explorer.SelectedItem?.Name, Is.EqualTo("fruits"));

		using(CancellationTokenSource cancel = new())
		{
			cancel.Cancel();
			Task<_SearchMatch?> task = a._FindAsync(new _TextSearch("no such text", false, false, false), _SearchTargets.EXPLORER, false, null, cancel.Token);
			Assert.That(_WaitFor(() => task.IsCompleted), Is.True);
			Assert.That(task.IsCanceled || task.IsFaulted, Is.True);
		}

		List<string> history = _Settings._FindHistory.ToList();
		_SearchTargets targets = _Settings._FindTargets;
		try
		{
			_Settings._FindTargets = _SearchTargets.EDITOR;
			_Settings._FindHistory.Clear();
			_Settings._FindHistory.Add("no such text");
			_Await(_FindWindow._FindNextAsync(a, false));
			Assert.That(a._StatusText, Does.Contain("no such text"));

			_Settings._FindHistory.Insert(0, "pie");
			_Await(_FindWindow._FindNextAsync(a, false));
			Assert.That(editor.SelectedText, Is.EqualTo("pie"));
		}
		finally
		{
			_Settings._FindHistory.Clear();
			_Settings._FindHistory.AddRange(history);
			_Settings._FindTargets = targets;
		}
	}


	/// <summary>Tests replacing text in the editor: the selected match, all matches in one step that can be undone, all matches in
	///          the selection, and regular expressions with groups.</summary>
	[Test]
	public void SqlWindow_Replace()
	{
		_SqlWindow a = _Open();
		SqlEditor editor = a._Page._Editor;
		editor.Text = "SELECT a, b FROM t WHERE a = 1;";
		editor.Select(0, 0);
		a.ActiveControl = editor;

		_TextSearch search = new("a", false, true, false);
		Assert.That(a._ReplaceCurrent(search, "x"), Is.False);

		_SearchMatch? m = _Await(a._FindAsync(search, _SearchTargets.EDITOR, false));
		Assert.That(m?._Index, Is.EqualTo(7));
		Assert.That(a._ReplaceCurrent(search, "x"), Is.True);
		Assert.That(editor.Text, Is.EqualTo("SELECT x, b FROM t WHERE a = 1;"));
		Assert.That((editor.SelectionStart, editor.SelectionLength), Is.EqualTo((8, 0)));

		Assert.That(a._ReplaceAll(search, "x", false), Is.EqualTo(1));
		Assert.That(editor.Text, Is.EqualTo("SELECT x, b FROM t WHERE x = 1;"));
		editor.Undo();
		Assert.That(editor.Text, Is.EqualTo("SELECT x, b FROM t WHERE a = 1;"));
		Assert.That(a._ReplaceAll(new _TextSearch("nothing", false, false, false), "x", false), Is.Zero);

		editor.Text = "a a a a";
		editor.Select(2, 3);
		Assert.That(a._ReplaceAll(search, "bb", true), Is.EqualTo(2));
		Assert.That(editor.Text, Is.EqualTo("a bb bb a"));
		Assert.That((editor.SelectionStart, editor.SelectionLength), Is.EqualTo((2, 5)));

		editor.Text = "me@host";
		Assert.That(a._ReplaceAll(new _TextSearch(@"(\w+)@(\w+)", false, false, true), "$2:$1", false), Is.EqualTo(1));
		Assert.That(editor.Text, Is.EqualTo("host:me"));
	}


	/// <summary>Tests the arguments rqoon passes to the shell: a connection of a file by its path, an ad-hoc connection by its
	///          provider and settings without secrets, and the script with the bind variables and the transaction mode.</summary>
	[Test]
	public void Shell_Arguments()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(Path.GetTempPath(), "shell args.rqoon"));
		SqliteProvider inFile = new() { Name = "Haupt", File = @"C:\data\a.db" };
		file.Root.AddFolder("Ordner").Add(inFile);

		List<string> args = _Shell._GetArguments(inFile, null);
		Assert.That(args.Take(2), Is.EqualTo(new[] { file.Path, "Ordner/Haupt" }));
		Assert.That(args, Does.Not.Contain("--provider").And.Not.Contain("--init"));

		SqliteProvider adHoc = new() { File = @"C:\data\b c.db", CreateIfMissing = true };
		args = _Shell._GetArguments(adHoc, "init.sql");
		Assert.That(args.Take(2), Is.EqualTo(new[] { "--provider", adHoc.Descriptor.Key }));
		Assert.That(args, Does.Contain(@"File=C:\data\b c.db"));
		Assert.That(args.TakeLast(3), Is.EqualTo(new[] { "--init", "init.sql", "--delete-init" }));
		foreach(DbProviderSetting i in adHoc.Descriptor.Settings.Where(m => m.IsSecret)) { Assert.That(args, Has.None.StartsWith(i.Name + "=")); }

		Assert.That(_Shell._GetArguments(null, null).Where(m => m != "--lang" && (Locale.Current is null || m != Locale.Current.Key)), Is.Empty);

		SqlBindVariables variables = new();
		variables.Set(SqlBindVariable.Parse("id", SqlBindType.AUTO, "42"), SqlBindVariable.Parse("name", SqlBindType.TEXT, "O'Brien"));
		Assert.That(_Shell._GetInitScript(SqliteLanguage.Instance, variables.ToList(), SqlTransactionMode.MANUAL),
					Is.EqualTo("/set id = 42\n/set name = 'O''Brien'\n/transactions on\n"));
		Assert.That(_Shell._GetInitScript(SqliteLanguage.Instance, [], SqlTransactionMode.AUTO_COMMIT), Is.Empty);
	}


	/// <summary>Tests the search target of a list: the columns that are searched and selecting a match.</summary>
	[Test]
	public void SearchTargets_List()
	{
		using ListView list = new() { View = View.Details };
		list.Columns.Add("a");
		list.Columns.Add("b");
		list.Columns.Add("c");
		list.Items.Add(new ListViewItem(["x", "one", "hidden"]));
		list.Items.Add(new ListViewItem(["y", "two", "three"]));
		_ = list.Handle;

		_TextSearch search = new("t", false, false, false);
		_SearchTarget target = _SearchTargetFactory._ForListView(list, _SearchTargets.LOG, [1, 2], null);
		Assert.That(target._Count, Is.EqualTo(2));
		Assert.That(target._GetUnitText(0), Is.EqualTo("one\nhidden"));

		_SearchMatch? m = search._Find([target], 0, false);
		Assert.That(m?._Unit, Is.EqualTo(1));
		target._SelectMatch(m!);
		Assert.That(list.SelectedIndices.Cast<int>(), Is.EqualTo(new[] { 1 }));
		Assert.That(target._Current, Is.EqualTo((1, 0, "two\nthree".Length)));
	}


	/// <summary>Tests the plug-in dialog: listing, enabling, adding and removing entries, the provider list.</summary>
	[Test]
	public void PlugInsDialog_List()
	{
		string dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		string plugins = Path.Combine(dir, "plugins");
		string list = Path.Combine(dir, "rqoon.plugins");
		const string SAMPLE = "Robbiblubber.Data.Databases.PlugIns.GuidSupport.dll";
		Directory.CreateDirectory(plugins);
		Directory.CreateDirectory(Path.Combine(dir, "user"));
		File.Copy(Path.Combine(AppContext.BaseDirectory, SAMPLE), Path.Combine(plugins, SAMPLE));
		string user = Path.Combine(dir, "user", SAMPLE);
		File.Copy(Path.Combine(AppContext.BaseDirectory, SAMPLE), user);

		try
		{
			using(PlugInManager manager = new(list, plugins))
			using(_PlugInsDialog d = new(manager))
			{
				d.Show();
				Assert.That(d._Rows, Has.Count.EqualTo(1));
				d._Select(0);
				Assert.That(d._CanRemove, Is.False);
				Assert.That(d._DetailsText, Does.Contain(Path.Combine(plugins, SAMPLE)));

				d._SetEnabled(0, false);
				Assert.That(manager.Entries[0].IsEnabled, Is.False);
				Assert.That(d._Rows[0][3], Is.EqualTo(manager.Entries[0].StateText));
				Assert.That(d._CanShowHelp, Is.True);
				Assert.That(d._ProviderRows.Select(m => m[1]), Is.EqualTo(DbProviders.All.Select(m => m.Key)));

				Assert.That(d._Add(user), Is.True);
				Assert.That(d._Rows, Has.Count.EqualTo(2));
				Assert.That(d._CanRemove, Is.True);
				d.Close();
			}

			using(PlugInManager manager = new(list, plugins))
			using(_PlugInsDialog d = new(manager))
			{
				d.Show();
				Assert.That(manager.Entries.Count(m => m.IsUserAdded), Is.EqualTo(1));
				Assert.That(manager.Entries.Single(m => !m.IsUserAdded).IsEnabled, Is.False);

				d._Select(manager.Entries.ToList().FindIndex(m => m.IsUserAdded));
				Assert.That(d._RemoveSelected(), Is.True);
				Assert.That(d._Rows, Has.Count.EqualTo(1));
				d.Close();
			}

			using(PlugInManager manager = new(list, plugins))
			{
				Assert.That(manager.Entries, Has.Count.EqualTo(1));
			}
		}
		finally
		{
			try
			{
				Directory.Delete(dir, true);
			}
			catch(Exception) {}
		}
	}


	/// <summary>Commands of plug-ins in the context menu of the run log get the entry that has been clicked, with the results of its
	///          statement.</summary>
	[Test]
	public void SqlWindow_LogMenu()
	{
		PlugInHost host = new("rqoon", new Version(4, 0));
		PlugInLogEntry? received = null;
		host.AddMenuCommand(PlugInMenuPaths.LOG, new PlugInCommand("&Log Command", m => { received = m.LogEntry; }) { Enabled = m => (m.LogEntry?.HasErrors ?? false) });
		_Program._Host = host;

		try
		{
			_SqlWindow a = _Open();
			_PlugInMenus menus = a._PlugInMenus!;
			ContextMenuStrip menu = a._LogContextMenu;
			ToolStripMenuItem item = menu.Items.OfType<ToolStripMenuItem>().Single(m => m.Text == "&Log Command");
			Assert.That(menu.Items[menu.Items.IndexOf(item) - 1], Is.InstanceOf<ToolStripSeparator>(), "The commands come after the items of rqoon.");

			a._SqlEditor.Text = "SELECT 1;\nSELECT x FROM nothere;";
			_Await(a._ExecuteAsync());
			_Pump();

			ListView log = a._ResultView._LogList;
			Assert.That(log.Items, Has.Count.EqualTo(2));
			log.Items[0].Selected = true;
			menus._Update(menu);
			Assert.That(item.Enabled, Is.False, "The first statement has no error.");

			log.Items[0].Selected = false;
			log.Items[1].Selected = true;
			menus._Update(menu);
			Assert.That(item.Enabled, Is.True);
			Assert.That(_Await(menus._ExecuteAsync(item)), Is.True);
			Assert.Multiple(() =>
			{
				Assert.That(received?.Statement.Text, Is.EqualTo("SELECT x FROM nothere"));
				Assert.That(received?.HasErrors, Is.True);
				Assert.That(received?.Results.OfType<SqlError>().Single().Message, Does.Contain("nothere"));
			});

			log.Items[1].Selected = false;
			menus._Update(menu);
			Assert.That(item.Enabled, Is.False, "Without a selected entry the context has none.");
			_Close(a);
		}
		finally
		{
			_Program._Host = null;
			host.Dispose();
		}
	}


	/// <summary>Tests the menu commands of plug-ins: their places, the menu "Plug-Ins", menus of plug-ins, visibility, shortcuts
	///          and executing them.</summary>
	[Test]
	public void SqlWindow_PlugInMenus()
	{
		PlugInHost host = new("rqoon", new Version(4, 0));
		PlugInEntry entry = new(Path.Combine(Path.GetTempPath(), "test.dll"), true);
		PlugInEntry other = new(Path.Combine(Path.GetTempPath(), "other.dll"), true);
		bool visible = true;
		int executed = 0;

		host._Entry = entry;
		host.AddMenuCommand(PlugInMenu.EDIT, new PlugInCommand("Insert &Test", m => m.Editor!.Insert("test")) { Shortcut = "Ctrl+Shift+F11", Enabled = m => (m.Editor is not null) });
		host.AddMenuCommand(PlugInMenu.EDIT, new PlugInCommand("&Conflict", m => { executed++; }) { Shortcut = "Ctrl+S" });
		host.AddMenuCommand(PlugInMenu.QUERY, new PlugInCommand("&Hidden", m => { executed++; }) { Visible = m => visible, Shortcut = "Ctrl+Shift+Banana" });
		host.AddMenuCommand(PlugInMenu.FILE, new PlugInCommand("&File Command", m => { executed++; }));
		host.AddMenuCommand(PlugInMenu.VIEW, new PlugInCommand("&View Command", m => { executed++; }));
		host.AddMenuCommand(PlugInMenu.TOOLS, new PlugInCommand("&Tools Command", m => { executed++; }));
		host.AddMenuCommand(PlugInMenu.TOOLS, new PlugInCommand("&Submenu", new PlugInCommand("&Sub Command", m => { executed++; }) { Shortcut = "Ctrl+Alt+F11", Visible = m => visible },
																	   new PlugInCommand("&Shown Shortcut", m => { executed++; }) { Shortcut = "Alt+F11" }));
		host.AddMenuCommand(PlugInMenu.HELP, new PlugInCommand("&Help Command", m => { executed++; }));
		host.AddMenuCommand(PlugInMenu.PLUGINS, new PlugInCommand("&Plug-In Command", m => { executed++; }));
		host.DefineMenu("own", "&Own");
		host.AddMenuCommand("own", new PlugInCommand("&One", m => { executed++; }));
		host.AddMenuCommand("Own/", new PlugInCommand("&Two", m => { executed++; }));
		host.AddMenuCommand(PlugInMenuPaths.DATA_EXPORT, new PlugInCommand("&First Export", m => { executed++; }));
		host.AddMenuCommand(PlugInMenuPaths.RESULT, new PlugInCommand("&Result Command", m => { executed++; }) { Visible = m => (m.Table is not null), Shortcut = "Ctrl+Shift+F12" });
		ICatalogItem? explorerItem = null;
		host.AddMenuCommand(PlugInMenuPaths.EXPLORER_TABLE, new PlugInCommand("&Explorer Command", m => { explorerItem = m.CatalogItem; }));
		host._Entry = other;
		host.DefineMenu("own", "&Ignored");
		host.AddMenuCommand(PlugInMenuPaths.DATA_EXPORT, new PlugInCommand("&Second Export", m => { executed++; }));
		host.AddMenuCommand("own/undefined", new PlugInCommand("&Three", m => { executed++; }));
		host._Entry = null;
		_Program._Host = host;

		try
		{
			_SqlWindow a = _Open();
			_PlugInMenus menus = a._PlugInMenus!;
			Assert.That(menus, Is.Not.Null);

			ToolStripItem[] top = a.MainMenuStrip!.Items.Cast<ToolStripItem>().ToArray();
			string[] names = top.Select(m => m.Text!.Replace("&", string.Empty)).ToArray();
			int tools = Array.FindIndex(top, m => m.Name == "_MenuTools");
			Assert.That(names[tools + 1], Is.EqualTo("Plug-Ins"));
			Assert.That(names[tools + 2], Is.EqualTo("Own"));
			Assert.That(top[tools + 3].Name, Is.EqualTo("_MenuWindow"));

			static string[] texts(ToolStripItem menu)
			{
				return ((ToolStripMenuItem) menu).DropDownItems.Cast<ToolStripItem>().Select(m => (m is ToolStripSeparator) ? "-" : m.Text!.Replace("&", string.Empty)).ToArray();
			}

			ToolStripMenuItem own = menus._GetMenuForTest("own")!;
			Assert.That(own, Is.Not.Null);
			Assert.That(own.Text, Is.EqualTo("&Own"));
			Assert.That(texts(own), Is.EqualTo(new[] { "One", "Two", "-", "undefined" }));
			Assert.That(texts(own.DropDownItems[3]), Is.EqualTo(new[] { "Three" }));
			Assert.That(other.Warnings, Has.Count.EqualTo(1));
			Assert.That(other.Warnings[0], Does.Contain("own/undefined"));

			int data = Array.FindIndex(top, m => m.Name == "_MenuData");
			Assert.That(top[data - 1].Name, Is.EqualTo("_MenuQuery"));
			Assert.That(top[data + 1].Name, Is.EqualTo("_MenuObject"));
			Assert.That(top[data + 2].Name, Is.EqualTo("_MenuView"));
			Assert.That(names[data], Is.EqualTo("Data"));
			Assert.That(texts(top[data])[^2..], Is.EqualTo(new[] { "-", "Export" }));
			ToolStripMenuItem export = menus._GetMenuForTest(PlugInMenuPaths.DATA_EXPORT)!;
			Assert.That(texts(export), Is.EqualTo(new[] { "First Export", "-", "Second Export" }));
			Assert.That(menus._GetMenuForTest(PlugInMenuPaths.DATA_IMPORT), Is.Null);

			ContextMenuStrip tableMenu = a._TableContextMenu;
			Assert.That(a._Page._Results.TableContextMenuStrip, Is.SameAs(tableMenu));
			Assert.That(tableMenu.Items.Cast<ToolStripItem>().Select(m => m.Text).TakeLast(2), Is.EqualTo(new[] { string.Empty, "&Result Command" }));
			Assert.That(tableMenu.Items[^2], Is.InstanceOf<ToolStripSeparator>());
			Assert.That(((ToolStripMenuItem) tableMenu.Items[^1]).ShortcutKeys, Is.EqualTo(Keys.None));
			Assert.That(menus._Update(tableMenu), Is.True);
			Assert.That(tableMenu.Items[^1].Available, Is.False);

			Assert.That(_Await(a._RunAsync("CREATE TABLE menu_test (id INTEGER);"))!.ErrorCount, Is.Zero);
			CatalogTreeView explorer = a._ExplorerTree;
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "menu_test")), Is.True);
			ICatalogItem tableItem = _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).First(m => m.Name == "menu_test");
			ICatalogItem columnItem = _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).First(m => m.Kind == CatalogKind.Column);
			using(ContextMenuStrip strip = new())
			{
				Assert.That(menus._AddExplorerItems(columnItem, strip.Items), Is.False);
				Assert.That(menus._AddExplorerItems(tableItem, strip.Items), Is.True);
				ToolStripMenuItem explorerCommand = strip.Items.OfType<ToolStripMenuItem>().Single();
				Assert.That(explorerCommand.Text, Is.EqualTo("&Explorer Command"));
				Assert.That(_Await(menus._ExecuteAsync(explorerCommand)), Is.True);
				Assert.That(explorerItem, Is.SameAs(tableItem));

				int count = menus._Items.Count;
				foreach(ToolStripItem i in strip.Items.Cast<ToolStripItem>().ToArray()) { strip.Items.Remove(i); i.Dispose(); }
				Assert.That(menus._AddExplorerItems(tableItem, strip.Items), Is.True);
				ToolStripMenuItem again = strip.Items.OfType<ToolStripMenuItem>().Single();
				Assert.That(again, Is.Not.SameAs(explorerCommand));
				Assert.That(again.IsDisposed, Is.False);
				Assert.That(menus._Items, Has.Count.EqualTo(count));
				Assert.That(menus._Items, Does.Not.Contain(explorerCommand));
				Assert.That(_Await(menus._ExecuteAsync(again)), Is.True);
				strip.Items.Clear();
			}
			Assert.That(new _PlugInContext(a).CatalogItem, Is.Null);
			Assert.That(_PlugInMenus._GetExplorerPath(CatalogKind.Table), Is.EqualTo(PlugInMenuPaths.EXPLORER_TABLE));
			Assert.That(_PlugInMenus._GetExplorerPath(CatalogKind.MaterializedView), Is.EqualTo(PlugInMenuPaths.EXPLORER_VIEW));
			Assert.That(_PlugInMenus._GetExplorerPath(CatalogKind.Schema), Is.EqualTo(PlugInMenuPaths.EXPLORER_SCHEMA));
			Assert.That(_PlugInMenus._GetExplorerPath(CatalogKind.Database), Is.EqualTo(PlugInMenuPaths.EXPLORER_SCHEMA));
			Assert.That(_PlugInMenus._GetExplorerPath(CatalogKind.Column), Is.Null);

			string[] edit = texts(top.Single(m => m.Name == "_MenuEdit"));
			Assert.That(edit[^3..], Is.EqualTo(new[] { "-", "Insert Test", "Conflict" }));

			string[] query = texts(top.Single(m => m.Name == "_MenuQuery"));
			int stop = Array.IndexOf(query, "Stop on Error");
			Assert.That(query[(stop + 1)..(stop + 4)], Is.EqualTo(new[] { "-", "Hidden", "-" }));

			string[] file = texts(top.Single(m => m.Name == "_MenuFile"));
			Assert.That(file[^4..], Is.EqualTo(new[] { "-", "File Command", "-", "Exit" }));

			string[] toolsMenu = texts(top.Single(m => m.Name == "_MenuTools"));
			int shell = Array.IndexOf(toolsMenu, "New Shell");
			Assert.That(toolsMenu[(shell + 1)..(shell + 5)], Is.EqualTo(new[] { "-", "Tools Command", "Submenu", "-" }));

			ToolStripMenuItem submenu = menus._Items.Single(m => m.Text == "&Submenu");
			ToolStripMenuItem subCommand = menus._Items.Single(m => m.Text == "&Sub Command");
			ToolStripMenuItem shown = menus._Items.Single(m => m.Text == "&Shown Shortcut");
			Assert.Multiple(() =>
			{
				Assert.That(submenu.DropDownItems.Cast<ToolStripItem>(), Is.EqualTo(new ToolStripItem[] { subCommand, shown }));
				Assert.That(subCommand.ShortcutKeys, Is.EqualTo(Keys.Control | Keys.Alt | Keys.F11));
				Assert.That(subCommand.ShowShortcutKeys, Is.False);
				Assert.That(shown.ShortcutKeys, Is.EqualTo(Keys.Alt | Keys.F11));
				Assert.That(shown.ShowShortcutKeys, Is.True);
			});
			visible = false;
			menus._Update(submenu);
			Assert.That(subCommand.Available, Is.False);
			menus._Reset(submenu);
			Assert.That(subCommand.Available, Is.True);
			visible = true;

			string[] help = texts(top.Single(m => m.Name == "_MenuHelp"));
			Assert.That(help[1..4], Is.EqualTo(new[] { "Help On", "-", "Help Command" }));

			ToolStripMenuItem insert = menus._Items.Single(m => m.Text == "Insert &Test");
			ToolStripMenuItem conflict = menus._Items.Single(m => m.Text == "&Conflict");
			ToolStripMenuItem hidden = menus._Items.Single(m => m.Text == "&Hidden");
			Assert.Multiple(() =>
			{
				Assert.That(insert.ShortcutKeys, Is.EqualTo(Keys.Control | Keys.Shift | Keys.F11));
				Assert.That(insert.ShowShortcutKeys, Is.False);
				Assert.That(conflict.ShortcutKeys, Is.EqualTo(Keys.None));
				Assert.That(hidden.ShortcutKeys, Is.EqualTo(Keys.None));
				Assert.That(entry.Warnings, Has.Count.EqualTo(2));
			});

			ToolStripMenuItem queryMenu = (ToolStripMenuItem) top.Single(m => m.Name == "_MenuQuery");
			visible = false;
			menus._Update(queryMenu);
			Assert.That(hidden.Available, Is.False);
			Assert.That(_Execute(menus, hidden), Is.False);
			menus._Reset(queryMenu);
			Assert.That(hidden.Enabled, Is.True);
			visible = true;
			Assert.That(_Execute(menus, hidden), Is.True);

			a._Page._Editor.Text = "SELECT ";
			a._Page._Editor.Select(7, 0);
			Assert.That(_Execute(menus, insert), Is.True);
			Assert.That(a._Page._Editor.Text, Is.EqualTo("SELECT test"));

			TabControl tabs = (TabControl) a._Page.Parent!;
			tabs.SelectedTab = a._HistoryPage;
			ToolStripMenuItem editMenu = (ToolStripMenuItem) top.Single(m => m.Name == "_MenuEdit");
			menus._Update(editMenu);
			Assert.That(insert.Enabled, Is.False);
			Assert.That(_Execute(menus, insert), Is.False);
			menus._Reset(editMenu);

			Assert.That(_PlugInMenus._ParseShortcut("Ctrl+Shift+G"), Is.EqualTo(Keys.Control | Keys.Shift | Keys.G));
			Assert.That(_PlugInMenus._ParseShortcut("alt + f7"), Is.EqualTo(Keys.Alt | Keys.F7));
			Assert.That(_PlugInMenus._ParseShortcut("G"), Is.EqualTo(Keys.None));
			Assert.That(_PlugInMenus._ParseShortcut("Ctrl+G+H"), Is.EqualTo(Keys.None));
			Assert.That(_PlugInMenus._ShowShortcut(Keys.Control | Keys.G), Is.True);
			Assert.That(_PlugInMenus._ShowShortcut(Keys.Control | Keys.Shift | Keys.G), Is.False);
			Assert.That(_PlugInMenus._ShowShortcut(Keys.Control | Keys.Alt | Keys.G), Is.False);
			Assert.That(executed, Is.EqualTo(1));
			_Close(a);
		}
		finally
		{
			_Program._Host = null;
			host.Dispose();
		}
	}


	/// <summary>Tests the panels of plug-ins, the window events and the context menu of the editor (interface 1.1).</summary>
	[Test]
	public void SqlWindow_PlugInPanels()
	{
		PlugInHost host = new("rqoon", new Version(4, 0));
		PlugInEntry entry = new(Path.Combine(Path.GetTempPath(), "panels.dll"), true);
		List<IPlugInWindow> windows = [];
		List<string> events = [];
		PlugInPanel chat = new("test.chat", "&Chat", w =>
		{
			windows.Add(w);
			w.ScriptTabChanged += (s, e) => events.Add("tab");
			w.ConnectionChanged += (s, e) => events.Add("connection");
			w.RunCompleted += (s, e) => events.Add("run:" + e.Run.Script + (e.HasErrors ? ":error" : string.Empty));
			w.Closed += (s, e) => events.Add("closed");
			return new TextBox() { Name = "chat" };
		}) { Position = PlugInPanelPosition.BEFORE_SCRIPTS, ShowByDefault = true, Shortcut = "Ctrl+Shift+F9" };
		PlugInPanel notes = new("test.notes", "&Notes", w => new TextBox() { Name = "notes" }) { Position = PlugInPanelPosition.AFTER_BIND_VARIABLES, Shortcut = "Ctrl+S" };
		PlugInPanel broken = new("test.broken", "&Broken", w => "no control");

		host._Entry = entry;
		host.AddPanel(chat);
		host.AddPanel(notes);
		host.AddPanel(broken);
		host.AddMenuCommand(PlugInMenuPaths.EDITOR, new PlugInCommand("&Statement", m =>
		{
			SqlStatement s = m.Editor!.CurrentStatement!;
			m.Editor.Replace(s.Start, s.Length, "SELECT 2");
		}) { Visible = m => (m.Editor?.CurrentStatement is not null) });
		host._Entry = null;
		_Program._Host = host;
		foreach(PlugInPanel i in host.Panels) { _Settings._Panels.Remove(i.Key); }
		_PlugInPanels._Attach(host.Panels);

		try
		{
			_SqlWindow a = _Open();
			a._BindVariablesVisible = true;
			_PlugInPanels panels = a._PlugInPanels!;
			TabControl tabs = (TabControl) a._Page.Parent!;

			Assert.That(windows, Has.Count.EqualTo(1), "The panel is shown by default.");
			IPlugInWindow w = windows[0];
			Assert.Multiple(() =>
			{
				Assert.That(tabs.TabPages[0], Is.InstanceOf<_PanelPage>());
				Assert.That(tabs.TabPages[1], Is.SameAs(a._Page));
				Assert.That(tabs.SelectedTab, Is.SameAs(a._Page), "A panel shown on load does not take the selection.");
				Assert.That(w.IsPanelVisible("test.chat"), Is.True);
				Assert.That(w.IsPanelVisible("test.notes"), Is.False);
				Assert.That(w.ConnectionName, Is.EqualTo("Test"));
				Assert.That(w.ConnectionKey, Is.EqualTo(_Connection.Id));
				Assert.That(w.IsConnected, Is.True);
				Assert.That(w.ProviderName, Is.EqualTo(_Connection.Descriptor.DisplayName));
				Assert.That(w.Owner, Is.SameAs(a));
				Assert.That(w.CreateContext().Window, Is.SameAs(w));
			});

			ToolStripMenuItem view = (ToolStripMenuItem) a.MainMenuStrip!.Items.Cast<ToolStripItem>().Single(m => m.Name == "_MenuView");
			ToolStripItem[] viewItems = view.DropDownItems.Cast<ToolStripItem>().ToArray();
			int favorites = Array.FindIndex(viewItems, m => m.Name == "_MenuViewFavorites");
			ToolStripMenuItem chatItem = (ToolStripMenuItem) viewItems[favorites + 1];
			ToolStripMenuItem notesItem = (ToolStripMenuItem) viewItems[favorites + 2];
			Assert.Multiple(() =>
			{
				Assert.That(chatItem.Text, Is.EqualTo("&Chat"));
				Assert.That(notesItem.Text, Is.EqualTo("&Notes"));
				Assert.That(chatItem.ShortcutKeys, Is.EqualTo(Keys.Control | Keys.Shift | Keys.F9));
				Assert.That(notesItem.ShortcutKeys, Is.EqualTo(Keys.None), "Ctrl+S is used by rqoon.");
				Assert.That(entry.Warnings.Count(m => m.Contains("Ctrl+S")), Is.EqualTo(1));
			});

			Control? control = (Control?) w.ShowPanel("test.notes");
			Assert.That(control?.Name, Is.EqualTo("notes"));
			Assert.That(tabs.TabPages.IndexOf((TabPage) control!.Parent!), Is.EqualTo(tabs.TabPages.IndexOf(a._BindVariablesPage) + 1));
			Assert.That(tabs.SelectedTab, Is.SameAs(control.Parent));
			Assert.That(_Settings._GetPanel("test.notes")._Visible, Is.True);
			Assert.That(w.ShowPanel("test.broken"), Is.Null, "A panel that creates no control is not shown.");
			Assert.That(tabs.SelectedTab, Is.SameAs(control.Parent), "A panel that creates no control leaves the selection as it was.");
			Assert.That(tabs.TabPages.Cast<TabPage>().Any(m => m.Text.StartsWith("&Broken")), Is.False);
			Assert.That(w.ShowPanel("test.unknown"), Is.Null);

			tabs.SelectedTab = a._Page;
			a._Page._Editor.Text = "SELECT 1";
			a._Page._Editor.Select(3, 0);
			ContextMenuStrip editorMenu = a._Page._Editor.ContextMenuStrip!;
			_PlugInMenus menus = a._PlugInMenus!;
			ToolStripMenuItem statement = menus._Items.Single(m => m.Text == "&Statement");
			Assert.That(editorMenu.Items[^2], Is.InstanceOf<ToolStripSeparator>());
			Assert.That(menus._Update(editorMenu), Is.True);
			Assert.That(statement.Available, Is.True);
			Assert.That(_Execute(menus, statement), Is.True);
			Assert.That(a._Page._Editor.Text, Is.EqualTo("SELECT 2"));
			a._Page._Editor.Text = string.Empty;
			menus._Update(editorMenu);
			Assert.That(statement.Available, Is.False);
			Assert.That(editorMenu.Items[^2].Available, Is.False, "The separator is hidden with the commands.");

			_PlugInContext context = new(a);
			Assert.Multiple(() =>
			{
				Assert.That(context.ProviderName, Is.EqualTo(_Connection.Descriptor.DisplayName));
				Assert.That(context.ServerVersion, Is.Not.Null.And.Not.Empty);
				Assert.That(context.Catalog, Is.Not.Null);
				Assert.That(context.Window, Is.SameAs(w));
			});

			events.Clear();
			a._Page._Editor.Text = "SELECT 1";
			context.OpenScriptTab("SELECT 3");
			_Pump();
			Assert.That(a._Page._Editor.Text, Is.EqualTo("SELECT 3"));
			Assert.That(tabs.TabPages.IndexOf(a._Page), Is.EqualTo(2), "A new script tab follows the script tabs.");
			Assert.That(events, Does.Contain("tab"));
			Assert.That(_Await(a._RunAsync("SELECT 3")), Is.Not.Null);
			Assert.That(_WaitFor(() => events.Contains("run:SELECT 3")), Is.True);

			_PanelPage chatPage = (_PanelPage) tabs.TabPages[0];
			panels._Undock(chatPage);
			_Pump();
			_PanelWindow form = Application.OpenForms.OfType<_PanelWindow>().Single(m => m.Owner == a);
			Assert.Multiple(() =>
			{
				Assert.That(chat.IsDocked, Is.False);
				Assert.That(_Settings._GetPanel("test.chat")._Docked, Is.False);
				Assert.That(tabs.TabPages.Contains(chatPage), Is.False);
				Assert.That(form.Visible, Is.True);
				Assert.That(form._Content?.Name, Is.EqualTo("chat"));
				Assert.That(w.IsPanelVisible("test.chat"), Is.True);
			});

			form.Close();
			_Pump();
			Assert.That(form.IsDisposed, Is.False, "Closing the window hides the panel.");
			Assert.That(form.Visible, Is.False);
			Assert.That(w.IsPanelVisible("test.chat"), Is.False);
			Assert.That(_Settings._GetPanel("test.chat")._Visible, Is.False);

			Assert.That(((Control?) w.ShowPanel("test.chat"))?.Parent, Is.SameAs(form), "The control is kept.");
			chat.IsDocked = true;
			_Pump();
			Assert.That(form.Visible, Is.False);
			Assert.That(tabs.TabPages[0], Is.SameAs(chatPage));
			Assert.That(chatPage._Content?.Name, Is.EqualTo("chat"));
			Assert.That(windows, Has.Count.EqualTo(1));

			chat.Position = PlugInPanelPosition.LAST;
			_Pump();
			Assert.That(tabs.TabPages[^1], Is.SameAs(chatPage));
			chat.Position = PlugInPanelPosition.BEFORE_SCRIPTS;

			w.HidePanel("test.notes");
			Assert.That(tabs.TabPages.Cast<TabPage>().Any(m => m.Text.StartsWith("&Notes")), Is.False);
			Assert.That(_Settings._GetPanel("test.notes")._Visible, Is.False);

			_SqlWindow b = _Open();
			Assert.That(windows, Has.Count.EqualTo(2), "New windows show the panels that have been shown last.");
			Assert.That(b._PlugInPanels!._IsVisible("test.notes"), Is.False);

			_Close(a);
			Assert.That(events, Does.Contain("closed"));
			Assert.That(w.IsClosed, Is.True);
			Assert.That(w.ShowPanel("test.chat"), Is.Null);
			Assert.That(control.IsDisposed, Is.True);
			Assert.That(form.IsDisposed, Is.True);
			_Close(b);
		}
		finally
		{
			_Program._Host = null;
			foreach(PlugInPanel i in host.Panels) { _Settings._Panels.Remove(i.Key); }
			_Settings._Save();
			host.Dispose();
		}
	}


	/// <summary>Tests the sidebar: panels docked next to the explorer, the explorer as a tab, hiding and the side.</summary>
	[Test]
	public void SqlWindow_Sidebar()
	{
		PlugInHost host = new("rqoon", new Version(4, 0));
		PlugInPanel side = new("test.side", "&Side", w => new TextBox() { Name = "side" }) { Position = PlugInPanelPosition.SIDEBAR };
		host.AddPanel(side);
		_Program._Host = host;
		_Settings._Panels.Remove(side.Key);
		_PlugInPanels._Attach(host.Panels);
		bool explorer = _Settings._ShowExplorer;
		bool right = _Settings._SidebarRight;
		_Settings._ShowExplorer = true;
		_Settings._SidebarRight = false;

		try
		{
			_SqlWindow a = _Open();
			TabControl sidebar = a._SidebarTabsForTest;
			TabControl tabs = (TabControl) a._Page.Parent!;
			SplitContainer split = (SplitContainer) a._SidebarForTest.Panel.Parent!;
			ToolStripMenuItem view = (ToolStripMenuItem) a.MainMenuStrip!.Items.Cast<ToolStripItem>().Single(m => m.Name == "_MenuView");
			ToolStripMenuItem menuExplorer = (ToolStripMenuItem) view.DropDownItems.Cast<ToolStripItem>().Single(m => m.Name == "_MenuViewExplorer");
			ToolStripMenuItem menuRight = (ToolStripMenuItem) view.DropDownItems.Cast<ToolStripItem>().Single(m => m.Name == "_MenuViewSidebarRight");
			Assert.That(view.DropDownItems.IndexOf(menuRight), Is.EqualTo(view.DropDownItems.IndexOf(menuExplorer) + 1));

			Assert.Multiple(() =>
			{
				Assert.That(a._ExplorerTree.Parent, Is.SameAs(split.Panel1), "Without panels the explorer fills the sidebar.");
				Assert.That(sidebar.Visible, Is.False);
				Assert.That(a._SidebarForTest.Collapsed, Is.False);
			});

			a._PlugInPanels!._Show("test.side", true, false);
			_Pump();
			Assert.Multiple(() =>
			{
				Assert.That(sidebar.Visible, Is.True);
				Assert.That(sidebar.TabPages, Has.Count.EqualTo(2));
				Assert.That(sidebar.TabPages[0].Controls.Contains(a._ExplorerTree), Is.True, "The explorer is the first tab.");
				Assert.That(sidebar.TabPages[1], Is.InstanceOf<_PanelPage>());
				Assert.That(sidebar.SelectedTab, Is.SameAs(sidebar.TabPages[1]));
				Assert.That(((_PanelPage) sidebar.TabPages[1])._Content?.Name, Is.EqualTo("side"));
				Assert.That(tabs.TabPages.OfType<_PanelPage>(), Is.Empty);
			});
			_PanelPage page = (_PanelPage) sidebar.TabPages[1];

			menuExplorer.PerformClick();
			_Pump();
			Assert.That(sidebar.TabPages.Cast<TabPage>(), Is.EqualTo(new TabPage[] { page }), "Without the explorer the panel stays.");
			Assert.That(a._SidebarForTest.Collapsed, Is.False);
			Assert.That(_Settings._ShowExplorer, Is.False);

			a._PlugInPanels!._Hide("test.side", false);
			_Pump();
			Assert.That(a._SidebarForTest.Collapsed, Is.True, "An empty sidebar is hidden.");

			menuExplorer.PerformClick();
			_Pump();
			Assert.That(a._SidebarForTest.Collapsed, Is.False);
			Assert.That(a._ExplorerTree.Parent, Is.SameAs(split.Panel1));

			a._PlugInPanels!._Show("test.side", false, false);
			side.Position = PlugInPanelPosition.LAST;
			_Pump();
			Assert.That(tabs.TabPages[^1], Is.SameAs(page), "The panel moves to the script tabs.");
			Assert.That(sidebar.Visible, Is.False);
			Assert.That(a._ExplorerTree.Parent, Is.SameAs(split.Panel1));
			side.Position = PlugInPanelPosition.SIDEBAR;
			_Pump();
			Assert.That(sidebar.TabPages.Contains(page), Is.True, "The panel moves back to the sidebar.");

			menuRight.PerformClick();
			_Pump();
			Assert.Multiple(() =>
			{
				Assert.That(_Settings._SidebarRight, Is.True);
				Assert.That(a._SidebarForTest.Panel, Is.SameAs(split.Panel2));
				Assert.That(sidebar.Parent, Is.SameAs(split.Panel2));
				Assert.That(split.FixedPanel, Is.EqualTo(FixedPanel.Panel2));
				Assert.That(split.Panel1.ContainsFocus || split.Panel1.Contains(tabs), Is.True, "The editor is on the left.");
			});

			menuRight.PerformClick();
			_Pump();
			Assert.That(sidebar.Parent, Is.SameAs(split.Panel1));
			Assert.That(split.Panel2.Contains(tabs), Is.True);
			_Close(a);
		}
		finally
		{
			_Settings._ShowExplorer = explorer;
			_Settings._SidebarRight = right;
			_Program._Host = null;
			_Settings._Panels.Remove(side.Key);
			_Settings._Save();
			host.Dispose();
		}
	}


	/// <summary>Tests the window Data &gt; Export &gt; CSV... of the plug-in CSV Support.</summary>
	[Test]
	public void CsvSupport_ExportWindow()
	{
		string dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		try
		{
			Directory.CreateDirectory(dir);
			_SqlWindow a = _Open();
			Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvSettings settings = new(dir) { _Directory = dir };
			SqlTable table = new(new SqlStatement("SELECT", 0, 6, SqlStatementKind.QUERY, "SELECT"),
								 [ new(0, "id", "INTEGER", typeof(long), "customers"), new(1, "name", "VARCHAR", typeof(string), "customers") ],
								 [ [ 1L, "Alice" ], [ 2L, "Bob" ] ], true);
			string file = Path.Combine(dir, "customers.csv");

			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvExportWindow w = new(settings, table, new _PlugInContext(a)))
			{
				Assert.Multiple(() =>
				{
					Assert.That(w._FileName, Is.EqualTo(file));
					Assert.That(w._Delimiter, Is.EqualTo(','));
					Assert.That(w._ColumnNames, Is.True);
					Assert.That(w._RegionalFormat, Is.False);
					Assert.That(w._Quoting, Is.EqualTo(Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvQuoting.AS_NEEDED));
					Assert.That(w._Encoding, Is.EqualTo(Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvEncoding.UTF8_BOM));
					Assert.That(w._InfoText, Does.Contain("2").And.Contain("\n"));
				});

				w._Delimiter = ';';
				w._ColumnNames = false;
				Assert.That(_Await(w._ExportAsync()), Is.True);
			}
			Assert.That(File.ReadAllText(file), Is.EqualTo("1;Alice\r\n2;Bob\r\n"));
			Assert.That(File.ReadAllBytes(file)[..3], Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));

			Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvSettings saved = new(dir);
			Assert.Multiple(() =>
			{
				Assert.That(saved._Delimiter, Is.EqualTo(';'));
				Assert.That(saved._ColumnNames, Is.False);
				Assert.That(saved._Directory, Is.EqualTo(dir));
			});

			string? asked = null;
			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvExportWindow w = new(saved, table, new _PlugInContext(a)))
			{
				Assert.That(w._Delimiter, Is.EqualTo(';'));
				Assert.That(w._ColumnNames, Is.False);

				w._ColumnNames = true;
				w._Quoting = Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvQuoting.TEXTS;
				w._Encoding = Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvEncoding.UTF8;
				w._ReplaceForTest = m => { asked = m; return false; };
				Assert.That(_Await(w._ExportAsync()), Is.False);
				Assert.That(asked, Is.EqualTo(file));
				Assert.That(File.ReadAllText(file), Is.EqualTo("1;Alice\r\n2;Bob\r\n"));

				w._ReplaceForTest = m => true;
				Assert.That(_Await(w._ExportAsync()), Is.True);
			}
			Assert.That(File.ReadAllBytes(file), Is.EqualTo(System.Text.Encoding.UTF8.GetBytes("\"id\";\"name\"\r\n1;\"Alice\"\r\n2;\"Bob\"\r\n")));
			Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvSettings last = new(dir);
			Assert.That(last._Quoting, Is.EqualTo(Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvQuoting.TEXTS));
			Assert.That(last._Encoding, Is.EqualTo(Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvEncoding.UTF8));

			Assert.That(_Await(a._RunAsync("CREATE TABLE products (id INTEGER, name TEXT);\nINSERT INTO products VALUES (1, 'Apple'), (2, 'Pear');"))!.ErrorCount, Is.Zero);
			CatalogTreeView explorer = a._ExplorerTree;
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "products")), Is.True);
			ICatalogItem products = _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).First(m => m.Name == "products");
			_PlugInContext itemContext = new(a, products);
			Assert.That(Robbiblubber.Data.Databases.PlugIns.CsvSupport.CsvSupportPlugIn._CanExport(itemContext), Is.True);
			Assert.That(Robbiblubber.Data.Databases.PlugIns.CsvSupport.CsvSupportPlugIn._CanExport(new _PlugInContext(a, _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).First(m => m.Kind == CatalogKind.Column))), Is.False);

			string all = Path.Combine(dir, "products.csv");
			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvExportWindow w = new(last, products, itemContext))
			{
				Assert.That(w.Text, Does.Contain("products"));
				Assert.That(w._FileName, Is.EqualTo(all));
				Assert.That(w._InfoText, Does.Contain("products"));
				w._Quoting = Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvQuoting.AS_NEEDED;
				Assert.That(_Await(w._ExportAsync()), Is.True);
			}
			Assert.That(File.ReadAllText(all), Is.EqualTo("id;name\r\n1;Apple\r\n2;Pear\r\n"));

			Assert.That(_Await(a._RunAsync("CREATE TABLE numbers (n INTEGER);\nWITH RECURSIVE r(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM r WHERE n < 1000000) INSERT INTO numbers SELECT n FROM r;"))!.ErrorCount, Is.Zero);
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "numbers")), Is.True);
			ICatalogItem numbers = _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).First(m => m.Name == "numbers");
			string big = Path.Combine(dir, "numbers.csv");
			Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvExportWindow window = new(last, numbers, new _PlugInContext(a, numbers))
			{
				StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000)
			};
			window.Show();
			Task<bool> running = window._ExportAsync();
			Assert.That(window._IsRunning, Is.True);
			window.Close();
			Assert.That(window.IsDisposed, Is.False);
			Assert.That(_Await(running), Is.False);
			Assert.That(_WaitFor(() => window.IsDisposed), Is.True);
			Assert.That(File.Exists(big), Is.False);
			_Close(a);
		}
		finally
		{
			try
			{
				Directory.Delete(dir, true);
			}
			catch(Exception) {}
		}
	}


	/// <summary>Tests the window Data &gt; Import &gt; CSV... of the plug-in CSV Support.</summary>
	[Test]
	public void CsvSupport_ImportWindow()
	{
		string dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		try
		{
			Directory.CreateDirectory(dir);
			_SqlWindow a = _Open();
			Assert.That(_Await(a._RunAsync("CREATE TABLE imported (id INTEGER, name TEXT, note TEXT DEFAULT 'none');"))!.ErrorCount, Is.Zero);
			CatalogTreeView explorer = a._ExplorerTree;
			Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "imported")), Is.True);
			ICatalogItem table = _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).First(m => m.Name == "imported");
			_PlugInContext context = new(a, table);
			Assert.That(Robbiblubber.Data.Databases.PlugIns.CsvSupport.CsvSupportPlugIn._GetTable(context), Is.SameAs(table));

			string file = Path.Combine(dir, "in.csv");
			File.WriteAllText(file, "Name;ID\r\nAlice;1\r\nBob;2\r\n");
			Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvSettings settings = new(dir);
			IReadOnlyList<(string Name, Type Type)> columns = _Await(Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvImporter._GetColumnsAsync(context, table));

			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvImportWindow w = new(settings, table, columns, context))
			{
				Assert.That(w.Text, Does.Contain("imported"));
				Assert.That(w._Preview, Is.Null);
				w._FileName = file;
				Assert.That(w._Preview, Is.Not.Null);
				Assert.That(w._Preview!._Delimiter, Is.EqualTo(';'));
				Assert.That(w._Mapping, Is.EqualTo(new[] { 1, 0, -1 }));
				Assert.That(w._InfoText, Does.Contain("2"));

				w._ColumnNames = false;
				Assert.That(w._Mapping, Is.EqualTo(new[] { 0, 1, -1 }));
				w._ColumnNames = true;
				Assert.That(w._Mapping, Is.EqualTo(new[] { 1, 0, -1 }));

				Assert.That(_Await(w._ImportAsync()), Is.True);
			}
			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) AS n FROM imported WHERE note = 'none' AND ((id = 1 AND name = 'Alice') OR (id = 2 AND name = 'Bob'));"))!.Tables[0].Rows[0][0], Is.EqualTo(2L));
			Assert.That(new Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvSettings(dir)._Import._ColumnNames, Is.True);

			File.WriteAllText(file, "Nummer;Vorname\r\n3;Carla\r\n4;Dora\r\n");
			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvImportWindow w = new(settings, table, columns, new _PlugInContext(a, table)))
			{
				w._FileName = file;
				Assert.That(w._Mapping, Is.EqualTo(new[] { -1, -1, -1 }));
				w._ByPosition = true;
				Assert.That(w._Mapping, Is.EqualTo(new[] { 0, 1, -1 }));
				Assert.That(w._CommitInterval, Is.Zero);
				w._CommitInterval = 500;
				w._ExplicitCommit = true;
				Assert.That(_Await(w._ImportAsync()), Is.True);
				Assert.That(w._IsPending, Is.True);
				Assert.That(w._InfoText, Does.Contain("2"));
				_Await(w._RollbackAsync());
				Assert.That(w._IsPending, Is.False);
			}
			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) AS n FROM imported;"))!.Tables[0].Rows[0][0], Is.EqualTo(2L));

			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvImportWindow w = new(settings, table, columns, new _PlugInContext(a, table)))
			{
				w._FileName = file;
				Assert.That(w._ByPosition, Is.True);
				Assert.That(w._ExplicitCommit, Is.True);
				Assert.That(_Await(w._ImportAsync()), Is.True);
				Assert.That(_Await(w._CommitAsync()), Is.True);
			}
			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) AS n FROM imported;"))!.Tables[0].Rows[0][0], Is.EqualTo(4L));

			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvImportWindow w = new(settings, table, columns, new _PlugInContext(a, table)))
			{
				w._FileName = file;
				Assert.That(_Await(w._ImportAsync()), Is.True);
				Assert.That(w._IsPending, Is.True);
			}
			Assert.That(_Await(a._RunAsync("SELECT COUNT(*) AS n FROM imported;"))!.Tables[0].Rows[0][0], Is.EqualTo(4L));
			Robbiblubber.Data.Databases.PlugIns.CsvSupport._CsvSettings saved = new(dir);
			Assert.That(saved._Import._CommitInterval, Is.EqualTo(500));
			Assert.That(saved._Import._ByPosition, Is.True);
			Assert.That(saved._Import._ExplicitCommit, Is.True);

			File.WriteAllText(file, "ID;Name\r\nx;Carl\r\n");
			using(Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls._CsvImportWindow w = new(settings, table, columns, new _PlugInContext(a, table)))
			{
				w._FileName = file;
				w._Mapping = [ -1, -1, -1 ];
				Assert.That(w._Mapping, Is.EqualTo(new[] { -1, -1, -1 }));
			}
			_Close(a);
		}
		finally
		{
			try
			{
				Directory.Delete(dir, true);
			}
			catch(Exception) {}
		}
	}


	/// <summary>Tests executing scripts through the plug-in context: on a separate connection, in the transaction of the script tab,
	///          visibly in the script tab, and refreshing the catalog.</summary>
	[Test]
	public void SqlWindow_PlugInExecute()
	{
		_SqlWindow a = _Open();
		_PlugInContext context = new(a);
		Assert.That(context.HasScriptTab, Is.True);

		SqlRun run = new("CREATE TABLE plugged (n INTEGER); INSERT INTO plugged VALUES (1);");
		_Await(run.CollectAsync(context.ExecuteAsync(run.Script)));
		Assert.That(run.ErrorCount, Is.Zero);
		Assert.That(_Await(a._RunAsync("SELECT COUNT(*) AS n FROM plugged;"))!.Tables[0].Rows[0][0], Is.EqualTo(1L));

		a._Page._SetMode(SqlTransactionMode.MANUAL);
		run = new("INSERT INTO plugged VALUES (2);");
		_Await(run.CollectAsync(new _PlugInContext(a).ExecuteAsync(run.Script, PlugInConnection.SCRIPT_TAB)));
		Assert.That(run.ErrorCount, Is.Zero);
		Assert.That(a._Page._HasTransaction, Is.True);
		Assert.That(a._Page._ChangeCount, Is.EqualTo(1));

		SqlRun? shown = _Await(new _PlugInContext(a).RunInScriptTabAsync("SELECT COUNT(*) AS n FROM plugged;"));
		Assert.That(shown, Is.Not.Null);
		Assert.That(shown!.Tables[0].Rows[0][0], Is.EqualTo(2L));
		Assert.That(a._Page._Results.SelectedTable, Is.Not.Null);

		Assert.That(_Await(a._RunAsync("ROLLBACK;"))!.ErrorCount, Is.Zero);
		a._Page._SetMode(SqlTransactionMode.AUTO_COMMIT);

		run = new("SELECT * FROM missing;");
		_Await(run.CollectAsync(new _PlugInContext(a).ExecuteAsync(run.Script)));
		Assert.That(run.ErrorCount, Is.EqualTo(1));

		new _PlugInContext(a).RefreshCatalog();
		CatalogTreeView explorer = a._ExplorerTree;
		Assert.That(_WaitFor(() => _Await(explorer._GetSearchItemsAsync(null, CancellationToken.None)).Any(m => m.Name == "plugged")), Is.True);
		_Close(a);
	}


	/// <summary>Tests the window Tools &gt; Unique String &gt; Create... of the plug-in GUID Support.</summary>
	[Test]
	public void GuidSupport_UniqueStringWindow()
	{
		string dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		try
		{
			_SqlWindow a = _Open();
			Robbiblubber.Data.Databases.PlugIns.GuidSupport._GuidSupportSettings settings = new(dir);
			_PlugInContext context = new(a);
			a._Page._Editor.Text = string.Empty;

			using(Robbiblubber.Data.Databases.PlugIns.GuidSupport.Controls._UniqueStringWindow w = new(settings, context))
			{
				Assert.That(w._Value, Has.Length.EqualTo(24));
				Assert.That(w._CanInsert, Is.True);

				string first = w._Value;
				w._Create();
				Assert.That(w._Value, Is.Not.EqualTo(first));

				w._SetLength(8);
				Assert.That(w._Value, Has.Length.EqualTo(8));
				Assert.That(settings._Length, Is.EqualTo(8));
				Assert.That(File.Exists(settings._FileName), Is.True);
				Assert.That(new Robbiblubber.Data.Databases.PlugIns.GuidSupport._GuidSupportSettings(dir)._Length, Is.EqualTo(8));

				w._Copy();
				Assert.That(Clipboard.GetText(), Is.EqualTo(w._Value));

				string value = w._Value;
				Assert.That(w._Insert(), Is.True);
				Assert.That(a._Page._Editor.Text, Is.EqualTo(value));
			}

			TabControl tabs = (TabControl) a._Page.Parent!;
			tabs.SelectedTab = a._HistoryPage;
			using(Robbiblubber.Data.Databases.PlugIns.GuidSupport.Controls._UniqueStringWindow w = new(settings, new _PlugInContext(a)))
			{
				Assert.That(w._CanInsert, Is.False);
				Assert.That(w._Insert(), Is.False);
			}
			_Close(a);
		}
		finally
		{
			try
			{
				Directory.Delete(dir, true);
			}
			catch(Exception) {}
		}
	}


	/// <summary>Executes a plug-in command and waits for it.</summary>
	/// <param name="menus">Plug-in menus.</param>
	/// <param name="item">Menu item.</param>
	/// <returns>Returns TRUE if the command has been executed.</returns>
	private static bool _Execute(_PlugInMenus menus, ToolStripMenuItem item)
	{
		Task<bool> task = menus._ExecuteAsync(item);
		Assert.That(_WaitFor(() => task.IsCompleted), Is.True);
		return task.Result;
	}
}
