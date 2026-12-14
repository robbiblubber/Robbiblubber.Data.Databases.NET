namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Grant Wizard…" of PostgreSQL schemas, which opens <see cref="_GrantWizardEditor"/>.</summary>
/// <remarks>It is available for user schemas and for their folders of tables, views, materialized views, foreign tables,
///          sequences, functions, trigger functions and procedures; from a folder, the objects of the folder are selected.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _GrantWizardCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Content kinds of the folders the command is available for.</summary>
	private static readonly CatalogKind[] _Kinds = [CatalogKind.Table, CatalogKind.View, CatalogKind.MaterializedView, PostgreSqlKinds.ForeignTable, CatalogKind.Sequence,
													CatalogKind.Function, PostgreSqlKinds.TriggerFunction, CatalogKind.Procedure];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _GrantWizardCommand(): base("grantwizard", CatalogCommandKind.PRIVILEGES, "postgresql:command.grantwizard", "&Grant Wizard…", 15)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema and the selected kind of an item.</summary>
	/// <param name="item">Item: a schema or one of its folders.</param>
	/// <returns>Returns the schema and the content kind of the folder (NULL for the schema itself); NULL if the command is not
	///          available for the item.</returns>
	internal static (PostgreSqlSchemaItem Schema, CatalogKind? Kind)? _GetTarget(ICatalogItem item)
	{
		if(item is PostgreSqlSchemaItem) { return (_PostgreSqlEditors._IsUserSchema(item) ? ((PostgreSqlSchemaItem) item, null) : null); }
		if((item is CatalogFolder folder) && _Kinds.Contains(folder.ContentKind) && (_PostgreSqlEditors._GetSchema(item, folder.ContentKind) is PostgreSqlSchemaItem schema))
		{
			return (schema, folder.ContentKind);
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		if(_GetTarget(context.Item) is not { } target) { return CatalogCommandResult.None; }

		PostgreSqlGrantWizard wizard = await PostgreSqlGrantWizard.LoadAsync(context.Item.Catalog, target.Schema.Name, context.CancellationToken);
		using _GrantWizardEditor editor = new(context.Item.Catalog, wizard, target.Kind);
		return CatalogObjectDialog.Show(editor, context);
	}
}
