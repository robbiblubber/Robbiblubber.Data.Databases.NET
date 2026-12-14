namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of the export of Oracle schemas, users, roles, profiles and tablespaces (Export… of
///          a schema, a folder or an object, or of the server).</summary>
/// <remarks><para>Pages: "Objects" (the objects of the schema that can be exported, or the user schemas of the server, followed
///          by the users, roles, profiles and tablespaces), "Options" (structure, data, indexes, triggers, privileges, storage,
///          drops, schema, rows per INSERT) and "Target" (script file or new script tab).</para>
///          <para>A schema whose objects are all checked is exported as schema. Script files are written in UTF-8 without BOM and
///          with CRLF line endings, like the scripts of the application. <see cref="OracleExporter"/> runs on a worker
///          thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ExportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema whose objects are shown, NULL for the export of the server.</summary>
	private readonly OracleSchemaItem? _Schema;

	/// <summary>Groups of the schemas of the server and of the users, roles, profiles and tablespaces.</summary>
	private readonly List<ICatalogItem> _Groups = [];

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Number of objects of the schema.</summary>
	private readonly int _Count;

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

	/// <summary>"Privileges" check box.</summary>
	private readonly CheckBox _CheckPrivileges = new() { AutoSize = true, Checked = true };

	/// <summary>"Storage" check box.</summary>
	private readonly CheckBox _CheckStorage = new() { AutoSize = true };

	/// <summary>"Drop" check box.</summary>
	private readonly CheckBox _CheckDrop = new() { AutoSize = true };

	/// <summary>"Set the schema" check box.</summary>
	private readonly CheckBox _CheckSchema = new() { AutoSize = true };

	/// <summary>Rows per INSERT.</summary>
	private readonly NumericUpDown _NumberRows = new() { Minimum = 1, Maximum = 10000, Value = 50, TextAlign = HorizontalAlignment.Right, Width = 100 };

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
	/// <param name="schema">Schema.</param>
	/// <param name="objects">Objects of the schema that can be exported.</param>
	/// <param name="selected">Item to check: a folder of the schema or an object; NULL checks all.</param>
	/// <param name="context">Context of the command.</param>
	internal _ExportEditor(OracleSchemaItem schema, IReadOnlyList<ICatalogItem> objects, ICatalogItem? selected, CatalogCommandContext context):
		this(schema.Catalog, schema, objects, null, [], selected, context)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="schema">Schema whose objects are shown, NULL for the export of the server.</param>
	/// <param name="objects">Objects of the schema that can be exported.</param>
	/// <param name="schemas">Server item and the user schemas in it, NULL for none.</param>
	/// <param name="server">Folders of users, roles, profiles and tablespaces with the objects in them that can be exported.</param>
	/// <param name="selected">Item to check: a folder or an object; NULL checks all objects of the schema, or nothing for the
	///                        export of the server.</param>
	/// <param name="context">Context of the command.</param>
	internal _ExportEditor(ICatalog catalog, OracleSchemaItem? schema, IReadOnlyList<ICatalogItem> objects, (ICatalogItem Server, List<ICatalogItem> Schemas)? schemas,
						   IReadOnlyList<(CatalogFolder Folder, List<ICatalogItem> Items)> server, ICatalogItem? selected, CatalogCommandContext context)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Context = context;
		_Count = objects.Count;

		string name = (schema?.DisplayName ?? catalog.Items.OfType<OracleServerItem>().FirstOrDefault()?.DisplayName ?? string.Empty);
		Title = "oracle:export.title".LookUp("Export: $name", ("name", name));
		AcceptText = "oracle:export.accept".LookUp("&Export");

		_PageObjects = new("oracle:export.page.objects".LookUp("Objects"));
		_PageObjects.AddFill(_Selector);
		List<ICatalogItem> all = [.. objects];
		if(schema is not null) { _Selector.AddGroup(schema, objects, (selected is null)); }
		if((schemas is (ICatalogItem, List<ICatalogItem>) s) && (s.Schemas.Count > 0))
		{
			_Selector.AddGroup(s.Server, s.Schemas);
			_Groups.Add(s.Server);
			all.AddRange(s.Schemas);
		}
		foreach((CatalogFolder Folder, List<ICatalogItem> Items) i in server)
		{
			_Selector.AddGroup(i.Folder, i.Items, false, ((schema is null) || ReferenceEquals(selected, i.Folder) || i.Items.Contains(selected!)));
			_Groups.Add(i.Folder);
			all.AddRange(i.Items);
		}
		if(selected is CatalogFolder folder)
		{
			foreach(ICatalogItem i in all.Where(m => _IsIn(m, folder))) { _Selector.SetChecked(i); }
		}
		else if((selected is not null) && (selected is not OracleServerItem)) { _Selector.SetChecked(selected); }

		_PageOptions = new("oracle:export.page.options".LookUp("Options"));
		_CheckStructure.Text = "oracle:export.structure".LookUp("S&tructure (CREATE …, comments)");
		_CheckData.Text = "oracle:export.data".LookUp("&Data (rows, values of sequences and identity columns)");
		_CheckIndexes.Text = "oracle:export.indexes".LookUp("&Indexes");
		_CheckTriggers.Text = "oracle:export.triggers".LookUp("T&riggers");
		_CheckPrivileges.Text = "oracle:export.privileges".LookUp("Pri&vileges (GRANT)");
		_CheckStorage.Text = "oracle:export.storage".LookUp("Tablespaces and stora&ge attributes");
		_CheckDrop.Text = "oracle:export.drop".LookUp("DROP &first (objects that do not exist are skipped)");
		_CheckSchema.Text = "oracle:export.setschema".LookUp("Set the &schema (ALTER SESSION SET CURRENT_SCHEMA)");
		_CheckSchema.Checked = (!(schema?.IsSessionUser ?? false));
		_PageOptions.AddField(string.Empty, _CheckStructure);
		_PageOptions.AddField(string.Empty, _CheckData);
		_PageOptions.AddField(string.Empty, _CheckIndexes);
		_PageOptions.AddField(string.Empty, _CheckTriggers);
		_PageOptions.AddField(string.Empty, _CheckPrivileges);
		_PageOptions.AddField(string.Empty, _CheckStorage);
		_PageOptions.AddField(string.Empty, _CheckDrop);
		_PageOptions.AddField(string.Empty, _CheckSchema);
		_PageOptions.AddField("oracle:export.rows".LookUp("Rows per I&NSERT:"), _NumberRows);
		if(server.Count > 0)
		{
			_PageOptions.AddFooter(new Label()
			{
				AutoSize = true, Margin = new Padding(0, 12, 0, 4),
				Text = "oracle:export.hint.server".LookUp("Users, roles, profiles and tablespaces are exported with the structure, and their granted roles and privileges with the " +
														  "privileges. They are never dropped; passwords are written as hashes where they can be read.")
			});
		}

		_PageTarget = new("oracle:export.page.target".LookUp("Target"));
		_RadioScriptFile.Text = "oracle:export.target.scriptfile".LookUp("SQL &script file");
		_RadioScriptTab.Text = "oracle:export.target.scripttab".LookUp("New script ta&b");
		_RadioScriptTab.Visible = (context.OpenScript is not null);

		FlowLayoutPanel radios = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
		radios.Controls.Add(_RadioScriptFile);
		radios.Controls.Add(_RadioScriptTab);
		_PageTarget.AddRow(radios);

		_PageTarget.AddField("oracle:export.file".LookUp("&File:"), _File);
		_PageTarget.AddFooter(_LabelTarget);
		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), (schema?.Name ?? "export") + ".sql");

		Pages = [_PageObjects, _PageOptions, _PageTarget];
		_UpdateControls();

		_Selector.CheckedChanged += _Input_Changed;
		foreach(CheckBox i in new[] { _CheckStructure, _CheckData, _CheckIndexes, _CheckTriggers, _CheckPrivileges, _CheckStorage, _CheckDrop, _CheckSchema }) { i.CheckedChanged += _Options_Changed; }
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

		_CheckIndexes.Enabled = _CheckTriggers.Enabled = _CheckPrivileges.Enabled = _CheckStorage.Enabled = _CheckDrop.Enabled = structure;
		_NumberRows.Enabled = _CheckData.Checked;
		_File.Enabled = _RadioScriptFile.Checked;
		_LabelTarget.Text = (_RadioScriptFile.Checked ? "oracle:export.hint.script".LookUp("The script is written in UTF-8 with CRLF line endings; SQL*Plus, SQLcl and Import… run it.")
													  : "oracle:export.hint.tab".LookUp("The script opens in a new tab; large exports are better written to a file."));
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
		return (ThemedMessageBox.Show(_PageTarget.FindForm(), "oracle:export.replace".LookUp("The file $file exists. Replace it?", ("file", file)), Title,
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


	/// <summary>Gets the "Storage" box, for tests.</summary>
	internal CheckBox _StorageBox
	{
		get { return _CheckStorage; }
	}


	/// <summary>Gets the "Drop" box, for tests.</summary>
	internal CheckBox _DropBox
	{
		get { return _CheckDrop; }
	}


	/// <summary>Gets the "Set the schema" box, for tests.</summary>
	internal CheckBox _SchemaBox
	{
		get { return _CheckSchema; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of the input.</summary>
	/// <returns>Returns the options.</returns>
	internal OracleExportOptions _GetOptions()
	{
		OracleExportOptions rval = new()
		{
			Structure = _CheckStructure.Checked,
			Data = _CheckData.Checked,
			Indexes = _CheckIndexes.Checked,
			Triggers = _CheckTriggers.Checked,
			Privileges = _CheckPrivileges.Checked,
			Storage = _CheckStorage.Checked,
			Drop = _CheckDrop.Checked,
			SetSchema = _CheckSchema.Checked,
			RowsPerInsert = (int) _NumberRows.Value
		};

		if(_Schema is not null)
		{
			IReadOnlyList<ICatalogItem> items = _Selector.GetChecked(_Schema);
			if((items.Count == _Count) && (_Count > 0)) { rval.Items.Add(_Schema); }
			else { rval.Items.AddRange(items); }
		}
		foreach(ICatalogItem i in _Groups) { rval.Items.AddRange(_Selector.GetChecked(i)); }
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
			OracleExportOptions options = _GetOptions();
			if(options.Items.Count == 0) { return "oracle:export.error.noobjects".LookUp("Select at least one object."); }
			if((!options.Structure) && (!options.Data)) { return "oracle:export.error.nothing".LookUp("Export the structure, the data or both."); }
			if(ToTab) { return null; }

			if(_File.FullPath is null) { return "oracle:export.error.nofile".LookUp("Enter a valid file name."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		OracleExporter exporter = new(_Catalog, _GetOptions());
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
		return "oracle:export.done".LookUp("The script has been written to $file.", ("file", file));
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
		_File.Browse(true, "oracle:export.filter".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*"), "sql");
	}
}
