namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of the export of SQLite databases (Export… of a database, a folder, a table or a
///          view).</summary>
/// <remarks><para>Pages: "Objects" (tables and views), "Options" (structure, data, existing objects, rows per INSERT, transaction,
///          foreign keys) and "Target" (script file, new script tab, database file).</para>
///          <para>Script files are written in UTF-8 without BOM and with CRLF line endings, like the scripts of the application.
///          <see cref="SqliteExporter"/> runs on a worker thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ExportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>File of the database, NULL or empty for a database in memory.</summary>
	private readonly string? _DatabaseFile;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Folder of the tables, NULL if there is none.</summary>
	private readonly ICatalogItem? _TableFolder;

	/// <summary>Folder of the views, NULL if there is none.</summary>
	private readonly ICatalogItem? _ViewFolder;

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

	/// <summary>Existing objects.</summary>
	private readonly ComboBox _ComboDrop = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Rows per INSERT.</summary>
	private readonly NumericUpDown _NumberRows = new() { Minimum = 1, Maximum = 10000, Value = 100, TextAlign = HorizontalAlignment.Right, Width = 100 };

	/// <summary>"BEGIN / COMMIT" check box.</summary>
	private readonly CheckBox _CheckTransaction = new() { AutoSize = true, Checked = true };

	/// <summary>"Foreign keys off" check box.</summary>
	private readonly CheckBox _CheckForeignKeys = new() { AutoSize = true, Checked = true };

	/// <summary>"Script file" option.</summary>
	private readonly RadioButton _RadioScriptFile = new() { AutoSize = true, Checked = true };

	/// <summary>"New script tab" option.</summary>
	private readonly RadioButton _RadioScriptTab = new() { AutoSize = true };

	/// <summary>"Database file" option.</summary>
	private readonly RadioButton _RadioDatabaseFile = new() { AutoSize = true };

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Note on the target.</summary>
	private readonly Label _LabelTarget = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };




	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="databaseFile">File of the database, NULL or empty for a database in memory.</param>
	/// <param name="tableFolder">Folder of the tables, NULL if there is none.</param>
	/// <param name="tables">Tables.</param>
	/// <param name="viewFolder">Folder of the views, NULL if there is none.</param>
	/// <param name="views">Views.</param>
	/// <param name="selected">Item to check: a table, a view or one of the folders; NULL checks all.</param>
	/// <param name="context">Context of the command.</param>
	internal _ExportEditor(SqliteDatabaseItem database, string? databaseFile, ICatalogItem? tableFolder, IEnumerable<ICatalogItem> tables, ICatalogItem? viewFolder,
						   IEnumerable<ICatalogItem> views, ICatalogItem? selected, CatalogCommandContext context)
	{
		_Database = database;
		_DatabaseFile = databaseFile;
		_Context = context;
		_TableFolder = tableFolder;
		_ViewFolder = viewFolder;

		Title = "sqlite:export.title".LookUp("Export: $NAME", ("NAME", database.DisplayName));
		AcceptText = "sqlite:export.accept".LookUp("&Export");

		_PageObjects = new("sqlite:export.page.objects".LookUp("Objects"));
		_PageObjects.AddFill(_Selector);
		if(tableFolder is not null) { _Selector.AddGroup(tableFolder, tables, (selected is null) || ReferenceEquals(selected, tableFolder)); }
		if(viewFolder is not null) { _Selector.AddGroup(viewFolder, views, (selected is null) || ReferenceEquals(selected, viewFolder)); }
		if((selected is not null) && (!ReferenceEquals(selected, tableFolder)) && (!ReferenceEquals(selected, viewFolder))) { _Selector.SetChecked(selected); }

		_PageOptions = new("sqlite:export.page.options".LookUp("Options"));
		_CheckStructure.Text = "sqlite:export.structure".LookUp("S&tructure (CREATE …)");
		_CheckData.Text = "sqlite:export.data".LookUp("&Data (INSERT)");
		_CheckIndexes.Text = "sqlite:export.indexes".LookUp("&Indexes");
		_CheckTriggers.Text = "sqlite:export.triggers".LookUp("T&riggers");
		_CheckTransaction.Text = "sqlite:export.transaction".LookUp("&Wrap in BEGIN / COMMIT");
		_CheckForeignKeys.Text = "sqlite:export.foreignkeys".LookUp("Switch &foreign keys off during the script");
		_ComboDrop.Items.AddRange([ "sqlite:export.drop.none".LookUp("Create (error if they exist)"),
									"sqlite:export.drop.drop".LookUp("DROP … IF EXISTS first"),
									"sqlite:export.drop.ifnotexists".LookUp("CREATE … IF NOT EXISTS") ]);
		_ComboDrop.SelectedIndex = 0;
		_PageOptions.AddField(string.Empty, _CheckStructure);
		_PageOptions.AddField(string.Empty, _CheckData);
		_PageOptions.AddField(string.Empty, _CheckIndexes);
		_PageOptions.AddField(string.Empty, _CheckTriggers);
		_PageOptions.AddField("sqlite:export.existing".LookUp("Existing &objects:"), _ComboDrop);
		_PageOptions.AddField("sqlite:export.rows".LookUp("Rows per I&NSERT:"), _NumberRows);
		_PageOptions.AddField(string.Empty, _CheckTransaction);
		_PageOptions.AddField(string.Empty, _CheckForeignKeys);

		_PageTarget = new("sqlite:export.page.target".LookUp("Target"));
		_RadioScriptFile.Text = "sqlite:export.target.scriptfile".LookUp("SQL &script file");
		_RadioScriptTab.Text = "sqlite:export.target.scripttab".LookUp("New script ta&b");
		_RadioDatabaseFile.Text = "sqlite:export.target.database".LookUp("SQLite &database file");
		_RadioScriptTab.Visible = (context.OpenScript is not null);

		FlowLayoutPanel radios = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
		radios.Controls.Add(_RadioScriptFile);
		radios.Controls.Add(_RadioScriptTab);
		radios.Controls.Add(_RadioDatabaseFile);
		_PageTarget.AddRow(radios);

		_PageTarget.AddField("sqlite:export.file".LookUp("&File:"), _File);
		_PageTarget.AddFooter(_LabelTarget);

		string name = (string.IsNullOrEmpty(databaseFile) ? database.Name : Path.GetFileNameWithoutExtension(databaseFile));
		string? dir = (string.IsNullOrEmpty(databaseFile) ? null : Path.GetDirectoryName(databaseFile));
		_File.Box.Text = Path.Combine((dir ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), name + ".sql");

		Pages = [_PageObjects, _PageOptions, _PageTarget];
		_UpdateControls();

		_Selector.CheckedChanged += _Input_Changed;
		foreach(CheckBox i in new[] { _CheckStructure, _CheckData, _CheckIndexes, _CheckTriggers, _CheckTransaction, _CheckForeignKeys }) { i.CheckedChanged += _Input_Changed; }
		_ComboDrop.SelectedIndexChanged += _Input_Changed;
		_NumberRows.ValueChanged += _Input_Changed;
		foreach(RadioButton i in new[] { _RadioScriptFile, _RadioScriptTab, _RadioDatabaseFile }) { i.CheckedChanged += _Target_Changed; }
		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the controls that apply to the target.</summary>
	private void _UpdateControls()
	{
		bool script = (Target != _ExportTarget.DATABASE_FILE);

		_CheckStructure.Enabled = _ComboDrop.Enabled = _NumberRows.Enabled = _CheckTransaction.Enabled = _CheckForeignKeys.Enabled = script;
		_File.Enabled = (Target != _ExportTarget.SCRIPT_TAB);
		_LabelTarget.Text = Target switch
		{
			_ExportTarget.SCRIPT_FILE => "sqlite:export.hint.script".LookUp("The script is written in UTF-8 with CRLF line endings."),
			_ExportTarget.SCRIPT_TAB => "sqlite:export.hint.tab".LookUp("The script opens in a new tab; large exports are better written to a file."),
			_ => "sqlite:export.hint.database".LookUp("The new database gets the structure and the settings of the database; the script options do not apply.")
		};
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
		return (ThemedMessageBox.Show(_PageTarget.FindForm(), "sqlite:export.replace".LookUp("The file $FILE exists. Replace it?", ("FILE", file)), Title,
									  MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the target.</summary>
	internal _ExportTarget Target
	{
		get { return (_RadioDatabaseFile.Checked ? _ExportTarget.DATABASE_FILE : _RadioScriptTab.Checked ? _ExportTarget.SCRIPT_TAB : _ExportTarget.SCRIPT_FILE); }
		set
		{
			_RadioScriptFile.Checked = (value == _ExportTarget.SCRIPT_FILE);
			_RadioScriptTab.Checked = (value == _ExportTarget.SCRIPT_TAB);
			_RadioDatabaseFile.Checked = (value == _ExportTarget.DATABASE_FILE);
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


	/// <summary>Gets the existing objects box, for tests.</summary>
	internal ComboBox _DropBox
	{
		get { return _ComboDrop; }
	}


	/// <summary>Gets the "Data" box, for tests.</summary>
	internal CheckBox _DataBox
	{
		get { return _CheckData; }
	}


	/// <summary>Gets the "Structure" box, for tests.</summary>
	internal CheckBox _StructureBox
	{
		get { return _CheckStructure; }
	}


	/// <summary>Gets if the "New script tab" option is offered, for tests.</summary>
	internal bool _OffersTab
	{
		get { return (_Context.OpenScript is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of the input.</summary>
	/// <returns>Returns the options.</returns>
	internal SqliteExportOptions _GetOptions()
	{
		bool script = (Target != _ExportTarget.DATABASE_FILE);
		SqliteExportOptions rval = new()
		{
			Structure = ((!script) || _CheckStructure.Checked),
			Data = _CheckData.Checked,
			Indexes = _CheckIndexes.Checked,
			Triggers = _CheckTriggers.Checked,
			Drop = (SqliteExportDrop) Math.Max(0, _ComboDrop.SelectedIndex),
			RowsPerInsert = (int) _NumberRows.Value,
			Transaction = _CheckTransaction.Checked,
			ForeignKeysOff = _CheckForeignKeys.Checked
		};
		if(_TableFolder is not null) { rval.Tables.AddRange(_Selector.GetChecked(_TableFolder).Select(m => m.Name)); }
		if(_ViewFolder is not null) { rval.Views.AddRange(_Selector.GetChecked(_ViewFolder).Select(m => m.Name)); }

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
			SqliteExportOptions options = _GetOptions();
			if((options.Tables.Count + options.Views.Count) == 0) { return "sqlite:export.error.noobjects".LookUp("Select at least one table or view."); }
			if((!options.Structure) && (!options.Data)) { return "sqlite:export.error.nothing".LookUp("Export the structure, the data or both."); }
			if(Target == _ExportTarget.SCRIPT_TAB) { return null; }

			string? file = _File.FullPath;
			if(file is null) { return "sqlite:export.error.nofile".LookUp("Enter a valid file name."); }
			if((!string.IsNullOrEmpty(_DatabaseFile)) && string.Equals(file, Path.GetFullPath(_DatabaseFile), StringComparison.OrdinalIgnoreCase))
			{
				return "sqlite:export.error.self".LookUp("The export cannot replace the database itself.");
			}
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		SqliteExporter exporter = new(_Database, _GetOptions());
		if(Target == _ExportTarget.SCRIPT_TAB)
		{
			string script = await Task.Run(() => exporter.GetScriptAsync(progress, cancellationToken), cancellationToken);
			_Context.OpenScript?.Invoke(script);
			return null;
		}

		string file = _File.FullPath!;
		if(!await _ConfirmReplaceAsync(file)) { return string.Empty; }

		if(Target == _ExportTarget.DATABASE_FILE)
		{
			await Task.Run(() => exporter.ExportDatabaseAsync(file, progress, cancellationToken), cancellationToken);
			return "sqlite:export.done.database".LookUp("The database $FILE has been created.", ("FILE", file));
		}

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
		return "sqlite:export.done.script".LookUp("The script has been written to $FILE.", ("FILE", file));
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


	/// <summary>Handles the change of the target: the extension of the file follows it.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Target_Changed(object? sender, EventArgs e)
	{
		if((sender is RadioButton radio) && (!radio.Checked)) { return; }

		string text = _File.Box.Text.Trim();
		string extension = Path.GetExtension(text);
		if((Target == _ExportTarget.DATABASE_FILE) && extension.Equals(".sql", StringComparison.OrdinalIgnoreCase)) { _File.Box.Text = Path.ChangeExtension(text, ".db"); }
		if((Target == _ExportTarget.SCRIPT_FILE) && extension.Equals(".db", StringComparison.OrdinalIgnoreCase)) { _File.Box.Text = Path.ChangeExtension(text, ".sql"); }

		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		bool database = (Target == _ExportTarget.DATABASE_FILE);
		_File.Browse(true, (database ? "sqlite:export.filter.database".LookUp("SQLite Databases (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|All Files (*.*)|*.*")
									 : "sqlite:export.filter.script".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*")), (database ? "db" : "sql"));
	}
}
