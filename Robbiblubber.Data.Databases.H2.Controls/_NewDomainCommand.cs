namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Domain… for H2 schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewDomainCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewDomainCommand(): base("new.domain", CatalogCommandKind.NEW, "h2:command.new.domain", "&Domain…", 42)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for schemas that are no system schemas and their "Types" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_H2Editors._GetSchema(item, CatalogKind.UserDefinedType) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2SchemaItem schema = (_H2Editors._GetSchema(context.Item, CatalogKind.UserDefinedType) ?? throw new InvalidOperationException("The item has no schema."));
		return _DomainEditor._CreateAsync(schema, context);
	}
}
