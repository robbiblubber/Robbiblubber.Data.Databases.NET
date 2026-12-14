namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class defines what <see cref="PostgreSqlExporter"/> exports and how.</summary>
/// <remarks><para><see cref="Items"/> can hold schemas, relations (tables, views, materialized views, foreign tables), sequences,
///          routines, types, domains and the other objects of schemas, and extensions. A schema stands for all of its objects, a
///          partitioned table for its partitions too. Other items, for example columns or indexes, are ignored.</para>
///          <para>Indexes and triggers belong to the exported tables, views and materialized views.</para></remarks>
public sealed class PostgreSqlExportOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items to export.</summary>
	public List<ICatalogItem> Items
	{
		get;
	} = [];


	/// <summary>Gets or sets if the structure (CREATE statements and comments) is exported.</summary>
	public bool Structure
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the rows of the tables and the values of the sequences are exported.</summary>
	public bool Data
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the indexes are exported (with the structure); indexes of constraints are always exported with
	///          their constraints.</summary>
	public bool Indexes
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the triggers are exported (with the structure).</summary>
	public bool Triggers
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if row level security and the policies of the tables are exported (with the structure).</summary>
	/// <remarks>Policies name roles, which must exist where the script is run.</remarks>
	public bool Policies
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the privileges of the objects and their columns are exported (with the structure), as GRANT and
	///          REVOKE statements that change the default privileges.</summary>
	/// <remarks>Privileges name roles, which must exist where the script is run. The privileges of the owners are not exported,
	///          because the objects are created without owner.</remarks>
	public bool Privileges
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the script drops the objects first, with <c>DROP … IF EXISTS</c> (with the structure).</summary>
	/// <remarks>The foreign keys of the tables are dropped first, then the objects without CASCADE, in reverse order; schemas and
	///          extensions are not dropped.</remarks>
	public bool Drop
	{
		get; set;
	}


	/// <summary>Gets or sets how the rows are written.</summary>
	public PostgreSqlDataFormat DataFormat
	{
		get; set;
	} = PostgreSqlDataFormat.COPY;


	/// <summary>Gets or sets the number of rows per INSERT statement, at least 1 (<see cref="PostgreSqlDataFormat.INSERT"/>).</summary>
	public int RowsPerInsert
	{
		get; set;
	} = 100;


	/// <summary>Gets or sets if the script is enclosed in BEGIN and COMMIT.</summary>
	public bool Transaction
	{
		get; set;
	} = true;
}
