namespace Robbiblubber.Data.Databases;

using Robbiblubber.Spellbook;



/// <summary>This class implements a connection list store that keeps the list in a ddn configuration file.</summary>
/// <remarks>The list is stored in the section <c>files</c> of the file. Every load reads the file and every save writes it, so the
///          store does not cache anything.</remarks>
public sealed class DdnConnectionListStore: IConnectionListStore
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default configuration file name.</summary>
	public const string DEFAULT_FILE_NAME = "connection.files";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="configFile">Configuration file. A relative path is relative to the user configuration path of the application;
	///                          NULL or empty for <see cref="DEFAULT_FILE_NAME"/>.</param>
	public DdnConnectionListStore(string? configFile = null)
	{
		if(string.IsNullOrWhiteSpace(configFile)) { configFile = DEFAULT_FILE_NAME; }

		ConfigFile = (Path.IsPathRooted(configFile) ? configFile : Path.Combine(PathOp.UserConfigurationPath, configFile.TrimStart(' ', '\\', '/')));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the full path of the configuration file.</summary>
	public string ConfigFile
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IConnectionListStore                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public IReadOnlyList<string> Load()
	{
		DdnElement cfg = Ddn.Open(ConfigFile, true);
		int length = cfg["files/length"];
		List<string> rval = new();

		for(int i = 0; i < length; i++)
		{
			string? path = cfg["files/[" + i.ToString() + "]"];
			if(!string.IsNullOrWhiteSpace(path)) { rval.Add(path); }
		}

		return rval;
	}


	/// <inheritdoc/>
	public void Save(IReadOnlyList<string> paths)
	{
		ArgumentNullException.ThrowIfNull(paths);

		DdnElement cfg = Ddn.Open(ConfigFile, true);
		cfg.Remove("files");

		for(int i = 0; i < paths.Count; i++)
		{
			cfg["files/[" + i.ToString() + "]"] = paths[i];
		}
		cfg["files/length"] = paths.Count;

		string? dir = Path.GetDirectoryName(ConfigFile);
		if(!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); }

		cfg.Save(ConfigFile);
	}
}
