namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of the roles of SQL Server databases and of server roles.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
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
	/// <remarks>Available for the roles of databases that can be accessed and for server roles; <c>public</c> is shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is SqlServerObjectItem o) && (((o.Kind == CatalogKind.Role) && (o.Database?.IsAccessible == true)) || (o.Kind == SqlServerKinds.ServerRole));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerObjectItem item = ((context.Item as SqlServerObjectItem) ?? throw new InvalidOperationException("The item is no role."));
		return _RoleEditor._EditAsync(item, context);
	}
}
