namespace Robbiblubber.Data.Databases.SharepointTables.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for SharePoint lists.</summary>
/// <remarks>The command shows the list editor (<see cref="_ListEditor"/>).</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SharepointProviderDescriptor.KEY)]
internal sealed class _ListPropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.list"; }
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
	/// <remarks>Available for lists and libraries that are no system lists.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SharepointListItem l) && (!l.List.IsSystem) && (!l.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SharepointListItem list = ((context.Item as SharepointListItem) ?? throw new InvalidOperationException("The item is no list."));
		return _ListEditor._EditAsync(list, null, false, context);
	}
}
