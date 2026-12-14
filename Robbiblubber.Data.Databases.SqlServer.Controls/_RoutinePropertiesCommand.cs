namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of SQL Server procedures and functions.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _RoutinePropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _RoutinePropertiesCommand(): base("properties.routine", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for procedures and functions of user schemas; CLR routines, encrypted routines and routines of SQL Server are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqlServerObjectItem) && (_SqlServerEditors._IsUserObject(item, CatalogKind.Procedure, true) || _SqlServerEditors._IsUserObject(item, CatalogKind.Function, true)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerObjectItem item = ((context.Item as SqlServerObjectItem) ?? throw new InvalidOperationException("The item is no procedure or function."));
		return _RoutineEditor._EditAsync(item, context);
	}
}
