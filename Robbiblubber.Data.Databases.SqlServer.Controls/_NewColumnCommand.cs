namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Column… for SQL Server tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewColumnCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewColumnCommand(): base("new.column", CatalogCommandKind.NEW, "sqlserver:command.new.column", "&Column…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables of user schemas that the editor can change, and their "Columns" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return _SqlServerEditors._IsEditableTable(_SqlServerEditors._GetTable(item, CatalogKind.Column, CatalogKind.Table));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		SqlServerTableItem table = (_SqlServerEditors._GetTable(context.Item, CatalogKind.Column, CatalogKind.Table) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, context, newColumn: true);
	}
}
