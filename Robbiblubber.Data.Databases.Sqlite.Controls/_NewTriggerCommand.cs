namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Trigger… for SQLite tables and views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _NewTriggerCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.trigger"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "sqlite:command.new.trigger".LookUp("&Trigger…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 40; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for tables and views and their "Triggers" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		if(item is not (SqliteTableItem or CatalogFolder)) { return false; }
		return _SqliteObjects._IsUserObject(_SqliteObjects._GetTable(item, CatalogKind.Trigger));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteTableItem table = (_SqliteObjects._GetTable(context.Item, CatalogKind.Trigger) ?? throw new InvalidOperationException("The item has no table."));
		string[] columns = await _SqliteObjects._GetColumnNamesAsync(table, context.CancellationToken);
		CatalogFolder? folder = await _SqliteObjects._GetFolderAsync(table, CatalogKind.Trigger, context.CancellationToken);
		IReadOnlyList<ICatalogItem> triggers = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _TriggerEditor editor = new(table, columns, folder, triggers.Select(m => m.Name), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}
}
