namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Server Role… of the SQL Server server and its folder of server roles.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewServerRoleCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewServerRoleCommand(): base("new.serverrole", CatalogCommandKind.NEW, "sqlserver:command.new.serverrole", "Server &Role…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the server and the folder of the server roles.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqlServerServerItem) || (item is CatalogFolder f && (f.ContentKind == SqlServerKinds.ServerRole)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		return _RoleEditor._CreateServerRoleAsync(context.Item, context);
	}
}
