namespace Robbiblubber.Data.Databases;

using System.Reflection;
using System.Runtime.Loader;



/// <summary>This class loads the assemblies of a component, for example a plug-in or a provider package, and their
///          dependencies.</summary>
/// <remarks><para>Assemblies of the application are shared: they are taken from the default context, so components and the
///          application use the same types, for example <see cref="IDbProvider"/>. An assembly belongs to the application if it
///          has been loaded in the default context or is in the application directory.</para>
///          <para>Other dependencies are resolved with the <c>.deps.json</c> files of the component assemblies, if there are any,
///          and from the directory of the component, so components can bring their own versions. Native libraries are resolved
///          the same way.</para>
///          <para>An assembly that has been loaded in the context already is taken from it, so assemblies of a component that
///          reference each other, for example a provider and its <c>.Controls</c> assembly, use the same instance.</para></remarks>
public sealed class ComponentLoadContext: AssemblyLoadContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolvers for the dependencies of the component assemblies.</summary>
	private readonly List<AssemblyDependencyResolver> _Resolvers = [];

	/// <summary>Application directory.</summary>
	private readonly string _ApplicationDirectory;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name of the context, for example <c>plugin:Csv</c>.</param>
	/// <param name="directory">Directory of the component.</param>
	/// <param name="components">Full paths of the component assemblies whose dependencies are resolved with their
	///                          <c>.deps.json</c>.</param>
	/// <param name="applicationDirectory">Application directory, NULL for <see cref="AppContext.BaseDirectory"/>.</param>
	public ComponentLoadContext(string name, string directory, IEnumerable<string> components, string? applicationDirectory = null):
		base(name, false)
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(directory);
		ArgumentNullException.ThrowIfNull(components);

		Directory = Path.GetFullPath(directory);
		_ApplicationDirectory = Path.GetFullPath(applicationDirectory ?? AppContext.BaseDirectory);
		foreach(string i in components)
		{
			try
			{
				_Resolvers.Add(new AssemblyDependencyResolver(i));
			}
			catch(Exception ex) when (ex is InvalidOperationException or ArgumentException) {}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an assembly belongs to the application: it has been loaded in the default context or is in the
	///          application directory.</summary>
	/// <param name="name">Assembly name.</param>
	/// <returns>Returns TRUE if the assembly belongs to the application, otherwise returns FALSE.</returns>
	private bool _IsShared(AssemblyName name)
	{
		if(Default.Assemblies.Any(m => string.Equals(m.GetName().Name, name.Name, StringComparison.OrdinalIgnoreCase))) { return true; }
		return File.Exists(Path.Combine(_ApplicationDirectory, name.Name + ".dll"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the full path of the directory of the component.</summary>
	public string Directory
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the assembly with a name that has been loaded in this context.</summary>
	/// <param name="name">Simple assembly name.</param>
	/// <returns>Returns the assembly, NULL if it has not been loaded in this context.</returns>
	public Assembly? Find(string name)
	{
		return Assemblies.FirstOrDefault(m => string.Equals(m.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] AssemblyLoadContext                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override Assembly? Load(AssemblyName assemblyName)
	{
		if(Find(assemblyName.Name ?? string.Empty) is Assembly loaded) { return loaded; }
		if(_IsShared(assemblyName)) { return null; }

		string? path = null;
		foreach(AssemblyDependencyResolver i in _Resolvers)
		{
			path = i.ResolveAssemblyToPath(assemblyName);
			if(path is not null) break;
		}
		if(path is null)
		{
			string candidate = Path.Combine(Directory, assemblyName.Name + ".dll");
			if(File.Exists(candidate)) { path = candidate; }
		}
		return ((path is null) ? null : LoadFromAssemblyPath(path));
	}


	/// <inheritdoc/>
	protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
	{
		foreach(AssemblyDependencyResolver i in _Resolvers)
		{
			string? path = i.ResolveUnmanagedDllToPath(unmanagedDllName);
			if(path is not null) { return LoadUnmanagedDllFromPath(path); }
		}
		return IntPtr.Zero;
	}
}
