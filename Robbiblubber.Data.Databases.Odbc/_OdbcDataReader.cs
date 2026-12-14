namespace Robbiblubber.Data.Databases.Odbc;

using System.Collections;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Globalization;



/// <summary>This class wraps an ODBC data reader, so that rows and result sets are read on the thread pool.</summary>
/// <remarks><para>A cancelled token cancels the command of the reader.</para>
///          <para>Columns of types that System.Data.Odbc does not know, like <c>datetimeoffset</c> (-155) and <c>time</c>
///          (<c>SS_TIME_EX</c>) of SQL Server, are read as text: their values are converted to <see cref="DateTimeOffset"/> and
///          <see cref="TimeSpan"/> when the type name says so, otherwise they stay texts. The schema of a result with such
///          columns has no base table information.</para></remarks>
internal sealed class _OdbcDataReader: DbDataReader
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Command.</summary>
	private readonly _OdbcCommand _Command;

	/// <summary>Wrapped reader.</summary>
	private readonly OdbcDataReader _Inner;

	/// <summary>Values of the decimal columns of the current row that have been read (see <see cref="GetValue"/>).</summary>
	private readonly Dictionary<int, object> _Decimals = [];

	/// <summary>Types of the columns of the current result that have been read; NULL for types System.Data.Odbc does not
	///          know.</summary>
	private readonly Dictionary<int, Type?> _Types = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="command">Command.</param>
	/// <param name="reader">Wrapped reader.</param>
	public _OdbcDataReader(_OdbcCommand command, OdbcDataReader reader)
	{
		_Command = command;
		_Inner = reader;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of a column as System.Data.Odbc reports it.</summary>
	/// <param name="ordinal">Index of the column.</param>
	/// <returns>Returns the type, NULL if System.Data.Odbc does not know the type of the column.</returns>
	private Type? _GetInnerType(int ordinal)
	{
		if(_Types.TryGetValue(ordinal, out Type? rval)) { return rval; }

		try { rval = _Inner.GetFieldType(ordinal); }
		catch(ArgumentException) { rval = null; }
		_Types[ordinal] = rval;
		return rval;
	}


	/// <summary>Gets the type of a column that System.Data.Odbc does not know, by its type name.</summary>
	/// <param name="ordinal">Index of the column.</param>
	/// <returns>Returns <see cref="DateTimeOffset"/> for <c>datetimeoffset</c>, <see cref="TimeSpan"/> for <c>time</c>, otherwise
	///          <see cref="string"/>.</returns>
	private Type _GetUnknownType(int ordinal)
	{
		string name;
		try { name = (_Inner.GetDataTypeName(ordinal) ?? string.Empty).Trim(); }
		catch(Exception ex) when (ex is ArgumentException or InvalidOperationException or OdbcException) { name = string.Empty; }

		if(name.Equals("datetimeoffset", StringComparison.OrdinalIgnoreCase)) { return typeof(DateTimeOffset); }
		if(name.Equals("time", StringComparison.OrdinalIgnoreCase)) { return typeof(TimeSpan); }
		return typeof(string);
	}


	/// <summary>Reads the value of a column of a type that System.Data.Odbc does not know.</summary>
	/// <param name="ordinal">Index of the column.</param>
	/// <returns>Returns the value, <see cref="DBNull.Value"/> for NULL; the text if it cannot be converted.</returns>
	private object _GetUnknownValue(int ordinal)
	{
		// GetValue needs the type map of System.Data.Odbc; GetString reads the value as text, and fails for NULL
		string text;
		try { text = _Inner.GetString(ordinal); }
		catch(InvalidCastException) { return DBNull.Value; }

		Type type = _GetUnknownType(ordinal);
		if((type == typeof(DateTimeOffset)) && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset dto)) { return dto; }
		if((type == typeof(TimeSpan)) && TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out TimeSpan ts)) { return ts; }
		return text;
	}


	/// <summary>Creates the schema of the current result without base information, for results with columns of types that
	///          System.Data.Odbc does not know.</summary>
	/// <returns>Returns the schema.</returns>
	private DataTable _CreateSchemaTable()
	{
		DataTable rval = new("SchemaTable") { Locale = CultureInfo.InvariantCulture };
		rval.Columns.Add(SchemaTableColumn.ColumnName, typeof(string));
		rval.Columns.Add(SchemaTableColumn.ColumnOrdinal, typeof(int));
		rval.Columns.Add(SchemaTableColumn.ColumnSize, typeof(int));
		rval.Columns.Add(SchemaTableColumn.DataType, typeof(Type));
		rval.Columns.Add("DataTypeName", typeof(string));
		rval.Columns.Add(SchemaTableColumn.AllowDBNull, typeof(bool));
		rval.Columns.Add(SchemaTableColumn.IsKey, typeof(bool));
		rval.Columns.Add(SchemaTableColumn.IsUnique, typeof(bool));
		rval.Columns.Add(SchemaTableColumn.BaseColumnName, typeof(string));
		rval.Columns.Add(SchemaTableColumn.BaseSchemaName, typeof(string));
		rval.Columns.Add(SchemaTableColumn.BaseTableName, typeof(string));

		for(int i = 0; i < _Inner.FieldCount; i++)
		{
			rval.Rows.Add(_Inner.GetName(i), i, -1, GetFieldType(i), GetDataTypeName(i), true, false, false, DBNull.Value, DBNull.Value, DBNull.Value);
		}
		return rval;
	}


	/// <summary>Runs a function of the reader on the thread pool; the token cancels the command.</summary>
	/// <param name="function">Function.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the function.</returns>
	private async Task<bool> _RunAsync(Func<bool> function, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _Command._Inner.Cancel(); } catch(Exception) {}
		});
		return await Task.Run(function, CancellationToken.None).ConfigureAwait(false);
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
		get { return _Inner[name]; }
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
	public override string GetDataTypeName(int ordinal)
	{
		return _Inner.GetDataTypeName(ordinal);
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
	/// <remarks>Columns of types that System.Data.Odbc does not know get a type by their type name (see the class).</remarks>
	public override Type GetFieldType(int ordinal)
	{
		return (_GetInnerType(ordinal) ?? _GetUnknownType(ordinal));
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
	/// <remarks>If System.Data.Odbc cannot describe a column, the schema is created without base information.</remarks>
	public override DataTable? GetSchemaTable()
	{
		try
		{
			return _Inner.GetSchemaTable();
		}
		catch(ArgumentException) when (Enumerable.Range(0, _Inner.FieldCount).Any(m => _GetInnerType(m) is null)) { return _CreateSchemaTable(); }
	}


	/// <inheritdoc/>
	public override string GetString(int ordinal)
	{
		return _Inner.GetString(ordinal);
	}


	/// <inheritdoc/>
	/// <remarks>Decimal values are read as text and converted; a value that does not fit into <see cref="decimal"/>, for example
	///          <c>NaN</c> or a number with more than 28 digits, is returned as text. Values of columns of unknown types are
	///          converted from their text (see the class).</remarks>
	public override object GetValue(int ordinal)
	{
		Type? type = _GetInnerType(ordinal);
		if(type is null) { return _GetUnknownValue(ordinal); }
		if(type != typeof(decimal)) { return _Inner.GetValue(ordinal); }
		if(_Decimals.TryGetValue(ordinal, out object? rval)) { return rval; }

		try
		{
			string text = _Inner.GetString(ordinal);
			rval = (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal d) ? d : text);
		}
		catch(InvalidCastException) { rval = _Inner.GetValue(ordinal); }

		_Decimals[ordinal] = rval;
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
	/// <remarks>Decimal columns and columns of unknown types are read with <see cref="GetValue"/>, so that their text is
	///          kept.</remarks>
	public override bool IsDBNull(int ordinal)
	{
		Type? type = _GetInnerType(ordinal);
		return (((type is null) || (type == typeof(decimal))) ? (GetValue(ordinal) is DBNull) : _Inner.IsDBNull(ordinal));
	}


	/// <inheritdoc/>
	public override bool NextResult()
	{
		_Decimals.Clear();
		_Types.Clear();
		return _OdbcException._Wrap(_Inner.NextResult);
	}


	/// <inheritdoc/>
	public override Task<bool> NextResultAsync(CancellationToken cancellationToken)
	{
		return _RunAsync(NextResult, cancellationToken);
	}


	/// <inheritdoc/>
	public override bool Read()
	{
		_Decimals.Clear();
		return _OdbcException._Wrap(_Inner.Read);
	}


	/// <inheritdoc/>
	public override Task<bool> ReadAsync(CancellationToken cancellationToken)
	{
		return _RunAsync(Read, cancellationToken);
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
