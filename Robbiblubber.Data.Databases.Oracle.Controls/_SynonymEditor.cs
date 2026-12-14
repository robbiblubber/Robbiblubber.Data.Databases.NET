namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle synonyms, private and public (New › Synonym… and Properties… of a
///          synonym).</summary>
/// <remarks>One page with the name, the schema (<c>PUBLIC</c> for public synonyms), and the target: schema, name and database
///          link. A changed target replaces the synonym; a new name creates the synonym under that name and drops the old
///          one.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SynonymEditor: _DefinitionEditor<OracleSynonymDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Schema.</summary>
	private readonly string _Schema;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Schema of the target.</summary>
	private readonly SqlTextField _TextTargetOwner;

	/// <summary>Name of the target.</summary>
	private readonly SqlTextField _TextTarget;

	/// <summary>Database link of the target.</summary>
	private readonly TextBox _TextLink = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="schema">Schema; <c>PUBLIC</c> for a public synonym.</param>
	/// <param name="folder">Folder that holds the synonym, NULL if unknown.</param>
	/// <param name="usedNames">Names of the synonyms of the folder; a new synonym gets another name.</param>
	/// <param name="original">Definition of the existing synonym, NULL for a new synonym.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion of the target.</param>
	internal _SynonymEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, OracleSynonymDefinition? original,
							CatalogCommandContext? context = null): base(catalog, folder, CatalogKind.Synonym, original)
	{
		_Schema = schema;
		_TextTargetOwner = _OracleEditors._CreateSqlField(context, () => SqlCompletionPrefix.TABLE);
		_TextTarget = _OracleEditors._CreateSqlField(context, () => (SqlCompletionPrefix.TABLE + ((_TextTargetOwner.Text.Trim().Length == 0) ? string.Empty : (_TextTargetOwner.Text.Trim() + "."))));
		Title = ((original is null) ? "oracle:synonym.title.new".LookUp("New Synonym")
									: "oracle:synonym.title.properties".LookUp("Synonym Properties: $name", ("name", original.Name)));

		CatalogEditorPage page = new("oracle:editor.page.general".LookUp("General"));
		page.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		page.AddField("oracle:editor.schema".LookUp("Schema:"), _TextSchema);
		page.AddField("oracle:synonym.targetowner".LookUp("&Target schema:"), _TextTargetOwner);
		page.AddField("oracle:synonym.target".LookUp("Target &object:"), _TextTarget);
		page.AddField("oracle:synonym.link".LookUp("Database &link:"), _TextLink);
		_OracleEditors._AddHint(page, "oracle:synonym.hint".LookUp("An empty target schema stands for the schema of the synonym; an empty database link for a local target."));
		Pages = [page];

		_Show(original ?? new OracleSynonymDefinition(schema, _OracleEditors._GetNewName("NEW_SYNONYM", usedNames)));
		_Watch(_TextName, _TextTargetOwner, _TextTarget, _TextLink);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new synonym.</summary>
	/// <param name="schema">Schema; the schema of the public synonyms for a public synonym.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, CatalogKind.Synonym, context.CancellationToken);

		using _SynonymEditor editor = new(schema.Catalog, schema.Name, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a synonym.</summary>
	/// <param name="synonym">Synonym.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the synonym no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleSynonymItem synonym, CatalogCommandContext context)
	{
		OracleSynonymDefinition original = (await OracleSynonymDefinition.LoadAsync(synonym.Catalog, synonym.Schema.Name, synonym.Name, context.CancellationToken) ??
											throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", synonym.QualifiedName))));

		using _SynonymEditor editor = new(synonym.Catalog, synonym.Schema.Name, (synonym.Parent as CatalogFolder), [], original, context);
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


	/// <summary>Gets the field of the target schema, for tests.</summary>
	internal TextBoxBase _TargetOwnerBox
	{
		get { return _TextTargetOwner; }
	}


	/// <summary>Gets the field of the target, for tests.</summary>
	internal TextBoxBase _TargetBox
	{
		get { return _TextTarget; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleSynonymDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_TextSchema.Text = definition.Owner;
		_TextTargetOwner.Text = ((definition.TargetOwner is null) ? string.Empty : _OracleEditors._GetTypedName(definition.TargetOwner));
		_TextTarget.Text = ((definition.TargetName.Length == 0) ? string.Empty : _OracleEditors._GetTypedName(definition.TargetName));
		_TextLink.Text = (definition.Link ?? string.Empty);
	}


	/// <inheritdoc/>
	protected override OracleSynonymDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleSynonymDefinition rval = (_Original?.Clone() ?? new OracleSynonymDefinition(_Schema, string.Empty));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.TargetOwner = _OracleEditors._NullIfEmpty(_OracleEditors._GetStoredName(_TextTargetOwner.Text));
		rval.TargetName = _OracleEditors._GetStoredName(_TextTarget.Text);
		rval.Link = _OracleEditors._NullIfEmpty(_TextLink.Text.Trim());

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleSynonymDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleSynonymDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleSynonymDefinition?> _LoadAsync(OracleSynonymDefinition definition, CancellationToken cancellationToken)
	{
		return OracleSynonymDefinition.LoadAsync(_Catalog, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleSynonymDefinition definition)
	{
		return definition.Name;
	}
}
