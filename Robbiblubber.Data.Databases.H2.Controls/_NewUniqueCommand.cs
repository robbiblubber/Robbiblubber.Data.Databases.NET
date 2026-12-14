namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Unique Constraint… for H2 tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewUniqueCommand: _NewConstraintCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewUniqueCommand(): base("new.unique", CatalogConstraintType.UNIQUE, "h2:command.new.unique", "&Unique Constraint…")
	{}
}
