namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class defines the kinds of catalog items of servers of the MySQL family that have no common kind.</summary>
/// <remarks>Texts are looked up with <c>mysqlbase:kind.</c> and the part of the key after the dot.</remarks>
public static class MySqlBaseKinds
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Event of a database (<c>CREATE EVENT</c>), a statement that the event scheduler executes.</summary>
	/// <remarks>It has no base kind, so it is not taken for a procedure; the visuals show it with the image of procedures.</remarks>
	public static readonly CatalogKind Event = new("mysqlbase.event", "Event");

	/// <summary>Partition of a partitioned table.</summary>
	/// <remarks>It has no base kind, so it is not taken for a table: its rows are read through the table.</remarks>
	public static readonly CatalogKind Partition = new("mysqlbase.partition", "Partition");
}
