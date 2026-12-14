namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Restore… for SQLite databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _RestoreCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "restore"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.RESTORE; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.restore".LookUp("Restore…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (item is SqliteDatabaseItem);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteDatabaseItem database = ((context.Item as SqliteDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		SqliteDatabaseSettings settings = await database.GetSettingsAsync(context.CancellationToken);

		using _BackupEditor editor = new(database, settings.File, true);
		return CatalogTaskDialog.Show(editor, context);
	}
}
