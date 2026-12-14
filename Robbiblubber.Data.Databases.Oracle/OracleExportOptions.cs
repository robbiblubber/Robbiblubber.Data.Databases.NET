namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class defines what <see cref="OracleExporter"/> exports and how.</summary>
/// <remarks><para><see cref="Items"/> can hold schemas, the folders of schemas and their tables, views, materialized views,
///          sequences, synonyms, functions, procedures, packages and types. A schema stands for all of these objects, a folder for
///          its objects; a package or type stands for its specification and its body.</para>
///          <para><see cref="Items"/> can also hold users, roles, profiles and tablespaces and their folders; a folder stands for
///          the objects that can be exported (<see cref="OracleExporter.IsExportable(ICatalogItem)"/>). They are exported with the
///          structure. Other items are ignored.</para>
///          <para>Indexes, triggers, comments, foreign keys and privileges belong to the exported tables and views; quotas,
///          granted roles, system and object privileges and default roles to the exported users and roles.</para></remarks>
public sealed class OracleExportOptions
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


	/// <summary>Gets or sets if the rows of the tables are exported; the sequences start after their last value with the
	///          structure.</summary>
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


	/// <summary>Gets or sets if the privileges on the objects, and the roles and privileges granted to the exported users and
	///          roles, are exported as GRANT statements (with the structure).</summary>
	/// <remarks>Privileges name users, roles and objects, which must exist where the script is run.</remarks>
	public bool Privileges
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the storage clauses (tablespaces, segment and storage attributes) are exported.</summary>
	/// <remarks>Without them, the objects are created with the defaults of the user who runs the script.</remarks>
	public bool Storage
	{
		get; set;
	}


	/// <summary>Gets or sets if the script drops the objects first (with the structure); objects that do not exist are skipped.</summary>
	/// <remarks>The objects are dropped in reverse order; tables with <c>CASCADE CONSTRAINTS PURGE</c>, types with <c>FORCE</c>.
	///          Users, roles, profiles and tablespaces are never dropped.</remarks>
	public bool Drop
	{
		get; set;
	}


	/// <summary>Gets or sets if the script sets the schema of the objects with <c>ALTER SESSION SET CURRENT_SCHEMA</c>.</summary>
	/// <remarks>The names in the script are not qualified, so without this option the objects are created in the current schema
	///          of the user who runs the script. Scripts of more than one schema always set the schema.</remarks>
	public bool SetSchema
	{
		get; set;
	}


	/// <summary>Gets or sets the number of rows per INSERT statement (<c>INSERT ALL</c> for more than one), at least 1.</summary>
	public int RowsPerInsert
	{
		get; set;
	} = 50;
}
