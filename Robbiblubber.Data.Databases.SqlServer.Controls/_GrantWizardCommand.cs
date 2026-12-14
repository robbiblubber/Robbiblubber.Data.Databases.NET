namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Grant Wizard… of SQL Server schemas and their folders of tables, views,
///          procedures, functions, sequences and synonyms.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _GrantWizardCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Content kinds of the folders the wizard can be opened from.</summary>
	private static readonly CatalogKind[] _Kinds = [CatalogKind.Table, CatalogKind.View, CatalogKind.Procedure, CatalogKind.Function, CatalogKind.Sequence, CatalogKind.Synonym];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _GrantWizardCommand(): base("grantwizard", CatalogCommandKind.PRIVILEGES, "sqlserver:command.grantwizard", "&Grant Wizard…", 15)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the wizard and the kind of the objects that are selected.</summary>
	/// <param name="item">Item: a schema of a user, or one of its folders.</param>
	/// <returns>Returns the schema and the kind (NULL for none), NULL if the wizard is not available.</returns>
	internal static (SqlServerSchemaItem Schema, CatalogKind? Kind)? _GetTarget(ICatalogItem item)
	{
		if(item is SqlServerSchemaItem) { return (_IsUserSchema(item) ? ((SqlServerSchemaItem) item, null) : null); }
		if((item is CatalogFolder folder) && _Kinds.Contains(folder.ContentKind) && (_SqlServerEditors._GetSchema(item, folder.ContentKind) is SqlServerSchemaItem schema))
		{
			return (schema, folder.ContentKind);
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the schemas of users and their folders of tables, views, procedures, functions, sequences and
	///          synonyms.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		if(_GetTarget(context.Item) is not { } target) { return CatalogCommandResult.None; }

		SqlServerGrantWizard wizard = await SqlServerGrantWizard.LoadAsync(context.Item.Catalog, _SqlServerEditors._Database(target.Schema.Database), target.Schema.Name,
																		   context.CancellationToken);
		using _GrantWizardEditor editor = new(context.Item.Catalog, wizard, target.Kind);
		return CatalogObjectDialog.Show(editor, context);
	}
}
