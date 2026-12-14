namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of the export of H2 databases (Export… of a database, a schema, a folder or an
///          object).</summary>
/// <remarks><para>Pages: "Objects" (the tables and views of the user schemas, one group per schema), "Options" (structure, data,
///          DROP, INSERT format, users, settings) and "Target" (script file or new script tab).</para>
///          <para>When all schemas are checked completely, the whole database is exported; when the checked schemas are complete,
///          they are exported with all of their objects; otherwise the checked tables and views (see
///          <see cref="H2ExportOptions"/>). Script files are written in UTF-8 without BOM and with CRLF line endings, like the
///          scripts of the application. <see cref="H2Exporter"/> runs on a worker thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ExportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly H2ServerItem _Database;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Schemas with the number of their tables and views.</summary>
	private readonly List<(ICatalogItem Group, int Count)> _Groups = [];

	/// <summary>"Objects" page.</summary>
	private readonly CatalogEditorPage _PageObjects;

	/// <summary>"Options" page.</summary>
	private readonly CatalogEditorPage _PageOptions;

	/// <summary>"Target" page.</summary>
	private readonly CatalogEditorPage _PageTarget;

	/// <summary>Object selection.</summary>
	private readonly CatalogObjectSelector _Selector = new() { Dock = DockStyle.Fill };

	/// <summary>Note on the selection.</summary>
	private readonly Label _LabelObjects = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 4) };

	/// <summary>"Structure" check box.</summary>
	private readonly CheckBox _CheckStructure = new() { AutoSize = true, Checked = true };

	/// <summary>"Data" check box.</summary>
	private readonly CheckBox _CheckData = new() { AutoSize = true, Checked = true };

	/// <summary>"DROP … IF EXISTS" check box.</summary>
	private readonly CheckBox _CheckDrop = new() { AutoSize = true };

	/// <summary>"One INSERT per row" check box.</summary>
	private readonly CheckBox _CheckSimple = new() { AutoSize = true };

	/// <summary>"Column names in INSERT" check box.</summary>
	private readonly CheckBox _CheckColumns = new() { AutoSize = true };

	/// <summary>"Users, roles and rights" check box.</summary>
	private readonly CheckBox _CheckUsers = new() { AutoSize = true, Checked = true };

	/// <summary>"Password hashes" check box.</summary>
	private readonly CheckBox _CheckPasswords = new() { AutoSize = true };

	/// <summary>"Settings" check box.</summary>
	private readonly CheckBox _CheckSettings = new() { AutoSize = true };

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
	/// <param name="groups">User schemas with their tables and views.</param>
	/// <param name="selected">Item to check: a schema, the folder Tables or Views of a schema, a table or a view; NULL checks all.</param>
	/// <param name="context">Context of the command.</param>
	internal _ExportEditor(H2ServerItem database, IEnumerable<(ICatalogItem Group, List<ICatalogItem> Objects)> groups, ICatalogItem? selected, CatalogCommandContext context)
	{
		_Database = database;
		_Context = context;

		Title = "h2:export.title".LookUp("Export: $name", ("name", database.DisplayName));
		AcceptText = "h2:export.accept".LookUp("&Export");

		_PageObjects = new("h2:export.page.objects".LookUp("Objects"));
		_PageObjects.AddFill(_Selector);
		_LabelObjects.MaximumSize = new Size(560, 0);
		_PageObjects.AddFooter(_LabelObjects);
		foreach((ICatalogItem Group, List<ICatalogItem> Objects) i in groups)
		{
			_Groups.Add((i.Group, i.Objects.Count));
			_Selector.AddGroup(i.Group, i.Objects, ((selected is null) || ReferenceEquals(selected, i.Group)));
		}
		if(selected is CatalogFolder folder)
		{
			foreach(ICatalogItem i in groups.SelectMany(m => m.Objects).Where(m => ReferenceEquals(m.Parent, folder))) { _Selector.SetChecked(i); }
		}
		else if(selected is H2TableItem) { _Selector.SetChecked(selected); }

		_PageOptions = new("h2:export.page.options".LookUp("Options"));
		_CheckStructure.Text = "h2:export.structure".LookUp("S&tructure (CREATE …, constraints, indexes, triggers, comments)");
		_CheckData.Text = "h2:export.data".LookUp("&Data (INSERT)");
		_CheckDrop.Text = "h2:export.drop".LookUp("DROP … IF EXISTS &first (tables with CASCADE)");
		_CheckSimple.Text = "h2:export.simple".LookUp("One INSERT per &row");
		_CheckColumns.Text = "h2:export.columns".LookUp("&Column names in INSERT");
		_CheckUsers.Text = "h2:export.users".LookUp("&Users, roles and rights (whole database only)");
		_CheckPasswords.Text = "h2:export.passwords".LookUp("&Password hashes of the users");
		_CheckSettings.Text = "h2:export.settings".LookUp("&Settings of the database (SET …)");
		_PageOptions.AddField(string.Empty, _CheckStructure);
		_PageOptions.AddField(string.Empty, _CheckData);
		_PageOptions.AddField(string.Empty, _CheckDrop);
		_PageOptions.AddField(string.Empty, _CheckSimple);
		_PageOptions.AddField(string.Empty, _CheckColumns);
		_PageOptions.AddField(string.Empty, _CheckUsers);
		_PageOptions.AddField(string.Empty, _CheckPasswords);
		_PageOptions.AddField(string.Empty, _CheckSettings);

		_PageTarget = new("h2:export.page.target".LookUp("Target"));
		_RadioScriptFile.Text = "h2:export.target.scriptfile".LookUp("SQL &script file");
		_RadioScriptTab.Text = "h2:export.target.scripttab".LookUp("New script ta&b");
		_RadioScriptTab.Visible = (context.OpenScript is not null);

		FlowLayoutPanel radios = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
		radios.Controls.Add(_RadioScriptFile);
		radios.Controls.Add(_RadioScriptTab);
		_PageTarget.AddRow(radios);

		_PageTarget.AddField("h2:export.file".LookUp("&File:"), _File);
		_PageTarget.AddFooter(_LabelTarget);
		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), _GetFileName(database) + ".sql");

		Pages = [_PageObjects, _PageOptions, _PageTarget];
		_UpdateControls();

		_Selector.CheckedChanged += _Options_Changed;
		foreach(CheckBox i in new[] { _CheckStructure, _CheckData, _CheckDrop, _CheckSimple, _CheckColumns, _CheckUsers, _CheckPasswords, _CheckSettings }) { i.CheckedChanged += _Options_Changed; }
		foreach(RadioButton i in new[] { _RadioScriptFile, _RadioScriptTab }) { i.CheckedChanged += _Options_Changed; }
		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of a script file for a database: the last part of its name without characters that file names
	///          cannot hold.</summary>
	/// <param name="database">Database.</param>
	/// <returns>Returns the name without extension.</returns>
	internal static string _GetFileName(ICatalogItem database)
	{
		string rval = database.Name.TrimEnd('/', '\\', ':');
		int n = rval.LastIndexOfAny(['/', '\\', ':']);
		if(n >= 0) { rval = rval[(n + 1)..]; }

		char[] invalid = Path.GetInvalidFileNameChars();
		rval = new string(rval.Where(m => !invalid.Contains(m)).ToArray()).Trim();
		return ((rval.Length == 0) ? "h2" : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the whole database is checked: all schemas with all of their tables and views.</summary>
	/// <returns>Returns TRUE if the whole database is checked.</returns>
	private bool _IsWhole()
	{
		return _Groups.All(m => (m.Count == 0) || (_Selector.GetChecked(m.Group).Count == m.Count));
	}


	/// <summary>Enables the controls that apply to the selection, the options and the target, and shows what is exported.</summary>
	private void _UpdateControls()
	{
		bool structure = _CheckStructure.Checked, whole = _IsWhole();
		H2ExportOptions options = _GetOptions();

		_CheckDrop.Enabled = _CheckSettings.Enabled = structure;
		_CheckSimple.Enabled = _CheckColumns.Enabled = _CheckData.Checked;
		_CheckUsers.Enabled = (structure && whole);
		_CheckPasswords.Enabled = (_CheckUsers.Enabled && _CheckUsers.Checked);

		if(whole) { _LabelObjects.Text = "h2:export.hint.whole".LookUp("The whole database is exported: all schemas with all of their objects."); }
		else if(options.Items.Count == 0) { _LabelObjects.Text = string.Empty; }
		else if(options.Items.All(m => m is H2SchemaItem)) { _LabelObjects.Text = "h2:export.hint.schemas".LookUp("The checked schemas are exported with all of their objects."); }
		else { _LabelObjects.Text = "h2:export.hint.tables".LookUp("The checked tables and views are exported; H2 adds the sequences, domains and functions of their schemas."); }

		_File.Enabled = _RadioScriptFile.Checked;
		_LabelTarget.Text = (_RadioScriptFile.Checked ? "h2:export.hint.script".LookUp("The script is written in UTF-8 with CRLF line endings; Import… runs it.")
													  : "h2:export.hint.tab".LookUp("The script opens in a new tab; large exports are better written to a file."));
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
		return (ThemedMessageBox.Show(_PageTarget.FindForm(), "h2:export.replace".LookUp("The file $file exists. Replace it?", ("file", file)), Title,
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


	/// <summary>Gets the note on the selection, for tests.</summary>
	internal string _ObjectsHint
	{
		get { return _LabelObjects.Text; }
	}


	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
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


	/// <summary>Gets the "DROP … IF EXISTS" box, for tests.</summary>
	internal CheckBox _DropBox
	{
		get { return _CheckDrop; }
	}


	/// <summary>Gets the "One INSERT per row" box, for tests.</summary>
	internal CheckBox _SimpleBox
	{
		get { return _CheckSimple; }
	}


	/// <summary>Gets the "Users, roles and rights" box, for tests.</summary>
	internal CheckBox _UsersBox
	{
		get { return _CheckUsers; }
	}


	/// <summary>Gets the "Password hashes" box, for tests.</summary>
	internal CheckBox _PasswordsBox
	{
		get { return _CheckPasswords; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of the input.</summary>
	/// <returns>Returns the options; without items when the whole database is checked.</returns>
	internal H2ExportOptions _GetOptions()
	{
		H2ExportOptions rval = new()
		{
			Structure = _CheckStructure.Checked,
			Data = _CheckData.Checked,
			Drop = _CheckDrop.Checked,
			OneRowPerInsert = _CheckSimple.Checked,
			ColumnNames = _CheckColumns.Checked,
			Users = _CheckUsers.Checked,
			Passwords = _CheckPasswords.Checked,
			Settings = _CheckSettings.Checked
		};
		if(_IsWhole()) { return rval; }

		foreach((ICatalogItem Group, int Count) i in _Groups)
		{
			IReadOnlyList<ICatalogItem> items = _Selector.GetChecked(i.Group);
			if((items.Count == i.Count) && (i.Count > 0)) { rval.Items.Add(i.Group); }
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
			if((!_IsWhole()) && (_GetOptions().Items.Count == 0)) { return "h2:export.error.noobjects".LookUp("Select at least one table or view."); }
			if((!_CheckStructure.Checked) && (!_CheckData.Checked)) { return "h2:export.error.nothing".LookUp("Export the structure, the data or both."); }
			if(ToTab) { return null; }

			if(_File.FullPath is null) { return "h2:export.error.nofile".LookUp("Enter a valid file name."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		H2Exporter exporter = new(_Database.Catalog, _GetOptions());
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
		return "h2:export.done".LookUp("The script has been written to $file.", ("file", file));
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


	/// <summary>Handles the changes of the selection, the options and the target: the controls that apply are enabled.</summary>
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
		_File.Browse(true, "h2:export.filter".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*"), "sql");
	}
}
