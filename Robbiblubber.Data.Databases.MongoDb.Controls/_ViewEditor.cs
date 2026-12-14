namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of MongoDB views (New › View… and Properties… of a view).</summary>
/// <remarks><para>The page "General" has the name and the source; the page "Pipeline" has the aggregation pipeline; the page
///          "Collation" has the collation.</para>
///          <para>A change of the source or the pipeline is written with <c>collMod</c>; a renamed view or a changed collation
///          is dropped and created again. See <see cref="MongoDbViewDefinition"/>.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ViewEditor: _DefinitionEditor<MongoDbViewDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition that a new view starts from: it holds the collections and views of the database.</summary>
	private readonly MongoDbViewDefinition _Template;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Source.</summary>
	private readonly ComboBox _ComboSource;

	/// <summary>Pipeline.</summary>
	private readonly SqlEditor _Pipeline;

	/// <summary>Collation.</summary>
	private readonly SqlEditor _Collation;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the MongoDB connection.</param>
	/// <param name="folder">Folder that holds the view, NULL if unknown.</param>
	/// <param name="template">Definition of the existing view, or for a new view a definition without name that holds the
	///                        collections and views of the database.</param>
	/// <param name="isNew">Determines if the view is new.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the editors.</param>
	internal _ViewEditor(ICatalog catalog, CatalogFolder? folder, MongoDbViewDefinition template, bool isNew, CatalogCommandContext? context):
						 base(catalog, template.Database, folder, MongoDbKinds.View, (isNew ? null : template))
	{
		_Template = template;
		_ComboSource = _MongoDbEditors._CreateCombo(template.Sources, true);
		_Pipeline = _MongoDbEditors._CreateShellEditor(context);
		_Collation = _MongoDbEditors._CreateShellEditor(context);
		Title = (isNew ? "mongodb:view.title.new".LookUp("New View")
					   : "mongodb:view.title.properties".LookUp("View Properties: $name", ("name", template.Name)));

		CatalogEditorPage general = new("mongodb:editor.page.general".LookUp("General"));
		general.AddField("mongodb:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("mongodb:editor.database".LookUp("Database:"), _TextDatabase);
		general.AddField("mongodb:view.source".LookUp("&Source:"), _ComboSource);
		_MongoDbEditors._AddHint(general, "mongodb:view.sourcehint".LookUp("Collection or view that the pipeline reads."));
		_MongoDbEditors._AddFooter(general, template.ReadOnlyReason ??
											(isNew ? null : "mongodb:view.alterhint".LookUp("Source and pipeline are changed in place. A renamed view or a changed collation is dropped and created again.")));

		CatalogEditorPage pipeline = new("mongodb:view.page.pipeline".LookUp("Pipeline"));
		pipeline.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(520, 0),
													Text = "mongodb:view.pipelinehint".LookUp("Aggregation pipeline, for example [{ $match: { age: { $gte: 18 } } }, { $project: { name: 1 } }].") });
		pipeline.AddFill(_Pipeline);

		CatalogEditorPage collation = new("mongodb:view.page.collation".LookUp("Collation"));
		collation.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(520, 0),
													  Text = "mongodb:view.collationhint".LookUp("Collation document, for example { locale: \"de\", strength: 2 }; empty for the binary comparison.") });
		collation.AddFill(_Collation);
		Pages = [general, pipeline, collation];

		if(isNew)
		{
			MongoDbViewDefinition definition = template.Clone();
			definition.Name = _MongoDbEditors._GetNewName("newView", template.Sources);
			definition.Source = (template.Sources.FirstOrDefault() ?? string.Empty);
			definition.Pipeline = "[]";
			_Show(definition);
		}
		else { _Show(template); }

		if(IsReadOnly)
		{
			_TextName.ReadOnly = _Pipeline.ReadOnly = _Collation.ReadOnly = true;
			_ComboSource.Enabled = false;
		}

		_Watch(_TextName, _ComboSource, _Pipeline, _Collation);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new view.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MongoDbDatabaseItem database, CatalogCommandContext context)
	{
		MongoDbViewDefinition template = (await MongoDbViewDefinition.LoadAsync(database.Catalog, database.Name, null, context.CancellationToken))!;
		CatalogFolder? folder = await _MongoDbEditors._GetFolderAsync(database, MongoDbKinds.View, context.CancellationToken);

		using _ViewEditor editor = new(database.Catalog, folder, template, true, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a view.</summary>
	/// <param name="view">View.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the view no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MongoDbCollectionItem view, CatalogCommandContext context)
	{
		MongoDbViewDefinition original = (await MongoDbViewDefinition.LoadAsync(view.Catalog, view.Database, view.Name, context.CancellationToken) ??
										  throw new InvalidOperationException("mongodb:editor.missing".LookUp("The object $name no longer exists.", ("name", view.QualifiedName))));

		using _ViewEditor editor = new(view.Catalog, (view.Parent as CatalogFolder), original, false, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the pipeline editor, for tests.</summary>
	internal SqlEditor _PipelineBox
	{
		get { return _Pipeline; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(MongoDbViewDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextDatabase.Text = definition.Database;
		_ComboSource.Text = definition.Source;
		_Pipeline.Text = definition.Pipeline.ReplaceLineEndings(Environment.NewLine);
		_Collation.Text = (definition.Collation ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
	}


	/// <inheritdoc/>
	protected override MongoDbViewDefinition _GetDefinition(out string? error)
	{
		error = null;
		MongoDbViewDefinition rval = (_Original ?? _Template).Clone();
		rval.Name = _TextName.Text.Trim();
		rval.Source = _ComboSource.Text.Trim();
		rval.Pipeline = _Pipeline.Text.ReplaceLineEndings("\n").Trim();
		rval.Collation = _MongoDbEditors._NullIfEmpty(_Collation.Text.ReplaceLineEndings("\n"));

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(MongoDbViewDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(MongoDbViewDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override async Task<MongoDbViewDefinition?> _LoadAsync(MongoDbViewDefinition definition, CancellationToken cancellationToken)
	{
		return await MongoDbViewDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(MongoDbViewDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(MongoDbViewDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
