namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of MongoDB views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _ViewPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ViewPropertiesCommand(): base("properties.view", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for views of user databases.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is MongoDbCollectionItem c) && c.IsView && _MongoDbEditors._IsUserObject(item));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbCollectionItem item = ((context.Item is MongoDbCollectionItem { IsView: true } v) ? v : throw new InvalidOperationException("The item is no view."));
		return _ViewEditor._EditAsync(item, context);
	}
}
