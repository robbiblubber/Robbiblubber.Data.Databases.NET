namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 sequences (New › Sequence…, Properties… of a sequence).</summary>
/// <remarks>H2 cannot rename a sequence or change its data type: both are fixed for existing sequences.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SequenceEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Data types offered.</summary>
	private static readonly string[] _Types = [H2SequenceDefinition.BIGINT, "INTEGER", "SMALLINT", "TINYINT"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Folder that holds the sequence, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the sequence in the database, NULL for a new sequence.</summary>
	private H2SequenceDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2SequenceDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Data type.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Data type of an existing sequence, which cannot be changed.</summary>
	private readonly TextBox _TextType = new() { ReadOnly = true };

	/// <summary>Increment.</summary>
	private readonly TextBox _TextIncrement = new();

	/// <summary>Minimum.</summary>
	private readonly TextBox _TextMin = new();

	/// <summary>Maximum.</summary>
	private readonly TextBox _TextMax = new();

	/// <summary>Start value.</summary>
	private readonly TextBox _TextStart = new();

	/// <summary>Cache.</summary>
	private readonly TextBox _TextCache = new();

	/// <summary>"Cycle" check box.</summary>
	private readonly CheckBox _CheckCycle = new() { AutoSize = true };

	/// <summary>Next value of an existing sequence.</summary>
	private readonly TextBox _TextNext = new() { ReadOnly = true };

	/// <summary>Value the sequence restarts with.</summary>
	private readonly TextBox _TextRestart = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _H2Editors._CreateCommentBox();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="folder">Folder that holds the sequence, NULL if unknown.</param>
	/// <param name="usedNames">Names of the sequences of the schema; a new sequence gets another name.</param>
	/// <param name="original">Definition of the existing sequence, NULL for a new sequence.</param>
	internal _SequenceEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, H2SequenceDefinition? original)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "h2:sequence.title.new".LookUp("New Sequence")
									: "h2:sequence.title.properties".LookUp("Sequence Properties: $name", ("name", original.Name)));

		_PageGeneral = new("h2:sequence.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:sequence.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:sequence.schema".LookUp("Schema:"), _TextSchema);
		_ComboType.Items.AddRange(_Types);
		_PageGeneral.AddField("h2:sequence.type".LookUp("&Data type:"), _ComboType);
		if(original is not null)
		{
			_PageGeneral.AddField(string.Empty, _H2Editors._CreateNote("h2:sequence.fixedhint".LookUp("H2 cannot rename a sequence or change its data type.")));
		}
		_PageGeneral.AddField("h2:sequence.increment".LookUp("&Increment:"), _TextIncrement);
		_PageGeneral.AddField("h2:sequence.minimum".LookUp("Minim&um:"), _TextMin);
		_PageGeneral.AddField("h2:sequence.maximum".LookUp("Ma&ximum:"), _TextMax);
		_PageGeneral.AddField("h2:sequence.start".LookUp("&Start:"), _TextStart);
		_PageGeneral.AddField("h2:sequence.cache".LookUp("&Cache:"), _TextCache);
		_PageGeneral.AddField(string.Empty, _H2Editors._CreateNote("h2:sequence.limitshint".LookUp("Empty fields use the defaults of H2.")));
		_CheckCycle.Text = "h2:sequence.cycle".LookUp("C&ycle at the limits");
		_PageGeneral.AddField(string.Empty, _CheckCycle);
		if(original is not null)
		{
			_PageGeneral.AddField("h2:sequence.nextvalue".LookUp("Next value:"), _TextNext);
			_PageGeneral.AddField("h2:sequence.restart".LookUp("&Restart with:"), _TextRestart);
		}
		_PageGeneral.AddField("h2:sequence.comment".LookUp("C&omment:"), _TextComment);

		Pages = [_PageGeneral];

		_Fill(original ?? new H2SequenceDefinition(schema, _H2Editors._GetNewName("NEW_SEQUENCE", usedNames)));
		_TextName.ReadOnly = (original is not null);
		if(original is not null) { _H2Editors._Lock(_ComboType, _TextType, original.DataType); }

		foreach(TextBox i in new[] { _TextName, _TextIncrement, _TextMin, _TextMax, _TextStart, _TextCache, _TextRestart, _TextComment }) { i.TextChanged += _Input_Changed; }
		_CheckCycle.CheckedChanged += _Input_Changed;
		_ComboType.SelectedIndexChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new sequence.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(H2SchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _H2Editors._GetFolderAsync(schema, CatalogKind.Sequence, context.CancellationToken));

		using _SequenceEditor editor = new(schema.Catalog, schema.Name, folder, await _H2Editors._GetNamesAsync(folder, context.CancellationToken), null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a sequence.</summary>
	/// <param name="sequence">Sequence.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the sequence no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(H2ObjectItem sequence, CatalogCommandContext context)
	{
		H2SequenceDefinition original = (await H2SequenceDefinition.LoadAsync(sequence.Catalog, sequence.SchemaName, sequence.Name, context.CancellationToken)
										 ?? throw new InvalidOperationException("h2:sequence.missing".LookUp("The sequence $name no longer exists.", ("name", sequence.QualifiedName))));

		using _SequenceEditor editor = new(sequence.Catalog, sequence.SchemaName, (sequence.Parent as CatalogFolder), [], original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats a number.</summary>
	/// <param name="value">Value, NULL for none.</param>
	/// <returns>Returns the text, empty for none.</returns>
	private static string _Format(long? value)
	{
		return (value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
	}


	/// <summary>Reads a number from a field.</summary>
	/// <param name="box">Field.</param>
	/// <param name="label">Label of the field.</param>
	/// <param name="value">Returns the value, NULL if the field is empty or invalid.</param>
	/// <returns>Returns the error text, NULL if the field is empty or holds a whole number.</returns>
	private static string? _Parse(TextBox box, string label, out long? value)
	{
		string text = box.Text.Trim();
		value = null;
		if(text.Length == 0) { return null; }
		if(long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n)) { value = n; return null; }

		return "h2:sequence.error.number".LookUp("$field is no whole number.", ("field", label.Replace("&", string.Empty).TrimEnd(':')));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(H2SequenceDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			string type = (_Types.FirstOrDefault(m => string.Equals(m, definition.DataType, StringComparison.OrdinalIgnoreCase)) ?? definition.DataType);
			if(!_ComboType.Items.Contains(type)) { _ComboType.Items.Add(type); }
			_ComboType.SelectedItem = type;
			_TextIncrement.Text = _Format(definition.Increment);
			_TextMin.Text = _Format(definition.MinValue);
			_TextMax.Text = _Format(definition.MaxValue);
			_TextStart.Text = _Format(definition.Start);
			_TextCache.Text = _Format(definition.Cache);
			_CheckCycle.Checked = definition.Cycle;
			_TextNext.Text = _Format(definition.NextValue);
			_TextRestart.Text = string.Empty;
			_TextComment.Text = _H2Editors._ShowComment(definition.Comment);
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition the controls show.</summary>
	/// <param name="error">Returns the error text if a number is invalid, otherwise NULL.</param>
	/// <returns>Returns the definition.</returns>
	private H2SequenceDefinition _GetDefinition(out string? error)
	{
		H2SequenceDefinition rval = (_Original?.Clone() ?? new H2SequenceDefinition(_Schema, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.DataType = (Convert.ToString(_ComboType.SelectedItem, CultureInfo.InvariantCulture) ?? H2SequenceDefinition.BIGINT);
		rval.Cycle = _CheckCycle.Checked;
		rval.Comment = _H2Editors._GetComment(_TextComment);

		string?[] errors = [_Parse(_TextIncrement, "h2:sequence.increment".LookUp("&Increment:"), out long? increment),
							_Parse(_TextMin, "h2:sequence.minimum".LookUp("Minim&um:"), out long? minimum),
							_Parse(_TextMax, "h2:sequence.maximum".LookUp("Ma&ximum:"), out long? maximum),
							_Parse(_TextStart, "h2:sequence.start".LookUp("&Start:"), out long? first),
							_Parse(_TextCache, "h2:sequence.cache".LookUp("&Cache:"), out long? cache),
							_Parse(_TextRestart, "h2:sequence.restart".LookUp("&Restart with:"), out long? restart)];
		error = errors.FirstOrDefault(m => m is not null);

		rval.Increment = (increment ?? 1);
		rval.MinValue = minimum;
		rval.MaxValue = maximum;
		rval.Start = first;
		rval.Cache = cache;
		rval.Restart = restart;

		return rval;
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the data type box, for tests.</summary>
	internal ComboBox _TypeBox
	{
		get { return _ComboType; }
	}


	/// <summary>Gets the increment field, for tests.</summary>
	internal TextBox _IncrementBox
	{
		get { return _TextIncrement; }
	}


	/// <summary>Gets the minimum field, for tests.</summary>
	internal TextBox _MinBox
	{
		get { return _TextMin; }
	}


	/// <summary>Gets the maximum field, for tests.</summary>
	internal TextBox _MaxBox
	{
		get { return _TextMax; }
	}


	/// <summary>Gets the start field, for tests.</summary>
	internal TextBox _StartBox
	{
		get { return _TextStart; }
	}


	/// <summary>Gets the cache field, for tests.</summary>
	internal TextBox _CacheBox
	{
		get { return _TextCache; }
	}


	/// <summary>Gets the "Cycle" check box, for tests.</summary>
	internal CheckBox _CycleBox
	{
		get { return _CheckCycle; }
	}


	/// <summary>Gets the field of the next value, for tests.</summary>
	internal TextBox _NextValueBox
	{
		get { return _TextNext; }
	}


	/// <summary>Gets the restart field, for tests.</summary>
	internal TextBox _RestartBox
	{
		get { return _TextRestart; }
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
		get
		{
			H2SequenceDefinition definition = _GetDefinition(out string? error);
			return (error ?? definition.GetError(_Original));
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		H2SequenceDefinition definition = _GetDefinition(out string? error);
		return ((error is not null) ? [] : definition.GetStatements(_Original));
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		H2SequenceDefinition definition = _GetDefinition(out _);
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2SequenceDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition(out _));
		_Loaded = null;
		_Fill(_Original);
		_TextName.ReadOnly = true;
		_H2Editors._Lock(_ComboType, _TextType, _Original.DataType);
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.Sequence, _Original?.Name);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
		_ComboType.Dispose();
		_TextType.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		_OnInputChanged();
	}
}
