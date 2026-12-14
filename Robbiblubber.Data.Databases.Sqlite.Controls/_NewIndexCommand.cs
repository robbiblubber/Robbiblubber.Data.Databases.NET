namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Index… for SQLite tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _NewIndexCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.index"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "sqlite:command.new.index".LookUp("&Index…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 30; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for tables and their "Indexes" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		if(item is not (SqliteTableItem or CatalogFolder)) { return false; }

		SqliteTableItem? table = _SqliteObjects._GetTable(item, CatalogKind.Index);
		return (_SqliteObjects._IsUserObject(table) && (table!.Kind == CatalogKind.Table));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteTableItem table = (_SqliteObjects._GetTable(context.Item, CatalogKind.Index) ?? throw new InvalidOperationException("The item has no table."));
		string[] columns = await _SqliteObjects._GetColumnNamesAsync(table, context.CancellationToken);
		CatalogFolder? folder = await _SqliteObjects._GetFolderAsync(table, CatalogKind.Index, context.CancellationToken);
		IReadOnlyList<ICatalogItem> indexes = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _IndexEditor editor = new(table, columns, folder, indexes.Select(m => m.Name), null, false, context);
		return CatalogObjectDialog.Show(editor, context);
	}
}
