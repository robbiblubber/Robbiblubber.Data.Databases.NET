namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Set as Default Schema…" of the schemas, which opens
///          <see cref="_SetDefaultSchemaEditor"/>.</summary>
/// <remarks>The connection works with the schema as current schema in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also in the saved connection.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _SetDefaultSchemaCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SetDefaultSchemaCommand(): base("setdefaultschema", CatalogCommandKind.CONNECTION, "oracle:command.setdefaultschema", "Set as &Default Schema…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the schemas except for the current schema and the public synonyms, if the provider can set the
	///          schema (<see cref="OracleCapabilities.CHANGE_SCHEMA"/>). Schemas that Oracle maintains are included, like
	///          <c>master</c> with SQL Server.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleSchemaItem { IsPublic: false } schema) && (!schema.Flags.HasFlag(CatalogItemFlag.CURRENT)) &&
				DbCapabilities.Supports(item, OracleCapabilities.CHANGE_SCHEMA));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleSchemaItem schema = ((context.Item as OracleSchemaItem) ?? throw new InvalidOperationException("The item is no schema."));
		using _SetDefaultSchemaEditor editor = new(schema, context);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
