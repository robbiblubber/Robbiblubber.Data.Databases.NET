namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class holds the statistics of a table of a server of the MySQL family (<see cref="MySqlBaseStatistics"/>).</summary>
public sealed class MySqlBaseTableStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Free space from which a table is worth optimizing, in bytes.</summary>
	public const long OPTIMIZE_THRESHOLD = (10L * 1024 * 1024);

	/// <summary>Share of the free space in the size of the table from which a table is worth optimizing.</summary>
	public const double OPTIMIZE_SCALE_FACTOR = 0.2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	internal MySqlBaseTableStatistics(string database, string name)
	{
		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a table is worth optimizing.</summary>
	/// <param name="free">Free space in bytes.</param>
	/// <param name="size">Size of the data and the indexes in bytes.</param>
	/// <returns>Returns TRUE if the free space is at least <see cref="OPTIMIZE_THRESHOLD"/> and
	///          <see cref="OPTIMIZE_SCALE_FACTOR"/> of the size.</returns>
	internal static bool _NeedsOptimize(long free, long size)
	{
		return ((free >= OPTIMIZE_THRESHOLD) && (free >= (OPTIMIZE_SCALE_FACTOR * size)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the qualified name as it is written in SQL, for example <c>`sales`.`orders`</c>.</summary>
	public string QualifiedName
	{
		get { return (MySqlBaseCatalog._Backtick(Database) + "." + MySqlBaseCatalog._Backtick(Name)); }
	}


	/// <summary>Gets the storage engine, for example <c>InnoDB</c>; empty if unknown.</summary>
	public string Engine
	{
		get; internal init;
	} = string.Empty;


	/// <summary>Gets the estimated number of rows (<c>TABLE_ROWS</c>); InnoDB only estimates it.</summary>
	public long Rows
	{
		get; internal init;
	}


	/// <summary>Gets the size of the data in bytes (<c>DATA_LENGTH</c>).</summary>
	public long DataSize
	{
		get; internal init;
	}


	/// <summary>Gets the size of the indexes in bytes (<c>INDEX_LENGTH</c>).</summary>
	public long IndexSize
	{
		get; internal init;
	}


	/// <summary>Gets the size of the data and the indexes in bytes.</summary>
	public long TotalSize
	{
		get { return (DataSize + IndexSize); }
	}


	/// <summary>Gets the free space in bytes (<c>DATA_FREE</c>): space of deleted rows that OPTIMIZE TABLE gives back.</summary>
	public long FreeSize
	{
		get; internal init;
	}


	/// <summary>Gets the share of the free space in the size of the data and the indexes and the free space.</summary>
	public double FreeRatio
	{
		get { return (((TotalSize + FreeSize) == 0) ? 0 : ((double) FreeSize / (TotalSize + FreeSize))); }
	}


	/// <summary>Gets if the table is worth optimizing: it has at least 10 MB free space, and at least 20 % of its size.</summary>
	public bool NeedsOptimize
	{
		get { return _NeedsOptimize(FreeSize, TotalSize); }
	}


	/// <summary>Gets the rows read since the server has started, NULL without usage counters.</summary>
	public long? RowsRead
	{
		get; internal set;
	}


	/// <summary>Gets the rows inserted, changed and deleted since the server has started, NULL without usage counters.</summary>
	public long? RowsChanged
	{
		get; internal set;
	}


	/// <summary>Gets the rows read without index (by full scans) since the server has started, NULL if unknown (only
	///          <c>performance_schema</c> counts them).</summary>
	public long? FullScanRows
	{
		get; internal set;
	}


	/// <summary>Gets the time of the last change (<c>UPDATE_TIME</c>), NULL if unknown.</summary>
	public DateTime? LastUpdate
	{
		get; internal init;
	}


	/// <summary>Gets the time of the last analyze (<c>mysql.innodb_table_stats</c>), NULL if unknown.</summary>
	public DateTime? LastAnalyze
	{
		get; internal set;
	}
}
