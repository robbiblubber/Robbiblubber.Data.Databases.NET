namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class implements a catalog item for tests whose children are created by a function.</summary>
/// <remarks>The function is called on every load, so invalidated items get new child instances. A load can be held back with
///          <see cref="Gate"/> and made to fail with <see cref="Fail"/>.</remarks>
public sealed class TestCatalogItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Function that creates the children, NULL if the item has none.</summary>
	private readonly Func<TestCatalogItem, IReadOnlyList<ICatalogItem>>? _Children;

	/// <summary>Number of loads.</summary>
	private int _LoadCount = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item, NULL for a root item.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="children">Function that creates the children, NULL if the item has none.</param>
	/// <param name="flags">Flags.</param>
	public TestCatalogItem(CatalogBase catalog, ICatalogItem? parent, string name, CatalogKind kind,
						   Func<TestCatalogItem, IReadOnlyList<ICatalogItem>>? children = null, CatalogItemFlag flags = CatalogItemFlag.NONE):
						   base(catalog, parent, name, kind, (children is not null), flags)
	{
		_Children = children;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of loads of the children.</summary>
	public int LoadCount
	{
		get { return _LoadCount; }
	}


	/// <summary>Gets or sets a task the next loads wait for, NULL to load immediately.</summary>
	public Task? Gate
	{
		get; set;
	}


	/// <summary>Gets or sets an exception the next loads throw, NULL to load normally.</summary>
	public Exception? Fail
	{
		get; set;
	}


	/// <summary>Gets or sets the query.</summary>
	public string? DataQuery
	{
		get; set;
	}


	/// <summary>Gets or sets the actions; they have to be set before <see cref="CatalogItemBase.Actions"/> is accessed.</summary>
	public IReadOnlyList<ICatalogAction> ActionList
	{
		get; set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string? Query
	{
		get { return DataQuery; }
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref _LoadCount);

		if(Gate is not null) { await Gate.WaitAsync(cancellationToken); }
		if(Fail is not null) { throw Fail; }

		return (_Children?.Invoke(this) ?? []);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return ActionList;
	}
}
