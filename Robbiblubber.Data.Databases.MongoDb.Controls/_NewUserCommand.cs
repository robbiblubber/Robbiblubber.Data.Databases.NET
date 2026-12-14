namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › User… for MongoDB databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _NewUserCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewUserCommand(): base("new.user", CatalogCommandKind.NEW, "mongodb:command.new.user", "&User…", 90)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases other than <c>local</c> and their folder "Users".</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_MongoDbEditors._GetSecurityDatabase(item, CatalogKind.User) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem target = (_MongoDbEditors._GetSecurityDatabase(context.Item, CatalogKind.User) ?? throw new InvalidOperationException("The item has no database."));
		return _UserEditor._CreateAsync(target, context);
	}
}
