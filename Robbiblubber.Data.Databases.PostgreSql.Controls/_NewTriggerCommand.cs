namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Trigger… for PostgreSQL tables and views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewTriggerCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTriggerCommand(): base("new.trigger", CatalogCommandKind.NEW, "postgresql:command.new.trigger", "&Trigger…", 31)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a table can have triggers created by the editor.</summary>
	/// <param name="table">Table, NULL for none.</param>
	/// <returns>Returns TRUE for tables, partitioned tables, foreign tables and views outside the system schemas.</returns>
	internal static bool _IsTriggerTable(PostgreSqlTableItem? table)
	{
		return ((table is not null) && (table.RelationKind is "r" or "p" or "f" or "v") && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables, partitioned tables, foreign tables and views outside the system schemas, and their "Triggers" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlTableItem or CatalogFolder) && _IsTriggerTable(_PostgreSqlEditors._GetTable(item, CatalogKind.Trigger)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_PostgreSqlEditors._GetTable(context.Item, CatalogKind.Trigger) ?? throw new InvalidOperationException("The item has no table."));
		return _TriggerEditor._CreateAsync(table, context);
	}
}
