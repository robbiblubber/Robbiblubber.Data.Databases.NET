namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface represent an item of a database catalog: a database object such as a schema, table
///          or column, or a folder that groups objects.</summary>
/// <remarks><para>Items do not contain anything visual. Clients map <see cref="Kind"/> and <see cref="Flags"/> to icons.</para>
///          <para>Children are loaded lazily on the catalog connection and cached until <see cref="Invalidate"/> is called.
///          Capabilities beyond this interface are exposed by optional interfaces such as <see cref="ITableItem"/> and
///          <see cref="IColumnItem"/>.</para>
///          <para>Implementations derive from <see cref="CatalogItemBase"/>.</para></remarks>
public interface ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog the item belongs to.</summary>
	public ICatalog Catalog { get; }


	/// <summary>Gets the name of the item.</summary>
	/// <remarks>For folders, this is a localized text.</remarks>
	public string Name { get; }


	/// <summary>Gets the text shown for the item, for example in a tree.</summary>
	/// <remarks>Usually the same as <see cref="Name"/>. Implementations can show a more telling text, for example the file of a
	///          database whose name is always the same.</remarks>
	public string DisplayName { get; }


	/// <summary>Gets the qualified name of the item as it is used in SQL, for example <c>public.customers</c>.</summary>
	/// <remarks>For folders, this is the qualified name of the object the folder belongs to.</remarks>
	public string QualifiedName { get; }


	/// <summary>Gets the kind of the item.</summary>
	public CatalogKind Kind { get; }


	/// <summary>Gets the flags of the item.</summary>
	public CatalogItemFlag Flags { get; }


	/// <summary>Gets the parent item, NULL for a root item.</summary>
	public ICatalogItem? Parent { get; }


	/// <summary>Gets if the item can have children.</summary>
	/// <remarks>This value is known without loading the children; a folder can still turn out to be empty.</remarks>
	public bool HasChildren { get; }


	/// <summary>Gets if the children are loaded.</summary>
	public bool ChildrenLoaded { get; }


	/// <summary>Gets a query that selects the data of the item, NULL if the item has no data.</summary>
	public string? Query { get; }


	/// <summary>Gets the actions available for the item.</summary>
	public IReadOnlyList<ICatalogAction> Actions { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the children of the item.</summary>
	/// <remarks>The first call loads the children; later calls return the cached list until <see cref="Invalidate"/> is called.
	///          Concurrent calls share one load; cancelling a call does not cancel the load for other callers. A failed load is
	///          not cached, so the next call tries again.</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the children in display order, an empty list if the item has none.</returns>
	public ValueTask<IReadOnlyList<ICatalogItem>> GetChildrenAsync(CancellationToken cancellationToken = default);


	/// <summary>Gets the definition (DDL) of the item.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the item has none.</returns>
	public ValueTask<string?> GetDefinitionAsync(CancellationToken cancellationToken = default);


	/// <summary>Gets the properties of the item, for example data type, owner or row count.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the properties in display order.</returns>
	public ValueTask<IReadOnlyList<CatalogProperty>> GetPropertiesAsync(CancellationToken cancellationToken = default);


	/// <summary>Discards the cached children, definition and properties, so they are loaded again on the next access.</summary>
	public void Invalidate();
}
