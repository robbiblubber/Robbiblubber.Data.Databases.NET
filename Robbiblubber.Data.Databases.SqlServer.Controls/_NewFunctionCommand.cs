namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Function… for SQL Server schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewFunctionCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewFunctionCommand(): base("new.function", CatalogCommandKind.NEW, "sqlserver:command.new.function", "&Function…", 30)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Functions" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_SqlServerEditors._GetSchema(item, CatalogKind.Function) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerSchemaItem target = (_SqlServerEditors._GetSchema(context.Item, CatalogKind.Function) ?? throw new InvalidOperationException("The item has no schema."));
		return _RoutineEditor._CreateAsync(target, SqlServerRoutineDefinition.FUNCTION, context);
	}
}
