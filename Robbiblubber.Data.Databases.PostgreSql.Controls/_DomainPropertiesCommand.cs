namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… for PostgreSQL domains, which opens the domain editor.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _DomainPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _DomainPropertiesCommand(): base("properties.domain", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for domains that are no system objects.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlObjectItem o) && (o.Kind == PostgreSqlKinds.Domain) && (!o.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlObjectItem item = ((context.Item as PostgreSqlObjectItem) ?? throw new InvalidOperationException("The item is no domain."));
		return _DomainEditor._EditAsync(item, context);
	}
}
