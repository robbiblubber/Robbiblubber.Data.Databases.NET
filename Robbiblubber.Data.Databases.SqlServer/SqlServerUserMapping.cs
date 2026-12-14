namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes the user of a login in a database, for the login editor.</summary>
/// <param name="Database">Database.</param>
/// <param name="User">Name of the user.</param>
/// <param name="DefaultSchema">Default schema, NULL for <c>dbo</c> or unchanged.</param>
public sealed record SqlServerUserMapping(string Database, string User, string? DefaultSchema);
