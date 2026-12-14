namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Role… on the folder "Roles" and on its roles, which opens
///          <see cref="_RoleEditor"/> for a new role that cannot log in.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewRoleCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewRoleCommand(): base("new.role", CatalogCommandKind.NEW, "postgresql:command.new.role", "&Role…", 90)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._GetServerDatabase(item, CatalogKind.Role) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlDatabaseItem database = (_PostgreSqlEditors._GetServerDatabase(context.Item, CatalogKind.Role) ?? throw new InvalidOperationException("The item has no database."));
		return _RoleEditor._CreateAsync(database, false, context);
	}
}
