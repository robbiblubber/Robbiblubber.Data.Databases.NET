namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of MariaDB sequences (New › Sequence… of a database, Properties… of a
///          sequence).</summary>
/// <remarks><para>The page "General" has the name, the database, the start value, the increment, the minimum and maximum
///          value, the cache, CYCLE, the comment and, for existing sequences, the next value and "Restart with".</para>
///          <para>Changes are made with <c>ALTER SEQUENCE</c> (<see cref="MySqlBaseSequenceDefinition.GetStatements"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SequenceEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Database, unquoted.</summary>
	private readonly string _Database;

	/// <summary>Folder that holds the sequence, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the sequence in the database, NULL for a new sequence.</summary>
	private MySqlBaseSequenceDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseSequenceDefinition? _Loaded = null;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Start value.</summary>
	private readonly TextBox _TextStart = new();

	/// <summary>Increment.</summary>
	private readonly TextBox _TextIncrement = new();

	/// <summary>Minimum value.</summary>
	private readonly TextBox _TextMin = new();

	/// <summary>Maximum value.</summary>
	private readonly TextBox _TextMax = new();

	/// <summary>Cache.</summary>
	private readonly TextBox _TextCache = new();

	/// <summary>"Cycle" check box.</summary>
	private readonly CheckBox _CheckCycle = new() { AutoSize = true };

	/// <summary>Next value.</summary>
	private readonly TextBox _TextNext = new() { ReadOnly = true };

	/// <summary>"Restart with" check box.</summary>
	private readonly CheckBox _CheckRestart = new() { AutoSize = true };

	/// <summary>Value to restart with.</summary>
	private readonly TextBox _TextRestart = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the MariaDB connection.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="folder">Folder that holds the sequence, NULL if unknown.</param>
	/// <param name="usedNames">Names of the sequences of the database; a new sequence gets another name.</param>
	/// <param name="original">Definition of the existing sequence, NULL for a new sequence.</param>
	internal _SequenceEditor(MySqlBaseCatalog catalog, string database, CatalogFolder? folder, IEnumerable<string> usedNames, MySqlBaseSequenceDefinition? original)
	{
		_Catalog = catalog;
		_Database = database;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "mysqlbase:sequence.title.new".LookUp("New Sequence")
									: "mysqlbase:sequence.title.properties".LookUp("Sequence Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("mysqlbase:sequence.page.general".LookUp("General"));
		general.AddField("mysqlbase:sequence.name".LookUp("&Name:"), _TextName);
		general.AddField("mysqlbase:sequence.database".LookUp("Database:"), _TextDatabase);
		general.AddField("mysqlbase:sequence.start".LookUp("&Start:"), _TextStart);
		general.AddField("mysqlbase:sequence.increment".LookUp("&Increment:"), _TextIncrement);
		general.AddField("mysqlbase:sequence.min".LookUp("M&inimum:"), _TextMin);
		general.AddField("mysqlbase:sequence.max".LookUp("M&aximum:"), _TextMax);
		general.AddField("mysqlbase:sequence.cache".LookUp("&Cache:"), _TextCache);
		_CheckCycle.Text = "mysqlbase:sequence.cycle".LookUp("C&ycle: start again at the other end");
		general.AddField(string.Empty, _CheckCycle);
		if(original is not null)
		{
			general.AddField("mysqlbase:sequence.next".LookUp("Next value:"), _TextNext);
			_CheckRestart.Text = "mysqlbase:sequence.restart".LookUp("&Restart with:");
			general.AddField(string.Empty, _CheckRestart);
			general.AddField(string.Empty, _TextRestart);
		}
		general.AddField("mysqlbase:sequence.comment".LookUp("C&omment:"), _TextComment);
		general.AddFooter(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 4),
									  Text = "mysqlbase:sequence.hint".LookUp("The start value is where RESTART goes back to; \"Restart with\" sets the next value. The cache reserves values in memory, which are skipped when the server restarts.") });

		Pages = [general];

		_Fill(original ?? new MySqlBaseSequenceDefinition(catalog, database, _MySqlBaseEditors._GetNewName("new_sequence", usedNames)));

		foreach(TextBox i in new[] { _TextName, _TextStart, _TextIncrement, _TextMin, _TextMax, _TextCache, _TextRestart, _TextComment }) { i.TextChanged += _Input_Changed; }
		_CheckCycle.CheckedChanged += _Input_Changed;
		_CheckRestart.CheckedChanged += (s, e) =>
		{
			_TextRestart.Enabled = _CheckRestart.Checked;
			_OnInputChanged();
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new sequence.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseDatabaseItem database, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _MySqlBaseEditors._GetFolderAsync(database, CatalogKind.Sequence, context.CancellationToken));
		IReadOnlyList<string> names = await _MySqlBaseEditors._GetNamesAsync(folder, context.CancellationToken);

		using _SequenceEditor editor = new(database.Catalog, database.Name, folder, names, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a sequence.</summary>
	/// <param name="item">Sequence.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the sequence no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseObjectItem item, CatalogCommandContext context)
	{
		MySqlBaseSequenceDefinition original = (await MySqlBaseSequenceDefinition.LoadAsync(item.Catalog, item.Database, item.Name, context.CancellationToken)
												?? throw new InvalidOperationException("mysqlbase:sequence.missing".LookUp("The sequence $name no longer exists.", ("name", item.QualifiedName))));

		using _SequenceEditor editor = new((MySqlBaseCatalog) item.Catalog, item.Database, (item.Parent as CatalogFolder), [], original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a number as text.</summary>
	/// <param name="value">Number.</param>
	/// <returns>Returns the text.</returns>
	private static string _Text(long value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Reads a number.</summary>
	/// <param name="box">Field.</param>
	/// <returns>Returns the number, NULL if the field holds no number.</returns>
	private static long? _Number(TextBox box)
	{
		return (long.TryParse(box.Text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long rval) ? rval : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(MySqlBaseSequenceDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextDatabase.Text = definition.Database;
			_TextStart.Text = _Text(definition.Start);
			_TextIncrement.Text = _Text(definition.Increment);
			_TextMin.Text = _Text(definition.MinValue);
			_TextMax.Text = _Text(definition.MaxValue);
			_TextCache.Text = _Text(definition.Cache);
			_CheckCycle.Checked = definition.IsCycle;
			_TextNext.Text = ((definition.NextValue is long next) ? _Text(next) : string.Empty);
			_CheckRestart.Checked = false;
			_TextRestart.Text = _TextNext.Text;
			_TextRestart.Enabled = false;
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition that the controls show.</summary>
	/// <returns>Returns the definition, NULL if a field holds no number.</returns>
	private MySqlBaseSequenceDefinition? _GetDefinition()
	{
		if((_Number(_TextStart) is not long start) || (_Number(_TextIncrement) is not long increment) || (_Number(_TextMin) is not long min) ||
		   (_Number(_TextMax) is not long max) || (_Number(_TextCache) is not long cache))
		{
			return null;
		}

		long? restart = null;
		if(_CheckRestart.Checked)
		{
			if(_Number(_TextRestart) is not long r) { return null; }
			restart = r;
		}

		return new MySqlBaseSequenceDefinition(_Catalog, _Database, _TextName.Text.Trim())
		{
			Start = start,
			Increment = increment,
			MinValue = min,
			MaxValue = max,
			Cache = cache,
			IsCycle = _CheckCycle.Checked,
			Restart = restart,
			Comment = _MySqlBaseEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"))
		};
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


	/// <summary>Gets the field of the increment, for tests.</summary>
	internal TextBox _IncrementBox
	{
		get { return _TextIncrement; }
	}


	/// <summary>Gets the field of the maximum value, for tests.</summary>
	internal TextBox _MaxBox
	{
		get { return _TextMax; }
	}


	/// <summary>Gets the field of the next value, for tests.</summary>
	internal TextBox _NextBox
	{
		get { return _TextNext; }
	}


	/// <summary>Gets the "Restart with" check box, for tests.</summary>
	internal CheckBox _RestartBox
	{
		get { return _CheckRestart; }
	}


	/// <summary>Gets the field of the value to restart with, for tests.</summary>
	internal TextBox _RestartValueBox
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
		get { return ((_GetDefinition() is MySqlBaseSequenceDefinition d) ? d.GetError(_Original) : "mysqlbase:sequence.error.number".LookUp("Enter whole numbers.")); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return ((_GetDefinition() is MySqlBaseSequenceDefinition d) ? d.GetStatements(_Original) : []);
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		MySqlBaseSequenceDefinition definition = (_GetDefinition() ?? throw new InvalidOperationException("mysqlbase:sequence.error.number".LookUp("Enter whole numbers.")));
		await _Catalog.ExecuteInDatabaseAsync(_Database, statements, cancellationToken);
		_Loaded = await MySqlBaseSequenceDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition() ?? _Original);
		_Loaded = null;
		if(_Original is not null) { _Fill(_Original); }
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
		foreach(Control i in new Control[] { _TextNext, _CheckRestart, _TextRestart }) { i.Dispose(); }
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
}
