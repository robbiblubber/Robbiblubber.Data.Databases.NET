namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Login… of the SQL Server server and its folder of logins.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewLoginCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewLoginCommand(): base("new.login", CatalogCommandKind.NEW, "sqlserver:command.new.login", "&Login…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the server and the folder of the logins.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqlServerServerItem) || (item is CatalogFolder f && (f.ContentKind == SqlServerKinds.Login)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		return _LoginEditor._CreateAsync(context.Item, context);
	}
}
