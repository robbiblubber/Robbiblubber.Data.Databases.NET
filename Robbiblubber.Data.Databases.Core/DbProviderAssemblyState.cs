namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the states of a <see cref="DbProviderAssembly"/>.</summary>
public enum DbProviderAssemblyState
{
	/// <summary>The assembly has been loaded and searched.</summary>
	LOADED = 0,

	/// <summary>An assembly with the same name has been loaded already, for example from the application directory; the
	///          assembly has been skipped.</summary>
	DUPLICATE = 1,

	/// <summary>The assembly could not be loaded or searched (<see cref="DbProviderAssembly.Message"/>).</summary>
	FAILED = 2
}
