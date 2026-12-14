namespace Robbiblubber.Data.Databases.Remote;

using System.Data;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class represents a column of a table or view of a remote connection in the catalog.</summary>
public sealed class RemoteColumnItem: CatalogItemBase, IColumnItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>JDBC types with a length: CHAR, VARCHAR, NCHAR, NVARCHAR, BINARY, VARBINARY.</summary>
	private static readonly HashSet<long> _LENGTH_TYPES = [1, 12, -15, -9, -2, -3];

	/// <summary>JDBC types with precision and scale: NUMERIC, DECIMAL.</summary>
	private static readonly HashSet<long> _DECIMAL_TYPES = [2, 3];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="ordinal">Position, starting with 1.</param>
	/// <param name="dataType">Data type.</param>
	/// <param name="default">Default value, NULL if there is none.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="remarks">Remarks, NULL if there are none.</param>
	/// <param name="referencedTable">Qualified name of the table a foreign key references, NULL if there is none.</param>
	/// <param name="referencedColumn">Column a foreign key references, NULL if there is none.</param>
	internal RemoteColumnItem(RemoteCatalog catalog, ICatalogItem parent, RemoteTableItem table, string name, int ordinal, string dataType, string? @default,
							  CatalogItemFlag flags, string? remarks, string? referencedTable, string? referencedColumn):
			 base(catalog, parent, name, CatalogKind.Column, false, flags)
	{
		Table = table;
		Ordinal = ordinal;
		DataType = dataType;
		Default = @default;
		Remarks = remarks;
		ReferencedTable = referencedTable;
		ReferencedColumn = referencedColumn;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the data type of a column or parameter, with length or precision and scale where they matter.</summary>
	/// <param name="row">Row of the metadata.</param>
	/// <param name="sizeColumn">Column with the size, for example <c>COLUMN_SIZE</c>.</param>
	/// <param name="scaleColumn">Column with the scale, for example <c>DECIMAL_DIGITS</c>.</param>
	/// <returns>Returns the data type.</returns>
	internal static string _GetDataType(DataRow row, string sizeColumn, string scaleColumn)
	{
		string name = (RemoteCatalog._Text(row, "TYPE_NAME") ?? "?");
		if(name.Contains('(')) { return name; }

		long type = (RemoteCatalog._Number(row, "DATA_TYPE") ?? 0);
		long? size = RemoteCatalog._Number(row, sizeColumn);

		if(_LENGTH_TYPES.Contains(type) && (size is > 0 and < int.MaxValue))
		{
			return (name + "(" + size.Value.ToString(CultureInfo.InvariantCulture) + ")");
		}
		if(_DECIMAL_TYPES.Contains(type) && (size is > 0 and < int.MaxValue))
		{
			long scale = (RemoteCatalog._Number(row, scaleColumn) ?? 0);
			return (name + "(" + size.Value.ToString(CultureInfo.InvariantCulture) + ((scale > 0) ? ("," + scale.ToString(CultureInfo.InvariantCulture)) : string.Empty) + ")");
		}
		return name;
	}


	/// <summary>Gets the default value of a column.</summary>
	/// <param name="row">Row of the metadata.</param>
	/// <returns>Returns the default value, NULL if there is none.</returns>
	internal static string? _GetDefault(DataRow row)
	{
		string? rval = RemoteCatalog._Text(row, "COLUMN_DEF")?.Trim();
		if(string.IsNullOrEmpty(rval) || string.Equals(rval, "NULL", StringComparison.OrdinalIgnoreCase)) { return null; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public RemoteTableItem Table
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
	public string? ReferencedTable
	{
		get;
	}


	/// <inheritdoc/>
	public string? ReferencedColumn
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Table.QualifiedName + "." + ((RemoteCatalog) Catalog)._Language.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new("datatype", "databases:property.datatype".LookUp("Data type"), DataType),
									  new("notnull", "databases:property.notnull".LookUp("Not null"), Flags.HasFlag(CatalogItemFlag.NOT_NULL)),
									  new("default", "databases:property.default".LookUp("Default"), Default),
									  new("primarykey", "databases:property.primarykey".LookUp("Primary key"), Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)),
									  new("unique", "databases:property.unique".LookUp("Unique"), Flags.HasFlag(CatalogItemFlag.UNIQUE)),
									  new("generated", "databases:property.generated".LookUp("Generated"), Flags.HasFlag(CatalogItemFlag.GENERATED))];

		if(ReferencedTable is not null)
		{
			rval.Add(new("references", "databases:property.references".LookUp("References"),
						 ReferencedTable + ((ReferencedColumn is null) ? string.Empty : (" (" + ReferencedColumn + ")"))));
		}
		if(Remarks is not null) { rval.Add(new("remarks", "remote:property.remarks".LookUp("Remarks"), Remarks)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
