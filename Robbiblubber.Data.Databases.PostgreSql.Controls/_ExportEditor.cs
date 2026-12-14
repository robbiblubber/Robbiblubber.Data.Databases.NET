namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of the export of PostgreSQL databases (Export… of a database, a schema, a folder or
///          an object).</summary>
/// <remarks><para>Pages: "Objects" (the objects of the user schemas, one group per schema, and the extensions), "Options"
///          (structure, data, indexes, triggers, DROP, format of the rows, transaction) and "Target" (script file or new script
///          tab).</para>
///          <para>A schema whose objects are all checked is exported as schema, with <c>CREATE SCHEMA IF NOT EXISTS</c>. Script
///          files are written in UTF-8 without BOM and with CRLF line endings, like the scripts of the application.
///          <see cref="PostgreSqlExporter"/> runs on a worker thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ExportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly PostgreSqlDatabaseItem _Database;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Groups (schemas and the folder of the extensions) with the number of their objects.</summary>
	private readonly List<(ICatalogItem Group, int Count)> _Groups = [];

	/// <summary>"Objects" page.</summary>
	private readonly CatalogEditorPage _PageObjects;

	/// <summary>"Options" page.</summary>
	private readonly CatalogEditorPage _PageOptions;

	/// <summary>"Target" page.</summary>
	private readonly CatalogEditorPage _PageTarget;

	/// <summary>Object selection.</summary>
	private readonly CatalogObjectSelector _Selector = new() { Dock = DockStyle.Fill };

	/// <summary>"Structure" check box.</summary>
	private readonly CheckBox _CheckStructure = new() { AutoSize = true, Checked = true };

	/// <summary>"Data" check box.</summary>
	private readonly CheckBox _CheckData = new() { AutoSize = true, Checked = true };

	/// <summary>"Indexes" check box.</summary>
	private readonly CheckBox _CheckIndexes = new() { AutoSize = true, Checked = true };

	/// <summary>"Triggers" check box.</summary>
	private readonly CheckBox _CheckTriggers = new() { AutoSize = true, Checked = true };

	/// <summary>"Row level security and policies" check box.</summary>
	private readonly CheckBox _CheckPolicies = new() { AutoSize = true, Checked = true };

	/// <summary>"Privileges" check box.</summary>
	private readonly CheckBox _CheckPrivileges = new() { AutoSize = true, Checked = true };

	/// <summary>"DROP … IF EXISTS" check box.</summary>
	private readonly CheckBox _CheckDrop = new() { AutoSize = true };

	/// <summary>Format of the rows.</summary>
	private readonly ComboBox _ComboFormat = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Rows per INSERT.</summary>
	private readonly NumericUpDown _NumberRows = new() { Minimum = 1, Maximum = 10000, Value = 100, TextAlign = HorizontalAlignment.Right, Width = 100 };

	/// <summary>"BEGIN / COMMIT" check box.</summary>
	private readonly CheckBox _CheckTransaction = new() { AutoSize = true, Checked = true };

	/// <summary>"Script file" option.</summary>
	private readonly RadioButton _RadioScriptFile = new() { AutoSize = true, Checked = true };

	/// <summary>"New script tab" option.</summary>
	private readonly RadioButton _RadioScriptTab = new() { AutoSize = true };

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Note on the target.</summary>
	private readonly Label _LabelTarget = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="groups">User schemas with their objects, and the folder of the extensions with the extensions.</param>
	/// <param name="selected">Item to check: a schema, a folder of a schema or an object; NULL checks all.</param>
	/// <param name="context">Context of the command.</param>
	internal _ExportEditor(PostgreSqlDatabaseItem database, IEnumerable<(ICatalogItem Group, List<ICatalogItem> Objects)> groups, ICatalogItem? selected,
						   CatalogCommandContext context)
	{
		_Database = database;
		_Context = context;

		Title = "postgresql:export.title".LookUp("Export: $name", ("name", database.DisplayName));
		AcceptText = "postgresql:export.accept".LookUp("&Export");

		_PageObjects = new("postgresql:export.page.objects".LookUp("Objects"));
		_PageObjects.AddFill(_Selector);
		foreach((ICatalogItem Group, List<ICatalogItem> Objects) i in groups)
		{
			_Groups.Add((i.Group, i.Objects.Count));
			_Selector.AddGroup(i.Group, i.Objects, ((selected is null) || ReferenceEquals(selected, i.Group)));
		}
		if(selected is CatalogFolder folder)
		{
			foreach(ICatalogItem i in groups.SelectMany(m => m.Objects).Where(m => _IsIn(m, folder))) { _Selector.SetChecked(i); }
		}
		else if((selected is not null) && (selected is not PostgreSqlSchemaItem)) { _Selector.SetChecked(selected); }

		_PageOptions = new("postgresql:export.page.options".LookUp("Options"));
		_CheckStructure.Text = "postgresql:export.structure".LookUp("S&tructure (CREATE …, comments)");
		_CheckData.Text = "postgresql:export.data".LookUp("&Data (rows, values of sequences)");
		_CheckIndexes.Text = "postgresql:export.indexes".LookUp("&Indexes");
		_CheckTriggers.Text = "postgresql:export.triggers".LookUp("T&riggers");
		_CheckPolicies.Text = "postgresql:export.policies".LookUp("Row level security and &policies");
		_CheckPrivileges.Text = "postgresql:export.privileges".LookUp("Pri&vileges (GRANT, REVOKE)");
		_CheckDrop.Text = "postgresql:export.drop".LookUp("DROP … IF EXISTS &first (without CASCADE)");
		_CheckTransaction.Text = "postgresql:export.transaction".LookUp("&Wrap in BEGIN / COMMIT");
		_ComboFormat.Items.AddRange([ "postgresql:export.format.copy".LookUp("COPY … FROM stdin (fast, psql compatible)"),
									  "postgresql:export.format.insert".LookUp("INSERT statements") ]);
		_ComboFormat.SelectedIndex = 0;
		_PageOptions.AddField(string.Empty, _CheckStructure);
		_PageOptions.AddField(string.Empty, _CheckData);
		_PageOptions.AddField(string.Empty, _CheckIndexes);
		_PageOptions.AddField(string.Empty, _CheckTriggers);
		_PageOptions.AddField(string.Empty, _CheckPolicies);
		_PageOptions.AddField(string.Empty, _CheckPrivileges);
		_PageOptions.AddField(string.Empty, _CheckDrop);
		_PageOptions.AddField("postgresql:export.format".LookUp("R&ows as:"), _ComboFormat);
		_PageOptions.AddField("postgresql:export.rows".LookUp("Rows per I&NSERT:"), _NumberRows);
		_PageOptions.AddField(string.Empty, _CheckTransaction);

		_PageTarget = new("postgresql:export.page.target".LookUp("Target"));
		_RadioScriptFile.Text = "postgresql:export.target.scriptfile".LookUp("SQL &script file");
		_RadioScriptTab.Text = "postgresql:export.target.scripttab".LookUp("New script ta&b");
		_RadioScriptTab.Visible = (context.OpenScript is not null);

		FlowLayoutPanel radios = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
		radios.Controls.Add(_RadioScriptFile);
		radios.Controls.Add(_RadioScriptTab);
		_PageTarget.AddRow(radios);

		_PageTarget.AddField("postgresql:export.file".LookUp("&File:"), _File);
		_PageTarget.AddFooter(_LabelTarget);
		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), database.Name + ".sql");

		Pages = [_PageObjects, _PageOptions, _PageTarget];
		_UpdateControls();

		_Selector.CheckedChanged += _Input_Changed;
		foreach(CheckBox i in new[] { _CheckStructure, _CheckData, _CheckIndexes, _CheckTriggers, _CheckPolicies, _CheckPrivileges, _CheckDrop, _CheckTransaction }) { i.CheckedChanged += _Options_Changed; }
		_ComboFormat.SelectedIndexChanged += _Options_Changed;
		_NumberRows.ValueChanged += _Input_Changed;
		foreach(RadioButton i in new[] { _RadioScriptFile, _RadioScriptTab }) { i.CheckedChanged += _Options_Changed; }
		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an item is in a folder or in one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="folder">Folder.</param>
	/// <returns>Returns TRUE if the item is in the folder.</returns>
	private static bool _IsIn(ICatalogItem item, CatalogFolder folder)
	{
		for(ICatalogItem? i = item.Parent; i is CatalogFolder; i = i.Parent)
		{
			if(ReferenceEquals(i, folder)) { return true; }
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the controls that apply to the options and the target.</summary>
	private void _UpdateControls()
	{
		bool structure = _CheckStructure.Checked;

		_CheckIndexes.Enabled = _CheckTriggers.Enabled = _CheckPolicies.Enabled = _CheckPrivileges.Enabled = _CheckDrop.Enabled = structure;
		_ComboFormat.Enabled = _CheckData.Checked;
		_NumberRows.Enabled = (_CheckData.Checked && (_ComboFormat.SelectedIndex == (int) PostgreSqlDataFormat.INSERT));
		_File.Enabled = _RadioScriptFile.Checked;
		_LabelTarget.Text = (_RadioScriptFile.Checked ? "postgresql:export.hint.script".LookUp("The script is written in UTF-8 with CRLF line endings; psql and Import… run it.")
													  : "postgresql:export.hint.tab".LookUp("The script opens in a new tab; large exports are better written to a file."));
	}


	/// <summary>Asks the user if an existing file is replaced.</summary>
	/// <param name="file">File.</param>
	/// <returns>Returns TRUE if the file does not exist or may be replaced.</returns>
	/// <remarks>The question waits for the pending messages: when Enter has clicked the button, its character message would
	///          otherwise answer it.</remarks>
	private async Task<bool> _ConfirmReplaceAsync(string file)
	{
		if((!File.Exists(file)) || string.Equals(file, _File.Confirmed, StringComparison.OrdinalIgnoreCase)) { return true; }

		await Task.Yield();
		return (ThemedMessageBox.Show(_PageTarget.FindForm(), "postgresql:export.replace".LookUp("The file $file exists. Replace it?", ("file", file)), Title,
									  MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the script opens in a new tab instead of a file.</summary>
	internal bool ToTab
	{
		get { return _RadioScriptTab.Checked; }
		set
		{
			_RadioScriptTab.Checked = value;
			_RadioScriptFile.Checked = (!value);
		}
	}


	/// <summary>Gets the object selection, for tests.</summary>
	internal CatalogObjectSelector _ObjectSelector
	{
		get { return _Selector; }
	}


	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
	}


	/// <summary>Gets the format box, for tests.</summary>
	internal ComboBox _FormatBox
	{
		get { return _ComboFormat; }
	}


	/// <summary>Gets the rows per INSERT box, for tests.</summary>
	internal NumericUpDown _RowsBox
	{
		get { return _NumberRows; }
	}


	/// <summary>Gets the "Structure" box, for tests.</summary>
	internal CheckBox _StructureBox
	{
		get { return _CheckStructure; }
	}


	/// <summary>Gets the "Data" box, for tests.</summary>
	internal CheckBox _DataBox
	{
		get { return _CheckData; }
	}


	/// <summary>Gets the "Row level security and policies" box, for tests.</summary>
	internal CheckBox _PoliciesBox
	{
		get { return _CheckPolicies; }
	}


	/// <summary>Gets the "Privileges" box, for tests.</summary>
	internal CheckBox _PrivilegesBox
	{
		get { return _CheckPrivileges; }
	}


	/// <summary>Gets the "DROP … IF EXISTS" box, for tests.</summary>
	internal CheckBox _DropBox
	{
		get { return _CheckDrop; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of the input.</summary>
	/// <returns>Returns the options.</returns>
	internal PostgreSqlExportOptions _GetOptions()
	{
		PostgreSqlExportOptions rval = new()
		{
			Structure = _CheckStructure.Checked,
			Data = _CheckData.Checked,
			Indexes = _CheckIndexes.Checked,
			Triggers = _CheckTriggers.Checked,
			Policies = _CheckPolicies.Checked,
			Privileges = _CheckPrivileges.Checked,
			Drop = _CheckDrop.Checked,
			DataFormat = (PostgreSqlDataFormat) Math.Max(0, _ComboFormat.SelectedIndex),
			RowsPerInsert = (int) _NumberRows.Value,
			Transaction = _CheckTransaction.Checked
		};
		foreach((ICatalogItem Group, int Count) i in _Groups)
		{
			IReadOnlyList<ICatalogItem> items = _Selector.GetChecked(i.Group);
			if((i.Group is PostgreSqlSchemaItem) && (items.Count == i.Count) && (i.Count > 0)) { rval.Items.Add(i.Group); }
			else { rval.Items.AddRange(items); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogTaskEditor                                                                                   //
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
	public string AcceptText
	{
		get;
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			PostgreSqlExportOptions options = _GetOptions();
			if(options.Items.Count == 0) { return "postgresql:export.error.noobjects".LookUp("Select at least one object."); }
			if((!options.Structure) && (!options.Data)) { return "postgresql:export.error.nothing".LookUp("Export the structure, the data or both."); }
			if(ToTab) { return null; }

			if(_File.FullPath is null) { return "postgresql:export.error.nofile".LookUp("Enter a valid file name."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		PostgreSqlExporter exporter = new(_Database.Catalog, _GetOptions());
		if(ToTab)
		{
			string script = await Task.Run(() => exporter.GetScriptAsync(progress, cancellationToken), cancellationToken);
			_Context.OpenScript?.Invoke(script);
			return null;
		}

		string file = _File.FullPath!;
		if(!await _ConfirmReplaceAsync(file)) { return string.Empty; }

		string temp = (file + ".tmp");
		try
		{
			await Task.Run(async () =>
			{
				await using StreamWriter writer = new(temp, false, new UTF8Encoding(false)) { NewLine = "\r\n" };
				await exporter.WriteScriptAsync(writer, progress, cancellationToken);
			}, cancellationToken);
			File.Move(temp, file, true);
		}
		finally
		{
			try { if(File.Exists(temp)) { File.Delete(temp); } } catch(IOException) {}
		}
		return "postgresql:export.done".LookUp("The script has been written to $file.", ("file", file));
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return CatalogCommandResult.None;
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
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the changes of the options and the target: the controls that apply are enabled.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Options_Changed(object? sender, EventArgs e)
	{
		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse(true, "postgresql:export.filter".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*"), "sql");
	}
}
