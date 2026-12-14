namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the flags of catalog items.</summary>
[Flags]
public enum CatalogItemFlag: int
{
	/// <summary>No flags.</summary>
	NONE = 0,

	/// <summary>The item is a system object.</summary>
	SYSTEM = 2,

	/// <summary>The item is invalid or disabled, for example an invalid Oracle package or a disabled trigger.</summary>
	INVALID = 4,

	/// <summary>The container loads its children only on demand: the auto completion (<see cref="SqlCatalogCache"/>) only walks it
	///          once its children have been loaded, for example in the explorer or because a qualified name names it.</summary>
	/// <remarks>Servers of the MySQL family use it for databases other than the default database, so connecting does not load the
	///          objects of all databases.</remarks>
	ON_DEMAND = 8,

	/// <summary>The column is part of the primary key.</summary>
	PRIMARY_KEY = 16,

	/// <summary>The column references another table.</summary>
	FOREIGN_KEY = 32,

	/// <summary>The column is part of a unique constraint, or the index is unique.</summary>
	UNIQUE = 64,

	/// <summary>The column does not allow NULL values.</summary>
	NOT_NULL = 128,

	/// <summary>The column is generated or an identity column.</summary>
	GENERATED = 256,

	/// <summary>The database or schema is the current one of the connection; unqualified names refer to it. The explorer
	///          shows it in bold.</summary>
	CURRENT = 512
}
