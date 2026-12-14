namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class implements a column of a table or view of an ODBC catalog.</summary>
/// <remarks>The data type is the type name of the driver, with length or precision where the type has one; foreign keys are
///          not known (<see cref="OdbcTableItem.HasForeignKeys"/>).</remarks>
public sealed class OdbcColumnItem: CatalogItemBase, IColumnItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>SQL types (<c>DATA_TYPE</c>) with a length: CHAR, VARCHAR, LONGVARCHAR, WCHAR, WVARCHAR, BINARY, VARBINARY.</summary>
	private static readonly HashSet<long> _LENGTH_TYPES = [1, 12, -8, -9, -2, -3];

	/// <summary>SQL types (<c>DATA_TYPE</c>) with precision and scale: NUMERIC, DECIMAL.</summary>
	private static readonly HashSet<long> _DECIMAL_TYPES = [2, 3];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item (the columns folder).</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="ordinal">Position, starting with 1.</param>
	/// <param name="dataType">Data type.</param>
	/// <param name="default">Default as the driver reports it, NULL for none.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="remarks">Remarks, NULL for none.</param>
	internal OdbcColumnItem(OdbcCatalog catalog, ICatalogItem parent, OdbcTableItem table, string name, int ordinal, string dataType, string? @default,
							CatalogItemFlag flags, string? remarks): base(catalog, parent, name, CatalogKind.Column, false, flags)
	{
		Table = table;
		Ordinal = ordinal;
		DataType = dataType;
		Default = @default;
		Remarks = remarks;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the data type of a row of the collection <c>Columns</c>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the type name, with length for character and binary types and with precision and scale for decimal
	///          types.</returns>
	internal static string _GetDataType(DataRow row)
	{
		string name = (OdbcCatalog._Text(row, "TYPE_NAME") ?? "?");
		if(name.Contains('(')) { return name; }

		long type = (OdbcCatalog._Number(row, "DATA_TYPE") ?? 0);
		long? size = OdbcCatalog._Number(row, "COLUMN_SIZE");
		if(_LENGTH_TYPES.Contains(type) && (size is > 0 and < int.MaxValue))
		{
			return (name + "(" + size.Value.ToString(CultureInfo.InvariantCulture) + ")");
		}
		if(_DECIMAL_TYPES.Contains(type) && (size is > 0))
		{
			long scale = (OdbcCatalog._Number(row, "DECIMAL_DIGITS") ?? 0);
			return (name + "(" + size.Value.ToString(CultureInfo.InvariantCulture) + ((scale > 0) ? ("," + scale.ToString(CultureInfo.InvariantCulture)) : string.Empty) + ")");
		}
		return name;
	}


	/// <summary>Gets the default of a row of the collection <c>Columns</c>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the default, NULL for none.</returns>
	internal static string? _GetDefault(DataRow row)
	{
		string? rval = OdbcCatalog._Text(row, "COLUMN_DEF");
		if((rval is null) || string.Equals(rval, "NULL", StringComparison.OrdinalIgnoreCase)) { return null; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public OdbcTableItem Table
	{
		get;
	}


	/// <summary>Gets the remarks, NULL if there are none.</summary>
	public string? Remarks
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IColumnItem                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public int Ordinal
	{
		get;
	}


	/// <inheritdoc/>
	public string DataType
	{
		get;
	}


	/// <inheritdoc/>
	public string? Default
	{
		get;
	}


	/// <inheritdoc/>
	/// <remarks>Foreign keys are not known, always NULL.</remarks>
	public string? ReferencedTable
	{
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>Foreign keys are not known, always NULL.</remarks>
	public string? ReferencedColumn
	{
		get { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Table.QualifiedName + "." + ((OdbcCatalog) Catalog)._Language.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new("datatype", "databases:property.datatype".LookUp("Data type"), DataType),
									  new("notnull", "databases:property.notnull".LookUp("Not null"), Flags.HasFlag(CatalogItemFlag.NOT_NULL)),
									  new("default", "databases:property.default".LookUp("Default"), Default),
									  new("primarykey", "databases:property.primarykey".LookUp("Primary key"), Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)),
									  new("unique", "databases:property.unique".LookUp("Unique"), Flags.HasFlag(CatalogItemFlag.UNIQUE))];
		if(Remarks is not null) { rval.Add(new("remarks", "odbc:property.remarks".LookUp("Remarks"), Remarks)); }
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
