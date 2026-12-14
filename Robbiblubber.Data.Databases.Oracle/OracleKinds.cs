namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class provides the catalog kinds that are specific to Oracle.</summary>
/// <remarks>The display texts are looked up with the symbols <c>oracle:kind.&lt;name&gt;</c>.</remarks>
public static class OracleKinds
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database link (<c>ALL_DB_LINKS</c>).</summary>
	public static readonly CatalogKind DatabaseLink = new("oracle.dblink", "Database Link");

	/// <summary>Schema object of a type that the catalog only shows with its definition, for example a Java source, a
	///          scheduler job or a queue.</summary>
	/// <remarks>The object type of <c>ALL_OBJECTS</c> is <see cref="OracleObjectItem.ObjectType"/>.</remarks>
	public static readonly CatalogKind Object = new("oracle.object", "Object");

	/// <summary>Partition of a table (<c>ALL_TAB_PARTITIONS</c>).</summary>
	public static readonly CatalogKind Partition = new("oracle.partition", "Partition");

	/// <summary>Object in the recycle bin (<c>USER_RECYCLEBIN</c>).</summary>
	public static readonly CatalogKind RecycledObject = new("oracle.recycled", "Dropped Object");

	/// <summary>Profile (<c>DBA_PROFILES</c>).</summary>
	public static readonly CatalogKind Profile = new("oracle.profile", "Profile");

	/// <summary>Tablespace (<c>DBA_TABLESPACES</c> or <c>USER_TABLESPACES</c>).</summary>
	public static readonly CatalogKind Tablespace = new("oracle.tablespace", "Tablespace");

	/// <summary>Directory object (<c>ALL_DIRECTORIES</c>).</summary>
	public static readonly CatalogKind Directory = new("oracle.directory", "Directory");

	/// <summary>Application context (<c>DBA_CONTEXT</c>).</summary>
	public static readonly CatalogKind Context = new("oracle.context", "Context");
}
