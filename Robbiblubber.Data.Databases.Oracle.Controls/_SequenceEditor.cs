namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle sequences (New › Sequence… and Properties… of a sequence).</summary>
/// <remarks><para>One page with the name, the schema, the increment, the minimum and maximum, the start value, the cache,
///          CYCLE, ORDER, the last number and the restart value.</para>
///          <para>An existing sequence is changed with ALTER SEQUENCE and renamed with RENAME. Sequences of identity columns are
///          shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SequenceEditor: _DefinitionEditor<OracleSequenceDefinition>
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

	/// <summary>"Order" check box.</summary>
	private readonly CheckBox _CheckOrder = new() { AutoSize = true };

	/// <summary>Last number.</summary>
	private readonly TextBox _TextLast = new() { ReadOnly = true };

	/// <summary>Restart value.</summary>
	private readonly TextBox _TextRestart = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the sequence, NULL if unknown.</param>
	/// <param name="usedNames">Names of the sequences of the folder; a new sequence gets another name.</param>
	/// <param name="original">Definition of the existing sequence, NULL for a new sequence.</param>
	internal _SequenceEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, OracleSequenceDefinition? original):
							 base(catalog, folder, CatalogKind.Sequence, original)
	{
		_Schema = schema;
		Title = ((original is null) ? "oracle:sequence.title.new".LookUp("New Sequence")
									: "oracle:sequence.title.properties".LookUp("Sequence Properties: $name", ("name", original.Name)));

		CatalogEditorPage page = new("oracle:editor.page.general".LookUp("General"));
		page.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		page.AddField("oracle:editor.schema".LookUp("Schema:"), _TextSchema);
		page.AddField("oracle:sequence.increment".LookUp("&Increment:"), _TextIncrement);
		page.AddField("oracle:sequence.minimum".LookUp("Minim&um:"), _TextMin);
		page.AddField("oracle:sequence.maximum".LookUp("Ma&ximum:"), _TextMax);
		if(original is null) { page.AddField("oracle:sequence.start".LookUp("&Start:"), _TextStart); }
		_OracleEditors._AddHint(page, "oracle:sequence.limitshint".LookUp("Empty fields use the defaults of Oracle."));
		page.AddField("oracle:sequence.cache".LookUp("&Cache:"), _TextCache);
		_OracleEditors._AddHint(page, "oracle:sequence.cachehint".LookUp("0 for no cache."));
		_CheckCycle.Text = "oracle:sequence.cycle".LookUp("C&ycle at the limits");
		page.AddField(string.Empty, _CheckCycle);
		_CheckOrder.Text = "oracle:sequence.order".LookUp("Num&bers in order of the requests (ORDER)");
		page.AddField(string.Empty, _CheckOrder);
		if(original is not null)
		{
			page.AddField("oracle:sequence.lastnumber".LookUp("Last number:"), _TextLast);
			page.AddField("oracle:sequence.restart".LookUp("&Restart with:"), _TextRestart);
		}
		_OracleEditors._AddFooter(page, original?.ReadOnlyReason);
		Pages = [page];

		_Show(original ?? new OracleSequenceDefinition(schema, _OracleEditors._GetNewName("NEW_SEQUENCE", usedNames)));
		if(IsReadOnly)
		{
			foreach(TextBox i in new[] { _TextName, _TextIncrement, _TextMin, _TextMax, _TextStart, _TextCache, _TextRestart }) { i.ReadOnly = true; }
			_CheckCycle.Enabled = _CheckOrder.Enabled = false;
		}
		else if(original?.CanRename == false) { _TextName.ReadOnly = true; }

		_Watch(_TextName, _TextIncrement, _TextMin, _TextMax, _TextStart, _TextCache, _CheckCycle, _CheckOrder, _TextRestart);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new sequence.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, CatalogKind.Sequence, context.CancellationToken);

		using _SequenceEditor editor = new(schema.Catalog, schema.Name, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a sequence.</summary>
	/// <param name="sequence">Sequence.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the sequence no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleObjectItem sequence, CatalogCommandContext context)
	{
		OracleSequenceDefinition original = (await OracleSequenceDefinition.LoadAsync(sequence.Catalog, sequence.Owner, sequence.Name, context.CancellationToken) ??
											 throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", sequence.QualifiedName))));

		using _SequenceEditor editor = new(sequence.Catalog, sequence.Owner, (sequence.Parent as CatalogFolder), [], original);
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


	/// <summary>Gets the increment field, for tests.</summary>
	internal TextBox _IncrementBox
	{
		get { return _TextIncrement; }
	}


	/// <summary>Gets the maximum field, for tests.</summary>
	internal TextBox _MaxBox
	{
		get { return _TextMax; }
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


	/// <summary>Gets the restart field, for tests.</summary>
	internal TextBox _RestartBox
	{
		get { return _TextRestart; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleSequenceDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_TextSchema.Text = definition.Owner;
		_TextIncrement.Text = _OracleEditors._Format(definition.Increment);
		_TextMin.Text = _OracleEditors._Format(definition.MinValue);
		_TextMax.Text = _OracleEditors._Format(definition.MaxValue);
		_TextStart.Text = _OracleEditors._Format(definition.Start);
		_TextCache.Text = definition.Cache.ToString(CultureInfo.InvariantCulture);
		_CheckCycle.Checked = definition.Cycle;
		_CheckOrder.Checked = definition.Order;
		_TextLast.Text = _OracleEditors._Format(definition.LastNumber);
		_TextRestart.Text = _OracleEditors._Format(definition.Restart);
	}


	/// <inheritdoc/>
	protected override OracleSequenceDefinition _GetDefinition(out string? error)
	{
		OracleSequenceDefinition rval = (_Original?.Clone() ?? new OracleSequenceDefinition(_Schema, string.Empty));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.Cycle = _CheckCycle.Checked;
		rval.Order = _CheckOrder.Checked;

		string?[] errors = [_OracleEditors._Parse(_TextIncrement, "oracle:sequence.increment".LookUp("&Increment:"), out decimal? increment),
							_OracleEditors._Parse(_TextMin, "oracle:sequence.minimum".LookUp("Minim&um:"), out decimal? minimum),
							_OracleEditors._Parse(_TextMax, "oracle:sequence.maximum".LookUp("Ma&ximum:"), out decimal? maximum),
							_OracleEditors._Parse(_TextStart, "oracle:sequence.start".LookUp("&Start:"), out decimal? first),
							_OracleEditors._Parse(_TextCache, "oracle:sequence.cache".LookUp("&Cache:"), out decimal? cache),
							_OracleEditors._Parse(_TextRestart, "oracle:sequence.restart".LookUp("&Restart with:"), out decimal? restart)];
		error = errors.FirstOrDefault(m => m is not null);
		if((error is null) && (cache is decimal c) && ((c > int.MaxValue) || (c < int.MinValue)))
		{
			error = "oracle:sequence.error.cache".LookUp("The cache is 0 (none) or at least 2.");
		}
		rval.Increment = (increment ?? 1);
		rval.MinValue = minimum;
		rval.MaxValue = maximum;
		rval.Start = first;
		rval.Cache = ((error is null) ? (int) (cache ?? OracleSequenceDefinition.DEFAULT_CACHE) : OracleSequenceDefinition.DEFAULT_CACHE);
		rval.Restart = restart;

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleSequenceDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleSequenceDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleSequenceDefinition?> _LoadAsync(OracleSequenceDefinition definition, CancellationToken cancellationToken)
	{
		return OracleSequenceDefinition.LoadAsync(_Catalog, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleSequenceDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleSequenceDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
