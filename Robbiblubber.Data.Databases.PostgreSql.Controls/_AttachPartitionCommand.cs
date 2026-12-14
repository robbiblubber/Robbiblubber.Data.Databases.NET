namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Partition from Existing Table… for PostgreSQL partitioned tables, which opens
///          <see cref="_AttachPartitionEditor"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _AttachPartitionCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.attachpartition"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "postgresql:command.new.attachpartition".LookUp("Partition from &Existing Table…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 7; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for partitioned tables and their "Partitions" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_NewPartitionCommand._GetPartitionedTable(item) is not null);
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_NewPartitionCommand._GetPartitionedTable(context.Item) ?? throw new InvalidOperationException("The item is no partitioned table."));
		return _AttachPartitionEditor._EditAsync(table, context);
	}
}
