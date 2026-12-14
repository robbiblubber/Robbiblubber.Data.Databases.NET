namespace Robbiblubber.Data.Databases.MySql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command Export… for MySQL: for the server, user databases, their folders and their objects.</summary>
/// <remarks>See <see cref="MySqlBaseExportCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MySqlProviderDescriptor.KEY)]
internal sealed class _ExportCommand: MySqlBaseExportCommand
{}
