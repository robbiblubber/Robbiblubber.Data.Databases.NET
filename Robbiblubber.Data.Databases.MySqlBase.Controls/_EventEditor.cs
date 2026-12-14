namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of events of the MySQL family (New › Event… of a database, Properties… of an
///          event).</summary>
/// <remarks><para>Pages: "General" (name, database, status, ON COMPLETION PRESERVE, definer, comment, state of the event
///          scheduler), "Schedule" (once or every interval, with start and end) and "Body".</para>
///          <para>Changes are made with one <c>ALTER EVENT</c> (<see cref="MySqlBaseEventDefinition.GetStatements"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _EventEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Statuses.</summary>
	private static readonly string[] _Statuses = [MySqlBaseEventDefinition.ENABLED, MySqlBaseEventDefinition.DISABLED, MySqlBaseEventDefinition.SLAVESIDE_DISABLED];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Database, unquoted.</summary>
	private readonly string _Database;

	/// <summary>Folder that holds the event, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the event in the database, NULL for a new event.</summary>
	private MySqlBaseEventDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseEventDefinition? _Loaded = null;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Status.</summary>
	private readonly ComboBox _ComboStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"Preserve" check box.</summary>
	private readonly CheckBox _CheckPreserve = new() { AutoSize = true };

	/// <summary>Definer.</summary>
	private readonly TextBox _TextDefiner = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>"Once" option.</summary>
	private readonly RadioButton _RadioOnce = new() { AutoSize = true };

	/// <summary>"Every" option.</summary>
	private readonly RadioButton _RadioEvery = new() { AutoSize = true };

	/// <summary>Time of an event that runs once.</summary>
	private readonly SqlTextField _TextAt = new();

	/// <summary>Interval.</summary>
	private readonly TextBox _TextInterval = new();

	/// <summary>Unit of the interval.</summary>
	private readonly ComboBox _ComboUnit = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Start.</summary>
	private readonly SqlTextField _TextStarts = new();

	/// <summary>End.</summary>
	private readonly SqlTextField _TextEnds = new();

	/// <summary>Body.</summary>
	private readonly SqlEditor _Body = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the connection.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="folder">Folder that holds the event, NULL if unknown.</param>
	/// <param name="usedNames">Names of the events of the database; a new event gets another name.</param>
	/// <param name="scheduler">State of the event scheduler: <c>ON</c>, <c>OFF</c> or <c>DISABLED</c>; NULL if unknown.</param>
	/// <param name="original">Definition of the existing event, NULL for a new event.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _EventEditor(MySqlBaseCatalog catalog, string database, CatalogFolder? folder, IEnumerable<string> usedNames, string? scheduler, MySqlBaseEventDefinition? original,
						  CatalogCommandContext? context)
	{
		_Catalog = catalog;
		_Database = database;
		_Folder = folder;
		_Original = original;
		foreach(SqlTextField i in new[] { _TextAt, _TextStarts, _TextEnds }) { _MySqlBaseEditors._Configure(i, context, () => SqlCompletionPrefix.EXPRESSION); }

		Title = ((original is null) ? "mysqlbase:event.title.new".LookUp("New Event")
									: "mysqlbase:event.title.properties".LookUp("Event Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("mysqlbase:event.page.general".LookUp("General"));
		general.AddField("mysqlbase:event.name".LookUp("&Name:"), _TextName);
		general.AddField("mysqlbase:event.database".LookUp("Database:"), _TextDatabase);
		_ComboStatus.Items.AddRange(_Statuses);
		general.AddField("mysqlbase:event.status".LookUp("&Status:"), _ComboStatus);
		general.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
												   Text = "mysqlbase:event.statushint".LookUp("SLAVESIDE_DISABLED: the event runs on the source server, but not on its replicas.") });
		_CheckPreserve.Text = "mysqlbase:event.preserve".LookUp("&Keep the event after it has run for the last time");
		general.AddField(string.Empty, _CheckPreserve);
		general.AddField("mysqlbase:event.definer".LookUp("&Definer:"), _TextDefiner);
		general.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
												   Text = "mysqlbase:definer.hint".LookUp("user@host, for example app@localhost; empty for the current user.") });
		general.AddField("mysqlbase:event.comment".LookUp("C&omment:"), _TextComment);
		if(scheduler is not null and not "ON")
		{
			general.AddFooter(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 4),
										  Text = ((scheduler == "DISABLED") ? "mysqlbase:event.schedulerdisabled".LookUp("The event scheduler is disabled on this server, so events do not run.")
																			: "mysqlbase:event.scheduleroff".LookUp("The event scheduler is off, so events do not run: SET GLOBAL event_scheduler = ON;")) });
		}

		CatalogEditorPage schedule = new("mysqlbase:event.page.schedule".LookUp("Schedule"));
		_RadioOnce.Text = "mysqlbase:event.once".LookUp("Runs &once");
		schedule.AddField(string.Empty, _RadioOnce);
		schedule.AddField("mysqlbase:event.at".LookUp("&At:"), _TextAt);
		_RadioEvery.Text = "mysqlbase:event.every".LookUp("Runs &again and again");
		schedule.AddField(string.Empty, _RadioEvery);
		schedule.AddField("mysqlbase:event.interval".LookUp("&Every:"), _TextInterval);
		_ComboUnit.Items.AddRange(MySqlBaseEventDefinition.UNITS.ToArray<object>());
		schedule.AddField("mysqlbase:event.unit".LookUp("&Unit:"), _ComboUnit);
		schedule.AddField("mysqlbase:event.starts".LookUp("S&tarts:"), _TextStarts);
		schedule.AddField("mysqlbase:event.ends".LookUp("En&ds:"), _TextEnds);
		schedule.AddFooter(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 4),
									   Text = "mysqlbase:event.schedulehint".LookUp("Times are written as 2030-01-01 12:00:00 or as expressions such as CURRENT_TIMESTAMP + INTERVAL 1 HOUR. An empty start is the time the event is created; an empty end has no end. Combined units have two parts, for example 1:30 for HOUR_MINUTE.") });

		CatalogEditorPage body = new("mysqlbase:event.page.body".LookUp("Body"));
		body.AddFill(_Body);
		context?.Configure(_Body);

		Pages = [general, schedule, body];

		_Fill(original ?? new MySqlBaseEventDefinition(catalog, database, _MySqlBaseEditors._GetNewName("new_event", usedNames)) { Status = MySqlBaseEventDefinition.DISABLED });

		foreach(Control i in new Control[] { _TextName, _TextDefiner, _TextComment, _TextAt, _TextInterval, _TextStarts, _TextEnds, _Body }) { i.TextChanged += _Input_Changed; }
		foreach(ComboBox i in new[] { _ComboStatus, _ComboUnit }) { i.SelectedIndexChanged += _Input_Changed; }
		_CheckPreserve.CheckedChanged += _Input_Changed;
		_RadioOnce.CheckedChanged += _Radio_CheckedChanged;
		_RadioEvery.CheckedChanged += _Radio_CheckedChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new event.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseDatabaseItem database, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _MySqlBaseEditors._GetFolderAsync(database, MySqlBaseKinds.Event, context.CancellationToken));
		IReadOnlyList<string> names = await _MySqlBaseEditors._GetNamesAsync(folder, context.CancellationToken);
		string? scheduler = await MySqlBaseEventDefinition.GetSchedulerAsync(database.Catalog, context.CancellationToken);

		using _EventEditor editor = new(database.Catalog, database.Name, folder, names, scheduler, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an event.</summary>
	/// <param name="item">Event.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the event no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseObjectItem item, CatalogCommandContext context)
	{
		MySqlBaseEventDefinition original = (await MySqlBaseEventDefinition.LoadAsync(item.Catalog, item.Database, item.Name, context.CancellationToken)
											 ?? throw new InvalidOperationException("mysqlbase:event.missing".LookUp("The event $name no longer exists.", ("name", item.QualifiedName))));
		string? scheduler = await MySqlBaseEventDefinition.GetSchedulerAsync(item.Catalog, context.CancellationToken);

		using _EventEditor editor = new((MySqlBaseCatalog) item.Catalog, item.Database, (item.Parent as CatalogFolder), [], scheduler, original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(MySqlBaseEventDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextDatabase.Text = definition.Database;
			_ComboStatus.SelectedIndex = Math.Max(0, Array.IndexOf(_Statuses, definition.Status));
			_CheckPreserve.Checked = definition.IsPreserved;
			_TextDefiner.Text = (definition.Definer ?? string.Empty);
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_RadioEvery.Checked = definition.IsRecurring;
			_RadioOnce.Checked = (!definition.IsRecurring);
			_TextAt.Text = (definition.ExecuteAt ?? "CURRENT_TIMESTAMP + INTERVAL 1 HOUR");
			_TextInterval.Text = definition.IntervalValue;
			_ComboUnit.SelectedItem = (MySqlBaseEventDefinition.UNITS.Contains(definition.IntervalUnit) ? definition.IntervalUnit : "DAY");
			_TextStarts.Text = (definition.Starts ?? string.Empty);
			_TextEnds.Text = (definition.Ends ?? string.Empty);
			_Body.Text = definition.Body.ReplaceLineEndings("\r\n");
		}
		finally { _Filling = false; }
		_UpdateSchedule();
	}


	/// <summary>Enables the fields of the schedule that is chosen.</summary>
	private void _UpdateSchedule()
	{
		_TextAt.Enabled = _RadioOnce.Checked;
		_TextInterval.Enabled = _ComboUnit.Enabled = _TextStarts.Enabled = _TextEnds.Enabled = _RadioEvery.Checked;
	}


	/// <summary>Gets the definition that the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private MySqlBaseEventDefinition _GetDefinition()
	{
		bool recurring = _RadioEvery.Checked;
		return new MySqlBaseEventDefinition(_Catalog, _Database, _TextName.Text.Trim())
		{
			IsRecurring = recurring,
			ExecuteAt = (recurring ? null : _MySqlBaseEditors._NullIfEmpty(_TextAt.Text)),
			IntervalValue = (recurring ? _TextInterval.Text.Trim() : "1"),
			IntervalUnit = (recurring ? ((_ComboUnit.SelectedItem as string) ?? "DAY") : "DAY"),
			Starts = (recurring ? _MySqlBaseEditors._NullIfEmpty(_TextStarts.Text) : null),
			Ends = (recurring ? _MySqlBaseEditors._NullIfEmpty(_TextEnds.Text) : null),
			IsPreserved = _CheckPreserve.Checked,
			Status = ((_ComboStatus.SelectedItem as string) ?? MySqlBaseEventDefinition.ENABLED),
			Definer = _MySqlBaseEditors._NullIfEmpty(_TextDefiner.Text),
			Comment = _MySqlBaseEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n")),
			Body = _Body.Text.ReplaceLineEndings("\n").Trim()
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


	/// <summary>Gets the box of the status, for tests.</summary>
	internal ComboBox _StatusBox
	{
		get { return _ComboStatus; }
	}


	/// <summary>Gets the "Runs once" option, for tests.</summary>
	internal RadioButton _OnceBox
	{
		get { return _RadioOnce; }
	}


	/// <summary>Gets the "Runs again and again" option, for tests.</summary>
	internal RadioButton _EveryBox
	{
		get { return _RadioEvery; }
	}


	/// <summary>Gets the field of the time of an event that runs once, for tests.</summary>
	internal TextBoxBase _AtBox
	{
		get { return _TextAt; }
	}


	/// <summary>Gets the field of the interval, for tests.</summary>
	internal TextBox _IntervalBox
	{
		get { return _TextInterval; }
	}


	/// <summary>Gets the box of the unit, for tests.</summary>
	internal ComboBox _UnitBox
	{
		get { return _ComboUnit; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the body, for tests.</summary>
	internal SqlEditor _BodyBox
	{
		get { return _Body; }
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
		get { return _GetDefinition().GetError(_Original); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _GetDefinition().GetStatements(_Original);
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		MySqlBaseEventDefinition definition = _GetDefinition();
		await _Catalog.ExecuteInDatabaseAsync(_Database, statements, cancellationToken);
		_Loaded = await MySqlBaseEventDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, MySqlBaseKinds.Event, _Original?.Name);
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


	/// <summary>Handles the CheckedChanged event of the options of the schedule.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Radio_CheckedChanged(object? sender, EventArgs e)
	{
		_UpdateSchedule();
		_OnInputChanged();
	}
}
