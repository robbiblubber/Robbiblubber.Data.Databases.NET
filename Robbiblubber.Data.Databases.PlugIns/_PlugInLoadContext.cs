namespace Robbiblubber.Data.Databases.PlugIns;

using System.Reflection;
using System.Runtime.Loader;



/// <summary>This class loads a plug-in assembly and its dependencies.</summary>
/// <remarks>Assemblies of the application are shared: they are taken from the default context, so plug-ins and the application
///          use the same types, for example <see cref="IPlugIn"/>. Other dependencies are resolved from the directory of the
///          plug-in (and its <c>.deps.json</c>, if there is one), so plug-ins can bring their own versions.</remarks>
internal sealed class _PlugInLoadContext: AssemblyLoadContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolver for the dependencies of the plug-in.</summary>
	private readonly AssemblyDependencyResolver _Resolver;

	/// <summary>Directory of the plug-in.</summary>
	private readonly string _Directory;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Full path of the plug-in assembly.</param>
	internal _PlugInLoadContext(string path): base("plugin:" + Path.GetFileNameWithoutExtension(path), false)
	{
		_Resolver = new(path);
		_Directory = (Path.GetDirectoryName(path) ?? string.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an assembly belongs to the application: it has been loaded in the default context or is in the
	///          application directory.</summary>
	/// <param name="name">Assembly name.</param>
	/// <returns>Returns TRUE if the assembly belongs to the application, otherwise returns FALSE.</returns>
	private static bool _IsShared(AssemblyName name)
	{
		if(Default.Assemblies.Any(m => string.Equals(m.GetName().Name, name.Name, StringComparison.OrdinalIgnoreCase))) { return true; }
		return File.Exists(Path.Combine(AppContext.BaseDirectory, name.Name + ".dll"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] AssemblyLoadContext                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>An assembly that has been loaded in this context already is taken from it, so the extension of a plug-in
	///          (<see cref="PlugInExtensionAttribute"/>) uses the plug-in assembly of the context, also if the plug-in is in the
	///          application directory.</remarks>
	protected override Assembly? Load(AssemblyName assemblyName)
	{
		Assembly? loaded = Assemblies.FirstOrDefault(m => string.Equals(m.GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase));
		if(loaded is not null) { return loaded; }
		if(_IsShared(assemblyName)) { return null; }

		string? path = _Resolver.ResolveAssemblyToPath(assemblyName);
		if(path is null)
		{
			string candidate = Path.Combine(_Directory, assemblyName.Name + ".dll");
			if(File.Exists(candidate)) { path = candidate; }
		}
		return ((path is null) ? null : LoadFromAssemblyPath(path));
	}


	/// <inheritdoc/>
	protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
	{
		string? path = _Resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
		return ((path is null) ? IntPtr.Zero : LoadUnmanagedDllFromPath(path));
	}
}
