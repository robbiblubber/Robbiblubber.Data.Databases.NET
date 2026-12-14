namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Trigger… for Oracle tables and views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _NewTriggerCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTriggerCommand(): base("new.trigger", CatalogCommandKind.NEW, "oracle:command.new.trigger", "&Trigger…", 31)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables and views of user schemas and their "Triggers" folder; triggers on views fire INSTEAD OF the statement.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_OracleEditors._GetTable(item, CatalogKind.Trigger, CatalogKind.Table, CatalogKind.View) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleTableItem target = (_OracleEditors._GetTable(context.Item, CatalogKind.Trigger, CatalogKind.Table, CatalogKind.View) ?? throw new InvalidOperationException("The item has no table."));
		return _TriggerEditor._CreateAsync(target, context);
	}
}
