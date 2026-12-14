namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements the command line options of the application.</summary>
/// <remarks><para>The options follow the shell <c>rqsh</c>: <c>rqoon [file [path]]</c> opens a connection of a connection file,
///          <c>rqoon --provider key --set name=value …</c> opens a connection that is not saved, <c>--lang</c> selects the language
///          for the session and <c>--help</c> shows the usage.</para>
///          <para>Arguments ending with <c>.sql</c> are SQL scripts; each one is opened in a window of its own, with the connection if
///          one is given.</para>
///          <para>Without a connection, the connection window is shown.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _StartOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	private _StartOptions()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Returns the value of an option.</summary>
	/// <param name="args">Arguments.</param>
	/// <param name="i">Index of the option; it is moved to the value.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="ArgumentException">Thrown when the value is missing.</exception>
	private static string _Value(string[] args, ref int i)
	{
		if(i + 1 >= args.Length) { throw new ArgumentException("rqoon:error.value".LookUp("$OPTION requires a value.", ("OPTION", args[i]))); }
		return args[++i];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the usage text.</summary>
	internal static string _Usage
	{
		get
		{
			return "rqoon:usage".LookUp("Usage:\n" +
										"  rqoon [options] [file [path]] [script …]\n" +
										"  rqoon [options] --provider key --set name=value … [script …]\n\n" +
										"file:  connection file (.rqoon); it is added to the connection list.\n" +
										"path:  path of a connection in the file (folders and name, separated by \"/\").\n" +
										"script:  SQL script (.sql); every script is opened in a window of its own, with the connection if one is given.\n\n" +
										"Options:\n" +
										"  -p, --provider key:  provider type of a connection that is not saved.\n" +
										"  -s, --set name=value:  setting of that connection.\n" +
										"  --lang key:  language of the user interface for this session (de, en).\n" +
										"  -h, --help:  shows this help.");
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Returns a copy of the options with full paths for the connection file and the scripts.</summary>
	/// <param name="fullPath">Function that returns the full path of a path.</param>
	/// <returns>Returns the copy.</returns>
	internal _StartOptions _WithFullPaths(Func<string, string> fullPath)
	{
		_StartOptions rval = (_StartOptions) MemberwiseClone();
		if(ConnectionFile is not null) { rval.ConnectionFile = fullPath(ConnectionFile); }
		rval.Scripts = Scripts.Select(fullPath).ToArray();

		return rval;
	}


	/// <summary>Creates the connection given with <see cref="ProviderKey"/> and <see cref="Settings"/>.</summary>
	/// <returns>Returns the provider; its name is the provider key if no name has been set.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the provider type is unknown.</exception>
	internal IDbProvider _CreateProvider()
	{
		if((ProviderKey is null) || (DbProviders.Find(ProviderKey) is null))
		{
			throw new InvalidOperationException("rqoon:error.provider".LookUp("Unknown provider \"$KEY\".", ("KEY", ProviderKey ?? string.Empty)));
		}

		DdnElement data = Ddn.Create();
		data.Set("provider", ProviderKey);
		foreach((string Name, string Value) i in Settings) { data.Set(i.Name, i.Value); }

		IDbProvider rval = DbProviders.Load(data);
		if(string.IsNullOrEmpty(rval.Name)) { rval.Name = rval.Descriptor.Key; }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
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


	/// <summary>Gets the provider key of a connection that is not saved, NULL if none has been given.</summary>
	public string? ProviderKey
	{
		get; private set;
	}


	/// <summary>Gets the settings of a connection that is not saved.</summary>
	public IReadOnlyList<(string Name, string Value)> Settings
	{
		get; private set;
	} = [];


	/// <summary>Gets the SQL scripts.</summary>
	public IReadOnlyList<string> Scripts
	{
		get; private set;
	} = [];


	/// <summary>Gets the language key, NULL if none has been given.</summary>
	public string? Language
	{
		get; private set;
	}


	/// <summary>Gets if the usage is shown.</summary>
	public bool ShowHelp
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Parses the command line arguments.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the options.</returns>
	/// <exception cref="ArgumentException">Thrown when the arguments are invalid.</exception>
	public static _StartOptions Parse(string[] args)
	{
		ArgumentNullException.ThrowIfNull(args);

		_StartOptions rval = new();
		List<(string Name, string Value)> settings = new();
		List<string> positional = new();
		List<string> scripts = new();

		for(int i = 0; i < args.Length; i++)
		{
			switch(args[i])
			{
				case "-h":
				case "--help":
				case "/?":
					rval.ShowHelp = true;
					break;
				case "-p":
				case "--provider":
					rval.ProviderKey = _Value(args, ref i);
					break;
				case "-s":
				case "--set":
					string setting = _Value(args, ref i);
					int n = setting.IndexOf('=');

					if(n <= 0)
					{
						throw new ArgumentException("rqoon:error.setting".LookUp("Invalid setting \"$SETTING\"; expected name=value.", ("SETTING", setting)));
					}
					settings.Add((setting[..n].Trim(), setting[(n + 1)..]));
					break;
				case "--lang":
					rval.Language = _Value(args, ref i);
					break;
				default:
					if(args[i].StartsWith('-')) { throw new ArgumentException("rqoon:error.option".LookUp("Unknown option $OPTION.", ("OPTION", args[i]))); }
					if(args[i].EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
					{
						scripts.Add(args[i]);
					}
					else { positional.Add(args[i]); }
					break;
			}
		}

		rval.Settings = settings;
		rval.Scripts = scripts;
		if(rval.ShowHelp) { return rval; }

		if(rval.ProviderKey is null)
		{
			if(settings.Count > 0) { throw new ArgumentException("rqoon:error.setwithout".LookUp("--set requires --provider.")); }
			if(positional.Count > 2) { throw new ArgumentException("rqoon:error.toomany".LookUp("Too many arguments.")); }

			rval.ConnectionFile = ((positional.Count > 0) ? positional[0] : null);
			rval.ConnectionPath = ((positional.Count > 1) ? positional[1] : null);
		}
		else if(positional.Count > 0)
		{
			throw new ArgumentException("rqoon:error.fileandprovider".LookUp("A connection file cannot be combined with --provider."));
		}
		else if(settings.Count == 0) { throw new ArgumentException("rqoon:error.noset".LookUp("--provider requires at least one --set.")); }

		return rval;
	}
}
