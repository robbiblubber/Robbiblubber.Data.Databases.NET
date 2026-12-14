namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Role… for MongoDB databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _NewRoleCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewRoleCommand(): base("new.role", CatalogCommandKind.NEW, "mongodb:command.new.role", "&Role…", 91)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases other than <c>local</c> and their folder "Roles".</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_MongoDbEditors._GetSecurityDatabase(item, CatalogKind.Role) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem target = (_MongoDbEditors._GetSecurityDatabase(context.Item, CatalogKind.Role) ?? throw new InvalidOperationException("The item has no database."));
		return _RoleEditor._CreateAsync(target, context);
	}
}
