namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Column… for PostgreSQL tables: the table properties with a new column.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewColumnCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.column"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "postgresql:command.new.column".LookUp("&Column…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 20; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for tables, partitioned tables and their "Columns" folder; partitions and foreign tables have none.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		PostgreSqlTableItem? table = _PostgreSqlEditors._GetTable(item, CatalogKind.Column);
		return ((item is PostgreSqlTableItem or CatalogFolder) && _PostgreSqlEditors._IsEditableTable(table) && (table!.PartitionedTable is null));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_PostgreSqlEditors._GetTable(context.Item, CatalogKind.Column) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, context, newColumn: true);
	}
}
