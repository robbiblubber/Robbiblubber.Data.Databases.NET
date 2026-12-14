namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of the users of SQL Server databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _UserPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _UserPropertiesCommand(): base("properties.user", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the users of databases that can be accessed; the users of SQL Server are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is SqlServerObjectItem { Database.IsAccessible: true } o) && (o.Kind == CatalogKind.User);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerObjectItem item = ((context.Item as SqlServerObjectItem) ?? throw new InvalidOperationException("The item is no user."));
		return _UserEditor._EditAsync(item, context);
	}
}
