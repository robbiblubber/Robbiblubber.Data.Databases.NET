namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL triggers (New › Trigger… and Properties… of a trigger).</summary>
/// <remarks><para>Pages: "General" (name, table, timing, level, events, columns of UPDATE OF, comment), "Function" (trigger
///          function, arguments, transition tables) and "Condition" (WHEN).</para>
///          <para>The name and the comment are changed with ALTER TRIGGER and COMMENT; any other change drops the trigger and creates
///          it again, and a disabled trigger stays disabled. Constraint triggers and triggers of partitions that come from the
///          partitioned table are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TriggerEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema of the table, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Name of the table or view, unquoted.</summary>
	private readonly string _TableName;

	/// <summary>Determines if the trigger belongs to a view.</summary>
	private readonly bool _View;

	/// <summary>Folder that holds the trigger, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the trigger in the database, NULL for a new trigger.</summary>
	private PostgreSqlTriggerDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlTriggerDefinition? _Loaded = null;

	/// <summary>Timings offered, in the order of the timing field.</summary>
	private readonly PostgreSqlTriggerTiming[] _Timings;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Function" page.</summary>
	private readonly CatalogEditorPage _PageFunction;

	/// <summary>"Condition" page.</summary>
	private readonly CatalogEditorPage _PageCondition;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Timing.</summary>
	private readonly ComboBox _ComboTiming = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Level: for each row or for each statement.</summary>
	private readonly ComboBox _ComboLevel = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"INSERT" check box.</summary>
	private readonly CheckBox _CheckInsert = new() { AutoSize = true, Text = "INSERT" };

	/// <summary>"UPDATE" check box.</summary>
	private readonly CheckBox _CheckUpdate = new() { AutoSize = true, Text = "UPDATE" };

	/// <summary>"DELETE" check box.</summary>
	private readonly CheckBox _CheckDelete = new() { AutoSize = true, Text = "DELETE" };

	/// <summary>"TRUNCATE" check box.</summary>
	private readonly CheckBox _CheckTruncate = new() { AutoSize = true, Text = "TRUNCATE" };

	/// <summary>Columns of UPDATE OF.</summary>
	private readonly CheckedListBox _ListColumns = new() { CheckOnClick = true, IntegralHeight = false, Height = 96 };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Note on the "General" page.</summary>
	private readonly Label _LabelNote = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Trigger function.</summary>
	private readonly ComboBox _ComboFunction = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Arguments.</summary>
	private readonly TextBox _TextArguments = new();

	/// <summary>Name of the transition table with the old rows.</summary>
	private readonly TextBox _TextOldTable = new();

	/// <summary>Name of the transition table with the new rows.</summary>
	private readonly TextBox _TextNewTable = new();

	/// <summary>Condition.</summary>
	private readonly SqlEditor _When = new() { Multiline = true, WordWrap = true, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema of the table, unquoted.</param>
	/// <param name="table">Table or view, unquoted.</param>
	/// <param name="view">Determines if the trigger belongs to a view.</param>
	/// <param name="columnNames">Columns of the table, unquoted.</param>
	/// <param name="functions">Trigger functions offered, as they are written in SQL.</param>
	/// <param name="folder">Folder that holds the trigger, NULL if unknown.</param>
	/// <param name="usedNames">Names of the triggers of the table; a new trigger gets another name.</param>
	/// <param name="original">Definition of the existing trigger, NULL for a new trigger.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _TriggerEditor(ICatalog catalog, string schema, string table, bool view, string[] columnNames, IEnumerable<string> functions, CatalogFolder? folder,
							IEnumerable<string> usedNames, PostgreSqlTriggerDefinition? original, CatalogCommandContext? context)
	{
		ListCommands.Attach(_ListColumns);
		_Catalog = catalog;
		_Schema = schema;
		_TableName = table;
		_View = view;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "postgresql:trigger.title.new".LookUp("New Trigger on $table", ("table", table))
									: "postgresql:trigger.title.properties".LookUp("Trigger Properties: $name", ("name", original.Name)));

		_Timings = (view ? [PostgreSqlTriggerTiming.INSTEAD_OF, PostgreSqlTriggerTiming.BEFORE, PostgreSqlTriggerTiming.AFTER]
						 : [PostgreSqlTriggerTiming.BEFORE, PostgreSqlTriggerTiming.AFTER]);
		if((original is not null) && (!_Timings.Contains(original.Timing))) { _Timings = [.. _Timings, original.Timing]; }
		foreach(PostgreSqlTriggerTiming i in _Timings) { _ComboTiming.Items.Add(_GetText(i)); }
		_ComboLevel.Items.AddRange(["postgresql:trigger.row".LookUp("For each row"), "postgresql:trigger.statement".LookUp("For each statement")]);
		_ListColumns.Items.AddRange(columnNames);
		_ComboFunction.Items.AddRange(functions.ToArray());

		_PageGeneral = new("postgresql:trigger.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:trigger.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField(view ? "postgresql:trigger.view".LookUp("View:") : "postgresql:trigger.table".LookUp("Table:"), _TextTable);
		_PageGeneral.AddField("postgresql:trigger.timing".LookUp("&Timing:"), _ComboTiming);
		_PageGeneral.AddField("postgresql:trigger.level".LookUp("&Level:"), _ComboLevel);
		FlowLayoutPanel events = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
		events.Controls.AddRange([_CheckInsert, _CheckUpdate, _CheckDelete, _CheckTruncate]);
		_PageGeneral.AddField("postgresql:trigger.events".LookUp("Events:"), events);
		_PageGeneral.AddField("postgresql:trigger.columns".LookUp("&Columns:"), _ListColumns);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:trigger.columnshint".LookUp("UPDATE only; if no column is checked, every update fires the trigger.") });
		_PageGeneral.AddField("postgresql:trigger.comment".LookUp("C&omment:"), _TextComment);
		_PageGeneral.AddFooter(_LabelNote);

		_PageFunction = new("postgresql:trigger.page.function".LookUp("Function"));
		_PageFunction.AddField("postgresql:trigger.function".LookUp("&Function:"), _ComboFunction);
		_PageFunction.AddField("postgresql:trigger.arguments".LookUp("&Arguments:"), _TextArguments);
		_PageFunction.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:trigger.argumentshint".LookUp("Constants separated by commas; the function reads them from TG_ARGV.") });
		_PageFunction.AddField("postgresql:trigger.oldtable".LookUp("&Old rows as:"), _TextOldTable);
		_PageFunction.AddField("postgresql:trigger.newtable".LookUp("N&ew rows as:"), _TextNewTable);
		_PageFunction.AddField(string.Empty, new Label { AutoSize = true,
														  Text = "postgresql:trigger.transitionhint".LookUp("Transition tables (REFERENCING) of AFTER triggers; the function reads all changed rows from them.") });

		_PageCondition = new("postgresql:trigger.page.condition".LookUp("Condition"));
		_PageCondition.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
										  Text = "postgresql:trigger.whenhint".LookUp("The trigger fires only if this condition is true. NEW and OLD refer to the row. Leave it empty to fire always.") });
		_PageCondition.AddFill(_When);
		context?.Configure(_When);
		string qualified = (PostgreSqlLanguage.Instance.QuoteIdentifier(schema) + "." + PostgreSqlLanguage.Instance.QuoteIdentifier(table));
		_When.CompletionPrefix = ("SELECT * FROM " + qualified + " AS NEW, " + qualified + " AS OLD WHERE ");

		Pages = [_PageGeneral, _PageFunction, _PageCondition];

		_Fill(original ?? new PostgreSqlTriggerDefinition(schema, table, _PostgreSqlEditors._GetNewName(("tr_" + table), usedNames), view)
						  {
							  Timing = _Timings[0],
							  ForEachRow = true,
							  Events = PostgreSqlTriggerEvents.INSERT,
							  Function = (_ComboFunction.Items.Count > 0) ? (string) _ComboFunction.Items[0]! : string.Empty
						  });
		_SetReadOnly();

		foreach(Control i in new Control[] { _TextName, _TextComment, _ComboFunction, _TextArguments, _TextOldTable, _TextNewTable, _When }) { i.TextChanged += _Input_Changed; }
		foreach(CheckBox i in new[] { _CheckInsert, _CheckUpdate, _CheckDelete, _CheckTruncate }) { i.CheckedChanged += _Input_Changed; }
		_ComboTiming.SelectedIndexChanged += _ComboTiming_SelectedIndexChanged;
		_ComboLevel.SelectedIndexChanged += _Input_Changed;
		_ListColumns.ItemCheck += _ListColumns_ItemCheck;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new trigger of a table or view.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _PostgreSqlEditors._GetFolderAsync(table, CatalogKind.Trigger, context.CancellationToken);
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, context.CancellationToken);
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();
		IReadOnlyList<string> functions = await PostgreSqlTriggerDefinition.GetFunctionsAsync(table.Catalog, context.CancellationToken);

		using _TriggerEditor editor = new(table.Catalog, table.Schema, table.Name, (table.RelationKind == "v"), columns, functions, folder, names, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a trigger.</summary>
	/// <param name="trigger">Trigger.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the trigger no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlObjectItem trigger, CatalogCommandContext context)
	{
		PostgreSqlTableItem table = (_PostgreSqlEditors._GetOwner(trigger) ?? throw new InvalidOperationException("The trigger has no table."));
		PostgreSqlTriggerDefinition original = (await PostgreSqlTriggerDefinition.LoadAsync(trigger.Catalog, table.Schema, table.Name, trigger.Name, context.CancellationToken)
												?? throw new InvalidOperationException("postgresql:trigger.missing".LookUp("The trigger $name no longer exists.", ("name", trigger.QualifiedName))));
		string[] columns = (await table.GetColumnsAsync(context.CancellationToken)).Select(m => m.Name).ToArray();
		List<string> functions = [.. await PostgreSqlTriggerDefinition.GetFunctionsAsync(table.Catalog, context.CancellationToken)];
		if(!functions.Contains(original.Function)) { functions.Add(original.Function); }

		using _TriggerEditor editor = new(table.Catalog, table.Schema, table.Name, original.IsView, columns, functions, (trigger.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a timing.</summary>
	/// <param name="timing">Timing.</param>
	/// <returns>Returns the keyword.</returns>
	private static string _GetText(PostgreSqlTriggerTiming timing)
	{
		return timing switch
		{
			PostgreSqlTriggerTiming.AFTER => "AFTER",
			PostgreSqlTriggerTiming.INSTEAD_OF => "INSTEAD OF",
			_ => "BEFORE"
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlTriggerDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = definition.QualifiedTable;
			_ComboTiming.SelectedIndex = Math.Max(0, Array.IndexOf(_Timings, definition.Timing));
			_ComboLevel.SelectedIndex = (definition.ForEachRow ? 0 : 1);
			_CheckInsert.Checked = definition.Events.HasFlag(PostgreSqlTriggerEvents.INSERT);
			_CheckUpdate.Checked = definition.Events.HasFlag(PostgreSqlTriggerEvents.UPDATE);
			_CheckDelete.Checked = definition.Events.HasFlag(PostgreSqlTriggerEvents.DELETE);
			_CheckTruncate.Checked = definition.Events.HasFlag(PostgreSqlTriggerEvents.TRUNCATE);
			for(int i = 0; i < _ListColumns.Items.Count; i++)
			{
				_ListColumns.SetItemChecked(i, definition.UpdateColumns.Contains((string) _ListColumns.Items[i], StringComparer.Ordinal));
			}
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_ComboFunction.Text = definition.Function;
			_TextArguments.Text = (definition.Arguments ?? string.Empty);
			_TextOldTable.Text = (definition.OldTable ?? string.Empty);
			_TextNewTable.Text = (definition.NewTable ?? string.Empty);
			_When.Text = (definition.When ?? string.Empty);

			_LabelNote.Text = ((_Original?.ReadOnlyReason is string reason) ? reason
							   : (_Original is null) ? string.Empty
							   : "postgresql:trigger.rebuildhint".LookUp("Changes other than the name and the comment drop the trigger and create it again."));
		}
		finally { _Filling = false; }
		_UpdateColumns();
	}


	/// <summary>Enables the columns of UPDATE OF if the trigger fires on UPDATE.</summary>
	private void _UpdateColumns()
	{
		_ListColumns.Enabled = ((!IsReadOnly) && _CheckUpdate.Checked);
	}


	/// <summary>Makes the controls read-only if the trigger cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		_TextName.ReadOnly = _TextComment.ReadOnly = _TextArguments.ReadOnly = _TextOldTable.ReadOnly = _TextNewTable.ReadOnly = _When.ReadOnly = true;
		_PostgreSqlEditors._Lock(_ComboFunction, _ComboFunction.Text);
		_ComboTiming.Enabled = _ComboLevel.Enabled = _ListColumns.Enabled = false;
		_CheckInsert.Enabled = _CheckUpdate.Enabled = _CheckDelete.Enabled = _CheckTruncate.Enabled = false;
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	/// <remarks>The definition of an existing trigger is a copy of the original, so its enabled state is kept.</remarks>
	private PostgreSqlTriggerDefinition _GetDefinition()
	{
		PostgreSqlTriggerDefinition rval = (_Original?.Clone() ?? new PostgreSqlTriggerDefinition(_Schema, _TableName, string.Empty, _View));
		rval.Name = _TextName.Text.Trim();
		rval.Timing = _Timings[Math.Max(0, _ComboTiming.SelectedIndex)];
		rval.ForEachRow = (_ComboLevel.SelectedIndex != 1);
		rval.Events = ((_CheckInsert.Checked ? PostgreSqlTriggerEvents.INSERT : PostgreSqlTriggerEvents.NONE) |
					   (_CheckUpdate.Checked ? PostgreSqlTriggerEvents.UPDATE : PostgreSqlTriggerEvents.NONE) |
					   (_CheckDelete.Checked ? PostgreSqlTriggerEvents.DELETE : PostgreSqlTriggerEvents.NONE) |
					   (_CheckTruncate.Checked ? PostgreSqlTriggerEvents.TRUNCATE : PostgreSqlTriggerEvents.NONE));
		rval.UpdateColumns.Clear();
		if(_CheckUpdate.Checked) { rval.UpdateColumns.AddRange(_ListColumns.CheckedItems.Cast<string>()); }
		rval.When = _PostgreSqlEditors._NullIfEmpty(_When.Text.ReplaceLineEndings("\n").Trim());
		rval.Function = _ComboFunction.Text.Trim();
		rval.Arguments = _PostgreSqlEditors._NullIfEmpty(_TextArguments.Text.Trim());
		rval.OldTable = _PostgreSqlEditors._NullIfEmpty(_TextOldTable.Text.Trim());
		rval.NewTable = _PostgreSqlEditors._NullIfEmpty(_TextNewTable.Text.Trim());
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));

		return rval;
	}


	/// <summary>Updates the columns and raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		_UpdateColumns();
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


	/// <summary>Gets the timing field, for tests.</summary>
	internal ComboBox _TimingBox
	{
		get { return _ComboTiming; }
	}


	/// <summary>Gets the level field, for tests.</summary>
	internal ComboBox _LevelBox
	{
		get { return _ComboLevel; }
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


	/// <summary>Gets the "DELETE" check box, for tests.</summary>
	internal CheckBox _DeleteBox
	{
		get { return _CheckDelete; }
	}


	/// <summary>Gets the "TRUNCATE" check box, for tests.</summary>
	internal CheckBox _TruncateBox
	{
		get { return _CheckTruncate; }
	}


	/// <summary>Gets the columns of UPDATE OF, for tests.</summary>
	internal CheckedListBox _ColumnsBox
	{
		get { return _ListColumns; }
	}


	/// <summary>Gets the function field, for tests.</summary>
	internal ComboBox _FunctionBox
	{
		get { return _ComboFunction; }
	}


	/// <summary>Gets the arguments field, for tests.</summary>
	internal TextBox _ArgumentsBox
	{
		get { return _TextArguments; }
	}


	/// <summary>Gets the field of the transition table with the new rows, for tests.</summary>
	internal TextBox _NewTableBox
	{
		get { return _TextNewTable; }
	}


	/// <summary>Gets the condition, for tests.</summary>
	internal SqlEditor _WhenBox
	{
		get { return _When; }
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
	/// <remarks>The statements are executed in one transaction; then the trigger is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlTriggerDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlTriggerDefinition.LoadAsync(_Catalog, definition.Schema, definition.Table, definition.Name, cancellationToken);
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
		_OnInputChanged();
	}


	/// <summary>Handles the SelectedIndexChanged event of the timing: on views, INSTEAD OF selects "for each row" and the other
	///          timings "for each statement".</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboTiming_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_View && (!_Filling) && (_ComboTiming.SelectedIndex >= 0))
		{
			_ComboLevel.SelectedIndex = ((_Timings[_ComboTiming.SelectedIndex] == PostgreSqlTriggerTiming.INSTEAD_OF) ? 0 : 1);
		}
		_OnInputChanged();
	}


	/// <summary>Handles the ItemCheck event of the columns.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The checked items change after the event, so the change is reported afterwards.</remarks>
	private void _ListColumns_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_Filling) { return; }

		if(_ListColumns.IsHandleCreated) { _ListColumns.BeginInvoke(_OnInputChanged); } else { _OnInputChanged(); }
	}
}
