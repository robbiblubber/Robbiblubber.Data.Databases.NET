namespace Robbiblubber.Data.Databases.SharepointTables;

using Robbiblubber.Data.SharepointTables;



/// <summary>This class implements the catalog of a SharePoint site.</summary>
/// <remarks><para>The root item is the site (<see cref="SharepointSiteItem"/>) with the folders <i>Lists</i>, <i>Document
///          Libraries</i> and <i>System Lists</i>; every list (<see cref="SharepointListItem"/>) has the folders <i>Columns</i> and
///          <i>System Columns</i>.</para>
///          <para>Lists are not qualified with the site, so their qualified name is the quoted list name, for example
///          <c>"Project Tasks"</c>. Names compare case-insensitively, as in SharePoint.</para></remarks>
public sealed class SharepointCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kind of the site.</summary>
	public static readonly CatalogKind SiteKind = new("sharepoint.site", "Site", CatalogKind.Database);

	/// <summary>Kind of document libraries.</summary>
	public static readonly CatalogKind LibraryKind = new("sharepoint.library", "Document Library", CatalogKind.Table);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	internal SharepointCatalog(SharepointProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a function on the catalog connection.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="function">Function.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the function.</returns>
	internal Task<T> _UseAsync<T>(Func<SharepointConnection, CancellationToken, Task<T>> function, CancellationToken cancellationToken)
	{
		return UseConnectionAsync((m, n) => function((SharepointConnection) m, n), cancellationToken);
	}


	/// <summary>Gets the name of a list by its ID.</summary>
	/// <param name="id">List ID.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name, NULL if the list is not found.</returns>
	internal async Task<string?> _GetListNameAsync(string? id, CancellationToken cancellationToken)
	{
		if(string.IsNullOrEmpty(id)) { return null; }

		IReadOnlyList<SharepointList> lists = await _UseAsync((m, n) => m.GetListsAsync(true, n), cancellationToken).ConfigureAwait(false);
		return lists.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase))?.Name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the lists and libraries of the site, including hidden and system lists.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names.</returns>
	public async Task<IReadOnlyList<string>> GetListNamesAsync(CancellationToken cancellationToken = default)
	{
		return (await _UseAsync((m, n) => m.GetListsAsync(true, n), cancellationToken).ConfigureAwait(false)).Select(m => m.Name).ToList();
	}


	/// <summary>Reads the definition of a list from SharePoint; cached lists and columns are discarded first.</summary>
	/// <param name="name">Name of the list.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the list is not found.</returns>
	public async Task<SharepointListDefinition?> GetListDefinitionAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(name);

		SharepointList? list = await _UseAsync((m, n) =>
		{
			m.ClearCache();
			return m.GetListAsync(name, n);
		}, cancellationToken).ConfigureAwait(false);
		if(list is null) { return null; }

		IReadOnlyList<SharepointColumn> columns = await _UseAsync((m, n) => m.GetColumnsAsync(list, n), cancellationToken).ConfigureAwait(false);
		return await SharepointListDefinition._FromListAsync(this, list, columns, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.OrdinalIgnoreCase; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return [new SharepointSiteItem(this, ((SharepointProvider) Provider).Site)];
	}


	/// <inheritdoc/>
	/// <remarks>The cached lists and columns of the connection of the provider are discarded as well, so statements see changed
	///          lists and columns.</remarks>
	public override void Invalidate()
	{
		try
		{
			if((Provider.State == DbProviderState.OPEN) && (Provider.Connection is SharepointConnection c)) { c.ClearCache(); }
		}
		catch(InvalidOperationException) {}
		base.Invalidate();
	}
}
