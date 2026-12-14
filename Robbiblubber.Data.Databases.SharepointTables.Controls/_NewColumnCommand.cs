namespace Robbiblubber.Data.Databases.SharepointTables.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Column… for SharePoint lists.</summary>
/// <remarks>The command shows the list editor (<see cref="_ListEditor"/>) with a new column.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SharepointProviderDescriptor.KEY)]
internal sealed class _NewColumnCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.column"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "sharepoint:command.new.column".LookUp("&Column…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 20; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for lists and libraries that are no system lists, and for their folder "Columns".</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		if((item is CatalogFolder f) && (f.ContentKind == CatalogKind.Column) && (!f.Flags.HasFlag(CatalogItemFlag.SYSTEM))) { item = f.Parent!; }

		return ((item is SharepointListItem l) && (!l.List.IsSystem) && (!l.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SharepointListItem list = ((context.Item as SharepointListItem) ?? (context.Item.Parent as SharepointListItem) ?? throw new InvalidOperationException("The item has no list."));
		return _ListEditor._EditAsync(list, null, true, context);
	}
}
