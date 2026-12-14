namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command Grant Wizard… of databases and their folders.</summary>
/// <remarks>See <see cref="MySqlBaseEditorCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MariaDbProviderDescriptor.KEY)]
internal sealed class _GrantWizardCommand: MySqlBaseEditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _GrantWizardCommand(): base("grantwizard")
	{}
}
