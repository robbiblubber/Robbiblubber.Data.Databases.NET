namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This enumeration defines where the tab of a docked plug-in panel is shown in a SQL window: among the tabs of the scripts
///          or in the sidebar next to the catalog explorer.</summary>
public enum PlugInPanelPosition
{
	/// <summary>The tab is shown before the script tabs.</summary>
	BEFORE_SCRIPTS = 0,

	/// <summary>The tab is shown after the script tabs.</summary>
	AFTER_SCRIPTS = 1,

	/// <summary>The tab is shown after the bind variables tab.</summary>
	AFTER_BIND_VARIABLES = 2,

	/// <summary>The tab is shown after all other tabs.</summary>
	LAST = 3,

	/// <summary>The tab is shown in the sidebar, after the catalog explorer.</summary>
	SIDEBAR = 4
}
