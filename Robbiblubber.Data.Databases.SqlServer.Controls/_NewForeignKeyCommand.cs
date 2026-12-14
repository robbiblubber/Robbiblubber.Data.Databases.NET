namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Foreign Key… for SQL Server tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewForeignKeyCommand: _NewConstraintCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewForeignKeyCommand(): base("new.foreignkey", CatalogConstraintType.FOREIGN_KEY, "sqlserver:command.new.foreignkey", "&Foreign Key…")
	{}
}
