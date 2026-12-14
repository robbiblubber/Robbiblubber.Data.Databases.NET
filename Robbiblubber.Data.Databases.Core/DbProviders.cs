namespace Robbiblubber.Data.Databases;

using System.Reflection;

using Robbiblubber.Spellbook;



/// <summary>This class knows the available provider types, creates empty providers and loads saved ones.</summary>
/// <remarks><para>Provider types are registered with their descriptor, explicitly with <see cref="Register(DbProviderDescriptor)"/>
///          or by discovery. Discovery registers descriptor classes with <see cref="DbProviderAttribute"/>; registering a key a
///          second time replaces the earlier descriptor. Keys are compared case-insensitively.</para>
///          <para>A saved provider whose key is not registered is loaded as an unknown provider that keeps its data and saves it
///          unchanged, so configurations are not lost when a provider assembly is missing. Its descriptor reports
///          <see cref="DbProviderDescriptor.IsAvailable"/> as FALSE.</para>
///          <para>All members are thread-safe.</para></remarks>
/// <example><code>
/// DbProviders.Discover(PluginLoader.Load(...));
///
/// IDbProvider p = DbProviders.Create("postgresql");
/// IDbProvider q = DbProviders.Load(element);
/// </code></example>
public static class DbProviders
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock object.</summary>
	private static readonly object _Lock = new();

	/// <summary>Descriptors by key.</summary>
	private static readonly Dictionary<string, DbProviderDescriptor> _ByKey = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Descriptors by provider type.</summary>
	private static readonly Dictionary<Type, DbProviderDescriptor> _ByType = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the registered descriptors, ordered by display name.</summary>
	public static IReadOnlyList<DbProviderDescriptor> All
	{
		get
		{
			lock(_Lock)
			{
				return _ByKey.Values.OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the descriptor for a provider key.</summary>
	/// <param name="key">Provider key.</param>
	/// <returns>Returns the descriptor, NULL if the key is not registered.</returns>
	public static DbProviderDescriptor? Find(string key)
	{
		ArgumentNullException.ThrowIfNull(key);

		lock(_Lock)
		{
			return _ByKey.GetValueOrDefault(key);
		}
	}


	/// <summary>Gets the descriptor for a provider type.</summary>
	/// <param name="providerType">Provider type.</param>
	/// <returns>Returns the descriptor, NULL if the type is not registered.</returns>
	public static DbProviderDescriptor? Find(Type providerType)
	{
		ArgumentNullException.ThrowIfNull(providerType);

		lock(_Lock)
		{
			return _ByType.GetValueOrDefault(providerType);
		}
	}


	/// <summary>Registers a descriptor.</summary>
	/// <param name="descriptor">Descriptor.</param>
	/// <exception cref="ArgumentNullException">Thrown when the descriptor is NULL.</exception>
	public static void Register(DbProviderDescriptor descriptor)
	{
		ArgumentNullException.ThrowIfNull(descriptor);

		lock(_Lock)
		{
			if(_ByKey.Remove(descriptor.Key, out DbProviderDescriptor? old)) { _ByType.Remove(old.ProviderType); }

			_ByKey[descriptor.Key] = descriptor;
			_ByType[descriptor.ProviderType] = descriptor;
		}
	}


	/// <summary>Registers all descriptors of an assembly.</summary>
	/// <remarks>Types that cannot be loaded are skipped.</remarks>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns the registered descriptors.</returns>
	public static IReadOnlyList<DbProviderDescriptor> Discover(Assembly assembly)
	{
		return Discover(assembly, null);
	}


	/// <summary>Registers the descriptors of an assembly that a filter accepts.</summary>
	/// <remarks>Types that cannot be loaded are skipped.</remarks>
	/// <param name="assembly">Assembly.</param>
	/// <param name="filter">Filter that gets the attribute of a descriptor type and returns if it is registered, NULL for all.</param>
	/// <returns>Returns the registered descriptors.</returns>
	public static IReadOnlyList<DbProviderDescriptor> Discover(Assembly assembly, Func<DbProviderAttribute, bool>? filter)
	{
		ArgumentNullException.ThrowIfNull(assembly);

		Type?[] types;
		try
		{
			types = assembly.GetTypes();
		}
		catch(ReflectionTypeLoadException ex) { types = ex.Types; }

		return Discover(types.OfType<Type>(), filter);
	}


	/// <summary>Registers all descriptors from a list of types.</summary>
	/// <remarks>Types that are not derived from <see cref="DbProviderDescriptor"/>, are abstract, have no
	///          <see cref="DbProviderAttribute"/> or no public parameterless constructor are skipped. Recognizers among the types
	///          are registered too (<see cref="DbRecognizers.Discover(IEnumerable{Type})"/>).</remarks>
	/// <param name="types">Types.</param>
	/// <returns>Returns the registered descriptors.</returns>
	public static IReadOnlyList<DbProviderDescriptor> Discover(IEnumerable<Type> types)
	{
		return Discover(types, null);
	}


	/// <summary>Registers the descriptors from a list of types that a filter accepts.</summary>
	/// <remarks>See <see cref="Discover(IEnumerable{Type})"/>. Recognizers are registered regardless of the filter.</remarks>
	/// <param name="types">Types.</param>
	/// <param name="filter">Filter that gets the attribute of a descriptor type and returns if it is registered, NULL for all.</param>
	/// <returns>Returns the registered descriptors.</returns>
	public static IReadOnlyList<DbProviderDescriptor> Discover(IEnumerable<Type> types, Func<DbProviderAttribute, bool>? filter)
	{
		ArgumentNullException.ThrowIfNull(types);

		List<DbProviderDescriptor> rval = [];
		Type[] list = types.ToArray();

		DbRecognizers.Discover(list);
		DbSsh.Discover(list);
		foreach(Type i in list)
		{
			if(i.IsAbstract || (!typeof(DbProviderDescriptor).IsAssignableFrom(i))) { continue; }
			if(i.GetCustomAttribute<DbProviderAttribute>(false) is not DbProviderAttribute attr) { continue; }
			if((filter is not null) && (!filter(attr))) { continue; }
			if(i.GetConstructor(Type.EmptyTypes) is null) { continue; }

			DbProviderDescriptor d = (DbProviderDescriptor) Activator.CreateInstance(i)!;
			Register(d);
			rval.Add(d);
		}
		return rval;
	}


	/// <summary>Creates a new provider with default settings.</summary>
	/// <param name="key">Provider key.</param>
	/// <returns>Returns the provider.</returns>
	/// <exception cref="KeyNotFoundException">Thrown when the key is not registered.</exception>
	public static IDbProvider Create(string key)
	{
		return (Find(key) ?? throw new KeyNotFoundException($"Provider \"{key}\" is not registered.")).Create();
	}


	/// <summary>Loads a saved provider.</summary>
	/// <param name="source">Source element; it contains the provider key.</param>
	/// <returns>Returns the provider, an unknown provider if the key is not registered.</returns>
	public static IDbProvider Load(DdnElement source)
	{
		ArgumentNullException.ThrowIfNull(source);

		string key = (source[DbProviderBase._PROVIDER_ELEMENT].Value ?? string.Empty);
		DbProviderDescriptor? d = Find(key);

		if(d is null) { return new _UnknownProvider(source); }

		IDbProvider rval = d.Create();
		rval.Load(source);
		return rval;
	}
}
