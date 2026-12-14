namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Localization;



/// <summary>This class represents an index of a table of an H2 database in the catalog.</summary>
/// <remarks>Indexes that H2 creates for constraints are marked as generated (<see cref="IsGenerated"/>); they are dropped with
///          their constraint.</remarks>
public sealed class H2IndexItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Row of <c>INFORMATION_SCHEMA.INDEXES</c>.</summary>
	private readonly _H2Row _Row;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="row">Row of <c>INFORMATION_SCHEMA.INDEXES</c>.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="descending">Determines for each column if it is sorted descending.</param>
	internal H2IndexItem(H2Catalog catalog, ICatalogItem parent, H2TableItem table, string name, _H2Row row, IReadOnlyList<string> columns, IReadOnlyList<bool> descending):
			 base(catalog, parent, name, CatalogKind.Index, false, ((table.Flags & CatalogItemFlag.SYSTEM) | (row._Bool("IS_GENERATED") ? CatalogItemFlag.GENERATED : CatalogItemFlag.NONE)))
	{
		_Row = row;
		Table = table;
		Columns = columns;
		Descending = descending;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new H2Catalog Catalog
	{
		get { return (H2Catalog) base.Catalog; }
	}


	/// <summary>Gets the table.</summary>
	public H2TableItem Table
	{
		get;
	}


	/// <summary>Gets the index type, for example <c>PRIMARY KEY</c>, <c>UNIQUE INDEX</c> or <c>INDEX</c>.</summary>
	public string IndexType
	{
		get { return (_Row._Text("INDEX_TYPE_NAME") ?? "INDEX"); }
	}


	/// <summary>Gets if the index is unique.</summary>
	public bool IsUnique
	{
		get { return (IsPrimaryKey || IndexType.Contains("UNIQUE", StringComparison.Ordinal)); }
	}


	/// <summary>Gets if the index is the index of the primary key.</summary>
	public bool IsPrimaryKey
	{
		get { return (IndexType == "PRIMARY KEY"); }
	}


	/// <summary>Gets if H2 has created the index for a constraint.</summary>
	public bool IsGenerated
	{
		get { return Flags.HasFlag(CatalogItemFlag.GENERATED); }
	}


	/// <summary>Gets the columns.</summary>
	public IReadOnlyList<string> Columns
	{
		get;
	}


	/// <summary>Gets for each column if it is sorted descending.</summary>
	public IReadOnlyList<bool> Descending
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify(Table.SchemaName, Name); }
	}


	/// <inheritdoc/>
	/// <remarks>Indexes of constraints have no definition of their own.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(IsGenerated) { return Task.FromResult<string?>(null); }
		return Catalog._ObjectSqlAsync("INDEX", Table.SchemaName, Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new("type", "databases:property.type".LookUp("Type"), IndexType),
									  new("columns", "databases:property.columns".LookUp("Columns"),
										  string.Join(", ", Columns.Select((m, n) => m + (((n < Descending.Count) && Descending[n]) ? " DESC" : string.Empty)))),
									  new("unique", "databases:property.unique".LookUp("Unique"), IsUnique)];

		if(IsGenerated) { rval.Add(new("generated", "databases:property.generated".LookUp("Generated"), true)); }
		if(_Row._Text("REMARKS") is string remarks) { rval.Add(new("remarks", "h2:property.remarks".LookUp("Comment"), remarks)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}


	/// <inheritdoc/>
	/// <remarks>Indexes that are not generated for constraints can be dropped.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM) || IsGenerated) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => "DROP INDEX " + m.QualifiedName)];
	}
}
