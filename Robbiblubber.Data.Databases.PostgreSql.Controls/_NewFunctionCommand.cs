namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Function… for PostgreSQL schemas, which opens the editor for a new
///          function.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewFunctionCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewFunctionCommand(): base("new.function", CatalogCommandKind.NEW, "postgresql:command.new.function", "&Function…", 30)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Functions" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_PostgreSqlEditors._GetSchema(item, CatalogKind.Function) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlSchemaItem schema = (_PostgreSqlEditors._GetSchema(context.Item, CatalogKind.Function) ?? throw new InvalidOperationException("The item has no schema."));
		return _RoutineEditor._CreateAsync(schema, CatalogKind.Function, context);
	}
}
