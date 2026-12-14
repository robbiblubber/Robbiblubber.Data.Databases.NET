namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Materialized View… for PostgreSQL schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewMaterializedViewCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewMaterializedViewCommand(): base("new.mview", CatalogCommandKind.NEW, "postgresql:command.new.mview", "&Materialized View…", 7)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Materialized Views" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._GetSchema(item, CatalogKind.MaterializedView) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlSchemaItem schema = (_PostgreSqlEditors._GetSchema(context.Item, CatalogKind.MaterializedView) ?? throw new InvalidOperationException("The item has no schema."));
		return _ViewEditor._CreateAsync(schema, true, context);
	}
}
