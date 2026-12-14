namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the import into SQLite databases (Import… of a database or its "Tables" folder).</summary>
/// <remarks><para>Pages: "Source" (SQL script file or SQLite database file), "Objects" (tables and views of a database file),
///          "Options" (transaction and errors of a script; existing objects, data, indexes and triggers of a database file) and
///          "Result" (the failed statements of a script).</para>
///          <para>The objects of a database file are read when the file is chosen or its name has not changed for a moment; the file
///          is opened read-only for that. <see cref="SqliteImporter"/> runs on a worker thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ImportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>File of the database, NULL or empty for a database in memory.</summary>
	private readonly string? _DatabaseFile;

	/// <summary>"Source" page.</summary>
	private readonly CatalogEditorPage _PageSource;

	/// <summary>"Objects" page.</summary>
	private readonly CatalogEditorPage _PageObjects;

	/// <summary>"Options" page.</summary>
	private readonly CatalogEditorPage _PageOptions;

	/// <summary>"Result" page.</summary>
	private readonly CatalogEditorPage _PageResult;

	/// <summary>"Script file" option.</summary>
	private readonly RadioButton _RadioScript = new() { AutoSize = true, Checked = true };

	/// <summary>"Database file" option.</summary>
	private readonly RadioButton _RadioDatabase = new() { AutoSize = true };

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Note on the source.</summary>
	private readonly Label _LabelSource = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Object selection.</summary>
	private readonly CatalogObjectSelector _Selector = new() { Dock = DockStyle.Fill };

	/// <summary>State of the object selection: why it is empty or that it is being read.</summary>
	private readonly Label _LabelObjects = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>"One transaction" check box.</summary>
	private readonly CheckBox _CheckTransaction = new() { AutoSize = true, Checked = true };

	/// <summary>"Stop at the first error" check box.</summary>
	private readonly CheckBox _CheckStop = new() { AutoSize = true, Checked = true };

	/// <summary>Existing objects.</summary>
	private readonly ComboBox _ComboExisting = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"Data" check box.</summary>
	private readonly CheckBox _CheckData = new() { AutoSize = true, Checked = true };

	/// <summary>"Indexes" check box.</summary>
	private readonly CheckBox _CheckIndexes = new() { AutoSize = true, Checked = true };

	/// <summary>"Triggers" check box.</summary>
	private readonly CheckBox _CheckTriggers = new() { AutoSize = true, Checked = true };

	/// <summary>Result of a script.</summary>
	private readonly TextBox _TextResult = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill };

	/// <summary>Timer that reads the objects when the file name has not changed for a moment.</summary>
	private readonly System.Windows.Forms.Timer _Timer = new() { Interval = 600 };

	/// <summary>Folder of the tables of the database file, NULL if none has been read.</summary>
	private ICatalogItem? _TableFolder = null;

	/// <summary>Folder of the views of the database file, NULL if none has been read.</summary>
	private ICatalogItem? _ViewFolder = null;

	/// <summary>Running read of the objects, NULL for none.</summary>
	private Task? _Loading = null;

	/// <summary>File of the running read of the objects, NULL for none.</summary>
	private string? _LoadingFile = null;

	/// <summary>File whose objects are shown, NULL for none.</summary>
	private string? _LoadedFile = null;

	/// <summary>Error of reading the objects, NULL if there is none.</summary>
	private string? _LoadError = null;

	/// <summary>Determines if something has been imported.</summary>
	private bool _Imported = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="databaseFile">File of the database, NULL or empty for a database in memory.</param>
	internal _ImportEditor(SqliteDatabaseItem database, string? databaseFile)
	{
		_Database = database;
		_DatabaseFile = databaseFile;

		Title = "sqlite:import.title".LookUp("Import: $NAME", ("NAME", database.DisplayName));
		AcceptText = "sqlite:import.accept".LookUp("&Import");

		_PageSource = new("sqlite:import.page.source".LookUp("Source"));
		_RadioScript.Text = "sqlite:import.source.script".LookUp("SQL &script file");
		_RadioDatabase.Text = "sqlite:import.source.database".LookUp("SQLite &database file");
		FlowLayoutPanel radios = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
		radios.Controls.Add(_RadioScript);
		radios.Controls.Add(_RadioDatabase);
		_PageSource.AddRow(radios);
		_PageSource.AddField("sqlite:import.file".LookUp("&File:"), _File);
		_PageSource.AddFooter(_LabelSource);

		_PageObjects = new("sqlite:import.page.objects".LookUp("Objects"));
		_PageObjects.AddRow(_LabelObjects);
		_PageObjects.AddFill(_Selector);

		_PageOptions = new("sqlite:import.page.options".LookUp("Options"));
		_CheckTransaction.Text = "sqlite:import.transaction".LookUp("Run the script in one &transaction");
		_CheckStop.Text = "sqlite:import.stop".LookUp("Sto&p at the first error");
		_ComboExisting.Items.AddRange([ "sqlite:import.existing.error".LookUp("Error (import nothing)"),
										"sqlite:import.existing.skip".LookUp("Skip"),
										"sqlite:import.existing.replace".LookUp("Replace (DROP and create)"),
										"sqlite:import.existing.append".LookUp("Append rows") ]);
		_ComboExisting.SelectedIndex = 0;
		_CheckData.Text = "sqlite:import.data".LookUp("&Data (rows)");
		_CheckIndexes.Text = "sqlite:import.indexes".LookUp("Inde&xes");
		_CheckTriggers.Text = "sqlite:import.triggers".LookUp("T&riggers");
		_PageOptions.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 4), Text = "sqlite:import.options.script".LookUp("SQL script:") });
		_PageOptions.AddField(string.Empty, _CheckTransaction);
		_PageOptions.AddField(string.Empty, _CheckStop);
		_PageOptions.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = "sqlite:import.options.database".LookUp("SQLite database file:") });
		_PageOptions.AddField("sqlite:import.existing".LookUp("&Existing objects:"), _ComboExisting);
		_PageOptions.AddField(string.Empty, _CheckData);
		_PageOptions.AddField(string.Empty, _CheckIndexes);
		_PageOptions.AddField(string.Empty, _CheckTriggers);

		_PageResult = new("sqlite:import.page.result".LookUp("Result"));
		_PageResult.AddFill(_TextResult);

		string? dir = (string.IsNullOrEmpty(databaseFile) ? null : Path.GetDirectoryName(databaseFile));
		_File.Box.Text = Path.Combine((dir ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), "import.sql");

		Pages = [_PageSource, _PageObjects, _PageOptions, _PageResult];
		_UpdateControls();

		_RadioScript.CheckedChanged += _Source_Changed;
		_RadioDatabase.CheckedChanged += _Source_Changed;
		_File.Box.TextChanged += _File_TextChanged;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
		_Selector.CheckedChanged += _Input_Changed;
		foreach(CheckBox i in new[] { _CheckTransaction, _CheckStop, _CheckData, _CheckIndexes, _CheckTriggers }) { i.CheckedChanged += _Input_Changed; }
		_ComboExisting.SelectedIndexChanged += _Input_Changed;
		_Timer.Tick += _Timer_Tick;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the result text of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the text: a summary and the failed statements.</returns>
	private static string _GetResultText(SqliteScriptResult result)
	{
		StringBuilder rval = new();
		rval.AppendLine(_GetSummary(result));
		foreach(SqliteScriptError i in result.Errors)
		{
			string statement = i.Statement.ReplaceLineEndings(" ");
			if(statement.Length > 200) { statement = statement[..200] + "…"; }

			rval.AppendLine();
			rval.AppendLine("sqlite:import.result.error".LookUp("Statement $NUMBER (line $LINE): $MESSAGE", ("NUMBER", i.Number.ToString(CultureInfo.CurrentCulture)),
																("LINE", i.Line.ToString(CultureInfo.CurrentCulture)), ("MESSAGE", i.Message)));
			rval.AppendLine("    " + statement);
		}
		return rval.ToString();
	}


	/// <summary>Builds the summary of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the summary.</returns>
	private static string _GetSummary(SqliteScriptResult result)
	{
		string rval = "sqlite:import.result.summary".LookUp("$EXECUTED of $COUNT statements executed, $ERRORS errors, $SKIPPED skipped.",
															 ("EXECUTED", result.Executed.ToString("N0", CultureInfo.CurrentCulture)),
															 ("COUNT", result.Statements.ToString("N0", CultureInfo.CurrentCulture)),
															 ("ERRORS", result.Errors.Count.ToString("N0", CultureInfo.CurrentCulture)),
															 ("SKIPPED", result.Skipped.ToString("N0", CultureInfo.CurrentCulture)));
		if(result.RolledBack) { rval += " " + "sqlite:import.result.rolledback".LookUp("The changes have been rolled back."); }
		else if(result.Stopped) { rval += " " + "sqlite:import.result.stopped".LookUp("The script has stopped at the error."); }
		if(result.CommittedOpenTransaction) { rval += " " + "sqlite:import.result.committed".LookUp("A transaction that the script left open has been committed."); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the controls that apply to the source and shows the state of the objects.</summary>
	private void _UpdateControls()
	{
		bool database = (Source == _ImportSource.DATABASE_FILE);

		_CheckTransaction.Enabled = _CheckStop.Enabled = (!database);
		_ComboExisting.Enabled = _CheckData.Enabled = _CheckIndexes.Enabled = _CheckTriggers.Enabled = _Selector.Enabled = database;
		_LabelSource.Text = (database ? "sqlite:import.hint.database".LookUp("The objects are copied in one transaction; an error imports nothing.")
									  : "sqlite:import.hint.script".LookUp("The script runs on the connection of the explorer; client commands are skipped."));
		_LabelObjects.Text = ((!database) ? "sqlite:import.objects.script".LookUp("A script imports what it contains.") :
							  (_LoadError is not null) ? _LoadError :
							  (_LoadedFile is null) ? "sqlite:import.objects.none".LookUp("Choose a database file on the Source tab.") :
							  "sqlite:import.objects.file".LookUp("Objects of $FILE:", ("FILE", Path.GetFileName(_LoadedFile))));
	}


	/// <summary>Reads the tables and views of a database file and shows them, all checked.</summary>
	/// <param name="file">File, NULL for none.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>The selection is filled only if no other file has been chosen meanwhile.</remarks>
	private async Task _LoadAsync(string? file)
	{
		_Selector.Clear();
		_TableFolder = _ViewFolder = null;
		_LoadedFile = null;
		_LoadError = null;

		if((file is not null) && File.Exists(file))
		{
			_LabelObjects.Text = "sqlite:import.objects.loading".LookUp("Reading the objects…");
			CatalogFolder? tables = null, views = null;
			List<ICatalogItem> tableItems = [], viewItems = [];
			string? error = null;
			try
			{
				SqliteProvider provider = new() { File = file, ReadOnly = true };
				try
				{
					await provider.OpenAsync();
					SqliteDatabaseItem database = (SqliteDatabaseItem) provider.Catalog.Items[0];
					tables = await _SqliteObjects._GetFolderAsync(database, CatalogKind.Table, CancellationToken.None);
					views = await _SqliteObjects._GetFolderAsync(database, CatalogKind.View, CancellationToken.None);
					tableItems = await _SqliteObjects._GetUserObjectsAsync(tables, CancellationToken.None);
					viewItems = await _SqliteObjects._GetUserObjectsAsync(views, CancellationToken.None);
				}
				finally { await provider.DisposeAsync(); }
			}
			catch(Exception ex) { error = "sqlite:import.objects.error".LookUp("The file cannot be read: $MESSAGE", ("MESSAGE", ex.Message)); }
			finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); }

			if(!string.Equals(file, _File.FullPath, StringComparison.OrdinalIgnoreCase)) { return; }
			if(error is null)
			{
				if(tables is not null) { _Selector.AddGroup(tables, tableItems, true); }
				if(views is not null) { _Selector.AddGroup(views, viewItems, true); }
				_TableFolder = tables;
				_ViewFolder = views;
				_LoadedFile = file;
			}
			_LoadError = error;
		}

		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the source.</summary>
	internal _ImportSource Source
	{
		get { return (_RadioDatabase.Checked ? _ImportSource.DATABASE_FILE : _ImportSource.SCRIPT_FILE); }
		set
		{
			_RadioScript.Checked = (value == _ImportSource.SCRIPT_FILE);
			_RadioDatabase.Checked = (value == _ImportSource.DATABASE_FILE);
		}
	}


	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
	}


	/// <summary>Gets the object selection, for tests.</summary>
	internal CatalogObjectSelector _ObjectSelector
	{
		get { return _Selector; }
	}


	/// <summary>Gets the existing objects box, for tests.</summary>
	internal ComboBox _ExistingBox
	{
		get { return _ComboExisting; }
	}


	/// <summary>Gets the "One transaction" box, for tests.</summary>
	internal CheckBox _TransactionBox
	{
		get { return _CheckTransaction; }
	}


	/// <summary>Gets the "Stop at the first error" box, for tests.</summary>
	internal CheckBox _StopBox
	{
		get { return _CheckStop; }
	}


	/// <summary>Gets the result text, for tests.</summary>
	internal string _ResultText
	{
		get { return _TextResult.Text; }
	}


	/// <summary>Gets the text above the object selection, for tests.</summary>
	internal string _ObjectsText
	{
		get { return _LabelObjects.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the tables and views of the database file and shows them, all checked.</summary>
	/// <returns>Returns a task.</returns>
	/// <remarks>Errors are shown above the selection. The file is opened read-only and closed again.</remarks>
	internal async Task _LoadObjectsAsync()
	{
		_Timer.Stop();
		string? file = _File.FullPath;
		if(string.Equals(file, _LoadingFile, StringComparison.OrdinalIgnoreCase) && (_Loading is not null))
		{
			await _Loading;
			return;
		}
		if(string.Equals(file, _LoadedFile, StringComparison.OrdinalIgnoreCase) && (_LoadError is null)) { return; }

		_LoadingFile = file;
		Task loading = _LoadAsync(file);
		_Loading = loading;
		try { await loading; }
		finally
		{
			if(_Loading == loading)
			{
				_Loading = null;
				_LoadingFile = null;
			}
		}
	}


	/// <summary>Gets the options of the input for a database file.</summary>
	/// <returns>Returns the options.</returns>
	internal SqliteImportOptions _GetOptions()
	{
		SqliteImportOptions rval = new()
		{
			Existing = (SqliteImportExisting) Math.Max(0, _ComboExisting.SelectedIndex),
			Data = _CheckData.Checked,
			Indexes = _CheckIndexes.Checked,
			Triggers = _CheckTriggers.Checked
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
			string? file = _File.FullPath;
			if(file is null) { return "sqlite:import.error.nofilename".LookUp("Enter a valid file name."); }
			if(!File.Exists(file)) { return "sqlite:import.error.nofile".LookUp("The file $FILE does not exist.", ("FILE", file)); }
			if(Source == _ImportSource.SCRIPT_FILE) { return null; }

			if((!string.IsNullOrEmpty(_DatabaseFile)) && string.Equals(file, Path.GetFullPath(_DatabaseFile), StringComparison.OrdinalIgnoreCase))
			{
				return "sqlite:import.error.self".LookUp("The database cannot be imported into itself.");
			}
			if(_LoadError is not null) { return _LoadError; }
			if(!string.Equals(file, _LoadedFile, StringComparison.OrdinalIgnoreCase)) { return "sqlite:import.objects.loading".LookUp("Reading the objects…"); }

			SqliteImportOptions options = _GetOptions();
			if((options.Tables.Count + options.Views.Count) == 0) { return "sqlite:export.error.noobjects".LookUp("Select at least one table or view."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string file = _File.FullPath!;
		SqliteImporter importer = new(_Database);
		if(Source == _ImportSource.DATABASE_FILE)
		{
			SqliteImportOptions options = _GetOptions();
			_Imported = true;
			await Task.Run(() => importer.ImportDatabaseAsync(file, options, progress, cancellationToken), cancellationToken);
			_TextResult.Text = string.Empty;
			return "sqlite:import.done.database".LookUp("The objects of $FILE have been imported.", ("FILE", file));
		}

		SqliteScriptOptions scriptOptions = new() { Transaction = _CheckTransaction.Checked, StopOnError = _CheckStop.Checked };
		_Imported = true;
		SqliteScriptResult result = await Task.Run(async () =>
		{
			string script;
			using(StreamReader reader = new(file, new UTF8Encoding(false), true)) { script = await reader.ReadToEndAsync(cancellationToken); }
			return await importer.ExecuteScriptAsync(script, scriptOptions, progress, cancellationToken);
		}, cancellationToken);

		_TextResult.Text = _GetResultText(result);
		string rval = _GetSummary(result);
		if(result.Errors.Count > 0) { rval += " " + "sqlite:import.result.see".LookUp("See the Result tab."); }

		return rval;
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return (_Imported ? new(true) : CatalogCommandResult.None);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		_Timer.Dispose();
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


	/// <summary>Handles the change of the source: the extension of the file follows it, the objects of a database file are read.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Source_Changed(object? sender, EventArgs e)
	{
		if((sender is RadioButton radio) && (!radio.Checked)) { return; }

		string text = _File.Box.Text.Trim();
		string extension = Path.GetExtension(text);
		if((Source == _ImportSource.DATABASE_FILE) && extension.Equals(".sql", StringComparison.OrdinalIgnoreCase)) { _File.Box.Text = Path.ChangeExtension(text, ".db"); }
		if((Source == _ImportSource.SCRIPT_FILE) && extension.Equals(".db", StringComparison.OrdinalIgnoreCase)) { _File.Box.Text = Path.ChangeExtension(text, ".sql"); }

		_UpdateControls();
		if(Source == _ImportSource.DATABASE_FILE) { _Timer.Start(); }
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the TextChanged event of the file: the objects of a database file are read when the name stays.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _File_TextChanged(object? sender, EventArgs e)
	{
		if(Source == _ImportSource.DATABASE_FILE)
		{
			_Timer.Stop();
			_Timer.Start();
		}
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Tick event of the timer: the objects are read.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Timer_Tick(object? sender, EventArgs e)
	{
		_Timer.Stop();
		await _LoadObjectsAsync();
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		bool database = (Source == _ImportSource.DATABASE_FILE);
		if(!_File.Browse(false, (database ? "sqlite:export.filter.database".LookUp("SQLite Databases (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|All Files (*.*)|*.*")
										  : "sqlite:export.filter.script".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*")), (database ? "db" : "sql")))
		{
			return;
		}
		if(database) { await _LoadObjectsAsync(); }
	}
}
