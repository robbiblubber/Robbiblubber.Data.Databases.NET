namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › View… for SQLite databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _NewViewCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.view"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "sqlite:command.new.view".LookUp("&View…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 15; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases and their "Views" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqliteDatabaseItem) || ((item is CatalogFolder f) && (f.ContentKind == CatalogKind.View) && (f.Parent is SqliteDatabaseItem)));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteDatabaseItem database = ((context.Item as SqliteDatabaseItem) ?? (context.Item.Parent as SqliteDatabaseItem) ?? throw new InvalidOperationException("The item has no database."));
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _SqliteObjects._GetFolderAsync(database, CatalogKind.View, context.CancellationToken));
		IReadOnlyList<ICatalogItem> views = ((folder is null) ? [] : await folder.GetChildrenAsync(context.CancellationToken));

		using _ViewEditor editor = new(database, folder, views.Select(m => m.Name), null, [], context);
		return CatalogObjectDialog.Show(editor, context, 1);
	}
}
