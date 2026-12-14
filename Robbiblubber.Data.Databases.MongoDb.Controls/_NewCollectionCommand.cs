namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Collection… for MongoDB databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _NewCollectionCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewCollectionCommand(): base("new.collection", CatalogCommandKind.NEW, "mongodb:command.new.collection", "&Collection…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user databases and their folders "Collections" and "Time Series".</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_MongoDbEditors._GetUserDatabase(item, MongoDbKinds.Collection, MongoDbKinds.TimeSeries) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem target = (_MongoDbEditors._GetUserDatabase(context.Item, MongoDbKinds.Collection, MongoDbKinds.TimeSeries) ?? throw new InvalidOperationException("The item has no database."));
		return _CollectionEditor._CreateAsync(target, context);
	}
}
