namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a column of a result set.</summary>
/// <remarks>Base table and base column are taken from the column schema of the reader, where the driver provides them. They are
///          used to decide if a result can be edited (see <see cref="ISqlInterpreter.GetEditTargetAsync"/>).</remarks>
public sealed class SqlColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="ordinal">Position, starting with 0.</param>
	/// <param name="name">Name.</param>
	/// <param name="dataTypeName">Native data type name, empty if unknown.</param>
	/// <param name="type">.NET type of the values.</param>
	/// <param name="baseTable">Qualified and quoted name of the base table, NULL if unknown.</param>
	/// <param name="baseColumn">Name of the base column, NULL if unknown.</param>
	/// <param name="baseSchemaName">Unquoted name of the schema (or database) of the base table, NULL if unknown.</param>
	/// <param name="baseTableName">Unquoted name of the base table, NULL if unknown.</param>
	/// <param name="isExpression">Determines if the column is computed by an expression.</param>
	/// <param name="isKey">Determines if the base column is part of the key of its table, NULL if unknown.</param>
	/// <param name="allowDbNull">Determines if the base column allows NULL values, NULL if unknown.</param>
	public SqlColumn(int ordinal, string name, string dataTypeName, Type type, string? baseTable = null, string? baseColumn = null,
					 string? baseSchemaName = null, string? baseTableName = null, bool isExpression = false, bool? isKey = null,
					 bool? allowDbNull = null)
	{
		Ordinal = ordinal;
		Name = name;
		DataTypeName = dataTypeName;
		Type = type;
		BaseTable = baseTable;
		BaseColumn = baseColumn;
		BaseSchemaName = baseSchemaName;
		BaseTableName = baseTableName;
		IsExpression = isExpression;
		IsKey = isKey;
		AllowDbNull = allowDbNull;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position, starting with 0.</summary>
	public int Ordinal
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the native data type name, empty if unknown.</summary>
	public string DataTypeName
	{
		get;
	}


	/// <summary>Gets the .NET type of the values.</summary>
	public Type Type
	{
		get;
	}


	/// <summary>Gets the qualified and quoted name of the base table, NULL if unknown.</summary>
	public string? BaseTable
	{
		get;
	}


	/// <summary>Gets the name of the base column, NULL if unknown.</summary>
	public string? BaseColumn
	{
		get;
	}


	/// <summary>Gets the unquoted name of the schema (or database) of the base table, NULL if unknown.</summary>
	public string? BaseSchemaName
	{
		get;
	}


	/// <summary>Gets the unquoted name of the base table, NULL if unknown.</summary>
	public string? BaseTableName
	{
		get;
	}


	/// <summary>Gets if the column is computed by an expression.</summary>
	public bool IsExpression
	{
		get;
	}


	/// <summary>Gets if the base column is part of the key of its table, NULL if unknown.</summary>
	public bool? IsKey
	{
		get;
	}


	/// <summary>Gets if the base column allows NULL values, NULL if unknown.</summary>
	public bool? AllowDbNull
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
