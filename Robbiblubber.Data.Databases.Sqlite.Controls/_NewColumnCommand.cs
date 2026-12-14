namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Column… for SQLite tables: the table properties with a new column.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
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
		get { return "sqlite:command.new.column".LookUp("&Column…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 20; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for user tables and their "Columns" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		if(item is not (SqliteTableItem or CatalogFolder)) { return false; }
		return _SqliteObjects._IsUserTable(_SqliteObjects._GetTable(item, CatalogKind.Column));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteTableItem table = (_SqliteObjects._GetTable(context.Item, CatalogKind.Column) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, null, true, context);
	}
}
