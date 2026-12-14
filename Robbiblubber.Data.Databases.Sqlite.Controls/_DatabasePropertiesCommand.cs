namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for SQLite databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _DatabasePropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.database"; }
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
		get { return 5; }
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
		SqliteDatabaseSettings original = await database.GetSettingsAsync(context.CancellationToken);

		using _DatabaseEditor editor = new(database, original);
		return CatalogObjectDialog.Show(editor, context);
	}
}
