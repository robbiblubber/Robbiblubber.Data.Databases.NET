namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Trigger… for H2 tables and views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewTriggerCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTriggerCommand(): base("new.trigger", CatalogCommandKind.NEW, "h2:command.new.trigger", "&Trigger…", 31)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables and views outside the system schemas and their "Triggers" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is H2TableItem or CatalogFolder) && (_H2Editors._GetTable(item, CatalogKind.Trigger) is H2TableItem t) && (!t.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2TableItem table = (_H2Editors._GetTable(context.Item, CatalogKind.Trigger) ?? throw new InvalidOperationException("The item has no table."));
		return _TriggerEditor._CreateAsync(table, context);
	}
}
