namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › UNIQUE… for SQL Server tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewUniqueCommand: _NewConstraintCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewUniqueCommand(): base("new.unique", CatalogConstraintType.UNIQUE, "sqlserver:command.new.unique", "&UNIQUE Constraint…")
	{}
}
