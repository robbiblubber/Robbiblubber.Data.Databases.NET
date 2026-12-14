namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command Properties… for MariaDB tables, which shows the table editor.</summary>
/// <remarks>See <see cref="MySqlBaseEditorCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MariaDbProviderDescriptor.KEY)]
internal sealed class _TablePropertiesCommand: MySqlBaseEditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _TablePropertiesCommand(): base("properties.table")
	{}
}
