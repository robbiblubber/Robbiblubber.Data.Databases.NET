namespace Robbiblubber.Data.Databases.SharepointTables.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › List… for SharePoint sites.</summary>
/// <remarks>The command shows the list editor (<see cref="_ListEditor"/>).</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SharepointProviderDescriptor.KEY)]
internal sealed class _NewListCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.list"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "sharepoint:command.new.list".LookUp("&List…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for sites and their folder "Lists".</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SharepointSiteItem) || ((item is CatalogFolder f) && (f.ContentKind == CatalogKind.Table) && (!f.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (f.Parent is SharepointSiteItem)));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SharepointSiteItem site = ((context.Item as SharepointSiteItem) ?? (context.Item.Parent as SharepointSiteItem) ?? throw new InvalidOperationException("The item has no site."));
		return _ListEditor._NewAsync(site, context);
	}
}
