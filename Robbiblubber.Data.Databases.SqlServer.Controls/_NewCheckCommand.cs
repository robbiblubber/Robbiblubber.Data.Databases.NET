namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › CHECK… for SQL Server tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewCheckCommand: _NewConstraintCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewCheckCommand(): base("new.check", CatalogConstraintType.CHECK, "sqlserver:command.new.check", "C&HECK Constraint…")
	{}
}
