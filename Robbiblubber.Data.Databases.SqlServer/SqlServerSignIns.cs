namespace Robbiblubber.Data.Databases.SqlServer;

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class finds the implementations of <see cref="ISqlServerSignIn"/>.</summary>
/// <remarks><para>When a way of signing in is needed for the first time, the loaded assemblies whose names start with
///          <c>Robbiblubber.Data.Databases.SqlServer.</c> are searched, and the add-on assemblies of <see cref="AddOns"/> are
///          loaded from the directory of this assembly (the application directory or its provider package) into its load
///          context if they are there. The client and the shell load them at startup anyway. Implementations can also be registered with <see cref="Register"/>, which takes precedence.</para></remarks>
public static class SqlServerSignIns
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefix of the names of the assemblies that are searched.</summary>
	private const string _PREFIX = "Robbiblubber.Data.Databases.SqlServer.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registered implementations.</summary>
	private static readonly ConcurrentDictionary<SqlServerAuthentication, ISqlServerSignIn> _Registered = new();

	/// <summary>Discovered implementations, NULL before the first search.</summary>
	private static volatile IReadOnlyDictionary<SqlServerAuthentication, ISqlServerSignIn>? _Discovered = null;

	/// <summary>Lock of the search.</summary>
	private static readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the add-on assemblies for the ways of signing in.</summary>
	public static readonly IReadOnlyDictionary<SqlServerAuthentication, string> AddOns = new Dictionary<SqlServerAuthentication, string>
	{
		[SqlServerAuthentication.ENTRA_ID] = "Robbiblubber.Data.Databases.SqlServer.Azure"
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Searches the implementations.</summary>
	/// <returns>Returns the implementations by their ways of signing in.</returns>
	private static IReadOnlyDictionary<SqlServerAuthentication, ISqlServerSignIn> _Discover()
	{
		Assembly own = typeof(SqlServerSignIns).Assembly;
		AssemblyLoadContext? context = AssemblyLoadContext.GetLoadContext(own);
		string dir = (string.IsNullOrEmpty(own.Location) ? AppContext.BaseDirectory : (Path.GetDirectoryName(own.Location) ?? AppContext.BaseDirectory));
		foreach(string i in AddOns.Values)
		{
			if(AppDomain.CurrentDomain.GetAssemblies().Any(m => m.GetName().Name == i)) { continue; }

			string file = Path.Combine(dir, i + ".dll");
			try
			{
				if(!File.Exists(file)) { continue; }
				if((context is null) || (context == AssemblyLoadContext.Default)) { Assembly.LoadFrom(file); }
				else { context.LoadFromAssemblyPath(file); }
			}
			catch(Exception ex) { ErrorLog.Write(ex, "SQL Server sign-ins: loading " + file); }
		}

		Dictionary<SqlServerAuthentication, ISqlServerSignIn> rval = new();
		foreach(Assembly i in AppDomain.CurrentDomain.GetAssemblies().Where(m => (m.GetName().Name ?? string.Empty).StartsWith(_PREFIX, StringComparison.Ordinal)))
		{
			Type[] types;
			try { types = i.GetTypes(); }
			catch(ReflectionTypeLoadException ex)
			{
				ErrorLog.Write(ex, "SQL Server sign-ins: types of " + i.GetName().Name);
				types = ex.Types.OfType<Type>().ToArray();
			}

			foreach(Type j in types.Where(m => m.IsClass && (!m.IsAbstract) && typeof(ISqlServerSignIn).IsAssignableFrom(m) && (m.GetConstructor(Type.EmptyTypes) is not null)))
			{
				try
				{
					ISqlServerSignIn signIn = (ISqlServerSignIn) Activator.CreateInstance(j)!;
					rval.TryAdd(signIn.Authentication, signIn);
				}
				catch(Exception ex) { ErrorLog.Write(ex, "SQL Server sign-ins: creating " + j.FullName); }
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers an implementation; it replaces other implementations of its way of signing in.</summary>
	/// <param name="signIn">Implementation.</param>
	public static void Register(ISqlServerSignIn signIn)
	{
		ArgumentNullException.ThrowIfNull(signIn);
		_Registered[signIn.Authentication] = signIn;
	}


	/// <summary>Removes the registered implementation of a way of signing in.</summary>
	/// <param name="authentication">Way of signing in.</param>
	public static void Unregister(SqlServerAuthentication authentication)
	{
		_Registered.TryRemove(authentication, out _);
	}


	/// <summary>Finds the implementation of a way of signing in.</summary>
	/// <param name="authentication">Way of signing in.</param>
	/// <returns>Returns the implementation, NULL if there is none.</returns>
	public static ISqlServerSignIn? Find(SqlServerAuthentication authentication)
	{
		if(_Registered.TryGetValue(authentication, out ISqlServerSignIn? rval)) { return rval; }

		if(_Discovered is null)
		{
			lock(_Lock) { _Discovered ??= _Discover(); }
		}
		return (_Discovered.TryGetValue(authentication, out rval) ? rval : null);
	}


	/// <summary>Gets the implementation of a way of signing in.</summary>
	/// <param name="authentication">Way of signing in.</param>
	/// <returns>Returns the implementation.</returns>
	/// <exception cref="NotSupportedException">Thrown when there is no implementation; the message names the missing add-on.</exception>
	public static ISqlServerSignIn Get(SqlServerAuthentication authentication)
	{
		return (Find(authentication) ?? throw new NotSupportedException("sqlserver:signin.error.addon".LookUp("Signing in with $name needs the add-on $addon, which is not installed.",
																												  ("name", ("sqlserver:setting.authentication." + authentication.ToString().ToLowerInvariant()).LookUp(authentication.ToString())),
																												  ("addon", AddOns.GetValueOrDefault(authentication, _PREFIX + "…")))));
	}
}
