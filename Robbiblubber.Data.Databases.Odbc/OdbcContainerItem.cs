namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;



/// <summary>This class implements a catalog (as database) or a schema of an ODBC catalog.</summary>
/// <remarks>A database contains its schemas, if the driver reports any, otherwise the folders Tables, Views and Procedures; a
///          schema contains the folders.</remarks>
public sealed class OdbcContainerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Database"/> or <see cref="CatalogKind.Schema"/>.</param>
	/// <param name="catalogName">Name of the ODBC catalog, NULL if the driver reports none.</param>
	/// <param name="schemaName">Name of the schema, NULL for a database.</param>
	/// <param name="qualifyCatalog">Determines if names are qualified with the catalog.</param>
	/// <param name="flags">Flags.</param>
	internal OdbcContainerItem(OdbcCatalog catalog, ICatalogItem parent, CatalogKind kind, string? catalogName, string? schemaName, bool qualifyCatalog,
							   CatalogItemFlag flags): base(catalog, parent, (schemaName ?? catalogName ?? string.Empty), kind, true, flags)
	{
		CatalogName = catalogName;
		SchemaName = schemaName;
		_QualifyCatalog = qualifyCatalog;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the content of a catalog or of the server: the schemas, if there are any, otherwise the folders.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="catalogName">Name of the ODBC catalog, NULL if the driver reports none.</param>
	/// <param name="schemaName">Name of the schema, NULL to list the schemas of the catalog.</param>
	/// <param name="qualifyCatalog">Determines if names are qualified with the catalog.</param>
	/// <param name="objects">Tables and views of the catalog.</param>
	/// <returns>Returns the items.</returns>
	internal static IReadOnlyList<ICatalogItem> _CreateContent(OdbcCatalog catalog, ICatalogItem parent, string? catalogName, string? schemaName, bool qualifyCatalog,
															   IReadOnlyList<_OdbcObject> objects)
	{
		if(schemaName is null)
		{
			List<string> schemas = objects.Where(m => string.Equals(m.Catalog, catalogName, StringComparison.OrdinalIgnoreCase)).Select(m => m.Schema).OfType<string>()
										  .Concat(catalog._GetSchemaNames(catalogName)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if(schemas.Count > 0)
			{
				return schemas.OrderBy(m => OdbcCatalog._IsSystem(m) ? 1 : 0).ThenBy(m => m, StringComparer.OrdinalIgnoreCase)
							  .Select(m => (ICatalogItem) new OdbcContainerItem(catalog, parent, CatalogKind.Schema, catalogName, m, qualifyCatalog,
																				(OdbcCatalog._IsSystem(m) ? (CatalogItemFlag.SYSTEM | CatalogItemFlag.ON_DEMAND) : CatalogItemFlag.NONE)))
							  .ToList();
			}
		}

		CatalogItemFlag flags = (OdbcCatalog._IsSystem(schemaName ?? catalogName) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE);
		return [new CatalogFolder(catalog, parent, "databases:folder.tables", "Tables", (m, n) => _LoadObjectsAsync(catalog, m, catalogName, schemaName, qualifyCatalog, false, n),
								  flags, CatalogKind.Table),
				new CatalogFolder(catalog, parent, "databases:folder.views", "Views", (m, n) => _LoadObjectsAsync(catalog, m, catalogName, schemaName, qualifyCatalog, true, n),
								  flags, CatalogKind.View),
				new CatalogFolder(catalog, parent, "databases:folder.procedures", "Procedures",
								  (m, n) => _LoadRoutinesAsync(catalog, m, catalogName, schemaName, qualifyCatalog, n), flags, CatalogKind.Procedure)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the tables or views of a folder.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="catalogName">Name of the ODBC catalog.</param>
	/// <param name="schemaName">Name of the schema.</param>
	/// <param name="qualifyCatalog">Determines if names are qualified with the catalog.</param>
	/// <param name="views">Determines if views are loaded.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadObjectsAsync(OdbcCatalog catalog, CatalogFolder folder, string? catalogName, string? schemaName,
																			  bool qualifyCatalog, bool views, CancellationToken cancellationToken)
	{
		IReadOnlyList<_OdbcObject> objects = await ((schemaName is null) ? catalog._GetObjectsAsync(catalogName, cancellationToken)
																		 : catalog._GetObjectsAsync(catalogName, schemaName, cancellationToken)).ConfigureAwait(false);
		return objects.Where(m => (m.IsView == views))
					  .Select(m => (ICatalogItem) new OdbcTableItem(catalog, folder, m, qualifyCatalog))
					  .ToList();
	}


	/// <summary>Loads the procedures and functions of a folder.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="catalogName">Name of the ODBC catalog.</param>
	/// <param name="schemaName">Name of the schema.</param>
	/// <param name="qualifyCatalog">Determines if names are qualified with the catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items, ordered by name.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadRoutinesAsync(OdbcCatalog catalog, CatalogFolder folder, string? catalogName, string? schemaName,
																			   bool qualifyCatalog, CancellationToken cancellationToken)
	{
		DataTable rows = await catalog._GetSchemaAsync("Procedures", [catalogName, schemaName, null, null], cancellationToken).ConfigureAwait(false);

		Dictionary<string, ICatalogItem> rval = new(StringComparer.OrdinalIgnoreCase);
		foreach(DataRow i in rows.Rows)
		{
			string? name = OdbcCatalog._Text(i, "PROCEDURE_NAME");
			if(name is null) { continue; }

			int n = name.LastIndexOf(';');
			if((n > 0) && int.TryParse(name[(n + 1)..], out _)) { name = name[..n]; }
			if(rval.ContainsKey(name)) { continue; }

			bool function = (OdbcCatalog._Number(i, "PROCEDURE_TYPE") == 2);
			rval[name] = new OdbcRoutineItem(catalog, folder, (OdbcCatalog._Text(i, "PROCEDURE_CAT") ?? catalogName), (OdbcCatalog._Text(i, "PROCEDURE_SCHEM") ?? schemaName),
											 name, function, qualifyCatalog, OdbcCatalog._Text(i, "REMARKS"));
		}
		return rval.Values.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if names are qualified with the catalog.</summary>
	private readonly bool _QualifyCatalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new OdbcCatalog Catalog
	{
		get { return (OdbcCatalog) base.Catalog; }
	}


	/// <summary>Gets the name of the ODBC catalog, NULL if the driver reports none.</summary>
	public string? CatalogName
	{
		get;
	}


	/// <summary>Gets the name of the schema, NULL for a database.</summary>
	public string? SchemaName
	{
		get;
	}


	/// <summary>Gets if the item is the current catalog of the connection, for databases of a connection with several catalogs.</summary>
	public bool IsCurrent
	{
		get; init;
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
		IReadOnlyList<_OdbcObject> objects = await Catalog._GetObjectsAsync(CatalogName, cancellationToken).ConfigureAwait(false);
		return _CreateContent(Catalog, this, CatalogName, SchemaName, _QualifyCatalog, objects);
	}
}
