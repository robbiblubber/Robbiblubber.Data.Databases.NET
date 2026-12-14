namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Set as Default Schema…" of the schemas, which opens
///          <see cref="_SetDefaultSchemaEditor"/>.</summary>
/// <remarks>The connection gets a search path that starts with the schema, in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also in the saved connection.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _SetDefaultSchemaCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SetDefaultSchemaCommand(): base("setdefaultschema", CatalogCommandKind.CONNECTION, "postgresql:command.setdefaultschema", "Set as &Default Schema…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the schemas except for the current schema, the system schemas and the temporary schema, if the
	///          provider can set the schema (<see cref="PostgreSqlCapabilities.CHANGE_SCHEMA"/>).</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlSchemaItem schema) && (!schema.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (!schema.Flags.HasFlag(CatalogItemFlag.CURRENT)) &&
				(!schema.Name.StartsWith("pg_temp_", StringComparison.Ordinal)) && DbCapabilities.Supports(item, PostgreSqlCapabilities.CHANGE_SCHEMA));
	}


	/// <inheritdoc/>
	/// <remarks>The editor proposes the search path of the connection with the schema in front of it
	///          (<see cref="PostgreSqlProvider.GetSearchPathForSchema"/>).</remarks>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlSchemaItem schema = ((context.Item as PostgreSqlSchemaItem) ?? throw new InvalidOperationException("The item is no schema."));
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) schema.Catalog;
		string path = await catalog.GetSearchPathAsync(context.CancellationToken);
		string? current = await catalog.GetCurrentSchemaAsync(context.CancellationToken);

		using _SetDefaultSchemaEditor editor = new(schema, context, PostgreSqlProvider.GetSearchPathForSchema(schema.Name, path, current));
		return CatalogTaskDialog.Show(editor, context);
	}
}
