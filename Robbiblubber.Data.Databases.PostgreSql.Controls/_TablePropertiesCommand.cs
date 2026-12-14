namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for PostgreSQL tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _TablePropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.table"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.PROPERTIES; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.properties".LookUp("Properties…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for tables, partitioned tables and foreign tables outside the system schemas; partitioned tables, partitions, tables with inherited columns and foreign tables are shown read-only. Views and materialized views have none.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlTableItem table) && _PostgreSqlEditors._IsTable(table));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = ((context.Item as PostgreSqlTableItem) ?? throw new InvalidOperationException("The item is no table."));
		return _TableEditor._EditAsync(table, context);
	}
}
