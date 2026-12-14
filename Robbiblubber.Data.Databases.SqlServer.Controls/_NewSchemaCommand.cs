namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Schema… for SQL Server databases.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewSchemaCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewSchemaCommand(): base("new.schema", CatalogCommandKind.NEW, "sqlserver:command.new.schema", "Sc&hema…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the databases that can be accessed.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is SqlServerDatabaseItem { IsAccessible: true });
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerDatabaseItem target = ((context.Item as SqlServerDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		return _SchemaEditor._CreateAsync(target, context);
	}
}
