namespace Robbiblubber.Data.Databases.H2;



/// <summary>This enumeration defines how the H2 provider reaches the database.</summary>
public enum H2ConnectionMode: int
{
	/// <summary>A database file, opened by the host (embedded mode): <c>jdbc:h2:file:path</c>.</summary>
	FILE = 0,

	/// <summary>An H2 server (TCP server mode): <c>jdbc:h2:tcp://host:port/database</c>.</summary>
	SERVER = 1,

	/// <summary>An in-memory database of the host: <c>jdbc:h2:mem:name</c>. It is kept until the host ends.</summary>
	MEMORY = 2,

	/// <summary>A JDBC URL as it is, for example with <c>ssl:</c> or <c>zip:</c>.</summary>
	URL = 3
}
