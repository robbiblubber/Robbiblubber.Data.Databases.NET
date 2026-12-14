namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Index… for MongoDB collections.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _NewIndexCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewIndexCommand(): base("new.index", CatalogCommandKind.NEW, "mongodb:command.new.index", "&Index…", 30)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for collections of user databases and their folder "Indexes".</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((_MongoDbEditors._GetCollection(item) is MongoDbCollectionItem c) && _MongoDbEditors._IsUserObject(c));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbCollectionItem target = (_MongoDbEditors._GetCollection(context.Item) ?? throw new InvalidOperationException("The item has no collection."));
		return _IndexEditor._CreateAsync(target, context);
	}
}
