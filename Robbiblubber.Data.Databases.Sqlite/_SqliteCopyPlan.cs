namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class holds the objects of a copy in their order (<see cref="_SqliteCopy._ReadPlanAsync"/>).</summary>
/// <param name="tables">Tables, referenced tables first.</param>
/// <param name="indexes">Indexes of the tables.</param>
/// <param name="views">Views, used views first.</param>
/// <param name="triggers">Triggers of the tables and views.</param>
internal sealed class _SqliteCopyPlan(List<_SqliteObject> tables, List<_SqliteObject> indexes, List<_SqliteObject> views, List<_SqliteObject> triggers)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tables, referenced tables first.</summary>
	internal List<_SqliteObject> Tables
	{
		get;
	} = tables;


	/// <summary>Gets the indexes of the tables.</summary>
	internal List<_SqliteObject> Indexes
	{
		get;
	} = indexes;


	/// <summary>Gets the views, used views first.</summary>
	internal List<_SqliteObject> Views
	{
		get;
	} = views;


	/// <summary>Gets the triggers of the tables and views.</summary>
	internal List<_SqliteObject> Triggers
	{
		get;
	} = triggers;
}
