namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of the columns of SQL Server tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _ColumnPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ColumnPropertiesCommand(): base("properties.column", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for columns of tables of user schemas; it opens the table editor on the column.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqlServerColumnItem column) && (column.Table.Kind == CatalogKind.Table) && _SqlServerEditors._IsUserObject(column.Table, CatalogKind.Table));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		SqlServerColumnItem column = ((context.Item as SqlServerColumnItem) ?? throw new InvalidOperationException("The item is no column."));
		return _TableEditor._EditAsync(column.Table, context, column: column.Name);
	}
}
