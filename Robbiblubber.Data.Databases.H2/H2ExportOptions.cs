namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class defines what <see cref="H2Exporter"/> exports and how.</summary>
/// <remarks><para><see cref="Items"/> can hold schemas (<see cref="H2SchemaItem"/>) and tables and views
///          (<see cref="H2TableItem"/>); other items are ignored. Without items, the whole database is exported.</para>
///          <para>Schemas alone are exported with <c>SCRIPT … SCHEMA</c>: with all of their objects. As soon as a table or view
///          is in the items, the tables and views of the schemas are exported with <c>SCRIPT … TABLE</c>; H2 then writes the
///          sequences, domains and functions of the schemas of the tables too.</para></remarks>
public sealed class H2ExportOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items to export; empty for the whole database.</summary>
	public List<ICatalogItem> Items
	{
		get;
	} = [];


	/// <summary>Gets or sets if the structure (CREATE statements, constraints, indexes, triggers, comments) is exported.</summary>
	/// <remarks>Without the structure, only the INSERT statements of the rows are written.</remarks>
	public bool Structure
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the rows of the tables are exported, as INSERT statements.</summary>
	public bool Data
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the script drops the tables and sequences first, with <c>DROP … IF EXISTS</c> (with the
	///          structure).</summary>
	/// <remarks>H2 drops tables with <c>CASCADE</c>, so views and foreign keys of other tables that depend on them are dropped
	///          too.</remarks>
	public bool Drop
	{
		get; set;
	}


	/// <summary>Gets or sets if each row gets an INSERT statement of its own; FALSE writes one INSERT with many rows per
	///          table.</summary>
	public bool OneRowPerInsert
	{
		get; set;
	}


	/// <summary>Gets or sets if the INSERT statements name the columns.</summary>
	public bool ColumnNames
	{
		get; set;
	}


	/// <summary>Gets or sets if the users, roles and rights are exported (with the structure); only for the whole database.</summary>
	/// <remarks>Without them, schemas are created without <c>AUTHORIZATION</c>: they belong to the user who runs the script.</remarks>
	public bool Users
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the password hashes of the users are exported; FALSE creates the users with empty passwords.</summary>
	public bool Passwords
	{
		get; set;
	}


	/// <summary>Gets or sets if the settings of the database (<c>SET …</c>) are exported (with the structure).</summary>
	public bool Settings
	{
		get; set;
	}
}
