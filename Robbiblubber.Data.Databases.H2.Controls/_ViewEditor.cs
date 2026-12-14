namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 views (New › View…, Properties… of a view).</summary>
/// <remarks>Pages: "General" (name, schema, column names, comment) and "Query". Changes of the query or the columns replace the
///          view with CREATE OR REPLACE VIEW.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ViewEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Folder that holds the view, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the view in the database, NULL for a new view.</summary>
	private H2ViewDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2ViewDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Query" page.</summary>
	private readonly CatalogEditorPage _PageQuery;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Column names.</summary>
	private readonly TextBox _TextColumns = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _H2Editors._CreateCommentBox(72);

	/// <summary>Query.</summary>
	private readonly SqlEditor _Query = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="folder">Folder that holds the view, NULL if unknown.</param>
	/// <param name="usedNames">Names of the tables and views of the schema; a new view gets another name.</param>
	/// <param name="original">Definition of the existing view, NULL for a new view.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the query editor.</param>
	internal _ViewEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, H2ViewDefinition? original, CatalogCommandContext? context)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "h2:view.title.new".LookUp("New View") : "h2:view.title.properties".LookUp("View Properties: $name", ("name", original.Name)));

		_PageGeneral = new("h2:view.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:view.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:view.schema".LookUp("Schema:"), _TextSchema);
		_PageGeneral.AddField("h2:view.columns".LookUp("Co&lumns:"), _TextColumns);
		_PageGeneral.AddField(string.Empty, _H2Editors._CreateNote("h2:view.columnshint".LookUp("Column names are optional and separated by commas; without them the view has the column names of its query.")));
		_PageGeneral.AddField("h2:view.comment".LookUp("C&omment:"), _TextComment);
		if(original is not null)
		{
			_PageGeneral.AddFooter(_H2Editors._CreateFooter("h2:view.replacehint".LookUp("Changes of the query or the columns replace the view; views that use it must still fit.")));
		}

		_PageQuery = new("h2:view.page.query".LookUp("Query"));
		_PageQuery.AddFill(_Query);
		context?.Configure(_Query);

		Pages = [_PageGeneral, _PageQuery];

		_Fill(original ?? new H2ViewDefinition(schema, _H2Editors._GetNewName("NEW_VIEW", usedNames)));

		_TextName.TextChanged += _Input_Changed;
		_TextColumns.TextChanged += _Input_Changed;
		_TextComment.TextChanged += _Input_Changed;
		_Query.TextChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new view.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(H2SchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _H2Editors._GetFolderAsync(schema, CatalogKind.View, context.CancellationToken));
		List<string> names = [.. await _H2Editors._GetNamesAsync(folder, context.CancellationToken),
							  .. await _H2Editors._GetNamesAsync(await _H2Editors._GetFolderAsync(schema, CatalogKind.Table, context.CancellationToken), context.CancellationToken)];

		using _ViewEditor editor = new(schema.Catalog, schema.Name, folder, names, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a view.</summary>
	/// <param name="view">View.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the view no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(H2TableItem view, CatalogCommandContext context)
	{
		H2ViewDefinition original = (await H2ViewDefinition.LoadAsync(view.Catalog, view.SchemaName, view.Name, context.CancellationToken)
									 ?? throw new InvalidOperationException("h2:view.missing".LookUp("The view $name no longer exists.", ("name", view.QualifiedName))));

		using _ViewEditor editor = new(view.Catalog, view.SchemaName, (view.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context, 1);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(H2ViewDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			_TextColumns.Text = _H2Editors._JoinNames(definition.Columns);
			_TextComment.Text = _H2Editors._ShowComment(definition.Comment);
			_Query.Text = definition.Query.ReplaceLineEndings("\r\n");
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private H2ViewDefinition _GetDefinition()
	{
		H2ViewDefinition rval = new(_Schema, _TextName.Text.Trim()) { Query = _Query.Text.Trim().ReplaceLineEndings("\n"), Comment = _H2Editors._GetComment(_TextComment) };
		rval.Columns.AddRange(_H2Editors._SplitNames(_TextColumns.Text));

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the field of the column names, for tests.</summary>
	internal TextBox _ColumnsBox
	{
		get { return _TextColumns; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the query editor, for tests.</summary>
	internal SqlEditor _QueryBox
	{
		get { return _Query; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _GetDefinition().GetError(); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _GetDefinition().GetStatements(_Original);
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		H2ViewDefinition definition = _GetDefinition();
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2ViewDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.View, _Original?.Name);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}
}
