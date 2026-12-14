namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface are column items.</summary>
/// <remarks>Primary key, foreign key, unique and NOT NULL are available through <see cref="ICatalogItem.Flags"/>.</remarks>
public interface IColumnItem: ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position of the column, starting with 1.</summary>
	public int Ordinal { get; }


	/// <summary>Gets the native data type as written in DDL, for example <c>varchar(50)</c>.</summary>
	public string DataType { get; }


	/// <summary>Gets the default expression, NULL if the column has none.</summary>
	public string? Default { get; }


	/// <summary>Gets the qualified name of the referenced table, NULL if the column is not a foreign key.</summary>
	public string? ReferencedTable { get; }


	/// <summary>Gets the name of the referenced column, NULL if the column is not a foreign key.</summary>
	public string? ReferencedColumn { get; }
}
