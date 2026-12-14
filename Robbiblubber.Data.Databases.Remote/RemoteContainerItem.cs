namespace Robbiblubber.Data.Databases.Remote;



/// <summary>This class represents a catalog (database) or schema of a remote connection in the catalog.</summary>
public sealed class RemoteContainerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if qualified names contain the catalog.</summary>
	private readonly bool _QualifyCatalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Database"/> or <see cref="CatalogKind.Schema"/>.</param>
	/// <param name="catalogName">Catalog name, NULL if the database has no catalogs.</param>
	/// <param name="schemaName">Schema name, NULL for a catalog.</param>
	/// <param name="qualifyCatalog">Determines if qualified names contain the catalog.</param>
	/// <param name="flags">Flags.</param>
	internal RemoteContainerItem(RemoteCatalog catalog, ICatalogItem parent, CatalogKind kind, string? catalogName, string? schemaName, bool qualifyCatalog,
								 CatalogItemFlag flags): base(catalog, parent, (schemaName ?? catalogName ?? string.Empty), kind, true, flags)
	{
		CatalogName = catalogName;
		SchemaName = schemaName;
		_QualifyCatalog = qualifyCatalog;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the content of a catalog or schema: the schemas of a catalog that has schemas, otherwise folders for
	///          tables, views, procedures and functions.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="catalogName">Catalog name, NULL if the database has no catalogs.</param>
	/// <param name="schemaName">Schema name, NULL for a catalog.</param>
	/// <param name="qualifyCatalog">Determines if qualified names contain the catalog.</param>
	/// <param name="objects">Tables and views of the catalog.</param>
	/// <returns>Returns the items.</returns>
	internal static IReadOnlyList<ICatalogItem> _CreateContent(RemoteCatalog catalog, ICatalogItem parent, string? catalogName, string? schemaName, bool qualifyCatalog,
															   IReadOnlyList<_RemoteObject> objects)
	{
		if(schemaName is null)
		{
			List<string> schemas = objects.Where(m => string.Equals(m.Catalog, catalogName, StringComparison.OrdinalIgnoreCase)).Select(m => m.Schema).OfType<string>()
										  .Concat(catalog._GetSchemaNames(catalogName)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if(schemas.Count > 0)
			{
				return schemas.OrderBy(m => RemoteCatalog._IsSystem(m) ? 1 : 0).ThenBy(m => m, StringComparer.OrdinalIgnoreCase)
							  .Select(m => (ICatalogItem) new RemoteContainerItem(catalog, parent, CatalogKind.Schema, catalogName, m, qualifyCatalog,
																				  (RemoteCatalog._IsSystem(m) ? (CatalogItemFlag.SYSTEM | CatalogItemFlag.ON_DEMAND) : CatalogItemFlag.NONE)))
							  .ToList();
			}
		}

		CatalogItemFlag flags = (RemoteCatalog._IsSystem(schemaName ?? catalogName) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE);
		return [new CatalogFolder(catalog, parent, "databases:folder.tables", "Tables",
								  (m, n) => _LoadObjectsAsync(catalog, m, catalogName, schemaName, qualifyCatalog, false, n), flags, CatalogKind.Table),
				new CatalogFolder(catalog, parent, "databases:folder.views", "Views",
								  (m, n) => _LoadObjectsAsync(catalog, m, catalogName, schemaName, qualifyCatalog, true, n), flags, CatalogKind.View),
				new CatalogFolder(catalog, parent, "databases:folder.procedures", "Procedures",
								  (m, n) => _LoadRoutinesAsync(catalog, m, catalogName, schemaName, qualifyCatalog, false, n), flags, CatalogKind.Procedure),
				new CatalogFolder(catalog, parent, "databases:folder.functions", "Functions",
								  (m, n) => _LoadRoutinesAsync(catalog, m, catalogName, schemaName, qualifyCatalog, true, n), flags, CatalogKind.Function)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the tables or views of a catalog or schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="catalogName">Catalog name.</param>
	/// <param name="schemaName">Schema name, NULL for all objects of the catalog.</param>
	/// <param name="qualifyCatalog">Determines if qualified names contain the catalog.</param>
	/// <param name="views">TRUE for views, FALSE for tables.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadObjectsAsync(RemoteCatalog catalog, CatalogFolder folder, string? catalogName, string? schemaName,
																			  bool qualifyCatalog, bool views, CancellationToken cancellationToken)
	{
		IReadOnlyList<_RemoteObject> objects = await ((schemaName is null) ? catalog._GetObjectsAsync(catalogName, cancellationToken)
																		   : catalog._GetObjectsAsync(catalogName, schemaName, cancellationToken)).ConfigureAwait(false);
		return objects.Where(m => (m.IsView == views))
					  .Select(m => (ICatalogItem) new RemoteTableItem(catalog, folder, m, qualifyCatalog))
					  .ToList();
	}


	/// <summary>Loads the procedures or functions of a catalog or schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="catalogName">Catalog name.</param>
	/// <param name="schemaName">Schema name.</param>
	/// <param name="qualifyCatalog">Determines if qualified names contain the catalog.</param>
	/// <param name="functions">TRUE for functions, FALSE for procedures.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadRoutinesAsync(RemoteCatalog catalog, CatalogFolder folder, string? catalogName, string? schemaName,
																			   bool qualifyCatalog, bool functions, CancellationToken cancellationToken)
	{
		IReadOnlyList<_RemoteRoutine> routines = await catalog._GetRoutinesAsync(catalogName, schemaName, cancellationToken).ConfigureAwait(false);
		return routines.Where(m => (m.IsFunction == functions))
					   .Select(m => (ICatalogItem) new RemoteRoutineItem(catalog, folder, m, qualifyCatalog))
					   .ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new RemoteCatalog Catalog
	{
		get { return (RemoteCatalog) base.Catalog; }
	}


	/// <summary>Gets the catalog name, NULL if the database has no catalogs.</summary>
	public string? CatalogName
	{
		get;
	}


	/// <summary>Gets the schema name, NULL for a catalog.</summary>
	public string? SchemaName
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get
		{
			List<string> parts = [];
			if(_QualifyCatalog && (CatalogName is not null)) { parts.Add(CatalogName); }
			if(SchemaName is not null) { parts.Add(SchemaName); }
			return string.Join(".", parts.Select(Catalog._Language.QuoteIdentifier));
		}
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<_RemoteObject> objects = await Catalog._GetObjectsAsync(CatalogName, cancellationToken).ConfigureAwait(false);
		return _CreateContent(Catalog, this, CatalogName, SchemaName, _QualifyCatalog, objects);
	}
}
