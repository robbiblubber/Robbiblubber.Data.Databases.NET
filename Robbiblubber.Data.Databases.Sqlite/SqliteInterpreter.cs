namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;
using System.Runtime.CompilerServices;

using Microsoft.Data.Sqlite;

using SQLitePCL;



/// <summary>This class implements the interpreter for SQLite.</summary>
/// <remarks><para><see cref="SqliteCommand.Cancel"/> does nothing, so a running statement is cancelled with <c>sqlite3_interrupt</c>
///          on its connection. SQLite then ends the statement with an error; the interpreter reports the execution as
///          cancelled.</para>
///          <para>The column metadata is read from the prepared statement (<c>sqlite3_column_database_name</c>,
///          <c>sqlite3_column_table_name</c>, <c>sqlite3_column_origin_name</c>, <c>sqlite3_table_column_metadata</c>), because
///          the column schema of Microsoft.Data.Sqlite omits the database of attached tables and fails for attached tables
///          whose name also exists in <c>main</c>.</para>
///          <para>Statements are explained with <c>EXPLAIN QUERY PLAN</c>.</para></remarks>
public class SqliteInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public SqliteInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the tree of a plan from the rows of <c>EXPLAIN QUERY PLAN</c>.</summary>
	/// <param name="rows">Rows: id, parent (0 for the top level) and detail.</param>
	/// <returns>Returns the steps at the top level, in the order of the rows; a row whose parent is missing is a step at the top
	///          level.</returns>
	internal static List<SqlPlanNode> _BuildPlan(IReadOnlyList<(long Id, long Parent, string Detail)> rows)
	{
		HashSet<long> ids = rows.Select(m => m.Id).ToHashSet();

		SqlPlanNode build((long Id, long Parent, string Detail) row, int depth)
		{
			IEnumerable<SqlPlanNode> children = ((depth > 64) ? [] : rows.Where(m => (m.Parent == row.Id) && (m.Id != row.Id)).Select(m => build(m, depth + 1)));
			return new SqlPlanNode(row.Detail, children);
		}

		return rows.Where(m => (m.Parent == 0) || (!ids.Contains(m.Parent)) || (m.Parent == m.Id)).Select(m => build(m, 0)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Creates a <see cref="SqliteBulkInsert"/>.</remarks>
	protected override SqlBulkInsert _CreateBulkInsert(string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		return new SqliteBulkInsert(this, table, columns, options, ownsTransaction);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the key of the row with <c>last_insert_rowid()</c> if the key is one column of a table with a row id.
	///          Interpreters with <c>RETURNING</c> do not use it, guests of an ODBC connection do.</remarks>
	protected override ValueTask<string?> _GetInsertedKeyExpressionAsync(ITableItem table, IReadOnlyList<string> keys, CancellationToken cancellationToken)
	{
		if((keys.Count != 1) || (table is not SqliteTableItem t) || t.WithoutRowId) { return ValueTask.FromResult<string?>(null); }

		return ValueTask.FromResult<string?>("(SELECT " + Language.QuoteIdentifier(keys[0]) + " FROM " + t.QualifiedName + " WHERE _rowid_ = last_insert_rowid())");
	}



	/// <inheritdoc/>
	/// <remarks>Reads the metadata from a prepared statement of the command text. The database is reported as
	///          <see cref="SqlColumn.BaseSchemaName"/> (<c>main</c> for the main database, whose tables keep unqualified names in
	///          <see cref="SqlColumn.BaseTable"/>). Falls back to the base implementation if the statement cannot be prepared.</remarks>
	protected override IReadOnlyList<SqlColumn> _GetColumns(DbDataReader reader, string commandText)
	{
		if((Provider.Connection is not SqliteConnection c) || (c.Handle is not sqlite3 db)) { return base._GetColumns(reader, commandText); }

		sqlite3_stmt? stmt = null;
		try
		{
			if((raw.sqlite3_prepare_v2(db, commandText, out stmt) != raw.SQLITE_OK) || (stmt is null) || stmt.IsInvalid ||
			   (raw.sqlite3_column_count(stmt) != reader.FieldCount))
			{
				return base._GetColumns(reader, commandText);
			}

			SqlColumn[] rval = new SqlColumn[reader.FieldCount];
			for(int i = 0; i < rval.Length; i++)
			{
				string? database = raw.sqlite3_column_database_name(stmt, i).utf8_to_string();
				string? table = raw.sqlite3_column_table_name(stmt, i).utf8_to_string();
				string? column = raw.sqlite3_column_origin_name(stmt, i).utf8_to_string();
				string name = reader.GetName(i);
				string type = (reader.GetDataTypeName(i) ?? string.Empty);

				if(string.IsNullOrEmpty(table) || string.IsNullOrEmpty(column))
				{
					rval[i] = new SqlColumn(i, name, type, reader.GetFieldType(i), isExpression: true);
					continue;
				}

				database = (string.IsNullOrEmpty(database) ? "main" : database);
				bool? key = null, allowNull = null;
				if(raw.sqlite3_table_column_metadata(db, database, table, column, out _, out _, out int notNull, out int primaryKey, out _) == raw.SQLITE_OK)
				{
					key = (primaryKey != 0);
					allowNull = (notNull == 0);
				}

				string quoted = ((database == "main") ? Language.QuoteIdentifier(table) : Language.QuoteQualifiedName(database, table));
				rval[i] = new SqlColumn(i, name, type, reader.GetFieldType(i), quoted, column, database, table, false, key, allowNull);
			}
			return rval;
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return base._GetColumns(reader, commandText); }
		finally { stmt?.Dispose(); }
	}


	/// <inheritdoc/>
	/// <remarks>Executes <c>EXPLAIN QUERY PLAN</c> with the statement and builds the tree from the columns <c>id</c> and
	///          <c>parent</c>; the text of a step is the column <c>detail</c>. Statements without a plan, for example
	///          <c>CREATE TABLE</c>, return an empty plan.</remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _CreateCommand(statement);
		cmd.CommandText = ("EXPLAIN QUERY PLAN " + statement.Text);
		_BindVariables(cmd);
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(cmd); } catch(Exception) {}
		});

		List<(long Id, long Parent, string Detail)> rows = await Task.Run(async () =>
		{
			List<(long, long, string)> rval = [];
			await using DbDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				rval.Add((reader.GetInt64(0), reader.GetInt64(1), (reader.IsDBNull(3) ? string.Empty : reader.GetString(3))));
			}
			return rval;
		}, cancellationToken).ConfigureAwait(false);

		yield return new SqlPlan(statement, _BuildPlan(rows));
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE: SQLite explains statements with <c>EXPLAIN QUERY PLAN</c>.</remarks>
	public override bool CanExplain
	{
		get { return true; }
	}


	/// <inheritdoc/>
	protected override void _CancelCommand(DbCommand command)
	{
		if((command.Connection is SqliteConnection c) && (c.Handle is not null))
		{
			SQLitePCL.raw.sqlite3_interrupt(c.Handle);
		}
		else { base._CancelCommand(command); }
	}
}
