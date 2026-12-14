namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This enumeration defines the modules of virtual tables that <see cref="SqliteVirtualTableDefinition"/> creates.</summary>
public enum SqliteVirtualTableModule: int
{
	/// <summary>Full-text search (<c>fts5</c>).</summary>
	FTS5 = 0,

	/// <summary>R*Tree index with floating-point coordinates (<c>rtree</c>).</summary>
	RTREE = 1,

	/// <summary>R*Tree index with integer coordinates (<c>rtree_i32</c>).</summary>
	RTREE_I32 = 2
}
