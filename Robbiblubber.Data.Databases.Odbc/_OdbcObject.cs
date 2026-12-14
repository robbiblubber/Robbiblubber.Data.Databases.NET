namespace Robbiblubber.Data.Databases.Odbc;



/// <summary>This record describes a table or view as the catalog functions of ODBC report it.</summary>
/// <param name="Catalog">Catalog, NULL if the driver reports none.</param>
/// <param name="Schema">Schema, NULL if the driver reports none.</param>
/// <param name="Name">Name.</param>
/// <param name="Type">Type as reported, in upper case, for example <c>TABLE</c>, <c>VIEW</c> or <c>SYSTEM TABLE</c>.</param>
/// <param name="IsView">Determines if the object is a view.</param>
/// <param name="IsSystem">Determines if the object belongs to the system.</param>
/// <param name="Remarks">Remarks, NULL if there are none.</param>
internal sealed record _OdbcObject(string? Catalog, string? Schema, string Name, string Type, bool IsView, bool IsSystem, string? Remarks);
