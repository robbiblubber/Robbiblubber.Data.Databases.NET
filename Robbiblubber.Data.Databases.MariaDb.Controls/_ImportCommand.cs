namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command Import… for MariaDB databases: it runs an SQL script file in the database.</summary>
/// <remarks>See <see cref="MySqlBaseImportCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MariaDbProviderDescriptor.KEY)]
internal sealed class _ImportCommand: MySqlBaseImportCommand
{}
