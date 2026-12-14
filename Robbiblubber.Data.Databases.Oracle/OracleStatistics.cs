namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Globalization;



/// <summary>This class holds a snapshot of the statistics of the tables and indexes of a schema, or of all schemas that Oracle
///          does not maintain: the optimizer statistics, the changes since they were gathered and the sizes of the segments;
///          and gathers the statistics of tables.</summary>
/// <remarks><para>The statistics are read from <c>ALL_TABLES</c>, <c>ALL_TAB_STATISTICS</c>, <c>ALL_TAB_MODIFICATIONS</c> and
///          <c>ALL_INDEXES</c>, which show the tables the user may see. The sizes come from <c>DBA_SEGMENTS</c>,
///          or from <c>USER_SEGMENTS</c> if the user may not read it: then only the sizes of the objects of the user are known.
///          The usage of indexes comes from <c>DBA_INDEX_USAGE</c> and the size of the database from <c>DBA_DATA_FILES</c>, if
///          the user may read them.</para>
///          <para>Oracle records the changes of tables in memory and writes them to the dictionary from time to time; the
///          snapshot writes them first if the user has the privilege (<c>DBMS_STATS.FLUSH_DATABASE_MONITORING_INFO</c>).</para></remarks>
public sealed class OracleStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Placeholder of the condition on the owner in the queries.</summary>
	private const string _OWNER = "$owner";

	/// <summary>Condition on the owner in column <c>$o</c> for one schema, parameter <c>:s</c>.</summary>
	private const string _SCHEMA_CONDITION = "$o = :s";

	/// <summary>Condition on the owner in column <c>$o</c> for all schemas that Oracle does not maintain.</summary>
	private const string _ALL_CONDITION = "$o IN (SELECT u.username FROM all_users u WHERE u.oracle_maintained = 'N')";

	/// <summary>Columns and source of the tables.</summary>
	private const string _TABLES_SQL = "SELECT t.owner, t.table_name, t.num_rows, t.blocks, t.avg_row_len, t.last_analyzed, s.stale_stats, s.stattype_locked, " +
									   "t.partitioned, t.temporary, m.inserts, m.updates, m.deletes, m.truncated " +
									   "FROM all_tables t LEFT JOIN all_tab_statistics s ON s.owner = t.owner AND s.table_name = t.table_name AND s.object_type = 'TABLE' " +
									   "LEFT JOIN all_tab_modifications m ON m.table_owner = t.owner AND m.table_name = t.table_name AND m.partition_name IS NULL " +
									   "WHERE t.nested = 'NO' AND t.secondary = 'N' AND t.dropped = 'NO' AND t.table_name NOT LIKE 'BIN$%' AND " + _OWNER + " " +
									   "ORDER BY t.owner, t.table_name";

	/// <summary>Columns and source of the indexes.</summary>
	private const string _INDEXES_SQL = "SELECT i.owner, i.table_name, i.index_name, i.index_type, i.uniqueness, i.status, i.visibility, i.blevel, i.leaf_blocks, " +
										"i.distinct_keys, i.clustering_factor, i.num_rows, i.last_analyzed, " +
										"(SELECT MIN(c.constraint_type) FROM all_constraints c WHERE c.owner = i.table_owner AND c.table_name = i.table_name " +
										"AND c.index_name = i.index_name AND c.constraint_type IN ('P', 'U')) " +
										"FROM all_indexes i WHERE i.index_type <> 'LOB' AND i.table_type = 'TABLE' AND i.index_name NOT LIKE 'BIN$%' AND " + _OWNER + " " +
										"ORDER BY i.owner, i.table_name, i.index_name";

	/// <summary>Columns and source of the LOB segments of the tables.</summary>
	private const string _LOBS_SQL = "SELECT l.owner, l.table_name, l.segment_name, l.index_name FROM all_lobs l WHERE " + _OWNER;

	/// <summary>Sizes of the segments of all schemas.</summary>
	private const string _DBA_SEGMENTS_SQL = "SELECT s.owner, s.segment_name, SUM(s.bytes) FROM dba_segments s WHERE " + _OWNER + " GROUP BY s.owner, s.segment_name";

	/// <summary>Sizes of the segments of the user.</summary>
	private const string _USER_SEGMENTS_SQL = "SELECT USER, s.segment_name, SUM(s.bytes) FROM user_segments s GROUP BY s.segment_name";

	/// <summary>Usage of the indexes.</summary>
	private const string _USAGE_SQL = "SELECT u.owner, u.name, u.total_access_count, u.last_used FROM dba_index_usage u WHERE " + _OWNER;

	/// <summary>Size of the database.</summary>
	private const string _DATABASE_SQL = "SELECT SUM(bytes) FROM dba_data_files";

	/// <summary>Block that writes the recorded changes of the tables to the dictionary.</summary>
	private const string _FLUSH_SQL = "BEGIN DBMS_STATS.FLUSH_DATABASE_MONITORING_INFO; END;";

	/// <summary>Block that gathers the statistics of a table and its indexes; parameters <c>:o</c> and <c>:t</c>.</summary>
	private const string _GATHER_SQL = "BEGIN DBMS_STATS.GATHER_TABLE_STATS(ownname => :o, tabname => :t, cascade => TRUE); END;";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="schema">Schema, NULL for all schemas that Oracle does not maintain.</param>
	/// <param name="tables">Tables.</param>
	/// <param name="indexes">Indexes.</param>
	private OracleStatistics(DateTime time, string? schema, IReadOnlyList<OracleTableStatistics> tables, IReadOnlyList<OracleIndexStatistics> indexes)
	{
		Time = time;
		Schema = schema;
		Tables = tables;
		Indexes = indexes;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a query with the condition on the owner.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="column">Column of the owner.</param>
	/// <param name="schema">Schema, NULL for all schemas that Oracle does not maintain.</param>
	/// <returns>Returns the query.</returns>
	private static string _Sql(string sql, string column, string? schema)
	{
		return sql.Replace(_OWNER, ((schema is null) ? _ALL_CONDITION : _SCHEMA_CONDITION), StringComparison.Ordinal).Replace("$o", column, StringComparison.Ordinal);
	}


	/// <summary>Executes a query that the user may not be allowed to read.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows, NULL if the query fails.</returns>
	private static async Task<List<object?[]>?> _TryQueryAsync(OracleCatalog catalog, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		try { return await catalog._QueryAsync(sql, cancellationToken, parameters).ConfigureAwait(false); }
		catch(DbException) { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="schema">Schema as the dictionary stores it, NULL for all schemas that Oracle does not maintain.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot, sorted by owner and name.</returns>
	public static async Task<OracleStatistics> LoadAsync(ICatalog catalog, string? schema = null, CancellationToken cancellationToken = default)
	{
		OracleCatalog cat = (OracleCatalog) catalog;
		DateTime time = DateTime.Now;
		(string Name, object? Value)[] s = ((schema is null) ? [] : [("s", schema)]);

		try
		{
			await cat.UseConnectionAsync((m, n) => OracleCatalog._ExecuteAsync(m, _FLUSH_SQL, n), cancellationToken).ConfigureAwait(false);
		}
		catch(DbException) {}

		Dictionary<(string, string), long> segments = [];
		List<object?[]>? rows = await _TryQueryAsync(cat, _Sql(_DBA_SEGMENTS_SQL, "s.owner", schema), cancellationToken, s).ConfigureAwait(false);
		bool all = (rows is not null);
		rows ??= (await _TryQueryAsync(cat, _USER_SEGMENTS_SQL, cancellationToken).ConfigureAwait(false) ?? []);
		foreach(object?[] i in rows) { segments[(OracleCatalog._String(i[0])!, OracleCatalog._String(i[1])!)] = (OracleCatalog._Long(i[2]) ?? 0); }
		HashSet<string> owners = (all ? [] : rows.Select(m => OracleCatalog._String(m[0])!).ToHashSet(StringComparer.Ordinal));
		if(!all) { owners.Add((await cat._GetSessionAsync(cancellationToken).ConfigureAwait(false)).User); }

		long? size(string owner, string segment)
		{
			if((!all) && (!owners.Contains(owner))) { return null; }
			return (segments.TryGetValue((owner, segment), out long rval) ? rval : 0);
		}

		Dictionary<(string, string), (long Accesses, DateTime? LastUsed)>? usage = null;
		if(await _TryQueryAsync(cat, _Sql(_USAGE_SQL, "u.owner", schema), cancellationToken, s).ConfigureAwait(false) is List<object?[]> used)
		{
			usage = used.ToDictionary(m => (OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!), m => ((OracleCatalog._Long(m[2]) ?? 0), (m[3] as DateTime?)));
		}

		List<OracleIndexStatistics> indexes = [];
		foreach(object?[] i in await cat._QueryAsync(_Sql(_INDEXES_SQL, "i.owner", schema), cancellationToken, s).ConfigureAwait(false))
		{
			string owner = OracleCatalog._String(i[0])!, name = OracleCatalog._String(i[2])!;
			(long, DateTime?)? use = ((usage is null) ? null : (usage.TryGetValue((owner, name), out (long, DateTime?) u) ? u : (0, null)));
			indexes.Add(OracleIndexStatistics._FromRow(i, size(owner, name), use));
		}

		Dictionary<(string, string), long> lobs = [];
		foreach(object?[] i in await cat._QueryAsync(_Sql(_LOBS_SQL, "l.owner", schema), cancellationToken, s).ConfigureAwait(false))
		{
			string owner = OracleCatalog._String(i[0])!;
			(string, string) key = (owner, OracleCatalog._String(i[1])!);
			long bytes = ((size(owner, OracleCatalog._String(i[2]) ?? string.Empty) ?? 0) + (size(owner, OracleCatalog._String(i[3]) ?? string.Empty) ?? 0));
			lobs[key] = (lobs.GetValueOrDefault(key) + bytes);
		}

		List<OracleTableStatistics> tables = [];
		foreach(object?[] i in await cat._QueryAsync(_Sql(_TABLES_SQL, "t.owner", schema), cancellationToken, s).ConfigureAwait(false))
		{
			string owner = OracleCatalog._String(i[0])!, name = OracleCatalog._String(i[1])!;
			(long, long, long)? sizes = null;
			if(size(owner, name) is long table)
			{
				long index = indexes.Where(m => (m.Owner == owner) && (m.Table == name)).Sum(m => (m.Size ?? 0));
				sizes = (table, lobs.GetValueOrDefault((owner, name)), index);
			}
			tables.Add(OracleTableStatistics._FromRow(i, sizes));
		}

		object?[]? db = (await _TryQueryAsync(cat, _DATABASE_SQL, cancellationToken).ConfigureAwait(false))?.FirstOrDefault();
		return new OracleStatistics(time, schema, tables, indexes)
		{
			DatabaseSize = ((db is null) ? null : OracleCatalog._Long(db[0])),
			AreSizesComplete = all
		};
	}


	/// <summary>Gathers the statistics of a table and its indexes (<c>DBMS_STATS.GATHER_TABLE_STATS</c>).</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statistics have been gathered.</returns>
	/// <remarks>The tables of other users need the privilege <c>ANALYZE ANY</c>; locked statistics cannot be gathered.</remarks>
	public static Task GatherAsync(ICatalog catalog, OracleTableStatistics table, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);
		return ((OracleCatalog) catalog)._QueryAsync(_GATHER_SQL, cancellationToken, ("o", table.Owner), ("t", table.Name));
	}


	/// <summary>Formats a size in bytes.</summary>
	/// <param name="bytes">Size in bytes.</param>
	/// <returns>Returns the size with a unit, for example <c>12 kB</c> or <c>3.4 GB</c>.</returns>
	public static string FormatSize(long bytes)
	{
		if(bytes < 1024) { return bytes.ToString(CultureInfo.CurrentCulture) + " bytes"; }
		if(bytes < (1024L * 1024)) { return Math.Round(bytes / 1024.0).ToString(CultureInfo.CurrentCulture) + " kB"; }

		string[] units = ["MB", "GB", "TB"];
		double value = (bytes / (1024.0 * 1024));
		int n = 0;
		while((value >= 1024) && (n < (units.Length - 1)))
		{
			value /= 1024;
			n++;
		}
		return value.ToString("0.0", CultureInfo.CurrentCulture) + " " + units[n];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the local time of the snapshot.</summary>
	public DateTime Time
	{
		get;
	}


	/// <summary>Gets the schema, NULL for all schemas that Oracle does not maintain.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets the tables, sorted by owner and name.</summary>
	public IReadOnlyList<OracleTableStatistics> Tables
	{
		get;
	}


	/// <summary>Gets the indexes, sorted by owner, table and name.</summary>
	public IReadOnlyList<OracleIndexStatistics> Indexes
	{
		get;
	}


	/// <summary>Gets the size of the data files of the database in bytes, NULL if the user may not read it.</summary>
	public long? DatabaseSize
	{
		get; private init;
	}


	/// <summary>Gets if the sizes of the objects of all schemas are known (<c>DBA_SEGMENTS</c>); otherwise only those of the
	///          user.</summary>
	public bool AreSizesComplete
	{
		get; private init;
	}


	/// <summary>Gets the size of the tables with their LOBs and indexes, as far as it is known.</summary>
	public long TotalSize
	{
		get { return Tables.Sum(m => (m.TotalSize ?? 0)); }
	}


	/// <summary>Gets the number of tables whose statistics should be gathered (<see cref="OracleTableStatistics.NeedsStatistics"/>).</summary>
	public int StaleCount
	{
		get { return Tables.Count(m => m.NeedsStatistics); }
	}


	/// <summary>Gets the number of indexes that look unused (<see cref="OracleIndexStatistics.IsUnused"/>).</summary>
	public int UnusedCount
	{
		get { return Indexes.Count(m => m.IsUnused); }
	}


	/// <summary>Gets the number of unusable indexes.</summary>
	public int UnusableCount
	{
		get { return Indexes.Count(m => !m.IsValid); }
	}
}
