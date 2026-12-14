namespace Robbiblubber.Data.Databases.PlugIns;

using System.Text.RegularExpressions;



/// <summary>This class defines the paths of the menus that the application provides for plug-ins.</summary>
/// <remarks><para>Menus are identified by paths, not by their texts, because texts are translated: segments of letters, digits,
///          <c>_</c>, <c>-</c> and <c>.</c>, separated by <c>/</c>, for example <c>data/export</c>. Paths are not case-sensitive.</para>
///          <para>The application provides the menus below, in the main menu and as context menus. Plug-ins add further menus with
///          <see cref="IPlugInHost.DefineMenu"/>; a path that has no parent menu is a menu of its own in the main menu, between Tools
///          and Window. Menus without commands are not shown.</para></remarks>
public static class PlugInMenuPaths
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File menu: before Exit.</summary>
	public const string FILE = "file";

	/// <summary>Edit menu: at the end.</summary>
	public const string EDIT = "edit";

	/// <summary>Query menu: between Stop on Error and Add to Favorites.</summary>
	public const string QUERY = "query";

	/// <summary>Data menu, between Query and View.</summary>
	public const string DATA = "data";

	/// <summary>Data &gt; Export.</summary>
	public const string DATA_EXPORT = "data/export";

	/// <summary>Data &gt; Import.</summary>
	public const string DATA_IMPORT = "data/import";

	/// <summary>View menu: before Pin Tab.</summary>
	public const string VIEW = "view";

	/// <summary>Tools menu: before Plug-Ins and Settings.</summary>
	public const string TOOLS = "tools";

	/// <summary>Help menu: before About.</summary>
	public const string HELP = "help";

	/// <summary>Plug-Ins menu, after Tools.</summary>
	public const string PLUGINS = "plugins";

	/// <summary>Context menu of a result table; <see cref="IPlugInContext.Table"/> is the table. Shortcuts of commands in context
	///          menus are ignored.</summary>
	public const string RESULT = "result";

	/// <summary>Context menu of a table in the explorer; <see cref="IPlugInContext.CatalogItem"/> is the table. Shortcuts of
	///          commands in context menus are ignored.</summary>
	public const string EXPLORER_TABLE = "explorer/table";

	/// <summary>Context menu of a view or materialized view in the explorer; <see cref="IPlugInContext.CatalogItem"/> is the view.
	///          Shortcuts of commands in context menus are ignored.</summary>
	public const string EXPLORER_VIEW = "explorer/view";

	/// <summary>Context menu of a schema or a database in the explorer; <see cref="IPlugInContext.CatalogItem"/> is the schema or
	///          database, so a command can work with its tables and views (<see cref="SqlCatalogCache.GetObjectsAsync(ICatalogItem, CancellationToken)"/>).
	///          Shortcuts of commands in context menus are ignored.</summary>
	public const string EXPLORER_SCHEMA = "explorer/schema";

	/// <summary>Context menu of the SQL editors, at the end; <see cref="IPlugInContext.Editor"/> is the editor, so a command can
	///          work with the selection or the current statement (<see cref="IPlugInEditor.CurrentStatement"/>). Shortcuts of
	///          commands in context menus are ignored.</summary>
	public const string EDITOR = "editor";

	/// <summary>Context menu of the run log, at the end; <see cref="IPlugInContext.LogEntry"/> is the entry that has been clicked.
	///          Shortcuts of commands in context menus are ignored.</summary>
	public const string LOG = "log";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of a path.</summary>
	private static readonly Regex _PATTERN = new(@"^[A-Za-z0-9_.\-]+(/[A-Za-z0-9_.\-]+)*$", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the paths of the menus the application provides.</summary>
	public static IReadOnlyList<string> Defined
	{
		get { return [FILE, EDIT, QUERY, DATA, DATA_EXPORT, DATA_IMPORT, VIEW, TOOLS, HELP, PLUGINS, RESULT, EXPLORER_TABLE, EXPLORER_VIEW, EXPLORER_SCHEMA, EDITOR, LOG]; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of a menu.</summary>
	/// <param name="menu">Menu.</param>
	/// <returns>Returns the path.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the menu is not defined.</exception>
	public static string GetPath(PlugInMenu menu)
	{
		return menu switch
		{
			PlugInMenu.FILE => FILE,
			PlugInMenu.EDIT => EDIT,
			PlugInMenu.QUERY => QUERY,
			PlugInMenu.VIEW => VIEW,
			PlugInMenu.TOOLS => TOOLS,
			PlugInMenu.HELP => HELP,
			PlugInMenu.PLUGINS => PLUGINS,
			PlugInMenu.DATA => DATA,
			_ => throw new ArgumentOutOfRangeException(nameof(menu))
		};
	}


	/// <summary>Normalizes a path: lower case, without leading and trailing <c>/</c>.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the path.</returns>
	/// <exception cref="ArgumentException">Thrown when the path is not valid.</exception>
	public static string Normalize(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		string rval = path.Trim().Trim('/').ToLowerInvariant();
		if(!_PATTERN.IsMatch(rval)) { throw new ArgumentException($"\"{path}\" is not a valid menu path.", nameof(path)); }
		return rval;
	}


	/// <summary>Gets the path of the parent menu.</summary>
	/// <param name="path">Normalized path.</param>
	/// <returns>Returns the path of the parent, NULL for a menu in the main menu.</returns>
	public static string? GetParent(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		int i = path.LastIndexOf('/');
		return ((i < 0) ? null : path[..i]);
	}
}
