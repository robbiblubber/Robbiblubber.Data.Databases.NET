namespace Robbiblubber.Data.Databases;



/// <summary>This class provides a base implementation for catalog items.</summary>
/// <remarks><para>The base class implements loading and caching: children, definition and properties are loaded on first access
///          and cached until <see cref="Invalidate"/> is called. Loads run on the thread pool, never on the calling thread, so a
///          user interface is not blocked. Concurrent calls share one load, cancelling a call does not cancel the load for other
///          callers, and a failed load is not cached.</para>
///          <para>A concrete item overrides <see cref="_LoadChildrenAsync"/> and, where applicable,
///          <see cref="_LoadDefinitionAsync"/>, <see cref="_LoadPropertiesAsync"/> and <see cref="_CreateActions"/>. The load
///          methods read the database with <see cref="CatalogBase.UseConnectionAsync{T}"/>.</para></remarks>
public abstract class CatalogItemBase: ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock object.</summary>
	private readonly object _Lock = new();

	/// <summary>Children load, NULL if the children have not been requested.</summary>
	private Task<IReadOnlyList<ICatalogItem>>? _Children = null;

	/// <summary>Definition load, NULL if the definition has not been requested.</summary>
	private Task<string?>? _Definition = null;

	/// <summary>Properties load, NULL if the properties have not been requested.</summary>
	private Task<IReadOnlyList<CatalogProperty>>? _Properties = null;

	/// <summary>Actions, NULL if they have not been created.</summary>
	private IReadOnlyList<ICatalogAction>? _Actions = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item, NULL for a root item.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="hasChildren">Determines if the item can have children.</param>
	/// <param name="flags">Flags.</param>
	/// <exception cref="ArgumentNullException">Thrown when the catalog or the name is NULL.</exception>
	protected CatalogItemBase(CatalogBase catalog, ICatalogItem? parent, string name, CatalogKind kind, bool hasChildren,
							  CatalogItemFlag flags = CatalogItemFlag.NONE)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(name);

		Catalog = catalog;
		Parent = parent;
		Name = name;
		Kind = kind;
		HasChildren = hasChildren;
		Flags = flags;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a cached result or starts a load.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="cache">Cache field.</param>
	/// <param name="load">Load function.</param>
	/// <param name="cancellationToken">Cancellation token of the caller.</param>
	/// <returns>Returns the result.</returns>
	private ValueTask<T> _GetAsync<T>(ref Task<T>? cache, Func<CancellationToken, Task<T>> load, CancellationToken cancellationToken)
	{
		Task<T> rval;

		lock(_Lock)
		{
			if((cache is null) || cache.IsFaulted || cache.IsCanceled)
			{
				CancellationToken token = Catalog._DisposalToken;
				cache = Task.Run(() => load(token), token);
			}
			rval = cache;
		}

		if(rval.IsCompletedSuccessfully) { return new ValueTask<T>(rval.Result); }
		return new ValueTask<T>(rval.WaitAsync(cancellationToken));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the children.</summary>
	/// <remarks>Only called if <see cref="HasChildren"/> is TRUE. The default implementation returns an empty list.</remarks>
	/// <param name="cancellationToken">Cancellation token; it is cancelled when the catalog is disposed.</param>
	/// <returns>Returns the children in display order.</returns>
	protected virtual Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>([]);
	}


	/// <summary>Loads the definition (DDL).</summary>
	/// <remarks>The default implementation returns NULL.</remarks>
	/// <param name="cancellationToken">Cancellation token; it is cancelled when the catalog is disposed.</param>
	/// <returns>Returns the definition, NULL if the item has none.</returns>
	protected virtual Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<string?>(null);
	}


	/// <summary>Loads the properties.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	/// <param name="cancellationToken">Cancellation token; it is cancelled when the catalog is disposed.</param>
	/// <returns>Returns the properties in display order.</returns>
	protected virtual Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<CatalogProperty>>([]);
	}


	/// <summary>Creates the actions.</summary>
	/// <remarks>Called once, when <see cref="Actions"/> is accessed for the first time. The default implementation returns an
	///          empty list.</remarks>
	/// <returns>Returns the actions in display order.</returns>
	protected virtual IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return [];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog the item belongs to.</summary>
	public CatalogBase Catalog
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogItem                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	ICatalog ICatalogItem.Catalog
	{
		get { return Catalog; }
	}


	/// <inheritdoc/>
	public virtual string Name
	{
		get;
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns <see cref="Name"/>.</remarks>
	public virtual string DisplayName
	{
		get { return Name; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation joins the qualified name of the parent and the name with a dot; folders return the
	///          qualified name of their parent. Implementations override it for items that are not part of qualified names (for
	///          example a server) and to quote names where necessary.</remarks>
	public virtual string QualifiedName
	{
		get
		{
			string parent = (Parent?.QualifiedName ?? string.Empty);

			if(Kind == CatalogKind.Folder) { return parent; }
			if(parent.Length == 0) { return Name; }
			return parent + "." + Name;
		}
	}


	/// <inheritdoc/>
	public CatalogKind Kind
	{
		get;
	}


	/// <inheritdoc/>
	public CatalogItemFlag Flags
	{
		get;
	}


	/// <inheritdoc/>
	public ICatalogItem? Parent
	{
		get;
	}


	/// <inheritdoc/>
	public bool HasChildren
	{
		get;
	}


	/// <inheritdoc/>
	public bool ChildrenLoaded
	{
		get
		{
			lock(_Lock)
			{
				return (_Children?.IsCompletedSuccessfully ?? false);
			}
		}
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns NULL.</remarks>
	public virtual string? Query
	{
		get { return null; }
	}


	/// <inheritdoc/>
	public IReadOnlyList<ICatalogAction> Actions
	{
		get
		{
			lock(_Lock)
			{
				return (_Actions ??= _CreateActions());
			}
		}
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<ICatalogItem>> GetChildrenAsync(CancellationToken cancellationToken = default)
	{
		if(!HasChildren) { return new ValueTask<IReadOnlyList<ICatalogItem>>(Array.Empty<ICatalogItem>()); }
		return _GetAsync(ref _Children, _LoadChildrenAsync, cancellationToken);
	}


	/// <inheritdoc/>
	public ValueTask<string?> GetDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return _GetAsync(ref _Definition, _LoadDefinitionAsync, cancellationToken);
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<CatalogProperty>> GetPropertiesAsync(CancellationToken cancellationToken = default)
	{
		return _GetAsync(ref _Properties, _LoadPropertiesAsync, cancellationToken);
	}


	/// <inheritdoc/>
	public virtual void Invalidate()
	{
		lock(_Lock)
		{
			_Children = null;
			_Definition = null;
			_Properties = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
