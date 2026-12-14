namespace Robbiblubber.Data.Databases.Remote;



/// <summary>This record describes a procedure or function as the host reports it.</summary>
/// <param name="Catalog">Catalog name, NULL if the database has no catalogs.</param>
/// <param name="Schema">Schema name, NULL if the database has no schemas.</param>
/// <param name="Name">Name.</param>
/// <param name="IsFunction">Determines if the routine is a function.</param>
/// <param name="Remarks">Remarks, NULL if there are none.</param>
internal sealed record _RemoteRoutine(string? Catalog, string? Schema, string Name, bool IsFunction, string? Remarks);
