namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class holds the statistics and the size of a table, as <see cref="SqlServerStatistics"/> has read them.</summary>
public sealed class SqlServerTableStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	private SqlServerTableStatistics(string schema, string name)
	{
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the statistics of a table from a row of the query of <see cref="SqlServerStatistics"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the statistics.</returns>
	internal static SqlServerTableStatistics _FromRow(object?[] row)
	{
		return new((SqlServerCatalog._String(row[0]) ?? string.Empty), (SqlServerCatalog._String(row[1]) ?? string.Empty))
		{
			ObjectId = (SqlServerCatalog._Long(row[2]) ?? 0),
			Rows = SqlServerCatalog._Long(row[3]),
			TableSize = _Bytes(row[4]),
			LobSize = _Bytes(row[5]),
			IndexSize = _Bytes(row[6]),
			IsMemoryOptimized = SqlServerCatalog._Bool(row[7]),
			Partitions = (int) (SqlServerCatalog._Long(row[8]) ?? 1),
			StatisticsCount = (int) (SqlServerCatalog._Long(row[9]) ?? 0),
			LastUpdated = (row[10] as DateTime?),
			Modified = (SqlServerCatalog._Long(row[11]) ?? 0),
			StaleCount = (int) (SqlServerCatalog._Long(row[12]) ?? 0),
			NoRecomputeCount = (int) (SqlServerCatalog._Long(row[13]) ?? 0),
			IsHeap = SqlServerCatalog._Bool(row[14]),
			IsTemporal = ((SqlServerCatalog._Long(row[15]) ?? 0) == 2)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a size from pages of 8 KB.</summary>
	/// <param name="pages">Pages.</param>
	/// <returns>Returns the bytes, NULL for NULL.</returns>
	private static long? _Bytes(object? pages)
	{
		return ((SqlServerCatalog._Long(pages) is long n) ? (n * 8192) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the qualified name, quoted where necessary, for example <c>dbo.orders</c>.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}


	/// <summary>Gets the object ID.</summary>
	public long ObjectId
	{
		get; private init;
	}


	/// <summary>Gets the number of rows (<c>sys.partitions</c>), NULL if not known.</summary>
	public long? Rows
	{
		get; private init;
	}


	/// <summary>Gets the space reserved for the rows (heap or clustered index, with row overflow) in bytes.</summary>
	public long? TableSize
	{
		get; private init;
	}


	/// <summary>Gets the space reserved for large values (LOB) in bytes.</summary>
	public long? LobSize
	{
		get; private init;
	}


	/// <summary>Gets the space reserved for the nonclustered indexes in bytes.</summary>
	public long? IndexSize
	{
		get; private init;
	}


	/// <summary>Gets the space reserved for the table, its large values and its indexes in bytes.</summary>
	public long? TotalSize
	{
		get { return ((TableSize is null) && (LobSize is null) && (IndexSize is null)) ? null : ((TableSize ?? 0) + (LobSize ?? 0) + (IndexSize ?? 0)); }
	}


	/// <summary>Gets if the table is memory-optimized; its sizes are not known.</summary>
	public bool IsMemoryOptimized
	{
		get; private init;
	}


	/// <summary>Gets if the table has no clustered index (heap).</summary>
	public bool IsHeap
	{
		get; private init;
	}


	/// <summary>Gets if the table is a system-versioned temporal table.</summary>
	public bool IsTemporal
	{
		get; private init;
	}


	/// <summary>Gets the number of partitions.</summary>
	public int Partitions
	{
		get; private init;
	} = 1;


	/// <summary>Gets if the table is partitioned.</summary>
	public bool IsPartitioned
	{
		get { return (Partitions > 1); }
	}


	/// <summary>Gets the number of statistics of the table, of indexes and of columns.</summary>
	public int StatisticsCount
	{
		get; private init;
	}


	/// <summary>Gets when the oldest statistics of the table have been updated, NULL if none has been updated.</summary>
	public DateTime? LastUpdated
	{
		get; private init;
	}


	/// <summary>Gets the most changes of a column with statistics since its statistics have been updated.</summary>
	public long Modified
	{
		get; private init;
	}


	/// <summary>Gets the number of statistics that are outdated: never updated while the table has rows, or with more changes than
	///          the threshold of the automatic update (the smaller of 500 + 20 % of the rows and the square root of 1000 times the
	///          rows).</summary>
	public int StaleCount
	{
		get; private init;
	}


	/// <summary>Gets the number of statistics that are not updated automatically (<c>NORECOMPUTE</c>).</summary>
	public int NoRecomputeCount
	{
		get; private init;
	}


	/// <summary>Gets if the statistics of the table should be updated.</summary>
	public bool NeedsStatistics
	{
		get { return (StaleCount > 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return QualifiedName + " (" + (Rows?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?") + " rows)";
	}
}
