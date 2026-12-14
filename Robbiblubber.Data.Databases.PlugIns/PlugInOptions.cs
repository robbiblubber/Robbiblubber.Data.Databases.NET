namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class represents options that a plug-in has added (see <see cref="PlugInHost.Options"/>).</summary>
public sealed class PlugInOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="options">Options.</param>
	/// <param name="name">Name under which the options are saved.</param>
	/// <param name="providerKey">Key of the provider type the options belong to, NULL for options that apply to all
	///                           connections.</param>
	/// <param name="entry">Entry of the plug-in, NULL if it is not known.</param>
	/// <param name="createEditor">Creates the editor of the options, NULL for the default editor.</param>
	internal PlugInOptions(DbOptions options, string name, string? providerKey, PlugInEntry? entry, Func<object>? createEditor = null)
	{
		Options = options;
		Name = name;
		ProviderKey = providerKey;
		Entry = entry;
		EditorFactory = createEditor;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options.</summary>
	public DbOptions Options
	{
		get;
	}


	/// <summary>Gets the name under which the options are saved in <see cref="DbOptionsStore"/> (section
	///          <see cref="DbOptionsStore.PLUGINS"/>): the name of the plug-in, or the name of the options type if the plug-in is not
	///          known.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the key of the provider type the options belong to, NULL for options that apply to all connections.</summary>
	public string? ProviderKey
	{
		get;
	}


	/// <summary>Gets the entry of the plug-in that has added the options, NULL if it is not known.</summary>
	public PlugInEntry? Entry
	{
		get;
	}


	/// <summary>Gets the function that creates the editor of the options, NULL if the settings of the options are shown with the
	///          default editor (see <see cref="IPlugInHost.AddOptions(DbOptions, Func{object}, string?)"/>).</summary>
	public Func<object>? EditorFactory
	{
		get;
	}


	/// <summary>Gets the text of the options: <see cref="DbOptions.Text"/>, or the name of the plug-in.</summary>
	public string Text
	{
		get { return (Options.Text ?? Entry?.Name ?? Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Saves the options in <see cref="DbOptionsStore"/>.</summary>
	/// <exception cref="IOException">Thrown when the file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be written.</exception>
	public void Save()
	{
		DbOptionsStore.Save(Options, DbOptionsStore.PLUGINS, Name);
	}
}
