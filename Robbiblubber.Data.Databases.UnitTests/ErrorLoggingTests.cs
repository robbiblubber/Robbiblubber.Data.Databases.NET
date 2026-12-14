namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Client;
using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.Remote;
using Robbiblubber.Spellbook;



/// <summary>This class tests that errors which used to be ignored are written to the error log: the plug-in list, the availability
///          check of explorer commands, the update check and the profile files of ODBC and remote connections.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class ErrorLoggingTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Error log of the test.</summary>
	private _TestErrorLog _Log = null!;

	/// <summary>Error log before the test.</summary>
	private IErrorLog? _Previous = null;

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Installs the error log of the test and creates the temporary directory.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_Previous = ErrorLog.Current;
		_Log = new();
		ErrorLog.Current = _Log;

		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);
	}


	/// <summary>Restores the error log and deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		ErrorLog.Current = _Previous;
		try
		{
			Directory.Delete(_Dir, true);
		}
		catch(IOException) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>A plug-in list that cannot be read is written to the error log and kept in <see cref="PlugInManager.ListError"/>.</summary>
	[Test]
	public void PlugInList_Locked_Logged()
	{
		string list = Path.Combine(_Dir, "rqoon.plugins");
		File.WriteAllText(list, "disabled = [ \"x.dll\" ];");

		using(FileStream locked = new(list, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			using PlugInManager manager = new(list, _Dir);
			Assert.That(manager.ListError, Is.InstanceOf<IOException>());
		}
		Assert.That(_Log._Entries.Select(m => m.Context), Has.Some.StartsWith("plug-ins: read list"));
	}


	/// <summary>A readable plug-in list has no error, and a refresh after an error clears it.</summary>
	[Test]
	public void PlugInList_Readable_NoError()
	{
		string list = Path.Combine(_Dir, "rqoon.plugins");
		File.WriteAllText(list, "disabled = [ \"x.dll\" ];");

		PlugInManager manager;
		using(FileStream locked = new(list, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			manager = new(list, _Dir);
		}
		using(manager)
		{
			Assert.That(manager.ListError, Is.Not.Null);
			manager.Refresh();
			Assert.That(manager.ListError, Is.Null);
		}
	}


	/// <summary>An explorer command whose availability check throws is left out and written to the error log once.</summary>
	[Test]
	public void CatalogCommand_IsAvailableThrows_LoggedOnce()
	{
		TestProvider provider = new() { CatalogFactory = m => new TestCatalog(m, c => [new TestCatalogItem(c, null, "public", CatalogKind.Schema)]) };
		ICatalogItem item = provider.Catalog.Items[0];
		TestCatalogCommand working = new("errorlog.working", CatalogCommandKind.NEW);
		_BrokenCommand broken = new();

		CatalogCommands.Register(TestProviderDescriptor.KEY, working);
		CatalogCommands.Register(TestProviderDescriptor.KEY, broken);
		try
		{
			Assert.That(CatalogCommands.GetCommands(item), Does.Contain(working).And.Not.Contain(broken));
			Assert.That(CatalogCommands.GetCommands(item), Does.Contain(working).And.Not.Contain(broken));
		}
		finally
		{
			CatalogCommands.Unregister(TestProviderDescriptor.KEY, working.Key);
			CatalogCommands.Unregister(TestProviderDescriptor.KEY, broken.Key);
		}

		_Entry[] logged = _Log._Entries.Where(m => m.Context?.Contains(nameof(_BrokenCommand)) ?? false).ToArray();
		Assert.That(logged, Has.Length.EqualTo(1));
		Assert.That(logged[0].Exception.Message, Is.EqualTo("Broken"));
	}


	/// <summary>An update check that throws is written to the error log.</summary>
	[Test]
	public void UpdateCheck_Throws_Logged()
	{
		Func<_IUpdate?> open = _Updater._Open;
		Action save = _Updater._SaveSettings;
		try
		{
			_Updater._SaveSettings = () => {};
			_Updater._Open = () => throw new InvalidOperationException("No network");
			_Updater._Begin();
			_Updater._WaitForTest(5000);

			Assert.That(_Log._Entries.Any(m => (m.Context == "update check") && (m.Exception.Message == "No network")), Is.True);
		}
		finally
		{
			_Updater._Open = () => null;
			_Updater._Begin();
			_Updater._WaitForTest(5000);
			_Updater._Open = open;
			_Updater._SaveSettings = save;
		}
	}


	/// <summary>An ODBC profile file that cannot be written is written to the error log; the profile is kept in memory.</summary>
	[Test]
	public void OdbcProfile_WriteFails_Logged()
	{
		string blocker = Path.Combine(_Dir, "blocker");
		File.WriteAllText(blocker, string.Empty);
		try
		{
			_OdbcProfile._FileName = Path.Combine(blocker, "odbc.profiles");
			_OdbcProfile._Reset();
			_OdbcProfile._Set("errorlog", "Driver=Test", new("TestDB", "1.0", null, "\"", "\"", []));

			Assert.That(_Log._Entries.Select(m => m.Context), Has.Some.EqualTo("ODBC profiles: writing"));
			Assert.That(_OdbcProfile._Get("errorlog")._DbmsName, Is.EqualTo("TestDB"));
		}
		finally
		{
			_OdbcProfile._FileName = null;
			_OdbcProfile._Reset();
		}
	}


	/// <summary>A profile file of a remote host that cannot be written is written to the error log; the profile is kept in
	///          memory.</summary>
	[Test]
	public void RemoteProfile_WriteFails_Logged()
	{
		string blocker = Path.Combine(_Dir, "blocker");
		File.WriteAllText(blocker, string.Empty);
		try
		{
			_RemoteProfile._FileName = Path.Combine(blocker, "remote.profiles");
			_RemoteProfile._Reset();
			_RemoteProfile._Set("errorlog", "jdbc:test", new("TestDB", "1.0", null, "\"", "\"", []));

			Assert.That(_Log._Entries.Select(m => m.Context), Has.Some.EqualTo("remote profiles: writing"));
			Assert.That(_RemoteProfile._Get("errorlog")._DbmsName, Is.EqualTo("TestDB"));
		}
		finally
		{
			_RemoteProfile._FileName = null;
			_RemoteProfile._Reset();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Entry                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This record describes an entry of the error log of the tests.</summary>
	/// <param name="Exception">Error.</param>
	/// <param name="Context">Context.</param>
	private sealed record _Entry(Exception Exception, string? Context);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _TestErrorLog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements an error log that keeps the entries in memory.</summary>
	[SupportedOSPlatform("windows")]
	private sealed class _TestErrorLog: IErrorLog
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Gets the entries.</summary>
		internal List<_Entry> _Entries
		{
			get;
		} = [];



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IErrorLog                                                                                        //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <inheritdoc/>
		public void Write(Exception exception, string? context = null)
		{
			lock(_Entries) { _Entries.Add(new(exception, context)); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _BrokenCommand                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements an explorer command whose availability check throws.</summary>
	[SupportedOSPlatform("windows")]
	private sealed class _BrokenCommand: ICatalogCommand
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] ICatalogCommand                                                                                  //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <inheritdoc/>
		public string Key
		{
			get { return "errorlog.broken"; }
		}


		/// <inheritdoc/>
		public CatalogCommandKind Kind
		{
			get { return CatalogCommandKind.NEW; }
		}


		/// <inheritdoc/>
		public string Text
		{
			get { return "Broken"; }
		}


		/// <inheritdoc/>
		public int Order
		{
			get { return 0; }
		}


		/// <inheritdoc/>
		public bool IsAvailable(ICatalogItem item)
		{
			throw new InvalidOperationException("Broken");
		}


		/// <inheritdoc/>
		public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
		{
			return Task.FromResult(CatalogCommandResult.None);
		}
	}
}
