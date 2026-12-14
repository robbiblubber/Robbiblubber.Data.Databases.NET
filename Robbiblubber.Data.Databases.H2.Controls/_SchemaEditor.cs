namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 schemas (New › Schema…, Properties… of a schema).</summary>
/// <remarks>The owner is set when the schema is created; H2 cannot change it later.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SchemaEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Item that holds the schema, NULL if unknown.</summary>
	private readonly ICatalogItem? _Parent;

	/// <summary>Definition of the schema in the database, NULL for a new schema.</summary>
	private H2SchemaDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2SchemaDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Owner.</summary>
	private readonly TextBox _TextOwner = new();

	/// <summary>Note about the owner.</summary>
	private readonly Label _LabelOwner = _H2Editors._CreateNote(string.Empty);

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _H2Editors._CreateCommentBox(72);

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="parent">Item that holds the schema, NULL if unknown.</param>
	/// <param name="usedNames">Names of the schemas; a new schema gets another name.</param>
	/// <param name="original">Definition of the existing schema, NULL for a new schema.</param>
	internal _SchemaEditor(ICatalog catalog, ICatalogItem? parent, IEnumerable<string> usedNames, H2SchemaDefinition? original)
	{
		_Catalog = catalog;
		_Parent = parent;
		_Original = original;

		Title = ((original is null) ? "h2:schema.title.new".LookUp("New Schema") : "h2:schema.title.properties".LookUp("Schema Properties: $name", ("name", original.Name)));

		_PageGeneral = new("h2:schema.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:schema.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:schema.owner".LookUp("&Owner:"), _TextOwner);
		_PageGeneral.AddField(string.Empty, _LabelOwner);
		_PageGeneral.AddField("h2:schema.comment".LookUp("&Comment:"), _TextComment);
		if(original?.ReadOnlyReason is string reason) { _PageGeneral.AddFooter(_H2Editors._CreateFooter(reason)); }

		Pages = [_PageGeneral];

		_Fill(original ?? new H2SchemaDefinition(_H2Editors._GetNewName("NEW_SCHEMA", usedNames)));
		_TextName.ReadOnly = _TextComment.ReadOnly = IsReadOnly;

		_TextName.TextChanged += _Input_Changed;
		_TextOwner.TextChanged += _Input_Changed;
		_TextComment.TextChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new schema.</summary>
	/// <param name="server">Server item that holds the schemas.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(H2ServerItem server, CatalogCommandContext context)
	{
		IReadOnlyList<string> names = (await server.GetChildrenAsync(context.CancellationToken)).Select(m => m.Name).ToList();

		using _SchemaEditor editor = new(server.Catalog, server, names, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a schema.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the schema no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(H2SchemaItem schema, CatalogCommandContext context)
	{
		H2SchemaDefinition original = (await H2SchemaDefinition.LoadAsync(schema.Catalog, schema.Name, context.CancellationToken)
									   ?? throw new InvalidOperationException("h2:schema.missing".LookUp("The schema $name no longer exists.", ("name", schema.Name))));

		using _SchemaEditor editor = new(schema.Catalog, schema.Parent, [], original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(H2SchemaDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextOwner.Text = (definition.Owner ?? string.Empty);
			_TextOwner.ReadOnly = (_Original is not null);
			_LabelOwner.Text = ((_Original is null) ? "h2:schema.ownerhint".LookUp("Leave it empty for the current user. The owner cannot be changed later.")
													: "h2:schema.ownerfixed".LookUp("H2 cannot change the owner of a schema."));
			_TextComment.Text = _H2Editors._ShowComment(definition.Comment);
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private H2SchemaDefinition _GetDefinition()
	{
		H2SchemaDefinition rval = (_Original?.Clone() ?? new H2SchemaDefinition(string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Owner = _H2Editors._NullIfEmpty(_TextOwner.Text.Trim());
		rval.Comment = _H2Editors._GetComment(_TextComment);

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


	/// <summary>Gets the owner field, for tests.</summary>
	internal TextBox _OwnerBox
	{
		get { return _TextOwner; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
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
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _GetDefinition().GetError(_Original); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return (IsReadOnly ? [] : _GetDefinition().GetStatements(_Original));
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		H2SchemaDefinition definition = _GetDefinition();
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2SchemaDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Parent, CatalogKind.Schema, _Original?.Name);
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
