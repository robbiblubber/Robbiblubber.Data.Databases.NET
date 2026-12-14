namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Collections.ObjectModel;
using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Diagnostics.CodeAnalysis;

using Npgsql;
using Npgsql.Schema;



/// <summary>This class wraps a command of the interpreter: its readers name the base tables of their columns and read values of
///          types without a fitting .NET type as text.</summary>
/// <remarks><para>Npgsql reads the base table, base column, key and nullability of result columns only with
///          <see cref="CommandBehavior.KeyInfo"/>; it loads them with an additional query before the statement is executed.</para>
///          <para>Before a reader is opened, the statement is described (<see cref="CommandBehavior.SchemaOnly"/>, which does not
///          execute it). Columns of the common scalar types (<see cref="_BinaryTypes"/>) are read as .NET values; all other columns,
///          for example <c>numeric</c>, <c>interval</c>, arrays, ranges, geometric types, <c>aclitem</c> or types of extensions, are
///          read as their text, the way psql shows them. So values that do not fit into a .NET type, such as <c>numeric</c> with
///          more than 28 digits or <c>NaN</c> and intervals with months, cannot break a result.</para>
///          <para>Npgsql does not name the base table of columns of partitioned tables. The describe step reads the table and the
///          attribute number of each column; for columns of partitioned tables, the command looks their names up in the catalog
///          before the reader is opened and keeps them for the reader (<see cref="_GetFields"/>).</para></remarks>
internal sealed class _PostgreSqlCommand: DbCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Columns of the readers that the commands have opened.</summary>
	private static readonly ConditionalWeakTable<DbDataReader, _Field[]> _Fields = new();

	/// <summary>Kinds of the relations (<c>pg_class.relkind</c>) by connection and object ID.</summary>
	private static readonly ConditionalWeakTable<NpgsqlConnection, Dictionary<uint, char>> _RelationKinds = new();

	/// <summary>Object IDs of the types read as .NET values: bool, bytea, char, name, int8, int2, int4, text, oid, json, xml, float4,
	///          float8, money, bpchar, varchar, date, time, timestamp, timestamptz, uuid and jsonb.</summary>
	private static readonly HashSet<uint> _BinaryTypes = [16, 17, 18, 19, 20, 21, 23, 25, 26, 114, 142, 700, 701, 790, 1042, 1043, 1082, 1083, 1114, 1184, 2950, 3802];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Wrapped command.</summary>
	private readonly DbCommand _Command;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="command">Wrapped command.</param>
	public _PostgreSqlCommand(DbCommand command)
	{
		_Command = command;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns of a reader that a command of this class has opened.</summary>
	/// <param name="reader">Reader.</param>
	/// <returns>Returns the columns of the first result, NULL if the reader has not been opened by a command of this class or
	///          its current result has other columns.</returns>
	internal static IReadOnlyList<_Field>? _GetFields(DbDataReader reader)
	{
		if((!_Fields.TryGetValue(reader, out _Field[]? rval)) || (reader is not NpgsqlDataReader r) || (r.FieldCount != rval.Length)) { return null; }
		for(int i = 0; i < rval.Length; i++)
		{
			if(r.GetDataTypeOID(i) != rval[i].TypeOid) { return null; }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Looks up the names of the columns of partitioned tables.</summary>
	/// <param name="fields">Columns; columns of partitioned tables receive their names.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the names have been looked up.</returns>
	/// <remarks>The kinds of the relations are kept for the connection, because the kind of an object ID does not change.</remarks>
	private async Task _LookUpPartitionedAsync(_Field[] fields, CancellationToken cancellationToken)
	{
		if((_Command.Connection is not NpgsqlConnection connection) || (!fields.Any(m => m.TableOid != 0))) { return; }

		Dictionary<uint, char> kinds = _RelationKinds.GetOrCreateValue(connection);
		uint[] unknown;
		lock(kinds) { unknown = fields.Select(m => m.TableOid).Where(m => (m != 0) && (!kinds.ContainsKey(m))).Distinct().ToArray(); }
		if(unknown.Length > 0)
		{
			foreach(object?[] i in await _QueryAsync(connection, "SELECT oid::bigint, relkind::text FROM pg_class WHERE oid = ANY(@o::oid[])", unknown, cancellationToken).ConfigureAwait(false))
			{
				lock(kinds) { kinds[(uint) (long) i[0]!] = ((string) i[1]!)[0]; }
			}
		}

		uint[] partitioned;
		lock(kinds) { partitioned = fields.Select(m => m.TableOid).Where(m => kinds.TryGetValue(m, out char k) && (k == 'p')).Distinct().ToArray(); }
		if(partitioned.Length == 0) { return; }

		foreach(object?[] i in await _QueryAsync(connection, "SELECT c.oid::bigint, a.attnum::int, n.nspname::text, c.relname::text, a.attname::text FROM pg_attribute a " +
													"JOIN pg_class c ON c.oid = a.attrelid JOIN pg_namespace n ON n.oid = c.relnamespace WHERE c.oid = ANY(@o::oid[])",
													partitioned, cancellationToken).ConfigureAwait(false))
		{
			uint table = (uint) (long) i[0]!;
			int number = (int) i[1]!;
			for(int j = 0; j < fields.Length; j++)
			{
				if((fields[j].TableOid == table) && (fields[j].AttributeNumber == number)) { fields[j] = fields[j] with { Schema = (string) i[2]!, Table = (string) i[3]!, Column = (string) i[4]! }; }
			}
		}
	}


	/// <summary>Executes a catalog query with an array of object IDs in the transaction of the command.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Query with the parameter <c>@o</c>.</param>
	/// <param name="oids">Object IDs.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	private async Task<List<object?[]>> _QueryAsync(NpgsqlConnection connection, string sql, uint[] oids, CancellationToken cancellationToken)
	{
		await using NpgsqlCommand cmd = new(sql, connection, (_Command.Transaction as NpgsqlTransaction));
		cmd.Parameters.AddWithValue("o", oids.Select(m => (long) m).ToArray());
		await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

		List<object?[]> rval = [];
		while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			object?[] row = new object?[reader.FieldCount];
			reader.GetValues(row!);
			rval.Add(row);
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbCommand                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override string CommandText
	{
		get { return _Command.CommandText; }
		set { _Command.CommandText = value; }
	}


	/// <inheritdoc/>
	public override int CommandTimeout
	{
		get { return _Command.CommandTimeout; }
		set { _Command.CommandTimeout = value; }
	}


	/// <inheritdoc/>
	public override CommandType CommandType
	{
		get { return _Command.CommandType; }
		set { _Command.CommandType = value; }
	}


	/// <inheritdoc/>
	public override bool DesignTimeVisible
	{
		get { return _Command.DesignTimeVisible; }
		set { _Command.DesignTimeVisible = value; }
	}


	/// <inheritdoc/>
	public override UpdateRowSource UpdatedRowSource
	{
		get { return _Command.UpdatedRowSource; }
		set { _Command.UpdatedRowSource = value; }
	}


	/// <inheritdoc/>
	protected override DbConnection? DbConnection
	{
		get { return _Command.Connection; }
		set { _Command.Connection = value; }
	}


	/// <inheritdoc/>
	protected override DbParameterCollection DbParameterCollection
	{
		get { return _Command.Parameters; }
	}


	/// <inheritdoc/>
	protected override DbTransaction? DbTransaction
	{
		get { return _Command.Transaction; }
		set { _Command.Transaction = value; }
	}


	/// <inheritdoc/>
	public override void Cancel()
	{
		_Command.Cancel();
	}


	/// <inheritdoc/>
	public override int ExecuteNonQuery()
	{
		return _Command.ExecuteNonQuery();
	}


	/// <inheritdoc/>
	public override object? ExecuteScalar()
	{
		return _Command.ExecuteScalar();
	}


	/// <inheritdoc/>
	public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
	{
		return _Command.ExecuteNonQueryAsync(cancellationToken);
	}


	/// <inheritdoc/>
	public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
	{
		return _Command.ExecuteScalarAsync(cancellationToken);
	}


	/// <inheritdoc/>
	public override void Prepare()
	{
		_Command.Prepare();
	}


	/// <inheritdoc/>
	protected override DbParameter CreateDbParameter()
	{
		return _Command.CreateParameter();
	}


	/// <inheritdoc/>
	protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
	{
		return _Command.ExecuteReader(behavior | CommandBehavior.KeyInfo);
	}


	/// <inheritdoc/>
	protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
	{
		_Field[]? fields = null;
		if((_Command is NpgsqlCommand cmd) && ((behavior & CommandBehavior.SchemaOnly) == 0))
		{
			bool[]? text = null;
			await using(NpgsqlDataReader schema = await cmd.ExecuteReaderAsync(CommandBehavior.SchemaOnly, cancellationToken).ConfigureAwait(false))
			{
				if(schema.FieldCount > 0)
				{
					text = new bool[schema.FieldCount];
					for(int i = 0; i < text.Length; i++) { text[i] = !_BinaryTypes.Contains(schema.GetDataTypeOID(i)); }

					ReadOnlyCollection<NpgsqlDbColumn> columns = schema.GetColumnSchema();
					fields = columns.Select(m => new _Field(m.TypeOID, m.TableOID, (m.ColumnAttributeNumber ?? 0))).ToArray();
				}
			}
			cmd.UnknownResultTypeList = (((text is not null) && text.Any(m => m)) ? text : null);
			if(fields is not null) { await _LookUpPartitionedAsync(fields, cancellationToken).ConfigureAwait(false); }
		}

		DbDataReader rval = await _Command.ExecuteReaderAsync(behavior | CommandBehavior.KeyInfo, cancellationToken).ConfigureAwait(false);
		if(fields is not null) { _Fields.AddOrUpdate(rval, fields); }
		return rval;
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Command.Dispose(); }
		base.Dispose(disposing);
	}


	/// <inheritdoc/>
	public override ValueTask DisposeAsync()
	{
		GC.SuppressFinalize(this);
		return _Command.DisposeAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [record] _Field                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This record describes a column of a result as the server describes it.</summary>
	/// <param name="TypeOid">Object ID of the type.</param>
	/// <param name="TableOid">Object ID of the table, 0 if the column is no column of a table.</param>
	/// <param name="AttributeNumber">Attribute number in the table, negative for system columns, 0 if the column is no column of
	///                               a table.</param>
	internal sealed record class _Field(uint TypeOid, uint TableOid, int AttributeNumber)
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the name of the schema of a partitioned table, NULL for other columns.</summary>
		public string? Schema
		{
			get; init;
		}


		/// <summary>Gets the name of a partitioned table, NULL for other columns.</summary>
		public string? Table
		{
			get; init;
		}


		/// <summary>Gets the name of the column of a partitioned table, NULL for other columns.</summary>
		public string? Column
		{
			get; init;
		}
	}
}
