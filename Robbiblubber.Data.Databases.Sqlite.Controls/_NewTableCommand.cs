namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Table… for SQLite databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _NewTableCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.table"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "sqlite:command.new.table".LookUp("&Table…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases and their "Tables" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqliteDatabaseItem) || ((item is CatalogFolder f) && (f.ContentKind == CatalogKind.Table) && (f.Parent is SqliteDatabaseItem)));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteDatabaseItem database = ((context.Item as SqliteDatabaseItem) ?? (context.Item.Parent as SqliteDatabaseItem) ?? throw new InvalidOperationException("The item has no database."));
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _SqliteObjects._GetFolderAsync(database, CatalogKind.Table, context.CancellationToken));
		IReadOnlyList<ICatalogItem> tables = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _TableEditor editor = new(database, folder, tables.Select(m => m.Name), null, [], context: context);
		return CatalogObjectDialog.Show(editor, context);
	}
}
