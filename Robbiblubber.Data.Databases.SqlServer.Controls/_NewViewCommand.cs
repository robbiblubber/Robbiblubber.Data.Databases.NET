namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › View… for SQL Server schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewViewCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewViewCommand(): base("new.view", CatalogCommandKind.NEW, "sqlserver:command.new.view", "&View…", 6)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Views" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_SqlServerEditors._GetSchema(item, CatalogKind.View) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerSchemaItem target = (_SqlServerEditors._GetSchema(context.Item, CatalogKind.View) ?? throw new InvalidOperationException("The item has no schema."));
		return _ViewEditor._CreateAsync(target, context);
	}
}
