namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQLite triggers (New › Trigger…, Properties… of a trigger).</summary>
/// <remarks><para>Pages: "General" (name, table, timing, event, columns of UPDATE OF, condition) and "Statements" (the body
///          between BEGIN and END).</para>
///          <para>Tables have BEFORE and AFTER triggers, views INSTEAD OF triggers. SQLite cannot change triggers: a changed trigger
///          is dropped and created again in one transaction.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TriggerEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Table or view.</summary>
	private readonly SqliteTableItem _Table;

	/// <summary>Folder that holds the triggers of the table, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Names of the existing triggers of the table.</summary>
	private readonly HashSet<string> _UsedNames;

	/// <summary>Definition of the trigger in the database, NULL for a new trigger.</summary>
	private SqliteTriggerDefinition? _Original;

	/// <summary>Determines if the trigger is temporary; it is kept as it is.</summary>
	private readonly bool _Temporary;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Statements" page.</summary>
	private readonly CatalogEditorPage _PageBody;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Timing.</summary>
	private readonly ComboBox _ComboTiming = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Event.</summary>
	private readonly ComboBox _ComboEvent = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Columns of UPDATE OF.</summary>
	private readonly CheckedListBox _ListColumns = new() { CheckOnClick = true, IntegralHeight = false, Height = 96 };

	/// <summary>Condition.</summary>
	private readonly SqlEditor _When = new() { Multiline = true, WordWrap = true, BorderStyle = BorderStyle.FixedSingle, Height = 64 };

	/// <summary>Statements.</summary>
	private readonly SqlEditor _Body = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Timings that the combo box offers.</summary>
	private readonly SqliteTriggerTiming[] _Timings;

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="columnNames">Column names of the table.</param>
	/// <param name="folder">Folder that holds the triggers of the table, NULL if unknown.</param>
	/// <param name="usedNames">Names of the existing triggers of the table; a new trigger gets another name.</param>
	/// <param name="original">Definition of the existing trigger, NULL for a new trigger.</param>
	/// <param name="context">Context of the command.</param>
	internal _TriggerEditor(SqliteTableItem table, string[] columnNames, CatalogFolder? folder, IEnumerable<string> usedNames, SqliteTriggerDefinition? original,
							CatalogCommandContext context)
	{
		ListCommands.Attach(_ListColumns);
		_Table = table;
		_Folder = folder;
		_UsedNames = new(usedNames, StringComparer.OrdinalIgnoreCase);
		_Original = original;
		_Temporary = (original?.IsTemporary ?? false);

		Title = ((original is null) ? "sqlite:trigger.title.new".LookUp("New Trigger on $TABLE", ("TABLE", table.Name))
									: "sqlite:trigger.title.properties".LookUp("Trigger Properties: $NAME", ("NAME", original.Name)));

		_Timings = ((table.Kind == CatalogKind.View) ? [SqliteTriggerTiming.INSTEAD_OF] : [SqliteTriggerTiming.BEFORE, SqliteTriggerTiming.AFTER]);
		if((original is not null) && (!_Timings.Contains(original.Timing))) { _Timings = [.. _Timings, original.Timing]; }
		foreach(SqliteTriggerTiming i in _Timings) { _ComboTiming.Items.Add(_GetText(i)); }
		_ComboEvent.Items.AddRange(["DELETE", "INSERT", "UPDATE"]);
		_ListColumns.Items.AddRange(columnNames);

		_PageGeneral = new("sqlite:trigger.page.general".LookUp("General"));
		_PageGeneral.AddField("sqlite:trigger.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField((table.Kind == CatalogKind.View) ? "sqlite:trigger.view".LookUp("View:") : "sqlite:trigger.table".LookUp("Table:"), _TextTable);
		_PageGeneral.AddField("sqlite:trigger.timing".LookUp("&Timing:"), _ComboTiming);
		_PageGeneral.AddField("sqlite:trigger.event".LookUp("E&vent:"), _ComboEvent);
		_PageGeneral.AddField("sqlite:trigger.columns".LookUp("&Columns:"), _ListColumns);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "sqlite:trigger.columnshint".LookUp("UPDATE only; if no column is checked, every update fires the trigger.") });
		_PageGeneral.AddField("sqlite:trigger.when".LookUp("&When:"), _When, true);
		context.Configure(_When);
		_When.CompletionPrefix = ("SELECT * FROM " + table.QualifiedName + " AS NEW, " + table.QualifiedName + " AS OLD WHERE ");

		_PageBody = new("sqlite:trigger.page.body".LookUp("Statements"));
		_PageBody.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									 Text = "sqlite:trigger.bodyhint".LookUp("Statements between BEGIN and END, each terminated by a semicolon. NEW and OLD refer to the row.") });
		_PageBody.AddFill(_Body);
		context.Configure(_Body);

		Pages = [_PageGeneral, _PageBody];

		_Fill(original ?? new SqliteTriggerDefinition(_SqliteObjects._GetSchema(table), table.Name)
						  { Name = _GetNewName(), Timing = _Timings[0], Event = SqliteTriggerEvent.INSERT });

		_TextName.TextChanged += _Input_Changed;
		_ComboTiming.SelectedIndexChanged += _Input_Changed;
		_ComboEvent.SelectedIndexChanged += _Input_Changed;
		_ListColumns.ItemCheck += _ListColumns_ItemCheck;
		_When.TextChanged += _Input_Changed;
		_Body.TextChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a timing.</summary>
	/// <param name="timing">Timing.</param>
	/// <returns>Returns the SQL keywords.</returns>
	private static string _GetText(SqliteTriggerTiming timing)
	{
		return timing switch
		{
			SqliteTriggerTiming.AFTER => "AFTER",
			SqliteTriggerTiming.INSTEAD_OF => "INSTEAD OF",
			_ => "BEFORE"
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a name for a new trigger that is not used by the table.</summary>
	/// <returns>Returns "tr_table", with a number if the table has such a trigger.</returns>
	private string _GetNewName()
	{
		string rval = ("tr_" + _Table.Name);
		for(int i = 2; _UsedNames.Contains(rval); i++) { rval = ("tr_" + _Table.Name + "_" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(SqliteTriggerDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = _Table.Name;
			_ComboTiming.SelectedIndex = Math.Max(0, Array.IndexOf(_Timings, definition.Timing));
			_ComboEvent.SelectedIndex = (int) definition.Event;
			for(int i = 0; i < _ListColumns.Items.Count; i++)
			{
				_ListColumns.SetItemChecked(i, definition.UpdateColumns.Contains((string) _ListColumns.Items[i], StringComparer.OrdinalIgnoreCase));
			}
			_When.Text = (definition.When ?? string.Empty);
			_Body.Text = definition.Body;
		}
		finally { _Filling = false; }
		_UpdateColumns();
	}


	/// <summary>Enables the column list for UPDATE triggers.</summary>
	private void _UpdateColumns()
	{
		_ListColumns.Enabled = (_ComboEvent.SelectedIndex == (int) SqliteTriggerEvent.UPDATE);
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private SqliteTriggerDefinition _GetDefinition()
	{
		SqliteTriggerDefinition rval = new(_SqliteObjects._GetSchema(_Table), _Table.Name)
		{
			Name = _TextName.Text.Trim(),
			IsTemporary = _Temporary,
			Timing = _Timings[Math.Max(0, _ComboTiming.SelectedIndex)],
			Event = (SqliteTriggerEvent) Math.Max(0, _ComboEvent.SelectedIndex),
			When = (string.IsNullOrWhiteSpace(_When.Text) ? null : _When.Text.Trim()),
			Body = _Body.Text
		};
		if(rval.Event == SqliteTriggerEvent.UPDATE) { rval.UpdateColumns.AddRange(_ListColumns.CheckedItems.Cast<string>()); }

		return rval;
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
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


	/// <summary>Gets the timing combo box, for tests.</summary>
	internal ComboBox _TimingBox
	{
		get { return _ComboTiming; }
	}


	/// <summary>Gets the event combo box, for tests.</summary>
	internal ComboBox _EventBox
	{
		get { return _ComboEvent; }
	}


	/// <summary>Gets the column list, for tests.</summary>
	internal CheckedListBox _ColumnsBox
	{
		get { return _ListColumns; }
	}


	/// <summary>Gets the condition editor, for tests.</summary>
	internal SqlEditor _WhenBox
	{
		get { return _When; }
	}


	/// <summary>Gets the statements editor, for tests.</summary>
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
		get { return _GetDefinition().Error; }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _GetDefinition().GetStatements(_Original);
	}


	/// <inheritdoc/>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return _Table.Catalog.ExecuteScriptAsync(statements, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		SqliteTriggerDefinition d = _GetDefinition();
		_Original = SqliteTriggerDefinition.Parse(d.GetCreateStatement(), (d.IsTemporary ? "temp" : d.Schema));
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

	/// <summary>Handles the changes of the input fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		_OnInputChanged();
	}


	/// <summary>Handles the ItemCheck event of the column list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The checked items change after the event, so the change is reported afterwards.</remarks>
	private void _ListColumns_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_Filling) { return; }

		if(_ListColumns.IsHandleCreated) { _ListColumns.BeginInvoke(_OnInputChanged); } else { _OnInputChanged(); }
	}
}
