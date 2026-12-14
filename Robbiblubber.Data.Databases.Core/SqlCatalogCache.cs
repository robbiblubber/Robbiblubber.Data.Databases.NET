namespace Robbiblubber.Data.Databases;



/// <summary>This class keeps the names of the objects of a catalog at hand for auto completion.</summary>
/// <remarks><para>The cache walks the containers of the catalog (servers, databases, schemas and folders) and collects their
///          objects: tables, views, materialized views, synonyms, sequences, types, functions, procedures and packages. It does
///          not descend into the objects; columns are loaded on demand with <see cref="GetColumnsAsync"/> and kept by the
///          catalog.</para>
///          <para>The catalog keeps loaded children until an item is invalidated, so walking it again is cheap. The cache compares
///          the child lists with those of its last walk and only builds its index again if one of them has changed, for
///          example after the explorer has refreshed a schema. <see cref="Invalidate"/> discards the index anyway.</para>
///          <para>Containers with the flag <see cref="CatalogItemFlag.ON_DEMAND"/> are only walked once their children have been
///          loaded. A qualified name that names such a container (<see cref="FindObjectAsync"/>, <see cref="GetObjectsAsync(ICatalogItem, CancellationToken)"/>)
///          loads its children, so its objects are known from then on.</para>
///          <para>The methods can be called from any thread.</para></remarks>
/// <example><code>
/// SqlCatalogCache cache = new(provider.Catalog);
/// _ = cache.LoadAsync();
///
/// ICatalogItem? table = await cache.FindObjectAsync(["main", "kunden"], SqlCatalogCache.IsTable);
/// </code></example>
public sealed class SqlCatalogCache
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kinds of containers.</summary>
	private static readonly CatalogKind[] _ContainerKinds = [CatalogKind.Server, CatalogKind.Database, CatalogKind.Schema, CatalogKind.Folder];

	/// <summary>Kinds of objects.</summary>
	private static readonly CatalogKind[] _ObjectKinds =
	[
		CatalogKind.Table, CatalogKind.View, CatalogKind.MaterializedView, CatalogKind.Synonym, CatalogKind.Sequence, CatalogKind.UserDefinedType,
		CatalogKind.Function, CatalogKind.Procedure, CatalogKind.Package
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the index.</summary>
	private readonly object _Lock = new();

	/// <summary>Child lists of the last walk, NULL if there is no index.</summary>
	private List<object>? _Lists = null;

	/// <summary>Objects.</summary>
	private IReadOnlyList<ICatalogItem> _Objects = [];

	/// <summary>Containers that are no folders.</summary>
	private IReadOnlyList<ICatalogItem> _Containers = [];

	/// <summary>Objects by name, ignoring the case.</summary>
	private Dictionary<string, List<ICatalogItem>> _ByName = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <exception cref="ArgumentNullException">Thrown when the catalog is NULL.</exception>
	public SqlCatalogCache(ICatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		Catalog = catalog;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if an item is of a kind or of a specific kind based on it.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns TRUE if the item is of the kind, otherwise returns FALSE.</returns>
	public static bool IsKind(ICatalogItem item, CatalogKind kind)
	{
		ArgumentNullException.ThrowIfNull(item);
		return ((item.Kind == kind) || (item.Kind.Base == kind));
	}


	/// <summary>Returns if an item is a table.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for tables, otherwise returns FALSE.</returns>
	public static bool IsTable(ICatalogItem item)
	{
		return IsKind(item, CatalogKind.Table);
	}


	/// <summary>Returns if an item is a view or a materialized view.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for views, otherwise returns FALSE.</returns>
	public static bool IsView(ICatalogItem item)
	{
		return (IsKind(item, CatalogKind.View) || IsKind(item, CatalogKind.MaterializedView));
	}


	/// <summary>Returns if an item has rows: a table, a view or a synonym.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for tables, views and synonyms, otherwise returns FALSE. Synonyms whose target is known to be no
	///          table or view (<see cref="ISynonymItem.TargetKind"/>), for example synonyms of packages, are no
	///          relations.</returns>
	public static bool IsRelation(ICatalogItem item)
	{
		if(IsKind(item, CatalogKind.Synonym) && (GetTargetKind(item) is CatalogKind target))
		{
			return (_IsKind(target, CatalogKind.Table) || _IsKind(target, CatalogKind.View) || _IsKind(target, CatalogKind.MaterializedView) ||
					_IsKind(target, CatalogKind.Synonym));
		}
		return (IsTable(item) || IsView(item) || IsKind(item, CatalogKind.Synonym) || (item is ITableItem));
	}


	/// <summary>Gets the kind of the target of a synonym.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the kind of the target, NULL if the item is no synonym (<see cref="ISynonymItem"/>) or the kind of its
	///          target is not known.</returns>
	public static CatalogKind? GetTargetKind(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return ((item is ISynonymItem synonym) ? synonym.TargetKind : null);
	}


	/// <summary>Returns if an item has a kind or is a synonym of an object of the kind.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns TRUE if the item or the target of the synonym has the kind or derives from it, otherwise returns
	///          FALSE.</returns>
	public static bool IsKindOrSynonym(ICatalogItem item, CatalogKind kind)
	{
		return (IsKind(item, kind) || ((GetTargetKind(item) is CatalogKind target) && _IsKind(target, kind)));
	}


	/// <summary>Returns if an item is a function.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for functions, otherwise returns FALSE.</returns>
	public static bool IsFunction(ICatalogItem item)
	{
		return IsKind(item, CatalogKind.Function);
	}


	/// <summary>Returns if an item is a procedure.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for procedures, otherwise returns FALSE.</returns>
	public static bool IsProcedure(ICatalogItem item)
	{
		return IsKind(item, CatalogKind.Procedure);
	}


	/// <summary>Gets the container of an item: its first ancestor that is no folder.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the container, NULL if the item has none.</returns>
	public static ICatalogItem? GetContainer(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		ICatalogItem? rval = item.Parent;
		while((rval is not null) && IsKind(rval, CatalogKind.Folder)) { rval = rval.Parent; }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a kind is a kind or derives from it.</summary>
	/// <param name="kind">Kind.</param>
	/// <param name="other">Other kind.</param>
	/// <returns>Returns TRUE if the kind is the other kind or derives from it, otherwise returns FALSE.</returns>
	private static bool _IsKind(CatalogKind kind, CatalogKind other)
	{
		return ((kind == other) || (kind.Base == other));
	}


	/// <summary>Returns if an item is of one of several kinds.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kinds">Kinds.</param>
	/// <returns>Returns TRUE if the item is of one of the kinds, otherwise returns FALSE.</returns>
	private static bool _IsAny(ICatalogItem item, CatalogKind[] kinds)
	{
		foreach(CatalogKind i in kinds)
		{
			if(IsKind(item, i)) { return true; }
		}
		return false;
	}


	/// <summary>Returns if an item lies within a container, directly or through other containers such as schemas.</summary>
	/// <param name="item">Item.</param>
	/// <param name="container">Container.</param>
	/// <returns>Returns TRUE if the container is one of the containers of the item, otherwise returns FALSE.</returns>
	private static bool _IsWithin(ICatalogItem item, ICatalogItem container)
	{
		for(ICatalogItem? i = GetContainer(item); i is not null; i = GetContainer(i))
		{
			if(ReferenceEquals(i, container)) { return true; }
		}
		return false;
	}


	/// <summary>Returns if the names of the containers of an item end with a qualifier.</summary>
	/// <param name="item">Item.</param>
	/// <param name="qualifier">Qualifier parts, outer first.</param>
	/// <param name="count">Number of parts of the qualifier that are compared.</param>
	/// <returns>Returns TRUE if the qualifier matches, otherwise returns FALSE.</returns>
	private static bool _MatchesQualifier(ICatalogItem item, IReadOnlyList<string> qualifier, int count)
	{
		ICatalogItem? container = GetContainer(item);

		for(int i = count - 1; i >= 0; i--)
		{
			if(container is null) { return false; }
			if(!(string.Equals(container.Name, qualifier[i], StringComparison.OrdinalIgnoreCase) ||
				 string.Equals(container.DisplayName, qualifier[i], StringComparison.OrdinalIgnoreCase)))
			{
				return false;
			}
			container = GetContainer(container);
		}
		return true;
	}


	/// <summary>Loads the children of a container that loads them on demand (<see cref="CatalogItemFlag.ON_DEMAND"/>).</summary>
	/// <param name="container">Container.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the children have been loaded now, FALSE if they had been loaded before, the container does not load
	///          on demand or the children cannot be loaded.</returns>
	private static async ValueTask<bool> _LoadOnDemandAsync(ICatalogItem container, CancellationToken cancellationToken)
	{
		if((!container.HasChildren) || (!container.Flags.HasFlag(CatalogItemFlag.ON_DEMAND)) || container.ChildrenLoaded) { return false; }

		try
		{
			await container.GetChildrenAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception) when (!cancellationToken.IsCancellationRequested) { return false; }
		return true;
	}


	/// <summary>Returns if two lists of child lists are the same instances.</summary>
	/// <param name="a">First list.</param>
	/// <param name="b">Second list.</param>
	/// <returns>Returns TRUE if the lists contain the same instances, otherwise returns FALSE.</returns>
	private static bool _SameLists(List<object> a, List<object>? b)
	{
		if((b is null) || (a.Count != b.Count)) { return false; }

		for(int i = 0; i < a.Count; i++)
		{
			if(!ReferenceEquals(a[i], b[i])) { return false; }
		}
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Walks the catalog and builds the index if the catalog has changed.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	private async ValueTask _UpdateAsync(CancellationToken cancellationToken)
	{
		List<object> lists = [];
		List<ICatalogItem> objects = [];
		List<ICatalogItem> containers = [];
		IReadOnlyList<ICatalogItem> items = Catalog.Items;
		Queue<ICatalogItem> queue = new(items);

		lists.Add(items);
		while(queue.TryDequeue(out ICatalogItem? item))
		{
			if(_IsAny(item, _ContainerKinds))
			{
				if(!IsKind(item, CatalogKind.Folder)) { containers.Add(item); }
				if((!item.HasChildren) || (item.Flags.HasFlag(CatalogItemFlag.ON_DEMAND) && (!item.ChildrenLoaded))) { continue; }

				IReadOnlyList<ICatalogItem> children;
				try
				{
					children = await item.GetChildrenAsync(cancellationToken).ConfigureAwait(false);
				}
				catch(Exception) when (!cancellationToken.IsCancellationRequested) { continue; }

				lists.Add(children);
				foreach(ICatalogItem i in children) { queue.Enqueue(i); }
			}
			else if(_IsAny(item, _ObjectKinds) || (item is ITableItem)) { objects.Add(item); }
		}

		lock(_Lock)
		{
			if(_SameLists(lists, _Lists)) { return; }
		}

		Dictionary<string, List<ICatalogItem>> byName = new(StringComparer.OrdinalIgnoreCase);
		foreach(ICatalogItem i in objects)
		{
			if(!byName.TryGetValue(i.Name, out List<ICatalogItem>? list)) { byName.Add(i.Name, list = []); }
			list.Add(i);
		}

		lock(_Lock)
		{
			_Lists = lists;
			_Objects = objects;
			_Containers = containers;
			_ByName = byName;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get;
	}


	/// <summary>Gets if the index has been built.</summary>
	public bool IsLoaded
	{
		get
		{
			lock(_Lock)
			{
				return (_Lists is not null);
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the names of the objects, for example in the background after connecting.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the names have been loaded.</returns>
	public async Task LoadAsync(CancellationToken cancellationToken = default)
	{
		await _UpdateAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the objects of the catalog.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns tables, views, synonyms, sequences, types, functions, procedures and packages.</returns>
	public async ValueTask<IReadOnlyList<ICatalogItem>> GetObjectsAsync(CancellationToken cancellationToken = default)
	{
		await _UpdateAsync(cancellationToken).ConfigureAwait(false);

		lock(_Lock)
		{
			return _Objects;
		}
	}


	/// <summary>Gets the containers of the catalog that are no folders.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns servers, databases and schemas.</returns>
	public async ValueTask<IReadOnlyList<ICatalogItem>> GetContainersAsync(CancellationToken cancellationToken = default)
	{
		await _UpdateAsync(cancellationToken).ConfigureAwait(false);

		lock(_Lock)
		{
			return _Containers;
		}
	}


	/// <summary>Finds an object by its name.</summary>
	/// <param name="parts">Parts of the name, unquoted, for example schema and table name; the last part is the object
	///                     name.</param>
	/// <param name="filter">Filter, for example <see cref="IsRelation"/>; NULL for all objects.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the object, NULL if there is none. Names are compared ignoring the case; an exact match of the object name
	///          is preferred.</returns>
	/// <remarks>If the qualifier names a container that loads its children on demand, they are loaded.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the parts are NULL.</exception>
	public async ValueTask<ICatalogItem?> FindObjectAsync(IReadOnlyList<string> parts, Func<ICatalogItem, bool>? filter = null,
														  CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(parts);
		if(parts.Count == 0) { return null; }

		await _UpdateAsync(cancellationToken).ConfigureAwait(false);
		if((parts.Count > 1) && (await FindContainerAsync(parts.Take(parts.Count - 1).ToList(), cancellationToken).ConfigureAwait(false) is ICatalogItem container) &&
		   await _LoadOnDemandAsync(container, cancellationToken).ConfigureAwait(false))
		{
			await _UpdateAsync(cancellationToken).ConfigureAwait(false);
		}

		List<ICatalogItem>? candidates;
		lock(_Lock)
		{
			if(!_ByName.TryGetValue(parts[^1], out candidates)) { return null; }
		}

		ICatalogItem? rval = null;
		foreach(ICatalogItem i in candidates)
		{
			if(((filter is not null) && (!filter(i))) || (!_MatchesQualifier(i, parts, parts.Count - 1))) { continue; }
			if(string.Equals(i.Name, parts[^1], StringComparison.Ordinal)) { return i; }

			rval ??= i;
		}
		return rval;
	}


	/// <summary>Finds a container by its name.</summary>
	/// <param name="parts">Parts of the name, unquoted, for example database and schema name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the container, NULL if there is none. Containers are found by their name or display name.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the parts are NULL.</exception>
	public async ValueTask<ICatalogItem?> FindContainerAsync(IReadOnlyList<string> parts, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(parts);
		if(parts.Count == 0) { return null; }

		foreach(ICatalogItem i in await GetContainersAsync(cancellationToken).ConfigureAwait(false))
		{
			if(!(string.Equals(i.Name, parts[^1], StringComparison.OrdinalIgnoreCase) ||
				 string.Equals(i.DisplayName, parts[^1], StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}
			if(_MatchesQualifier(i, parts, parts.Count - 1)) { return i; }
		}
		return null;
	}


	/// <summary>Gets the objects of a container.</summary>
	/// <param name="container">Container.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects whose container is the given one.</returns>
	/// <remarks>If the container loads its children on demand, they are loaded.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the container is NULL.</exception>
	public async ValueTask<IReadOnlyList<ICatalogItem>> GetObjectsAsync(ICatalogItem container, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(container);

		await _LoadOnDemandAsync(container, cancellationToken).ConfigureAwait(false);
		return (await GetObjectsAsync(cancellationToken).ConfigureAwait(false)).Where(m => ReferenceEquals(GetContainer(m), container)).ToList();
	}


	/// <summary>Gets the objects that lie within a container, directly or through other containers.</summary>
	/// <param name="container">Container, for example a database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects of the container and of the containers below it, for example of all schemas of a database
	///          that have been walked; in the order of the walk.</returns>
	/// <remarks>If the container loads its children on demand, they are loaded. Unlike
	///          <see cref="GetObjectsAsync(ICatalogItem, CancellationToken)"/> this method also finds the objects of databases whose
	///          objects belong to schemas, for example on SQL Server.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the container is NULL.</exception>
	public async ValueTask<IReadOnlyList<ICatalogItem>> GetObjectsWithinAsync(ICatalogItem container, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(container);

		await _LoadOnDemandAsync(container, cancellationToken).ConfigureAwait(false);
		return (await GetObjectsAsync(cancellationToken).ConfigureAwait(false)).Where(m => _IsWithin(m, container)).ToList();
	}


	/// <summary>Finds an object by its name within a container, directly or through other containers.</summary>
	/// <param name="container">Container, for example a database.</param>
	/// <param name="name">Name of the object, unquoted.</param>
	/// <param name="filter">Filter, for example <see cref="IsRelation"/>; NULL for all objects.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the object, NULL if there is none. Names are compared ignoring the case; an exact match is preferred,
	///          then the order of the walk (on SQL Server the default schema first).</returns>
	/// <remarks>If the container loads its children on demand, they are loaded.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the container or the name is NULL.</exception>
	public async ValueTask<ICatalogItem?> FindObjectWithinAsync(ICatalogItem container, string name, Func<ICatalogItem, bool>? filter = null,
																CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(container);
		ArgumentNullException.ThrowIfNull(name);

		await _LoadOnDemandAsync(container, cancellationToken).ConfigureAwait(false);
		await _UpdateAsync(cancellationToken).ConfigureAwait(false);

		List<ICatalogItem>? candidates;
		lock(_Lock)
		{
			if(!_ByName.TryGetValue(name, out candidates)) { return null; }
		}

		ICatalogItem? rval = null;
		foreach(ICatalogItem i in candidates)
		{
			if(((filter is not null) && (!filter(i))) || (!_IsWithin(i, container))) { continue; }
			if(string.Equals(i.Name, name, StringComparison.Ordinal)) { return i; }

			rval ??= i;
		}
		return rval;
	}


	/// <summary>Gets the columns of a table or view.</summary>
	/// <param name="item">Table or view.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns, empty if the item has no columns or they cannot be loaded.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the item is NULL.</exception>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is not ITableItem table) { return []; }

		try
		{
			return await table.GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception) when (!cancellationToken.IsCancellationRequested) { return []; }
	}


	/// <summary>Gets the columns of a table or view if they have been loaded, and starts loading them otherwise.</summary>
	/// <param name="item">Table or view.</param>
	/// <returns>Returns the columns, NULL if they are being loaded or the item has no columns.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the item is NULL.</exception>
	public IReadOnlyList<IColumnItem>? TryGetColumns(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is not ITableItem table) { return null; }

		try
		{
			ValueTask<IReadOnlyList<IColumnItem>> rval = table.GetColumnsAsync();
			if(rval.IsCompletedSuccessfully) { return rval.Result; }

			rval.AsTask().ContinueWith(m => m.Exception, TaskContinuationOptions.OnlyOnFaulted);
		}
		catch(Exception) {}
		return null;
	}


	/// <summary>Gets the target of a synonym, following synonyms of synonyms.</summary>
	/// <param name="item">Item.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item itself if it is no synonym (<see cref="ISynonymItem"/>), otherwise the target; NULL if the target
	///          cannot be found.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the item is NULL.</exception>
	public static async ValueTask<ICatalogItem?> ResolveAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);

		ICatalogItem? rval = item;
		for(int i = 0; (i < 8) && (rval is ISynonymItem synonym); i++)
		{
			try
			{
				rval = await synonym.GetTargetAsync(cancellationToken).ConfigureAwait(false);
			}
			catch(Exception) when (!cancellationToken.IsCancellationRequested) { return null; }
		}
		return rval;
	}


	/// <summary>Gets the members of a package: its functions and procedures.</summary>
	/// <param name="package">Package, or a synonym of a package.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the members, empty if they cannot be loaded.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the package is NULL.</exception>
	public async ValueTask<IReadOnlyList<ICatalogItem>> GetMembersAsync(ICatalogItem package, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(package);
		if(package is ISynonymItem)
		{
			if(await ResolveAsync(package, cancellationToken).ConfigureAwait(false) is not ICatalogItem target) { return []; }
			package = target;
		}
		if(!package.HasChildren) { return []; }

		try
		{
			List<ICatalogItem> rval = [];
			Queue<ICatalogItem> queue = new(await package.GetChildrenAsync(cancellationToken).ConfigureAwait(false));

			while(queue.TryDequeue(out ICatalogItem? i))
			{
				if(IsFunction(i) || IsProcedure(i)) { rval.Add(i); }
				else if(IsKind(i, CatalogKind.Folder) && i.HasChildren)
				{
					foreach(ICatalogItem j in await i.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { queue.Enqueue(j); }
				}
			}
			return rval;
		}
		catch(Exception) when (!cancellationToken.IsCancellationRequested) { return []; }
	}


	/// <summary>Discards the index; it is built again on the next request.</summary>
	public void Invalidate()
	{
		lock(_Lock)
		{
			_Lists = null;
		}
	}
}
