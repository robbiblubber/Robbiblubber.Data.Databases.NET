namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle DML triggers (New › Trigger… of tables and views, and Properties… of a
///          trigger).</summary>
/// <remarks><para>The page "General" has the name, the schema, the table, the timing, the events with the columns of UPDATE OF,
///          FOR EACH ROW, the correlation names, the condition (WHEN) and the state; the page "Body" has the PL/SQL block.</para>
///          <para>Changes are written with CREATE OR REPLACE TRIGGER, a changed state alone with ALTER TRIGGER … ENABLE or
///          DISABLE; the trigger is renamed last. Compound triggers, triggers on schemas and databases and some others are
///          shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TriggerEditor: _DefinitionEditor<OracleTriggerDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Owner of the table.</summary>
	private readonly string _TableOwner;

	/// <summary>Table or view.</summary>
	private readonly string _Table;

	/// <summary>Determines if the trigger belongs to a view.</summary>
	private readonly bool _IsView;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Timing.</summary>
	private readonly ComboBox _ComboTiming = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"Insert" check box.</summary>
	private readonly CheckBox _CheckInsert = new() { AutoSize = true, Text = "INSERT" };

	/// <summary>"Update" check box.</summary>
	private readonly CheckBox _CheckUpdate = new() { AutoSize = true, Text = "UPDATE" };

	/// <summary>"Delete" check box.</summary>
	private readonly CheckBox _CheckDelete = new() { AutoSize = true, Text = "DELETE" };

	/// <summary>Columns of UPDATE OF.</summary>
	private readonly SqlTextField _TextColumns;

	/// <summary>"For each row" check box.</summary>
	private readonly CheckBox _CheckRow = new() { AutoSize = true };

	/// <summary>Correlation name of the old row.</summary>
	private readonly TextBox _TextOld = new();

	/// <summary>Correlation name of the new row.</summary>
	private readonly TextBox _TextNew = new();

	/// <summary>Condition.</summary>
	private readonly SqlTextField _TextWhen;

	/// <summary>"Enabled" check box.</summary>
	private readonly CheckBox _CheckEnabled = new() { AutoSize = true };

	/// <summary>PL/SQL block.</summary>
	private readonly SqlEditor _Body;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="tableOwner">Owner of the table; a new trigger belongs to it.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="isView">Determines if the trigger belongs to a view.</param>
	/// <param name="folder">Folder that holds the trigger, NULL if unknown.</param>
	/// <param name="usedNames">Names of the triggers of the folder; a new trigger gets another name.</param>
	/// <param name="original">Definition of the existing trigger, NULL for a new trigger.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the editor of the body.</param>
	internal _TriggerEditor(ICatalog catalog, string tableOwner, string table, bool isView, CatalogFolder? folder, IEnumerable<string> usedNames, OracleTriggerDefinition? original,
							CatalogCommandContext? context): base(catalog, folder, CatalogKind.Trigger, original)
	{
		_TableOwner = tableOwner;
		_Table = table;
		_IsView = isView;
		_Body = _OracleEditors._CreateSqlEditor(context);
		string qualified = (_OracleEditors._GetTypedName(tableOwner) + "." + _OracleEditors._GetTypedName(table));
		_TextColumns = _OracleEditors._CreateSqlField(context, () => SqlCompletionPrefix.Condition(qualified));
		_TextWhen = _OracleEditors._CreateSqlField(context, () => SqlCompletionPrefix.Rows(qualified, _Alias(_TextNew, "NEW"), _Alias(_TextOld, "OLD")));
		Title = ((original is null) ? "oracle:trigger.title.new".LookUp("New Trigger")
									: "oracle:trigger.title.properties".LookUp("Trigger Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:editor.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("oracle:trigger.table".LookUp("Table:"), _TextTable);
		_ComboTiming.Items.AddRange(isView ? [OracleTriggerDefinition.INSTEAD_OF] : [OracleTriggerDefinition.BEFORE, OracleTriggerDefinition.AFTER]);
		general.AddField("oracle:trigger.timing".LookUp("&Timing:"), _ComboTiming);
		FlowLayoutPanel events = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		events.Controls.AddRange([_CheckInsert, _CheckUpdate, _CheckDelete]);
		general.AddField("oracle:trigger.events".LookUp("Events:"), events);
		general.AddField("oracle:trigger.columns".LookUp("Update &of columns:"), _TextColumns);
		_OracleEditors._AddHint(general, "oracle:trigger.columnshint".LookUp("Columns separated by commas; empty for all columns."));
		_CheckRow.Text = "oracle:trigger.row".LookUp("&For each row");
		general.AddField(string.Empty, _CheckRow);
		general.AddField("oracle:trigger.old".LookUp("Old row &as:"), _TextOld);
		general.AddField("oracle:trigger.new".LookUp("New ro&w as:"), _TextNew);
		general.AddField("oracle:trigger.when".LookUp("&Condition (WHEN):"), _TextWhen);
		_OracleEditors._AddHint(general, "oracle:trigger.whenhint".LookUp("Only for row triggers on tables; the rows are written without colon, for example NEW.ID > 0."));
		_CheckEnabled.Text = "oracle:trigger.enabled".LookUp("&Enabled");
		general.AddField(string.Empty, _CheckEnabled);
		_OracleEditors._AddFooter(general, original?.ReadOnlyReason);

		CatalogEditorPage body = new("oracle:trigger.page.body".LookUp("Body"));
		body.AddFill(_Body);
		Pages = [general, body];

		_Show(original ?? new OracleTriggerDefinition(tableOwner, _OracleEditors._GetNewName("NEW_TRIGGER", usedNames), tableOwner, table, isView));
		if(IsReadOnly)
		{
			foreach(TextBoxBase i in new TextBoxBase[] { _TextName, _TextColumns, _TextOld, _TextNew, _TextWhen }) { i.ReadOnly = true; }
			_Body.ReadOnly = true;
			_ComboTiming.Enabled = _CheckInsert.Enabled = _CheckUpdate.Enabled = _CheckDelete.Enabled = _CheckRow.Enabled = _CheckEnabled.Enabled = false;
		}
		else if(isView) { _CheckRow.Enabled = false; }

		_Watch(_TextName, _ComboTiming, _CheckInsert, _CheckUpdate, _CheckDelete, _TextColumns, _CheckRow, _TextOld, _TextNew, _TextWhen, _CheckEnabled, _Body);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new trigger.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, CatalogKind.Trigger, context.CancellationToken);

		using _TriggerEditor editor = new(table.Catalog, table.Schema.Name, table.Name, (table.Kind == CatalogKind.View), folder,
										  await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a trigger.</summary>
	/// <param name="trigger">Trigger.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the trigger no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleObjectItem trigger, CatalogCommandContext context)
	{
		OracleTriggerDefinition original = (await OracleTriggerDefinition.LoadAsync(trigger.Catalog, trigger.Owner, trigger.Name, context.CancellationToken) ??
											throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", trigger.QualifiedName))));

		using _TriggerEditor editor = new(trigger.Catalog, original.TableOwner, original.Table, original.IsView, (trigger.Parent as CatalogFolder), [], original, context);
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


	/// <summary>Gets the timing, for tests.</summary>
	internal ComboBox _TimingBox
	{
		get { return _ComboTiming; }
	}


	/// <summary>Gets the "Update" check box, for tests.</summary>
	internal CheckBox _UpdateBox
	{
		get { return _CheckUpdate; }
	}


	/// <summary>Gets the field of the columns, for tests.</summary>
	internal TextBoxBase _ColumnsBox
	{
		get { return _TextColumns; }
	}


	/// <summary>Gets the "Enabled" check box, for tests.</summary>
	internal CheckBox _EnabledBox
	{
		get { return _CheckEnabled; }
	}


	/// <summary>Gets the editor of the body, for tests.</summary>
	internal SqlEditor _BodyBox
	{
		get { return _Body; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of a row as it is written in the condition.</summary>
	/// <param name="box">Field of the name.</param>
	/// <param name="name">Default name.</param>
	/// <returns>Returns the name of the field, the default name if it is empty.</returns>
	private static string _Alias(TextBox box, string name)
	{
		return ((box.Text.Trim().Length == 0) ? name : box.Text.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleTriggerDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_TextSchema.Text = definition.Owner;
		_TextTable.Text = definition.QualifiedTable;
		if(!_ComboTiming.Items.Contains(definition.Timing)) { _ComboTiming.Items.Add(definition.Timing); }
		_ComboTiming.SelectedItem = definition.Timing;
		_CheckInsert.Checked = definition.OnInsert;
		_CheckUpdate.Checked = definition.OnUpdate;
		_CheckDelete.Checked = definition.OnDelete;
		_TextColumns.Text = _OracleEditors._JoinNames(definition.UpdateColumns);
		_CheckRow.Checked = definition.ForEachRow;
		_TextOld.Text = definition.OldName;
		_TextNew.Text = definition.NewName;
		_TextWhen.Text = (definition.When ?? string.Empty);
		_CheckEnabled.Checked = definition.Enabled;
		_Body.Text = definition.Body.ReplaceLineEndings(Environment.NewLine);
	}


	/// <inheritdoc/>
	protected override OracleTriggerDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleTriggerDefinition rval = (_Original?.Clone() ?? new OracleTriggerDefinition(_TableOwner, string.Empty, _TableOwner, _Table, _IsView));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.Timing = (Convert.ToString(_ComboTiming.SelectedItem, CultureInfo.InvariantCulture) ?? rval.Timing);
		rval.OnInsert = _CheckInsert.Checked;
		rval.OnUpdate = _CheckUpdate.Checked;
		rval.OnDelete = _CheckDelete.Checked;
		rval.UpdateColumns = _OracleEditors._SplitNames(_TextColumns.Text);
		rval.ForEachRow = _CheckRow.Checked;
		rval.OldName = _TextOld.Text.Trim();
		rval.NewName = _TextNew.Text.Trim();
		rval.When = _OracleEditors._NullIfEmpty(_TextWhen.Text.Trim());
		rval.Enabled = _CheckEnabled.Checked;
		rval.Body = _Body.Text.ReplaceLineEndings("\n").Trim();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleTriggerDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleTriggerDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleTriggerDefinition?> _LoadAsync(OracleTriggerDefinition definition, CancellationToken cancellationToken)
	{
		return OracleTriggerDefinition.LoadAsync(_Catalog, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleTriggerDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleTriggerDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
