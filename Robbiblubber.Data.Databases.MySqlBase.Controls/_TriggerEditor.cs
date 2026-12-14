namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of triggers of the MySQL family (New › Trigger… of a table, Properties… of a
///          trigger).</summary>
/// <remarks><para>Pages: "General" (name, table, timing, event, definer) and "Body".</para>
///          <para>Triggers cannot be changed; the editor drops the trigger and creates it again, or replaces it on MariaDB
///          (<see cref="MySqlBaseTriggerDefinition.GetStatements"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TriggerEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Database, unquoted.</summary>
	private readonly string _Database;

	/// <summary>Table, unquoted.</summary>
	private readonly string _TableName;

	/// <summary>Folder that holds the trigger, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the trigger in the database, NULL for a new trigger.</summary>
	private MySqlBaseTriggerDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseTriggerDefinition? _Loaded = null;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Timing.</summary>
	private readonly ComboBox _ComboTiming = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Event.</summary>
	private readonly ComboBox _ComboEvent = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Definer.</summary>
	private readonly TextBox _TextDefiner = new();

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
	/// <param name="table">Table, unquoted.</param>
	/// <param name="folder">Folder that holds the trigger, NULL if unknown.</param>
	/// <param name="usedNames">Names of the triggers of the table; a new trigger gets another name.</param>
	/// <param name="original">Definition of the existing trigger, NULL for a new trigger.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _TriggerEditor(MySqlBaseCatalog catalog, string database, string table, CatalogFolder? folder, IEnumerable<string> usedNames, MySqlBaseTriggerDefinition? original,
							CatalogCommandContext? context)
	{
		_Catalog = catalog;
		_Database = database;
		_TableName = table;
		_Folder = folder;
		_Original = original;
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);

		Title = ((original is null) ? "mysqlbase:trigger.title.new".LookUp("New Trigger on $table", ("table", table))
									: "mysqlbase:trigger.title.properties".LookUp("Trigger Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("mysqlbase:trigger.page.general".LookUp("General"));
		general.AddField("mysqlbase:trigger.name".LookUp("&Name:"), _TextName);
		general.AddField("mysqlbase:trigger.table".LookUp("Table:"), _TextTable);
		_ComboTiming.Items.AddRange([MySqlBaseTriggerDefinition.BEFORE, MySqlBaseTriggerDefinition.AFTER]);
		general.AddField("mysqlbase:trigger.timing".LookUp("&Timing:"), _ComboTiming);
		_ComboEvent.Items.AddRange([MySqlBaseTriggerDefinition.INSERT, MySqlBaseTriggerDefinition.UPDATE, MySqlBaseTriggerDefinition.DELETE]);
		general.AddField("mysqlbase:trigger.event".LookUp("&Event:"), _ComboEvent);
		general.AddField("mysqlbase:trigger.definer".LookUp("&Definer:"), _TextDefiner);
		general.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
												   Text = "mysqlbase:definer.hint".LookUp("user@host, for example app@localhost; empty for the current user.") });
		general.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(3, 8, 3, 3),
												   Text = "mysqlbase:trigger.bodyhint".LookUp("The body runs for each row: NEW is the new row (INSERT, UPDATE), OLD the old row (UPDATE, DELETE). A BEFORE trigger can change NEW with SET NEW.column = ….") });
		if(original is not null)
		{
			general.AddFooter(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 4),
										  Text = (maria ? "mysqlbase:trigger.replacehint".LookUp("Changes replace the trigger; a renamed trigger is dropped and created again.")
														: "mysqlbase:trigger.recreatehint".LookUp("Changes drop the trigger and create it again; it then runs after the other triggers for the same timing and event.")) });
		}

		CatalogEditorPage body = new("mysqlbase:trigger.page.body".LookUp("Body"));
		body.AddFill(_Body);
		context?.Configure(_Body);

		Pages = [general, body];

		_Fill(original ?? new MySqlBaseTriggerDefinition(catalog, database, table, _MySqlBaseEditors._GetNewName("trg_" + table, usedNames))
						  { Body = "BEGIN\r\n    -- SET NEW.column_name = …;\r\nEND" });

		foreach(Control i in new Control[] { _TextName, _TextDefiner, _Body }) { i.TextChanged += _Input_Changed; }
		foreach(ComboBox i in new[] { _ComboTiming, _ComboEvent }) { i.SelectedIndexChanged += _Input_Changed; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new trigger of a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _MySqlBaseEditors._GetFolderAsync(table, CatalogKind.Trigger, context.CancellationToken));
		IReadOnlyList<string> names = await _MySqlBaseEditors._GetNamesAsync(folder, context.CancellationToken);

		using _TriggerEditor editor = new(table.Catalog, table.Database, table.Name, folder, names, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a trigger.</summary>
	/// <param name="trigger">Trigger.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the trigger no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseObjectItem trigger, CatalogCommandContext context)
	{
		MySqlBaseTriggerDefinition original = (await MySqlBaseTriggerDefinition.LoadAsync(trigger.Catalog, trigger.Database, trigger.Name, context.CancellationToken)
											   ?? throw new InvalidOperationException("mysqlbase:trigger.missing".LookUp("The trigger $name no longer exists.", ("name", trigger.QualifiedName))));

		using _TriggerEditor editor = new((MySqlBaseCatalog) trigger.Catalog, original.Database, original.Table, (trigger.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(MySqlBaseTriggerDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = definition.QualifiedTable;
			_ComboTiming.SelectedItem = (_ComboTiming.Items.Cast<string>().FirstOrDefault(m => m == definition.Timing) ?? MySqlBaseTriggerDefinition.BEFORE);
			_ComboEvent.SelectedItem = (_ComboEvent.Items.Cast<string>().FirstOrDefault(m => m == definition.Event) ?? MySqlBaseTriggerDefinition.INSERT);
			_TextDefiner.Text = (definition.Definer ?? string.Empty);
			_Body.Text = definition.Body.ReplaceLineEndings("\r\n");
			_Body.CompletionPrefix = definition.CompletionPrefix;
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition that the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private MySqlBaseTriggerDefinition _GetDefinition()
	{
		return new MySqlBaseTriggerDefinition(_Catalog, _Database, _TableName, _TextName.Text.Trim())
		{
			Timing = ((_ComboTiming.SelectedItem as string) ?? MySqlBaseTriggerDefinition.BEFORE),
			Event = ((_ComboEvent.SelectedItem as string) ?? MySqlBaseTriggerDefinition.INSERT),
			Definer = _MySqlBaseEditors._NullIfEmpty(_TextDefiner.Text),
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


	/// <summary>Gets the box of the timing, for tests.</summary>
	internal ComboBox _TimingBox
	{
		get { return _ComboTiming; }
	}


	/// <summary>Gets the box of the event, for tests.</summary>
	internal ComboBox _EventBox
	{
		get { return _ComboEvent; }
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
		MySqlBaseTriggerDefinition definition = _GetDefinition();
		await _Catalog.ExecuteInDatabaseAsync(_Database, statements, cancellationToken);
		_Loaded = await MySqlBaseTriggerDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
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

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		if(sender is ComboBox) { _Body.CompletionPrefix = _GetDefinition().CompletionPrefix; }
		_OnInputChanged();
	}
}
