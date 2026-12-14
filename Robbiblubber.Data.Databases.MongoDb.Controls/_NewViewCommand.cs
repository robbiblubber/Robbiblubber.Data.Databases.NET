namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › View… for MongoDB databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _NewViewCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewViewCommand(): base("new.view", CatalogCommandKind.NEW, "mongodb:command.new.view", "&View…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user databases and their folder "Views".</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_MongoDbEditors._GetUserDatabase(item, MongoDbKinds.View) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem target = (_MongoDbEditors._GetUserDatabase(context.Item, MongoDbKinds.View) ?? throw new InvalidOperationException("The item has no database."));
		return _ViewEditor._CreateAsync(target, context);
	}
}
