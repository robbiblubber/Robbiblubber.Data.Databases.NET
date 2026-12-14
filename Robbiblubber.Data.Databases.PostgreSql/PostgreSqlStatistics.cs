namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Globalization;



/// <summary>This class holds a snapshot of the statistics of a PostgreSQL database: the sizes and use of its tables
///          (<c>pg_stat_all_tables</c>) and indexes (<c>pg_stat_all_indexes</c>).</summary>
/// <remarks><para>The tables are tables, partitioned tables and materialized views. Without a schema, the tables and indexes of
///          all schemas except the system schemas (<c>pg_catalog</c>, <c>information_schema</c> and the TOAST schemas) are
///          read.</para>
///          <para>The counters are collected by the server since the last reset of the statistics (<see cref="StatsReset"/>); row
///          counts are estimates that are updated by VACUUM and ANALYZE. Dead rows are an estimate of the bloat: real bloat can
///          only be measured with the extension <c>pgstattuple</c>.</para></remarks>
public sealed class PostgreSqlStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Columns and source of the tables; parameter <c>@s</c> is the schema, NULL for all user schemas.</summary>
	private const string _TABLES_SQL = "SELECT c.oid::bigint, n.nspname::text, c.relname::text, c.relkind::text, " +
									   "COALESCE(s.n_live_tup, 0), COALESCE(s.n_dead_tup, 0), pg_table_size(c.oid), pg_indexes_size(c.oid), pg_total_relation_size(c.oid), " +
									   "COALESCE(s.seq_scan, 0), COALESCE(s.seq_tup_read, 0), s.idx_scan, COALESCE(s.n_tup_ins, 0), COALESCE(s.n_tup_upd, 0), COALESCE(s.n_tup_del, 0), " +
									   "EXTRACT(EPOCH FROM GREATEST(s.last_vacuum, s.last_autovacuum))::float8, EXTRACT(EPOCH FROM GREATEST(s.last_analyze, s.last_autoanalyze))::float8, " +
									   "COALESCE(s.n_mod_since_analyze, 0) " +
									   "FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace LEFT JOIN pg_stat_all_tables s ON s.relid = c.oid " +
									   "WHERE c.relkind IN ('r', 'p', 'm') AND ((@s::text IS NULL AND n.nspname NOT IN ('pg_catalog', 'information_schema') " +
									   "AND n.nspname !~ '^pg_toast' AND (n.nspname !~ '^pg_temp_' OR n.oid = pg_my_temp_schema())) OR n.nspname = @s::text) " +
									   "ORDER BY pg_total_relation_size(c.oid) DESC, 2, 3";

	/// <summary>Columns and source of the indexes; parameter <c>@s</c> as in <see cref="_TABLES_SQL"/>.</summary>
	private const string _INDEXES_SQL = "SELECT x.oid::bigint, n.nspname::text, c.relname::text, x.relname::text, pg_relation_size(x.oid), " +
										"COALESCE(s.idx_scan, 0), COALESCE(s.idx_tup_read, 0), COALESCE(s.idx_tup_fetch, 0), i.indisunique, i.indisprimary, " +
										"EXISTS (SELECT 1 FROM pg_constraint k WHERE k.conindid = x.oid AND k.contype IN ('p', 'u', 'x')), i.indisvalid " +
										"FROM pg_index i JOIN pg_class x ON x.oid = i.indexrelid JOIN pg_class c ON c.oid = i.indrelid " +
										"JOIN pg_namespace n ON n.oid = c.relnamespace LEFT JOIN pg_stat_all_indexes s ON s.indexrelid = x.oid " +
										"WHERE c.relkind IN ('r', 'p', 'm') AND ((@s::text IS NULL AND n.nspname NOT IN ('pg_catalog', 'information_schema') " +
										"AND n.nspname !~ '^pg_toast' AND (n.nspname !~ '^pg_temp_' OR n.oid = pg_my_temp_schema())) OR n.nspname = @s::text) " +
										"ORDER BY pg_relation_size(x.oid) DESC, 2, 3, 4";

	/// <summary>Size of the database and time of the last reset of its statistics.</summary>
	private const string _DATABASE_SQL = "SELECT pg_database_size(current_database()), EXTRACT(EPOCH FROM d.stats_reset)::float8 FROM pg_stat_database d " +
										 "WHERE d.datname = current_database()";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="schema">Schema, NULL for all user schemas.</param>
	/// <param name="tables">Tables.</param>
	/// <param name="indexes">Indexes.</param>
	private PostgreSqlStatistics(DateTime time, string? schema, IReadOnlyList<PostgreSqlTableStatistics> tables, IReadOnlyList<PostgreSqlIndexStatistics> indexes)
	{
		Time = time;
		Schema = schema;
		Tables = tables;
		Indexes = indexes;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a local time from seconds since 1970 (<c>EXTRACT(EPOCH FROM …)</c>).</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the local time, NULL for NULL.</returns>
	internal static DateTime? _Time(object? value)
	{
		if((value is null) || (value is DBNull)) { return null; }
		return DateTimeOffset.FromUnixTimeMilliseconds((long) Math.Round(Convert.ToDouble(value, CultureInfo.InvariantCulture) * 1000)).LocalDateTime;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics of the database of a connection.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Name of a schema, unquoted; NULL for all schemas except the system schemas.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot: tables and indexes sorted by size, the largest first.</returns>
	public static async Task<PostgreSqlStatistics> LoadAsync(ICatalog catalog, string? schema = null, CancellationToken cancellationToken = default)
	{
		PostgreSqlCatalog cat = (PostgreSqlCatalog) catalog;
		DateTime time = DateTime.Now;

		List<PostgreSqlTableStatistics> tables = [];
		foreach(object?[] i in await cat._QueryAsync(_TABLES_SQL, cancellationToken, ("s", schema)).ConfigureAwait(false)) { tables.Add(PostgreSqlTableStatistics._FromRow(i)); }

		List<PostgreSqlIndexStatistics> indexes = [];
		foreach(object?[] i in await cat._QueryAsync(_INDEXES_SQL, cancellationToken, ("s", schema)).ConfigureAwait(false)) { indexes.Add(PostgreSqlIndexStatistics._FromRow(i)); }

		object?[]? db = (await cat._QueryAsync(_DATABASE_SQL, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		return new PostgreSqlStatistics(time, schema, tables, indexes)
		{
			DatabaseSize = ((db is null) ? 0 : PostgreSqlCatalog._Long(db[0])),
			StatsReset = ((db is null) ? null : _Time(db[1]))
		};
	}


	/// <summary>Vacuums and analyzes a table (<c>VACUUM (ANALYZE)</c>), outside a transaction.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>VACUUM cannot run in a transaction, so the statement is executed on its own on the catalog connection.</remarks>
	public static Task VacuumAsync(ICatalog catalog, PostgreSqlTableStatistics table, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);

		string sql = ("VACUUM (ANALYZE) " + table.QualifiedName);
		return ((CatalogBase) catalog).UseConnectionAsync(async (m, n) =>
		{
			await using System.Data.Common.DbCommand cmd = m.CreateCommand();
			cmd.CommandText = sql;
			await cmd.ExecuteNonQueryAsync(n).ConfigureAwait(false);
		}, cancellationToken);
	}


	/// <summary>Formats a size in bytes.</summary>
	/// <param name="bytes">Size in bytes.</param>
	/// <returns>Returns the size as <c>812 bytes</c>, <c>12 kB</c>, <c>3.4 MB</c>, <c>1.2 GB</c> or <c>2.0 TB</c>, like
	///          <c>pg_size_pretty</c> with one decimal for MB and above, in the current culture.</returns>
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


	/// <summary>Gets the schema of the snapshot, NULL for all user schemas.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets the tables, the largest first.</summary>
	public IReadOnlyList<PostgreSqlTableStatistics> Tables
	{
		get;
	}


	/// <summary>Gets the indexes, the largest first.</summary>
	public IReadOnlyList<PostgreSqlIndexStatistics> Indexes
	{
		get;
	}


	/// <summary>Gets the size of the database in bytes.</summary>
	public long DatabaseSize
	{
		get; private init;
	}


	/// <summary>Gets the local time of the last reset of the statistics of the database, NULL if they have never been reset.</summary>
	public DateTime? StatsReset
	{
		get; private init;
	}


	/// <summary>Gets the number of tables that need a VACUUM (<see cref="PostgreSqlTableStatistics.NeedsVacuum"/>).</summary>
	public int VacuumCount
	{
		get { return Tables.Count(m => m.NeedsVacuum); }
	}


	/// <summary>Gets the number of indexes that have never been used (<see cref="PostgreSqlIndexStatistics.IsUnused"/>).</summary>
	public int UnusedCount
	{
		get { return Indexes.Count(m => m.IsUnused); }
	}
}
