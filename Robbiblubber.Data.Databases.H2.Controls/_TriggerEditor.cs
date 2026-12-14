namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 triggers (New › Trigger… of a table or view, Properties… of a trigger).</summary>
/// <remarks><para>Pages: "General" (name, table, timing, events, for each row, queue, NOWAIT, Java class, comment) and "Source".
///          Changes other than the comment drop the trigger and create it again.</para>
///          <para>H2 cannot compile the Java source of triggers through the Java host: the trigger class has to be in a jar in the
///          drivers folder of the host. Triggers with source are shown, but their source cannot be changed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TriggerEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Table or view, unquoted.</summary>
	private readonly string _TableName;

	/// <summary>Folder that holds the trigger, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the trigger in the database, NULL for a new trigger.</summary>
	private H2TriggerDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2TriggerDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Source" page.</summary>
	private readonly CatalogEditorPage _PageSource;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Timing.</summary>
	private readonly ComboBox _ComboTiming = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"INSERT" check box.</summary>
	private readonly CheckBox _CheckInsert = new() { AutoSize = true, Text = "INSERT" };

	/// <summary>"UPDATE" check box.</summary>
	private readonly CheckBox _CheckUpdate = new() { AutoSize = true, Text = "UPDATE" };

	/// <summary>"DELETE" check box.</summary>
	private readonly CheckBox _CheckDelete = new() { AutoSize = true, Text = "DELETE" };

	/// <summary>"SELECT" check box.</summary>
	private readonly CheckBox _CheckSelect = new() { AutoSize = true, Text = "SELECT" };

	/// <summary>"ROLLBACK" check box.</summary>
	private readonly CheckBox _CheckRollback = new() { AutoSize = true, Text = "ROLLBACK" };

	/// <summary>"For each row" check box.</summary>
	private readonly CheckBox _CheckRow = new() { AutoSize = true };

	/// <summary>Queue size.</summary>
	private readonly TextBox _TextQueue = new();

	/// <summary>"NOWAIT" check box.</summary>
	private readonly CheckBox _CheckNoWait = new() { AutoSize = true };

	/// <summary>Java class.</summary>
	private readonly TextBox _TextClass = new();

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
	/// <param name="table">Table or view, unquoted.</param>
	/// <param name="folder">Folder that holds the trigger, NULL if unknown.</param>
	/// <param name="usedNames">Names of the triggers of the table; a new trigger gets another name.</param>
	/// <param name="original">Definition of the existing trigger, NULL for a new trigger.</param>
	/// <param name="isView">Determines if the trigger belongs to a view; new triggers of views are INSTEAD OF triggers.</param>
	internal _TriggerEditor(ICatalog catalog, string schema, string table, CatalogFolder? folder, IEnumerable<string> usedNames, H2TriggerDefinition? original, bool isView = false)
	{
		_Catalog = catalog;
		_Schema = schema;
		_TableName = table;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "h2:trigger.title.new".LookUp("New Trigger on $table", ("table", table))
									: "h2:trigger.title.properties".LookUp("Trigger Properties: $name", ("name", original.Name)));

		_PageGeneral = new("h2:trigger.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:trigger.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:trigger.table".LookUp("Table:"), _TextTable);
		_ComboTiming.Items.AddRange([H2TriggerDefinition.BEFORE, H2TriggerDefinition.AFTER, H2TriggerDefinition.INSTEAD_OF]);
		_PageGeneral.AddField("h2:trigger.timing".LookUp("&Timing:"), _ComboTiming);
		FlowLayoutPanel events = new() { AutoSize = true, WrapContents = true, Margin = new Padding(0) };
		events.Controls.AddRange([_CheckInsert, _CheckUpdate, _CheckDelete, _CheckSelect, _CheckRollback]);
		_PageGeneral.AddField("h2:trigger.events".LookUp("Events:"), events);
		_CheckRow.Text = "h2:trigger.foreachrow".LookUp("For each &row (otherwise once for each statement)");
		_PageGeneral.AddField(string.Empty, _CheckRow);
		_PageGeneral.AddField("h2:trigger.queue".LookUp("&Queue size:"), _TextQueue);
		_CheckNoWait.Text = "h2:trigger.nowait".LookUp("NO&WAIT: do not wait for the queue");
		_PageGeneral.AddField(string.Empty, _CheckNoWait);
		_PageGeneral.AddField("h2:trigger.class".LookUp("Java &class:"), _TextClass);
		_PageGeneral.AddField(string.Empty, _H2Editors._CreateNote("h2:trigger.classhint".LookUp("Class that implements org.h2.api.Trigger, for example com.example.AuditTrigger.")));
		_PageGeneral.AddField("h2:trigger.comment".LookUp("C&omment:"), _TextComment);
		_PageGeneral.AddFooter(_H2Editors._CreateFooter("h2:trigger.drivershint".LookUp("The trigger class must be in a jar in the drivers folder of the Java host. H2 cannot compile trigger source through the host. Changes other than the comment drop the trigger and create it again.")));

		_PageSource = new("h2:trigger.page.source".LookUp("Source"));
		_PageSource.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									   Text = "h2:trigger.sourcehint".LookUp("Java source of the trigger, if it has no class. The source of existing triggers is shown, but cannot be changed through the Java host.") });
		_PageSource.AddFill(_TextSource);

		Pages = [_PageGeneral, _PageSource];

		_Fill(original ?? new H2TriggerDefinition(schema, table, _H2Editors._GetNewName("TRG_" + table, usedNames))
						  { Timing = (isView ? H2TriggerDefinition.INSTEAD_OF : H2TriggerDefinition.BEFORE), OnInsert = true, ForEachRow = true });

		foreach(TextBox i in new[] { _TextName, _TextQueue, _TextClass, _TextComment, _TextSource }) { i.TextChanged += _Input_Changed; }
		foreach(CheckBox i in new[] { _CheckInsert, _CheckUpdate, _CheckDelete, _CheckSelect, _CheckRollback, _CheckRow, _CheckNoWait }) { i.CheckedChanged += _Input_Changed; }
		_ComboTiming.SelectedIndexChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new trigger of a table or view.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(H2TableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _H2Editors._GetFolderAsync(table, CatalogKind.Trigger, context.CancellationToken);

		using _TriggerEditor editor = new(table.Catalog, table.SchemaName, table.Name, folder, await _H2Editors._GetNamesAsync(folder, context.CancellationToken), null, table.IsView);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a trigger.</summary>
	/// <param name="trigger">Trigger.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the trigger no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(H2ObjectItem trigger, CatalogCommandContext context)
	{
		H2TriggerDefinition original = (await H2TriggerDefinition.LoadAsync(trigger.Catalog, trigger.SchemaName, trigger.Name, context.CancellationToken)
										?? throw new InvalidOperationException("h2:trigger.missing".LookUp("The trigger $name no longer exists.", ("name", trigger.QualifiedName))));

		using _TriggerEditor editor = new(trigger.Catalog, original.Schema, original.Table, (trigger.Parent as CatalogFolder), [], original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(H2TriggerDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = (H2Language.Instance.QuoteIdentifier(definition.Schema) + "." + H2Language.Instance.QuoteIdentifier(definition.Table));
			_ComboTiming.SelectedItem = definition.Timing;
			_CheckInsert.Checked = definition.OnInsert;
			_CheckUpdate.Checked = definition.OnUpdate;
			_CheckDelete.Checked = definition.OnDelete;
			_CheckSelect.Checked = definition.OnSelect;
			_CheckRollback.Checked = definition.OnRollback;
			_CheckRow.Checked = definition.ForEachRow;
			_TextQueue.Text = (definition.QueueSize?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
			_CheckNoWait.Checked = definition.NoWait;
			_TextClass.Text = (definition.JavaClass ?? string.Empty);
			_TextComment.Text = _H2Editors._ShowComment(definition.Comment);
			_TextSource.Text = (definition.Source?.ReplaceLineEndings("\r\n") ?? string.Empty);
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition the controls show.</summary>
	/// <param name="error">Returns the error text if the queue size is invalid, otherwise NULL.</param>
	/// <returns>Returns the definition.</returns>
	private H2TriggerDefinition _GetDefinition(out string? error)
	{
		H2TriggerDefinition rval = (_Original?.Clone() ?? new H2TriggerDefinition(_Schema, _TableName, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Timing = (Convert.ToString(_ComboTiming.SelectedItem, CultureInfo.InvariantCulture) ?? H2TriggerDefinition.BEFORE);
		rval.OnInsert = _CheckInsert.Checked;
		rval.OnUpdate = _CheckUpdate.Checked;
		rval.OnDelete = _CheckDelete.Checked;
		rval.OnSelect = _CheckSelect.Checked;
		rval.OnRollback = _CheckRollback.Checked;
		rval.ForEachRow = _CheckRow.Checked;
		rval.NoWait = _CheckNoWait.Checked;
		rval.JavaClass = _H2Editors._NullIfEmpty(_TextClass.Text.Trim());
		rval.Source = _H2Editors._NullIfEmpty(_TextSource.Text.Trim().ReplaceLineEndings("\n"));
		rval.Comment = _H2Editors._GetComment(_TextComment);

		error = null;
		string queue = _TextQueue.Text.Trim();
		if(queue.Length == 0) { rval.QueueSize = null; }
		else if(long.TryParse(queue, NumberStyles.None, CultureInfo.InvariantCulture, out long n)) { rval.QueueSize = n; }
		else { error = "h2:trigger.error.queuenumber".LookUp("The queue size is no whole number."); }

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


	/// <summary>Gets the timing box, for tests.</summary>
	internal ComboBox _TimingBox
	{
		get { return _ComboTiming; }
	}


	/// <summary>Gets the "INSERT" check box, for tests.</summary>
	internal CheckBox _InsertBox
	{
		get { return _CheckInsert; }
	}


	/// <summary>Gets the "UPDATE" check box, for tests.</summary>
	internal CheckBox _UpdateBox
	{
		get { return _CheckUpdate; }
	}


	/// <summary>Gets the "For each row" check box, for tests.</summary>
	internal CheckBox _RowBox
	{
		get { return _CheckRow; }
	}


	/// <summary>Gets the queue field, for tests.</summary>
	internal TextBox _QueueBox
	{
		get { return _TextQueue; }
	}


	/// <summary>Gets the Java class field, for tests.</summary>
	internal TextBox _ClassBox
	{
		get { return _TextClass; }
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
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			H2TriggerDefinition definition = _GetDefinition(out string? error);
			return (error ?? definition.GetError(_Original));
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		H2TriggerDefinition definition = _GetDefinition(out string? error);
		return ((error is not null) ? [] : definition.GetStatements(_Original));
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		H2TriggerDefinition definition = _GetDefinition(out _);
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2TriggerDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition(out _));
		_Loaded = null;
		_Fill(_Original);
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.Trigger, _Original?.Name);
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
