namespace Robbiblubber.Data.Databases.SharepointTables;

using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;



/// <summary>This class represents a SharePoint list or document library in the catalog.</summary>
/// <remarks><para>The columns are in the folders <i>Columns</i> and <i>System Columns</i>; the system columns are those that
///          <c>SELECT *</c> leaves out (hidden and built-in columns), except <c>ID</c>.</para>
///          <para>Lists are updatable; document libraries are not, because items of a library are files, which cannot be
///          inserted with SQL (the fields of existing files can be changed with <c>UPDATE</c>).</para>
///          <para>The definition is the <c>CREATE TABLE</c> statement of the list; lists that are not system lists can be
///          dropped (<c>DROP TABLE</c>).</para></remarks>
public sealed class SharepointListItem: CatalogItemBase, ITableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of the action Drop.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="list">List.</param>
	/// <param name="flags">Flags.</param>
	internal SharepointListItem(SharepointCatalog catalog, ICatalogItem parent, SharepointList list, CatalogItemFlag flags):
								base(catalog, parent, list.Name, (list.IsDocumentLibrary ? SharepointCatalog.LibraryKind : CatalogKind.Table), true, flags)
	{
		List = list;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a column is a system column, which <c>SELECT *</c> leaves out.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE for system columns, otherwise returns FALSE.</returns>
	internal static bool _IsSystem(SharepointColumn column)
	{
		return (column.IsSystem && (!column.IsKey));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the columns of the list, as the driver describes them.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns in the order of the list.</returns>
	private Task<IReadOnlyList<SharepointColumn>> _LoadColumnsAsync(CancellationToken cancellationToken)
	{
		return Catalog._UseAsync((m, n) => m.GetColumnsAsync(List, n), cancellationToken);
	}


	/// <summary>Gets the column items of a folder.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="system">Determines if the system columns are returned.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the column items.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadFolderAsync(CatalogFolder folder, bool system, CancellationToken cancellationToken)
	{
		IReadOnlyList<SharepointColumn> columns = await _LoadColumnsAsync(cancellationToken).ConfigureAwait(false);
		return columns.Where(m => (_IsSystem(m) == system))
					  .Select(m => (ICatalogItem) new SharepointColumnItem(Catalog, folder, this, m)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog the item belongs to.</summary>
	public new SharepointCatalog Catalog
	{
		get { return (SharepointCatalog) base.Catalog; }
	}


	/// <summary>Gets the list.</summary>
	public SharepointList List
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the definition of the list, as <c>CREATE TABLE</c> writes it.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition.</returns>
	public async Task<SharepointListDefinition> GetListDefinitionAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<SharepointColumn> columns = await _LoadColumnsAsync(cancellationToken).ConfigureAwait(false);
		return await SharepointListDefinition._FromListAsync(Catalog, List, columns, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return SharepointLanguage.Instance.QuoteIdentifier(Name); }
	}


	/// <inheritdoc/>
	public override string? Query
	{
		get { return ("SELECT * FROM " + QualifiedName); }
	}


	/// <inheritdoc/>
	/// <remarks>The cached columns are discarded first, so new and changed columns appear.</remarks>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		await Catalog._UseAsync((m, n) =>
		{
			m.ClearCache();
			return Task.FromResult(true);
		}, cancellationToken).ConfigureAwait(false);

		return [new CatalogFolder(Catalog, this, "databases:folder.columns", "Columns", (f, n) => _LoadFolderAsync(f, false, n), contentKind: CatalogKind.Column),
				new CatalogFolder(Catalog, this, "sharepoint:folder.systemcolumns", "System Columns", (f, n) => _LoadFolderAsync(f, true, n),
								  CatalogItemFlag.SYSTEM, CatalogKind.Column)];
	}


	/// <inheritdoc/>
	/// <remarks>The <c>CREATE TABLE</c> statement of the list, with <c>Title</c> and the columns that are not system columns;
	///          columns and default values that cannot be created with SQL are followed by a comment that says so.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return (await GetListDefinitionAsync(cancellationToken).ConfigureAwait(false)).GetCreateStatement(true);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		string kind = (List.IsDocumentLibrary ? "sharepoint:kind.library".LookUp("Document Library") : "databases:kind.table".LookUp("Table"));

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(
			   [new CatalogProperty("type", "databases:property.type".LookUp("Type"), kind),
				new CatalogProperty("description", "sharepoint:property.description".LookUp("Description"), List.Description),
				new CatalogProperty("template", "sharepoint:property.template".LookUp("Template"), List.Template),
				new CatalogProperty("urlname", "sharepoint:property.urlname".LookUp("URL name"), List.UrlName),
				new CatalogProperty("url", "sharepoint:property.url".LookUp("Address"), List.WebUrl),
				new CatalogProperty("hidden", "sharepoint:property.hidden".LookUp("Hidden"), List.IsHidden),
				new CatalogProperty("system", "sharepoint:property.system".LookUp("System list"), List.IsSystem),
				new CatalogProperty("contenttypes", "sharepoint:property.contenttypes".LookUp("Content types"), List.ContentTypesEnabled),
				new CatalogProperty("created", "sharepoint:property.created".LookUp("Created"), List.Created),
				new CatalogProperty("modified", "sharepoint:property.modified".LookUp("Last modified"), List.LastModified),
				new CatalogProperty("id", "sharepoint:property.id".LookUp("ID"), List.Id)]);
	}


	/// <inheritdoc/>
	/// <remarks>Lists and libraries can be dropped, except system lists and the lists in the folder <i>System Lists</i>.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(List.IsSystem || Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP TABLE " + m.QualifiedName)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Lists are updatable, document libraries are not.</remarks>
	public bool IsUpdatable
	{
		get { return (!List.IsDocumentLibrary); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns FALSE: lookup columns refer to other lists, but SharePoint lists cannot be joined.</remarks>
	public bool? HasForeignKeys
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <remarks>The columns are <c>ID</c> and the columns that are not system columns, as <c>SELECT *</c> returns them.</remarks>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<ICatalogItem> folders = await GetChildrenAsync(cancellationToken).ConfigureAwait(false);
		return (await folders[0].GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>ID</c>.</remarks>
	public ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		return new ValueTask<IReadOnlyList<string>>(["ID"]);
	}
}
