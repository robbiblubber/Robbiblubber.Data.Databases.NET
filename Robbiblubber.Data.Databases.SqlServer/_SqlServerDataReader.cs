namespace Robbiblubber.Data.Databases.SqlServer;

using System.Collections;
using System.Data;
using System.Data.Common;
using System.Data.SqlTypes;
using System.Globalization;

using Microsoft.Data.SqlClient;



/// <summary>This class wraps a SqlClient reader and reads values that have no fitting .NET type.</summary>
/// <remarks><para>Columns of <c>decimal</c> and <c>numeric</c> with a precision above 28 are read as text, so values with more
///          digits than <see cref="decimal"/> holds are read exactly (<see cref="SqlServerCapabilities.LARGE_NUMBERS"/>).</para>
///          <para>Columns of CLR types (<c>hierarchyid</c>, <c>geometry</c>, <c>geography</c> and user-defined CLR types) are read
///          as their bytes; SqlClient cannot read them without the assemblies of the types
///          (<see cref="SqlServerCapabilities.CLR_TYPES"/>).</para>
///          <para>Values of types that are no simple .NET types are read as text, for example <c>vector</c> as a JSON array
///          (<c>[1,2,3]</c>).</para></remarks>
internal sealed class _SqlServerDataReader: DbDataReader
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Types that are passed on as they are.</summary>
	private static readonly HashSet<Type> _SimpleTypes =
	[
		typeof(string), typeof(bool), typeof(byte), typeof(short), typeof(int), typeof(long), typeof(decimal), typeof(float), typeof(double),
		typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan), typeof(Guid), typeof(byte[]), typeof(object)
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Wrapped reader.</summary>
	private readonly SqlDataReader _Inner;

	/// <summary>Values of the current row that have been read, by their ordinal.</summary>
	private readonly Dictionary<int, object> _Values = [];

	/// <summary>How the columns of the current result are read, NULL until it is needed.</summary>
	private _Mode[]? _Modes = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="reader">Wrapped reader.</param>
	public _SqlServerDataReader(SqlDataReader reader)
	{
		_Inner = reader;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets how a column is read.</summary>
	/// <param name="ordinal">Ordinal.</param>
	/// <returns>Returns the mode.</returns>
	private _Mode _GetMode(int ordinal)
	{
		if(_Modes is null)
		{
			_Mode[] modes = new _Mode[_Inner.FieldCount];
			System.Collections.ObjectModel.ReadOnlyCollection<DbColumn>? schema = null;
			try { schema = _Inner.GetColumnSchema(); }
			catch(Exception ex) when (ex is not OperationCanceledException) {}

			for(int i = 0; i < modes.Length; i++)
			{
				DbColumn? c = (((schema is not null) && (i < schema.Count)) ? schema[i] : null);
				string type = _Inner.GetDataTypeName(i);
				if(type.Contains('.')) { modes[i] = _Mode.BYTES; continue; }
				if((type.Equals("decimal", StringComparison.OrdinalIgnoreCase) || type.Equals("numeric", StringComparison.OrdinalIgnoreCase)) && (c?.NumericPrecision > 28))
				{
					modes[i] = _Mode.TEXT;
					continue;
				}

				try
				{
					Type t = _Inner.GetFieldType(i);
					if(!_SimpleTypes.Contains(t)) { modes[i] = _Mode.TEXT; }
				}
				catch(Exception ex) when (ex is not OperationCanceledException) { modes[i] = _Mode.BYTES; }
			}
			_Modes = modes;
		}
		return ((ordinal < _Modes.Length) ? _Modes[ordinal] : _Mode.VALUE);
	}


	/// <summary>Reads a value as text.</summary>
	/// <param name="ordinal">Ordinal.</param>
	/// <returns>Returns the text, or the type name in parentheses if the value cannot be read.</returns>
	private object _ReadText(int ordinal)
	{
		try
		{
			object value = _Inner.GetSqlValue(ordinal);
			if((value is INullable n) && n.IsNull) { return DBNull.Value; }
			if(value is SqlDecimal d) { return d.ToString(); }
			if(value is Microsoft.Data.SqlTypes.SqlVector<float> v)
			{
				return (v.IsNull ? DBNull.Value : ("[" + string.Join(",", v.Memory.ToArray().Select(m => m.ToString("R", CultureInfo.InvariantCulture))) + "]"));
			}
			if(Convert.ToString(value, CultureInfo.InvariantCulture) is string text && (text.Length > 0) && (text != value.GetType().FullName)) { return text; }
		}
		catch(Exception ex) when (ex is not OperationCanceledException) {}

		try
		{
			object value = _Inner.GetValue(ordinal);
			if(Convert.ToString(value, CultureInfo.InvariantCulture) is string text && (text.Length > 0) && (text != value.GetType().FullName)) { return text; }
		}
		catch(Exception ex) when (ex is not OperationCanceledException) {}

		return ("(" + GetDataTypeName(ordinal) + ")");
	}


	/// <summary>Reads a value as bytes.</summary>
	/// <param name="ordinal">Ordinal.</param>
	/// <returns>Returns the bytes, or the type name in parentheses if the value cannot be read.</returns>
	private object _ReadBytes(int ordinal)
	{
		try
		{
			SqlBytes bytes = _Inner.GetSqlBytes(ordinal);
			return (bytes.IsNull ? DBNull.Value : bytes.Value);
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
	/// <remarks>Returns the names of CLR types without the database that SqlClient reports, and without <c>sys.</c> for the system types (<c>hierarchyid</c>, <c>geometry</c>, <c>geography</c>).</remarks>
	public override string GetDataTypeName(int ordinal)
	{
		string rval = _Inner.GetDataTypeName(ordinal);
		string[] parts = rval.Split('.');
		if(parts.Length < 3) { return rval; }

		return (parts[^2].Equals("sys", StringComparison.OrdinalIgnoreCase) ? parts[^1] : (parts[^2] + "." + parts[^1]));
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
	/// <remarks>Returns <see cref="string"/> for values read as text and <see cref="byte"/> arrays for values read as bytes.</remarks>
	public override Type GetFieldType(int ordinal)
	{
		return (_GetMode(ordinal) switch
		{
			_Mode.TEXT => typeof(string),
			_Mode.BYTES => typeof(byte[]),
			_ => _Inner.GetFieldType(ordinal)
		});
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
		return ((_GetMode(ordinal) == _Mode.VALUE) ? _Inner.GetString(ordinal) : Convert.ToString(GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty);
	}


	/// <inheritdoc/>
	/// <remarks>See the remarks of the class.</remarks>
	public override object GetValue(int ordinal)
	{
		if(_Values.TryGetValue(ordinal, out object? rval)) { return rval; }

		if(_Inner.IsDBNull(ordinal)) { rval = DBNull.Value; }
		else
		{
			switch(_GetMode(ordinal))
			{
				case _Mode.TEXT:
					rval = _ReadText(ordinal);
					break;
				case _Mode.BYTES:
					rval = _ReadBytes(ordinal);
					break;
				default:
					try { rval = _Inner.GetValue(ordinal); }
					catch(Exception ex) when (ex is not OperationCanceledException) { rval = _ReadText(ordinal); }
					break;
			}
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
		_Modes = null;
		return _Inner.NextResult();
	}


	/// <inheritdoc/>
	public override async Task<bool> NextResultAsync(CancellationToken cancellationToken)
	{
		_Values.Clear();
		_Modes = null;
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


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [enum] _Mode                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This enumeration defines how a column is read.</summary>
	private enum _Mode
	{
		/// <summary>As SqlClient reads it.</summary>
		VALUE = 0,

		/// <summary>As text.</summary>
		TEXT = 1,

		/// <summary>As bytes.</summary>
		BYTES = 2
	}
}
