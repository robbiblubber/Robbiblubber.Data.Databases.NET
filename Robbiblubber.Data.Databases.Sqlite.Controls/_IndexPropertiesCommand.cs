namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for SQLite indexes.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _IndexPropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.index"; }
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
		get { return 30; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for indexes; indexes that SQLite has created for constraints are only shown.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (item is SqliteIndexItem);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteIndexItem index = (context.Item as SqliteIndexItem ?? throw new InvalidOperationException("The item is no index."));
		string sql = (await index.GetDefinitionAsync(context.CancellationToken) ?? throw new InvalidOperationException("The index has no definition."));
		SqliteIndexDefinition original = SqliteIndexDefinition.Parse(sql, _SqliteObjects._GetSchema(index.Table));
		string[] columns = await _SqliteObjects._GetColumnNamesAsync(index.Table, context.CancellationToken);
		CatalogFolder? folder = (index.Parent as CatalogFolder);

		using _IndexEditor editor = new(index.Table, columns, folder, [], original, (index.Origin != "c"), context);
		return CatalogObjectDialog.Show(editor, context);
	}
}
