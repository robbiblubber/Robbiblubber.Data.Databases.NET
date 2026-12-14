namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for SQLite columns: the table properties with the column selected.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _ColumnPropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.column"; }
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
		get { return 20; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for columns of user tables.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqliteColumnItem column) && _SqliteObjects._IsUserTable(column.Table));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteColumnItem column = ((context.Item as SqliteColumnItem) ?? throw new InvalidOperationException("The item is no column."));
		return _TableEditor._EditAsync(column.Table, column.Name, false, context);
	}
}
