namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This enum defines the menus of the application that plug-ins can add commands to.</summary>
/// <remarks>Every menu has one place for the commands of plug-ins, separated from the commands of the application. Menus are
///          identified by paths (<see cref="PlugInMenuPaths"/>); this enum names the menus of the main menu.</remarks>
public enum PlugInMenu
{
	/// <summary>File menu: before Exit.</summary>
	FILE = 0,

	/// <summary>Edit menu: at the end.</summary>
	EDIT = 1,

	/// <summary>Query menu: between Stop on Error and Add to Favorites.</summary>
	QUERY = 2,

	/// <summary>View menu: before Pin Tab.</summary>
	VIEW = 3,

	/// <summary>Tools menu: before Plug-Ins and Settings.</summary>
	TOOLS = 4,

	/// <summary>Help menu: after Show Help and Help On, before Give Feedback and About.</summary>
	HELP = 5,

	/// <summary>Plug-Ins menu: shown after Tools while it has commands.</summary>
	PLUGINS = 6,

	/// <summary>Data menu: shown between Query and View while it has commands.</summary>
	DATA = 7
}
