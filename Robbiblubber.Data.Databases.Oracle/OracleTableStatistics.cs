namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class holds the statistics and the size of a table, as <see cref="OracleStatistics"/> has read them.</summary>
/// <remarks>The rows, blocks and average row length are those of the optimizer statistics (<c>ALL_TABLES</c>), as of
///          <see cref="LastAnalyzed"/>; the changes since then come from <c>ALL_TAB_MODIFICATIONS</c>, the sizes from the
///          segments.</remarks>
public sealed class OracleTableStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	private OracleTableStatistics(string owner, string name)
	{
		Owner = owner;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the statistics of a table from a row of the query of <see cref="OracleStatistics"/>.</summary>
	/// <param name="row">Row.</param>
	/// <param name="sizes">Sizes of the table, its LOBs and its indexes; NULL if they are not known.</param>
	/// <returns>Returns the statistics.</returns>
	internal static OracleTableStatistics _FromRow(object?[] row, (long Table, long Lobs, long Indexes)? sizes)
	{
		return new(OracleCatalog._String(row[0])!, OracleCatalog._String(row[1])!)
		{
			Rows = OracleCatalog._Long(row[2]),
			Blocks = OracleCatalog._Long(row[3]),
			AverageRowLength = OracleCatalog._Long(row[4]),
			LastAnalyzed = (row[5] as DateTime?),
			IsStale = OracleCatalog._Bool(row[6]),
			IsLocked = (row[7] is not null),
			IsPartitioned = OracleCatalog._Bool(row[8]),
			IsTemporary = OracleCatalog._Bool(row[9]),
			Inserted = (OracleCatalog._Long(row[10]) ?? 0),
			Updated = (OracleCatalog._Long(row[11]) ?? 0),
			Deleted = (OracleCatalog._Long(row[12]) ?? 0),
			IsTruncated = OracleCatalog._Bool(row[13]),
			TableSize = sizes?.Table,
			LobSize = sizes?.Lobs,
			IndexSize = sizes?.Indexes
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return OracleLanguage.Instance.QuoteQualifiedName(Owner, Name); }
	}


	/// <summary>Gets the number of rows of the statistics, NULL if the table has not been analyzed.</summary>
	public long? Rows
	{
		get; private init;
	}


	/// <summary>Gets the number of used blocks of the statistics, NULL if the table has not been analyzed.</summary>
	public long? Blocks
	{
		get; private init;
	}


	/// <summary>Gets the average length of a row in bytes, NULL if the table has not been analyzed.</summary>
	public long? AverageRowLength
	{
		get; private init;
	}


	/// <summary>Gets the time of the statistics, NULL if the table has not been analyzed.</summary>
	public DateTime? LastAnalyzed
	{
		get; private init;
	}


	/// <summary>Gets if Oracle considers the statistics stale: more than 10 % of the rows have changed since they were
	///          gathered.</summary>
	public bool IsStale
	{
		get; private init;
	}


	/// <summary>Gets if the statistics are locked (<c>DBMS_STATS.LOCK_TABLE_STATS</c>); gathering them fails then.</summary>
	public bool IsLocked
	{
		get; private init;
	}


	/// <summary>Gets if the statistics should be gathered: the table has none, or they are stale, and they are not locked.</summary>
	public bool NeedsStatistics
	{
		get { return ((!IsLocked) && (!IsTemporary) && ((LastAnalyzed is null) || IsStale)); }
	}


	/// <summary>Gets if the table is partitioned.</summary>
	public bool IsPartitioned
	{
		get; private init;
	}


	/// <summary>Gets if the table is a temporary table.</summary>
	public bool IsTemporary
	{
		get; private init;
	}


	/// <summary>Gets the number of inserted rows since the statistics were gathered, as far as Oracle has recorded them.</summary>
	public long Inserted
	{
		get; private init;
	}


	/// <summary>Gets the number of updated rows since the statistics were gathered.</summary>
	public long Updated
	{
		get; private init;
	}


	/// <summary>Gets the number of deleted rows since the statistics were gathered.</summary>
	public long Deleted
	{
		get; private init;
	}


	/// <summary>Gets if the table has been truncated since the statistics were gathered.</summary>
	public bool IsTruncated
	{
		get; private init;
	}


	/// <summary>Gets the number of changed rows since the statistics were gathered.</summary>
	public long Modified
	{
		get { return (Inserted + Updated + Deleted); }
	}


	/// <summary>Gets the size of the segments of the table in bytes, NULL if it is not known.</summary>
	public long? TableSize
	{
		get; private init;
	}


	/// <summary>Gets the size of the LOB segments of the table in bytes, NULL if it is not known.</summary>
	public long? LobSize
	{
		get; private init;
	}


	/// <summary>Gets the size of the indexes of the table in bytes, NULL if it is not known.</summary>
	public long? IndexSize
	{
		get; private init;
	}


	/// <summary>Gets the size of the table with its LOBs and indexes in bytes, NULL if it is not known.</summary>
	public long? TotalSize
	{
		get { return ((TableSize is null) ? null : (TableSize + (LobSize ?? 0) + (IndexSize ?? 0))); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return QualifiedName;
	}
}
