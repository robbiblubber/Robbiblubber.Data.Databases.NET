namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle views (New › View… and Properties… of a view).</summary>
/// <remarks><para>The page "General" has the name, the schema, FORCE, WITH READ ONLY, WITH CHECK OPTION and the comment; the
///          page "Query" has the query.</para>
///          <para>Changes are written with CREATE OR REPLACE VIEW, so privileges and triggers stay; views of the session user
///          can be renamed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ViewEditor: _DefinitionEditor<OracleViewDefinition>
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

	/// <summary>"Force" check box.</summary>
	private readonly CheckBox _CheckForce = new() { AutoSize = true };

	/// <summary>"Read only" check box.</summary>
	private readonly CheckBox _CheckReadOnly = new() { AutoSize = true };

	/// <summary>"Check option" check box.</summary>
	private readonly CheckBox _CheckOption = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _OracleEditors._CreateComment();

	/// <summary>Query.</summary>
	private readonly SqlEditor _Query;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the view, NULL if unknown.</param>
	/// <param name="usedNames">Names of the views of the folder; a new view gets another name.</param>
	/// <param name="original">Definition of the existing view, NULL for a new view.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the query editor.</param>
	internal _ViewEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, OracleViewDefinition? original, CatalogCommandContext? context):
						 base(catalog, folder, CatalogKind.View, original)
	{
		_Schema = schema;
		_Query = _OracleEditors._CreateSqlEditor(context);
		Title = ((original is null) ? "oracle:view.title.new".LookUp("New View")
									: "oracle:view.title.properties".LookUp("View Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:editor.schema".LookUp("Schema:"), _TextSchema);
		_CheckForce.Text = "oracle:view.force".LookUp("&Create even if tables are missing (FORCE)");
		general.AddField(string.Empty, _CheckForce);
		_CheckReadOnly.Text = "oracle:view.readonly".LookUp("&Read only (WITH READ ONLY)");
		general.AddField(string.Empty, _CheckReadOnly);
		_CheckOption.Text = "oracle:view.checkoption".LookUp("Chec&k inserted and updated rows (WITH CHECK OPTION)");
		general.AddField(string.Empty, _CheckOption);
		general.AddField("oracle:editor.comment".LookUp("C&omment:"), _TextComment);
		if(original is not null)
		{
			_OracleEditors._AddFooter(general, "oracle:view.replacehint".LookUp("Changes replace the view (CREATE OR REPLACE); its privileges and triggers stay."));
		}

		CatalogEditorPage query = new("oracle:view.page.query".LookUp("Query"));
		query.AddFill(_Query);
		Pages = [general, query];

		_Show(original ?? new OracleViewDefinition(schema, _OracleEditors._GetNewName("NEW_VIEW", usedNames)) { Query = "SELECT * FROM DUAL" });
		if(original?.CanRename == false) { _TextName.ReadOnly = true; }

		_Watch(_TextName, _CheckForce, _CheckReadOnly, _CheckOption, _TextComment, _Query);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new view.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, CatalogKind.View, context.CancellationToken);

		using _ViewEditor editor = new(schema.Catalog, schema.Name, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a view.</summary>
	/// <param name="view">View.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the view no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleTableItem view, CatalogCommandContext context)
	{
		OracleViewDefinition original = (await OracleViewDefinition.LoadAsync(view.Catalog, view.Schema.Name, view.Name, context.CancellationToken) ??
										 throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", view.QualifiedName))));

		using _ViewEditor editor = new(view.Catalog, view.Schema.Name, (view.Parent as CatalogFolder), [], original, context);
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


	/// <summary>Gets the "Read only" check box, for tests.</summary>
	internal CheckBox _ReadOnlyBox
	{
		get { return _CheckReadOnly; }
	}


	/// <summary>Gets the "Check option" check box, for tests.</summary>
	internal CheckBox _CheckOptionBox
	{
		get { return _CheckOption; }
	}


	/// <summary>Gets the query editor, for tests.</summary>
	internal SqlEditor _QueryBox
	{
		get { return _Query; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleViewDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_TextSchema.Text = definition.Owner;
		_CheckForce.Checked = definition.Force;
		_CheckReadOnly.Checked = definition.ReadOnly;
		_CheckOption.Checked = definition.CheckOption;
		_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
		_Query.Text = definition.Query.ReplaceLineEndings(Environment.NewLine);
	}


	/// <inheritdoc/>
	protected override OracleViewDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleViewDefinition rval = (_Original?.Clone() ?? new OracleViewDefinition(_Schema, string.Empty));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.Force = _CheckForce.Checked;
		rval.ReadOnly = _CheckReadOnly.Checked;
		rval.CheckOption = _CheckOption.Checked;
		rval.Comment = _OracleEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		rval.Query = _Query.Text.ReplaceLineEndings("\n").Trim();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleViewDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleViewDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleViewDefinition?> _LoadAsync(OracleViewDefinition definition, CancellationToken cancellationToken)
	{
		return OracleViewDefinition.LoadAsync(_Catalog, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleViewDefinition definition)
	{
		return definition.Name;
	}
}
