namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds the statistics of a table, as <see cref="PostgreSqlStatistics"/> has read them.</summary>
public sealed class PostgreSqlTableStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of dead rows that a table may have before it needs a VACUUM, as the default of
	///          <c>autovacuum_vacuum_threshold</c>.</summary>
	public const long VACUUM_THRESHOLD = 50;

	/// <summary>Share of the live rows that may be dead before a table needs a VACUUM, as the default of
	///          <c>autovacuum_vacuum_scale_factor</c>.</summary>
	public const double VACUUM_SCALE_FACTOR = 0.2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="oid">Object identifier.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	private PostgreSqlTableStatistics(long oid, string schema, string name)
	{
		Oid = oid;
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the statistics from a row of the query of <see cref="PostgreSqlStatistics"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the statistics.</returns>
	internal static PostgreSqlTableStatistics _FromRow(object?[] row)
	{
		return new(PostgreSqlCatalog._Long(row[0]), PostgreSqlCatalog._String(row[1])!, PostgreSqlCatalog._String(row[2])!)
		{
			RelationKind = (PostgreSqlCatalog._String(row[3]) ?? "r"),
			LiveRows = PostgreSqlCatalog._Long(row[4]),
			DeadRows = PostgreSqlCatalog._Long(row[5]),
			TableSize = PostgreSqlCatalog._Long(row[6]),
			IndexSize = PostgreSqlCatalog._Long(row[7]),
			TotalSize = PostgreSqlCatalog._Long(row[8]),
			SeqScans = PostgreSqlCatalog._Long(row[9]),
			SeqRowsRead = PostgreSqlCatalog._Long(row[10]),
			IndexScans = ((row[11] is null or DBNull) ? null : PostgreSqlCatalog._Long(row[11])),
			Inserted = PostgreSqlCatalog._Long(row[12]),
			Updated = PostgreSqlCatalog._Long(row[13]),
			Deleted = PostgreSqlCatalog._Long(row[14]),
			LastVacuum = PostgreSqlStatistics._Time(row[15]),
			LastAnalyze = PostgreSqlStatistics._Time(row[16]),
			ModifiedSinceAnalyze = PostgreSqlCatalog._Long(row[17])
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier.</summary>
	public long Oid
	{
		get;
	}


	/// <summary>Gets the schema, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the name, unquoted.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return (PostgreSqlCatalog._Quote(Schema) + "." + PostgreSqlCatalog._Quote(Name)); }
	}


	/// <summary>Gets the kind of the relation as in <c>pg_class.relkind</c>: <c>r</c> for tables, <c>p</c> for partitioned tables,
	///          <c>m</c> for materialized views.</summary>
	public string RelationKind
	{
		get; private init;
	} = "r";


	/// <summary>Gets the estimated number of live rows.</summary>
	public long LiveRows
	{
		get; private init;
	}


	/// <summary>Gets the estimated number of dead rows, which VACUUM removes.</summary>
	public long DeadRows
	{
		get; private init;
	}


	/// <summary>Gets the share of the dead rows of all rows, from 0 to 1; 0 for empty tables.</summary>
	public double DeadRatio
	{
		get { return (((LiveRows + DeadRows) == 0) ? 0 : ((double) DeadRows / (LiveRows + DeadRows))); }
	}


	/// <summary>Gets if the table has more dead rows than autovacuum allows with its default settings
	///          (<see cref="VACUUM_THRESHOLD"/> + <see cref="VACUUM_SCALE_FACTOR"/> × live rows).</summary>
	public bool NeedsVacuum
	{
		get { return (DeadRows > (VACUUM_THRESHOLD + (VACUUM_SCALE_FACTOR * LiveRows))); }
	}


	/// <summary>Gets the size of the table with its TOAST data, without its indexes, in bytes.</summary>
	public long TableSize
	{
		get; private init;
	}


	/// <summary>Gets the size of the indexes in bytes.</summary>
	public long IndexSize
	{
		get; private init;
	}


	/// <summary>Gets the size of the table, its TOAST data and its indexes in bytes.</summary>
	public long TotalSize
	{
		get; private init;
	}


	/// <summary>Gets the number of sequential scans.</summary>
	public long SeqScans
	{
		get; private init;
	}


	/// <summary>Gets the number of rows read by sequential scans.</summary>
	public long SeqRowsRead
	{
		get; private init;
	}


	/// <summary>Gets the number of index scans, NULL if the table has no indexes.</summary>
	public long? IndexScans
	{
		get; private init;
	}


	/// <summary>Gets the number of inserted rows.</summary>
	public long Inserted
	{
		get; private init;
	}


	/// <summary>Gets the number of updated rows.</summary>
	public long Updated
	{
		get; private init;
	}


	/// <summary>Gets the number of deleted rows.</summary>
	public long Deleted
	{
		get; private init;
	}


	/// <summary>Gets the number of rows changed since the last ANALYZE.</summary>
	public long ModifiedSinceAnalyze
	{
		get; private init;
	}


	/// <summary>Gets the local time of the last VACUUM, manual or by autovacuum; NULL if the table has never been vacuumed.</summary>
	public DateTime? LastVacuum
	{
		get; private init;
	}


	/// <summary>Gets the local time of the last ANALYZE, manual or by autovacuum; NULL if the table has never been analyzed.</summary>
	public DateTime? LastAnalyze
	{
		get; private init;
	}
}
