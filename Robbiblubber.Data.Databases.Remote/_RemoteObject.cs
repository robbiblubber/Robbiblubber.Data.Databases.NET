namespace Robbiblubber.Data.Databases.Remote;



/// <summary>This record describes a table or view as the host reports it.</summary>
/// <param name="Catalog">Catalog name, NULL if the database has no catalogs.</param>
/// <param name="Schema">Schema name, NULL if the database has no schemas.</param>
/// <param name="Name">Name.</param>
/// <param name="Type">Table type as the host reports it, in upper case, for example <c>TABLE</c> or <c>SYSTEM VIEW</c>.</param>
/// <param name="IsView">Determines if the object is a view.</param>
/// <param name="IsSystem">Determines if the object is a system object.</param>
/// <param name="Remarks">Remarks, NULL if there are none.</param>
internal sealed record _RemoteObject(string? Catalog, string? Schema, string Name, string Type, bool IsView, bool IsSystem, string? Remarks);
