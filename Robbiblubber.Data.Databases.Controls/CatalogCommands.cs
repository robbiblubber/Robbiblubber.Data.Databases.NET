namespace Robbiblubber.Data.Databases.Controls;

using System.Reflection;
using System.Runtime.Versioning;

using Robbiblubber.Spellbook;



/// <summary>This class manages the explorer commands (<see cref="ICatalogCommand"/>) of the providers.</summary>
/// <remarks>Commands are registered per provider key. The application discovers them in the provider assemblies, like the visuals
///          (<see cref="DbProviderVisuals"/>).</remarks>
[SupportedOSPlatform("windows")]
public static class CatalogCommands
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock.</summary>
	private static readonly object _Lock = new();

	/// <summary>Commands by provider key, in registration order.</summary>
	private static readonly Dictionary<string, List<ICatalogCommand>> _ByProvider = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Types of the commands whose availability check has failed; each is written to the error log once.</summary>
	private static readonly HashSet<Type> _Failed = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes an error of the availability check of a command to the error log, once per command type.</summary>
	/// <param name="command">Command.</param>
	/// <param name="exception">Error.</param>
	private static void _Report(ICatalogCommand command, Exception exception)
	{
		lock(_Lock)
		{
			if(!_Failed.Add(command.GetType())) return;
		}
		ErrorLog.Write(exception, "CatalogCommands: IsAvailable of " + command.GetType().FullName);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the commands of a provider.</summary>
	/// <param name="providerKey">Provider key.</param>
	/// <returns>Returns the commands, ordered by kind and order.</returns>
	public static IReadOnlyList<ICatalogCommand> GetCommands(string providerKey)
	{
		ArgumentNullException.ThrowIfNull(providerKey);

		lock(_Lock)
		{
			if(!_ByProvider.TryGetValue(providerKey, out List<ICatalogCommand>? list)) { return []; }
			return list.OrderBy(m => m.Kind).ThenBy(m => m.Order).ToArray();
		}
	}


	/// <summary>Gets the commands that are available for a catalog item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the commands of the provider of the item for which <see cref="ICatalogCommand.IsAvailable"/> returns TRUE,
	///          ordered by kind and order. Commands that throw are left out; the error is written to the error log once per command type.</returns>
	public static IReadOnlyList<ICatalogCommand> GetCommands(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		List<ICatalogCommand> rval = [];
		foreach(ICatalogCommand i in GetCommands(item.Catalog.Provider.Descriptor.Key))
		{
			try
			{
				if(i.IsAvailable(item)) { rval.Add(i); }
			}
			catch(Exception ex) { _Report(i, ex); }
		}
		return rval;
	}


	/// <summary>Registers a command; a command of the provider with the same key is replaced.</summary>
	/// <param name="providerKey">Provider key.</param>
	/// <param name="command">Command.</param>
	/// <exception cref="ArgumentException">Thrown when the provider key or the key of the command is empty.</exception>
	public static void Register(string providerKey, ICatalogCommand command)
	{
		ArgumentException.ThrowIfNullOrEmpty(providerKey);
		ArgumentNullException.ThrowIfNull(command);
		if(string.IsNullOrEmpty(command.Key)) { throw new ArgumentException("The command key must not be empty.", nameof(command)); }

		lock(_Lock)
		{
			if(!_ByProvider.TryGetValue(providerKey, out List<ICatalogCommand>? list)) { _ByProvider[providerKey] = list = []; }

			int n = list.FindIndex(m => string.Equals(m.Key, command.Key, StringComparison.OrdinalIgnoreCase));
			if(n >= 0) { list[n] = command; } else { list.Add(command); }
		}
	}


	/// <summary>Removes a command.</summary>
	/// <param name="providerKey">Provider key.</param>
	/// <param name="key">Key of the command.</param>
	/// <returns>Returns TRUE if the command has been removed, FALSE if it was not registered.</returns>
	public static bool Unregister(string providerKey, string key)
	{
		ArgumentNullException.ThrowIfNull(providerKey);
		ArgumentNullException.ThrowIfNull(key);

		lock(_Lock)
		{
			if(!_ByProvider.TryGetValue(providerKey, out List<ICatalogCommand>? list)) { return false; }
			return (list.RemoveAll(m => string.Equals(m.Key, key, StringComparison.OrdinalIgnoreCase)) > 0);
		}
	}


	/// <summary>Discovers and registers the commands of an assembly.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns the registered commands.</returns>
	/// <remarks>See <see cref="Discover(IEnumerable{Type})"/>.</remarks>
	public static IReadOnlyList<ICatalogCommand> Discover(Assembly assembly)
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


	/// <summary>Discovers and registers commands.</summary>
	/// <param name="types">Types.</param>
	/// <returns>Returns the registered commands.</returns>
	/// <remarks>Registered are the non-abstract types with <see cref="CatalogCommandAttribute"/> that implement
	///          <see cref="ICatalogCommand"/> and have a parameterless constructor; they may be internal.</remarks>
	public static IReadOnlyList<ICatalogCommand> Discover(IEnumerable<Type> types)
	{
		ArgumentNullException.ThrowIfNull(types);

		List<ICatalogCommand> rval = [];
		foreach(Type i in types)
		{
			if(i.IsAbstract || (!typeof(ICatalogCommand).IsAssignableFrom(i))) { continue; }
			if(i.GetCustomAttribute<CatalogCommandAttribute>(false) is not CatalogCommandAttribute a) { continue; }
			if(i.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) is null) { continue; }

			ICatalogCommand command = (ICatalogCommand) Activator.CreateInstance(i, true)!;
			Register(a.ProviderKey, command);
			rval.Add(command);
		}
		return rval;
	}
}
