namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Properties…" of the databases in the folder "Databases", which opens
///          <see cref="_DatabaseEditor"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _DatabasePropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _DatabasePropertiesCommand(): base("properties.database", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Also for <c>template0</c>, which is shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is PostgreSqlServerDatabaseItem);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlServerDatabaseItem database = ((context.Item as PostgreSqlServerDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		return _DatabaseEditor._EditAsync(database, context);
	}
}
