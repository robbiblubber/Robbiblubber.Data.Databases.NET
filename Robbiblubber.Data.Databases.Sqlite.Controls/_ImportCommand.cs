namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Import… for SQLite databases and their "Tables" folder.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _ImportCommand: ICatalogCommand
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
			CatalogFolder f when ((f.ContentKind == CatalogKind.Table) && (f.Parent is SqliteDatabaseItem d)) => d,
			_ => null
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "import"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.IMPORT; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.import".LookUp("Import…"); }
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
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		SqliteDatabaseSettings settings = await database.GetSettingsAsync(context.CancellationToken);

		using _ImportEditor editor = new(database, settings.File);
		return CatalogTaskDialog.Show(editor, context);
	}
}
