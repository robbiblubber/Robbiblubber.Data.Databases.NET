namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of indexes for PostgreSQL indexes.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _IndexPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _IndexPropertiesCommand(): base("properties.index", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for indexes of tables, partitioned tables and materialized views outside the system schemas; indexes of constraints and of partitions are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlObjectItem index) && (index.Kind == CatalogKind.Index) && _NewIndexCommand._IsIndexTable(_PostgreSqlEditors._GetOwner(index)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlObjectItem index = ((context.Item as PostgreSqlObjectItem) ?? throw new InvalidOperationException("The item is no index."));
		return _IndexEditor._EditAsync(index, context);
	}
}
