namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Client;



/// <summary>This class tests the update logic of rqoon (<c>_Updater</c>).</summary>
[TestFixture][SupportedOSPlatform("windows")][NonParallelizable]
public class UpdaterTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Saved setting for automatic updates.</summary>
	private bool _AutoUpdate;

	/// <summary>Saved pending flag.</summary>
	private bool _UpdatePending;

	/// <summary>Number of times the settings have been saved.</summary>
	private int _Saves;

	/// <summary>Saved check method.</summary>
	private Func<_IUpdate?> _Open = null!;

	/// <summary>Saved question for required updates.</summary>
	private Func<IWin32Window?, _IUpdate, bool> _Ask = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Saves the settings and replaces the methods with side effects.</summary>
	[SetUp]
	public void SetupTest()
	{
		_AutoUpdate = _Settings._AutoUpdate;
		_UpdatePending = _Settings._UpdatePending;
		_Saves = 0;
		_Open = _Updater._Open;
		_Ask = _Updater._AskRequired;
		_Updater._SaveSettings = () => _Saves++;
		_Updater._AskRequired = (_, _) => throw new AssertionException("Unexpected question.");
	}


	/// <summary>Restores the settings and the methods.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Settings._AutoUpdate = false;
		_Settings._UpdatePending = false;
		_Updater._Open = () => null;
		_Updater._Begin();
		_Updater._WaitForTest(5000);
		_Updater._OnStartup();
		_Settings._AutoUpdate = _AutoUpdate;
		_Settings._UpdatePending = _UpdatePending;
		_Updater._SaveSettings = _Settings._Save;
		_Updater._Open = _Open;
		_Updater._AskRequired = _Ask;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Starts a check with a result and waits for it.</summary>
	/// <param name="update">Result.</param>
	private static void _Check(_IUpdate? update)
	{
		_Updater._Open = () => update;
		_Updater._Begin();
		Assert.That(_Updater._WaitForTest(5000), Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the decisions.</summary>
	/// <param name="repository">Determines if there is a repository.</param>
	/// <param name="available">Determines if an update is available.</param>
	/// <param name="required">Determines if an update is required.</param>
	/// <param name="automatic">Determines if updates are installed automatically.</param>
	/// <param name="started">Determines if windows are shown.</param>
	/// <param name="expected">Expected action (<c>_UpdateAction</c>).</param>
	[TestCase(false, true, true, true, false, (int) _UpdateAction.NONE)]
	[TestCase(true, false, false, true, false, (int) _UpdateAction.NONE)]
	[TestCase(true, true, false, false, false, (int) _UpdateAction.NOTIFY)]
	[TestCase(true, true, false, false, true, (int) _UpdateAction.NOTIFY)]
	[TestCase(true, true, false, true, false, (int) _UpdateAction.INSTALL)]
	[TestCase(true, true, false, true, true, (int) _UpdateAction.PEND)]
	[TestCase(true, true, true, false, false, (int) _UpdateAction.REQUIRE)]
	[TestCase(true, true, true, true, false, (int) _UpdateAction.INSTALL)]
	[TestCase(true, true, true, true, true, (int) _UpdateAction.REQUIRE)]
	public void Decide(bool repository, bool available, bool required, bool automatic, bool started, int expected)
	{
		_FakeUpdate update = new() { _HasRepository = repository, _UpdateAvailable = available, _UpdateRequired = required };
		Assert.That(_Updater._Decide(update, automatic, started), Is.EqualTo((_UpdateAction) expected));
		Assert.That(_Updater._Decide(null, automatic, started), Is.EqualTo(_UpdateAction.NONE));
	}


	/// <summary>Tests the version format.</summary>
	[Test]
	public void Format()
	{
		Assert.Multiple(() =>
		{
			Assert.That(_Updater._Format(new Version(4, 0)), Is.EqualTo("4.0.0"));
			Assert.That(_Updater._Format(new Version(4, 1, 2)), Is.EqualTo("4.1.2"));
			Assert.That(_Updater._Format(new Version(4, 1, 2, 3)), Is.EqualTo("4.1.2.3"));
		});
	}


	/// <summary>Tests that an available update is installed at the start if updates are installed automatically.</summary>
	[Test]
	public void Startup_Automatic_Installs()
	{
		_Settings._AutoUpdate = true;
		_Settings._UpdatePending = true;
		_FakeUpdate update = new() { _UpdateAvailable = true };
		_Check(update);

		Assert.Multiple(() =>
		{
			Assert.That(_Updater._OnStartup(), Is.True);
			Assert.That(update._Installs, Is.EqualTo(1));
			Assert.That(_Settings._UpdatePending, Is.False);
			Assert.That(_Saves, Is.EqualTo(1));
		});
	}


	/// <summary>Tests that an available update is only shown if updates are not installed automatically.</summary>
	[Test]
	public void Startup_Manual_Notifies()
	{
		_Settings._AutoUpdate = false;
		_Settings._UpdatePending = false;
		_FakeUpdate update = new() { _UpdateAvailable = true };
		int changed = 0;
		EventHandler handler = (s, e) => changed++;
		_Updater._Changed += handler;
		try
		{
			_Check(update);
			Assert.Multiple(() =>
			{
				Assert.That(_Updater._OnStartup(), Is.False);
				Assert.That(update._Installs, Is.EqualTo(0));
				Assert.That(_Updater._IsAvailable, Is.True);
				Assert.That(_Updater._Current, Is.SameAs(update));
				Assert.That(changed, Is.EqualTo(1));
			});
		}
		finally { _Updater._Changed -= handler; }
	}


	/// <summary>Tests that the application ends if the user declines a required update.</summary>
	[Test]
	public void Startup_Required_Declined()
	{
		_Settings._AutoUpdate = false;
		_FakeUpdate update = new() { _UpdateAvailable = true, _UpdateRequired = true };
		int asked = 0;
		_Updater._AskRequired = (owner, u) => { asked++; return false; };
		_Check(update);

		Assert.Multiple(() =>
		{
			Assert.That(_Updater._OnStartup(), Is.True);
			Assert.That(asked, Is.EqualTo(1));
			Assert.That(update._Installs, Is.EqualTo(0));
		});
	}


	/// <summary>Tests that a required update is installed if the user agrees.</summary>
	[Test]
	public void Startup_Required_Accepted()
	{
		_Settings._AutoUpdate = false;
		_FakeUpdate update = new() { _UpdateAvailable = true, _UpdateRequired = true };
		_Updater._AskRequired = (owner, u) => true;
		_Check(update);

		Assert.That(_Updater._OnStartup(), Is.True);
		Assert.That(update._Installs, Is.EqualTo(1));
	}


	/// <summary>Tests that an update found while windows are open is installed at the next start.</summary>
	[Test]
	public void Started_Automatic_Pends()
	{
		_Settings._AutoUpdate = true;
		_Settings._UpdatePending = false;
		_FakeUpdate update = new() { _UpdateAvailable = true };
		_Updater._Open = () => update;
		_Updater._Begin();
		_Updater._OnChecked(update);

		Assert.Multiple(() =>
		{
			Assert.That(update._Installs, Is.EqualTo(0));
			Assert.That(_Settings._UpdatePending, Is.True);
			Assert.That(_Saves, Is.EqualTo(1));
		});
	}


	/// <summary>Tests that a failed check keeps a pending update.</summary>
	[Test]
	public void Startup_Failed_KeepsPending()
	{
		_Settings._AutoUpdate = true;
		_Settings._UpdatePending = true;
		_Updater._Open = () => throw new HttpRequestException("offline");
		_Updater._Begin();
		Assert.That(_Updater._WaitForTest(5000), Is.True);

		Assert.Multiple(() =>
		{
			Assert.That(_Updater._OnStartup(), Is.False);
			Assert.That(_Updater._Current, Is.Null);
			Assert.That(_Settings._UpdatePending, Is.True);
			Assert.That(_Saves, Is.EqualTo(0));
		});
	}


	/// <summary>Tests that the current version clears a pending update.</summary>
	[Test]
	public void Startup_Current_ClearsPending()
	{
		_Settings._AutoUpdate = true;
		_Settings._UpdatePending = true;
		_Check(new _FakeUpdate());

		Assert.Multiple(() =>
		{
			Assert.That(_Updater._OnStartup(), Is.False);
			Assert.That(_Updater._IsAvailable, Is.False);
			Assert.That(_Settings._UpdatePending, Is.False);
		});
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _FakeUpdate                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements an update check result for tests.</summary>
	[SupportedOSPlatform("windows")]
	private sealed class _FakeUpdate: _IUpdate
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the number of times the installer has been started.</summary>
		public int _Installs
		{
			get; private set;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] _IUpdate                                                                                         //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public bool _HasRepository
		{
			get; init;
		} = true;


		/// <inheritdoc/>
		public Version _InstalledVersion
		{
			get; init;
		} = new(4, 0, 0);


		/// <inheritdoc/>
		public Version _AvailableVersion
		{
			get; init;
		} = new(4, 1, 0);


		/// <inheritdoc/>
		public bool _UpdateAvailable
		{
			get; init;
		}


		/// <inheritdoc/>
		public bool _UpdateRequired
		{
			get; init;
		}


		/// <inheritdoc/>
		public bool _Install()
		{
			_Installs++;
			return true;
		}
	}
}
