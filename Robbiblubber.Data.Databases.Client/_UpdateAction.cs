namespace Robbiblubber.Data.Databases.Client;



/// <summary>This enum defines what <see cref="_Updater"/> does with the result of an update check.</summary>
internal enum _UpdateAction
{
	/// <summary>Nothing: the application is up to date, has not been installed from a repository or the check has failed.</summary>
	NONE = 0,

	/// <summary>A newer version is available; the SQL windows show it and the user decides when to install it.</summary>
	NOTIFY = 1,

	/// <summary>The update is installed at once, without asking; this happens only before the first window is shown.</summary>
	INSTALL = 2,

	/// <summary>The update is installed at the next start, because windows are open already.</summary>
	PEND = 3,

	/// <summary>The installed version is no longer supported; the user can update or end the application.</summary>
	REQUIRE = 4
}
