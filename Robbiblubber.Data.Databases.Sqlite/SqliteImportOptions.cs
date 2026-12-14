namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class defines what <see cref="SqliteImporter.ImportDatabaseAsync"/> imports from a database file and how.</summary>
/// <remarks>Indexes and triggers belong to the imported tables and views.</remarks>
public sealed class SqliteImportOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the tables to import, unquoted.</summary>
	public List<string> Tables
	{
		get;
	} = [];


	/// <summary>Gets the names of the views to import, unquoted.</summary>
	public List<string> Views
	{
		get;
	} = [];


	/// <summary>Gets or sets if the rows of the tables are imported.</summary>
	public bool Data
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the indexes of the tables are imported.</summary>
	public bool Indexes
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the triggers of the tables and views are imported.</summary>
	public bool Triggers
	{
		get; set;
	} = true;


	/// <summary>Gets or sets how objects that exist in the database are handled.</summary>
	public SqliteImportExisting Existing
	{
		get; set;
	} = SqliteImportExisting.ERROR;
}
