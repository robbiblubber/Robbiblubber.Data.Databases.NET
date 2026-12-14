namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;

using Microsoft.Data.SqlClient;



/// <summary>This class implements the bulk insert for SQL Server.</summary>
/// <remarks><para>With SqlClient, each batch is sent with <see cref="SqlBulkCopy"/> (<see cref="SqlServerCapabilities.BULK_COPY"/>),
///          10,000 rows by default. The rows are inserted as <c>INSERT</c> inserts them: constraints are checked, triggers fire,
///          NULL stays NULL instead of the default of the column, and values of an identity column are kept. Text is converted
///          to the types of the columns invariant (<see cref="_Convert"/>); a value that cannot be converted fails the batch.</para>
///          <para>A failed batch inserts none of its rows: each batch is protected by a savepoint, which is rolled back when the
///          batch fails, so in a transaction of the caller the rows of the batches before stay inserted and the transaction goes
///          on. An error that dooms the transaction (for example with <c>SET XACT_ABORT ON</c>) leaves it to the caller to roll
///          it back.</para>
///          <para>Tables with columns of CLR types (<c>hierarchyid</c>, <c>geometry</c>, <c>geography</c>, user-defined CLR types)
///          and the guest of a generic provider (ODBC) insert the rows with <c>INSERT … VALUES</c> statements of several rows: a
///          statement has at most 2,000 parameters and 1,000 rows, the limits of SQL Server being 2,100 and 1,000. With
///          SqlClient, the parameters are named <c>@p0</c> and so on. If the values of the identity column are inserted,
///          <c>IDENTITY_INSERT</c> is on while the bulk insert runs.</para></remarks>
public class SqlServerBulkInsert: SqlBulkInsert
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the savepoint before a batch.</summary>
	private const string _BATCH_SAVEPOINT = "databases_bulk";

	/// <summary>Default number of rows of a batch of <see cref="SqlBulkCopy"/>.</summary>
	private const int _BULK_COPY_BATCH_SIZE = 10000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rows of a batch for <see cref="SqlBulkCopy"/>, NULL if they have not been created yet.</summary>
	private DataTable? _Data = null;

	/// <summary>Determines if one of the columns is the identity column of the table, NULL if it has not been read yet.</summary>
	private bool? _Identity = null;

	/// <summary>Determines if <c>IDENTITY_INSERT</c> has been switched on for the table.</summary>
	private bool _IdentityInsert = false;

	/// <summary>Names of the types of the columns of CLR types, NULL for the other columns; NULL if they have not been read
	///          yet.</summary>
	private string?[]? _ClrTypes = null;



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
	/// <remarks>Columns of CLR types (<c>hierarchyid</c>, <c>geometry</c>, <c>geography</c> and CLR user types) get the type
	///          <see cref="string"/>: callers that convert values to the column types, like the CSV import, pass their text, which
	///          SQL Server converts (<c>/1/2/</c>, <c>POINT (1 2)</c>). Binary values are converted as well.</remarks>
	protected internal SqlServerBulkInsert(SqlServerInterpreter interpreter, string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction):
		base(interpreter, table, _GetColumns(columns), options, ownsTransaction)
	{
		UsesBulkCopy = ((_Provider.Connection is SqlConnection) && columns.All(_CanBulkCopy));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a text is a hexadecimal number with the prefix <c>0x</c>.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns TRUE if the text is a hexadecimal number, otherwise FALSE.</returns>
	/// <remarks>Texts of <c>hierarchyid</c> values begin with <c>/</c>, those of <c>geometry</c> and <c>geography</c> with a
	///          letter.</remarks>
	internal static bool _IsHex(string text)
	{
		string t = text.Trim();
		return ((t.Length > 2) && (t.Length % 2 == 0) && t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && t.Skip(2).All(char.IsAsciiHexDigit));
	}


	/// <summary>Determines if <see cref="SqlBulkCopy"/> can insert the values of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns FALSE for columns of CLR types, whose values <see cref="SqlBulkCopy"/> only takes as objects of their
	///          types, not as text; otherwise TRUE.</returns>
	/// <remarks>SqlClient names CLR types with their database and schema, for example <c>rqoon.sys.hierarchyid</c>; the ODBC driver
	///          names them <c>udt</c>.</remarks>
	internal static bool _CanBulkCopy(SqlColumn column)
	{
		string name = column.DataTypeName.Trim();
		if(name.Contains('.', StringComparison.Ordinal)) { return false; }
		return (!(name.Equals("hierarchyid", StringComparison.OrdinalIgnoreCase) || name.Equals("geometry", StringComparison.OrdinalIgnoreCase) ||
				  name.Equals("geography", StringComparison.OrdinalIgnoreCase) || name.Equals("udt", StringComparison.OrdinalIgnoreCase)));
	}



	/// <summary>Converts a value for the type of a column, as SQL Server converts the parameters of <c>INSERT</c>.</summary>
	/// <param name="value">Value.</param>
	/// <param name="type">Type of the column.</param>
	/// <returns>Returns the value to send, <see cref="DBNull.Value"/> for NULL.</returns>
	/// <exception cref="FormatException">Thrown when text cannot be converted.</exception>
	/// <remarks><see cref="SqlBulkCopy"/> converts text with the current culture and does not take <c>1</c> and <c>0</c> as
	///          Boolean values, so text is converted here: numbers, dates and times invariant, binary values as hexadecimal digits
	///          with or without <c>0x</c>. Values for text columns are written invariant.</remarks>
	internal static object _Convert(object? value, Type type)
	{
		if((value is null) || (value is DBNull)) { return DBNull.Value; }

		CultureInfo inv = CultureInfo.InvariantCulture;
		if(type == typeof(string))
		{
			return value switch
			{
				string => value,
				DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", inv).TrimEnd('.'),
				bool b => (b ? "1" : "0"),
				IFormattable n => n.ToString(null, inv),
				_ => (value.ToString() ?? string.Empty)
			};
		}

		if(value is DateOnly da) { return ((type == typeof(DateTimeOffset)) ? new DateTimeOffset(da.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : da.ToDateTime(TimeOnly.MinValue)); }
		if(value is TimeOnly to) { return ((type == typeof(DateTime)) ? DateTime.MinValue.Add(to.ToTimeSpan()) : to.ToTimeSpan()); }
		if(value is not string s) { return value; }

		s = s.Trim();
		if(type == typeof(bool)) { return (bool.TryParse(s, out bool b) ? b : (decimal.Parse(s, NumberStyles.Float, inv) != 0)); }
		if(type == typeof(decimal)) { return decimal.Parse(s, NumberStyles.Float, inv); }
		if(type == typeof(double)) { return double.Parse(s, NumberStyles.Float, inv); }
		if(type == typeof(float)) { return float.Parse(s, NumberStyles.Float, inv); }
		if((type == typeof(long)) || (type == typeof(int)) || (type == typeof(short)) || (type == typeof(byte)))
		{
			return Convert.ChangeType(long.Parse(s, NumberStyles.Integer, inv), type, inv);
		}
		if(type == typeof(DateTime)) { return DateTime.Parse(s, inv, DateTimeStyles.AllowWhiteSpaces); }
		if(type == typeof(DateTimeOffset)) { return DateTimeOffset.Parse(s, inv, DateTimeStyles.AllowWhiteSpaces); }
		if(type == typeof(TimeSpan)) { return TimeSpan.Parse(s, inv); }
		if(type == typeof(Guid)) { return Guid.Parse(s); }
		if(type == typeof(byte[])) { return Convert.FromHexString(s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? s[2..] : s); }
		return value;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns of the bulk insert: columns of CLR types get the type <see cref="string"/>.</summary>
	/// <param name="columns">Columns of the table.</param>
	/// <returns>Returns the columns.</returns>
	/// <exception cref="ArgumentNullException">Thrown when <paramref name="columns"/> is NULL.</exception>
	private static IReadOnlyList<SqlColumn> _GetColumns(IReadOnlyList<SqlColumn> columns)
	{
		ArgumentNullException.ThrowIfNull(columns);
		if(columns.All(_CanBulkCopy)) { return columns; }

		return columns.Select(m => (_CanBulkCopy(m) || (m.Type == typeof(string))) ? m : new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, typeof(string), m.BaseTable, m.BaseColumn,
																										   m.BaseSchemaName, m.BaseTableName, m.IsExpression, m.IsKey, m.AllowDbNull)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement without results in the transaction of the provider.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Transaction.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the first value of the result, NULL for none.</returns>
	private static async Task<object?> _ExecuteAsync(SqlConnection connection, SqlTransaction transaction, string sql, CancellationToken cancellationToken)
	{
		await using SqlCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = transaction;
		return await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Determines if one of the columns is the identity column of the table.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the values of the identity column are inserted.</returns>
	private async Task<bool> _HasIdentityAsync(CancellationToken cancellationToken)
	{
		if(_Identity is bool rval) { return rval; }

		await using DbCommand cmd = _Provider.Connection.CreateCommand();
		cmd.CommandText = ("SELECT c.name FROM sys.all_columns c WHERE c.object_id = OBJECT_ID(" + SqlServerCatalog._Literal(Table) + ") AND c.is_identity = 1");
		cmd.Transaction = _Provider.Transaction;
		string? identity = (await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string);

		_Identity = ((identity is not null) && Columns.Any(m => string.Equals(m.Name, identity, StringComparison.OrdinalIgnoreCase)));
		return _Identity.Value;
	}


	/// <summary>Reads the names of the types of the columns of CLR types.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names, NULL for the other columns and for columns whose type cannot be read.</returns>
	private async Task<string?[]> _GetClrTypesAsync(CancellationToken cancellationToken)
	{
		string?[] rval = new string?[Columns.Count];
		if(Columns.All(_CanBulkCopy)) { return rval; }

		Dictionary<string, string> types = new(StringComparer.OrdinalIgnoreCase);
		await using(DbCommand cmd = _Provider.Connection.CreateCommand())
		{
			cmd.CommandText = ("SELECT c.name, t.name, SCHEMA_NAME(t.schema_id), t.is_user_defined FROM sys.all_columns c JOIN sys.types t ON t.user_type_id = c.user_type_id " +
							   "WHERE c.object_id = OBJECT_ID(" + SqlServerCatalog._Literal(Table) + ") AND t.is_assembly_type = 1");
			cmd.Transaction = _Provider.Transaction;
			await using DbDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				types[reader.GetString(0)] = (Convert.ToBoolean(reader.GetValue(3), CultureInfo.InvariantCulture) ? SqlServerCatalog._Qualify(reader.GetString(2), reader.GetString(1))
																												   : reader.GetString(1));
			}
		}
		for(int i = 0; i < rval.Length; i++)
		{
			if(types.TryGetValue(Columns[i].Name, out string? type)) { rval[i] = type; }
		}
		return rval;
	}


	/// <summary>Executes a statement without results on the connection of the provider, in its transaction.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private async Task _ExecuteAsync(string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _Provider.Connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = _Provider.Transaction;
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Sends a batch with <c>INSERT … VALUES</c>; if the values of the identity column are inserted,
	///          <c>IDENTITY_INSERT</c> is switched on before the first batch. Texts for binary columns are read as hexadecimal
	///          numbers, as with <see cref="SqlBulkCopy"/>, and texts like <c>0x5AC0</c> for columns of CLR types as their bytes, as
	///          the CSV export writes them. As guest, values of <c>datetime2</c> columns are sent as text: the ODBC
	///          classes of .NET send <see cref="DateTime"/> parameters only with milliseconds.</summary>
	/// <param name="rows">Rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been inserted.</returns>
	private async Task _InsertAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		if((!_IdentityInsert) && await _HasIdentityAsync(cancellationToken).ConfigureAwait(false))
		{
			await _ExecuteAsync("SET IDENTITY_INSERT " + Table + " ON", cancellationToken).ConfigureAwait(false);
			_IdentityInsert = true;
		}
		_ClrTypes ??= await _GetClrTypesAsync(cancellationToken).ConfigureAwait(false);
		bool odbc = (_Provider.Connection is not SqlConnection);
		for(int i = 0; i < Columns.Count; i++)
		{
			if(Columns[i].Type == typeof(byte[]))
			{
				foreach(object?[] j in rows)
				{
					if(j[i] is string) { j[i] = _Convert(j[i], typeof(byte[])); }
				}
			}
			else if(!_CanBulkCopy(Columns[i]))
			{
				foreach(object?[] j in rows)
				{
					if((j[i] is string text) && _IsHex(text)) { j[i] = _Convert(text, typeof(byte[])); }
				}
			}
			else if(odbc && Columns[i].DataTypeName.Trim().StartsWith("datetime2", StringComparison.OrdinalIgnoreCase))
			{
				foreach(object?[] j in rows)
				{
					if(j[i] is DateTime dt) { j[i] = dt.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture); }
				}
			}
		}
		await base._ExecuteBatchAsync(rows, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Sends a batch with <see cref="SqlBulkCopy"/>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="rows">Rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the rows have been inserted.</returns>
	private async Task _BulkCopyAsync(SqlConnection connection, IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		SqlTransaction? transaction = (_Provider.Transaction as SqlTransaction);
		SqlBulkCopyOptions options = (SqlBulkCopyOptions.CheckConstraints | SqlBulkCopyOptions.FireTriggers | SqlBulkCopyOptions.KeepNulls);
		if(await _HasIdentityAsync(cancellationToken).ConfigureAwait(false)) { options |= SqlBulkCopyOptions.KeepIdentity; }

		if(_Data is null)
		{
			_Data = new DataTable() { Locale = CultureInfo.InvariantCulture };
			for(int i = 0; i < Columns.Count; i++) { _Data.Columns.Add("c" + i.ToString(CultureInfo.InvariantCulture), typeof(object)); }
		}
		_Data.Clear();
		_Data.BeginLoadData();
		object[] values = new object[Columns.Count];
		foreach(object?[] i in rows)
		{
			for(int j = 0; j < values.Length; j++) { values[j] = _Convert(i[j], Columns[j].Type); }
			_Data.Rows.Add(values);
		}
		_Data.EndLoadData();

		using SqlBulkCopy copy = new(connection, options, transaction) { DestinationTableName = Table, BulkCopyTimeout = 0, BatchSize = 0 };
		for(int i = 0; i < Columns.Count; i++) { copy.ColumnMappings.Add(i, Columns[i].Name); }

		try
		{
			if(transaction is null)
			{
				await copy.WriteToServerAsync(_Data, cancellationToken).ConfigureAwait(false);
				return;
			}

			await _ExecuteAsync(connection, transaction, "SAVE TRANSACTION " + _BATCH_SAVEPOINT, cancellationToken).ConfigureAwait(false);
			try
			{
				await copy.WriteToServerAsync(_Data, cancellationToken).ConfigureAwait(false);
			}
			catch(Exception)
			{
				try
				{
					if(Convert.ToInt32(await _ExecuteAsync(connection, transaction, "SELECT XACT_STATE()", CancellationToken.None).ConfigureAwait(false), CultureInfo.InvariantCulture) == 1)
					{
						await _ExecuteAsync(connection, transaction, "ROLLBACK TRANSACTION " + _BATCH_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
					}
				}
				catch(Exception) {}
				throw;
			}
		}
		finally { _Data.Clear(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the rows are sent with <see cref="SqlBulkCopy"/>; FALSE inserts them with <c>INSERT … VALUES</c>.</summary>
	public bool UsesBulkCopy
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlBulkInsert                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns 10,000 with <see cref="SqlBulkCopy"/>, otherwise 100.</remarks>
	protected override int _DefaultBatchSize
	{
		get { return (UsesBulkCopy ? _BULK_COPY_BATCH_SIZE : base._DefaultBatchSize); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="int.MaxValue"/> with <see cref="SqlBulkCopy"/>, which needs no parameters; otherwise 2,000, but
	///          not more than 1,000 rows.</remarks>
	protected override int _MaxParameters
	{
		get { return (UsesBulkCopy ? int.MaxValue : Math.Min(2000, 1000 * Math.Max(1, Columns.Count))); }
	}


	/// <inheritdoc/>
	/// <remarks>The parameters of columns of CLR types are converted to their types one by one, as <c>CONVERT(hierarchyid, @p1)</c>:
	///          otherwise SQL Server gives all values of a column in <c>VALUES</c> one type, and converts the bytes of one row to the
	///          type of the texts or NULL values of another row.</remarks>
	protected override string _CreateInsertText(int rows)
	{
		if((_ClrTypes is null) || _ClrTypes.All(m => m is null)) { return base._CreateInsertText(rows); }

		StringBuilder rval = new();
		rval.Append("INSERT INTO ").Append(Table).Append(" (").Append(string.Join(", ", Columns.Select(m => SqlServerCatalog._Quote(m.Name)))).Append(") VALUES ");
		for(int i = 0; i < rows; i++)
		{
			if(i > 0) { rval.Append(", "); }
			rval.Append('(');
			for(int j = 0; j < Columns.Count; j++)
			{
				if(j > 0) { rval.Append(", "); }
				string name = _GetParameterName((i * Columns.Count) + j);
				rval.Append((_ClrTypes[j] is string type) ? ("CONVERT(" + type + ", " + name + ")") : name);
			}
			rval.Append(')');
		}
		return rval.ToString();
	}


	/// <inheritdoc/>
	/// <remarks>With SqlClient, returns <c>@p</c> and the index.</remarks>
	protected override string _GetParameterName(int index)
	{
		if(_Provider.Connection is not SqlConnection) { return base._GetParameterName(index); }
		return ("@p" + index.ToString(CultureInfo.InvariantCulture));
	}


	/// <inheritdoc/>
	/// <remarks>The parameters of binary columns get the type <c>varbinary(max)</c>: SQL Server does not convert NULL values of the
	///          default type <c>nvarchar</c> to binary types. The parameters of <see cref="DateTime"/> columns get the scale 7, with
	///          SqlClient as <c>datetime2</c>: SqlClient would send <c>datetime</c>, which rounds to 1/300 seconds, and the ODBC
	///          driver rejects values with fractions of seconds otherwise.</remarks>
	protected override DbCommand _CreateCommand(int rows)
	{
		DbCommand rval = base._CreateCommand(rows);

		for(int i = 0; i < rval.Parameters.Count; i++)
		{
			Type type = Columns[i % Columns.Count].Type;
			if(type == typeof(byte[]))
			{
				rval.Parameters[i].DbType = DbType.Binary;
				rval.Parameters[i].Size = -1;
			}
			else if(type == typeof(DateTime))
			{
				if(_Provider.Connection is SqlConnection) { rval.Parameters[i].DbType = DbType.DateTime2; }
				rval.Parameters[i].Scale = 7;
			}
		}
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Sends the rows with <see cref="SqlBulkCopy"/> if <see cref="UsesBulkCopy"/> is set, otherwise with
	///          <c>INSERT … VALUES</c>.</remarks>
	protected override Task _ExecuteBatchAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		if(UsesBulkCopy && (_Provider.Connection is SqlConnection connection)) { return _BulkCopyAsync(connection, rows, cancellationToken); }
		return _InsertAsync(rows, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>Switches <c>IDENTITY_INSERT</c> off again.</remarks>
	protected override async ValueTask _DisposeCoreAsync()
	{
		_Data?.Dispose();
		_Data = null;
		if(_IdentityInsert)
		{
			_IdentityInsert = false;
			try { await _ExecuteAsync("SET IDENTITY_INSERT " + Table + " OFF", CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
		}
		await base._DisposeCoreAsync().ConfigureAwait(false);
	}
}
