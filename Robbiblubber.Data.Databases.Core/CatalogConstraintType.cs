namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the types of constraints (<see cref="IConstraintItem"/>).</summary>
public enum CatalogConstraintType: int
{
	/// <summary>Primary key.</summary>
	PRIMARY_KEY = 0,

	/// <summary>Foreign key.</summary>
	FOREIGN_KEY = 1,

	/// <summary>UNIQUE constraint.</summary>
	UNIQUE = 2,

	/// <summary>CHECK constraint.</summary>
	CHECK = 3
}
