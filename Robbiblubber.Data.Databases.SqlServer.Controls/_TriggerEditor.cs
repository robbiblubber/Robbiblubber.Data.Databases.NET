namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server DML triggers (New › Trigger… of tables and views, and Properties…
///          of a trigger).</summary>
/// <remarks><para>The page "General" has the name, the schema, the table, the timing (AFTER or INSTEAD OF), the events, the
///          options after WITH, NOT FOR REPLICATION and the state; the page "Body" has the statements after AS.</para>
///          <para>Changes are written with CREATE OR ALTER TRIGGER; the state with ENABLE and DISABLE TRIGGER. A renamed
///          trigger is created under the new name and the old one is dropped. CLR triggers, encrypted triggers and triggers
///          of SQL Server are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TriggerEditor: _DefinitionEditor<SqlServerTriggerDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Schema of the table.</summary>
	private readonly string _Schema;

	/// <summary>Table.</summary>
	private readonly string _Table;

	/// <summary>Determines if the table is a view.</summary>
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

	/// <summary>Options.</summary>
	private readonly TextBox _TextOptions = new();

	/// <summary>"Not for replication" check box.</summary>
	private readonly CheckBox _CheckReplication = new() { AutoSize = true };

	/// <summary>"Enabled" check box.</summary>
	private readonly CheckBox _CheckEnabled = new() { AutoSize = true };

	/// <summary>Body.</summary>
	private readonly SqlEditor _Body;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema of the table; the trigger is in the same schema.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="isView">Determines if the trigger belongs to a view.</param>
	/// <param name="folder">Folder that holds the trigger, NULL if unknown.</param>
	/// <param name="usedNames">Names of the triggers of the folder; a new trigger gets another name.</param>
	/// <param name="original">Definition of the existing trigger, NULL for a new trigger.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the editor of the body.</param>
	internal _TriggerEditor(ICatalog catalog, string? database, string schema, string table, bool isView, CatalogFolder? folder, IEnumerable<string> usedNames,
							SqlServerTriggerDefinition? original, CatalogCommandContext? context): base(catalog, database, folder, CatalogKind.Trigger, original)
	{
		_Schema = schema;
		_Table = table;
		_IsView = isView;
		_Body = _SqlServerEditors._CreateSqlEditor(context);
		Title = ((original is null) ? "sqlserver:trigger.title.new".LookUp("New Trigger")
									: "sqlserver:trigger.title.properties".LookUp("Trigger Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("sqlserver:editor.schema".LookUp("Schema:"), _TextSchema);
		general.AddField(isView ? "sqlserver:trigger.view".LookUp("View:") : "sqlserver:trigger.table".LookUp("Table:"), _TextTable);
		_ComboTiming.Items.AddRange(isView ? ["INSTEAD OF"] : ["AFTER", "INSTEAD OF"]);
		general.AddField("sqlserver:trigger.timing".LookUp("&Timing:"), _ComboTiming);
		FlowLayoutPanel events = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		events.Controls.AddRange([_CheckInsert, _CheckUpdate, _CheckDelete]);
		general.AddField("sqlserver:trigger.events".LookUp("Events:"), events);
		general.AddField("sqlserver:trigger.options".LookUp("&Options (WITH):"), _TextOptions);
		_SqlServerEditors._AddHint(general, "sqlserver:trigger.optionshint".LookUp("For example EXECUTE AS OWNER; empty for none."));
		_CheckReplication.Text = "sqlserver:trigger.replication".LookUp("Not for &replication");
		general.AddField(string.Empty, _CheckReplication);
		_CheckEnabled.Text = "sqlserver:trigger.enabled".LookUp("&Enabled");
		general.AddField(string.Empty, _CheckEnabled);
		_SqlServerEditors._AddFooter(general, original?.ReadOnlyReason);

		CatalogEditorPage body = new("sqlserver:trigger.page.body".LookUp("Body"));
		body.AddFill(_Body);
		_SqlServerEditors._AddHint(body, "sqlserver:trigger.bodyhint".LookUp("The statements after AS; the rows are in the tables inserted and deleted."));
		Pages = [general, body];

		_Show(original ?? new SqlServerTriggerDefinition(database, schema, table, isView, _SqlServerEditors._GetNewName("NewTrigger", usedNames))
						  { OnInsert = true, Body = "BEGIN\n    SET NOCOUNT ON;\nEND" });
		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextOptions.ReadOnly = _Body.ReadOnly = true;
			_ComboTiming.Enabled = _CheckInsert.Enabled = _CheckUpdate.Enabled = _CheckDelete.Enabled = _CheckReplication.Enabled = _CheckEnabled.Enabled = false;
		}

		_Watch(_TextName, _ComboTiming, _CheckInsert, _CheckUpdate, _CheckDelete, _TextOptions, _CheckReplication, _CheckEnabled, _Body);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new trigger.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _SqlServerEditors._GetFolderAsync(context.Item, CatalogKind.Trigger, context.CancellationToken);

		using _TriggerEditor editor = new(table.Catalog, _SqlServerEditors._Database(table.Database), table.Schema.Name, table.Name, (table.Kind == CatalogKind.View), folder,
										  await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a trigger.</summary>
	/// <param name="trigger">Trigger.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the trigger no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerObjectItem trigger, CatalogCommandContext context)
	{
		string? database = _SqlServerEditors._Database(trigger.Database);
		SqlServerTriggerDefinition original = (await SqlServerTriggerDefinition.LoadAsync(trigger.Catalog, database, trigger.Schema!, trigger.Name, context.CancellationToken) ??
											   throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", trigger.QualifiedName))));

		using _TriggerEditor editor = new(trigger.Catalog, database, original.Schema, original.Table, original.IsView, (trigger.Parent as CatalogFolder), [], original, context);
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


	/// <summary>Gets the timing field, for tests.</summary>
	internal ComboBox _TimingBox
	{
		get { return _ComboTiming; }
	}


	/// <summary>Gets the "Update" check box, for tests.</summary>
	internal CheckBox _UpdateBox
	{
		get { return _CheckUpdate; }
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
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerTriggerDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextSchema.Text = definition.Schema;
		_TextTable.Text = definition.Table;
		_ComboTiming.SelectedItem = (definition.InsteadOf ? "INSTEAD OF" : "AFTER");
		_CheckInsert.Checked = definition.OnInsert;
		_CheckUpdate.Checked = definition.OnUpdate;
		_CheckDelete.Checked = definition.OnDelete;
		_TextOptions.Text = (definition.Options ?? string.Empty);
		_CheckReplication.Checked = definition.NotForReplication;
		_CheckEnabled.Checked = definition.Enabled;
		_Body.Text = definition.Body.ReplaceLineEndings(Environment.NewLine);
	}


	/// <inheritdoc/>
	protected override SqlServerTriggerDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerTriggerDefinition rval = (_Original?.Clone() ?? new SqlServerTriggerDefinition(_Database, _Schema, _Table, _IsView, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.InsteadOf = ((_ComboTiming.SelectedItem as string) == "INSTEAD OF");
		rval.OnInsert = _CheckInsert.Checked;
		rval.OnUpdate = _CheckUpdate.Checked;
		rval.OnDelete = _CheckDelete.Checked;
		rval.Options = _SqlServerEditors._NullIfEmpty(_TextOptions.Text.Trim());
		rval.NotForReplication = _CheckReplication.Checked;
		rval.Enabled = _CheckEnabled.Checked;
		rval.Body = _Body.Text.ReplaceLineEndings("\n").Trim();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerTriggerDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerTriggerDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerTriggerDefinition?> _LoadAsync(SqlServerTriggerDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerTriggerDefinition.LoadAsync(_Catalog, definition.Database, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerTriggerDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerTriggerDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
