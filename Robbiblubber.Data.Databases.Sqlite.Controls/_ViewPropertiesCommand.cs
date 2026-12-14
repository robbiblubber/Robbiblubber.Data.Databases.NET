namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for SQLite views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _ViewPropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.view"; }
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
		get { return 15; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for views that are no system objects.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqliteTableItem view) && _SqliteObjects._IsUserObject(view) && (view.Kind == CatalogKind.View));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteTableItem view = ((context.Item as SqliteTableItem) ?? throw new InvalidOperationException("The item is no view."));
		SqliteViewDefinition original = await view.GetViewDefinitionAsync(context.CancellationToken);
		IReadOnlyList<string> triggers = await view.GetDependentStatementsAsync(context.CancellationToken);

		using _ViewEditor editor = new(view.Database, (view.Parent as CatalogFolder), [], original, triggers, context);
		return CatalogObjectDialog.Show(editor, context);
	}
}
