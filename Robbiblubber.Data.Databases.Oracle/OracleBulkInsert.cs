namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Globalization;
using System.Text;

using global::Oracle.ManagedDataAccess.Client;
using global::Oracle.ManagedDataAccess.Types;



/// <summary>This class implements the bulk insert for Oracle with array binding.</summary>
/// <remarks><para>Each batch is sent as one <c>INSERT</c> with a parameter per column whose value is an array of the values of all
///          rows of the batch (<see cref="OracleCommand.ArrayBindCount"/>), so the server inserts the batch in one round trip. The
///          parameter types follow the columns: numbers are bound as <c>NUMBER</c> (exact), LOBs as LOBs, so strings and binary
///          values of any length can be inserted. Values of another .NET type are converted, for example text to numbers with
///          the invariant culture, and text is converted to intervals of the type <c>INTERVAL YEAR TO MONTH</c>.</para>
///          <para>The default batch size is 1,000 rows; there is no parameter limit. A failed batch inserts none of its rows: array
///          DML keeps the rows before the failed one, so each batch is protected by a savepoint, which is rolled back when the
///          batch fails. In a transaction of the caller the rows of the batches before stay inserted and the transaction goes
///          on.</para>
///          <para>As guest of a generic provider (ODBC), each batch is sent as one <c>INSERT ALL</c> of literals
///          (<see cref="OracleLanguage.FormatLiteral"/>), 100 rows by default; text and binary values that are too long for a
///          literal are passed as parameters.</para></remarks>
public class OracleBulkInsert: SqlBulkInsert
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the savepoint before a batch.</summary>
	private const string _BATCH_SAVEPOINT = "databases_bulk";

	/// <summary>Maximum length of a text that is sent as literal; a literal has at most 4,000 bytes, a character at most four.</summary>
	private const int _MAX_TEXT_LITERAL = 1000;

	/// <summary>Maximum length of a binary value that is sent as literal (<c>HEXTORAW</c> of 4,000 hexadecimal digits).</summary>
	private const int _MAX_BINARY_LITERAL = 2000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parameter types of the columns, for array binding.</summary>
	private OracleDbType[]? _Types = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="options">Options.</param>
	/// <param name="ownsTransaction">Determines if the bulk insert has begun the transaction itself.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	protected internal OracleBulkInsert(OracleInterpreter interpreter, string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction):
		base(interpreter, table, columns, options, ownsTransaction)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the parameter type of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the type of the data type of the column, for example <see cref="OracleDbType.Decimal"/> for
	///          <c>NUMBER</c> and <c>FLOAT</c>; <see cref="OracleDbType.Varchar2"/> if the type is unknown.</returns>
	internal static OracleDbType _GetDbType(SqlColumn column)
	{
		string name = column.DataTypeName.Trim().ToUpperInvariant();
		int n = name.IndexOf('(');
		if(n >= 0) { name = (name[..n] + name[(name.IndexOf(')', n) + 1)..]).Trim(); }
		switch(name)
		{
			case "NUMBER" or "FLOAT" or "INTEGER" or "DECIMAL" or "SMALLINT" or "REAL" or "DOUBLE PRECISION": return OracleDbType.Decimal;
			case "BINARY_DOUBLE": return OracleDbType.BinaryDouble;
			case "BINARY_FLOAT": return OracleDbType.BinaryFloat;
			case "VARCHAR2" or "VARCHAR" or "ROWID" or "UROWID": return OracleDbType.Varchar2;
			case "NVARCHAR2": return OracleDbType.NVarchar2;
			case "CHAR": return OracleDbType.Char;
			case "NCHAR": return OracleDbType.NChar;
			case "CLOB": return OracleDbType.Clob;
			case "NCLOB": return OracleDbType.NClob;
			case "LONG": return OracleDbType.Long;
			case "DATE": return OracleDbType.Date;
			case "TIMESTAMP": return OracleDbType.TimeStamp;
			case "TIMESTAMP WITH TIME ZONE": return OracleDbType.TimeStampTZ;
			case "TIMESTAMP WITH LOCAL TIME ZONE": return OracleDbType.TimeStampLTZ;
			case "INTERVAL DAY TO SECOND": return OracleDbType.IntervalDS;
			case "INTERVAL YEAR TO MONTH": return OracleDbType.IntervalYM;
			case "RAW": return OracleDbType.Raw;
			case "BLOB": return OracleDbType.Blob;
			case "LONG RAW": return OracleDbType.LongRaw;
			case "BOOLEAN": return OracleDbType.Boolean;
			case "JSON": return OracleDbType.Json;
		}
		if(!Enum.TryParse(column.DataTypeName, true, out OracleDbType rval) || (!Enum.IsDefined(rval))) { return OracleDbType.Varchar2; }
		return rval switch
		{
			OracleDbType.Byte or OracleDbType.Int16 or OracleDbType.Int32 or OracleDbType.Int64 or OracleDbType.Single or OracleDbType.Double => OracleDbType.Decimal,
			OracleDbType.RefCursor or OracleDbType.BFile or OracleDbType.Object or OracleDbType.Array or OracleDbType.Ref => OracleDbType.Varchar2,
			_ => rval
		};
	}


	/// <summary>Converts a value for a parameter type.</summary>
	/// <param name="value">Value.</param>
	/// <param name="type">Parameter type.</param>
	/// <returns>Returns the value to bind, <see cref="DBNull.Value"/> for NULL.</returns>
	/// <exception cref="FormatException">Thrown when text cannot be converted.</exception>
	internal static object _Convert(object? value, OracleDbType type)
	{
		if((value is null) || (value is DBNull)) { return DBNull.Value; }

		CultureInfo inv = CultureInfo.InvariantCulture;
		switch(type)
		{
			case OracleDbType.Decimal:
				return value switch
				{
					string s => decimal.Parse(s.Trim(), NumberStyles.Float, inv),
					bool b => (b ? 1m : 0m),
					Enum e => Convert.ToInt64(e, inv),
					_ => value
				};
			case OracleDbType.BinaryDouble:
				return ((value is string d) ? double.Parse(d.Trim(), NumberStyles.Float, inv) : Convert.ToDouble(value, inv));
			case OracleDbType.BinaryFloat:
				return ((value is string f) ? float.Parse(f.Trim(), NumberStyles.Float, inv) : Convert.ToSingle(value, inv));
			case OracleDbType.Varchar2 or OracleDbType.NVarchar2 or OracleDbType.Char or OracleDbType.NChar or OracleDbType.Clob or OracleDbType.NClob or
				 OracleDbType.Long or OracleDbType.Json or OracleDbType.XmlType:
				return value switch
				{
					string => value,
					DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", inv).TrimEnd('.'),
					IFormattable n => n.ToString(null, inv),
					_ => (value.ToString() ?? string.Empty)
				};
			case OracleDbType.Date or OracleDbType.TimeStamp or OracleDbType.TimeStampLTZ:
				return value switch
				{
					string s => DateTime.Parse(s, inv, DateTimeStyles.AllowWhiteSpaces),
					DateOnly da => da.ToDateTime(TimeOnly.MinValue),
					DateTimeOffset dto => dto.DateTime,
					_ => value
				};
			case OracleDbType.TimeStampTZ:
				return value switch
				{
					string s => DateTimeOffset.Parse(s, inv, DateTimeStyles.AllowWhiteSpaces),
					DateOnly da => da.ToDateTime(TimeOnly.MinValue),
					_ => value
				};
			case OracleDbType.IntervalDS:
				return ((value is string ts) ? TimeSpan.Parse(ts.Trim(), inv) : value);
			case OracleDbType.IntervalYM:
				return value switch
				{
					string s => new OracleIntervalYM(s.Trim()),
					long or int => new OracleIntervalYM(Convert.ToInt64(value, inv)),
					_ => value
				};
			case OracleDbType.Boolean:
				return value switch
				{
					string s => (bool.TryParse(s.Trim(), out bool b) ? b : (decimal.Parse(s.Trim(), NumberStyles.Float, inv) != 0)),
					bool => value,
					_ => (Convert.ToDecimal(value, inv) != 0)
				};
			case OracleDbType.Raw or OracleDbType.Blob or OracleDbType.LongRaw:
				return ((value is string hex) ? Convert.FromHexString(hex.Trim()) : value);
		}
		return value;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends a batch with array binding.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="rows">Rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been inserted.</returns>
	private async Task _ArrayInsertAsync(OracleConnection connection, IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		_Types ??= Columns.Select(_GetDbType).ToArray();

		await using OracleCommand cmd = connection.CreateCommand();
		cmd.BindByName = true;
		cmd.CommandText = _CreateInsertText(1);
		cmd.Transaction = (_Provider.Transaction as OracleTransaction);
		cmd.ArrayBindCount = rows.Count;
		for(int i = 0; i < Columns.Count; i++)
		{
			object[] values = new object[rows.Count];
			for(int j = 0; j < rows.Count; j++) { values[j] = _Convert(rows[j][i], _Types[i]); }

			OracleParameter p = cmd.CreateParameter();
			p.ParameterName = _GetParameterName(i);
			p.OracleDbType = _Types[i];
			p.Value = values;
			cmd.Parameters.Add(p);
		}

		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { cmd.Cancel(); } catch(Exception) {}
		});
		if(cmd.Transaction is null)
		{
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
			return;
		}

		await _ExecuteAsync(connection, "SAVEPOINT " + _BATCH_SAVEPOINT, cancellationToken).ConfigureAwait(false);
		try
		{
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			try { await _ExecuteAsync(connection, "ROLLBACK TO SAVEPOINT " + _BATCH_SAVEPOINT, CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
			throw;
		}
	}


	/// <summary>Executes a statement without results in the transaction of the provider.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private async Task _ExecuteAsync(OracleConnection connection, string sql, CancellationToken cancellationToken)
	{
		await using OracleCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = (_Provider.Transaction as OracleTransaction);
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Sends a batch as one <c>INSERT ALL</c> of literals.</summary>
	/// <param name="rows">Rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been inserted.</returns>
	/// <remarks>Text and binary values that are too long for a literal are passed as parameters.</remarks>
	private async Task _LiteralInsertAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _Provider.Connection.CreateCommand();
		string value(object? v)
		{
			if(((v is string s) && (s.Length > _MAX_TEXT_LITERAL)) || ((v is byte[] b) && (b.Length > _MAX_BINARY_LITERAL)))
			{
				DbParameter p = cmd.CreateParameter();
				p.ParameterName = _GetParameterName(cmd.Parameters.Count);
				p.Value = v;
				cmd.Parameters.Add(p);
				return p.ParameterName;
			}
			return _Interpreter.Language.FormatLiteral(v);
		}

		string into = ("    INTO " + Table + " (" + string.Join(", ", Columns.Select(m => _Interpreter.Language.QuoteIdentifier(m.Name))) + ") VALUES (");
		StringBuilder text = new("INSERT ALL\n");
		foreach(object?[] i in rows)
		{
			cancellationToken.ThrowIfCancellationRequested();
			text.Append(into).Append(string.Join(", ", i.Select(value))).Append(")\n");
		}
		text.Append("SELECT 1 FROM DUAL");

		cmd.CommandText = text.ToString();
		cmd.Transaction = _Provider.Transaction;
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { cmd.Cancel(); } catch(Exception) {}
		});
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlBulkInsert                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns 1,000 with ODP.NET, 100 as guest.</remarks>
	protected override int _DefaultBatchSize
	{
		get { return ((_Provider.Connection is OracleConnection) ? 1000 : 100); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="int.MaxValue"/>: array binding has one parameter per column, the <c>INSERT ALL</c> of the guest
	///          one for each value that is too long for a literal.</remarks>
	protected override int _MaxParameters
	{
		get { return int.MaxValue; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>:p</c> and the index.</remarks>
	protected override string _GetParameterName(int index)
	{
		return (":p" + index.ToString(CultureInfo.InvariantCulture));
	}


	/// <inheritdoc/>
	/// <remarks>Sends the rows with array binding, as guest as <c>INSERT ALL</c> of literals.</remarks>
	protected override Task _ExecuteBatchAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		if(_Provider.Connection is OracleConnection connection) { return _ArrayInsertAsync(connection, rows, cancellationToken); }
		return _LiteralInsertAsync(rows, cancellationToken);
	}
}
