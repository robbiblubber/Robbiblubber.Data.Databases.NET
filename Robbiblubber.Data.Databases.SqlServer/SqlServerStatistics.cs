namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;
using System.Globalization;



/// <summary>This class holds a snapshot of the statistics of the tables and indexes of a database or a schema: the sizes, the
///          optimizer statistics and the changes since they were updated, the usage and the fragmentation of the indexes; and
///          updates statistics, reorganizes and rebuilds indexes.</summary>
/// <remarks><para>The sizes come from <c>sys.allocation_units</c> and the rows from <c>sys.partitions</c>, which show the
///          tables the user may see; the statistics from <c>sys.stats</c> and <c>sys.dm_db_stats_properties</c>, which shows
///          only the statistics of tables the user may read. The usage of indexes comes from
///          <c>sys.dm_db_index_usage_stats</c> and counts since the start of the server; it needs the permission
///          <c>VIEW SERVER STATE</c>. The fragmentation comes from <c>sys.dm_db_index_physical_stats</c> in the mode
///          <c>LIMITED</c>, which reads the upper levels of the indexes; it needs <c>VIEW DATABASE STATE</c>. Without these
///          permissions, the usage or the fragmentation is not known.</para>
///          <para>Updating statistics, reorganizing and rebuilding indexes needs the permission <c>ALTER</c> on the table.</para></remarks>
public sealed class SqlServerStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Placeholder of the condition on the schema in the queries.</summary>
	private const string _SCHEMA = "$schema";

	/// <summary>Columns and source of the tables.</summary>
	private const string _TABLES_SQL = "SELECT s.name, t.name, t.object_id, r.n, " +
									   "(SELECT SUM(a.total_pages) FROM sys.partitions p JOIN sys.allocation_units a ON a.container_id = p.partition_id " +
									   "WHERE p.object_id = t.object_id AND p.index_id IN (0, 1) AND a.type IN (1, 3)), " +
									   "(SELECT SUM(a.total_pages) FROM sys.partitions p JOIN sys.allocation_units a ON a.container_id = p.partition_id " +
									   "WHERE p.object_id = t.object_id AND a.type = 2), " +
									   "(SELECT SUM(a.total_pages) FROM sys.partitions p JOIN sys.allocation_units a ON a.container_id = p.partition_id " +
									   "WHERE p.object_id = t.object_id AND p.index_id > 1 AND a.type IN (1, 3)), " +
									   "t.is_memory_optimized, r.c, x.n, x.lu, x.mc, CASE WHEN r.n > 0 THEN x.stale ELSE 0 END, x.norecompute, " +
									   "CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i WHERE i.object_id = t.object_id AND i.index_id = 0) THEN 1 ELSE 0 END, t.temporal_type " +
									   "FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id " +
									   "CROSS APPLY (SELECT SUM(p.rows) AS n, COUNT(*) AS c FROM sys.partitions p WHERE p.object_id = t.object_id AND p.index_id IN (0, 1)) r " +
									   "OUTER APPLY (SELECT COUNT(*) AS n, MIN(sp.last_updated) AS lu, MAX(sp.modification_counter) AS mc, " +
									   "SUM(CASE WHEN (sp.last_updated IS NULL OR (sp.modification_counter > 0 AND sp.modification_counter >= " +
									   "CASE WHEN 500 + 0.2 * sp.rows < SQRT(1000.0 * sp.rows) THEN 500 + 0.2 * sp.rows ELSE SQRT(1000.0 * sp.rows) END)) THEN 1 ELSE 0 END) AS stale, " +
									   "SUM(CASE WHEN st.no_recompute = 1 THEN 1 ELSE 0 END) AS norecompute " +
									   "FROM sys.stats st OUTER APPLY sys.dm_db_stats_properties(st.object_id, st.stats_id) sp WHERE st.object_id = t.object_id) x " +
									   "WHERE t.is_ms_shipped = 0" + _SCHEMA + " ORDER BY s.name, t.name";

	/// <summary>Columns and source of the indexes.</summary>
	private const string _INDEXES_SQL = "SELECT s.name, t.name, i.name, i.object_id, i.index_id, i.type_desc, i.is_unique, i.is_primary_key, i.is_unique_constraint, i.is_disabled, " +
										"i.has_filter, i.fill_factor, " +
										"(SELECT SUM(a.total_pages) FROM sys.partitions p JOIN sys.allocation_units a ON a.container_id = p.partition_id " +
										"WHERE p.object_id = i.object_id AND p.index_id = i.index_id), " +
										"(SELECT SUM(p.rows) FROM sys.partitions p WHERE p.object_id = i.object_id AND p.index_id = i.index_id), " +
										"STATS_DATE(i.object_id, i.index_id), t.is_memory_optimized " +
										"FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id JOIN sys.schemas s ON s.schema_id = t.schema_id " +
										"WHERE i.index_id > 0 AND i.is_hypothetical = 0 AND t.is_ms_shipped = 0" + _SCHEMA + " ORDER BY s.name, t.name, i.name";

	/// <summary>Usage of the indexes of the database since the start of the server.</summary>
	private const string _USAGE_SQL = "SELECT u.object_id, u.index_id, u.user_seeks, u.user_scans, u.user_lookups, u.user_updates, " +
									  "(SELECT MAX(v) FROM (VALUES (u.last_user_seek), (u.last_user_scan), (u.last_user_lookup)) AS m(v)) " +
									  "FROM sys.dm_db_index_usage_stats u WHERE u.database_id = DB_ID()";

	/// <summary>Fragmentation of the leaf level of the indexes, weighted by pages over the partitions.</summary>
	private const string _FRAGMENTATION_SQL = "SELECT f.object_id, f.index_id, SUM(f.avg_fragmentation_in_percent * f.page_count) / NULLIF(SUM(f.page_count), 0), SUM(f.page_count) " +
											  "FROM sys.dm_db_index_physical_stats(DB_ID(), NULL, NULL, NULL, 'LIMITED') f " +
											  "WHERE f.index_id > 0 AND f.alloc_unit_type_desc = 'IN_ROW_DATA' GROUP BY f.object_id, f.index_id";

	/// <summary>Start of the server.</summary>
	private const string _START_SQL = "SELECT sqlserver_start_time FROM sys.dm_os_sys_info";

	/// <summary>Sizes of the data files and the log files of the database in bytes.</summary>
	private const string _DATABASE_SQL = "SELECT SUM(CASE WHEN f.type <> 1 THEN CAST(f.size AS bigint) END) * 8192, SUM(CASE WHEN f.type = 1 THEN CAST(f.size AS bigint) END) * 8192 " +
										 "FROM sys.database_files f";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema, NULL for all schemas.</param>
	/// <param name="tables">Tables.</param>
	/// <param name="indexes">Indexes.</param>
	private SqlServerStatistics(DateTime time, string? database, string? schema, IReadOnlyList<SqlServerTableStatistics> tables, IReadOnlyList<SqlServerIndexStatistics> indexes)
	{
		Time = time;
		Database = database;
		Schema = schema;
		Tables = tables;
		Indexes = indexes;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a query that the user may not be allowed to read.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows, NULL if the query fails.</returns>
	private static async Task<List<object?[]>?> _TryQueryAsync(SqlServerCatalog catalog, string? database, string sql, CancellationToken cancellationToken)
	{
		try { return await catalog._QueryAsync(database, sql, cancellationToken).ConfigureAwait(false); }
		catch(DbException) { return null; }
	}


	/// <summary>Gets the statement that maintains an index.</summary>
	/// <param name="index">Index.</param>
	/// <param name="action">Action: <c>REBUILD</c> or <c>REORGANIZE</c>.</param>
	/// <returns>Returns the statement.</returns>
	private static string _AlterIndex(SqlServerIndexStatistics index, string action)
	{
		return ("ALTER INDEX " + SqlServerCatalog._Quote(index.Name) + " ON " + index.QualifiedTable + " " + action);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema, NULL for all schemas.</param>
	/// <param name="fragmentation">Determines if the fragmentation of the indexes is read; this reads the upper levels of all
	///                             indexes of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot, sorted by schema and name.</returns>
	public static async Task<SqlServerStatistics> LoadAsync(ICatalog catalog, string? database = null, string? schema = null, bool fragmentation = true, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog cat = (SqlServerCatalog) catalog;
		DateTime time = DateTime.Now;
		string condition = ((schema is null) ? string.Empty : (" AND s.name = " + SqlServerCatalog._Literal(schema)));

		Dictionary<(long, int), (long, long, long, long, DateTime?)>? usage = null;
		if(await _TryQueryAsync(cat, database, _USAGE_SQL, cancellationToken).ConfigureAwait(false) is List<object?[]> used)
		{
			usage = [];
			foreach(object?[] i in used)
			{
				usage[((SqlServerCatalog._Long(i[0]) ?? 0), (int) (SqlServerCatalog._Long(i[1]) ?? 0))] =
					((SqlServerCatalog._Long(i[2]) ?? 0), (SqlServerCatalog._Long(i[3]) ?? 0), (SqlServerCatalog._Long(i[4]) ?? 0), (SqlServerCatalog._Long(i[5]) ?? 0), (i[6] as DateTime?));
			}
		}

		Dictionary<(long, int), (double, long)>? fragments = null;
		if(fragmentation && (await _TryQueryAsync(cat, database, _FRAGMENTATION_SQL, cancellationToken).ConfigureAwait(false) is List<object?[]> frag))
		{
			fragments = [];
			foreach(object?[] i in frag)
			{
				if(i[2] is null) { continue; }
				fragments[((SqlServerCatalog._Long(i[0]) ?? 0), (int) (SqlServerCatalog._Long(i[1]) ?? 0))] =
					(Math.Round(Convert.ToDouble(i[2], CultureInfo.InvariantCulture), 1), (SqlServerCatalog._Long(i[3]) ?? 0));
			}
		}

		List<SqlServerIndexStatistics> indexes = [];
		foreach(object?[] i in await cat._QueryAsync(database, _INDEXES_SQL.Replace(_SCHEMA, condition, StringComparison.Ordinal), cancellationToken).ConfigureAwait(false))
		{
			(long, int) key = ((SqlServerCatalog._Long(i[3]) ?? 0), (int) (SqlServerCatalog._Long(i[4]) ?? 0));
			(long, long, long, long, DateTime?)? use = ((usage is null) ? null : (usage.TryGetValue(key, out (long, long, long, long, DateTime?) u) ? u : (0, 0, 0, 0, null)));
			(double, long)? f = (((fragments is not null) && fragments.TryGetValue(key, out (double, long) v)) ? v : null);
			indexes.Add(SqlServerIndexStatistics._FromRow(i, use, f));
		}

		List<SqlServerTableStatistics> tables = [];
		foreach(object?[] i in await cat._QueryAsync(database, _TABLES_SQL.Replace(_SCHEMA, condition, StringComparison.Ordinal), cancellationToken).ConfigureAwait(false))
		{
			tables.Add(SqlServerTableStatistics._FromRow(i));
		}

		object?[]? db = (await _TryQueryAsync(cat, database, _DATABASE_SQL, cancellationToken).ConfigureAwait(false))?.FirstOrDefault();
		object?[]? start = (await _TryQueryAsync(cat, null, _START_SQL, cancellationToken).ConfigureAwait(false))?.FirstOrDefault();
		return new SqlServerStatistics(time, database, schema, tables, indexes)
		{
			DataSize = ((db is null) ? null : SqlServerCatalog._Long(db[0])),
			LogSize = ((db is null) ? null : SqlServerCatalog._Long(db[1])),
			IsUsageKnown = (usage is not null),
			IsFragmentationKnown = (fragments is not null),
			ServerStart = (start?[0] as DateTime?)
		};
	}


	/// <summary>Updates the statistics of a table (<c>UPDATE STATISTICS</c>), with the default sample.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statistics have been updated.</returns>
	public static Task UpdateStatisticsAsync(ICatalog catalog, string? database, SqlServerTableStatistics table, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);
		return ((SqlServerCatalog) catalog)._ExecuteInAsync(database, [GetUpdateStatement(table)], cancellationToken);
	}


	/// <summary>Reorganizes an index (<c>ALTER INDEX … REORGANIZE</c>): its leaf level is compacted and put in order, online.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="index">Index.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the index has been reorganized.</returns>
	public static Task ReorganizeAsync(ICatalog catalog, string? database, SqlServerIndexStatistics index, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(index);
		return ((SqlServerCatalog) catalog)._ExecuteInAsync(database, [GetReorganizeStatement(index)], cancellationToken);
	}


	/// <summary>Rebuilds an index (<c>ALTER INDEX … REBUILD</c>); a disabled index is enabled. The table is locked meanwhile,
	///          except for online rebuilds, which the editions Enterprise and Developer and Azure offer.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="index">Index.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the index has been rebuilt.</returns>
	public static Task RebuildAsync(ICatalog catalog, string? database, SqlServerIndexStatistics index, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(index);
		return ((SqlServerCatalog) catalog)._ExecuteInAsync(database, [GetRebuildStatement(index)], cancellationToken);
	}


	/// <summary>Gets the statement that updates the statistics of a table.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the statement, for example <c>UPDATE STATISTICS dbo.orders</c>.</returns>
	public static string GetUpdateStatement(SqlServerTableStatistics table)
	{
		ArgumentNullException.ThrowIfNull(table);
		return ("UPDATE STATISTICS " + table.QualifiedName);
	}


	/// <summary>Gets the statement that reorganizes an index.</summary>
	/// <param name="index">Index.</param>
	/// <returns>Returns the statement, for example <c>ALTER INDEX ix ON dbo.orders REORGANIZE</c>.</returns>
	public static string GetReorganizeStatement(SqlServerIndexStatistics index)
	{
		ArgumentNullException.ThrowIfNull(index);
		return _AlterIndex(index, "REORGANIZE");
	}


	/// <summary>Gets the statement that rebuilds an index.</summary>
	/// <param name="index">Index.</param>
	/// <returns>Returns the statement, for example <c>ALTER INDEX ix ON dbo.orders REBUILD</c>.</returns>
	public static string GetRebuildStatement(SqlServerIndexStatistics index)
	{
		ArgumentNullException.ThrowIfNull(index);
		return _AlterIndex(index, "REBUILD");
	}


	/// <summary>Gets the statement that drops an index.</summary>
	/// <param name="index">Index.</param>
	/// <returns>Returns the statement, for example <c>DROP INDEX ix ON dbo.orders</c>; NULL for indexes of constraints, which are
	///          dropped with their constraint.</returns>
	public static string? GetDropStatement(SqlServerIndexStatistics index)
	{
		ArgumentNullException.ThrowIfNull(index);
		if(index.IsConstraint) { return null; }
		return ("DROP INDEX " + SqlServerCatalog._Quote(index.Name) + " ON " + index.QualifiedTable);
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


	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema, NULL for all schemas.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets the tables, sorted by schema and name.</summary>
	public IReadOnlyList<SqlServerTableStatistics> Tables
	{
		get;
	}


	/// <summary>Gets the indexes, sorted by schema, table and name.</summary>
	public IReadOnlyList<SqlServerIndexStatistics> Indexes
	{
		get;
	}


	/// <summary>Gets the size of the data files of the database in bytes, NULL if not known.</summary>
	public long? DataSize
	{
		get; private init;
	}


	/// <summary>Gets the size of the log files of the database in bytes, NULL if not known.</summary>
	public long? LogSize
	{
		get; private init;
	}


	/// <summary>Gets if the usage of the indexes is known (<c>VIEW SERVER STATE</c>).</summary>
	public bool IsUsageKnown
	{
		get; private init;
	}


	/// <summary>Gets if the fragmentation of the indexes is known (<c>VIEW DATABASE STATE</c>, and if it has been read).</summary>
	public bool IsFragmentationKnown
	{
		get; private init;
	}


	/// <summary>Gets the start of the server, since which the usage of the indexes counts; NULL if not known.</summary>
	public DateTime? ServerStart
	{
		get; private init;
	}


	/// <summary>Gets the size of the tables with their large values and indexes, as far as it is known.</summary>
	public long TotalSize
	{
		get { return Tables.Sum(m => (m.TotalSize ?? 0)); }
	}


	/// <summary>Gets the number of tables whose statistics should be updated
	///          (<see cref="SqlServerTableStatistics.NeedsStatistics"/>).</summary>
	public int StaleCount
	{
		get { return Tables.Count(m => m.NeedsStatistics); }
	}


	/// <summary>Gets the number of indexes that no query has read since the start of the server
	///          (<see cref="SqlServerIndexStatistics.IsUnused"/>).</summary>
	public int UnusedCount
	{
		get { return Indexes.Count(m => m.IsUnused); }
	}


	/// <summary>Gets the number of indexes that should be reorganized or rebuilt, disabled ones included.</summary>
	public int MaintenanceCount
	{
		get { return Indexes.Count(m => m.NeedsRebuild || m.NeedsReorganize); }
	}
}
