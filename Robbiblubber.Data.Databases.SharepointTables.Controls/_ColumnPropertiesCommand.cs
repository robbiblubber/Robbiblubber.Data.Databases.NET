namespace Robbiblubber.Data.Databases.SharepointTables.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for columns of SharePoint lists.</summary>
/// <remarks>The command shows the list editor (<see cref="_ListEditor"/>) with the column selected.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SharepointProviderDescriptor.KEY)]
internal sealed class _ColumnPropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.column"; }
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
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for columns of lists that are no system lists, except <c>ID</c> and system columns.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SharepointColumnItem c) && (!c.Column.IsKey) && (!c.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (!c.ListItem.List.IsSystem) &&
				(!c.ListItem.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SharepointColumnItem column = ((context.Item as SharepointColumnItem) ?? throw new InvalidOperationException("The item is no column."));
		return _ListEditor._EditAsync(column.ListItem, column.Name, false, context);
	}
}
