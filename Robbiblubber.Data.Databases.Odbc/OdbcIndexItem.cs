namespace Robbiblubber.Data.Databases.Odbc;

using Robbiblubber.Localization;



/// <summary>This class implements an index of a table of an ODBC catalog.</summary>
/// <remarks>Indexes come from the catalog function <c>SQLStatistics</c>; the driver reports name, uniqueness and columns, not
///          the kind of index.</remarks>
public sealed class OdbcIndexItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item (the indexes folder).</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="isUnique">Determines if the index is unique.</param>
	/// <param name="columns">Columns in the order of the index.</param>
	internal OdbcIndexItem(OdbcCatalog catalog, ICatalogItem parent, OdbcTableItem table, string name, bool isUnique, IReadOnlyList<string> columns):
		base(catalog, parent, name, CatalogKind.Index, false, (isUnique ? CatalogItemFlag.UNIQUE : CatalogItemFlag.NONE))
	{
		Table = table;
		IsUnique = isUnique;
		Columns = columns;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the definition.</summary>
	/// <returns>Returns <c>CREATE [UNIQUE] INDEX</c>.</returns>
	internal string _GetDefinition()
	{
		ISqlLanguage lang = ((OdbcCatalog) Catalog)._Language;
		return ("CREATE " + (IsUnique ? "UNIQUE " : string.Empty) + "INDEX " + lang.QuoteIdentifier(Name) + " ON " + Table.QualifiedName + " (" +
				string.Join(", ", Columns.Select(lang.QuoteIdentifier)) + ");");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public OdbcTableItem Table
	{
		get;
	}


	/// <summary>Gets if the index is unique.</summary>
	public bool IsUnique
	{
		get;
	}


	/// <summary>Gets the columns in the order of the index.</summary>
	public IReadOnlyList<string> Columns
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
		return Task.FromResult<IReadOnlyList<CatalogProperty>>([new("unique", "databases:property.unique".LookUp("Unique"), IsUnique),
																new("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))]);
	}
}
