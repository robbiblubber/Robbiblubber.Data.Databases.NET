namespace Robbiblubber.Data.Databases.Oracle;

using System.Collections;
using System.Data;
using System.Data.Common;
using System.Globalization;

using global::Oracle.ManagedDataAccess.Client;
using global::Oracle.ManagedDataAccess.Types;



/// <summary>This class wraps an ODP.NET data reader: it reads values that have no fitting .NET type as text and names the
///          data types of the columns as Oracle does.</summary>
/// <remarks><para>Numbers that do not fit into <see cref="decimal"/>, for example with more than 28 digits or <c>1/3</c>, are
///          returned as their text, as the ODBC provider does. <c>INTERVAL YEAR TO MONTH</c> is read as text, for example
///          <c>+01-02</c>, not as a number of months. Values that ODP.NET cannot read, for example object types without a type
///          mapping (<c>SDO_GEOMETRY</c>), are returned as their text if ODP.NET has one, otherwise as the name of their type in
///          parentheses.</para>
///          <para><see cref="GetDataTypeName"/> returns the Oracle name of the type, for example <c>NUMBER</c> for
///          <see cref="OracleDbType.Decimal"/>.</para></remarks>
internal sealed class _OracleDataReader: DbDataReader
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Oracle names of the types of ODP.NET.</summary>
	private static readonly Dictionary<string, string> _TypeNames = new(StringComparer.OrdinalIgnoreCase)
	{
		["Decimal"] = "NUMBER", ["Int16"] = "NUMBER", ["Int32"] = "NUMBER", ["Int64"] = "NUMBER", ["Byte"] = "NUMBER", ["Single"] = "NUMBER", ["Double"] = "NUMBER",
		["Varchar2"] = "VARCHAR2", ["NVarchar2"] = "NVARCHAR2", ["Char"] = "CHAR", ["NChar"] = "NCHAR", ["Date"] = "DATE", ["TimeStamp"] = "TIMESTAMP",
		["TimeStampTZ"] = "TIMESTAMP WITH TIME ZONE", ["TimeStampLTZ"] = "TIMESTAMP WITH LOCAL TIME ZONE", ["IntervalYM"] = "INTERVAL YEAR TO MONTH",
		["IntervalDS"] = "INTERVAL DAY TO SECOND", ["Raw"] = "RAW", ["LongRaw"] = "LONG RAW", ["Long"] = "LONG", ["Clob"] = "CLOB", ["NClob"] = "NCLOB",
		["Blob"] = "BLOB", ["BFile"] = "BFILE", ["BinaryFloat"] = "BINARY_FLOAT", ["BinaryDouble"] = "BINARY_DOUBLE", ["Boolean"] = "BOOLEAN",
		["Json"] = "JSON", ["XmlType"] = "XMLTYPE", ["Vector"] = "VECTOR", ["RefCursor"] = "REF CURSOR", ["Object"] = "OBJECT", ["Array"] = "VARRAY",
		["Table"] = "TABLE", ["Ref"] = "REF"
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Wrapped reader.</summary>
	private readonly OracleDataReader _Inner;

	/// <summary>Values of the current row that have been read (see <see cref="GetValue"/>).</summary>
	private readonly Dictionary<int, object> _Values = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="reader">Wrapped reader.</param>
	public _OracleDataReader(OracleDataReader reader)
	{
		_Inner = reader;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a column is read as text instead of the .NET type of ODP.NET.</summary>
	/// <param name="ordinal">Column.</param>
	/// <returns>Returns TRUE for <c>INTERVAL YEAR TO MONTH</c>.</returns>
	private bool _IsText(int ordinal)
	{
		return (_Inner.GetProviderSpecificFieldType(ordinal) == typeof(OracleIntervalYM));
	}


	/// <summary>Reads a value that ODP.NET cannot return as a .NET value.</summary>
	/// <param name="ordinal">Column.</param>
	/// <returns>Returns the text of the value, or the name of its type in parentheses.</returns>
	private object _ReadText(int ordinal)
	{
		try
		{
			object value = _Inner.GetProviderSpecificValue(ordinal);
			if((value is INullable n) && n.IsNull) { return DBNull.Value; }
			if(value is OracleDecimal d) { return d.ToString(); }
			if(Convert.ToString(value, CultureInfo.InvariantCulture) is string text && (text.Length > 0) && (text != value.GetType().FullName)) { return text; }
		}
		catch(Exception ex) when (ex is not OperationCanceledException) {}

		return ("(" + GetDataTypeName(ordinal) + ")");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbDataReader                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override object this[int ordinal]
	{
		get { return GetValue(ordinal); }
	}


	/// <inheritdoc/>
	public override object this[string name]
	{
		get { return GetValue(GetOrdinal(name)); }
	}


	/// <inheritdoc/>
	public override int Depth
	{
		get { return _Inner.Depth; }
	}


	/// <inheritdoc/>
	public override int FieldCount
	{
		get { return _Inner.FieldCount; }
	}


	/// <inheritdoc/>
	public override bool HasRows
	{
		get { return _Inner.HasRows; }
	}


	/// <inheritdoc/>
	public override bool IsClosed
	{
		get { return _Inner.IsClosed; }
	}


	/// <inheritdoc/>
	public override int RecordsAffected
	{
		get { return _Inner.RecordsAffected; }
	}


	/// <inheritdoc/>
	public override bool GetBoolean(int ordinal)
	{
		return _Inner.GetBoolean(ordinal);
	}


	/// <inheritdoc/>
	public override byte GetByte(int ordinal)
	{
		return _Inner.GetByte(ordinal);
	}


	/// <inheritdoc/>
	public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length)
	{
		return _Inner.GetBytes(ordinal, dataOffset, buffer, bufferOffset, length);
	}


	/// <inheritdoc/>
	public override char GetChar(int ordinal)
	{
		return _Inner.GetChar(ordinal);
	}


	/// <inheritdoc/>
	public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length)
	{
		return _Inner.GetChars(ordinal, dataOffset, buffer, bufferOffset, length);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the Oracle name of the type, for example <c>NUMBER</c> or <c>TIMESTAMP WITH TIME ZONE</c>.</remarks>
	public override string GetDataTypeName(int ordinal)
	{
		string rval = _Inner.GetDataTypeName(ordinal);
		return (_TypeNames.TryGetValue(rval, out string? name) ? name : rval.ToUpperInvariant());
	}


	/// <inheritdoc/>
	public override DateTime GetDateTime(int ordinal)
	{
		return _Inner.GetDateTime(ordinal);
	}


	/// <inheritdoc/>
	public override decimal GetDecimal(int ordinal)
	{
		return _Inner.GetDecimal(ordinal);
	}


	/// <inheritdoc/>
	public override double GetDouble(int ordinal)
	{
		return _Inner.GetDouble(ordinal);
	}


	/// <inheritdoc/>
	public override IEnumerator GetEnumerator()
	{
		return new DbEnumerator(this, false);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="string"/> for columns read as text and for columns of types without a .NET type.</remarks>
	public override Type GetFieldType(int ordinal)
	{
		try
		{
			if(_IsText(ordinal)) { return typeof(string); }
			Type rval = _Inner.GetFieldType(ordinal);
			return ((rval == typeof(object)) ? typeof(string) : rval);
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return typeof(string); }
	}


	/// <inheritdoc/>
	public override float GetFloat(int ordinal)
	{
		return _Inner.GetFloat(ordinal);
	}


	/// <inheritdoc/>
	public override Guid GetGuid(int ordinal)
	{
		return _Inner.GetGuid(ordinal);
	}


	/// <inheritdoc/>
	public override short GetInt16(int ordinal)
	{
		return _Inner.GetInt16(ordinal);
	}


	/// <inheritdoc/>
	public override int GetInt32(int ordinal)
	{
		return _Inner.GetInt32(ordinal);
	}


	/// <inheritdoc/>
	public override long GetInt64(int ordinal)
	{
		return _Inner.GetInt64(ordinal);
	}


	/// <inheritdoc/>
	public override string GetName(int ordinal)
	{
		return _Inner.GetName(ordinal);
	}


	/// <inheritdoc/>
	public override int GetOrdinal(string name)
	{
		return _Inner.GetOrdinal(name);
	}


	/// <inheritdoc/>
	public override DataTable? GetSchemaTable()
	{
		return _Inner.GetSchemaTable();
	}


	/// <inheritdoc/>
	public override string GetString(int ordinal)
	{
		return ((GetValue(ordinal) is string rval) ? rval : _Inner.GetString(ordinal));
	}


	/// <inheritdoc/>
	/// <remarks>Values without a fitting .NET type are returned as text (see the remarks of the class).</remarks>
	public override object GetValue(int ordinal)
	{
		if(_Values.TryGetValue(ordinal, out object? rval)) { return rval; }

		if(_Inner.IsDBNull(ordinal)) { rval = DBNull.Value; }
		else if(_IsText(ordinal)) { rval = _ReadText(ordinal); }
		else
		{
			try { rval = _Inner.GetValue(ordinal); }
			catch(Exception ex) when (ex is not OperationCanceledException) { rval = _ReadText(ordinal); }
		}

		_Values[ordinal] = rval;
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Reads the values with <see cref="GetValue"/>.</remarks>
	public override int GetValues(object[] values)
	{
		ArgumentNullException.ThrowIfNull(values);

		int rval = Math.Min(values.Length, _Inner.FieldCount);
		for(int i = 0; i < rval; i++) { values[i] = GetValue(i); }
		return rval;
	}


	/// <inheritdoc/>
	public override bool IsDBNull(int ordinal)
	{
		return (_Values.TryGetValue(ordinal, out object? value) ? (value is DBNull) : _Inner.IsDBNull(ordinal));
	}


	/// <inheritdoc/>
	public override bool NextResult()
	{
		_Values.Clear();
		return _Inner.NextResult();
	}


	/// <inheritdoc/>
	public override async Task<bool> NextResultAsync(CancellationToken cancellationToken)
	{
		_Values.Clear();
		return await _Inner.NextResultAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	public override bool Read()
	{
		_Values.Clear();
		return _Inner.Read();
	}


	/// <inheritdoc/>
	public override async Task<bool> ReadAsync(CancellationToken cancellationToken)
	{
		_Values.Clear();
		return await _Inner.ReadAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	public override void Close()
	{
		_Inner.Close();
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Inner.Dispose(); }
		base.Dispose(disposing);
	}
}
