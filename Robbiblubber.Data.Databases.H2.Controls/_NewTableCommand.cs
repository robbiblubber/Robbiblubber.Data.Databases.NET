namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Table… for H2 schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewTableCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTableCommand(): base("new.table", CatalogCommandKind.NEW, "h2:command.new.table", "Ta&ble…", 5)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for schemas that are no system schemas and their "Tables" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_H2Editors._GetSchema(item, CatalogKind.Table) is not null);
	}


	/// <inheritdoc/>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2SchemaItem schema = (_H2Editors._GetSchema(context.Item, CatalogKind.Table) ?? throw new InvalidOperationException("The item has no schema."));
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _H2Editors._GetFolderAsync(schema, CatalogKind.Table, context.CancellationToken));
		return await _TableEditor._CreateAsync(schema, folder, context);
	}
}
