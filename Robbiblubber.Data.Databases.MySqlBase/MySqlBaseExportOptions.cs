namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class defines what <see cref="MySqlBaseExporter"/> exports and how.</summary>
/// <remarks><para><see cref="Items"/> can hold databases, tables, views, sequences (MariaDB), functions, procedures and events, and
///          the folders of databases. A database stands for all of its objects, a folder for its objects. Other items, for
///          example columns, indexes or partitions, are ignored.</para>
///          <para>Triggers belong to the exported tables.</para></remarks>
public sealed class MySqlBaseExportOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items to export.</summary>
	public List<ICatalogItem> Items
	{
		get;
	} = [];


	/// <summary>Gets or sets if the structure (CREATE statements) is exported.</summary>
	public bool Structure
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the rows of the tables and the values of the sequences are exported.</summary>
	public bool Data
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the triggers of the tables are exported (with the structure).</summary>
	public bool Triggers
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the script drops the objects first, with <c>DROP … IF EXISTS</c> (with the structure).</summary>
	/// <remarks>Databases are not dropped.</remarks>
	public bool Drop
	{
		get; set;
	}


	/// <summary>Gets or sets if the script creates the databases with <c>CREATE DATABASE IF NOT EXISTS</c> and selects them with
	///          <c>USE</c>.</summary>
	/// <remarks>Without it, a script of one database has no <c>USE</c>, so it runs in the database that is selected where it is
	///          run; a script of several databases always selects them with <c>USE</c>.</remarks>
	public bool CreateDatabase
	{
		get; set;
	}


	/// <summary>Gets or sets if the <c>DEFINER</c> clauses of views, routines, triggers and events are kept.</summary>
	/// <remarks>Without them, the objects are created with the user who runs the script as definer. With them, that user needs
	///          the privilege to create objects for other users (<c>SET_USER_ID</c> or <c>SUPER</c>).</remarks>
	public bool Definers
	{
		get; set;
	}


	/// <summary>Gets or sets the number of rows per INSERT statement, at least 1.</summary>
	/// <remarks>A statement is also ended when its text exceeds one million characters, so it stays below
	///          <c>max_allowed_packet</c>.</remarks>
	public int RowsPerInsert
	{
		get; set;
	} = 100;
}
