namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command "Process List…" for MariaDB: it opens the window with the connections of the
///          server.</summary>
/// <remarks>See <see cref="MySqlBaseProcessListCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MariaDbProviderDescriptor.KEY)]
internal sealed class _ProcessListCommand: MySqlBaseProcessListCommand
{}
