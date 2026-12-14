namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Function… for H2 schemas: an alias for a Java method or Java source.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewFunctionCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewFunctionCommand(): base("new.function", CatalogCommandKind.NEW, "h2:command.new.function", "&Function…", 30)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for schemas that are no system schemas and their "Functions" and "Procedures" folders.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((_H2Editors._GetSchema(item, CatalogKind.Function) ?? _H2Editors._GetSchema(item, CatalogKind.Procedure)) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2SchemaItem schema = (_H2Editors._GetSchema(context.Item, CatalogKind.Function) ?? _H2Editors._GetSchema(context.Item, CatalogKind.Procedure)
							   ?? throw new InvalidOperationException("The item has no schema."));
		return _RoutineEditor._CreateAsync(schema, context);
	}
}
