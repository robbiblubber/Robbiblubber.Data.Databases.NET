namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class defines what <see cref="SqliteExporter"/> exports and how.</summary>
/// <remarks>Indexes and triggers belong to the exported tables and views. <see cref="Drop"/>, <see cref="RowsPerInsert"/>,
///          <see cref="Transaction"/> and <see cref="ForeignKeysOff"/> only apply to scripts.</remarks>
public sealed class SqliteExportOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the tables to export, unquoted.</summary>
	public List<string> Tables
	{
		get;
	} = [];


	/// <summary>Gets the names of the views to export, unquoted.</summary>
	public List<string> Views
	{
		get;
	} = [];


	/// <summary>Gets or sets if the structure (CREATE statements) is exported.</summary>
	public bool Structure
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the rows of the tables are exported.</summary>
	public bool Data
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the indexes of the tables are exported (with the structure).</summary>
	public bool Indexes
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the triggers of the tables and views are exported (with the structure).</summary>
	public bool Triggers
	{
		get; set;
	} = true;


	/// <summary>Gets or sets how a script handles objects that exist already.</summary>
	public SqliteExportDrop Drop
	{
		get; set;
	} = SqliteExportDrop.NONE;


	/// <summary>Gets or sets the number of rows per INSERT statement of a script, at least 1.</summary>
	public int RowsPerInsert
	{
		get; set;
	} = 100;


	/// <summary>Gets or sets if a script is enclosed in BEGIN and COMMIT.</summary>
	public bool Transaction
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if a script switches foreign keys off at the start and on at the end.</summary>
	public bool ForeignKeysOff
	{
		get; set;
	} = true;
}
