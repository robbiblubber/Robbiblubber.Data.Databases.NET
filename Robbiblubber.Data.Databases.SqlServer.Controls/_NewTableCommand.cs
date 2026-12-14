namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Table… for SQL Server schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewTableCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTableCommand(): base("new.table", CatalogCommandKind.NEW, "sqlserver:command.new.table", "Ta&ble…", 5)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for schemas of users and their "Tables" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_SqlServerEditors._GetSchema(item, CatalogKind.Table) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		SqlServerSchemaItem schema = (_SqlServerEditors._GetSchema(context.Item, CatalogKind.Table) ?? throw new InvalidOperationException("The item has no schema."));
		return _TableEditor._CreateAsync(schema, context);
	}
}
