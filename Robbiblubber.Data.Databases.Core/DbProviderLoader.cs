namespace Robbiblubber.Data.Databases;

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;

using Robbiblubber.Localization;



/// <summary>This class loads the provider assemblies and registers their providers.</summary>
/// <remarks><para>Provider assemblies are the assemblies named <see cref="FILE_PATTERN"/>, in two places:</para>
///          <list type="bullet">
///            <item><description>directly in the application directory. They are loaded into the default context and share
///            the libraries of the application. Dependencies that the <c>.deps.json</c> of the application does not list are
///            resolved with the other <c>.deps.json</c> files in the directory (for example the one of rqoon when the shell
///            runs from the same directory) and from the directory itself.</description></item>
///            <item><description>in a package directory <c>providers\&lt;package&gt;\</c>. All provider assemblies of a package
///            are loaded into one <see cref="ComponentLoadContext"/>, so a family (for example PostgreSQL with its sign-in
///            add-ons and its <c>.Controls</c> assembly) belongs in one package. The <c>locale</c> directory of a package is
///            added to the localization sources.</description></item>
///          </list>
///          <para>An assembly of a package that another assembly of the package has loaded as dependency is taken from the
///          context of the package. An assembly whose name has been loaded otherwise is not loaded again; in a package it is marked
///          <see cref="DbProviderAssemblyState.DUPLICATE"/>, so the application directory takes precedence. Assemblies that
///          reference the plug-in library are plug-ins and are left to the plug-in manager; assemblies with
///          <see cref="EXTENSION_SUFFIX"/> are loaded only if extensions are requested (by rqoon, not by the shell).</para>
///          <para>Optional providers (<see cref="DbProviderAttribute.Optional"/>) are registered only if the application directory
///          contains their marker file (<see cref="IsEnabled"/>), so an installer can offer them separately although they share an
///          assembly with others.</para>
///          <para>Every loaded assembly is searched with <see cref="DbProviders.Discover(Assembly)"/> and passed to the
///          discovery callback, where the application registers what it needs in addition, for example visuals. Errors are
///          recorded in the entries (<see cref="DbProviderAssembly.State"/>); they do not stop the application.</para></remarks>
/// <example><code>
/// DbProviderLoader.Load(extensions: true, discover: m => DbProviderVisuals.Discover(m));
/// </code></example>
public static class DbProviderLoader
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name pattern of provider assemblies.</summary>
	public const string FILE_PATTERN = "Robbiblubber.Data.Databases.*.dll";

	/// <summary>Name of the directory of the provider packages in the application directory.</summary>
	public const string DIRECTORY_NAME = "providers";

	/// <summary>Suffix of the names of assemblies for Windows, for example <c>Robbiblubber.Data.Databases.Sqlite.Controls.dll</c>.</summary>
	public const string EXTENSION_SUFFIX = ".Controls";

	/// <summary>Extension of the marker files that enable optional providers, for example <c>jdbc.provider</c>.</summary>
	public const string MARKER_EXTENSION = ".provider";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the plug-in library; assemblies that reference it are plug-ins.</summary>
	private const string _PLUGIN_LIBRARY = "Robbiblubber.Data.Databases.PlugIns";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Entries.</summary>
	private static readonly List<DbProviderAssembly> _Entries = [];

	/// <summary>Load contexts of the packages.</summary>
	private static readonly List<ComponentLoadContext> _Contexts = [];

	/// <summary>Resolvers for the dependencies of assemblies in the application directory.</summary>
	private static readonly List<AssemblyDependencyResolver> _Resolvers = [];

	/// <summary>Directories whose resolvers have been created.</summary>
	private static readonly HashSet<string> _ResolverDirectories = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Lock.</summary>
	private static readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the simple name of an assembly and if it references the plug-in library, without loading it.</summary>
	/// <param name="path">Path of the assembly.</param>
	/// <param name="name">Simple name.</param>
	/// <param name="plugin">Determines if the assembly references the plug-in library.</param>
	/// <returns>Returns TRUE if the file is a .NET assembly, otherwise returns FALSE.</returns>
	private static bool _ReadMetadata(string path, out string name, out bool plugin)
	{
		name = string.Empty;
		plugin = false;
		try
		{
			using FileStream stream = File.OpenRead(path);
			using PEReader pe = new(stream);
			if(!pe.HasMetadata) { return false; }

			MetadataReader reader = pe.GetMetadataReader();
			if(!reader.IsAssembly) { return false; }

			name = reader.GetString(reader.GetAssemblyDefinition().Name);
			foreach(AssemblyReferenceHandle i in reader.AssemblyReferences)
			{
				if(reader.StringComparer.Equals(reader.GetAssemblyReference(i).Name, _PLUGIN_LIBRARY, true)) { plugin = true; }
			}
			return true;
		}
		catch(Exception ex) when (ex is BadImageFormatException or IOException or UnauthorizedAccessException or InvalidOperationException) { return false; }
	}


	/// <summary>Gets the provider assemblies in a directory.</summary>
	/// <param name="directory">Directory.</param>
	/// <param name="extensions">Determines if assemblies for Windows are included.</param>
	/// <returns>Returns the full paths, assemblies for Windows after the others, sorted by name.</returns>
	private static List<string> _Scan(string directory, bool extensions)
	{
		List<string> rval = [];
		try
		{
			rval.AddRange(Directory.EnumerateFiles(directory, FILE_PATTERN).Select(Path.GetFullPath).Where(m => extensions || (!_IsExtension(m))));
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) {}

		return rval.OrderBy(_IsExtension).ThenBy(m => m, StringComparer.OrdinalIgnoreCase).ToList();
	}


	/// <summary>Gets if an assembly is an assembly for Windows.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns TRUE if the file name ends with <see cref="EXTENSION_SUFFIX"/>, otherwise returns FALSE.</returns>
	private static bool _IsExtension(string path)
	{
		return Path.GetFileNameWithoutExtension(path).EndsWith(EXTENSION_SUFFIX, StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Gets the assembly with a name that has been loaded in the default context or a package context.</summary>
	/// <param name="name">Simple name.</param>
	/// <returns>Returns the assembly, NULL if there is none.</returns>
	private static Assembly? _FindLoaded(string name)
	{
		return AssemblyLoadContext.Default.Assemblies.Concat(_Contexts.SelectMany(m => m.Assemblies))
								  .FirstOrDefault(m => string.Equals(m.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Creates the resolvers for the <c>.deps.json</c> files in the application directory and attaches them to the
	///          default context.</summary>
	/// <param name="directory">Application directory.</param>
	private static void _AddResolvers(string directory)
	{
		if(!_ResolverDirectories.Add(directory)) return;

		try
		{
			foreach(string i in Directory.EnumerateFiles(directory, "*.deps.json"))
			{
				string component = Path.Combine(directory, Path.GetFileName(i)[..^".deps.json".Length] + ".dll");
				if(!File.Exists(component)) continue;
				try
				{
					_Resolvers.Add(new AssemblyDependencyResolver(component));
				}
				catch(Exception ex) when (ex is InvalidOperationException or ArgumentException) {}
			}
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) {}

		if(_ResolverDirectories.Count == 1)
		{
			AssemblyLoadContext.Default.Resolving += _Default_Resolving;
			AssemblyLoadContext.Default.ResolvingUnmanagedDll += _Default_ResolvingUnmanagedDll;
		}
	}


	/// <summary>Loads an assembly of the application directory into the default context.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="name">Simple name.</param>
	private static void _LoadShared(DbProviderAssembly entry, string name)
	{
		entry.Assembly = (_FindLoaded(name) ?? Assembly.LoadFrom(entry.Path));
	}


	/// <summary>Loads the assemblies of a package.</summary>
	/// <param name="directory">Directory of the package.</param>
	/// <param name="applicationDirectory">Application directory.</param>
	/// <param name="extensions">Determines if assemblies for Windows are loaded.</param>
	/// <param name="discover">Discovery callback, NULL for none.</param>
	/// <returns>Returns the entries.</returns>
	private static List<DbProviderAssembly> _LoadPackage(string directory, string applicationDirectory, bool extensions, Action<Assembly>? discover)
	{
		List<DbProviderAssembly> rval = [];
		string package = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));
		List<string> files = _Scan(directory, extensions);
		files.RemoveAll(m => _Entries.Any(n => string.Equals(n.Path, m, StringComparison.OrdinalIgnoreCase)));
		if(files.Count == 0) { return rval; }

		ComponentLoadContext? context = null;
		foreach(string i in files)
		{
			DbProviderAssembly entry = new(i, package);
			rval.Add(entry);

			if(!_ReadMetadata(i, out string name, out bool plugin))
			{
				_Fail(entry, "databases:loader.notnet".LookUp("The file is not a .NET assembly."));
				continue;
			}
			if(plugin) { rval.Remove(entry); continue; }
			if(context?.Find(name) is Assembly own)
			{
				entry.Assembly = own;
				try
				{
					_Discover(entry, applicationDirectory, discover);
				}
				catch(Exception ex) { _Fail(entry, _GetMessage(ex)); }
				continue;
			}
			if(_FindLoaded(name) is Assembly other)
			{
				entry.State = DbProviderAssemblyState.DUPLICATE;
				string loaded = ((other.Location.Length > 0) ? other.Location : name);
				entry.Message = "databases:loader.duplicate".LookUp("An assembly with this name has been loaded already: $path", ("path", loaded));
				continue;
			}

			try
			{
				context ??= _CreateContext(package, directory, files, applicationDirectory);
				entry.Assembly = context.LoadFromAssemblyPath(i);
				_Discover(entry, applicationDirectory, discover);
			}
			catch(Exception ex) { _Fail(entry, _GetMessage(ex)); }
		}

		if(context is not null) { _AddLocalization(directory); }
		return rval;
	}


	/// <summary>Creates the load context of a package.</summary>
	/// <param name="package">Name of the package.</param>
	/// <param name="directory">Directory of the package.</param>
	/// <param name="files">Assemblies of the package.</param>
	/// <param name="applicationDirectory">Application directory.</param>
	/// <returns>Returns the context.</returns>
	private static ComponentLoadContext _CreateContext(string package, string directory, IEnumerable<string> files, string applicationDirectory)
	{
		ComponentLoadContext rval = new("provider:" + package, directory, files, applicationDirectory);
		_Contexts.Add(rval);
		return rval;
	}


	/// <summary>Searches a loaded assembly.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="applicationDirectory">Application directory.</param>
	/// <param name="discover">Discovery callback, NULL for none.</param>
	private static void _Discover(DbProviderAssembly entry, string applicationDirectory, Action<Assembly>? discover)
	{
		DbProviders.Discover(entry.Assembly!, m => IsEnabled(m, applicationDirectory));
		discover?.Invoke(entry.Assembly!);
		entry.State = DbProviderAssemblyState.LOADED;
	}


	/// <summary>Marks an entry as failed.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="message">Message.</param>
	private static void _Fail(DbProviderAssembly entry, string message)
	{
		entry.State = DbProviderAssemblyState.FAILED;
		entry.Message = message;
	}


	/// <summary>Gets the message of an exception, unwrapping invocation and type load exceptions.</summary>
	/// <param name="ex">Exception.</param>
	/// <returns>Returns the message.</returns>
	private static string _GetMessage(Exception ex)
	{
		while((ex is TargetInvocationException) && (ex.InnerException is not null)) { ex = ex.InnerException; }
		if(ex is ReflectionTypeLoadException t)
		{
			Exception? first = t.LoaderExceptions.FirstOrDefault(m => m is not null);
			if(first is not null) { return first.Message; }
		}
		return ex.Message;
	}


	/// <summary>Resolves an assembly with the resolvers of the application directory.</summary>
	/// <param name="name">Assembly name.</param>
	/// <returns>Returns the path, NULL if no resolver knows the assembly.</returns>
	private static string? _ResolveAssembly(AssemblyName name)
	{
		lock(_Lock)
		{
			foreach(AssemblyDependencyResolver i in _Resolvers)
			{
				string? rval = i.ResolveAssemblyToPath(name);
				if((rval is not null) && File.Exists(rval)) { return rval; }
			}
		}
		return null;
	}


	/// <summary>Adds the <c>locale</c> directory of a package to the localization sources.</summary>
	/// <param name="directory">Directory of the package.</param>
	private static void _AddLocalization(string directory)
	{
		string locale = Path.Combine(directory, "locale");
		if(!Directory.Exists(locale)) return;
		if(Locale.Sources.OfType<DirectoryLocalizationSource>().Any(m => string.Equals(Path.GetFullPath(m.Path), locale, StringComparison.OrdinalIgnoreCase))) return;

		Locale.Sources.Add(new DirectoryLocalizationSource(locale));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the assemblies that have been found so far.</summary>
	public static IReadOnlyList<DbProviderAssembly> Assemblies
	{
		get { lock(_Lock) { return _Entries.ToArray(); } }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a provider is enabled in an application directory.</summary>
	/// <remarks>Providers that are not optional (<see cref="DbProviderAttribute.Optional"/>) are always enabled; optional providers
	///          are enabled if the directory contains the file <c>&lt;key&gt;.provider</c>, for example <c>jdbc.provider</c>. The
	///          content of the file is not read.</remarks>
	/// <param name="attribute">Attribute of the provider descriptor.</param>
	/// <param name="directory">Application directory, NULL for <see cref="AppContext.BaseDirectory"/>.</param>
	/// <returns>Returns TRUE if the provider is enabled, otherwise returns FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the attribute is NULL.</exception>
	public static bool IsEnabled(DbProviderAttribute attribute, string? directory = null)
	{
		ArgumentNullException.ThrowIfNull(attribute);

		if(!attribute.Optional) { return true; }
		return File.Exists(Path.Combine(Path.GetFullPath(directory ?? AppContext.BaseDirectory), attribute.Key + MARKER_EXTENSION));
	}


	/// <summary>Loads the provider assemblies of the application directory and of its provider packages and registers their
	///          providers.</summary>
	/// <param name="directory">Application directory, NULL for <see cref="AppContext.BaseDirectory"/>.</param>
	/// <param name="extensions">Determines if assemblies for Windows (<see cref="EXTENSION_SUFFIX"/>) are loaded.</param>
	/// <param name="discover">Called for every loaded assembly after <see cref="DbProviders.Discover(Assembly)"/>, NULL for
	///                        none.</param>
	/// <returns>Returns the assemblies that have been found by this call; assemblies that have been found before are left out.</returns>
	public static IReadOnlyList<DbProviderAssembly> Load(string? directory = null, bool extensions = false, Action<Assembly>? discover = null)
	{
		string dir = Path.GetFullPath(directory ?? AppContext.BaseDirectory);
		List<DbProviderAssembly> rval = [];

		lock(_Lock)
		{
			_AddResolvers(dir);

			foreach(string i in _Scan(dir, extensions))
			{
				if(_Entries.Any(m => string.Equals(m.Path, i, StringComparison.OrdinalIgnoreCase))) { continue; }

				DbProviderAssembly entry = new(i, null);
				if(!_ReadMetadata(i, out string name, out bool plugin))
				{
					_Fail(entry, "databases:loader.notnet".LookUp("The file is not a .NET assembly."));
					rval.Add(entry);
					continue;
				}
				if(plugin) { continue; }

				rval.Add(entry);
				try
				{
					_LoadShared(entry, name);
					_Discover(entry, dir, discover);
				}
				catch(Exception ex) { _Fail(entry, _GetMessage(ex)); }
			}

			string packages = Path.Combine(dir, DIRECTORY_NAME);
			if(Directory.Exists(packages))
			{
				List<string> dirs = [];
				try
				{
					dirs.AddRange(Directory.EnumerateDirectories(packages).OrderBy(m => m, StringComparer.OrdinalIgnoreCase));
				}
				catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) {}

				foreach(string i in dirs) { rval.AddRange(_LoadPackage(i, dir, extensions, discover)); }
			}

			_Entries.AddRange(rval);
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Resolving event of the default context: resolves dependencies of provider assemblies in the
	///          application directory that the <c>.deps.json</c> of the application does not list.</summary>
	/// <param name="context">Context.</param>
	/// <param name="name">Assembly name.</param>
	/// <returns>Returns the assembly, NULL if it is not found.</returns>
	private static Assembly? _Default_Resolving(AssemblyLoadContext context, AssemblyName name)
	{
		string? path = _ResolveAssembly(name);
		return ((path is null) ? null : context.LoadFromAssemblyPath(path));
	}


	/// <summary>Handles the ResolvingUnmanagedDll event of the default context: resolves native libraries of provider assemblies
	///          in the application directory.</summary>
	/// <param name="assembly">Assembly that loads the library.</param>
	/// <param name="name">Library name.</param>
	/// <returns>Returns the handle, <see cref="IntPtr.Zero"/> if the library is not found.</returns>
	private static IntPtr _Default_ResolvingUnmanagedDll(Assembly assembly, string name)
	{
		AssemblyDependencyResolver[] resolvers;
		lock(_Lock) { resolvers = _Resolvers.ToArray(); }

		foreach(AssemblyDependencyResolver i in resolvers)
		{
			string? path = i.ResolveUnmanagedDllToPath(name);
			if((path is not null) && File.Exists(path)) { return System.Runtime.InteropServices.NativeLibrary.Load(path); }
		}
		return IntPtr.Zero;
	}
}
