namespace Robbiblubber.Data.Databases.Client;

using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.History;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Localization.Controls;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class contains the main entry point of the application.</summary>
/// <remarks><para>Only one process runs per user: further starts pass their arguments to the running process and end.</para>
///          <para>The application always shows at least one SQL window. Every SQL window works with its own clone of a connection
///          (<see cref="IDbProvider.Clone"/>), so it has its own connection and transaction; a window can also have no connection. The
///          connection dialog of a SQL window connects it to another connection or opens a new window. The application ends when the
///          last window is closed.</para></remarks>
[SupportedOSPlatform("windows")]
internal static class _Program
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Single instance and configuration key of the application.</summary>
	private const string _APPLICATION_KEY = "robbiblubber.org/rqoon";

	/// <summary>Time in milliseconds the splash window stays open (behind the windows) after the first window has been shown.</summary>
	private const int _SPLASH_TIME = 3000;

	/// <summary>Offset of a new window from the window it was opened from, in logical pixels.</summary>
	private const int _CASCADE_OFFSET = 26;

	/// <summary>Time in milliseconds that closing the SSH tunnels may take when the application ends.</summary>
	private const int _SSH_CLOSE_TIME = 3000;

	/// <summary>Name of the log files.</summary>
	private const string _LOG_NAME = "rqoon";

	/// <summary>Environment variable that provokes an error for testing (see <see cref="_ProvokeError"/>).</summary>
	private const string _DEBUG_ERROR_VARIABLE = "RQOON_DEBUG_ERROR";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Splash window, NULL if it is closed.</summary>
	private static _SplashWindow? _Splash = null;

	/// <summary>Store of the statement histories, NULL until it is used.</summary>
	private static SqlHistoryStore? _Store = null;

	/// <summary>Plug-in list, NULL until it is used.</summary>
	private static PlugInManager? _PlugInList = null;

	/// <summary>Host of the plug-ins, NULL if they have not been loaded.</summary>
	private static PlugInHost? _PlugInHost = null;

	/// <summary>Keys of the warnings that have been shown in this session (see <see cref="_WarnOnce"/>).</summary>
	private static readonly HashSet<string> _Warnings = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the application context.</summary>
	internal static MultiFormApplicationContext _Context
	{
		get; set;
	} = null!;


	/// <summary>Gets the application icon.</summary>
	internal static Icon? _Icon
	{
		get; private set;
	}


	/// <summary>Gets the connection manager with the connection files shown in the connection dialog.</summary>
	internal static ConnectionManager _Connections
	{
		get; private set;
	} = null!;


	/// <summary>Gets or sets the store of the statement histories, shared with the shell.</summary>
	/// <remarks>The store is created on first use; tests replace it with a store in a temporary file.</remarks>
	internal static SqlHistoryStore _HistoryStore
	{
		get { return (_Store ??= new SqlHistoryStore()); }
		set { _Store = value; }
	}


	/// <summary>Gets or sets the host of the plug-ins, NULL if they have not been loaded.</summary>
	/// <remarks>Tests set a host with menu commands.</remarks>
	internal static PlugInHost? _Host
	{
		get { return _PlugInHost; }
		set { _PlugInHost = value; }
	}


	/// <summary>Gets or sets the plug-in list, shared with the shell.</summary>
	/// <remarks>The list is created on first use; tests replace it with a list in a temporary file.</remarks>
	internal static PlugInManager _PlugIns
	{
		get { return (_PlugInList ??= new PlugInManager()); }
		set { _PlugInList = value; }
	}


	/// <summary>Gets the SQL windows.</summary>
	internal static IEnumerable<_SqlWindow> _SqlWindows
	{
		get { return _Context.Forms.OfType<_SqlWindow>(); }
	}


	/// <summary>Gets or sets the SQL window that has been activated last, NULL if none.</summary>
	internal static _SqlWindow? _LastWindow
	{
		get; set;
	}


	/// <summary>Gets the directory of the error log.</summary>
	internal static string _LogDirectory
	{
		get { return Path.Combine(PathOp.UserConfigurationPath, "log"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// application entry point                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>The main entry point of the application.</summary>
	/// <param name="args">Command line arguments (see <see cref="_StartOptions"/>).</param>
	/// <remarks>Errors that nobody handles are written to the error log and shown by the <see cref="ExceptionHandler"/>. An error
	///          during the start, or after the last window has been closed, is shown, and the application ends.</remarks>
	[STAThread]
	internal static void Main(string[] args)
	{
		PathOp.Initialize(_APPLICATION_KEY);
		ErrorLog.Current = new FileErrorLog(_LogDirectory, _LOG_NAME);
		ExceptionHandler.Caption = "rqoon";
		ExceptionHandler.Install();
		ExceptionHandler.ExceptionOccurred += _ExceptionHandler_ExceptionOccurred;
		ExceptionHandler.ReportRequested += _ExceptionHandler_ReportRequested;
		ExceptionHandler.DialogClosed += _ExceptionHandler_DialogClosed;

		try
		{
			_Run(args);
		}
		catch(Exception ex) { ExceptionHandler.Handle(ex, "startup or shutdown", null, false); }
	}


	/// <summary>Runs the application.</summary>
	/// <param name="args">Command line arguments (see <see cref="_StartOptions"/>).</param>
	private static void _Run(string[] args)
	{
		ApplicationConfiguration.Initialize();

		SpellbookLocalization.Enable();
		_DarkImages._Enable();
		_Settings._Load();
		if(!_Settings._HasLocale) { _SelectLocale(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName); }

		_StartOptions options;
		try
		{
			options = _StartOptions.Parse(args);
			options = options._WithFullPaths(Path.GetFullPath);
		}
		catch(Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			_ShowUsage(ex.Message);
			return;
		}

		if(options.Language is not null) { _SelectLocale(options.Language); }
		if(options.ShowHelp)
		{
			_ShowUsage(null);
			return;
		}

		using SingleInstance instance = new(_APPLICATION_KEY);
		if(!instance.IsFirstInstance)
		{
			if(MultiFormApplicationContext.Forward(instance, args)) { return; }
		}

		_Splash = new _SplashWindow();
		_Splash.Show();
		_Splash.Update();
		_Updater._Begin();

		_Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		_DiscoverProviders();
		DbSignIn.MessageHandler = _ShowSignInMessageAsync;
		SshDialogs.Install(_GetMessageOwner);
		IReadOnlyList<PlugInEntry> failedPlugIns = _LoadPlugIns();
		_Connections = new ConnectionManager();
		IReadOnlyList<(string Path, Exception Error)> failed = Task.Run(() => _Connections.LoadAsync()).GetAwaiter().GetResult();
		if(_Updater._OnStartup())
		{
			_CloseSplash();
			_UnloadPlugIns();
			return;
		}

		_Context = new MultiFormApplicationContext(instance);
		_Context.ArgumentsReceived += _Context_ArgumentsReceived;

		_ReportLoadFailures();
		_ReportFailedFiles(failed);
		_ReportFailedPlugIns(failedPlugIns);
		_ProvokeError(true);
		_Start(options);
		if(_Context.Forms.Count == 0) { _OpenSqlWindow(null, null); }
		_LowerSplash();

		System.Windows.Forms.Timer splashTimer = new() { Interval = _SPLASH_TIME };
		splashTimer.Tick += (s, e) => { splashTimer.Dispose(); _CloseSplash(); };
		splashTimer.Start();
		_Updater._Attach();
		_ProvokeError(false);

		Application.Run(_Context);
		_Context.Dispose();
		SshDialogs.Uninstall();
		Task.Run(DbSsh.CloseAllAsync).Wait(_SSH_CLOSE_TIME);
		_Settings._SaveUsage();
		_UnloadPlugIns();
		_Updater._OnExit();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Opens a new SQL window.</summary>
	/// <param name="connection">Connection; the window works with a clone of it. NULL for a window without a connection, which shows
	///                          the connection dialog.</param>
	/// <param name="opener">Window the command was given in, NULL if none.</param>
	/// <param name="selection">Item selected in the connection dialog of a window without a connection, NULL if none.</param>
	/// <returns>Returns the new window.</returns>
	internal static _SqlWindow _OpenSqlWindow(IDbProvider? connection, Form? opener, object? selection = null)
	{
		_SqlWindow rval = new(connection, opener);

		if(connection is null) { rval._ChooseConnectionOnLoad(selection); }
		_Context.ShowForm(rval);
		return rval;
	}


	/// <summary>Returns the SQL window that has a script open in one of its tabs.</summary>
	/// <param name="path">Path of the script.</param>
	/// <returns>Returns the window, NULL if no window has the script open.</returns>
	internal static _SqlWindow? _FindScriptWindow(string path)
	{
		return _SqlWindows.FirstOrDefault(m => m._FindPage(path) is not null);
	}


	/// <summary>Returns the number for a SQL window of a connection.</summary>
	/// <param name="connection">Connection, NULL for a window without a connection.</param>
	/// <param name="window">Window the number is for; its current number is not taken into account. NULL for a new window.</param>
	/// <returns>Returns the smallest number from 1 that no other window of the connection has.</returns>
	internal static int _GetWindowNumber(IDbProvider? connection, _SqlWindow? window = null)
	{
		HashSet<int> used = _SqlWindows.Where(m => (m != window) && (m._Connection == connection)).Select(m => m._Number).ToHashSet();

		int rval = 1;
		while(used.Contains(rval)) { rval++; }
		return rval;
	}


	/// <summary>Closes all windows; the application ends when the last one is closed.</summary>
	internal static void _Exit()
	{
		foreach(Form i in _Context.Forms.Reverse().ToArray()) { i.Close(); }
	}


	/// <summary>Fills the window menu with the open windows.</summary>
	/// <param name="menu">Window menu.</param>
	/// <param name="current">Window the menu belongs to; it is checked.</param>
	internal static void _FillWindowMenu(ToolStripMenuItem menu, Form current)
	{
		menu.DropDownItems.Clear();

		int n = 1;
		foreach(Form i in _Context.Forms)
		{
			string text = ((n < 10) ? ("&" + n + " ") : string.Empty) + ((i is _SqlWindow w) ? w._Caption : i.Text).Replace("&", "&&");
			ToolStripMenuItem m = new(text) { Tag = i, Checked = (i == current) };
			m.Click += _MenuWindowItem_Click;
			menu.DropDownItems.Add(m);
			n++;
		}
	}


	/// <summary>Moves a new window so that it does not cover the window it was opened from or another window exactly.</summary>
	/// <param name="window">New window.</param>
	/// <param name="opener">Window the new window is opened from, NULL if none.</param>
	/// <remarks>A window opened from a window of the same type is placed next to it. A window of another type keeps the position
	///          restored by the layout provider.</remarks>
	internal static void _Cascade(Form window, Form? opener)
	{
		if(window.WindowState != FormWindowState.Normal) return;

		int offset = window.LogicalToDeviceUnits(_CASCADE_OFFSET);
		if((opener is not null) && (!opener.IsDisposed) && (opener.GetType() == window.GetType())
		   && (opener.WindowState == FormWindowState.Normal))
		{
			window.Location = new Point(opener.Left + offset, opener.Top + offset);
		}

		Point[] taken = _Context.Forms.Where(m => (m != window) && m.Visible).Select(m => m.Location).ToArray();
		for(int i = 0; (i < 20) && taken.Contains(window.Location); i++) { window.Location = new Point(window.Left + offset, window.Top + offset); }

		Rectangle area = Screen.FromControl(window).WorkingArea;
		if((window.Right > area.Right) || (window.Bottom > area.Bottom)) { window.Location = new Point(area.Left + offset, area.Top + offset); }
	}


	/// <summary>Closes the splash window if it is open.</summary>
	/// <remarks>The window is closed before messages are shown, so that it does not cover them.</remarks>
	internal static void _CloseSplash()
	{
		_Splash?.Close();
		_Splash?.Dispose();
		_Splash = null;
	}


	/// <summary>Shows an error message.</summary>
	/// <param name="owner">Owner window, NULL if none.</param>
	/// <param name="text">Message.</param>
	internal static void _ShowError(IWin32Window? owner, string text)
	{
		_CloseSplash();
		ThemedMessageBox.Show(owner, text, "rqoon:app.name".LookUp("rqoon"), MessageBoxButtons.OK, MessageBoxIcon.Error);
	}


	/// <summary>Shows a warning once per session, for example when the settings cannot be saved; the caller has written the error to
	///          the error log.</summary>
	/// <param name="key">Key of the warning; a warning whose key has been shown before is not shown again.</param>
	/// <param name="text">Text of the warning; a hint to the error log is appended.</param>
	/// <remarks>The warning is shown later on the thread of the last window, so that it does not interrupt the caller, and from any
	///          thread. Without a window (during the start or after the last window has been closed) it is not shown.</remarks>
	internal static void _WarnOnce(string key, string text)
	{
		Form? owner = _GetMessageOwner();
		if(owner is null) return;
		lock(_Warnings)
		{
			if(!_Warnings.Add(key)) return;
		}

		try
		{
			owner.BeginInvoke(() =>
			{
				if(owner.IsDisposed) return;
				ThemedMessageBox.Show(owner, text + "\n\n" + "rqoon:error.seelog".LookUp("Details are in the error log (Help > Error Logs)."),
									  "rqoon:app.name".LookUp("rqoon"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
			});
		}
		catch(InvalidOperationException) {}
	}


	/// <summary>Opens the directory of the error log in the Explorer.</summary>
	/// <param name="owner">Owner window of error messages.</param>
	/// <remarks>The directory is created if it does not exist yet.</remarks>
	internal static void _OpenLogFolder(IWin32Window? owner)
	{
		try
		{
			Directory.CreateDirectory(_LogDirectory);
			Process.Start(new ProcessStartInfo(_LogDirectory) { UseShellExecute = true })?.Dispose();
		}
		catch(Exception ex)
		{
			_ShowError(owner, "rqoon:log.openfailed".LookUp("The log folder $FOLDER could not be opened: $MESSAGE", ("FOLDER", _LogDirectory),
			                                                                                                         ("MESSAGE", ex.Message)));
		}
	}


	/// <summary>Gets the text of a bug report for an error.</summary>
	/// <param name="details">Details of the error (see <see cref="ExceptionHandler.GetDetails"/>).</param>
	/// <returns>Returns two empty lines for the description of the user, followed by a separator and the details; the text is cut
	///          to the maximum length of the feedback.</returns>
	internal static string _GetReportText(string details)
	{
		string rval = "\r\n\r\n--- " + "rqoon:feedback.errordetails".LookUp("Error details (please describe above what you were doing when the error occurred):")
		              + "\r\n" + details.Replace("\r\n", "\n").Replace("\n", "\r\n");

		return ((rval.Length > _FeedbackWindow._MAX_TEXT) ? rval[.._FeedbackWindow._MAX_TEXT] : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Provokes an error for testing if the environment variable <c>RQOON_DEBUG_ERROR</c> is set.</summary>
	/// <param name="startup">Determines if the method is called during the start, before the first window is shown.</param>
	/// <remarks>Values: <c>startup</c> throws during the start; <c>ui</c> throws in an event handler, <c>async</c> in an
	///          <c>async void</c> event handler after an <c>await</c>, <c>task</c> in a forgotten task (see
	///          <see cref="TaskOp.Forget(Task, string?)"/>), <c>unobserved</c> in a task that nobody observes, <c>thread</c> on another
	///          thread (which ends the application), each five seconds after the start.</remarks>
	private static void _ProvokeError(bool startup)
	{
		string? kind = Environment.GetEnvironmentVariable(_DEBUG_ERROR_VARIABLE)?.Trim().ToLowerInvariant();
		if(string.IsNullOrEmpty(kind)) return;

		if(startup)
		{
			if(kind == "startup") { throw new InvalidOperationException("Test error during the start (" + _DEBUG_ERROR_VARIABLE + "=startup)."); }
			return;
		}

		System.Windows.Forms.Timer timer = new() { Interval = 5000 };
		timer.Tick += async (s, e) =>
		{
			timer.Dispose();
			string text = "Test error (" + _DEBUG_ERROR_VARIABLE + "=" + kind + ").";
			switch(kind)
			{
				case "ui": throw new InvalidOperationException(text);
				case "async":
					await Task.Delay(100);
					throw new InvalidOperationException(text);
				case "task":
					Task.Run(async () => { await Task.Delay(100); throw new InvalidOperationException(text); }).Forget("test task");
					break;
				case "unobserved":
					_ = Task.Run(() => throw new InvalidOperationException(text));
					await Task.Delay(500);
					GC.Collect();
					GC.WaitForPendingFinalizers();
					break;
				case "thread":
					new Thread(() => throw new InvalidOperationException(text)) { IsBackground = true }.Start();
					break;
			}
		};
		timer.Start();
	}


	/// <summary>Gets the window that owns a message shown from any thread.</summary>
	/// <returns>Returns the last visible window, NULL if there is none.</returns>
	private static Form? _GetMessageOwner()
	{
		try
		{
			return Application.OpenForms.Cast<Form>().LastOrDefault(m => m.Visible && (!m.IsDisposed));
		}
		catch(InvalidOperationException) { return null; }
	}


	/// <summary>Shows a sign-in message of a provider, for example a device code (see <see cref="DbSignIn.MessageHandler"/>).</summary>
	/// <param name="message">Message.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a completed task; the message box is shown on the UI thread and does not wait for the sign-in.</returns>
	/// <remarks>A device code in the message is copied to the clipboard, and the page where to enter it can be opened right
	///          away.</remarks>
	private static Task _ShowSignInMessageAsync(string message, CancellationToken cancellationToken)
	{
		Form? owner = _GetMessageOwner();
		if(owner is null) { return Task.CompletedTask; }

		Match url = Regex.Match(message, @"https?://\S+[^\s.,;]");
		Match code = Regex.Match(message, @"code\s+([A-Z0-9-]{4,})", RegexOptions.IgnoreCase);
		owner.BeginInvoke(() =>
		{
			if(owner.IsDisposed || cancellationToken.IsCancellationRequested) return;
			if((!url.Success) || (!code.Success))
			{
				ThemedMessageBox.Show(owner, message, "rqoon:signin.title".LookUp("Sign in"), MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}

			try
			{
				Clipboard.SetText(code.Groups[1].Value);
			}
			catch(Exception) {}
			if(ThemedMessageBox.Show(owner, message + "\n\n" + "rqoon:signin.devicecode".LookUp("The code has been copied to the clipboard. Open the page now?"),
									 "rqoon:signin.title".LookUp("Sign in"), MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
			try
			{
				Process.Start(new ProcessStartInfo(url.Value) { UseShellExecute = true })?.Dispose();
			}
			catch(Exception ex) { _ShowError(owner, ex.Message); }
		});
		return Task.CompletedTask;
	}


	/// <summary>Loads the providers of the application directory and of its provider packages with their visuals and their
	///          explorer and row commands.</summary>
	private static void _DiscoverProviders()
	{
		DbProviderLoader.Load(extensions: true, discover: m =>
		{
			DbProviderVisuals.Discover(m);
			CatalogCommands.Discover(m);
			SqlRowCommands.Discover(m);
		});
	}


	/// <summary>Selects the language given on the command line for this session.</summary>
	/// <param name="key">Locale key.</param>
	/// <remarks>The language is not saved; an unknown key is ignored.</remarks>
	private static void _SelectLocale(string key)
	{
		if(Locale.Locales.TryGet(key, out Locale? l)) { Locale.Current = l; }
	}


	/// <summary>Shows the command line usage.</summary>
	/// <param name="error">Error in the arguments, NULL if the usage has been requested.</param>
	private static void _ShowUsage(string? error)
	{
		string text = _StartOptions._Usage;
		if(error is not null) { text = error + "\n\n" + text; }

		ThemedMessageBox.Show(text, "rqoon:app.name".LookUp("rqoon"), MessageBoxButtons.OK,
							  ((error is null) ? MessageBoxIcon.Information : MessageBoxIcon.Error));
	}


	/// <summary>Warns the user about errors that occurred while loading the settings and the themes.</summary>
	private static void _ReportLoadFailures()
	{
		foreach(_Settings._LoadFailure i in _Settings._GetLoadFailures())
		{
			string text = (i.Themes ? "rqoon:themes.loadfailed".LookUp("The themes could not be loaded; rqoon uses the standard themes.\n\n$ERROR", ("ERROR", i.Error.Message))
									: "rqoon:settings.loadfailed".LookUp("The settings could not be loaded; rqoon uses the default settings. The file is left unchanged; changes to the settings are not saved in this session.\n\n$ERROR", ("ERROR", i.Error.Message)));
			_ShowError(null, text);
		}
	}


	/// <summary>Warns the user about connection files that could not be loaded.</summary>
	/// <param name="failed">Files and errors.</param>
	private static void _ReportFailedFiles(IReadOnlyList<(string Path, Exception Error)> failed)
	{
		if(failed.Count == 0) return;

		_ShowError(null, "rqoon:open.failedlist".LookUp("The following connection files could not be loaded:\n\n$FILES",
														("FILES", string.Join("\n", failed.Select(m => m.Path + "\n    " + m.Error.Message)))));
	}


	/// <summary>Loads the enabled plug-ins.</summary>
	/// <returns>Returns the entries that have failed, are incompatible or missing.</returns>
	/// <remarks>Errors do not stop the application; they are shown in Tools &gt; Plug-Ins. The panels of the plug-ins get their
	///          saved positions.</remarks>
	private static IReadOnlyList<PlugInEntry> _LoadPlugIns()
	{
		try
		{
			_PlugInHost = new PlugInHost("rqoon") { HasWindows = true, HelpDirectory = _Help._Directory };
			_PlugInHost.Error += _PlugInHost_Error;
			IReadOnlyList<PlugInEntry> rval = _PlugIns.Load(_PlugInHost);
			_PlugInPanels._Attach(_PlugInHost.Panels);
			return rval;
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "plug-ins: load");
			return [];
		}
	}


	/// <summary>Shows the plug-ins that could not be loaded.</summary>
	/// <param name="failed">Entries.</param>
	private static void _ReportFailedPlugIns(IReadOnlyList<PlugInEntry> failed)
	{
		if(_PlugInList?.ListError is Exception error)
		{
			string text = "rqoon:plugins.listfailed".LookUp("The plug-in list could not be read: $ERROR\n\nPlug-ins you have added are missing, and all plug-ins in the plug-in folder are enabled.",
														   ("ERROR", error.Message));
			_ShowError(null, text);
		}
		if(failed.Count == 0) return;

		_ShowError(null, "rqoon:plugins.failedlist".LookUp("The following plug-ins could not be loaded:\n\n$PLUGINS\n\nTools > Plug-Ins shows them and can disable them.",
														   ("PLUGINS", string.Join("\n", failed.Select(m => m.Path + "\n    " + (m.Message ?? m.StateText))))));
	}


	/// <summary>Gets the plug-in that has caused an exception.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the entry of the plug-in, NULL if the exception has not been caused by a plug-in.</returns>
	private static PlugInEntry? _FindFailedPlugIn(Exception exception)
	{
		try
		{
			return _PlugInHost?.FindEntry(exception);
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "plug-ins: find entry");
			return null;
		}
	}


	/// <summary>Disables a plug-in from the next start and saves the plug-in list.</summary>
	/// <param name="entry">Entry.</param>
	/// <remarks>If the list cannot be saved, the user is told.</remarks>
	private static void _DisablePlugIn(PlugInEntry entry)
	{
		entry.IsEnabled = false;
		try
		{
			_PlugIns.Save();
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			ErrorLog.Write(ex, "plug-ins: save list");
			_ShowError(null, "rqoon:plugins.savefailed".LookUp("The plug-in list could not be saved: $ERROR", ("ERROR", ex.Message)));
		}
	}


	/// <summary>Disposes the plug-ins and removes their registrations.</summary>
	private static void _UnloadPlugIns()
	{
		_PlugInList?.Dispose();
		_PlugInHost?.Dispose();
	}


	/// <summary>Carries out the command line options.</summary>
	/// <param name="options">Options; the connection file and the scripts are full paths.</param>
	/// <remarks>A connection given with <c>--provider</c> or with a connection file and path opens a SQL window. A connection file
	///          alone is added to the connection tree; if it has a single connection, a SQL window for it is opened, otherwise a SQL
	///          window without a connection shows the connection dialog with the file selected. The scripts are opened in tabs of
	///          the window (see <see cref="_OpenWindows"/>).</remarks>
	private static void _Start(_StartOptions options)
	{
		if(options.ProviderKey is not null)
		{
			try
			{
				_OpenWindows(options._CreateProvider(), null, options.Scripts);
			}
			catch(Exception ex) { _ShowError(null, ex.Message); }
			return;
		}
		if(options.ConnectionFile is null)
		{
			_OpenWindows(null, null, options.Scripts);
			return;
		}

		ConnectionFile? file = _AddFile(options.ConnectionFile);
		if(file is null) return;

		if((options.ConnectionPath is null) && (!file.IsSingleConnection))
		{
			_OpenWindows(null, file, options.Scripts);
			return;
		}

		if(file.IsLocked)
		{
			_CloseSplash();
			if(!ConnectionSecretDialog.Unlock(null, file))
			{
				_OpenWindows(null, file, options.Scripts);
				return;
			}
		}

		IDbProvider? connection = ((options.ConnectionPath is null) ? file.GetProviders().FirstOrDefault()
																	: file.Root.Find(options.ConnectionPath));
		if(connection is null)
		{
			_ShowError(null, "rqoon:open.notfound".LookUp("Connection \"$PATH\" not found in $FILE.",
														  ("PATH", options.ConnectionPath ?? string.Empty), ("FILE", file.Path)));
			_OpenWindows(null, file, options.Scripts);
			return;
		}

		_OpenWindows(connection, null, options.Scripts);
	}


	/// <summary>Opens the SQL window of the command line; the scripts are opened in its tabs.</summary>
	/// <param name="connection">Connection, NULL for a window without a connection.</param>
	/// <param name="selection">Item selected in the connection dialog of a window without a connection, NULL if no dialog is shown
	///                         for scripts.</param>
	/// <param name="scripts">Full paths of the scripts.</param>
	/// <param name="window">Window the scripts are opened in, NULL to open a new window.</param>
	/// <remarks>A window without a connection and without a script always shows the connection dialog. A script that is open
	///          already activates its window, selects its tab and is reloaded (see <see cref="_SqlWindow._ReopenScript"/>); a
	///          script that cannot be read shows an error. No window is opened if all scripts are open already or cannot be
	///          read.</remarks>
	private static void _OpenWindows(IDbProvider? connection, object? selection, IReadOnlyList<string> scripts, _SqlWindow? window = null)
	{
		if(scripts.Count == 0)
		{
			_OpenSqlWindow(connection, null, selection);
			return;
		}

		_SqlWindow? w = window;
		bool opened = false;
		foreach(string i in scripts)
		{
			if(_FindScriptWindow(i) is _SqlWindow open)
			{
				if(open != w) { MultiFormApplicationContext.ActivateForm(open); }
				open._ReopenScript(i);
				continue;
			}

			try
			{
				_ScriptFile._Read(i, out _);
			}
			catch(Exception ex)
			{
				_ShowError(null, "rqoon:script.openfailed".LookUp("The script $FILE could not be opened: $MESSAGE", ("FILE", i), ("MESSAGE", ex.Message)));
				continue;
			}

			if(w is null)
			{
				w = new(connection, null);
				if((connection is null) && (selection is not null)) { w._ChooseConnectionOnLoad(selection); }
				w._OpenScript(i);
				_Context.ShowForm(w);
			}
			else { opened |= w._OpenScript(i); }
		}
		if(opened && (w == window)) { MultiFormApplicationContext.ActivateForm(w!); }
	}


	/// <summary>Adds a connection file to the connection manager.</summary>
	/// <param name="path">Full path.</param>
	/// <returns>Returns the file, NULL if it could not be loaded; the error has been shown.</returns>
	/// <remarks>A file that is already in the list is returned.</remarks>
	private static ConnectionFile? _AddFile(string path)
	{
		ConnectionFile? rval = _Connections.Files.FirstOrDefault(m => string.Equals(m.Path, path, StringComparison.OrdinalIgnoreCase));
		if(rval is not null) { return rval; }

		try
		{
			rval = Task.Run(() => ConnectionFile.LoadAsync(path)).GetAwaiter().GetResult();
		}
		catch(Exception ex)
		{
			_ShowError(null, "rqoon:open.failed".LookUp("The connection file \"$FILE\" could not be opened: $MESSAGE",
														("FILE", path), ("MESSAGE", ex.Message)));
			return null;
		}

		_Connections.Add(rval);
		return rval;
	}


	/// <summary>Puts the splash window behind the other windows, so that it does not cover them until it closes.</summary>
	private static void _LowerSplash()
	{
		if(_Splash is null) return;

		_Splash.TopMost = false;
		if(_Context.Forms.LastOrDefault() is Form last) { MultiFormApplicationContext.ActivateForm(last); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Arguments passed by a further start.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>Without arguments, a new SQL window shows the connection dialog. Scripts without a connection are opened in tabs of
	///          the SQL window activated last. The language of a further start is ignored.</remarks>
	private static void _Context_ArgumentsReceived(object? sender, SingleInstanceEventArgs e)
	{
		_StartOptions options;

		try
		{
			options = _StartOptions.Parse(e.Arguments);
			options = options._WithFullPaths(e.GetFullPath);
		}
		catch(Exception ex)
		{
			_ShowError(null, ex.Message + "\n\n" + _StartOptions._Usage);
			return;
		}

		if(options.ShowHelp)
		{
			_ShowUsage(null);
		}
		else if((options.ProviderKey is null) && (options.ConnectionFile is null) && (options.Scripts.Count == 0))
		{
			_OpenSqlWindow(null, null);
		}
		else if((options.ProviderKey is null) && (options.ConnectionFile is null) && (_LastWindow is _SqlWindow w) && _SqlWindows.Contains(w))
		{
			_OpenWindows(null, null, options.Scripts, w);
		}
		else { _Start(options); }
	}


	/// <summary>Window selected in a window menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _MenuWindowItem_Click(object? sender, EventArgs e)
	{
		if((sender as ToolStripMenuItem)?.Tag is Form f) { MultiFormApplicationContext.ActivateForm(f); }
	}


	/// <summary>Handles the ExceptionOccurred event of the exception handler: closes the splash window, so that it does not cover the
	///          dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _ExceptionHandler_ExceptionOccurred(object? sender, ExceptionOccurredEventArgs e)
	{
		_CloseSplash();

		if(_FindFailedPlugIn(e.Exception) is not PlugInEntry entry) return;
		e.Note = "rqoon:plugins.errornote".LookUp("The error has occurred in the plug-in \"$NAME\".", ("NAME", entry.Name));
		if(entry.IsEnabled) { e.Option = "rqoon:plugins.erroroption".LookUp("Disable the &plug-in (from the next start)"); }
	}


	/// <summary>Handles the DialogClosed event of the exception handler: disables the plug-in that has caused the error if the user has
	///          chosen so.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _ExceptionHandler_DialogClosed(object? sender, ExceptionOccurredEventArgs e)
	{
		if((!e.OptionChecked) || (_FindFailedPlugIn(e.Exception) is not PlugInEntry entry)) return;
		_DisablePlugIn(entry);
	}


	/// <summary>Handles the Error event of the plug-in host: a warning is shown once per plug-in and session.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The error has been written to the error log, and the plug-in has got a warning.</remarks>
	private static void _PlugInHost_Error(object? sender, PlugInErrorEventArgs e)
	{
		string name = (e.Entry?.Name ?? "?");
		_WarnOnce("plugin:" + name, "rqoon:plugins.errorwarning".LookUp("The plug-in \"$NAME\" has caused an error ($CONTEXT): $ERROR\n\nTools > Plug-Ins shows its warnings and can disable it.",
																	   ("NAME", name), ("CONTEXT", e.Context), ("ERROR", e.Exception.Message)));
	}


	/// <summary>Handles the ReportRequested event of the exception handler: opens the feedback window as a bug report with the
	///          details of the error.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _ExceptionHandler_ReportRequested(object? sender, ExceptionReportEventArgs e)
	{
		using _FeedbackWindow w = new() { _Type = "b", _Text = _GetReportText(e.Details) };
		w.ShowDialog(e.Owner);
	}
}
