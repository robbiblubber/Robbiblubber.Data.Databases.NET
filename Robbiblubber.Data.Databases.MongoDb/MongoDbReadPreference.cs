namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This enumeration defines from which members of a replica set a connection reads.</summary>
/// <remarks>Transactions always read from the primary.</remarks>
public enum MongoDbReadPreference
{
	/// <summary>Only the primary.</summary>
	PRIMARY = 0,

	/// <summary>The primary; a secondary if no primary is available.</summary>
	PRIMARY_PREFERRED = 1,

	/// <summary>Only secondaries.</summary>
	SECONDARY = 2,

	/// <summary>A secondary; the primary if no secondary is available.</summary>
	SECONDARY_PREFERRED = 3,

	/// <summary>The member with the lowest latency.</summary>
	NEAREST = 4
}
