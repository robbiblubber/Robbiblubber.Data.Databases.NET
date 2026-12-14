namespace Robbiblubber.Data.Databases.Client;



/// <summary>This enumeration defines for which scripts with unsaved changes the user is asked to save them before their tab or
///          window is closed.</summary>
internal enum _SavePrompt
{
	/// <summary>For every script, also for scripts without a file.</summary>
	ALWAYS = 0,

	/// <summary>Only for scripts with a file; changes of scripts without a file are discarded.</summary>
	FILES = 1,

	/// <summary>Never; unsaved changes are discarded.</summary>
	NEVER = 2
}
