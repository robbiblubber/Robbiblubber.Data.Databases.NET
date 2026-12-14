namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › User… on the folder "Users" and on its roles, which opens
///          <see cref="_RoleEditor"/> for a new user (a role that can log in).</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewUserCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewUserCommand(): base("new.user", CatalogCommandKind.NEW, "postgresql:command.new.user", "&User…", 89)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._GetServerDatabase(item, CatalogKind.User) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlDatabaseItem database = (_PostgreSqlEditors._GetServerDatabase(context.Item, CatalogKind.User) ?? throw new InvalidOperationException("The item has no database."));
		return _RoleEditor._CreateAsync(database, true, context);
	}
}
