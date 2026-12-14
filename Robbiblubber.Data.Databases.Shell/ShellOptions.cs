namespace Robbiblubber.Data.Databases.Shell;



/// <summary>This class represents the command line options of the shell.</summary>
/// <remarks><para>Usage:</para>
/// <code>
/// rqsh &lt;connection file&gt; [&lt;connection path&gt;] [options]
/// rqsh --provider &lt;key&gt; [--set &lt;name&gt;=&lt;value&gt; ...] [options]
/// rqsh [options]
///
/// options:
///   -c, --command &lt;script&gt;   execute the script and exit
///   -f, --file &lt;file&gt;        execute the script file and exit
///   --init &lt;file&gt;           execute the script file first, then go on
///   --delete-init            delete the --init file after it has been read
///   --lang &lt;locale&gt;          use a locale, for example de
///   --no-history             do not read or write the statement history
///   --no-plugins             do not load plug-ins
///   -h, --help               show the usage
/// </code>
/// <para>Without <c>--command</c> and <c>--file</c>, the shell reads the script from the standard input if it is redirected,
///          otherwise it runs interactively.</para>
///          <para>Without a connection, the shell starts interactively without a connection; <c>/connect</c> opens one (see
///          <see cref="HasConnection"/>).</para></remarks>
public sealed class ShellOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private ShellOptions()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the value of an option.</summary>
	/// <param name="args">Arguments.</param>
	/// <param name="index">Index of the option; it is moved to the value.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="ArgumentException">Thrown when the value is missing.</exception>
	private static string _Value(string[] args, ref int index)
	{
		if(index + 1 >= args.Length) { throw new ArgumentException($"Option {args[index]} requires a value."); }
		return args[++index];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a connection has been given: a connection file or a provider.</summary>
	public bool HasConnection
	{
		get { return ((ConnectionFile is not null) || (ProviderKey is not null)); }
	}


	/// <summary>Gets the script file that is executed before the shell goes on, NULL if none has been given.</summary>
	/// <remarks>The file is executed after the connection has been opened, also before <see cref="Command"/> or
	///          <see cref="ScriptFile"/>. rqoon passes the bind variables and the transaction mode of a window this way.</remarks>
	public string? InitFile
	{
		get; private set;
	}


	/// <summary>Gets if the <see cref="InitFile"/> is deleted after it has been read.</summary>
	public bool DeleteInitFile
	{
		get; private set;
	}


	/// <summary>Gets the connection file, NULL if none has been given.</summary>
	public string? ConnectionFile
	{
		get; private set;
	}


	/// <summary>Gets the path of the connection in the connection file, NULL if none has been given.</summary>
	public string? ConnectionPath
	{
		get; private set;
	}


	/// <summary>Gets the provider key for a connection given on the command line, NULL if none has been given.</summary>
	public string? ProviderKey
	{
		get; private set;
	}


	/// <summary>Gets the provider settings given with <c>--set</c>.</summary>
	public IReadOnlyList<(string Name, string Value)> Settings
	{
		get; private set;
	} = [];


	/// <summary>Gets the script given with <c>--command</c>, NULL if none has been given.</summary>
	public string? Command
	{
		get; private set;
	}


	/// <summary>Gets the script file given with <c>--file</c>, NULL if none has been given.</summary>
	public string? ScriptFile
	{
		get; private set;
	}


	/// <summary>Gets the locale given with <c>--lang</c>, NULL if none has been given.</summary>
	public string? Language
	{
		get; private set;
	}


	/// <summary>Gets if the statement history is used.</summary>
	public bool UseHistory
	{
		get; private set;
	} = true;


	/// <summary>Gets if the plug-ins are loaded.</summary>
	public bool UsePlugIns
	{
		get; private set;
	} = true;


	/// <summary>Gets if the usage is requested.</summary>
	public bool ShowHelp
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits a command line into arguments: arguments are separated by white space; double quotes enclose arguments
	///          with white space, two double quotes in quotes stand for one.</summary>
	/// <param name="text">Command line.</param>
	/// <returns>Returns the arguments.</returns>
	public static string[] SplitArguments(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		List<string> rval = [];
		System.Text.StringBuilder current = new();
		bool quoted = false, any = false;

		for(int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if(c == '"')
			{
				if(quoted && (i + 1 < text.Length) && (text[i + 1] == '"'))
				{
					current.Append('"');
					i++;
				}
				else { quoted = !quoted; }
				any = true;
			}
			else if(char.IsWhiteSpace(c) && (!quoted))
			{
				if(any) { rval.Add(current.ToString()); }
				current.Clear();
				any = false;
			}
			else
			{
				current.Append(c);
				any = true;
			}
		}
		if(any) { rval.Add(current.ToString()); }
		return rval.ToArray();
	}


	/// <summary>Parses the command line arguments.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the options.</returns>
	/// <exception cref="ArgumentException">Thrown when the arguments are invalid.</exception>
	public static ShellOptions Parse(params string[] args)
	{
		ArgumentNullException.ThrowIfNull(args);

		ShellOptions rval = new();
		List<(string Name, string Value)> settings = new();
		List<string> positional = new();

		for(int i = 0; i < args.Length; i++)
		{
			switch(args[i])
			{
				case "-h":
				case "--help":
				case "/?":
					rval.ShowHelp = true;
					break;
				case "-c":
				case "--command":
					rval.Command = _Value(args, ref i);
					break;
				case "-f":
				case "--file":
					rval.ScriptFile = _Value(args, ref i);
					break;
				case "-p":
				case "--provider":
					rval.ProviderKey = _Value(args, ref i);
					break;
				case "-s":
				case "--set":
					string setting = _Value(args, ref i);
					int n = setting.IndexOf('=');

					if(n <= 0) { throw new ArgumentException($"Invalid setting \"{setting}\"; expected name=value."); }
					settings.Add((setting[..n].Trim(), setting[(n + 1)..]));
					break;
				case "--init":
					rval.InitFile = _Value(args, ref i);
					break;
				case "--delete-init":
					rval.DeleteInitFile = true;
					break;
				case "--lang":
					rval.Language = _Value(args, ref i);
					break;
				case "--no-history":
					rval.UseHistory = false;
					break;
				case "--no-plugins":
					rval.UsePlugIns = false;
					break;
				default:
					if(args[i].StartsWith('-')) { throw new ArgumentException($"Unknown option {args[i]}."); }
					positional.Add(args[i]);
					break;
			}
		}

		rval.Settings = settings;
		if(rval.ShowHelp) { return rval; }

		if(rval.ProviderKey is null)
		{
			if(positional.Count > 2) { throw new ArgumentException("Too many arguments."); }

			rval.ConnectionFile = ((positional.Count > 0) ? positional[0] : null);
			rval.ConnectionPath = ((positional.Count > 1) ? positional[1] : null);
			if((rval.ConnectionFile is null) && (settings.Count > 0)) { throw new ArgumentException("--set requires --provider."); }
		}
		else if(positional.Count > 0) { throw new ArgumentException("A connection file cannot be combined with --provider."); }
		else if(settings.Count == 0) { throw new ArgumentException("--provider requires at least one --set."); }

		if((rval.Command is not null) && (rval.ScriptFile is not null)) { throw new ArgumentException("--command and --file cannot be combined."); }

		return rval;
	}
}
