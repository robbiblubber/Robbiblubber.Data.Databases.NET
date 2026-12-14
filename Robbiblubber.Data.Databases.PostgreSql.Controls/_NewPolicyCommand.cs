namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Policy… for PostgreSQL tables: a row level security policy.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewPolicyCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewPolicyCommand(): base("new.policy", CatalogCommandKind.NEW, "postgresql:command.new.policy", "P&olicy…", 61)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a table can have policies.</summary>
	/// <param name="table">Table, NULL for none.</param>
	/// <returns>Returns TRUE for tables and partitioned tables outside the system schemas.</returns>
	internal static bool _IsPolicyTable(PostgreSqlTableItem? table)
	{
		return ((table is not null) && (table.RelationKind is "r" or "p") && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables and partitioned tables outside the system schemas, and their "Policies" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlTableItem or CatalogFolder) && _IsPolicyTable(_PostgreSqlEditors._GetTable(item, PostgreSqlKinds.Policy)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_PostgreSqlEditors._GetTable(context.Item, PostgreSqlKinds.Policy) ?? throw new InvalidOperationException("The item has no table."));
		return _PolicyEditor._CreateAsync(table, context);
	}
}
