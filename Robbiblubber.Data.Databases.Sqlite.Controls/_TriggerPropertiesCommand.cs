namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for SQLite triggers.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _TriggerPropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.trigger"; }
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
		get { return 40; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for triggers.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (item is SqliteTriggerItem);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteTriggerItem trigger = (context.Item as SqliteTriggerItem ?? throw new InvalidOperationException("The item is no trigger."));
		string sql = (await trigger.GetDefinitionAsync(context.CancellationToken) ?? throw new InvalidOperationException("The trigger has no definition."));
		SqliteTriggerDefinition original = SqliteTriggerDefinition.Parse(sql, trigger.Table.Database.Name);
		string[] columns = await _SqliteObjects._GetColumnNamesAsync(trigger.Table, context.CancellationToken);

		using _TriggerEditor editor = new(trigger.Table, columns, (trigger.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}
}
