namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MongoDb;
using Robbiblubber.Data.Databases.MongoDb.Controls;
using Robbiblubber.Data.MongoDb;



/// <summary>This class tests "Switch to Database…" of MongoDB (<see cref="MongoDbProvider.ChangeDatabaseAsync"/>).</summary>
/// <remarks>The tests that need a server run only if the environment variable <c>RQOON_TEST_MONGODB</c> holds a connection string
///          (see <see cref="MongoDbTests"/>); each of them works in two databases of its own, which are dropped afterwards. The
///          tests of the authentication database need no server.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class MongoDbSwitchDatabaseTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_MONGODB";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL before it is opened.</summary>
	private MongoDbProvider? _Provider = null;

	/// <summary>Database the provider is opened with.</summary>
	private string _First = string.Empty;

	/// <summary>Database the tests switch to.</summary>
	private string _Second = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and its commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		if(DbProviders.Find(typeof(MongoDbProvider)) is null) { DbProviders.Register(new MongoDbProviderDescriptor()); }
		CatalogCommands.Discover(typeof(MongoDbVisuals).Assembly);
	}


	/// <summary>Drops the databases of the test and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			if(_Provider.State == DbProviderState.OPEN)
			{
				MongoDbConnection cn = (MongoDbConnection) _Provider.Connection;
				cn.Client.DropDatabase(_First);
				cn.Client.DropDatabase(_Second);
			}
		}
		finally
		{
			_Wait(_Provider.DisposeAsync().AsTask());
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


	/// <summary>Gets the keys of the connection commands of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == CatalogCommandKind.CONNECTION).Select(m => m.Key).ToArray();
	}


	/// <summary>Switches a provider that is not open and returns its authentication database.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns <see cref="MongoDbProvider.AuthSource"/>, or the authentication database of the enhanced connection
	///          string if that is set.</returns>
	private static string _SwitchAuthSource(MongoDbProvider provider)
	{
		_Wait(provider.ChangeDatabaseAsync("other"));
		if(string.IsNullOrWhiteSpace(provider.EnhancedConnectionString)) { return provider.AuthSource; }

		MongoDbConnectionStringBuilder cs = new(provider.EnhancedConnectionString);
		Assert.That(cs.Database, Is.EqualTo("other"));
		return cs.AuthSource;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server in the first database, or ignores the test if no server is configured; both
	///          databases get a collection.</summary>
	/// <returns>Returns the server item.</returns>
	private ICatalogItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		string id = Guid.NewGuid().ToString("N")[..8];
		_First = ("rqoon_test_" + id + "_a");
		_Second = ("rqoon_test_" + id + "_b");

		_Provider = new() { EnhancedConnectionString = "Uri=" + cs + ";Database=" + _First };
		_Wait(_Provider.OpenAsync());

		MongoDbConnection cn = (MongoDbConnection) _Provider.Connection;
		cn.Client.GetDatabase(_First).CreateCollection("first");
		cn.Client.GetDatabase(_Second).CreateCollection("second");

		return _Provider.Catalog.Items[0];
	}


	/// <summary>Gets a database of the server, loaded again.</summary>
	/// <param name="server">Server item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the database.</returns>
	private static MongoDbDatabaseItem _Database(ICatalogItem server, string name)
	{
		server.Invalidate();
		return (MongoDbDatabaseItem) _Wait(server.GetChildrenAsync().AsTask()).Single(m => m.Name == name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where "Switch to Database…" is available.</summary>
	[Test]
	public void Commands_Available()
	{
		ICatalogItem server = _Open();

		Assert.That(_Keys(_Database(server, _First)), Is.Empty, "Not for the database of the connection.");
		Assert.That(_Keys(_Database(server, _Second)), Is.EqualTo(new[] { "switchdatabase" }));
		Assert.That(_Keys(_Database(server, "admin")), Is.EqualTo(new[] { "switchdatabase" }));
		Assert.That(_Keys(_Database(server, "local")), Is.Empty);
		Assert.That(_Keys(server), Is.Empty);
	}


	/// <summary>Tests that the provider, the catalog and connections opened later switch.</summary>
	[Test]
	public void ChangeDatabase_Open()
	{
		ICatalogItem server = _Open();
		MongoDbCatalog catalog = (MongoDbCatalog) _Provider!.Catalog;
		Assert.That(catalog.DefaultDatabase, Is.EqualTo(_First));

		_Wait(_Provider.ChangeDatabaseAsync(_Second));

		Assert.That(_Provider.Connection.Database, Is.EqualTo(_Second));
		Assert.That(catalog.DefaultDatabase, Is.EqualTo(_Second));
		Assert.That(catalog._GetDatabaseExpression(_Second), Is.EqualTo("db"));
		Assert.That(catalog._GetDatabaseExpression(_First), Does.StartWith("db.getSiblingDB("));
		Assert.That(new MongoDbConnectionStringBuilder(_Provider.EnhancedConnectionString).Database, Is.EqualTo(_Second));

		Assert.That(_Database(server, _Second).Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.False, "The explorer loads the database at once.");
		Assert.That(_Database(server, _Second).Flags.HasFlag(CatalogItemFlag.CURRENT), Is.True, "The explorer shows it in bold.");
		Assert.That(_Database(server, _First).Flags.HasFlag(CatalogItemFlag.CURRENT), Is.False);
		Assert.That(catalog.DefaultDatabase, Is.EqualTo(_Second), "Loading the server keeps the database.");

		using DbConnection other = _Wait(_Provider.OpenConnectionAsync());
		Assert.That(other.Database, Is.EqualTo(_Second));
	}


	/// <summary>Tests that invalid names are refused and leave the provider unchanged.</summary>
	[Test]
	public void ChangeDatabase_Invalid()
	{
		_Open();
		string before = _Provider!.EnhancedConnectionString;

		Assert.That(() => _Wait(_Provider.ChangeDatabaseAsync("a.b")), Throws.ArgumentException);
		Assert.That(_Provider.EnhancedConnectionString, Is.EqualTo(before));
		Assert.That(_Provider.Connection.Database, Is.EqualTo(_First));
		Assert.That(((MongoDbCatalog) _Provider.Catalog).DefaultDatabase, Is.EqualTo(_First));
	}


	/// <summary>Tests that the authentication database is kept where it follows the database of the connection.</summary>
	[Test]
	public void ChangeDatabase_AuthSource()
	{
		Assert.That(_SwitchAuthSource(new() { Database = "shop", Username = "u" }), Is.EqualTo("shop"));
		Assert.That(_SwitchAuthSource(new() { Username = "u" }), Is.EqualTo("admin"));
		Assert.That(_SwitchAuthSource(new() { Database = "shop", AuthSource = "users" }), Is.EqualTo("users"));
		Assert.That(_SwitchAuthSource(new() { Database = "shop", UseSrv = true }), Is.Empty, "DNS seed lists get it from DNS.");
		Assert.That(_SwitchAuthSource(new() { Database = "shop", Authentication = MongoDbAuthentication.X509 }), Is.Empty);

		Assert.That(_SwitchAuthSource(new() { EnhancedConnectionString = "Uri=mongodb://u:p@localhost/shop" }), Is.EqualTo("shop"));
		Assert.That(_SwitchAuthSource(new() { EnhancedConnectionString = "Uri=mongodb://u:p@localhost/" }), Is.EqualTo("admin"));
		Assert.That(_SwitchAuthSource(new() { EnhancedConnectionString = "Uri=mongodb://u:p@localhost/shop?authSource=users" }), Is.Empty);
		Assert.That(_SwitchAuthSource(new() { EnhancedConnectionString = "Uri=mongodb+srv://u:p@cluster0.example.net/shop" }), Is.Empty);
		Assert.That(_SwitchAuthSource(new() { EnhancedConnectionString = "Uri=mongodb://localhost/shop?authMechanism=MONGODB-X509" }), Is.Empty);
		Assert.That(_SwitchAuthSource(new() { EnhancedConnectionString = "Host=localhost;Database=shop;User=u" }), Is.EqualTo("shop"));
	}


	/// <summary>Tests the editor: texts, the save option and the switch through the host.</summary>
	[Test]
	public void Editor_Switch()
	{
		ICatalogItem server = _Open();
		MongoDbDatabaseItem second = _Database(server, _Second);
		List<bool> calls = [];
		CatalogCommandContext context = new(second, null)
		{
			CanSaveConnection = true,
			ConfigureConnections = async (change, save, cancellationToken) =>
			{
				calls.Add(save);
				await change(_Provider!, cancellationToken);
			}
		};

		using _SwitchDatabaseEditor editor = new(second, context);
		Assert.That(editor.Title, Is.EqualTo("Switch to Database: " + _Second));
		Assert.That(editor._SaveCheckBox.Enabled, Is.True);

		Assert.That(_Wait(editor.RunAsync(new Progress<string>(), CancellationToken.None)), Is.Null);
		Assert.That(calls, Is.EqualTo(new[] { false }));
		Assert.That(editor.GetResult().Changed, Is.True);
		Assert.That(_Provider!.Connection.Database, Is.EqualTo(_Second));
		Assert.That(_Keys(_Database(server, _Second)), Is.Empty);
		Assert.That(_Keys(_Database(server, _First)), Is.EqualTo(new[] { "switchdatabase" }));
	}
}
