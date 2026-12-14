namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of SQL Server schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _SchemaPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SchemaPropertiesCommand(): base("properties.schema", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the schemas of databases that can be accessed; the schemas of SQL Server are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is SqlServerSchemaItem { Database.IsAccessible: true });
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerSchemaItem item = ((context.Item as SqlServerSchemaItem) ?? throw new InvalidOperationException("The item is no schema."));
		return _SchemaEditor._EditAsync(item, context);
	}
}
