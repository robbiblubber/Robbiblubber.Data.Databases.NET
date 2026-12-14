namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class represents a command that a plug-in has added to a menu (see <see cref="PlugInHost.MenuCommands"/>).</summary>
public sealed class PlugInMenuCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Normalized path of the menu.</param>
	/// <param name="command">Command.</param>
	/// <param name="entry">Entry of the plug-in, NULL if it is not known.</param>
	internal PlugInMenuCommand(string path, PlugInCommand command, PlugInEntry? entry)
	{
		Path = path;
		Command = command;
		Entry = entry;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the menu (see <see cref="PlugInMenuPaths"/>).</summary>
	public string Path
	{
		get;
	}


	/// <summary>Gets the command.</summary>
	public PlugInCommand Command
	{
		get;
	}


	/// <summary>Gets the entry of the plug-in that has added the command, NULL if it is not known.</summary>
	public PlugInEntry? Entry
	{
		get;
	}
}
