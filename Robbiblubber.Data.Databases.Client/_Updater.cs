namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Install.Kangaroo;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class checks for updates with Kangaroo and installs them.</summary>
/// <remarks><para>The check starts with the application in the background (<see cref="_Begin"/>), so that a slow or missing
///          network does not delay the start. An application that has not been installed from a Kangaroo repository has no
///          updates.</para>
///          <para>If the result is there before the first window is shown (<see cref="_OnStartup"/>), a required update is offered
///          and, if updates are installed automatically (<see cref="_Settings._AutoUpdate"/>), an available update is installed
///          at once. A result that comes later (<see cref="_Attach"/>) never closes the application by itself: a required update
///          is offered, an available update is shown in the SQL windows or, if updates are installed automatically, installed at
///          the next start (<see cref="_Settings._UpdatePending"/>), for which the start waits for the check.</para>
///          <para>To install an update while windows are open, the windows are closed as usual (<see cref="_InstallNow"/>); the
///          installer is started when the application ends (<see cref="_OnExit"/>) and starts it again after the update.</para></remarks>
[SupportedOSPlatform("windows")]
internal static class _Updater
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Installation key of rqoon in the Kangaroo repository.</summary>
	internal const string _KEY = "rqoon";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Time in milliseconds the start waits for the check if an update is pending.</summary>
	private const int _PENDING_WAIT = 10000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Running or completed check, NULL if no check has been started.</summary>
	private static Task<_IUpdate?>? _Task = null;

	/// <summary>Determines if the result of the start check has been handled.</summary>
	private static bool _Handled = false;

	/// <summary>Determines if the installer is started when the application ends.</summary>
	private static bool _InstallOnExit = false;

	/// <summary>Error of the last check, NULL if it has not failed with an error.</summary>
	private static volatile Exception? _LastError = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static events                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the result of a check is there (<see cref="_Current"/>).</summary>
	internal static event EventHandler? _Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the method that checks for updates.</summary>
	/// <remarks>Tests replace it.</remarks>
	internal static Func<_IUpdate?> _Open
	{
		get; set;
	} = _OpenKangaroo;


	/// <summary>Gets or sets the method that asks whether a required update is installed; the argument is the owner window, NULL
	///          if there is none.</summary>
	/// <remarks>Tests replace it.</remarks>
	internal static Func<IWin32Window?, _IUpdate, bool> _AskRequired
	{
		get; set;
	} = _ShowRequired;


	/// <summary>Gets or sets the method that saves the settings when the pending flag changes.</summary>
	/// <remarks>Tests replace it, so that they do not write the settings file.</remarks>
	internal static Action _SaveSettings
	{
		get; set;
	} = _Settings._Save;


	/// <summary>Gets the result of the last check, NULL before the first result.</summary>
	internal static _IUpdate? _Current
	{
		get; private set;
	}


	/// <summary>Gets if an update can be installed.</summary>
	internal static bool _IsAvailable
	{
		get { return ((_Current is not null) && _Current._HasRepository && (_Current._UpdateAvailable || _Current._UpdateRequired)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Decides what is done with the result of a check.</summary>
	/// <param name="update">Result, NULL if the check has failed.</param>
	/// <param name="automatic">Determines if updates are installed automatically.</param>
	/// <param name="started">Determines if windows are shown already.</param>
	/// <returns>Returns the action.</returns>
	internal static _UpdateAction _Decide(_IUpdate? update, bool automatic, bool started)
	{
		if((update is null) || (!update._HasRepository)) { return _UpdateAction.NONE; }
		if(update._UpdateRequired) { return ((automatic && (!started)) ? _UpdateAction.INSTALL : _UpdateAction.REQUIRE); }
		if(!update._UpdateAvailable) { return _UpdateAction.NONE; }
		if(!automatic) { return _UpdateAction.NOTIFY; }
		return (started ? _UpdateAction.PEND : _UpdateAction.INSTALL);
	}


	/// <summary>Starts the check in the background.</summary>
	internal static void _Begin()
	{
		_Handled = false;
		_InstallOnExit = false;
		_Task = Task.Run(() => _TryOpen());
	}


	/// <summary>Handles the result of the check before the first window is shown, if it is there; if an update is pending, the
	///          check is waited for.</summary>
	/// <returns>Returns TRUE if the application has to end, because the installer has been started or the user has declined a
	///          required update, otherwise returns FALSE.</returns>
	internal static bool _OnStartup()
	{
		if(_Task is null) { return false; }
		if(_Settings._AutoUpdate && _Settings._UpdatePending)
		{
			try { _Task.Wait(_PENDING_WAIT); }
			catch(Exception) {}
		}
		if(!_Task.IsCompleted) { return false; }

		_Handled = true;
		_SetCurrent(_Task.IsCompletedSuccessfully ? _Task.Result : null);

		switch(_Decide(_Current, _Settings._AutoUpdate, false))
		{
			case _UpdateAction.INSTALL:
				return _Launch(null);
			case _UpdateAction.REQUIRE:
				_Program._CloseSplash();
				if(!_AskRequired(null, _Current!)) { return true; }
				return _Launch(null);
			default:
				if(_Current is not null) { _SetPending(false); }
				return false;
		}
	}


	/// <summary>Handles the result of the check on the user interface thread when it comes, if it has not been handled at the
	///          start.</summary>
	/// <remarks>Has to be called on the user interface thread.</remarks>
	internal static void _Attach()
	{
		if((_Task is null) || _Handled) return;

		_Task.ContinueWith(m => _OnChecked(m.IsCompletedSuccessfully ? m.Result : null), CancellationToken.None,
						   TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
	}


	/// <summary>Handles the result of a check while windows are shown.</summary>
	/// <param name="update">Result, NULL if the check has failed.</param>
	internal static void _OnChecked(_IUpdate? update)
	{
		if(_Handled) return;
		_Handled = true;
		_SetCurrent(update);

		switch(_Decide(update, _Settings._AutoUpdate, true))
		{
			case _UpdateAction.REQUIRE:
				if(_AskRequired(_Program._LastWindow, update!)) { _InstallNow(); }
				else { _Program._Exit(); }
				break;
			case _UpdateAction.PEND:
				_SetPending(true);
				break;
			default:
				if(update is not null) { _SetPending(false); }
				break;
		}
	}


	/// <summary>Checks for updates on request of the user and shows the result.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="offer">Determines if an available update is offered for installation; otherwise the user is told where to
	///                     install it.</param>
	internal static async void _CheckNow(Form owner, bool offer = true)
	{
		Cursor? cursor = Cursor.Current;
		Cursor.Current = Cursors.WaitCursor;
		_IUpdate? update = await Task.Run(() => _TryOpen());
		Cursor.Current = cursor;

		if(update is not null) { _SetCurrent(update); }
		if(owner.IsDisposed) { owner = ((Form?) _Program._LastWindow ?? owner); }
		if(owner.IsDisposed) return;
		string caption = "rqoon:update.caption".LookUp("Updates");
		if(update is null)
		{
			string text = ((_LastError is Exception error) ? "rqoon:update.unreachablereason".LookUp("The update server could not be reached: $ERROR\n\nPlease try again later.", ("ERROR", error.Message))
														   : "rqoon:update.unreachable".LookUp("The update server could not be reached. Please try again later."));
			ThemedMessageBox.Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
		else if(!update._HasRepository)
		{
			ThemedMessageBox.Show(owner, "rqoon:update.norepository".LookUp("This installation of rqoon does not receive updates. Updates are available for installations made with the rqoon installer."),
								  caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
		else if(!(update._UpdateAvailable || update._UpdateRequired))
		{
			ThemedMessageBox.Show(owner, "rqoon:update.current".LookUp("rqoon is up to date (version $VERSION).", ("VERSION", _Format(update._InstalledVersion))),
								  caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
		else if(offer) { _Offer(owner); }
		else
		{
			ThemedMessageBox.Show(owner, "rqoon:update.later".LookUp("Version $VERSION of rqoon is available. Close the settings and choose Help > Install Update to install it.",
																	 ("VERSION", _Format(update._AvailableVersion))),
								  caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
	}


	/// <summary>Asks whether the available update is installed now, and installs it.</summary>
	/// <param name="owner">Owner window.</param>
	internal static void _Offer(IWin32Window owner)
	{
		if(!_IsAvailable) return;

		string text = "rqoon:update.ask".LookUp("Version $VERSION of rqoon is available (installed: $INSTALLED).\n\nInstall it now? rqoon will be closed and started again.",
												  ("VERSION", _Format(_Current!._AvailableVersion)), ("INSTALLED", _Format(_Current._InstalledVersion)));
		if(ThemedMessageBox.Show(owner, text, "rqoon:update.caption".LookUp("Updates"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
		{
			_InstallNow();
		}
	}


	/// <summary>Closes all windows and starts the installer when the application ends.</summary>
	/// <remarks>If the user keeps a window open, for example in a save prompt, nothing is installed.</remarks>
	internal static void _InstallNow()
	{
		_InstallOnExit = true;
		_Program._Exit();
		if(_Program._Context.Forms.Any(m => !m.IsDisposed)) { _InstallOnExit = false; }
	}


	/// <summary>Starts the installer when the application ends, if an update has been requested.</summary>
	internal static void _OnExit()
	{
		if(_InstallOnExit && (_Current is not null)) { _Launch(null); }
		_InstallOnExit = false;
	}


	/// <summary>Waits for the running check.</summary>
	/// <param name="milliseconds">Maximum time in milliseconds.</param>
	/// <returns>Returns TRUE if the check has completed, otherwise returns FALSE.</returns>
	internal static bool _WaitForTest(int milliseconds)
	{
		try
		{
			return (_Task?.Wait(milliseconds) ?? false);
		}
		catch(AggregateException) { return true; }
	}


	/// <summary>Formats a version for messages.</summary>
	/// <param name="version">Version.</param>
	/// <returns>Returns the version with at least three parts.</returns>
	internal static string _Format(Version version)
	{
		if(version.Revision > 0) { return version.ToString(4); }
		return new Version(version.Major, version.Minor, Math.Max(version.Build, 0)).ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks for updates with Kangaroo.</summary>
	/// <returns>Returns the result, NULL if the repository could not be read.</returns>
	/// <remarks>Kangaroo ignores errors while reading the repository; then the available version is 0.0.0.</remarks>
	private static _IUpdate? _OpenKangaroo()
	{
		Installation rval = Installation.Open(_KEY);
		Version available = rval.AvailableVersion;
		if((rval.Repository.Location.Length > 0) && (available.Major == 0) && (available.Minor == 0) && (available.Build <= 0)) { return null; }

		return new _KangarooUpdate(rval);
	}


	/// <summary>Checks for updates; an error is written to the error log and kept in <see cref="_LastError"/>.</summary>
	/// <returns>Returns the result, NULL if the check has failed.</returns>
	private static _IUpdate? _TryOpen()
	{
		try
		{
			_LastError = null;
			return _Open();
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "update check");
			_LastError = ex;
			return null;
		}
	}


	/// <summary>Sets the result of a check and raises <see cref="_Changed"/>.</summary>
	/// <param name="update">Result.</param>
	private static void _SetCurrent(_IUpdate? update)
	{
		_Current = update;
		_Changed?.Invoke(null, EventArgs.Empty);
	}


	/// <summary>Sets and saves whether an update is installed at the next start.</summary>
	/// <param name="pending">Determines if an update is pending.</param>
	private static void _SetPending(bool pending)
	{
		if(_Settings._UpdatePending == pending) return;

		_Settings._UpdatePending = pending;
		_SaveSettings();
	}


	/// <summary>Starts the installer.</summary>
	/// <param name="owner">Owner window of error messages, NULL if there is none.</param>
	/// <returns>Returns TRUE if the installer has been started, otherwise returns FALSE.</returns>
	private static bool _Launch(IWin32Window? owner)
	{
		_SetPending(false);
		try
		{
			if(_Current?._Install() ?? false) { return true; }
		}
		catch(Exception ex)
		{
			_Program._CloseSplash();
			ThemedMessageBox.Show(owner, "rqoon:update.failed".LookUp("The update could not be started: $ERROR", ("ERROR", ex.Message)),
								  "rqoon:update.caption".LookUp("Updates"), MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
		return false;
	}


	/// <summary>Asks whether a required update is installed.</summary>
	/// <param name="owner">Owner window, NULL if there is none.</param>
	/// <param name="update">Result of the check.</param>
	/// <returns>Returns TRUE if the update is installed, FALSE if the application ends.</returns>
	private static bool _ShowRequired(IWin32Window? owner, _IUpdate update)
	{
		string text = "rqoon:update.required".LookUp("This version of rqoon ($INSTALLED) is no longer supported.\n\nInstall version $VERSION now? Otherwise rqoon will be closed.",
													   ("INSTALLED", _Format(update._InstalledVersion)), ("VERSION", _Format(update._AvailableVersion)));
		return (ThemedMessageBox.Show(owner, text, "rqoon:update.caption".LookUp("Updates"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _KangarooUpdate                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements the result of an update check with Kangaroo.</summary>
	/// <param name="installation">Installation.</param>
	[SupportedOSPlatform("windows")]
	private sealed class _KangarooUpdate(Installation installation): _IUpdate
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] _IUpdate                                                                                         //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public bool _HasRepository
		{
			get { return (installation.Repository.Location.Length > 0); }
		}


		/// <inheritdoc/>
		public Version _InstalledVersion
		{
			get { return installation.InstalledVersion; }
		}


		/// <inheritdoc/>
		public Version _AvailableVersion
		{
			get { return installation.AvailableVersion; }
		}


		/// <inheritdoc/>
		public bool _UpdateAvailable
		{
			get { return installation.UpdateAvailable; }
		}


		/// <inheritdoc/>
		public bool _UpdateRequired
		{
			get { return installation.UpdateRequired; }
		}


		/// <inheritdoc/>
		public bool _Install()
		{
			return installation.Update(installation.UpdateRequired);
		}
	}
}
