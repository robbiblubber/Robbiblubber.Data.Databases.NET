namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This enum defines the states of a <see cref="PlugInEntry"/>.</summary>
public enum PlugInState
{
	/// <summary>The entry is enabled but has not been loaded, for example because it has been added or enabled after the start;
	///          it is loaded when the application starts the next time.</summary>
	NOT_LOADED = 0,

	/// <summary>The plug-ins of the entry have been loaded and initialized.</summary>
	LOADED = 1,

	/// <summary>The entry is disabled.</summary>
	DISABLED = 2,

	/// <summary>The file does not exist.</summary>
	MISSING = 3,

	/// <summary>The assembly has been built against a plug-in interface that this application does not provide.</summary>
	INCOMPATIBLE = 4,

	/// <summary>The assembly could not be loaded, contains no plug-ins or a plug-in has failed to initialize
	///          (<see cref="PlugInEntry.Message"/>).</summary>
	FAILED = 5
}
