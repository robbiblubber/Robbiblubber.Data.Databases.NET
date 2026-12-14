namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Localization;



/// <summary>This class represents an index of a table of a remote connection in the catalog.</summary>
public sealed class RemoteIndexItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="isUnique">Determines if the index is unique.</param>
	/// <param name="isPrimaryKey">Determines if the index has the columns of the primary key.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="descending">Determines for each column if it is sorted in descending order.</param>
	/// <param name="filter">Filter condition, NULL if there is none.</param>
	internal RemoteIndexItem(RemoteCatalog catalog, ICatalogItem parent, RemoteTableItem table, string name, bool isUnique, bool isPrimaryKey, IReadOnlyList<string> columns,
							 IReadOnlyList<bool> descending, string? filter):
			 base(catalog, parent, name, CatalogKind.Index, false, (isUnique ? CatalogItemFlag.UNIQUE : CatalogItemFlag.NONE) | (isPrimaryKey ? CatalogItemFlag.PRIMARY_KEY : CatalogItemFlag.NONE))
	{
		Table = table;
		IsUnique = isUnique;
		IsPrimaryKey = isPrimaryKey;
		Columns = columns;
		Descending = descending;
		Filter = filter;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the <c>CREATE INDEX</c> statement of the index.</summary>
	/// <returns>Returns the statement.</returns>
	internal string _GetDefinition()
	{
		ISqlLanguage lang = ((RemoteCatalog) Catalog)._Language;
		return ("CREATE " + (IsUnique ? "UNIQUE " : string.Empty) + "INDEX " + lang.QuoteIdentifier(Name) + " ON " + Table.QualifiedName + " (" +
				string.Join(", ", Columns.Select((m, n) => lang.QuoteIdentifier(m) + (((n < Descending.Count) && Descending[n]) ? " DESC" : string.Empty))) + ")" +
				((Filter is null) ? string.Empty : (" WHERE " + Filter)) + ";");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public RemoteTableItem Table
	{
		get;
	}


	/// <summary>Gets if the index is unique.</summary>
	public bool IsUnique
	{
		get;
	}


	/// <summary>Gets if the index has the columns of the primary key.</summary>
	public bool IsPrimaryKey
	{
		get;
	}


	/// <summary>Gets the columns.</summary>
	public IReadOnlyList<string> Columns
	{
		get;
	}


	/// <summary>Gets for each column if it is sorted in descending order.</summary>
	public IReadOnlyList<bool> Descending
	{
		get;
	}


	/// <summary>Gets the filter condition, NULL if there is none.</summary>
	public string? Filter
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<string?>(_GetDefinition() + "\n");
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new("unique", "databases:property.unique".LookUp("Unique"), IsUnique),
									  new("primarykey", "databases:property.primarykey".LookUp("Primary key"), IsPrimaryKey),
									  new("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))];
		if(Filter is not null) { rval.Add(new("predicate", "remote:property.predicate".LookUp("Condition"), Filter)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
