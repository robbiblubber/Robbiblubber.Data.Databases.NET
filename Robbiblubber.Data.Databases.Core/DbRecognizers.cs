namespace Robbiblubber.Data.Databases;

using System.Reflection;

using Robbiblubber.Spellbook;



/// <summary>This class knows the available recognizers (<see cref="IDbRecognizer"/>) and asks them about a connection.</summary>
/// <remarks><para>Recognizers are registered explicitly with <see cref="Register(IDbRecognizer)"/> or by discovery; discovery
///          registers classes with <see cref="DbRecognizerAttribute"/>. <see cref="DbProviders.Discover(IEnumerable{Type})"/>
///          discovers the recognizers of the same types, so plug-in assemblies need no extra call. Registering a recognizer
///          type a second time replaces the earlier instance.</para>
///          <para>All members are thread-safe.</para></remarks>
public static class DbRecognizers
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock object.</summary>
	private static readonly object _Lock = new();

	/// <summary>Recognizers by type.</summary>
	private static readonly Dictionary<Type, IDbRecognizer> _ByType = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the registered recognizers.</summary>
	public static IReadOnlyList<IDbRecognizer> All
	{
		get
		{
			lock(_Lock)
			{
				return _ByType.Values.ToArray();
			}
		}
	}


	/// <summary>Gets the keys of the providers that recognizers are registered for, ordered and without duplicates.</summary>
	public static IReadOnlyList<string> ProviderKeys
	{
		get
		{
			return All.Select(m => m.ProviderKey).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers a recognizer.</summary>
	/// <param name="recognizer">Recognizer.</param>
	/// <exception cref="ArgumentNullException">Thrown when the recognizer is NULL.</exception>
	public static void Register(IDbRecognizer recognizer)
	{
		ArgumentNullException.ThrowIfNull(recognizer);

		lock(_Lock)
		{
			_ByType[recognizer.GetType()] = recognizer;
		}
	}


	/// <summary>Removes a recognizer.</summary>
	/// <param name="recognizer">Recognizer.</param>
	/// <returns>Returns TRUE if the recognizer has been removed, FALSE if it was not registered.</returns>
	public static bool Unregister(IDbRecognizer recognizer)
	{
		ArgumentNullException.ThrowIfNull(recognizer);

		lock(_Lock)
		{
			return (_ByType.TryGetValue(recognizer.GetType(), out IDbRecognizer? r) && ReferenceEquals(r, recognizer) && _ByType.Remove(recognizer.GetType()));
		}
	}


	/// <summary>Registers all recognizers of an assembly.</summary>
	/// <remarks>Types that cannot be loaded are skipped.</remarks>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns the registered recognizers.</returns>
	public static IReadOnlyList<IDbRecognizer> Discover(Assembly assembly)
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


	/// <summary>Registers all recognizers from a list of types.</summary>
	/// <remarks>Types that do not implement <see cref="IDbRecognizer"/>, are abstract, have no <see cref="DbRecognizerAttribute"/>
	///          or no public parameterless constructor are skipped.</remarks>
	/// <param name="types">Types.</param>
	/// <returns>Returns the registered recognizers.</returns>
	public static IReadOnlyList<IDbRecognizer> Discover(IEnumerable<Type> types)
	{
		ArgumentNullException.ThrowIfNull(types);

		List<IDbRecognizer> rval = [];

		foreach(Type i in types)
		{
			if(i.IsAbstract || (!typeof(IDbRecognizer).IsAssignableFrom(i))) { continue; }
			if(i.GetCustomAttribute<DbRecognizerAttribute>(false) is null) { continue; }
			if(i.GetConstructor(Type.EmptyTypes) is null) { continue; }

			IDbRecognizer r = (IDbRecognizer) Activator.CreateInstance(i)!;
			Register(r);
			rval.Add(r);
		}
		return rval;
	}


	/// <summary>Asks all recognizers whose provider is registered and available about a connection.</summary>
	/// <remarks>Recognizers are asked one after the other on the same connection. A recognizer that throws is skipped.</remarks>
	/// <param name="context">Context.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the recognitions, the highest confidence first; an empty list if no recognizer has recognized the
	///          database.</returns>
	public static async Task<IReadOnlyList<DbRecognition>> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		List<DbRecognition> rval = [];

		foreach(IDbRecognizer i in All)
		{
			if(DbProviders.Find(i.ProviderKey) is not { IsAvailable: true }) { continue; }

			try
			{
				DbRecognition? r = await i.RecognizeAsync(context, cancellationToken).ConfigureAwait(false);
				if((r is not null) && (r.Confidence > 0)) { rval.Add(r); }
			}
			catch(OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
			catch(Exception ex) { ErrorLog.Write(ex, "recognizer " + i.GetType().FullName); }
		}

		return rval.OrderByDescending(m => m.Confidence).ToArray();
	}
}
