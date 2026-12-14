namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Index… for PostgreSQL tables and materialized views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewIndexCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewIndexCommand(): base("new.index", CatalogCommandKind.NEW, "postgresql:command.new.index", "&Index…", 30)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a table can have indexes created by the editor.</summary>
	/// <param name="table">Table, NULL for none.</param>
	/// <returns>Returns TRUE for tables, partitioned tables and materialized views outside the system schemas.</returns>
	internal static bool _IsIndexTable(PostgreSqlTableItem? table)
	{
		return ((table is not null) && (table.RelationKind is "r" or "p" or "m") && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables, partitioned tables and materialized views outside the system schemas, and their "Indexes" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlTableItem or CatalogFolder) && _IsIndexTable(_PostgreSqlEditors._GetTable(item, CatalogKind.Index)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_PostgreSqlEditors._GetTable(context.Item, CatalogKind.Index) ?? throw new InvalidOperationException("The item has no table."));
		return _IndexEditor._CreateAsync(table, context);
	}
}
