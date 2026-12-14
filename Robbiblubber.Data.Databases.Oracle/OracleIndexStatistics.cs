namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class holds the statistics and the size of an index, as <see cref="OracleStatistics"/> has read them.</summary>
/// <remarks>The usage comes from <c>DBA_INDEX_USAGE</c>, which Oracle fills by sampling; it is only known if the user may read
///          that view.</remarks>
public sealed class OracleIndexStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	private OracleIndexStatistics(string owner, string table, string name)
	{
		Owner = owner;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the statistics of an index from a row of the query of <see cref="OracleStatistics"/>.</summary>
	/// <param name="row">Row.</param>
	/// <param name="size">Size of the index segments, NULL if it is not known.</param>
	/// <param name="usage">Number of accesses and last use, NULL if the usage is not known.</param>
	/// <returns>Returns the statistics.</returns>
	internal static OracleIndexStatistics _FromRow(object?[] row, long? size, (long Accesses, DateTime? LastUsed)? usage)
	{
		string constraint = (OracleCatalog._String(row[13]) ?? string.Empty);
		return new(OracleCatalog._String(row[0])!, OracleCatalog._String(row[1])!, OracleCatalog._String(row[2])!)
		{
			IndexType = (OracleCatalog._String(row[3]) ?? string.Empty),
			IsUnique = (OracleCatalog._String(row[4]) == "UNIQUE"),
			Status = (OracleCatalog._String(row[5]) ?? string.Empty),
			IsVisible = (OracleCatalog._String(row[6]) != "INVISIBLE"),
			Height = ((OracleCatalog._Long(row[7]) is long blevel) ? (blevel + 1) : null),
			LeafBlocks = OracleCatalog._Long(row[8]),
			DistinctKeys = OracleCatalog._Long(row[9]),
			ClusteringFactor = OracleCatalog._Long(row[10]),
			Rows = OracleCatalog._Long(row[11]),
			LastAnalyzed = (row[12] as DateTime?),
			IsPrimary = (constraint == "P"),
			IsConstraint = (constraint.Length > 0),
			Size = size,
			Accesses = usage?.Accesses,
			LastUsed = usage?.LastUsed,
			IsUsageKnown = (usage is not null)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner of the index.</summary>
	public string Owner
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


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return OracleLanguage.Instance.QuoteQualifiedName(Owner, Name); }
	}


	/// <summary>Gets the type, for example <c>NORMAL</c>, <c>BITMAP</c> or <c>FUNCTION-BASED NORMAL</c>.</summary>
	public string IndexType
	{
		get; private init;
	} = string.Empty;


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


	/// <summary>Gets if the index belongs to a primary key or unique constraint.</summary>
	public bool IsConstraint
	{
		get; private init;
	}


	/// <summary>Gets the status: <c>VALID</c>, <c>UNUSABLE</c> or <c>N/A</c> for partitioned indexes.</summary>
	public string Status
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets if the index can be used; unusable indexes must be rebuilt.</summary>
	public bool IsValid
	{
		get { return (Status != "UNUSABLE"); }
	}


	/// <summary>Gets if the optimizer uses the index (not <c>INVISIBLE</c>).</summary>
	public bool IsVisible
	{
		get; private init;
	}


	/// <summary>Gets the height of the B-tree (<c>BLEVEL</c> + 1), NULL if the index has not been analyzed.</summary>
	public long? Height
	{
		get; private init;
	}


	/// <summary>Gets the number of leaf blocks, NULL if the index has not been analyzed.</summary>
	public long? LeafBlocks
	{
		get; private init;
	}


	/// <summary>Gets the number of distinct keys, NULL if the index has not been analyzed.</summary>
	public long? DistinctKeys
	{
		get; private init;
	}


	/// <summary>Gets the clustering factor: how many blocks a scan of the index visits in the table; close to the number of
	///          blocks of the table is good, close to the number of rows is bad. NULL if the index has not been analyzed.</summary>
	public long? ClusteringFactor
	{
		get; private init;
	}


	/// <summary>Gets the number of rows of the statistics, NULL if the index has not been analyzed.</summary>
	public long? Rows
	{
		get; private init;
	}


	/// <summary>Gets the time of the statistics, NULL if the index has not been analyzed.</summary>
	public DateTime? LastAnalyzed
	{
		get; private init;
	}


	/// <summary>Gets the size of the segments of the index in bytes, NULL if it is not known.</summary>
	public long? Size
	{
		get; private init;
	}


	/// <summary>Gets if the usage of the index is known (<c>DBA_INDEX_USAGE</c> can be read).</summary>
	public bool IsUsageKnown
	{
		get; private init;
	}


	/// <summary>Gets the number of accesses that Oracle has recorded, NULL if the usage is not known.</summary>
	public long? Accesses
	{
		get; private init;
	}


	/// <summary>Gets the last time Oracle has recorded a use, NULL if it has recorded none or the usage is not known.</summary>
	public DateTime? LastUsed
	{
		get; private init;
	}


	/// <summary>Gets if the index looks unused: Oracle has recorded no access, and it does not belong to a constraint.</summary>
	/// <remarks>Oracle records the usage by sampling, so a rarely used index can look unused.</remarks>
	public bool IsUnused
	{
		get { return (IsUsageKnown && (Accesses == 0) && (!IsConstraint)); }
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
