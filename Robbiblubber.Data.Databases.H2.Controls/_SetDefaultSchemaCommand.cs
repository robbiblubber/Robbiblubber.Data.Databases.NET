namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Set as Default Schema…" of the schemas, which opens
///          <see cref="_SetDefaultSchemaEditor"/>.</summary>
/// <remarks>The connection works with the schema as current schema in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also in the saved connection.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _SetDefaultSchemaCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SetDefaultSchemaCommand(): base("setdefaultschema", CatalogCommandKind.CONNECTION, "h2:command.setdefaultschema", "Set as &Default Schema…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the schemas except for the current schema and <c>INFORMATION_SCHEMA</c>, if H2 is no guest of
	///          another provider.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is H2SchemaItem schema) && (!schema.Flags.HasFlag(CatalogItemFlag.CURRENT)) && (!schema.Flags.HasFlag(CatalogItemFlag.SYSTEM)) &&
				(item.Catalog.Provider is H2Provider { HostProvider: null }));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2SchemaItem schema = ((context.Item as H2SchemaItem) ?? throw new InvalidOperationException("The item is no schema."));
		using _SetDefaultSchemaEditor editor = new(schema, context);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
