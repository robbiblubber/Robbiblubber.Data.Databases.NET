namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Default Privileges…" of the PostgreSQL database and of user schemas, which opens
///          <see cref="_DefaultPrivilegesEditor"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _DefaultPrivilegesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _DefaultPrivilegesCommand(): base("defaultprivileges", CatalogCommandKind.PRIVILEGES, "postgresql:command.defaultprivileges", "&Default Privileges…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlDatabaseItem) || _PostgreSqlEditors._IsUserSchema(item));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		return _DefaultPrivilegesEditor._EditAsync(context.Item, context);
	}
}
