namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of Oracle materialized views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _MaterializedViewPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _MaterializedViewPropertiesCommand(): base("properties.mview", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for materialized views of user schemas.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleTableItem) && _OracleEditors._IsUserObject(item, CatalogKind.MaterializedView));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleTableItem item = ((context.Item as OracleTableItem) ?? throw new InvalidOperationException("The item is no materialized view."));
		return _MaterializedViewEditor._EditAsync(item, context);
	}
}
