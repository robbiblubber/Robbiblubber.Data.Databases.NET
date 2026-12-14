namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class finds the implementations of <see cref="IPostgreSqlSignIn"/>.</summary>
/// <remarks><para>When a way of signing in is needed for the first time, the loaded assemblies whose names start with
///          <c>Robbiblubber.Data.Databases.PostgreSql.</c> are searched, and the add-on assemblies of <see cref="AddOns"/> are
///          loaded from the directory of this assembly (the application directory or its provider package) into its load
///          context if they are there. The client and the shell load them at startup anyway. Implementations can also be registered with <see cref="Register"/>, which takes precedence.</para></remarks>
public static class PostgreSqlSignIns
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefix of the names of the assemblies that are searched.</summary>
	private const string _PREFIX = "Robbiblubber.Data.Databases.PostgreSql.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registered implementations.</summary>
	private static readonly ConcurrentDictionary<PostgreSqlAuthentication, IPostgreSqlSignIn> _Registered = new();

	/// <summary>Discovered implementations, NULL before the first search.</summary>
	private static volatile IReadOnlyDictionary<PostgreSqlAuthentication, IPostgreSqlSignIn>? _Discovered = null;

	/// <summary>Lock of the search.</summary>
	private static readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the add-on assemblies for the ways of signing in.</summary>
	public static readonly IReadOnlyDictionary<PostgreSqlAuthentication, string> AddOns = new Dictionary<PostgreSqlAuthentication, string>
	{
		[PostgreSqlAuthentication.ENTRA_ID] = "Robbiblubber.Data.Databases.PostgreSql.Azure",
		[PostgreSqlAuthentication.AWS_IAM] = "Robbiblubber.Data.Databases.PostgreSql.Aws"
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Searches the implementations.</summary>
	/// <returns>Returns the implementations by their ways of signing in.</returns>
	private static IReadOnlyDictionary<PostgreSqlAuthentication, IPostgreSqlSignIn> _Discover()
	{
		Assembly own = typeof(PostgreSqlSignIns).Assembly;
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
			catch(Exception ex) { ErrorLog.Write(ex, "PostgreSQL sign-ins: loading " + file); }
		}

		Dictionary<PostgreSqlAuthentication, IPostgreSqlSignIn> rval = new();
		foreach(Assembly i in AppDomain.CurrentDomain.GetAssemblies().Where(m => (m.GetName().Name ?? string.Empty).StartsWith(_PREFIX, StringComparison.Ordinal)))
		{
			Type[] types;
			try { types = i.GetTypes(); }
			catch(ReflectionTypeLoadException ex)
			{
				ErrorLog.Write(ex, "PostgreSQL sign-ins: types of " + i.GetName().Name);
				types = ex.Types.OfType<Type>().ToArray();
			}

			foreach(Type j in types.Where(m => m.IsClass && (!m.IsAbstract) && typeof(IPostgreSqlSignIn).IsAssignableFrom(m) && (m.GetConstructor(Type.EmptyTypes) is not null)))
			{
				try
				{
					IPostgreSqlSignIn signIn = (IPostgreSqlSignIn) Activator.CreateInstance(j)!;
					rval.TryAdd(signIn.Authentication, signIn);
				}
				catch(Exception ex) { ErrorLog.Write(ex, "PostgreSQL sign-ins: creating " + j.FullName); }
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers an implementation; it replaces other implementations of its way of signing in.</summary>
	/// <param name="signIn">Implementation.</param>
	public static void Register(IPostgreSqlSignIn signIn)
	{
		ArgumentNullException.ThrowIfNull(signIn);
		_Registered[signIn.Authentication] = signIn;
	}


	/// <summary>Removes the registered implementation of a way of signing in.</summary>
	/// <param name="authentication">Way of signing in.</param>
	public static void Unregister(PostgreSqlAuthentication authentication)
	{
		_Registered.TryRemove(authentication, out _);
	}


	/// <summary>Finds the implementation of a way of signing in.</summary>
	/// <param name="authentication">Way of signing in.</param>
	/// <returns>Returns the implementation, NULL if there is none.</returns>
	public static IPostgreSqlSignIn? Find(PostgreSqlAuthentication authentication)
	{
		if(_Registered.TryGetValue(authentication, out IPostgreSqlSignIn? rval)) { return rval; }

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
	public static IPostgreSqlSignIn Get(PostgreSqlAuthentication authentication)
	{
		return (Find(authentication) ?? throw new NotSupportedException("postgresql:signin.error.addon".LookUp("Signing in with $name needs the add-on $addon, which is not installed.",
																												  ("name", ("postgresql:setting.authentication." + authentication.ToString().ToLowerInvariant()).LookUp(authentication.ToString())),
																												  ("addon", AddOns.GetValueOrDefault(authentication, _PREFIX + "…")))));
	}
}
