namespace Robbiblubber.Data.Databases.Controls;

using System.Reflection;
using System.Runtime.Versioning;



/// <summary>This class knows the visuals of the provider types.</summary>
/// <remarks><para>Visuals are registered explicitly with <see cref="Register"/> or by discovery, which registers classes with
///          <see cref="DbProviderVisualsAttribute"/>. Registering a key a second time replaces the earlier visuals. Keys are
///          compared case-insensitively.</para>
///          <para>Provider types without own visuals use <see cref="Default"/>, so a DBMS implementation can be used without a client
///          project.</para>
///          <para>All members are thread-safe.</para></remarks>
[SupportedOSPlatform("windows")]
public static class DbProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock object.</summary>
	private static readonly object _Lock = new();

	/// <summary>Visuals by provider key.</summary>
	private static readonly Dictionary<string, IDbProviderVisuals> _ByKey = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the default visuals.</summary>
	public static IDbProviderVisuals Default
	{
		get;
	} = new DefaultProviderVisuals(string.Empty);


	/// <summary>Gets the registered visuals.</summary>
	public static IReadOnlyList<IDbProviderVisuals> All
	{
		get
		{
			lock(_Lock)
			{
				return _ByKey.Values.ToArray();
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the visuals for a provider key.</summary>
	/// <param name="providerKey">Provider key.</param>
	/// <returns>Returns the registered visuals, <see cref="Default"/> if none are registered for the key.</returns>
	public static IDbProviderVisuals Find(string providerKey)
	{
		ArgumentNullException.ThrowIfNull(providerKey);

		lock(_Lock)
		{
			return (_ByKey.GetValueOrDefault(providerKey) ?? Default);
		}
	}


	/// <summary>Gets the visuals for a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the registered visuals, <see cref="Default"/> if none are registered for the provider type.</returns>
	public static IDbProviderVisuals Find(IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);
		return Find(provider.Descriptor.Key);
	}


	/// <summary>Registers visuals.</summary>
	/// <param name="visuals">Visuals.</param>
	/// <exception cref="ArgumentException">Thrown when the visuals have an empty provider key.</exception>
	public static void Register(IDbProviderVisuals visuals)
	{
		ArgumentNullException.ThrowIfNull(visuals);
		if(string.IsNullOrEmpty(visuals.ProviderKey)) { throw new ArgumentException("The provider key must not be empty.", nameof(visuals)); }

		lock(_Lock)
		{
			_ByKey[visuals.ProviderKey] = visuals;
		}
	}


	/// <summary>Removes the visuals for a provider key.</summary>
	/// <param name="providerKey">Provider key.</param>
	/// <returns>Returns TRUE if visuals have been removed, otherwise returns FALSE.</returns>
	public static bool Unregister(string providerKey)
	{
		ArgumentNullException.ThrowIfNull(providerKey);

		lock(_Lock)
		{
			return _ByKey.Remove(providerKey);
		}
	}


	/// <summary>Registers all visuals of an assembly.</summary>
	/// <remarks>Types that cannot be loaded are skipped.</remarks>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns the registered visuals.</returns>
	public static IReadOnlyList<IDbProviderVisuals> Discover(Assembly assembly)
	{
		ArgumentNullException.ThrowIfNull(assembly);

		Type?[] types;
		try
		{
			types = assembly.GetTypes();
		}
		catch(ReflectionTypeLoadException ex) { types = ex.Types; }

		return Discover(types.OfType<Type>());
	}


	/// <summary>Registers all visuals from a list of types.</summary>
	/// <remarks>Types that do not implement <see cref="IDbProviderVisuals"/>, are abstract, have no
	///          <see cref="DbProviderVisualsAttribute"/> or no public parameterless constructor are skipped.</remarks>
	/// <param name="types">Types.</param>
	/// <returns>Returns the registered visuals.</returns>
	public static IReadOnlyList<IDbProviderVisuals> Discover(IEnumerable<Type> types)
	{
		ArgumentNullException.ThrowIfNull(types);

		List<IDbProviderVisuals> rval = [];
		foreach(Type i in types)
		{
			if(i.IsAbstract || (!typeof(IDbProviderVisuals).IsAssignableFrom(i))) { continue; }
			if(i.GetCustomAttribute<DbProviderVisualsAttribute>(false) is null) { continue; }
			if(i.GetConstructor(Type.EmptyTypes) is null) { continue; }

			IDbProviderVisuals visuals = (IDbProviderVisuals) Activator.CreateInstance(i)!;
			Register(visuals);
			rval.Add(visuals);
		}
		return rval;
	}
}
