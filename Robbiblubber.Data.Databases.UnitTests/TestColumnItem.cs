namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class implements a column item for tests.</summary>
public sealed class TestColumnItem: CatalogItemBase, IColumnItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="name">Name.</param>
	/// <param name="dataType">Data type.</param>
	/// <param name="flags">Flags.</param>
	public TestColumnItem(CatalogBase catalog, ICatalogItem parent, string name, string dataType, CatalogItemFlag flags = CatalogItemFlag.NONE):
						  base(catalog, parent, name, CatalogKind.Column, false, flags)
	{
		DataType = dataType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IColumnItem                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public int Ordinal
	{
		get { return 1; }
	}


	/// <inheritdoc/>
	public string DataType
	{
		get;
	}


	/// <inheritdoc/>
	public string? Default
	{
		get { return null; }
	}


	/// <inheritdoc/>
	public string? ReferencedTable
	{
		get { return null; }
	}


	/// <inheritdoc/>
	public string? ReferencedColumn
	{
		get { return null; }
	}
}
