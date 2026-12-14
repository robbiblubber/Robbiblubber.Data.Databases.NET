namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class holds the size, the usage and the fragmentation of an index, as <see cref="SqlServerStatistics"/> has read
///          them.</summary>
public sealed class SqlServerIndexStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fragmentation in percent from which an index should be reorganized.</summary>
	public const double REORGANIZE_THRESHOLD = 5;

	/// <summary>Fragmentation in percent from which an index should be rebuilt.</summary>
	public const double REBUILD_THRESHOLD = 30;

	/// <summary>Number of pages from which the fragmentation of an index matters.</summary>
	public const long MIN_PAGES = 1000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema of the table.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	private SqlServerIndexStatistics(string schema, string table, string name)
	{
		Schema = schema;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the statistics of an index from a row of the query of <see cref="SqlServerStatistics"/>.</summary>
	/// <param name="row">Row.</param>
	/// <param name="usage">Usage: seeks, scans, lookups, updates and last use; NULL if the usage is not known.</param>
	/// <param name="fragmentation">Fragmentation in percent and pages; NULL if it is not known.</param>
	/// <returns>Returns the statistics.</returns>
	internal static SqlServerIndexStatistics _FromRow(object?[] row, (long Seeks, long Scans, long Lookups, long Updates, DateTime? LastUsed)? usage, (double Percent, long Pages)? fragmentation)
	{
		return new((SqlServerCatalog._String(row[0]) ?? string.Empty), (SqlServerCatalog._String(row[1]) ?? string.Empty), (SqlServerCatalog._String(row[2]) ?? string.Empty))
		{
			ObjectId = (SqlServerCatalog._Long(row[3]) ?? 0),
			IndexId = (int) (SqlServerCatalog._Long(row[4]) ?? 0),
			IndexType = (SqlServerCatalog._String(row[5]) ?? string.Empty),
			IsUnique = SqlServerCatalog._Bool(row[6]),
			IsPrimary = SqlServerCatalog._Bool(row[7]),
			IsUniqueConstraint = SqlServerCatalog._Bool(row[8]),
			IsDisabled = SqlServerCatalog._Bool(row[9]),
			IsFiltered = SqlServerCatalog._Bool(row[10]),
			FillFactor = (int) (SqlServerCatalog._Long(row[11]) ?? 0),
			Size = ((SqlServerCatalog._Long(row[12]) is long pages) ? (pages * 8192) : null),
			Rows = SqlServerCatalog._Long(row[13]),
			StatisticsUpdated = (row[14] as DateTime?),
			IsMemoryOptimized = SqlServerCatalog._Bool(row[15]),
			IsUsageKnown = (usage is not null),
			Seeks = usage?.Seeks,
			Scans = usage?.Scans,
			Lookups = usage?.Lookups,
			Updates = usage?.Updates,
			LastUsed = usage?.LastUsed,
			Fragmentation = fragmentation?.Percent,
			Pages = fragmentation?.Pages
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the table.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the table.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the qualified name of the table, quoted where necessary, for example <c>dbo.orders</c>.</summary>
	public string QualifiedTable
	{
		get { return SqlServerCatalog._Qualify(Schema, Table); }
	}


	/// <summary>Gets the name as it is shown and selected, for example <c>dbo.orders.ix_customer</c>.</summary>
	public string QualifiedName
	{
		get { return QualifiedTable + "." + SqlServerCatalog._Quote(Name); }
	}


	/// <summary>Gets the object ID of the table.</summary>
	public long ObjectId
	{
		get; private init;
	}


	/// <summary>Gets the index ID: 1 for the clustered index.</summary>
	public int IndexId
	{
		get; private init;
	}


	/// <summary>Gets the type, for example <c>CLUSTERED</c>, <c>NONCLUSTERED</c> or <c>CLUSTERED COLUMNSTORE</c>.</summary>
	public string IndexType
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets if the index is the clustered index of its table.</summary>
	public bool IsClustered
	{
		get { return (IndexId == 1); }
	}


	/// <summary>Gets if the index is a columnstore index.</summary>
	public bool IsColumnstore
	{
		get { return IndexType.Contains("COLUMNSTORE", StringComparison.Ordinal); }
	}


	/// <summary>Gets if the index is unique.</summary>
	public bool IsUnique
	{
		get; private init;
	}


	/// <summary>Gets if the index belongs to the primary key.</summary>
	public bool IsPrimary
	{
		get; private init;
	}


	/// <summary>Gets if the index belongs to a unique constraint.</summary>
	public bool IsUniqueConstraint
	{
		get; private init;
	}


	/// <summary>Gets if the index belongs to a constraint.</summary>
	public bool IsConstraint
	{
		get { return (IsPrimary || IsUniqueConstraint); }
	}


	/// <summary>Gets if the index is disabled.</summary>
	public bool IsDisabled
	{
		get; private init;
	}


	/// <summary>Gets if the index is filtered (<c>WHERE</c>).</summary>
	public bool IsFiltered
	{
		get; private init;
	}


	/// <summary>Gets the fill factor, 0 for the default.</summary>
	public int FillFactor
	{
		get; private init;
	}


	/// <summary>Gets if the index belongs to a memory-optimized table; it cannot be reorganized or rebuilt with
	///          <c>ALTER INDEX</c>.</summary>
	public bool IsMemoryOptimized
	{
		get; private init;
	}


	/// <summary>Gets the space reserved for the index in bytes; for the clustered index, with the rows of the table.</summary>
	public long? Size
	{
		get; private init;
	}


	/// <summary>Gets the number of rows.</summary>
	public long? Rows
	{
		get; private init;
	}


	/// <summary>Gets when the statistics of the index have been updated, NULL if never.</summary>
	public DateTime? StatisticsUpdated
	{
		get; private init;
	}


	/// <summary>Gets if the usage is known (<c>sys.dm_db_index_usage_stats</c>, which needs <c>VIEW SERVER STATE</c>).</summary>
	public bool IsUsageKnown
	{
		get; private init;
	}


	/// <summary>Gets the seeks of queries since the start of the server, NULL if not known.</summary>
	public long? Seeks
	{
		get; private init;
	}


	/// <summary>Gets the scans of queries since the start of the server, NULL if not known.</summary>
	public long? Scans
	{
		get; private init;
	}


	/// <summary>Gets the lookups of queries since the start of the server, NULL if not known.</summary>
	public long? Lookups
	{
		get; private init;
	}


	/// <summary>Gets the reads of queries (seeks, scans and lookups) since the start of the server, NULL if not known.</summary>
	public long? Reads
	{
		get { return (IsUsageKnown ? ((Seeks ?? 0) + (Scans ?? 0) + (Lookups ?? 0)) : null); }
	}


	/// <summary>Gets the changes by DML since the start of the server, NULL if not known.</summary>
	public long? Updates
	{
		get; private init;
	}


	/// <summary>Gets when queries have read the index last, NULL if not known or never since the start of the server.</summary>
	public DateTime? LastUsed
	{
		get; private init;
	}


	/// <summary>Gets if no query has read the index since the start of the server, while its usage is known; indexes of
	///          constraints, clustered and disabled indexes are not counted.</summary>
	public bool IsUnused
	{
		get { return (IsUsageKnown && (Reads == 0) && (!IsConstraint) && (!IsClustered) && (!IsDisabled)); }
	}


	/// <summary>Gets the logical fragmentation of the leaf level in percent (<c>sys.dm_db_index_physical_stats</c>, mode
	///          <c>LIMITED</c>), NULL if not known.</summary>
	public double? Fragmentation
	{
		get; private init;
	}


	/// <summary>Gets the pages of the leaf level, NULL if not known.</summary>
	public long? Pages
	{
		get; private init;
	}


	/// <summary>Gets if the index can be reorganized or rebuilt with <c>ALTER INDEX</c>.</summary>
	public bool CanMaintain
	{
		get { return (!IsMemoryOptimized) && (IndexType is "CLUSTERED" or "NONCLUSTERED" or "CLUSTERED COLUMNSTORE" or "NONCLUSTERED COLUMNSTORE" or "XML" or "SPATIAL"); }
	}


	/// <summary>Gets if the index should be reorganized: fragmented by <see cref="REORGANIZE_THRESHOLD"/> to
	///          <see cref="REBUILD_THRESHOLD"/> percent, with at least <see cref="MIN_PAGES"/> pages.</summary>
	public bool NeedsReorganize
	{
		get { return CanMaintain && (!IsDisabled) && (!IsColumnstore) && (Fragmentation is double f) && (f >= REORGANIZE_THRESHOLD) && (f < REBUILD_THRESHOLD) && ((Pages ?? 0) >= MIN_PAGES); }
	}


	/// <summary>Gets if the index should be rebuilt: disabled, or fragmented by <see cref="REBUILD_THRESHOLD"/> percent or more,
	///          with at least <see cref="MIN_PAGES"/> pages.</summary>
	public bool NeedsRebuild
	{
		get { return CanMaintain && (IsDisabled || ((!IsColumnstore) && (Fragmentation is double f) && (f >= REBUILD_THRESHOLD) && ((Pages ?? 0) >= MIN_PAGES))); }
	}


	/// <summary>Gets if the index has a problem: unused, disabled or fragmented.</summary>
	public bool HasProblem
	{
		get { return (IsUnused || NeedsRebuild || NeedsReorganize); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return QualifiedName + " (" + IndexType + ")";
	}
}
