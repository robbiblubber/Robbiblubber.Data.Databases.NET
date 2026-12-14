namespace Robbiblubber.Data.Databases.MySql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command "Switch to Database…" for MySQL.</summary>
/// <remarks>See <see cref="MySqlBaseSwitchDatabaseCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MySqlProviderDescriptor.KEY)]
internal sealed class _SwitchDatabaseCommand: MySqlBaseSwitchDatabaseCommand
{}
