namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Localization;



/// <summary>This class represents a schema of an H2 database in the catalog.</summary>
/// <remarks>A schema has folders for tables, views, sequences, functions, procedures and domains (types).
///          <c>INFORMATION_SCHEMA</c> is a system schema that is loaded on demand. The current schema of the catalog connection has
///          the flag <see cref="CatalogItemFlag.CURRENT"/>; its objects do not.</remarks>
public sealed class H2SchemaItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of the drop actions.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Row of <c>INFORMATION_SCHEMA.SCHEMATA</c>.</summary>
	private readonly _H2Row _Row;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="name">Schema name.</param>
	/// <param name="row">Row of <c>INFORMATION_SCHEMA.SCHEMATA</c>.</param>
	/// <param name="current">Determines if the schema is the current schema of the catalog connection; it gets the flag
	///                       <see cref="CatalogItemFlag.CURRENT"/>.</param>
	internal H2SchemaItem(H2Catalog catalog, ICatalogItem parent, string name, _H2Row row, bool current = false):
			 base(catalog, parent, name, CatalogKind.Schema, true, ((H2Catalog._IsSystemSchema(name) ? (CatalogItemFlag.SYSTEM | CatalogItemFlag.ON_DEMAND) : CatalogItemFlag.NONE) |
																	(current ? CatalogItemFlag.CURRENT : CatalogItemFlag.NONE)))
	{
		_Row = row;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the flags that the objects of the schema take over from it: all flags of the schema except
	///          <see cref="CatalogItemFlag.CURRENT"/>, which marks only the schema itself.</summary>
	private CatalogItemFlag _ObjectFlags
	{
		get { return (Flags & ~CatalogItemFlag.CURRENT); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a folder.</summary>
	/// <param name="symbol">Locale symbol.</param>
	/// <param name="text">Default text.</param>
	/// <param name="kind">Kind of the content.</param>
	/// <param name="load">Function that loads the items of the folder.</param>
	/// <returns>Returns the folder.</returns>
	private CatalogFolder _Folder(string symbol, string text, CatalogKind kind, Func<CatalogFolder, CancellationToken, Task<IEnumerable<ICatalogItem>>> load)
	{
		return new(Catalog, this, symbol, text, async (m, n) => (await load(m, n).ConfigureAwait(false)).ToList(), (Flags & CatalogItemFlag.SYSTEM), kind);
	}


	/// <summary>Loads the tables or views.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="views">TRUE for views, FALSE for tables.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	private async Task<IEnumerable<ICatalogItem>> _LoadTablesAsync(CatalogFolder folder, bool views, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._GetTablesAsync(Name, cancellationToken).ConfigureAwait(false);
		return rows.Where(m => ((m._Text("TABLE_TYPE") == "VIEW") == views)).Select(m => new H2TableItem(Catalog, folder, Name, m, _ObjectFlags));
	}


	/// <summary>Loads the routines.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="procedures">TRUE for procedures, FALSE for functions and aggregates.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items, one per name.</returns>
	private async Task<IEnumerable<ICatalogItem>> _LoadRoutinesAsync(CatalogFolder folder, bool procedures, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._GetRoutinesAsync(Name, cancellationToken).ConfigureAwait(false);
		return rows.Where(m => ((m._Text("ROUTINE_TYPE") == "PROCEDURE") == procedures))
				   .GroupBy(m => (m._Text("ROUTINE_NAME") ?? string.Empty), StringComparer.Ordinal)
				   .Select(m => H2ObjectItem._Routine(Catalog, folder, Name, m.Key, m.ToList(), _ObjectFlags));
	}


	/// <summary>Loads the sequences.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	private async Task<IEnumerable<ICatalogItem>> _LoadSequencesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._GetSequencesAsync(Name, cancellationToken).ConfigureAwait(false);
		return rows.Select(m => H2ObjectItem._Sequence(Catalog, folder, Name, m, _ObjectFlags));
	}


	/// <summary>Loads the domains.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	private async Task<IEnumerable<ICatalogItem>> _LoadDomainsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._GetDomainsAsync(Name, cancellationToken).ConfigureAwait(false);
		return rows.Select(m => H2ObjectItem._Domain(Catalog, folder, Name, m, _ObjectFlags));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new H2Catalog Catalog
	{
		get { return (H2Catalog) base.Catalog; }
	}


	/// <summary>Gets the owner, NULL if not known.</summary>
	public string? Owner
	{
		get { return _Row._Text("SCHEMA_OWNER"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify(Name); }
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>(
		[
			_Folder("databases:folder.tables", "Tables", CatalogKind.Table, (m, n) => _LoadTablesAsync(m, false, n)),
			_Folder("databases:folder.views", "Views", CatalogKind.View, (m, n) => _LoadTablesAsync(m, true, n)),
			_Folder("databases:folder.sequences", "Sequences", CatalogKind.Sequence, _LoadSequencesAsync),
			_Folder("databases:folder.functions", "Functions", CatalogKind.Function, (m, n) => _LoadRoutinesAsync(m, false, n)),
			_Folder("databases:folder.procedures", "Procedures", CatalogKind.Procedure, (m, n) => _LoadRoutinesAsync(m, true, n)),
			_Folder("h2:folder.domains", "Domains", CatalogKind.UserDefinedType, _LoadDomainsAsync)
		]);
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string rval = ("CREATE SCHEMA " + QualifiedName + ((Owner is null) ? string.Empty : (" AUTHORIZATION " + Catalog._Qualify(Owner))) + ";");
		if(_Row._Text("REMARKS") is string remarks) { rval += ("\nCOMMENT ON SCHEMA " + QualifiedName + " IS " + H2Catalog._Literal(remarks) + ";"); }

		return Task.FromResult<string?>(rval);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [];
		if(Owner is not null) { rval.Add(new("owner", "h2:property.owner".LookUp("Owner"), Owner)); }
		if(_Row._Text("REMARKS") is string remarks) { rval.Add(new("remarks", "h2:property.remarks".LookUp("Comment"), remarks)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}


	/// <inheritdoc/>
	/// <remarks>Schemas other than <c>PUBLIC</c> and <c>INFORMATION_SCHEMA</c> can be dropped; H2 refuses to drop a schema that
	///          still contains objects.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM) || (Name == "PUBLIC")) { return []; }
		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP SCHEMA " + m.QualifiedName)];
	}
}
