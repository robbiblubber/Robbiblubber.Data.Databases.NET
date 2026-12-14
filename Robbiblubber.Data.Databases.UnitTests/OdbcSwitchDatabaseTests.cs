namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.Odbc.Controls;



/// <summary>This class tests "Switch to Database…" of generic ODBC connections (<see cref="OdbcProvider.ChangeDatabaseAsync"/>).</summary>
/// <remarks>The tests that need a database run only if the environment variable <c>RQOON_TEST_ODBC</c> holds an ODBC connection
///          string (see <see cref="OdbcTests"/>) whose driver lists several catalogs, for example MariaDB; they work with the
///          catalogs that are there and are ignored if there is no second one. The tests of the attributes need no database.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class OdbcSwitchDatabaseTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ODBC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if the test needs none.</summary>
	private OdbcProvider? _Provider = null;

	/// <summary>Profile file of the test.</summary>
	private string _ProfileFile = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and its commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		if(DbProviders.Find(typeof(OdbcProvider)) is null) { DbProviders.Register(new OdbcProviderDescriptor()); }
		CatalogCommands.Discover(typeof(OdbcVisuals).Assembly);
	}


	/// <summary>Gives the test a profile file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_ProfileFile = Path.Combine(Path.GetTempPath(), "rqoon_test_" + Guid.NewGuid().ToString("N")[..12] + ".profiles");
		_OdbcProfile._FileName = _ProfileFile;
		_OdbcProfile._Reset();
	}


	/// <summary>Closes the provider and deletes the profile file.</summary>
	[TearDown]
	public void TearDownTest()
	{
		try
		{
			if(_Provider is not null) { _Wait(_Provider.DisposeAsync().AsTask()); }
		}
		finally
		{
			_Provider = null;
			_OdbcProfile._FileName = null;
			_OdbcProfile._Reset();
			if(File.Exists(_ProfileFile)) { File.Delete(_ProfileFile); }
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a generic provider for the test database, or ignores the test if no database is configured or the driver
	///          lists less than two user catalogs.</summary>
	/// <returns>Returns the databases of the server item: the current one and another one.</returns>
	private (OdbcContainerItem Current, OdbcContainerItem Other) _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the ODBC connection string of a test database."); }

		_Provider = new() { EnhancedConnectionString = cs!, TreatAs = OdbcProvider.TREAT_AS_GENERIC };
		_Wait(_Provider.OpenAsync());

		List<OdbcContainerItem> databases = _Wait(_Provider.Catalog.Items[0].GetChildrenAsync().AsTask()).OfType<OdbcContainerItem>()
											.Where(m => (m.Kind == CatalogKind.Database) && (!m.Flags.HasFlag(CatalogItemFlag.SYSTEM))).ToList();
		if((databases.Count < 2) || (!databases.Any(m => m.IsCurrent))) { Assert.Ignore("The driver lists less than two user catalogs."); }
		Assert.That(databases.All(m => m.Flags.HasFlag(CatalogItemFlag.CURRENT) == m.IsCurrent), Is.True);

		return (databases.Single(m => m.IsCurrent), databases.First(m => !m.IsCurrent));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where "Switch to Database…" is available.</summary>
	[Test]
	public void Commands_Available()
	{
		(OdbcContainerItem current, OdbcContainerItem other) = _Open();

		Assert.That(_Keys(current), Is.Empty);
		Assert.That(_Keys(other), Is.EqualTo(new[] { "switchdatabase" }));
		Assert.That(_Keys(_Provider!.Catalog.Items[0]), Is.Empty);
	}


	/// <summary>Tests that the connection, connections opened later and the explorer switch.</summary>
	[Test]
	public void ChangeDatabase_Open()
	{
		(_, OdbcContainerItem other) = _Open();
		string name = other.CatalogName!;

		_Wait(_Provider!.ChangeDatabaseAsync(name));

		Assert.That(_Provider.Connection.Database, Is.EqualTo(name).IgnoreCase);
		using(DbConnection later = _Wait(_Provider.OpenConnectionAsync()))
		{
			Assert.That(later.Database, Is.EqualTo(name).IgnoreCase);
		}

		_Provider.Catalog.Invalidate();
		OdbcContainerItem switched = _Wait(_Provider.Catalog.Items[0].GetChildrenAsync().AsTask()).OfType<OdbcContainerItem>().Single(m => m.Name == other.Name);
		Assert.That(switched.IsCurrent, Is.True);
		Assert.That(switched.Flags.HasFlag(CatalogItemFlag.CURRENT), Is.True, "The explorer shows it in bold.");
		Assert.That(_Keys(switched), Is.Empty);
	}


	/// <summary>Tests that a catalog the driver refuses leaves the provider unchanged.</summary>
	[Test]
	public void ChangeDatabase_Unknown()
	{
		(OdbcContainerItem current, _) = _Open();
		string before = _Provider!.EnhancedConnectionString;

		Assert.That(() => _Wait(_Provider.ChangeDatabaseAsync("rqoon_missing_" + Guid.NewGuid().ToString("N")[..8])), Throws.InstanceOf<DbException>());
		Assert.That(_Provider.EnhancedConnectionString, Is.EqualTo(before));
		Assert.That(_Provider.Connection.Database, Is.EqualTo(current.CatalogName).IgnoreCase);
	}


	/// <summary>Tests the attributes and the enhanced connection string: the database is set where it is named, otherwise the
	///          switch cannot be saved.</summary>
	[Test]
	public void ChangeDatabase_Attributes()
	{
		OdbcProvider named = new() { Driver = "x", Attributes = ["Server=localhost", "database=a"] };
		Assert.That(named.CanSaveDatabase, Is.True);
		_Wait(named.ChangeDatabaseAsync("b"));
		Assert.That(named.Attributes, Is.EqualTo(new[] { "Server=localhost", "database=b" }));

		OdbcProvider unnamed = new() { Driver = "x", Attributes = ["Server=localhost"] };
		Assert.That(unnamed.CanSaveDatabase, Is.False);
		_Wait(unnamed.ChangeDatabaseAsync("b"));
		Assert.That(unnamed.Attributes, Is.EqualTo(new[] { "Server=localhost" }));

		OdbcProvider enhanced = new() { EnhancedConnectionString = "Driver={x};Server=localhost;Initial Catalog=a" };
		Assert.That(enhanced.CanSaveDatabase, Is.True);
		_Wait(enhanced.ChangeDatabaseAsync("b"));
		DbConnectionStringBuilder cs = new(true) { ConnectionString = enhanced.EnhancedConnectionString };
		Assert.That(cs["Initial Catalog"], Is.EqualTo("b"));

		Assert.That(new OdbcProvider { EnhancedConnectionString = "DSN=test" }.CanSaveDatabase, Is.False);
		Assert.That(() => _Wait(named.ChangeDatabaseAsync(" ")), Throws.ArgumentException);
	}


	/// <summary>Tests the editor: the save option follows the connection string.</summary>
	[Test]
	public void Editor_Save()
	{
		(_, OdbcContainerItem other) = _Open();
		CatalogCommandContext context = new(other, null) { CanSaveConnection = true };

		using _SwitchDatabaseEditor editor = new(other, context);
		Assert.That(editor.Title, Is.EqualTo("Switch to Database: " + other.Name));
		Assert.That(editor._SaveCheckBox.Enabled, Is.EqualTo(_Provider!.CanSaveDatabase));

		Assert.That(_Wait(editor.RunAsync(new Progress<string>(), CancellationToken.None)), Is.Null);
		Assert.That(_Provider.Connection.Database, Is.EqualTo(other.CatalogName).IgnoreCase);
	}
}
