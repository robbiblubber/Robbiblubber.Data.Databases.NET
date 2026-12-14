namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Virtual Table… for SQLite databases: a full-text search table (FTS5) or an
///          R*Tree index.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _NewVirtualTableCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.virtualtable"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "sqlite:command.new.virtualtable".LookUp("&Virtual Table…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 11; }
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

		using _VirtualTableEditor editor = new(database, folder, tables);
		return CatalogObjectDialog.Show(editor, context);
	}
}
