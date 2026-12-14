namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Partition… for PostgreSQL partitioned tables: the table editor with a new
///          partition, which has the columns of the partitioned table.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewPartitionCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the partitioned table of an item.</summary>
	/// <param name="item">Item: a partitioned table or its folder "Partitions".</param>
	/// <returns>Returns the partitioned table, NULL if the item is none of them or a system table.</returns>
	internal static PostgreSqlTableItem? _GetPartitionedTable(ICatalogItem item)
	{
		PostgreSqlTableItem? rval = item switch
		{
			PostgreSqlTableItem t => t,
			CatalogFolder f when (f.ContentKind == CatalogKind.Table) => (f.Parent as PostgreSqlTableItem),
			_ => null
		};
		return ((_PostgreSqlEditors._IsTable(rval) && (rval!.RelationKind == "p")) ? rval : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.partition"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "postgresql:command.new.partition".LookUp("&Partition…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 6; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for partitioned tables and their "Partitions" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_GetPartitionedTable(item) is not null);
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_GetPartitionedTable(context.Item) ?? throw new InvalidOperationException("The item is no partitioned table."));
		return _TableEditor._CreatePartitionAsync(table, context);
	}
}
