namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class defines what <see cref="SqlServerExporter"/> exports and how.</summary>
/// <remarks><para><see cref="Items"/> can hold schemas, their folders, tables, views, sequences, synonyms, procedures,
///          functions, types, XML schema collections and the other objects of schemas, all of one database. A schema stands for
///          all of its objects. Other items, for example columns, indexes or triggers, are ignored.</para>
///          <para>Indexes and triggers belong to the exported tables and views.</para></remarks>
public sealed class SqlServerExportOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of rows of an INSERT statement, the limit of <c>VALUES</c> in SQL Server.</summary>
	public const int MAX_ROWS_PER_INSERT = 1000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items to export.</summary>
	public List<ICatalogItem> Items
	{
		get;
	} = [];


	/// <summary>Gets or sets if the structure (CREATE statements and descriptions) is exported.</summary>
	public bool Structure
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the rows of the tables, the values of the identity columns and of the sequences are
	///          exported.</summary>
	public bool Data
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the indexes are exported (with the structure); indexes of primary keys and unique constraints
	///          are always exported with their constraints.</summary>
	public bool Indexes
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the triggers of the tables and views are exported (with the structure).</summary>
	public bool Triggers
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the permissions on the objects, their columns and the exported schemas are exported (with the
	///          structure), as GRANT and DENY statements.</summary>
	/// <remarks>Permissions name users and roles, which must exist where the script is run.</remarks>
	public bool Permissions
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the extended properties (for example <c>MS_Description</c>) of the objects and their columns are
	///          exported (with the structure).</summary>
	public bool ExtendedProperties
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the script drops the objects first, with <c>DROP … IF EXISTS</c> (with the structure).</summary>
	/// <remarks>The foreign keys of the exported tables are dropped first, then the objects in reverse order; schemas are not
	///          dropped. Objects that are not exported and depend on the exported objects (for example foreign keys of other tables)
	///          make the DROP statements fail.</remarks>
	public bool Drop
	{
		get; set;
	}


	/// <summary>Gets or sets the number of rows per INSERT statement, from 1 to <see cref="MAX_ROWS_PER_INSERT"/>.</summary>
	public int RowsPerInsert
	{
		get; set;
	} = 100;


	/// <summary>Gets or sets if the script runs in one transaction: <c>SET XACT_ABORT ON</c> and <c>BEGIN TRANSACTION</c> at the
	///          start, <c>COMMIT TRANSACTION</c> at the end.</summary>
	public bool Transaction
	{
		get; set;
	} = true;
}
