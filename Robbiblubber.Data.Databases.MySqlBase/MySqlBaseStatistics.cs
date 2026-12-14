namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;
using System.Globalization;



/// <summary>This class holds a snapshot of the statistics of a server of the MySQL family: the sizes and the use of the tables and
///          indexes of a database or of all user databases.</summary>
/// <remarks><para>The sizes come from <c>information_schema.TABLES</c> (on MySQL read without its cache) and, for InnoDB, from
///          <c>mysql.innodb_index_stats</c> (sizes of the indexes) and <c>mysql.innodb_table_stats</c> (time of the last analyze).
///          Row counts of InnoDB are estimates. The free space (<c>DATA_FREE</c>) is space that OPTIMIZE TABLE gives back.</para>
///          <para>The use of the tables and indexes is counted since the server has started (<see cref="ServerStart"/>), by
///          <c>performance_schema</c> (MySQL; MariaDB if it is switched on) or by the user statistics of MariaDB
///          (<c>userstat</c>, <c>information_schema.TABLE_STATISTICS</c> and <c>INDEX_STATISTICS</c>). Without them
///          (<see cref="UsageSource"/> NULL) the counters are NULL and no index counts as unused.</para></remarks>
public sealed class MySqlBaseStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Source of the usage counters: <c>performance_schema</c>.</summary>
	public const string PERFORMANCE_SCHEMA = "performance_schema";

	/// <summary>Source of the usage counters: the user statistics of MariaDB.</summary>
	public const string USERSTAT = "userstat";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="database">Database, NULL for all user databases.</param>
	/// <param name="tables">Tables.</param>
	/// <param name="indexes">Indexes.</param>
	private MySqlBaseStatistics(DateTime time, string? database, IReadOnlyList<MySqlBaseTableStatistics> tables, IReadOnlyList<MySqlBaseIndexStatistics> indexes)
	{
		Time = time;
		Database = database;
		Tables = tables;
		Indexes = indexes;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the condition on the database.</summary>
	/// <param name="column">Column of the database.</param>
	/// <returns>Returns the condition: the database <c>@d</c>, or all databases except the system databases if it is NULL.</returns>
	private static string _Filter(string column)
	{
		return ("(" + column + " = @d OR (@d IS NULL AND " + column + " NOT IN ('information_schema', 'mysql', 'performance_schema', 'sys')))");
	}


	/// <summary>Reads rows, or none if the query fails, for example without the privileges for the table.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="sql">Query.</param>
	/// <param name="database">Database, NULL for all.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows, NULL if the query has failed.</returns>
	private static async Task<List<object?[]>?> _TryQueryAsync(MySqlBaseCatalog catalog, string sql, string? database, CancellationToken cancellationToken)
	{
		try { return await catalog._QueryAsync(sql, cancellationToken, ("d", database)).ConfigureAwait(false); }
		catch(DbException) { return null; }
	}


	/// <summary>Gets a time from a value.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the time, NULL if the value is none.</returns>
	private static DateTime? _Time(object? value)
	{
		return ((value is DateTime rval) ? rval : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Name of a database; NULL for all databases except the system databases.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot: tables and indexes sorted by size, the largest first.</returns>
	public static async Task<MySqlBaseStatistics> LoadAsync(MySqlBaseCatalog catalog, string? database = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		DateTime time = DateTime.Now;
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);
		if(!maria) { await _TryQueryAsync(catalog, "SET SESSION information_schema_stats_expiry = 0", null, cancellationToken).ConfigureAwait(false); }

		Dictionary<(string, string), MySqlBaseTableStatistics> tables = [];
		List<MySqlBaseTableStatistics> list = [];
		List<object?[]> analyzed = (await _TryQueryAsync(catalog, "SELECT database_name, SUBSTRING_INDEX(table_name, '#', 1), MAX(last_update) FROM mysql.innodb_table_stats WHERE " +
																  _Filter("database_name") + " GROUP BY 1, 2", database, cancellationToken).ConfigureAwait(false) ?? []);
		Dictionary<(string, string), DateTime?> last = analyzed.ToDictionary(m => (MySqlBaseCatalog._String(m[0]) ?? string.Empty, MySqlBaseCatalog._String(m[1]) ?? string.Empty), m => _Time(m[2]));

		foreach(object?[] i in await catalog._QueryAsync("SELECT TABLE_SCHEMA, TABLE_NAME, ENGINE, TABLE_ROWS, DATA_LENGTH, INDEX_LENGTH, DATA_FREE, UPDATE_TIME FROM information_schema.TABLES " +
														 "WHERE TABLE_TYPE IN ('BASE TABLE', 'SYSTEM VERSIONED') AND " + _Filter("TABLE_SCHEMA") + " " +
														 "ORDER BY COALESCE(DATA_LENGTH, 0) + COALESCE(INDEX_LENGTH, 0) DESC, 1, 2", cancellationToken, ("d", database)).ConfigureAwait(false))
		{
			string db = MySqlBaseCatalog._String(i[0])!, name = MySqlBaseCatalog._String(i[1])!;
			MySqlBaseTableStatistics table = new(db, name)
			{
				Engine = (MySqlBaseCatalog._String(i[2]) ?? string.Empty),
				Rows = (MySqlBaseCatalog._Long(i[3]) ?? 0),
				DataSize = (MySqlBaseCatalog._Long(i[4]) ?? 0),
				IndexSize = (MySqlBaseCatalog._Long(i[5]) ?? 0),
				FreeSize = (MySqlBaseCatalog._Long(i[6]) ?? 0),
				LastUpdate = _Time(i[7]),
				LastAnalyze = (last.TryGetValue((db, name), out DateTime? analyze) ? analyze : null)
			};
			tables[(db, name)] = table;
			list.Add(table);
		}

		Dictionary<(string, string, string), MySqlBaseIndexStatistics> indexes = [];
		foreach(object?[] i in await catalog._QueryAsync("SELECT TABLE_SCHEMA, TABLE_NAME, INDEX_NAME, MIN(NON_UNIQUE) = 0, MIN(INDEX_TYPE), " +
														 "GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX SEPARATOR ', ') FROM information_schema.STATISTICS WHERE " + _Filter("TABLE_SCHEMA") +
														 " GROUP BY TABLE_SCHEMA, TABLE_NAME, INDEX_NAME", cancellationToken, ("d", database)).ConfigureAwait(false))
		{
			string db = MySqlBaseCatalog._String(i[0])!, table = MySqlBaseCatalog._String(i[1])!, name = MySqlBaseCatalog._String(i[2])!;
			if(!tables.ContainsKey((db, table))) { continue; }

			indexes[(db, table, name)] = new MySqlBaseIndexStatistics(db, table, name)
			{
				IsUnique = MySqlBaseCatalog._Bool(i[3]),
				IndexType = (MySqlBaseCatalog._String(i[4]) ?? string.Empty),
				Columns = (MySqlBaseCatalog._String(i[5]) ?? string.Empty)
			};
		}
		foreach(object?[] i in (await _TryQueryAsync(catalog, "SELECT database_name, SUBSTRING_INDEX(table_name, '#', 1), index_name, SUM(stat_value) * @@innodb_page_size " +
															  "FROM mysql.innodb_index_stats WHERE stat_name = 'size' AND " + _Filter("database_name") + " GROUP BY 1, 2, 3",
															  database, cancellationToken).ConfigureAwait(false) ?? []))
		{
			if(indexes.TryGetValue((MySqlBaseCatalog._String(i[0]) ?? string.Empty, MySqlBaseCatalog._String(i[1]) ?? string.Empty, MySqlBaseCatalog._String(i[2]) ?? string.Empty),
								   out MySqlBaseIndexStatistics? index))
			{
				index.Size = MySqlBaseCatalog._Long(i[3]);
			}
		}

		string? source = null;
		List<object?[]>? tableUse = null, indexUse = null;
		if(MySqlBaseCatalog._Bool((await _TryQueryAsync(catalog, "SELECT @@performance_schema", null, cancellationToken).ConfigureAwait(false))?.FirstOrDefault()?[0]))
		{
			tableUse = await _TryQueryAsync(catalog, "SELECT OBJECT_SCHEMA, OBJECT_NAME, COUNT_FETCH, COUNT_INSERT + COUNT_UPDATE + COUNT_DELETE FROM performance_schema.table_io_waits_summary_by_table " +
													 "WHERE OBJECT_TYPE = 'TABLE' AND " + _Filter("OBJECT_SCHEMA"), database, cancellationToken).ConfigureAwait(false);
			indexUse = await _TryQueryAsync(catalog, "SELECT OBJECT_SCHEMA, OBJECT_NAME, INDEX_NAME, COUNT_FETCH FROM performance_schema.table_io_waits_summary_by_index_usage " +
													 "WHERE OBJECT_TYPE = 'TABLE' AND " + _Filter("OBJECT_SCHEMA"), database, cancellationToken).ConfigureAwait(false);
			if((tableUse is not null) && (indexUse is not null)) { source = PERFORMANCE_SCHEMA; }
		}
		if((source is null) && maria && MySqlBaseCatalog._Bool((await _TryQueryAsync(catalog, "SELECT @@userstat", null, cancellationToken).ConfigureAwait(false))?.FirstOrDefault()?[0]))
		{
			tableUse = await _TryQueryAsync(catalog, "SELECT TABLE_SCHEMA, TABLE_NAME, ROWS_READ, ROWS_CHANGED FROM information_schema.TABLE_STATISTICS WHERE " + _Filter("TABLE_SCHEMA"),
											database, cancellationToken).ConfigureAwait(false);
			indexUse = await _TryQueryAsync(catalog, "SELECT TABLE_SCHEMA, TABLE_NAME, INDEX_NAME, ROWS_READ FROM information_schema.INDEX_STATISTICS WHERE " + _Filter("TABLE_SCHEMA"),
											database, cancellationToken).ConfigureAwait(false);
			if((tableUse is not null) && (indexUse is not null)) { source = USERSTAT; }
		}

		if(source is not null)
		{
			foreach(MySqlBaseTableStatistics i in tables.Values)
			{
				i.RowsRead = i.RowsChanged = 0;
				if(source == PERFORMANCE_SCHEMA) { i.FullScanRows = 0; }
			}
			foreach(MySqlBaseIndexStatistics i in indexes.Values) { i.RowsRead = 0; }

			foreach(object?[] i in tableUse!)
			{
				if(!tables.TryGetValue((MySqlBaseCatalog._String(i[0]) ?? string.Empty, MySqlBaseCatalog._String(i[1]) ?? string.Empty), out MySqlBaseTableStatistics? table)) { continue; }

				table.RowsRead = (MySqlBaseCatalog._Long(i[2]) ?? 0);
				table.RowsChanged = (MySqlBaseCatalog._Long(i[3]) ?? 0);
			}
			foreach(object?[] i in indexUse!)
			{
				string db = (MySqlBaseCatalog._String(i[0]) ?? string.Empty), name = (MySqlBaseCatalog._String(i[1]) ?? string.Empty);
				long rows = (MySqlBaseCatalog._Long(i[3]) ?? 0);
				if(MySqlBaseCatalog._String(i[2]) is not string index)
				{
					if(tables.TryGetValue((db, name), out MySqlBaseTableStatistics? table)) { table.FullScanRows = rows; }
				}
				else if(indexes.TryGetValue((db, name, index), out MySqlBaseIndexStatistics? x)) { x.RowsRead = rows; }
			}
		}

		DateTime? start = null;
		if((await _TryQueryAsync(catalog, "SHOW GLOBAL STATUS LIKE 'Uptime'", null, cancellationToken).ConfigureAwait(false))?.FirstOrDefault() is object?[] uptime &&
		   long.TryParse(MySqlBaseCatalog._String(uptime[1]), NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds))
		{
			start = time.AddSeconds(-seconds);
		}

		Dictionary<(string, string), int> order = list.Select((m, n) => (m, n)).ToDictionary(m => (m.m.Database, m.m.Name), m => m.n);
		List<MySqlBaseIndexStatistics> sorted = indexes.Values.OrderByDescending(m => m.Size ?? -1).ThenBy(m => order[(m.Database, m.Table)]).ThenBy(m => m.IsPrimary ? 0 : 1)
													   .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
		return new MySqlBaseStatistics(time, database, list, sorted)
		{
			UsageSource = source,
			ServerStart = start
		};
	}


	/// <summary>Analyzes or optimizes a table (<c>ANALYZE TABLE</c>, <c>OPTIMIZE TABLE</c>).</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="table">Table.</param>
	/// <param name="optimize">Determines if the table is optimized; InnoDB then rebuilds and analyzes it.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the server reports errors.</exception>
	public static async Task MaintainAsync(MySqlBaseCatalog catalog, MySqlBaseTableStatistics table, bool optimize, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(table);

		string sql = ((optimize ? "OPTIMIZE TABLE " : "ANALYZE TABLE ") + table.QualifiedName);
		List<object?[]> rows = await catalog.UseConnectionAsync((m, n) => MySqlBaseCatalog._ReadAsync(m, sql, n), cancellationToken).ConfigureAwait(false);
		IReadOnlyList<string> errors = _MySqlBaseMaintenanceAction._GetErrors(rows);
		if(errors.Count > 0) { throw new InvalidOperationException(string.Join(" ", errors)); }
	}


	/// <summary>Formats a size in bytes.</summary>
	/// <param name="bytes">Size in bytes.</param>
	/// <returns>Returns the size as <c>812 bytes</c>, <c>12 kB</c>, <c>3.4 MB</c>, <c>1.2 GB</c> or <c>2.0 TB</c>, with one
	///          decimal for MB and above, in the current culture.</returns>
	public static string FormatSize(long bytes)
	{
		if(bytes < 1024) { return bytes.ToString(CultureInfo.CurrentCulture) + " bytes"; }
		if(bytes < (1024L * 1024)) { return Math.Round(bytes / 1024.0).ToString(CultureInfo.CurrentCulture) + " kB"; }

		string[] units = ["MB", "GB", "TB"];
		double value = (bytes / (1024.0 * 1024));
		int n = 0;
		while((value >= 1024) && (n < (units.Length - 1))) { value /= 1024; n++; }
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


	/// <summary>Gets the database of the snapshot, NULL for all user databases.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the tables, the largest first.</summary>
	public IReadOnlyList<MySqlBaseTableStatistics> Tables
	{
		get;
	}


	/// <summary>Gets the indexes, the largest first.</summary>
	public IReadOnlyList<MySqlBaseIndexStatistics> Indexes
	{
		get;
	}


	/// <summary>Gets the source of the usage counters: <see cref="PERFORMANCE_SCHEMA"/>, <see cref="USERSTAT"/>, or NULL if there
	///          are none.</summary>
	public string? UsageSource
	{
		get; private init;
	}


	/// <summary>Gets the local time when the server has started, since which the use is counted; NULL if unknown.</summary>
	public DateTime? ServerStart
	{
		get; private init;
	}


	/// <summary>Gets the size of the data and indexes of the tables in bytes.</summary>
	public long TotalSize
	{
		get { return Tables.Sum(m => m.TotalSize); }
	}


	/// <summary>Gets the number of tables that are worth optimizing (<see cref="MySqlBaseTableStatistics.NeedsOptimize"/>).</summary>
	public int OptimizeCount
	{
		get { return Tables.Count(m => m.NeedsOptimize); }
	}


	/// <summary>Gets the number of indexes that have not been used (<see cref="MySqlBaseIndexStatistics.IsUnused"/>).</summary>
	public int UnusedCount
	{
		get { return Indexes.Count(m => m.IsUnused); }
	}
}
