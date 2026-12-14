namespace Robbiblubber.Data.Databases.SharepointTables;

using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;



/// <summary>This class represents the SharePoint site of a connection in the catalog.</summary>
/// <remarks>The site groups its lists in the folders <i>Lists</i>, <i>Document Libraries</i> and <i>System Lists</i> (hidden and
///          system lists). The site is not part of qualified names.</remarks>
public sealed class SharepointSiteItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="site">Site setting of the provider.</param>
	internal SharepointSiteItem(SharepointCatalog catalog, string site): base(catalog, null, _GetName(site), SharepointCatalog.SiteKind, true)
	{
		Site = site;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of a site from its address.</summary>
	/// <param name="site">Site URL or ID.</param>
	/// <returns>Returns the last part of the path, the host for the root site.</returns>
	private static string _GetName(string site)
	{
		if(Uri.TryCreate(site?.Trim(), UriKind.Absolute, out Uri? uri))
		{
			string[] parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
			return ((parts.Length > 0) ? Uri.UnescapeDataString(parts[^1]) : uri.Host);
		}
		return (string.IsNullOrWhiteSpace(site) ? "site" : site.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the lists of the site, sorted by name.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lists.</returns>
	private Task<IReadOnlyList<SharepointList>> _GetListsAsync(CancellationToken cancellationToken)
	{
		return Catalog._UseAsync((m, n) => m.GetListsAsync(true, n), cancellationToken);
	}


	/// <summary>Loads the items of a folder.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="select">Selects the lists of the folder.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadFolderAsync(CatalogFolder folder, Func<SharepointList, bool> select, CatalogItemFlag flags, CancellationToken cancellationToken)
	{
		IReadOnlyList<SharepointList> lists = await _GetListsAsync(cancellationToken).ConfigureAwait(false);
		return lists.Where(select).Select(m => (ICatalogItem) new SharepointListItem(Catalog, folder, m, flags)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog the item belongs to.</summary>
	public new SharepointCatalog Catalog
	{
		get { return (SharepointCatalog) base.Catalog; }
	}


	/// <summary>Gets the site setting of the provider, usually the URL of the site.</summary>
	public string Site
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The site is not part of qualified names; returns an empty string.</remarks>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	/// <remarks>The cached lists are discarded first, so new lists appear.</remarks>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		await Catalog._UseAsync((m, n) =>
		{
			m.ClearCache();
			return Task.FromResult(true);
		}, cancellationToken).ConfigureAwait(false);

		return [new CatalogFolder(Catalog, this, "sharepoint:folder.lists", "Lists",
								  (f, n) => _LoadFolderAsync(f, m => (!m.IsHidden) && (!m.IsSystem) && (!m.IsDocumentLibrary), CatalogItemFlag.NONE, n),
								  contentKind: CatalogKind.Table),
				new CatalogFolder(Catalog, this, "sharepoint:folder.libraries", "Document Libraries",
								  (f, n) => _LoadFolderAsync(f, m => (!m.IsHidden) && (!m.IsSystem) && m.IsDocumentLibrary, CatalogItemFlag.NONE, n),
								  contentKind: SharepointCatalog.LibraryKind),
				new CatalogFolder(Catalog, this, "sharepoint:folder.systemlists", "System Lists",
								  (f, n) => _LoadFolderAsync(f, m => m.IsHidden || m.IsSystem, CatalogItemFlag.SYSTEM, n), CatalogItemFlag.SYSTEM, CatalogKind.Table)];
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		SharepointSite? site = await Catalog._UseAsync((m, n) => Task.FromResult(m.CurrentSite), cancellationToken).ConfigureAwait(false);

		return [new CatalogProperty("displayname", "sharepoint:property.displayname".LookUp("Display name"), site?.DisplayName),
				new CatalogProperty("url", "sharepoint:property.url".LookUp("Address"), (site?.WebUrl ?? Site)),
				new CatalogProperty("description", "sharepoint:property.description".LookUp("Description"), site?.Description),
				new CatalogProperty("id", "sharepoint:property.id".LookUp("ID"), site?.Id)];
	}
}
