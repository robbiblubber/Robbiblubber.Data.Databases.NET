namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command New › Database… for the MariaDB server, which opens a template for a database in the
///          editor.</summary>
/// <remarks>See <see cref="MySqlBaseTemplateCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MariaDbProviderDescriptor.KEY)]
internal sealed class _NewDatabaseCommand: MySqlBaseTemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewDatabaseCommand(): base(CatalogKind.Database)
	{}
}
