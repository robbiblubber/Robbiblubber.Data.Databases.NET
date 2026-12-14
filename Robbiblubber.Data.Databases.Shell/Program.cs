namespace Robbiblubber.Data.Databases.Shell;

using System.Globalization;
using System.Text;

using Robbiblubber.Data.Databases.History;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements the entry point of the shell.</summary>
internal static class Program
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Name of the error log files.</summary>
	private const string _LOG_NAME = "rqsh";

	/// <summary>Exit code after an unexpected error.</summary>
	private const int _EXIT_UNEXPECTED = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Running session.</summary>
	private static ShellSession? _Session = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Selects the locale.</summary>
	/// <param name="key">Locale key given on the command line, NULL to use the user interface culture.</param>
	private static void _SelectLocale(string? key)
	{
		Locale? locale = Locale.Locales[key ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName];
		if(locale is not null) { Locale.Current = locale; }
	}


	/// <summary>Loads the providers of the application directory and of its provider packages; assemblies for Windows are left
	///          out.</summary>
	private static void _DiscoverProviders()
	{
		DbProviderLoader.Load();
	}


	/// <summary>Loads the enabled plug-ins of the plug-in list that rqoon keeps; plug-ins that cannot be loaded are reported.</summary>
	/// <param name="host">Host of the plug-ins.</param>
	/// <returns>Returns the plug-in list, NULL if it could not be read.</returns>
	private static PlugInManager? _LoadPlugIns(PlugInHost host)
	{
		try
		{
			PlugInManager rval = new();
			if(rval.ListError is Exception error)
			{
				Console.Error.WriteLine("dbshell:error.pluginlist".LookUp("The plug-in list could not be read: $message", ("message", error.Message)));
			}
			foreach(PlugInEntry i in rval.Load(host))
			{
				Console.Error.WriteLine("dbshell:error.plugin".LookUp("Plug-in $name not loaded: $message", ("name", i.Name), ("message", (i.Message ?? i.StateText))));
			}
			return rval;
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "plug-ins: load");
			return null;
		}
	}


	/// <summary>Gets the directory of the error log: <c>robbiblubber.org/rqoon/log</c> in the local application data directory of the
	///          user, shared with rqoon.</summary>
	/// <returns>Returns the directory.</returns>
	private static string _GetLogDirectory()
	{
		return Path.Combine(PathOp.SystemUserConfigurationPath, "robbiblubber.org", "rqoon", "log");
	}


	/// <summary>Runs the shell.</summary>
	/// <param name="args">Command line arguments.</param>
	/// <returns>Returns the exit code.</returns>
	private static async Task<int> _RunAsync(string[] args)
	{
		ShellOptions options;

		try
		{
			options = ShellOptions.Parse(args);
		}
		catch(ArgumentException ex)
		{
			Console.Error.WriteLine(ex.Message);
			Console.Error.WriteLine();
			Console.Error.WriteLine(ShellSession.USAGE);
			return 2;
		}

		if(options.ShowHelp)
		{
			Console.WriteLine(ShellSession.USAGE);
			return 0;
		}

		try
		{
			Console.OutputEncoding = Encoding.UTF8;
		}
		catch(Exception) {}

		_SelectLocale(options.Language);
		_DiscoverProviders();
		DbSignIn.MessageHandler = (m, n) => Console.Error.WriteLineAsync(m);
		using PlugInHost host = new("rqsh");
		using PlugInManager? plugins = (options.UsePlugIns ? _LoadPlugIns(host) : null);

		IShellInput input = (Console.IsInputRedirected ? new TextShellInput(Console.In) : new ConsoleShellInput());
		_Session = new ShellSession(input, Console.Out, Console.Error, (options.UseHistory ? new SqlHistoryStore() : null))
		{
			ShowProgress = ((input is ConsoleShellInput) && (!Console.IsOutputRedirected))
		};
		DbSsh.HostKeyHandler = _Session.AskSshHostKeyAsync;
		DbSsh.SecretHandler = _Session.AskSshSecretAsync;
		DbSsh.PromptHandler = _Session.AskSshPromptsAsync;

		Console.CancelKeyPress += _Console_CancelKeyPress;
		try
		{
			return await _Session.RunAsync(options).ConfigureAwait(false);
		}
		finally
		{
			Console.CancelKeyPress -= _Console_CancelKeyPress;
			await DbSsh.CloseAllAsync().ConfigureAwait(false);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles Ctrl+C.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _Console_CancelKeyPress(object? sender, ConsoleCancelEventArgs e)
	{
		if(_Session?.CancelRunning() ?? false) { e.Cancel = true; }
	}


	/// <summary>Handles the UnhandledException event of the application domain: the error is written to the error log before the
	///          process ends.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _CurrentDomain_UnhandledException(object? sender, UnhandledExceptionEventArgs e)
	{
		if(e.ExceptionObject is Exception ex) { ErrorLog.Write(ex, "unhandled, terminating"); }
	}


	/// <summary>Handles the UnobservedTaskException event of the task scheduler: the error is written to the error log.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
	{
		ErrorLog.Write(e.Exception, "unobserved task");
		e.SetObserved();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs the shell.</summary>
	/// <param name="args">Command line arguments.</param>
	/// <returns>Returns the exit code: 0 when all statements have succeeded, 1 when a statement has failed, 2 for invalid arguments or
	///          when the connection could not be established, 3 after an unexpected error.</returns>
	/// <remarks>Unexpected errors are written to the error log (<c>rqsh-yyyy-MM-dd.log</c> next to the logs of rqoon), and the shell
	///          ends with a short message.</remarks>
	public static async Task<int> Main(string[] args)
	{
		ErrorLog.Current = new FileErrorLog(_GetLogDirectory(), _LOG_NAME);
		AppDomain.CurrentDomain.UnhandledException += _CurrentDomain_UnhandledException;
		TaskScheduler.UnobservedTaskException += _TaskScheduler_UnobservedTaskException;

		try
		{
			return await _RunAsync(args).ConfigureAwait(false);
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "rqsh");
			Console.Error.WriteLine("dbshell:error.unexpected".LookUp("Unexpected error: $message\nDetails are in the error log: $file",
																	   ("message", ex.Message), ("file", ((ErrorLog.Current as FileErrorLog)?.CurrentFile ?? _GetLogDirectory()))));
			return _EXIT_UNEXPECTED;
		}
	}
}
