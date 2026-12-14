namespace Robbiblubber.Data.Databases;

using System.Reflection;



/// <summary>This class describes an assembly that <see cref="DbProviderLoader"/> has found.</summary>
public sealed class DbProviderAssembly
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Full path of the assembly.</param>
	/// <param name="package">Name of the provider package, NULL for an assembly in the application directory.</param>
	internal DbProviderAssembly(string path, string? package)
	{
		Path = path;
		Package = package;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the full path of the assembly.</summary>
	public string Path
	{
		get;
	}


	/// <summary>Gets the name of the provider package (the name of its directory in <c>providers</c>), NULL for an assembly in
	///          the application directory.</summary>
	public string? Package
	{
		get;
	}


	/// <summary>Gets the state.</summary>
	public DbProviderAssemblyState State
	{
		get; internal set;
	}


	/// <summary>Gets the assembly, NULL if it has not been loaded.</summary>
	public Assembly? Assembly
	{
		get; internal set;
	}


	/// <summary>Gets the error message, NULL if there is none.</summary>
	public string? Message
	{
		get; internal set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (System.IO.Path.GetFileName(Path) + " (" + State.ToString().ToLowerInvariant() + ")");
	}
}
