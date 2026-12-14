namespace Robbiblubber.Data.Databases;



/// <summary>This class registers client commands that every interpreter offers in addition to its own, for example the commands
///          of plug-ins.</summary>
/// <remarks><para>A command is registered as a factory that creates it for the client command prefix of a language. An
///          interpreter creates its commands once, when <see cref="SqlInterpreter.ClientCommands"/> is accessed first; commands registered later
///          are offered by interpreters created later. A registered command whose name is already used by the interpreter or by
///          a command registered before is ignored, as is a factory that throws.</para>
///          <para>All members are thread-safe.</para></remarks>
/// <example><code>
/// using IDisposable registration = SqlClientCommands.Register(prefix => new GuidCommand(prefix));
/// </code></example>
public static class SqlClientCommands
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock object.</summary>
	private static readonly object _Lock = new();

	/// <summary>Registered factories, in the order of registration.</summary>
	private static readonly List<_Registration> _Registrations = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers a client command.</summary>
	/// <param name="factory">Factory that creates the command for a client command prefix.</param>
	/// <returns>Returns an object that removes the registration when it is disposed.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the factory is NULL.</exception>
	public static IDisposable Register(Func<string, ISqlClientCommand> factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_Registration rval = new(factory);
		lock(_Lock) { _Registrations.Add(rval); }
		return rval;
	}


	/// <summary>Creates the registered client commands for a client command prefix.</summary>
	/// <param name="prefix">Client command prefix.</param>
	/// <param name="existing">Commands the interpreter has already; registered commands with the same names are left out.</param>
	/// <returns>Returns the commands.</returns>
	public static IReadOnlyList<ISqlClientCommand> Create(string prefix, IEnumerable<ISqlClientCommand>? existing = null)
	{
		ArgumentNullException.ThrowIfNull(prefix);

		_Registration[] registrations;
		lock(_Lock) { registrations = _Registrations.ToArray(); }

		HashSet<string> names = new((existing ?? []).Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
		List<ISqlClientCommand> rval = [];
		foreach(_Registration i in registrations)
		{
			ISqlClientCommand? cmd;
			try
			{
				cmd = i.Factory(prefix);
			}
			catch(Exception) { continue; }

			if((cmd is null) || string.IsNullOrWhiteSpace(cmd.Name) || (!names.Add(cmd.Name))) { continue; }
			rval.Add(cmd);
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Registration                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents a registration.</summary>
	/// <param name="factory">Factory.</param>
	private sealed class _Registration(Func<string, ISqlClientCommand> factory): IDisposable
	{
		/// <summary>Gets the factory.</summary>
		public Func<string, ISqlClientCommand> Factory
		{
			get;
		} = factory;


		/// <summary>Removes the registration.</summary>
		public void Dispose()
		{
			lock(_Lock) { _Registrations.Remove(this); }
		}
	}
}
