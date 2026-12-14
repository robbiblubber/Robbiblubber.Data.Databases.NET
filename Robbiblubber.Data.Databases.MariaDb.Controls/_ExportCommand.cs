namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command Export… for MariaDB: for the server, user databases, their folders and their objects.</summary>
/// <remarks>See <see cref="MySqlBaseExportCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MariaDbProviderDescriptor.KEY)]
internal sealed class _ExportCommand: MySqlBaseExportCommand
{}
