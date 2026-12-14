namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class represents an object of a copy, an export or an import (<see cref="_SqliteCopy"/>).</summary>
/// <param name="type">Type from <c>sqlite_master</c>.</param>
/// <param name="name">Name.</param>
/// <param name="table">Table or view of an index or trigger, the name for tables and views.</param>
/// <param name="sql">CREATE statement.</param>
internal sealed class _SqliteObject(string type, string name, string table, string sql)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type from <c>sqlite_master</c>: <c>table</c>, <c>index</c>, <c>view</c> or <c>trigger</c>.</summary>
	internal string Type
	{
		get;
	} = type;


	/// <summary>Gets the name.</summary>
	internal string Name
	{
		get;
	} = name;


	/// <summary>Gets the table or view of an index or trigger.</summary>
	internal string Table
	{
		get;
	} = table;


	/// <summary>Gets the CREATE statement.</summary>
	internal string Sql
	{
		get;
	} = sql;


	/// <summary>Gets the keyword after CREATE: TABLE, INDEX, VIEW or TRIGGER.</summary>
	internal string Keyword
	{
		get { return Type.ToUpperInvariant(); }
	}


	/// <summary>Gets or sets the columns of a table that are copied as data.</summary>
	internal string[] Columns
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the names of the objects this object depends on.</summary>
	internal string[] References
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the AUTOINCREMENT sequence of a table, NULL for none.</summary>
	internal long? Sequence
	{
		get; set;
	}
}
