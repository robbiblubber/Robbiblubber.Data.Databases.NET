namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;



/// <summary>This interface describes the result of an update check (see <see cref="_Updater"/>).</summary>
/// <remarks>The implementation for Kangaroo wraps <c>Robbiblubber.Install.Kangaroo.Installation</c>; tests use their own.</remarks>
[SupportedOSPlatform("windows")]
internal interface _IUpdate
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// properties                                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the application has been installed from a repository; otherwise there are no updates.</summary>
	bool _HasRepository { get; }


	/// <summary>Gets the installed version.</summary>
	Version _InstalledVersion { get; }


	/// <summary>Gets the version in the repository.</summary>
	Version _AvailableVersion { get; }


	/// <summary>Gets if a newer version is available.</summary>
	bool _UpdateAvailable { get; }


	/// <summary>Gets if the installed version is older than the required version.</summary>
	bool _UpdateRequired { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// methods                                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Starts the installer; the application has to end afterwards.</summary>
	/// <returns>Returns TRUE if the installer has been started, otherwise returns FALSE.</returns>
	/// <exception cref="IOException">Thrown when the installer cannot be loaded.</exception>
	bool _Install();
}
