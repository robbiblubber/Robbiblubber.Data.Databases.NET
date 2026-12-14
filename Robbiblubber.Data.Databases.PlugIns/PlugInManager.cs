namespace Robbiblubber.Data.Databases.PlugIns;

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class keeps the plug-in list and loads the plug-ins.</summary>
/// <remarks><para>The list contains the assemblies in the plug-in directory, which is the application directory (every
///          <c>*.dll</c> directly in it that contains plug-in classes and, for every subdirectory, the <c>.dll</c> named like it,
///          for example <c>Csv\Csv.dll</c>), and the assemblies the user has added from anywhere (<see cref="Add"/>). Every entry can be
///          enabled and disabled. The list file keeps the added assemblies and the disabled entries; rqoon and the shell use the
///          same file.</para>
///          <para><see cref="Load"/> loads every enabled assembly in a load context of its own, creates its plug-in classes
///          (<see cref="PlugInAttribute"/>) and initializes them. Errors are recorded in the entry (<see cref="PlugInEntry.State"/>,
///          <see cref="PlugInEntry.Message"/>); they do not stop the application.</para>
///          <para>In a host with windows (<see cref="IPlugInHost.HasWindows"/>), the extension assembly of a plug-in assembly
///          (<c>&lt;name&gt;.Controls.dll</c> next to it, see <see cref="PlugInExtensionAttribute"/>) is loaded into the same load
///          context; its extensions are initialized after their plug-ins.</para>
///          <para>An assembly is loaded only if it has been built against a compatible version of this library
///          (<see cref="IsCompatible"/>).</para></remarks>
/// <example><code>
/// using PlugInHost host = new("rqoon");
/// using PlugInManager plugins = new();
/// plugins.Load(host);
/// </code></example>
public sealed class PlugInManager: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the plug-in list.</summary>
	public const string FILE_NAME = "rqoon.plugins";

	/// <summary>Name of the directory of the plug-in settings in the user configuration directory of rqoon
	///          (<see cref="PlugInHost.ConfigurationDirectory"/>).</summary>
	public const string DIRECTORY_NAME = "plugins";

	/// <summary>Suffix of the name of the assembly with the extensions of a plug-in assembly (<see cref="PlugInExtensionAttribute"/>),
	///          for example <c>MyPlugIn.Controls.dll</c> for <c>MyPlugIn.dll</c>.</summary>
	public const string EXTENSION_SUFFIX = ".Controls";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Entries.</summary>
	private readonly List<PlugInEntry> _Entries = [];

	/// <summary>Determines if the instance has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class and reads the plug-in list.</summary>
	/// <param name="listFile">Plug-in list file, NULL for <c>rqoon.plugins</c> in the user configuration directory of rqoon.</param>
	/// <param name="directory">Plug-in directory, NULL for the application directory.</param>
	public PlugInManager(string? listFile = null, string? directory = null)
	{
		ListFile = Path.GetFullPath(listFile ?? Path.Combine(PathOp.SystemUserConfigurationPath, "robbiblubber.org", "rqoon", FILE_NAME));
		Directory = Path.GetFullPath(directory ?? AppContext.BaseDirectory);
		Refresh();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the version of the plug-in interface: the version of this library.</summary>
	public static Version InterfaceVersion
	{
		get { return (typeof(IPlugIn).Assembly.GetName().Version ?? new Version(0, 0)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a plug-in built against a version of the plug-in interface can be loaded.</summary>
	/// <param name="built">Version the plug-in has been built against.</param>
	/// <param name="provided">Version the application provides.</param>
	/// <returns>Returns TRUE if the major versions are the same and the plug-in does not need a newer minor version, otherwise
	///          returns FALSE.</returns>
	public static bool IsCompatible(Version built, Version provided)
	{
		ArgumentNullException.ThrowIfNull(built);
		ArgumentNullException.ThrowIfNull(provided);

		return ((built.Major == provided.Major) && (built.Minor <= provided.Minor));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the help address of a plug-in.</summary>
	/// <param name="url">Address.</param>
	/// <returns>Returns the address, NULL if it is not an absolute http or https address.</returns>
	internal static Uri? _GetHelpUrl(string? url)
	{
		if(!Uri.TryCreate(url, UriKind.Absolute, out Uri? rval)) { return null; }
		return ((rval.Scheme == Uri.UriSchemeHttp) || (rval.Scheme == Uri.UriSchemeHttps)) ? rval : null;
	}


	/// <summary>Reads the <see cref="PlugInAttribute"/>s of an assembly from its metadata, without loading it.</summary>
	/// <param name="reader">Metadata reader of the assembly.</param>
	/// <returns>Returns the type name and the values of each attribute; attributes that cannot be read are left out.</returns>
	internal static List<(string Type, string? Name, string? Vendor, string? Description, string? HelpUrl)> _ReadPlugInAttributes(MetadataReader reader)
	{
		List<(string Type, string? Name, string? Vendor, string? Description, string? HelpUrl)> rval = [];
		string ns = (typeof(PlugInAttribute).Namespace ?? string.Empty);
		foreach(CustomAttributeHandle i in reader.CustomAttributes)
		{
			CustomAttribute a = reader.GetCustomAttribute(i);
			if((a.Parent.Kind != HandleKind.TypeDefinition) || (a.Constructor.Kind != HandleKind.MemberReference)) { continue; }

			EntityHandle parent = reader.GetMemberReference((MemberReferenceHandle) a.Constructor).Parent;
			if(parent.Kind != HandleKind.TypeReference) { continue; }

			TypeReference t = reader.GetTypeReference((TypeReferenceHandle) parent);
			if((!reader.StringComparer.Equals(t.Name, nameof(PlugInAttribute))) || (!reader.StringComparer.Equals(t.Namespace, ns))) { continue; }

			try
			{
				// prolog, the constructor arguments (name, vendor), then the named arguments, which are all strings
				BlobReader blob = reader.GetBlobReader(a.Value);
				if(blob.ReadUInt16() != 1) { continue; }

				string? name = blob.ReadSerializedString();
				string? vendor = blob.ReadSerializedString();
				string? description = null;
				string? help = null;
				int count = blob.ReadUInt16();
				for(int n = 0; n < count; n++)
				{
					blob.ReadByte();
					if(blob.ReadByte() != (byte) SerializationTypeCode.String) { break; }

					string? key = blob.ReadSerializedString();
					string? value = blob.ReadSerializedString();
					if(key == nameof(PlugInAttribute.Description)) { description = value; }
					else if(key == nameof(PlugInAttribute.HelpUrl)) { help = value; }
				}
				rval.Add((reader.GetString(reader.GetTypeDefinition((TypeDefinitionHandle) a.Parent).Name), name, vendor, description, help));
			}
			catch(BadImageFormatException) {}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the version of an assembly and the version of the plug-in interface it references, without loading it.</summary>
	/// <param name="entry">Entry.</param>
	/// <returns>Returns TRUE if the file is a .NET assembly, otherwise returns FALSE.</returns>
	private static bool _ReadMetadata(PlugInEntry entry)
	{
		try
		{
			using FileStream stream = File.OpenRead(entry.Path);
			using PEReader pe = new(stream);
			if(!pe.HasMetadata) { return false; }

			MetadataReader reader = pe.GetMetadataReader();
			entry.Version = reader.GetAssemblyDefinition().Version;
			if(entry.State != PlugInState.LOADED) { _SetInfo(entry, _ReadPlugInAttributes(reader)); }

			string name = (typeof(IPlugIn).Assembly.GetName().Name ?? string.Empty);
			entry.InterfaceVersion = null;
			foreach(AssemblyReferenceHandle i in reader.AssemblyReferences)
			{
				AssemblyReference r = reader.GetAssemblyReference(i);
				if(string.Equals(reader.GetString(r.Name), name, StringComparison.OrdinalIgnoreCase)) { entry.InterfaceVersion = r.Version; }
			}
			return true;
		}
		catch(Exception ex) when (ex is BadImageFormatException or IOException or UnauthorizedAccessException or InvalidOperationException) { return false; }
	}


	/// <summary>Sets the name, the vendors, the description and the help page of an entry that has not been loaded from the
	///          attributes of its plug-ins, the same way loading sets them.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="attributes">Attributes.</param>
	private static void _SetInfo(PlugInEntry entry, List<(string Type, string? Name, string? Vendor, string? Description, string? HelpUrl)> attributes)
	{
		if(attributes.Count == 0) return;

		entry.Name = string.Join(", ", attributes.Select(m => (string.IsNullOrWhiteSpace(m.Name) ? m.Type : m.Name)));
		string[] descriptions = attributes.Select(m => m.Description).Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m!).ToArray();
		entry.Description = ((descriptions.Length > 0) ? string.Join(" ", descriptions) : null);
		string[] vendors = attributes.Select(m => m.Vendor).Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m!).Distinct().ToArray();
		entry.Vendor = ((vendors.Length > 0) ? string.Join(", ", vendors) : null);
		entry.HelpUrl = attributes.Select(m => _GetHelpUrl(m.HelpUrl)).FirstOrDefault(m => m is not null);
	}


	/// <summary>Returns if an assembly contains plug-in classes, without loading it.</summary>
	/// <param name="path">Path of the assembly.</param>
	/// <returns>Returns TRUE if a type of the assembly has a <see cref="PlugInAttribute"/>, otherwise returns FALSE, also if the
	///          file is no .NET assembly.</returns>
	private static bool _HasPlugIns(string path)
	{
		try
		{
			using FileStream stream = File.OpenRead(path);
			using PEReader pe = new(stream);
			if(!pe.HasMetadata) { return false; }

			MetadataReader reader = pe.GetMetadataReader();
			string ns = (typeof(PlugInAttribute).Namespace ?? string.Empty);
			foreach(CustomAttributeHandle i in reader.CustomAttributes)
			{
				CustomAttribute a = reader.GetCustomAttribute(i);
				if((a.Parent.Kind != HandleKind.TypeDefinition) || (a.Constructor.Kind != HandleKind.MemberReference)) { continue; }

				EntityHandle parent = reader.GetMemberReference((MemberReferenceHandle) a.Constructor).Parent;
				if(parent.Kind != HandleKind.TypeReference) { continue; }

				TypeReference t = reader.GetTypeReference((TypeReferenceHandle) parent);
				if(reader.StringComparer.Equals(t.Name, nameof(PlugInAttribute)) && reader.StringComparer.Equals(t.Namespace, ns)) { return true; }
			}
			return false;
		}
		catch(Exception ex) when (ex is BadImageFormatException or IOException or UnauthorizedAccessException or InvalidOperationException) { return false; }
	}


	/// <summary>Gets the path of the extension assembly of a plug-in assembly.</summary>
	/// <param name="path">Full path of the plug-in assembly.</param>
	/// <returns>Returns the path, <c>&lt;name&gt;.Controls.dll</c> in the directory of the plug-in assembly.</returns>
	private static string _GetExtensionPath(string path)
	{
		return Path.Combine((Path.GetDirectoryName(path) ?? string.Empty), Path.GetFileNameWithoutExtension(path) + EXTENSION_SUFFIX + ".dll");
	}


	/// <summary>Loads the extension assembly of a plug-in into the load context of the plug-in, if there is one.</summary>
	/// <param name="context">Load context of the plug-in.</param>
	/// <param name="entry">Entry of the plug-in.</param>
	/// <returns>Returns the extension classes, empty if there is no extension assembly or it cannot be loaded; then a warning is
	///          added to the entry.</returns>
	private static Type[] _LoadExtensions(ComponentLoadContext context, PlugInEntry entry)
	{
		string path = _GetExtensionPath(entry.Path);
		if(!File.Exists(path)) { return []; }

		try
		{
			Assembly assembly = context.LoadFromAssemblyPath(path);
			return _GetTypes(assembly).Where(m => m.IsClass && (!m.IsAbstract) && typeof(IPlugInExtension).IsAssignableFrom(m) &&
												 (m.GetCustomAttribute<PlugInExtensionAttribute>() is not null)).ToArray();
		}
		catch(Exception ex)
		{
			entry.AddWarning("dbplugins:warning.extension".LookUp("The extension $file cannot be loaded: $message", ("file", Path.GetFileName(path)), ("message", _GetMessage(ex))));
			return [];
		}
	}


	/// <summary>Gets the types of an assembly; types that cannot be loaded are left out.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns the types.</returns>
	/// <remarks>A plug-in can contain types that need assemblies of rqoon only, for example windows; the shell loads the other
	///          types.</remarks>
	private static IEnumerable<Type> _GetTypes(Assembly assembly)
	{
		try
		{
			return assembly.GetTypes();
		}
		catch(ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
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


	/// <summary>Adds the <c>locale</c> directory of a plug-in outside the application directory to the localization sources;
	///          the application directory is searched already.</summary>
	/// <param name="entry">Entry.</param>
	private static void _AddLocalization(PlugInEntry entry)
	{
		string? dir = Path.GetDirectoryName(entry.Path);
		if(string.IsNullOrEmpty(dir)) return;

		string app = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory)) + Path.DirectorySeparatorChar;
		if(dir.StartsWith(app, StringComparison.OrdinalIgnoreCase)) return;

		string locale = Path.Combine(dir, "locale");
		if(!System.IO.Directory.Exists(locale)) return;
		if(Locale.Sources.OfType<DirectoryLocalizationSource>().Any(m => string.Equals(Path.GetFullPath(m.Path), locale, StringComparison.OrdinalIgnoreCase))) return;

		Locale.Sources.Add(new DirectoryLocalizationSource(locale));
	}


	/// <summary>Gets the assemblies in a plug-in directory.</summary>
	/// <param name="directory">Directory.</param>
	/// <returns>Returns the full paths, sorted by name.</returns>
	/// <remarks>Assemblies directly in the directory are taken only if they contain plug-in classes, because the plug-in directory
	///          is the application directory with all its assemblies; an assembly in a subdirectory named like it is always taken,
	///          so its errors are shown.</remarks>
	private static IEnumerable<string> _Scan(string directory)
	{
		if(!System.IO.Directory.Exists(directory)) { return []; }

		List<string> rval = [];
		try
		{
			rval.AddRange(System.IO.Directory.EnumerateFiles(directory, "*.dll").Where(_HasPlugIns));
			foreach(string i in System.IO.Directory.EnumerateDirectories(directory))
			{
				string file = Path.Combine(i, Path.GetFileName(i) + ".dll");
				if(File.Exists(file)) { rval.Add(file); }
			}
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) {}

		return rval.Select(Path.GetFullPath).OrderBy(m => m, StringComparer.OrdinalIgnoreCase);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the entry of a path.</summary>
	/// <param name="path">Full path.</param>
	/// <returns>Returns the entry, NULL if there is none.</returns>
	private PlugInEntry? _Find(string path)
	{
		return _Entries.FirstOrDefault(m => string.Equals(m.Path, path, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Loads the plug-ins of an entry.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="host">Host.</param>
	private void _Load(PlugInEntry entry, IPlugInHost host)
	{
		entry.Message = null;
		if(!entry.IsEnabled)
		{
			entry.State = PlugInState.DISABLED;
			return;
		}
		if(!File.Exists(entry.Path))
		{
			entry.State = PlugInState.MISSING;
			return;
		}
		if(!_ReadMetadata(entry))
		{
			entry.State = PlugInState.FAILED;
			entry.Message = "dbplugins:error.notnet".LookUp("The file is not a .NET assembly.");
			return;
		}
		if(entry.InterfaceVersion is null)
		{
			entry.State = PlugInState.FAILED;
			entry.Message = "dbplugins:error.noplugins".LookUp("The assembly contains no plug-ins.");
			return;
		}
		if(!IsCompatible(entry.InterfaceVersion, InterfaceVersion))
		{
			entry.State = PlugInState.INCOMPATIBLE;
			entry.Message = "dbplugins:error.incompatible".LookUp("Built for plug-in interface $built; this application provides $provided.",
																	 ("built", entry.InterfaceVersion.ToString(2)), ("provided", InterfaceVersion.ToString(2)));
			return;
		}

		List<IPlugIn> plugins = [];
		List<string> names = [];
		List<string> descriptions = [];
		List<string> vendors = [];
		Uri? help = null;
		try
		{
			ComponentLoadContext context = new("plugin:" + Path.GetFileNameWithoutExtension(entry.Path), (Path.GetDirectoryName(entry.Path) ?? string.Empty), [entry.Path]);
			entry._Context = context;
			Assembly assembly = context.LoadFromAssemblyPath(entry.Path);
			Type[] types = _GetTypes(assembly).Where(m => m.IsClass && (!m.IsAbstract) && typeof(IPlugIn).IsAssignableFrom(m) &&
															(m.GetCustomAttribute<PlugInAttribute>() is not null)).ToArray();
			if(types.Length == 0)
			{
				entry.State = PlugInState.FAILED;
				entry.Message = "dbplugins:error.noplugins".LookUp("The assembly contains no plug-ins.");
				return;
			}

			Type[] extensions = (host.HasWindows ? _LoadExtensions(context, entry) : []);
			foreach(Type i in types)
			{
				PlugInAttribute attr = i.GetCustomAttribute<PlugInAttribute>()!;
				IPlugIn plugin = (IPlugIn) Activator.CreateInstance(i)!;
				if(host is PlugInHost h) { h._Entry = entry; }
				try
				{
					plugin.Initialize(host);
					foreach(Type j in extensions.Where(m => m.GetCustomAttribute<PlugInExtensionAttribute>()!.PlugIn == i))
					{
						try
						{
							((IPlugInExtension) Activator.CreateInstance(j)!).Initialize(plugin, host);
						}
						catch(Exception ex)
						{
							entry.AddWarning("dbplugins:warning.extensionfailed".LookUp("The extension $name has failed: $message", ("name", j.Name), ("message", _GetMessage(ex))));
						}
					}
				}
				finally
				{
					if(host is PlugInHost g) { g._Entry = null; }
				}

				plugins.Add(plugin);
				names.Add(string.IsNullOrWhiteSpace(attr.Name) ? i.Name : attr.Name);
				if(!string.IsNullOrWhiteSpace(attr.Description)) { descriptions.Add(attr.Description); }
				if((!string.IsNullOrWhiteSpace(attr.Vendor)) && (!vendors.Contains(attr.Vendor))) { vendors.Add(attr.Vendor); }
				help ??= _GetHelpUrl(attr.HelpUrl);
			}
			entry.State = PlugInState.LOADED;
			if(host is PlugInHost k) { k._AddEntry(entry); }
			_AddLocalization(entry);
		}
		catch(Exception ex)
		{
			entry.State = PlugInState.FAILED;
			entry.Message = _GetMessage(ex);
		}
		finally
		{
			entry.PlugIns = plugins;
			if(names.Count > 0)
			{
				entry.Name = string.Join(", ", names);
				entry.Description = ((descriptions.Count > 0) ? string.Join(" ", descriptions) : null);
				entry.Vendor = ((vendors.Count > 0) ? string.Join(", ", vendors) : null);
				entry.HelpUrl = help;
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the full path of the plug-in list file.</summary>
	public string ListFile
	{
		get;
	}


	/// <summary>Gets the full path of the plug-in directory.</summary>
	public string Directory
	{
		get;
	}


	/// <summary>Gets the error that occurred when the plug-in list was read last, NULL if it has been read or does not exist.</summary>
	/// <remarks>After an error, the plug-ins added by the user are missing and all plug-ins of the plug-in directory are enabled.</remarks>
	public Exception? ListError
	{
		get; private set;
	}



	/// <summary>Gets the entries: those of the plug-in directory first, sorted by path, then those added by the user.</summary>
	public IReadOnlyList<PlugInEntry> Entries
	{
		get { return _Entries.ToArray(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the plug-in list and scans the plug-in directory; entries that have been loaded keep their state.</summary>
	/// <remarks>An error reading the list is written to the error log and kept in <see cref="ListError"/>.</remarks>
	public void Refresh()
	{
		string[] user = [];
		HashSet<string> disabled = new(StringComparer.OrdinalIgnoreCase);
		ListError = null;
		try
		{
			if(File.Exists(ListFile))
			{
				DdnElement list = Ddn.Open(ListFile);
				user = list.Get<string[]>("user", []).Where(m => !string.IsNullOrWhiteSpace(m)).ToArray();
				foreach(string i in list.Get<string[]>("disabled", [])) { if(!string.IsNullOrWhiteSpace(i)) { disabled.Add(i); } }
			}
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "plug-ins: read list " + ListFile);
			ListError = ex;
		}

		List<PlugInEntry> entries = [];
		foreach(string i in _Scan(Directory)) { entries.Add(_Find(i) ?? new PlugInEntry(i, false)); }
		foreach(string i in user)
		{
			string path;
			try
			{
				path = Path.GetFullPath(i);
			}
			catch(Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { continue; }
			if(entries.Any(m => string.Equals(m.Path, path, StringComparison.OrdinalIgnoreCase))) { continue; }

			PlugInEntry? existing = _Find(path);
			entries.Add(((existing is not null) && existing.IsUserAdded) ? existing : new PlugInEntry(path, true));
		}

		foreach(PlugInEntry i in entries)
		{
			if(i.State is PlugInState.LOADED or PlugInState.FAILED or PlugInState.INCOMPATIBLE) { continue; }

			i.IsEnabled = (!disabled.Contains(i.Path));
			if(!File.Exists(i.Path)) { i.State = PlugInState.MISSING; }
			else
			{
				if(i.State == PlugInState.MISSING) { i.State = (i.IsEnabled ? PlugInState.NOT_LOADED : PlugInState.DISABLED); }
				_ReadMetadata(i);
			}
		}

		_Entries.Clear();
		_Entries.AddRange(entries);
	}


	/// <summary>Adds an assembly to the list; it is enabled and loaded when the application starts the next time.</summary>
	/// <param name="path">Path of the assembly.</param>
	/// <returns>Returns the entry; the existing entry if the assembly is in the list already.</returns>
	/// <remarks>Save the list with <see cref="Save"/>.</remarks>
	public PlugInEntry Add(string path)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		path = Path.GetFullPath(path);
		PlugInEntry? rval = _Find(path);
		if(rval is not null) { return rval; }

		rval = new(path, true);
		if(!File.Exists(path)) { rval.State = PlugInState.MISSING; }
		else { _ReadMetadata(rval); }

		_Entries.Add(rval);
		return rval;
	}


	/// <summary>Removes an entry the user has added from the list; plug-ins that have been loaded stay loaded until the
	///          application ends.</summary>
	/// <param name="entry">Entry.</param>
	/// <returns>Returns TRUE if the entry has been removed, FALSE if it is not in the list or comes from the plug-in
	///          directory.</returns>
	/// <remarks>Save the list with <see cref="Save"/>.</remarks>
	public bool Remove(PlugInEntry entry)
	{
		ArgumentNullException.ThrowIfNull(entry);

		if(!entry.IsUserAdded) { return false; }
		return _Entries.Remove(entry);
	}


	/// <summary>Saves the plug-in list: the assemblies added by the user and the disabled entries.</summary>
	/// <exception cref="IOException">Thrown when the file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be written.</exception>
	public void Save()
	{
		string? dir = Path.GetDirectoryName(ListFile);
		if(!string.IsNullOrEmpty(dir)) { System.IO.Directory.CreateDirectory(dir); }

		DdnElement list = Ddn.Create();
		list.Set("user", _Entries.Where(m => m.IsUserAdded).Select(m => m.Path).ToArray());
		list.Set("disabled", _Entries.Where(m => !m.IsEnabled).Select(m => m.Path).ToArray());
		list.Save(ListFile);
	}


	/// <summary>Loads the enabled entries that have not been loaded yet and initializes their plug-ins.</summary>
	/// <param name="host">Host the plug-ins are initialized with.</param>
	/// <returns>Returns the entries that have failed or are incompatible or missing.</returns>
	public IReadOnlyList<PlugInEntry> Load(IPlugInHost host)
	{
		ArgumentNullException.ThrowIfNull(host);
		ObjectDisposedException.ThrowIf(_Disposed, this);

		foreach(PlugInEntry i in _Entries)
		{
			if(i.State is PlugInState.NOT_LOADED or PlugInState.DISABLED or PlugInState.MISSING) { _Load(i, host); }
		}
		return _Entries.Where(m => m.IsEnabled && (m.State is PlugInState.FAILED or PlugInState.INCOMPATIBLE or PlugInState.MISSING)).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Disposes the plug-ins that implement <see cref="IDisposable"/>; errors are ignored.</summary>
	public void Dispose()
	{
		if(_Disposed) return;
		_Disposed = true;

		foreach(IPlugIn i in _Entries.SelectMany(m => m.PlugIns).Reverse())
		{
			try
			{
				(i as IDisposable)?.Dispose();
			}
			catch(Exception) {}
		}
	}
}
