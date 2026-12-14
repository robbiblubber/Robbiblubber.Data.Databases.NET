namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Foreign Key… for H2 tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewForeignKeyCommand: _NewConstraintCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewForeignKeyCommand(): base("new.foreignkey", CatalogConstraintType.FOREIGN_KEY, "h2:command.new.foreignkey", "&Foreign Key…")
	{}
}
