namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command Properties… for MariaDB users, which shows the account editor.</summary>
/// <remarks>See <see cref="MySqlBaseEditorCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MariaDbProviderDescriptor.KEY)]
internal sealed class _UserPropertiesCommand: MySqlBaseEditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _UserPropertiesCommand(): base("properties.user")
	{}
}
