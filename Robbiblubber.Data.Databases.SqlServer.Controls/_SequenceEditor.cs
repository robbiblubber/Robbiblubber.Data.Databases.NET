namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server sequences (New › Sequence… and Properties… of a sequence).</summary>
/// <remarks><para>One page with the name, the schema, the data type, the start value, the increment, the minimum and maximum,
///          the cache, CYCLE, the current value and the restart value.</para>
///          <para>An existing sequence is changed with ALTER SEQUENCE and renamed with <c>sp_rename</c>; its data type cannot
///          be changed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SequenceEditor: _DefinitionEditor<SqlServerSequenceDefinition>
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

	/// <summary>Data type.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Start value.</summary>
	private readonly TextBox _TextStart = new();

	/// <summary>Increment.</summary>
	private readonly TextBox _TextIncrement = new();

	/// <summary>Minimum.</summary>
	private readonly TextBox _TextMin = new();

	/// <summary>Maximum.</summary>
	private readonly TextBox _TextMax = new();

	/// <summary>Cache.</summary>
	private readonly TextBox _TextCache = new();

	/// <summary>"Cycle" check box.</summary>
	private readonly CheckBox _CheckCycle = new() { AutoSize = true };

	/// <summary>Current value.</summary>
	private readonly TextBox _TextCurrent = new() { ReadOnly = true };

	/// <summary>Restart value.</summary>
	private readonly TextBox _TextRestart = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the sequence, NULL if unknown.</param>
	/// <param name="usedNames">Names of the sequences of the folder; a new sequence gets another name.</param>
	/// <param name="original">Definition of the existing sequence, NULL for a new sequence.</param>
	internal _SequenceEditor(ICatalog catalog, string? database, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, SqlServerSequenceDefinition? original):
							 base(catalog, database, folder, CatalogKind.Sequence, original)
	{
		_Schema = schema;
		Title = ((original is null) ? "sqlserver:sequence.title.new".LookUp("New Sequence")
									: "sqlserver:sequence.title.properties".LookUp("Sequence Properties: $name", ("name", original.Name)));

		CatalogEditorPage page = new("sqlserver:editor.page.general".LookUp("General"));
		page.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		page.AddField("sqlserver:editor.schema".LookUp("Schema:"), _TextSchema);
		_ComboType.Items.AddRange(SqlServerSequenceDefinition.DataTypes.ToArray<object>());
		page.AddField("sqlserver:sequence.type".LookUp("&Data type:"), _ComboType);
		if(original is null) { page.AddField("sqlserver:sequence.start".LookUp("&Start:"), _TextStart); }
		page.AddField("sqlserver:sequence.increment".LookUp("&Increment:"), _TextIncrement);
		page.AddField("sqlserver:sequence.minimum".LookUp("Minim&um:"), _TextMin);
		page.AddField("sqlserver:sequence.maximum".LookUp("Ma&ximum:"), _TextMax);
		_SqlServerEditors._AddHint(page, "sqlserver:sequence.limitshint".LookUp("Empty fields use the limits of the data type; an empty start is the minimum (the maximum for a negative increment)."));
		page.AddField("sqlserver:sequence.cache".LookUp("&Cache:"), _TextCache);
		_SqlServerEditors._AddHint(page, "sqlserver:sequence.cachehint".LookUp("Empty for the cache that SQL Server chooses, 0 for no cache."));
		_CheckCycle.Text = "sqlserver:sequence.cycle".LookUp("C&ycle at the limits");
		page.AddField(string.Empty, _CheckCycle);
		if(original is not null)
		{
			page.AddField("sqlserver:sequence.current".LookUp("Current value:"), _TextCurrent);
			page.AddField("sqlserver:sequence.restart".LookUp("&Restart with:"), _TextRestart);
		}
		Pages = [page];

		_Show(original ?? new SqlServerSequenceDefinition(database, schema, _SqlServerEditors._GetNewName("NewSequence", usedNames)));

		_Watch(_TextName, _ComboType, _TextStart, _TextIncrement, _TextMin, _TextMax, _TextCache, _CheckCycle, _TextRestart);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new sequence.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _SqlServerEditors._GetFolderAsync(context.Item, CatalogKind.Sequence, context.CancellationToken);

		using _SequenceEditor editor = new(schema.Catalog, _SqlServerEditors._Database(schema.Database), schema.Name, folder,
										   await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a sequence.</summary>
	/// <param name="sequence">Sequence.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the sequence no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerObjectItem sequence, CatalogCommandContext context)
	{
		string? database = _SqlServerEditors._Database(sequence.Database);
		SqlServerSequenceDefinition original = (await SqlServerSequenceDefinition.LoadAsync(sequence.Catalog, database, sequence.Schema!, sequence.Name, context.CancellationToken) ??
												throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", sequence.QualifiedName))));

		using _SequenceEditor editor = new(sequence.Catalog, database, sequence.Schema!, (sequence.Parent as CatalogFolder), [], original);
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
	protected override void _Fill(SqlServerSequenceDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextSchema.Text = definition.Schema;
		_ComboType.Text = definition.DataType;
		_ComboType.Enabled = (_Original is null);
		_TextStart.Text = _SqlServerEditors._Format(definition.Start);
		_TextIncrement.Text = _SqlServerEditors._Format(definition.Increment);
		_TextMin.Text = _SqlServerEditors._Format(definition.MinValue);
		_TextMax.Text = _SqlServerEditors._Format(definition.MaxValue);
		_TextCache.Text = _SqlServerEditors._Format(definition.Cache);
		_CheckCycle.Checked = definition.Cycle;
		_TextCurrent.Text = (definition.IsExhausted ? "sqlserver:sequence.exhausted".LookUp("$value (exhausted)", ("value", _SqlServerEditors._Format(definition.CurrentValue)))
													: _SqlServerEditors._Format(definition.CurrentValue));
		_TextRestart.Text = _SqlServerEditors._Format(definition.Restart);
	}


	/// <inheritdoc/>
	protected override SqlServerSequenceDefinition _GetDefinition(out string? error)
	{
		SqlServerSequenceDefinition rval = (_Original?.Clone() ?? new SqlServerSequenceDefinition(_Database, _Schema, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.DataType = _ComboType.Text.Trim();
		rval.Cycle = _CheckCycle.Checked;

		string?[] errors = [_SqlServerEditors._Parse(_TextStart, "sqlserver:sequence.start".LookUp("&Start:"), out decimal? first),
							_SqlServerEditors._Parse(_TextIncrement, "sqlserver:sequence.increment".LookUp("&Increment:"), out decimal? increment),
							_SqlServerEditors._Parse(_TextMin, "sqlserver:sequence.minimum".LookUp("Minim&um:"), out decimal? minimum),
							_SqlServerEditors._Parse(_TextMax, "sqlserver:sequence.maximum".LookUp("Ma&ximum:"), out decimal? maximum),
							_SqlServerEditors._Parse(_TextCache, "sqlserver:sequence.cache".LookUp("&Cache:"), out decimal? cache),
							_SqlServerEditors._Parse(_TextRestart, "sqlserver:sequence.restart".LookUp("&Restart with:"), out decimal? restart)];
		error = errors.FirstOrDefault(m => m is not null);
		if((error is null) && (cache is decimal c) && ((c > int.MaxValue) || (c < 0)))
		{
			error = "sqlserver:sequence.error.cache".LookUp("The cache is 0 (none) or more.");
		}
		rval.Start = ((_Original is null) ? first : _Original.Start);
		rval.Increment = (increment ?? 1);
		rval.MinValue = minimum;
		rval.MaxValue = maximum;
		rval.Cache = ((error is null) ? ((cache is decimal n) ? (int) n : null) : _Original?.Cache);
		rval.Restart = restart;

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerSequenceDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerSequenceDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerSequenceDefinition?> _LoadAsync(SqlServerSequenceDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerSequenceDefinition.LoadAsync(_Catalog, definition.Database, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerSequenceDefinition definition)
	{
		return definition.Name;
	}
}
