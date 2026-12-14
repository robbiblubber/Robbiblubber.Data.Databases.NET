namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 functions and procedures, which H2 calls aliases (New › Function…,
///          Properties… of a function or procedure).</summary>
/// <remarks><para>Pages: "General" (name, schema, Java method, deterministic, comment) and "Source". An alias calls a static
///          Java method or has Java source that H2 compiles. Changes other than the comment drop the alias and create it again;
///          whether it is a function or a procedure follows from the return type of the method.</para>
///          <para>Aggregates are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RoutineEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Folder that holds the routine, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the routine in the database, NULL for a new routine.</summary>
	private H2RoutineDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2RoutineDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Source" page.</summary>
	private readonly CatalogEditorPage _PageSource;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Java method.</summary>
	private readonly TextBox _TextMethod = new();

	/// <summary>"Deterministic" check box.</summary>
	private readonly CheckBox _CheckDeterministic = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _H2Editors._CreateCommentBox();

	/// <summary>Java source.</summary>
	private readonly TextBox _TextSource = new() { Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, AcceptsReturn = true, AcceptsTab = true,
												   Font = new Font(FontFamily.GenericMonospace, 9F) };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="folder">Folder that holds the routine, NULL if unknown.</param>
	/// <param name="usedNames">Names of the functions and procedures of the schema; a new routine gets another name.</param>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	internal _RoutineEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, H2RoutineDefinition? original)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "h2:routine.title.new".LookUp("New Function")
				 : original.IsProcedure ? "h2:routine.title.procedure".LookUp("Procedure Properties: $name", ("name", original.Name))
				 : "h2:routine.title.function".LookUp("Function Properties: $name", ("name", original.Name)));

		_PageGeneral = new("h2:routine.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:routine.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:routine.schema".LookUp("Schema:"), _TextSchema);
		_PageGeneral.AddField("h2:routine.method".LookUp("Java &method:"), _TextMethod);
		_PageGeneral.AddField(string.Empty, _H2Editors._CreateNote("h2:routine.methodhint".LookUp("Static method with its class, for example java.lang.Math.cbrt. Leave it empty to enter Java source.")));
		_CheckDeterministic.Text = "h2:routine.deterministic".LookUp("&Deterministic: the same arguments always give the same result");
		_PageGeneral.AddField(string.Empty, _CheckDeterministic);
		_PageGeneral.AddField("h2:routine.comment".LookUp("C&omment:"), _TextComment);
		string footer = ((original?.ReadOnlyReason is string reason) ? reason
						 : "h2:routine.recreatehint".LookUp("The class must be on the class path of the Java host, for example in a jar in its drivers folder. Changes other than the comment drop the alias and create it again."));
		_PageGeneral.AddFooter(_H2Editors._CreateFooter(footer));

		_PageSource = new("h2:routine.page.source".LookUp("Source"));
		_PageSource.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									   Text = "h2:routine.sourcehint".LookUp("Java source of a static method, if the alias has no Java method; H2 compiles it when the alias is created.") });
		_PageSource.AddFill(_TextSource);

		Pages = [_PageGeneral, _PageSource];

		_Fill(original ?? new H2RoutineDefinition(schema, _H2Editors._GetNewName("NEW_FUNCTION", usedNames)));
		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextMethod.ReadOnly = _TextComment.ReadOnly = _TextSource.ReadOnly = true;
			_CheckDeterministic.Enabled = false;
		}

		foreach(TextBox i in new[] { _TextName, _TextMethod, _TextComment, _TextSource }) { i.TextChanged += _Input_Changed; }
		_CheckDeterministic.CheckedChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new function.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(H2SchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _H2Editors._GetFolderAsync(schema, CatalogKind.Function, context.CancellationToken);
		List<string> names = [.. await _H2Editors._GetNamesAsync(folder, context.CancellationToken),
							  .. await _H2Editors._GetNamesAsync(await _H2Editors._GetFolderAsync(schema, CatalogKind.Procedure, context.CancellationToken), context.CancellationToken)];

		using _RoutineEditor editor = new(schema.Catalog, schema.Name, folder, names, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a function or procedure.</summary>
	/// <param name="routine">Function or procedure.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the routine no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(H2ObjectItem routine, CatalogCommandContext context)
	{
		H2RoutineDefinition original = (await H2RoutineDefinition.LoadAsync(routine.Catalog, routine.SchemaName, routine.Name, context.CancellationToken)
										?? throw new InvalidOperationException("h2:routine.missing".LookUp("The routine $name no longer exists.", ("name", routine.QualifiedName))));

		using _RoutineEditor editor = new(routine.Catalog, routine.SchemaName, (routine.Parent as CatalogFolder), [], original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(H2RoutineDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			_TextMethod.Text = (definition.JavaMethod ?? string.Empty);
			_CheckDeterministic.Checked = definition.IsDeterministic;
			_TextComment.Text = _H2Editors._ShowComment(definition.Comment);
			_TextSource.Text = (definition.Source?.ReplaceLineEndings("\r\n") ?? string.Empty);
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private H2RoutineDefinition _GetDefinition()
	{
		H2RoutineDefinition rval = (_Original?.Clone() ?? new H2RoutineDefinition(_Schema, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.JavaMethod = _H2Editors._NullIfEmpty(_TextMethod.Text.Trim());
		rval.Source = _H2Editors._NullIfEmpty(_TextSource.Text.Trim().ReplaceLineEndings("\n"));
		rval.IsDeterministic = _CheckDeterministic.Checked;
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


	/// <summary>Gets the Java method field, for tests.</summary>
	internal TextBox _MethodBox
	{
		get { return _TextMethod; }
	}


	/// <summary>Gets the "Deterministic" check box, for tests.</summary>
	internal CheckBox _DeterministicBox
	{
		get { return _CheckDeterministic; }
	}


	/// <summary>Gets the source field, for tests.</summary>
	internal TextBox _SourceBox
	{
		get { return _TextSource; }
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
		H2RoutineDefinition definition = _GetDefinition();
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2RoutineDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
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
	/// <remarks>New aliases are looked for in the "Functions" folder; H2 lists aliases without return value under "Procedures".</remarks>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, ((_Original?.IsProcedure == true) ? CatalogKind.Procedure : CatalogKind.Function), _Original?.Name);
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
