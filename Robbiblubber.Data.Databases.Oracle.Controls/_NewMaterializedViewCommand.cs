namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Materialized View… for Oracle schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _NewMaterializedViewCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewMaterializedViewCommand(): base("new.mview", CatalogCommandKind.NEW, "oracle:command.new.mview", "&Materialized View…", 7)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Materialized Views" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_OracleEditors._GetSchema(item, CatalogKind.MaterializedView) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleSchemaItem target = (_OracleEditors._GetSchema(context.Item, CatalogKind.MaterializedView) ?? throw new InvalidOperationException("The item has no schema."));
		return _MaterializedViewEditor._CreateAsync(target, context);
	}
}
