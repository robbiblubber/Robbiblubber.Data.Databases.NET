namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL sequences (New › Sequence… and Properties… of a sequence).</summary>
/// <remarks><para>One page with the name, the data type, the increment, the minimum and maximum, the start value, the cache,
///          CYCLE, the owning column, the last value, the restart value and the comment.</para>
///          <para>An existing sequence is changed with ALTER SEQUENCE. Sequences of identity columns are shown read-only; they are
///          changed with the column.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SequenceEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Data types of sequences.</summary>
	private static readonly string[] _Types = ["smallint", "integer", PostgreSqlSequenceDefinition.BIGINT];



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
	private PostgreSqlSequenceDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlSequenceDefinition? _Loaded = null;

	/// <summary>Page "Privileges", NULL for none.</summary>
	private _PrivilegesPage? _Privileges = null;

	/// <summary>Data type that is selected, so the limits can be adjusted when it changes.</summary>
	private string _Type = PostgreSqlSequenceDefinition.BIGINT;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Data type.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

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

	/// <summary>Owning column.</summary>
	private readonly TextBox _TextOwnedBy = new();

	/// <summary>Last value.</summary>
	private readonly TextBox _TextLast = new() { ReadOnly = true };

	/// <summary>Restart value.</summary>
	private readonly TextBox _TextRestart = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="folder">Folder that holds the sequence, NULL if unknown.</param>
	/// <param name="usedNames">Names of the sequences of the folder; a new sequence gets another name.</param>
	/// <param name="original">Definition of the existing sequence, NULL for a new sequence.</param>
	internal _SequenceEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, PostgreSqlSequenceDefinition? original)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "postgresql:sequence.title.new".LookUp("New Sequence")
									: "postgresql:sequence.title.properties".LookUp("Sequence Properties: $name", ("name", original.Name)));

		_PageGeneral = new("postgresql:sequence.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:sequence.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:sequence.schema".LookUp("Schema:"), _TextSchema);
		_ComboType.Items.AddRange(_Types);
		_PageGeneral.AddField("postgresql:sequence.type".LookUp("&Data type:"), _ComboType);
		_PageGeneral.AddField("postgresql:sequence.increment".LookUp("&Increment:"), _TextIncrement);
		_PageGeneral.AddField("postgresql:sequence.minimum".LookUp("Minim&um:"), _TextMin);
		_PageGeneral.AddField("postgresql:sequence.maximum".LookUp("Ma&ximum:"), _TextMax);
		_PageGeneral.AddField("postgresql:sequence.start".LookUp("&Start:"), _TextStart);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:sequence.limitshint".LookUp("Empty fields use the defaults of PostgreSQL.") });
		_PageGeneral.AddField("postgresql:sequence.cache".LookUp("&Cache:"), _TextCache);
		_CheckCycle.Text = "postgresql:sequence.cycle".LookUp("C&ycle at the limits");
		_PageGeneral.AddField(string.Empty, _CheckCycle);
		_PageGeneral.AddField("postgresql:sequence.ownedby".LookUp("O&wned by:"), _TextOwnedBy);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true,
														 Text = "postgresql:sequence.ownedbyhint".LookUp("Column as schema.table.column; the sequence is dropped with the column. Leave it empty for none.") });
		if(original is not null)
		{
			_PageGeneral.AddField("postgresql:sequence.lastvalue".LookUp("Last value:"), _TextLast);
			_PageGeneral.AddField("postgresql:sequence.restart".LookUp("&Restart with:"), _TextRestart);
		}
		_PageGeneral.AddField("postgresql:sequence.comment".LookUp("C&omment:"), _TextComment);
		if(original?.ReadOnlyReason is string reason) { _PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = reason }); }

		Pages = [_PageGeneral];

		_Fill(original ?? new PostgreSqlSequenceDefinition(schema, _PostgreSqlEditors._GetNewName("new_sequence", usedNames)));
		_SetReadOnly();

		foreach(TextBox i in new[] { _TextName, _TextIncrement, _TextMin, _TextMax, _TextStart, _TextCache, _TextOwnedBy, _TextRestart, _TextComment }) { i.TextChanged += _Input_Changed; }
		_CheckCycle.CheckedChanged += _Input_Changed;
		_ComboType.SelectedIndexChanged += _ComboType_SelectedIndexChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new sequence.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _PostgreSqlEditors._GetFolderAsync(schema, CatalogKind.Sequence, context.CancellationToken));
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, context.CancellationToken);

		using _SequenceEditor editor = new(schema.Catalog, schema.Name, folder, names, null);
		editor._SetPrivileges(await _PrivilegesPage._CreateAsync(schema.Catalog, "SEQUENCE", null, context.CancellationToken));
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a sequence.</summary>
	/// <param name="sequence">Sequence.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the sequence no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlObjectItem sequence, CatalogCommandContext context)
	{
		string schema = (sequence.Schema ?? throw new InvalidOperationException("The sequence has no schema."));
		PostgreSqlSequenceDefinition original = (await PostgreSqlSequenceDefinition.LoadAsync(sequence.Catalog, schema, sequence.Name, context.CancellationToken)
												 ?? throw new InvalidOperationException("postgresql:sequence.missing".LookUp("The sequence $name no longer exists.", ("name", sequence.QualifiedName))));

		using _SequenceEditor editor = new(sequence.Catalog, schema, (sequence.Parent as CatalogFolder), [], original);
		editor._SetPrivileges(await _PrivilegesPage._CreateAsync(sequence.Catalog, "SEQUENCE", sequence, context.CancellationToken));
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a number.</summary>
	/// <param name="value">Number, NULL for none.</param>
	/// <returns>Returns the text, empty for NULL.</returns>
	private static string _Format(long? value)
	{
		return (value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
	}


	/// <summary>Reads a number.</summary>
	/// <param name="box">Field.</param>
	/// <param name="label">Label of the field for the error text, without the access key.</param>
	/// <param name="value">Number, NULL if the field is empty.</param>
	/// <returns>Returns NULL if the number is valid, otherwise the error text.</returns>
	private static string? _Parse(TextBox box, string label, out long? value)
	{
		string text = box.Text.Trim();
		value = null;
		if(text.Length == 0) { return null; }

		if(long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n)) { value = n; return null; }

		return "postgresql:sequence.error.number".LookUp("$field is no whole number.", ("field", label.Replace("&", string.Empty).TrimEnd(':')));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlSequenceDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			_Type = (_Types.FirstOrDefault(m => string.Equals(m, definition.DataType, StringComparison.OrdinalIgnoreCase)) ?? PostgreSqlSequenceDefinition.BIGINT);
			_ComboType.SelectedItem = _Type;
			_TextIncrement.Text = _Format(definition.Increment);
			_TextMin.Text = _Format(definition.MinValue);
			_TextMax.Text = _Format(definition.MaxValue);
			_TextStart.Text = _Format(definition.Start);
			_TextCache.Text = _Format(definition.Cache);
			_CheckCycle.Checked = definition.Cycle;
			_TextOwnedBy.Text = (definition.OwnedBy ?? string.Empty);
			_TextLast.Text = _Format(definition.LastValue);
			_TextRestart.Text = _Format(definition.Restart);
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
		}
		finally { _Filling = false; }
	}


	/// <summary>Makes the controls read-only if the sequence cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		foreach(TextBox i in new[] { _TextName, _TextIncrement, _TextMin, _TextMax, _TextStart, _TextCache, _TextOwnedBy, _TextRestart, _TextComment }) { i.ReadOnly = true; }
		_ComboType.Enabled = _CheckCycle.Enabled = false;
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <param name="error">Error text of a number that cannot be read, NULL if all numbers are valid.</param>
	/// <returns>Returns the definition; numbers that cannot be read are empty.</returns>
	private PostgreSqlSequenceDefinition _GetDefinition(out string? error)
	{
		PostgreSqlSequenceDefinition rval = (_Original?.Clone() ?? new PostgreSqlSequenceDefinition(_Schema, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.DataType = _Type;
		rval.Cycle = _CheckCycle.Checked;
		rval.OwnedBy = _PostgreSqlEditors._NullIfEmpty(_TextOwnedBy.Text.Trim());
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));

		string?[] errors = [_Parse(_TextIncrement, "postgresql:sequence.increment".LookUp("&Increment:"), out long? increment),
							_Parse(_TextMin, "postgresql:sequence.minimum".LookUp("Minim&um:"), out long? minimum),
							_Parse(_TextMax, "postgresql:sequence.maximum".LookUp("Ma&ximum:"), out long? maximum),
							_Parse(_TextStart, "postgresql:sequence.start".LookUp("&Start:"), out long? first),
							_Parse(_TextCache, "postgresql:sequence.cache".LookUp("&Cache:"), out long? cache),
							_Parse(_TextRestart, "postgresql:sequence.restart".LookUp("&Restart with:"), out long? restart)];
		error = errors.FirstOrDefault(m => m is not null);
		rval.Increment = (increment ?? 0);
		rval.MinValue = minimum;
		rval.MaxValue = maximum;
		rval.Start = first;
		rval.Cache = (cache ?? 0);
		rval.Restart = restart;

		return rval;
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private PostgreSqlSequenceDefinition _GetDefinition()
	{
		return _GetDefinition(out _);
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the object in GRANT and REVOKE, as it is after the changes.</summary>
	internal string _SqlName
	{
		get { return (PostgreSqlLanguage.Instance.QuoteIdentifier(_GetDefinition().Schema) + "." + PostgreSqlLanguage.Instance.QuoteIdentifier(_GetDefinition().Name)); }
	}


	/// <summary>Gets the page "Privileges", NULL if there is none; for tests.</summary>
	internal _PrivilegesPage? _PrivilegesPage
	{
		get { return _Privileges; }
	}


	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the data type field, for tests.</summary>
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


	/// <summary>Gets the field of the owning column, for tests.</summary>
	internal TextBox _OwnedByBox
	{
		get { return _TextOwnedBy; }
	}


	/// <summary>Gets the last value field, for tests.</summary>
	internal TextBox _LastValueBox
	{
		get { return _TextLast; }
	}


	/// <summary>Gets the restart field, for tests.</summary>
	internal TextBox _RestartBox
	{
		get { return _TextRestart; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the page "Privileges".</summary>
	/// <param name="page">Page, NULL if the privileges cannot be read; then nothing is added.</param>
	internal void _SetPrivileges(_PrivilegesPage? page)
	{
		if(page is null) { return; }

		_Privileges = page;
		Pages = [.. Pages, page.Page];
		page.ReadOnly = IsReadOnly;
		page.Changed += (s, e) => _OnInputChanged();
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
		get; private set;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			PostgreSqlSequenceDefinition definition = _GetDefinition(out string? error);
			return (error ?? definition.GetError(_Original) ?? _Privileges?.Error);
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlSequenceDefinition definition = _GetDefinition(out string? error);
		return ((IsReadOnly || (error is not null)) ? [] : [.. definition.GetStatements(_Original), .. (_Privileges?.GetStatements(_SqlName) ?? [])]);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the sequence is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlSequenceDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlSequenceDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
		if(_Privileges is not null) { await _Privileges.ReloadAsync(_Catalog, _SqlName, cancellationToken); }
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_Privileges?.Applied();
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
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		_OnInputChanged();
	}


	/// <summary>Handles the SelectedIndexChanged event of the data type: a minimum or maximum at the limit of the old data type
	///          becomes the limit of the new one.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboType_SelectedIndexChanged(object? sender, EventArgs e)
	{
		string type = (Convert.ToString(_ComboType.SelectedItem, CultureInfo.InvariantCulture) ?? PostgreSqlSequenceDefinition.BIGINT);
		if(type == _Type) { return; }

		PostgreSqlSequenceDefinition definition = _GetDefinition(out string? error);
		_Type = type;
		if(error is null)
		{
			definition.ChangeDataType(type);
			_Filling = true;
			try
			{
				_TextMin.Text = _Format(definition.MinValue);
				_TextMax.Text = _Format(definition.MaxValue);
			}
			finally { _Filling = false; }
		}
		_OnInputChanged();
	}
}
