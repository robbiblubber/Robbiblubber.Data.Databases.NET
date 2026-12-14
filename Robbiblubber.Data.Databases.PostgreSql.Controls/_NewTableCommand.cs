namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Table… for PostgreSQL schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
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
		get { return "postgresql:command.new.table".LookUp("Ta&ble…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 5; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for schemas that are no system schemas and their "Tables" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._IsUserSchema(item) || ((item is CatalogFolder f) && (f.ContentKind == CatalogKind.Table) && _PostgreSqlEditors._IsUserSchema(f.Parent)));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlSchemaItem schema = ((context.Item as PostgreSqlSchemaItem) ?? (context.Item.Parent as PostgreSqlSchemaItem) ?? throw new InvalidOperationException("The item has no schema."));
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? (await schema.GetChildrenAsync(context.CancellationToken)).OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == CatalogKind.Table));
		return await _TableEditor._CreateAsync(schema, folder, context);
	}
}
