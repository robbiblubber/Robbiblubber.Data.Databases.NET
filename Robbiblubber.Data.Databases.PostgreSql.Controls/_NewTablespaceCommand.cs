namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Tablespace of the PostgreSQL catalog: it opens the tablespace editor.</summary>
/// <remarks>The command is available for the folder "Tablespaces" and the tablespaces in it.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewTablespaceCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTablespaceCommand(): base("new.tablespace", CatalogCommandKind.NEW, "postgresql:command.new.tablespace", "Table&space…", 96)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._GetServerDatabase(item, PostgreSqlKinds.Tablespace) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		return _TablespaceEditor._CreateAsync(context.Item.Catalog, context);
	}
}
