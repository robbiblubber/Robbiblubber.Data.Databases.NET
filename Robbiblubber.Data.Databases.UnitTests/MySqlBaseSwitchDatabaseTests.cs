namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class tests "Switch to Database…" of the MySQL family (<see cref="MySqlBaseProvider.ChangeDatabaseAsync"/>,
///          <see cref="MySqlBaseSwitchDatabaseCommand"/>); <see cref="MySqlSwitchDatabaseTests"/> and
///          <see cref="MariaDbSwitchDatabaseTests"/> run the tests for MySQL and MariaDB.</summary>
/// <remarks>The tests need a server; its connection string is read from the environment variable of the provider. Each test works
///          in two databases of its own, which are dropped afterwards.</remarks>
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public abstract class MySqlBaseSwitchDatabaseTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private MySqlBaseProvider? _Provider = null;

	/// <summary>Database the provider is opened with.</summary>
	private string _First = string.Empty;

	/// <summary>Database the tests switch to.</summary>
	private string _Second = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the environment variable with the connection string of the test server.</summary>
	protected abstract string _EnvironmentVariable
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a provider.</summary>
	/// <returns>Returns the provider.</returns>
	protected abstract MySqlBaseProvider _CreateProvider();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Drops the databases of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			if(_Provider.State != DbProviderState.OPEN) { _Wait(_Provider.OpenAsync()); }
			_Scalar("DROP DATABASE IF EXISTS `" + _First + "`");
			_Scalar("DROP DATABASE IF EXISTS `" + _Second + "`");
		}
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task and processes messages meanwhile.</summary>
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


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		_Wait((Task) task);
		return task.Result;
	}


	/// <summary>Gets the children of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the children.</returns>
	private static IReadOnlyList<ICatalogItem> _Children(ICatalogItem item)
	{
		return _Wait(item.GetChildrenAsync().AsTask());
	}


	/// <summary>Gets the keys of the connection commands of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == CatalogCommandKind.CONNECTION).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement on the connection of the provider.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the first value of the result, NULL if there is none.</returns>
	private object? _Scalar(string sql)
	{
		using DbCommand cmd = _Provider!.Connection.CreateCommand();
		cmd.CommandText = sql;
		object? rval = cmd.ExecuteScalar();
		return ((rval is DBNull) ? null : rval);
	}


	/// <summary>Opens a provider for the test server with the first database as default database, or ignores the test if no
	///          server is configured; the second database is created as well.</summary>
	/// <returns>Returns the server item.</returns>
	private ICatalogItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_EnvironmentVariable);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _EnvironmentVariable + " to the connection string of a test server."); }

		string id = Guid.NewGuid().ToString("N")[..12];
		_First = ("rqoon_test_" + id + "_a");
		_Second = ("rqoon_test_" + id + "_b");

		_Provider = _CreateProvider();
		_Provider.EnhancedConnectionString = cs!;
		_Wait(_Provider.OpenAsync());
		_Scalar("CREATE DATABASE `" + _First + "`");
		_Scalar("CREATE DATABASE `" + _Second + "`");
		_Wait(_Provider.ChangeDatabaseAsync(_First));
		_Wait(_Provider.CloseAsync());
		_Wait(_Provider.OpenAsync());

		return _Provider.Catalog.Items[0];
	}


	/// <summary>Gets a database of the server.</summary>
	/// <param name="server">Server item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the database.</returns>
	private static MySqlBaseDatabaseItem _Database(ICatalogItem server, string name)
	{
		return (MySqlBaseDatabaseItem) _Children(server).Single(m => m.Name == name);
	}


	/// <summary>Creates a context with a host that applies connection changes to the provider of the test.</summary>
	/// <param name="item">Item.</param>
	/// <param name="calls">Receives the save option of each call of the host.</param>
	/// <param name="canSave">Determines if the host can save the connection.</param>
	/// <returns>Returns the context.</returns>
	private CatalogCommandContext _HostedContext(ICatalogItem item, List<bool> calls, bool canSave = true)
	{
		return new CatalogCommandContext(item, null)
		{
			CanSaveConnection = canSave,
			ConfigureConnections = async (change, save, cancellationToken) =>
			{
				calls.Add(save);
				await change(_Provider!, cancellationToken);
			}
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where "Switch to Database…" is available.</summary>
	[Test]
	public void Commands_Available()
	{
		ICatalogItem server = _Open();

		Assert.That(_Database(server, _First).IsDefault, Is.True);
		Assert.That(_Keys(_Database(server, _First)), Is.Empty, "Not for the default database.");
		Assert.That(_Keys(_Database(server, _Second)), Is.EqualTo(new[] { "switchdatabase" }));
		Assert.That(_Keys(_Database(server, "mysql")), Is.EqualTo(new[] { "switchdatabase" }));
		Assert.That(_Keys(_Database(server, "information_schema")), Is.Empty);
		Assert.That(_Keys(_Database(server, "performance_schema")), Is.Empty);
		Assert.That(_Keys(server), Is.Empty);
		Assert.That(_Keys(_Children(_Database(server, _Second)).First()), Is.Empty, "Not for the folders of a database.");
	}


	/// <summary>Tests that the provider switches within its session: temporary tables and user variables are kept, the connection
	///          string and the catalog use the new database.</summary>
	[Test]
	public void ChangeDatabase_KeepsSession()
	{
		_Open();
		_Scalar("CREATE TEMPORARY TABLE tmp_switch (id INT)");
		_Scalar("INSERT INTO tmp_switch VALUES (42)");
		_Scalar("SET @switch_value = 7");

		_Wait(_Provider!.ChangeDatabaseAsync(_Second));

		Assert.That(_Scalar("SELECT DATABASE()"), Is.EqualTo(_Second));
		Assert.That(Convert.ToInt32(_Scalar("SELECT id FROM `" + _First + "`.tmp_switch")), Is.EqualTo(42), "The temporary table is kept.");
		Assert.That(Convert.ToInt32(_Scalar("SELECT @switch_value")), Is.EqualTo(7), "The user variable is kept.");
		Assert.That(((MySqlBaseCatalog) _Provider.Catalog).DefaultDatabase, Is.EqualTo(_Second));

		DbConnectionStringBuilder cs = new() { ConnectionString = _Provider.EnhancedConnectionString };
		Assert.That(cs["Database"], Is.EqualTo(_Second));
		Assert.That(cs.Keys.Cast<string>().Count(m => m.Equals("Database", StringComparison.OrdinalIgnoreCase) || m.Equals("Initial Catalog", StringComparison.OrdinalIgnoreCase)),
					Is.EqualTo(1));

		_Wait(_Provider.CloseAsync());
		_Wait(_Provider.OpenAsync());
		Assert.That(_Scalar("SELECT DATABASE()"), Is.EqualTo(_Second), "A connection opened later uses the database.");
	}


	/// <summary>Tests that a database the server refuses leaves the provider unchanged.</summary>
	[Test]
	public void ChangeDatabase_Unknown()
	{
		_Open();
		string before = _Provider!.EnhancedConnectionString;

		Assert.That(() => _Wait(_Provider.ChangeDatabaseAsync(_Second + "_missing")), Throws.InstanceOf<DbException>());
		Assert.That(_Provider.EnhancedConnectionString, Is.EqualTo(before));
		Assert.That(_Scalar("SELECT DATABASE()"), Is.EqualTo(_First));
		Assert.That(((MySqlBaseCatalog) _Provider.Catalog).DefaultDatabase, Is.EqualTo(_First));
	}


	/// <summary>Tests that a closed provider without enhanced connection string only gets the setting, and that empty names are
	///          refused.</summary>
	[Test]
	public void ChangeDatabase_Closed()
	{
		MySqlBaseProvider p = _CreateProvider();
		p.Database = "a";

		_Wait(p.ChangeDatabaseAsync("b"));
		Assert.That(p.Database, Is.EqualTo("b"));
		Assert.That(p.EnhancedConnectionString, Is.Empty);
		Assert.That(() => _Wait(p.ChangeDatabaseAsync(" ")), Throws.ArgumentException);
	}


	/// <summary>Tests the editor: texts, the save option, the switch through the host and the explorer after the switch.</summary>
	[Test]
	public void Editor_Switch()
	{
		ICatalogItem server = _Open();
		MySqlBaseDatabaseItem second = _Database(server, _Second);
		List<bool> calls = [];

		using(_SwitchDatabaseEditor disabled = new(second, _HostedContext(second, calls, false)))
		{
			Assert.That(disabled._SaveCheckBox.Enabled, Is.False);
		}

		using _SwitchDatabaseEditor editor = new(second, _HostedContext(second, calls));
		Assert.That(editor.Title, Is.EqualTo("Switch to Database: " + _Second));
		Assert.That(editor.AcceptText, Is.EqualTo("&Switch"));
		Assert.That(editor._SaveCheckBox.Enabled, Is.True);
		Assert.That(editor.Error, Is.Null);

		editor._SaveCheckBox.Checked = true;
		List<string> progress = [];
		Assert.That(_Wait(editor.RunAsync(new Progress<string>(progress.Add), CancellationToken.None)), Is.Null);
		Assert.That(calls, Is.EqualTo(new[] { true }));
		Assert.That(editor.GetResult().Changed, Is.True);
		Assert.That(_Scalar("SELECT DATABASE()"), Is.EqualTo(_Second));

		_Provider!.Catalog.Invalidate();
		MySqlBaseDatabaseItem first = _Database(server, _First);
		second = _Database(server, _Second);
		Assert.That(second.IsDefault, Is.True);
		Assert.That(second.Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.False);
		Assert.That(first.IsDefault, Is.False);
		Assert.That(first.Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.True);
		Assert.That(second.Flags.HasFlag(CatalogItemFlag.CURRENT), Is.True, "The explorer shows it in bold.");
		Assert.That(first.Flags.HasFlag(CatalogItemFlag.CURRENT), Is.False);
		Assert.That(_Keys(second), Is.Empty);
		Assert.That(_Keys(first), Is.EqualTo(new[] { "switchdatabase" }));
	}
}
