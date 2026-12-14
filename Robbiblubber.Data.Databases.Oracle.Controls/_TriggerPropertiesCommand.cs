namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of Oracle triggers.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _TriggerPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _TriggerPropertiesCommand(): base("properties.trigger", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for triggers of user schemas; compound triggers and triggers on schemas and databases are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleObjectItem) && _OracleEditors._IsUserObject(item, CatalogKind.Trigger));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleObjectItem item = ((context.Item as OracleObjectItem) ?? throw new InvalidOperationException("The item is no trigger."));
		return _TriggerEditor._EditAsync(item, context);
	}
}
