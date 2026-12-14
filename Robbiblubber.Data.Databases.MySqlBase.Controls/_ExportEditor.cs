namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of the export of the MySQL family (Export… of the server, a database, a folder or an
///          object).</summary>
/// <remarks><para>Pages: "Objects" (the objects of the databases, one group per database), "Options" (structure, data,
///          triggers, DROP, CREATE DATABASE, definers, rows per INSERT) and "Target" (script file or new script tab).</para>
///          <para>A database whose objects are all checked is exported as database. Script files are written in UTF-8 without BOM
///          and with CRLF line endings, like the scripts of the application. <see cref="MySqlBaseExporter"/> runs on a worker
///          thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ExportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Databases with the number of their objects.</summary>
	private readonly List<(MySqlBaseDatabaseItem Group, int Count)> _Groups = [];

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

	/// <summary>"Triggers" check box.</summary>
	private readonly CheckBox _CheckTriggers = new() { AutoSize = true, Checked = true };

	/// <summary>"DROP … IF EXISTS" check box.</summary>
	private readonly CheckBox _CheckDrop = new() { AutoSize = true };

	/// <summary>"CREATE DATABASE IF NOT EXISTS and USE" check box.</summary>
	private readonly CheckBox _CheckCreateDatabase = new() { AutoSize = true };

	/// <summary>"Keep the DEFINER clauses" check box.</summary>
	private readonly CheckBox _CheckDefiners = new() { AutoSize = true };

	/// <summary>Rows per INSERT.</summary>
	private readonly NumericUpDown _NumberRows = new() { Minimum = 1, Maximum = 10000, Value = 100, TextAlign = HorizontalAlignment.Right, Width = 100 };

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
	/// <param name="catalog">Catalog.</param>
	/// <param name="name">Name of the server or the database, for the title and the file name.</param>
	/// <param name="groups">Databases with their objects.</param>
	/// <param name="selected">Item to check: a database, a folder of a database or an object; NULL checks the default database
	///                        of the connection, or all databases if there is none.</param>
	/// <param name="context">Context of the command.</param>
	internal _ExportEditor(MySqlBaseCatalog catalog, string name, IEnumerable<(MySqlBaseDatabaseItem Group, List<ICatalogItem> Objects)> groups, ICatalogItem? selected,
						   CatalogCommandContext context)
	{
		_Catalog = catalog;
		_Context = context;

		Title = "mysqlbase:export.title".LookUp("Export: $name", ("name", name));
		AcceptText = "mysqlbase:export.accept".LookUp("&Export");

		List<(MySqlBaseDatabaseItem Group, List<ICatalogItem> Objects)> list = groups.ToList();
		bool hasDefault = list.Any(m => m.Group.IsDefault);
		_PageObjects = new("mysqlbase:export.page.objects".LookUp("Objects"));
		_PageObjects.AddFill(_Selector);
		foreach((MySqlBaseDatabaseItem Group, List<ICatalogItem> Objects) i in list)
		{
			_Groups.Add((i.Group, i.Objects.Count));
			bool check = ((selected is null) ? ((!hasDefault) || i.Group.IsDefault) : ReferenceEquals(selected, i.Group));
			_Selector.AddGroup(i.Group, i.Objects, check);
		}
		if(selected is CatalogFolder folder)
		{
			foreach(ICatalogItem i in list.SelectMany(m => m.Objects).Where(m => ReferenceEquals(m.Parent, folder))) { _Selector.SetChecked(i); }
		}
		else if((selected is not null) && (selected is not MySqlBaseDatabaseItem)) { _Selector.SetChecked(selected); }

		_PageOptions = new("mysqlbase:export.page.options".LookUp("Options"));
		_CheckStructure.Text = "mysqlbase:export.structure".LookUp("S&tructure (CREATE …)");
		_CheckData.Text = "mysqlbase:export.data".LookUp("&Data (rows, values of sequences)");
		_CheckTriggers.Text = "mysqlbase:export.triggers".LookUp("T&riggers");
		_CheckDrop.Text = "mysqlbase:export.drop".LookUp("DROP … IF EXISTS &first");
		_CheckCreateDatabase.Text = "mysqlbase:export.createdatabase".LookUp("CREATE DATA&BASE IF NOT EXISTS and USE");
		_CheckDefiners.Text = "mysqlbase:export.definers".LookUp("Keep the DEFINER c&lauses");
		_PageOptions.AddField(string.Empty, _CheckStructure);
		_PageOptions.AddField(string.Empty, _CheckData);
		_PageOptions.AddField(string.Empty, _CheckTriggers);
		_PageOptions.AddField(string.Empty, _CheckDrop);
		_PageOptions.AddField(string.Empty, _CheckCreateDatabase);
		_PageOptions.AddField(string.Empty, _CheckDefiners);
		_PageOptions.AddField("mysqlbase:export.rows".LookUp("Rows per I&NSERT:"), _NumberRows);

		_PageTarget = new("mysqlbase:export.page.target".LookUp("Target"));
		_RadioScriptFile.Text = "mysqlbase:export.target.scriptfile".LookUp("SQL &script file");
		_RadioScriptTab.Text = "mysqlbase:export.target.scripttab".LookUp("New script ta&b");
		_RadioScriptTab.Visible = (context.OpenScript is not null);

		FlowLayoutPanel radios = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
		radios.Controls.Add(_RadioScriptFile);
		radios.Controls.Add(_RadioScriptTab);
		_PageTarget.AddRow(radios);

		_PageTarget.AddField("mysqlbase:export.file".LookUp("&File:"), _File);
		_PageTarget.AddFooter(_LabelTarget);
		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), _GetFileName(name) + ".sql");

		Pages = [_PageObjects, _PageOptions, _PageTarget];
		_UpdateControls();

		_Selector.CheckedChanged += _Input_Changed;
		foreach(CheckBox i in new[] { _CheckStructure, _CheckData, _CheckTriggers, _CheckDrop, _CheckCreateDatabase, _CheckDefiners }) { i.CheckedChanged += _Options_Changed; }
		_NumberRows.ValueChanged += _Input_Changed;
		foreach(RadioButton i in new[] { _RadioScriptFile, _RadioScriptTab }) { i.CheckedChanged += _Options_Changed; }
		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a file name for a name: characters that file names cannot have are replaced with underscores.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the file name without extension.</returns>
	private static string _GetFileName(string name)
	{
		StringBuilder rval = new(name.Length);
		foreach(char i in name) { rval.Append((Path.GetInvalidFileNameChars().Contains(i) || (i == ':')) ? '_' : i); }
		return ((rval.Length == 0) ? "export" : rval.ToString());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the controls that apply to the options and the target.</summary>
	private void _UpdateControls()
	{
		_CheckTriggers.Enabled = _CheckDrop.Enabled = _CheckDefiners.Enabled = _CheckStructure.Checked;
		_NumberRows.Enabled = _CheckData.Checked;
		_File.Enabled = _RadioScriptFile.Checked;
		_LabelTarget.Text = (_RadioScriptFile.Checked ? "mysqlbase:export.hint.script".LookUp("The script is written in UTF-8 with CRLF line endings; the command line client and Import… run it.")
													  : "mysqlbase:export.hint.tab".LookUp("The script opens in a new tab; large exports are better written to a file."));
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
		return (ThemedMessageBox.Show(_PageTarget.FindForm(), "mysqlbase:export.replace".LookUp("The file $file exists. Replace it?", ("file", file)), Title,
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


	/// <summary>Gets the "Triggers" box, for tests.</summary>
	internal CheckBox _TriggersBox
	{
		get { return _CheckTriggers; }
	}


	/// <summary>Gets the "DROP … IF EXISTS" box, for tests.</summary>
	internal CheckBox _DropBox
	{
		get { return _CheckDrop; }
	}


	/// <summary>Gets the "CREATE DATABASE IF NOT EXISTS and USE" box, for tests.</summary>
	internal CheckBox _CreateDatabaseBox
	{
		get { return _CheckCreateDatabase; }
	}


	/// <summary>Gets the "Keep the DEFINER clauses" box, for tests.</summary>
	internal CheckBox _DefinersBox
	{
		get { return _CheckDefiners; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of the input.</summary>
	/// <returns>Returns the options.</returns>
	internal MySqlBaseExportOptions _GetOptions()
	{
		MySqlBaseExportOptions rval = new()
		{
			Structure = _CheckStructure.Checked,
			Data = _CheckData.Checked,
			Triggers = _CheckTriggers.Checked,
			Drop = _CheckDrop.Checked,
			CreateDatabase = _CheckCreateDatabase.Checked,
			Definers = _CheckDefiners.Checked,
			RowsPerInsert = (int) _NumberRows.Value
		};
		foreach((MySqlBaseDatabaseItem Group, int Count) i in _Groups)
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
			MySqlBaseExportOptions options = _GetOptions();
			if(options.Items.Count == 0) { return "mysqlbase:export.error.noobjects".LookUp("Select at least one object."); }
			if((!options.Structure) && (!options.Data)) { return "mysqlbase:export.error.nothing".LookUp("Export the structure, the data or both."); }
			if(ToTab) { return null; }

			if(_File.FullPath is null) { return "mysqlbase:export.error.nofile".LookUp("Enter a valid file name."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		MySqlBaseExporter exporter = new(_Catalog, _GetOptions());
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
		return "mysqlbase:export.done".LookUp("The script has been written to $file.", ("file", file));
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
		_File.Browse(true, "mysqlbase:export.filter".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*"), "sql");
	}
}
