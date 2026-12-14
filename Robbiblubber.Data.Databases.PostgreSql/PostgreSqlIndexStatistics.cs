namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds the statistics of an index, as <see cref="PostgreSqlStatistics"/> has read them.</summary>
public sealed class PostgreSqlIndexStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="oid">Object identifier.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="table">Name of the table.</param>
	/// <param name="name">Name.</param>
	private PostgreSqlIndexStatistics(long oid, string schema, string table, string name)
	{
		Oid = oid;
		Schema = schema;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the statistics from a row of the query of <see cref="PostgreSqlStatistics"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the statistics.</returns>
	internal static PostgreSqlIndexStatistics _FromRow(object?[] row)
	{
		return new(PostgreSqlCatalog._Long(row[0]), PostgreSqlCatalog._String(row[1])!, PostgreSqlCatalog._String(row[2])!, PostgreSqlCatalog._String(row[3])!)
		{
			Size = PostgreSqlCatalog._Long(row[4]),
			Scans = PostgreSqlCatalog._Long(row[5]),
			RowsRead = PostgreSqlCatalog._Long(row[6]),
			RowsFetched = PostgreSqlCatalog._Long(row[7]),
			IsUnique = PostgreSqlCatalog._Bool(row[8]),
			IsPrimary = PostgreSqlCatalog._Bool(row[9]),
			IsConstraint = PostgreSqlCatalog._Bool(row[10]),
			IsValid = PostgreSqlCatalog._Bool(row[11])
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


	/// <summary>Gets the name of the table, unquoted.</summary>
	public string Table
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


	/// <summary>Gets the size in bytes.</summary>
	public long Size
	{
		get; private init;
	}


	/// <summary>Gets the number of scans.</summary>
	public long Scans
	{
		get; private init;
	}


	/// <summary>Gets the number of index entries read by scans.</summary>
	public long RowsRead
	{
		get; private init;
	}


	/// <summary>Gets the number of table rows fetched by simple index scans.</summary>
	public long RowsFetched
	{
		get; private init;
	}


	/// <summary>Gets if the index is unique.</summary>
	public bool IsUnique
	{
		get; private init;
	}


	/// <summary>Gets if the index is the index of the primary key.</summary>
	public bool IsPrimary
	{
		get; private init;
	}


	/// <summary>Gets if the index belongs to a constraint (primary key, unique or exclusion constraint).</summary>
	public bool IsConstraint
	{
		get; private init;
	}


	/// <summary>Gets if the index is valid; it is not after a failed <c>CREATE INDEX CONCURRENTLY</c>.</summary>
	public bool IsValid
	{
		get; private init;
	}


	/// <summary>Gets if the index has never been scanned since the last reset of the statistics and does not enforce uniqueness,
	///          so it can probably be dropped.</summary>
	public bool IsUnused
	{
		get { return ((Scans == 0) && !IsUnique && !IsConstraint); }
	}
}
