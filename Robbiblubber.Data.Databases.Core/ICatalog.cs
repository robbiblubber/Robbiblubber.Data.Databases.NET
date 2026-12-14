namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface represent the catalog (data dictionary) of a database.</summary>
/// <remarks><para>The catalog only holds the root items; everything else is reached through
///          <see cref="ICatalogItem.GetChildrenAsync"/>. The root items are created without database access, so a catalog is
///          available immediately after connecting.</para>
///          <para>The catalog reads the database on its own connection (see <see cref="IDbProvider.OpenConnectionAsync"/>), never
///          on the main connection of the provider. Disposing the catalog closes this connection.</para>
///          <para>Implementations derive from <see cref="CatalogBase"/>.</para></remarks>
public interface ICatalog: IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider the catalog belongs to.</summary>
	public IDbProvider Provider { get; }


	/// <summary>Gets the root items.</summary>
	public IReadOnlyList<ICatalogItem> Items { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds an item by its qualified name and kind.</summary>
	/// <remarks>Used to navigate to an object, for example from the SQL editor or from a foreign key. Loads the children along
	///          the path as needed.</remarks>
	/// <param name="qualifiedName">Qualified name, as returned by <see cref="ICatalogItem.QualifiedName"/>.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it does not exist.</returns>
	public ValueTask<ICatalogItem?> FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken = default);


	/// <summary>Discards all cached children, definitions and properties, so they are loaded again on the next access.</summary>
	public void Invalidate();
}
