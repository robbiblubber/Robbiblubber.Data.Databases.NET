namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Procedure… for PostgreSQL schemas, which opens the editor for a new
///          procedure.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewProcedureCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewProcedureCommand(): base("new.procedure", CatalogCommandKind.NEW, "postgresql:command.new.procedure", "&Procedure…", 32)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Procedures" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._GetSchema(item, CatalogKind.Procedure) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlSchemaItem schema = (_PostgreSqlEditors._GetSchema(context.Item, CatalogKind.Procedure) ?? throw new InvalidOperationException("The item has no schema."));
		return _RoutineEditor._CreateAsync(schema, CatalogKind.Procedure, context);
	}
}
