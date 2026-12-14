namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Export… for SQLite databases, their "Tables" and "Views" folders, tables and views.</summary>
/// <remarks>The window shows all tables and views of the database; the item of the command is checked: all objects for a database,
///          the objects of a folder, or one table or view.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _ExportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the command is not available for the item.</returns>
	private static SqliteDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		return item switch
		{
			SqliteDatabaseItem d => d,
			CatalogFolder f when (((f.ContentKind == CatalogKind.Table) || (f.ContentKind == CatalogKind.View)) && (f.Parent is SqliteDatabaseItem d)) => d,
			SqliteTableItem t when ((!t.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (t.TableType is "table" or "view" or "virtual")) => t.Database,
			_ => null
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "export"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.EXPORT; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.export".LookUp("Export…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases, their "Tables" and "Views" folders and for tables and views that are no system tables.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		SqliteDatabaseSettings settings = await database.GetSettingsAsync(context.CancellationToken);
		CatalogFolder? tables = await _SqliteObjects._GetFolderAsync(database, CatalogKind.Table, context.CancellationToken);
		CatalogFolder? views = await _SqliteObjects._GetFolderAsync(database, CatalogKind.View, context.CancellationToken);

		ICatalogItem? selected = context.Item switch
		{
			SqliteDatabaseItem => null,
			CatalogFolder f => ((f.ContentKind == CatalogKind.Table) ? tables : views),
			_ => context.Item
		};

		using _ExportEditor editor = new(database, settings.File, tables, await _SqliteObjects._GetUserObjectsAsync(tables, context.CancellationToken), views,
										 await _SqliteObjects._GetUserObjectsAsync(views, context.CancellationToken), selected, context);
		return CatalogTaskDialog.Show(editor, context);
	}
}
