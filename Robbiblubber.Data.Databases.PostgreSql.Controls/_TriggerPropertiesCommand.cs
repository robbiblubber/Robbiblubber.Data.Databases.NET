namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of triggers for PostgreSQL triggers.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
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
	/// <remarks>Available for triggers of tables, partitioned tables, foreign tables and views outside the system schemas; constraint triggers and triggers that partitions get from the partitioned table are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlObjectItem trigger) && (trigger.Kind == CatalogKind.Trigger) && _NewTriggerCommand._IsTriggerTable(_PostgreSqlEditors._GetOwner(trigger)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlObjectItem trigger = ((context.Item as PostgreSqlObjectItem) ?? throw new InvalidOperationException("The item is no trigger."));
		return _TriggerEditor._EditAsync(trigger, context);
	}
}
