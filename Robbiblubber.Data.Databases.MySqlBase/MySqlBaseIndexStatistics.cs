namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class holds the statistics of an index of a server of the MySQL family (<see cref="MySqlBaseStatistics"/>).</summary>
public sealed class MySqlBaseIndexStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	internal MySqlBaseIndexStatistics(string database, string table, string name)
	{
		Database = database;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the table.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets the name; the primary key is <c>PRIMARY</c>.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the columns, separated by commas.</summary>
	public string Columns
	{
		get; internal init;
	} = string.Empty;


	/// <summary>Gets the type, for example <c>BTREE</c> or <c>FULLTEXT</c>.</summary>
	public string IndexType
	{
		get; internal init;
	} = string.Empty;


	/// <summary>Gets if the index is the primary key.</summary>
	public bool IsPrimary
	{
		get { return Name.Equals("PRIMARY", StringComparison.OrdinalIgnoreCase); }
	}


	/// <summary>Gets if the index is unique.</summary>
	public bool IsUnique
	{
		get; internal init;
	}


	/// <summary>Gets the size in bytes (<c>mysql.innodb_index_stats</c>), NULL if unknown, for example for other engines.</summary>
	public long? Size
	{
		get; internal set;
	}


	/// <summary>Gets the rows read through the index since the server has started, NULL without usage counters.</summary>
	public long? RowsRead
	{
		get; internal set;
	}


	/// <summary>Gets if the index has not been used since the server has started: there are usage counters, it has read no row and
	///          it is neither the primary key nor unique.</summary>
	public bool IsUnused
	{
		get { return ((RowsRead == 0) && (!IsPrimary) && (!IsUnique)); }
	}


	/// <summary>Gets the statement that drops the index, NULL for the primary key and unique indexes.</summary>
	public string? DropStatement
	{
		get
		{
			if(IsPrimary || IsUnique) { return null; }
			return ("ALTER TABLE " + MySqlBaseCatalog._Backtick(Database) + "." + MySqlBaseCatalog._Backtick(Table) + " DROP INDEX " + MySqlBaseCatalog._Backtick(Name));
		}
	}
}
