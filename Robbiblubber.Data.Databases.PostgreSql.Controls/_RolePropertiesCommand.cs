namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Properties…" of PostgreSQL roles, which opens <see cref="_RoleEditor"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _RolePropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _RolePropertiesCommand(): base("properties.role", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Also for predefined roles, which are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is PostgreSqlRoleItem);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlRoleItem role = ((context.Item as PostgreSqlRoleItem) ?? throw new InvalidOperationException("The item is no role."));
		return _RoleEditor._EditAsync(role, context);
	}
}
