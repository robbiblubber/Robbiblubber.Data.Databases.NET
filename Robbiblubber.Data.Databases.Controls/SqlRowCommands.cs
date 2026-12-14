namespace Robbiblubber.Data.Databases.Controls;

using System.Reflection;
using System.Runtime.Versioning;

using Robbiblubber.Spellbook;



/// <summary>This class manages the row commands (<see cref="ISqlRowCommand"/>) of the providers.</summary>
/// <remarks>Commands are registered per provider key. The application discovers them in the provider assemblies, like the explorer
///          commands (<see cref="CatalogCommands"/>).</remarks>
[SupportedOSPlatform("windows")]
public static class SqlRowCommands
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock.</summary>
	private static readonly object _Lock = new();

	/// <summary>Commands by provider key, in registration order.</summary>
	private static readonly Dictionary<string, List<ISqlRowCommand>> _ByProvider = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Types of the commands whose availability check has failed; each is written to the error log once.</summary>
	private static readonly HashSet<Type> _Failed = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes an error of the availability check of a command to the error log, once per command type.</summary>
	/// <param name="command">Command.</param>
	/// <param name="exception">Error.</param>
	private static void _Report(ISqlRowCommand command, Exception exception)
	{
		lock(_Lock)
		{
			if(!_Failed.Add(command.GetType())) return;
		}
		ErrorLog.Write(exception, "SqlRowCommands: IsAvailable of " + command.GetType().FullName);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the commands of a provider.</summary>
	/// <param name="providerKey">Provider key.</param>
	/// <returns>Returns the commands, ordered by their order.</returns>
	public static IReadOnlyList<ISqlRowCommand> GetCommands(string providerKey)
	{
		ArgumentNullException.ThrowIfNull(providerKey);

		lock(_Lock)
		{
			if(!_ByProvider.TryGetValue(providerKey, out List<ISqlRowCommand>? list)) { return []; }
			return list.OrderBy(m => m.Order).ToArray();
		}
	}


	/// <summary>Gets the commands that are available for a row of an edited result.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns the commands of the provider of the interpreter for which <see cref="ISqlRowCommand.IsAvailable"/> returns TRUE,
	///          ordered by their order. Commands that throw are left out; the error is written to the error log once per command type.</returns>
	public static IReadOnlyList<ISqlRowCommand> GetCommands(SqlRowCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		List<ISqlRowCommand> rval = [];
		foreach(ISqlRowCommand i in GetCommands(context.Interpreter.Provider.Descriptor.Key))
		{
			try
			{
				if(i.IsAvailable(context)) { rval.Add(i); }
			}
			catch(Exception ex) { _Report(i, ex); }
		}
		return rval;
	}


	/// <summary>Registers a command; a command of the provider with the same key is replaced.</summary>
	/// <param name="providerKey">Provider key.</param>
	/// <param name="command">Command.</param>
	/// <exception cref="ArgumentException">Thrown when the provider key or the key of the command is empty.</exception>
	public static void Register(string providerKey, ISqlRowCommand command)
	{
		ArgumentException.ThrowIfNullOrEmpty(providerKey);
		ArgumentNullException.ThrowIfNull(command);
		if(string.IsNullOrEmpty(command.Key)) { throw new ArgumentException("The command key must not be empty.", nameof(command)); }

		lock(_Lock)
		{
			if(!_ByProvider.TryGetValue(providerKey, out List<ISqlRowCommand>? list)) { _ByProvider[providerKey] = list = []; }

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
			if(!_ByProvider.TryGetValue(providerKey, out List<ISqlRowCommand>? list)) { return false; }
			return (list.RemoveAll(m => string.Equals(m.Key, key, StringComparison.OrdinalIgnoreCase)) > 0);
		}
	}


	/// <summary>Discovers and registers the commands of an assembly.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns the registered commands.</returns>
	/// <remarks>See <see cref="Discover(IEnumerable{Type})"/>.</remarks>
	public static IReadOnlyList<ISqlRowCommand> Discover(Assembly assembly)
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
	/// <remarks>Registered are the non-abstract types with <see cref="SqlRowCommandAttribute"/> that implement
	///          <see cref="ISqlRowCommand"/> and have a parameterless constructor; they may be internal.</remarks>
	public static IReadOnlyList<ISqlRowCommand> Discover(IEnumerable<Type> types)
	{
		ArgumentNullException.ThrowIfNull(types);

		List<ISqlRowCommand> rval = [];
		foreach(Type i in types)
		{
			if(i.IsAbstract || (!typeof(ISqlRowCommand).IsAssignableFrom(i))) { continue; }
			if(i.GetCustomAttribute<SqlRowCommandAttribute>(false) is not SqlRowCommandAttribute a) { continue; }
			if(i.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) is null) { continue; }

			ISqlRowCommand command = (ISqlRowCommand) Activator.CreateInstance(i, true)!;
			Register(a.ProviderKey, command);
			rval.Add(command);
		}
		return rval;
	}
}
