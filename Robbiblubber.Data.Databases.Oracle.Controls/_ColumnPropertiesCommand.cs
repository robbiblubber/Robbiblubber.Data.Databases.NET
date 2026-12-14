namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… for the columns of Oracle tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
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
	/// <remarks>Available for the columns of tables of user schemas; the editor shows the column on the page Columns.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleColumnItem column) && _OracleEditors._IsUserObject(column.Table, CatalogKind.Table));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleColumnItem item = ((context.Item as OracleColumnItem) ?? throw new InvalidOperationException("The item is no column."));
		return _TableEditor._EditAsync(item.Table, context, column: item.Name);
	}
}
