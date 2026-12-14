namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Domain… for PostgreSQL schemas, which opens the editor for a new
///          domain.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewDomainCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewDomainCommand(): base("new.domain", CatalogCommandKind.NEW, "postgresql:command.new.domain", "&Domain…", 42)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Domains" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._GetSchema(item, PostgreSqlKinds.Domain) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlSchemaItem schema = (_PostgreSqlEditors._GetSchema(context.Item, PostgreSqlKinds.Domain) ?? throw new InvalidOperationException("The item has no schema."));
		return _DomainEditor._CreateAsync(schema, context);
	}
}
