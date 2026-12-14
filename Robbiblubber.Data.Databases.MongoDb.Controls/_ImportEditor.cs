namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the import of a file into a MongoDB collection (Import… of a database, its folder
///          "Collections" or a collection).</summary>
/// <remarks><para>Pages: "Import" (file, format, collection, mode, upsert fields, dropping the collection, stopping at the first
///          error) and "CSV and TSV" (column names, typed column names, empty cells). The format follows the extension of the
///          file; for a database, the collection follows the name of the file until it is changed.</para>
///          <para><see cref="MongoDbImporter"/> runs on a connection of its own. The result names the counts and the first
///          errors.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ImportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly MongoDbDatabaseItem _Database;

	/// <summary>Page "Import".</summary>
	private readonly CatalogEditorPage _PageImport;

	/// <summary>Page "CSV and TSV".</summary>
	private readonly CatalogEditorPage _PageDelimited;

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Format.</summary>
	private readonly ComboBox _ComboFormat = _MongoDbTransfers._CreateFormatCombo(true);

	/// <summary>Collection.</summary>
	private readonly ComboBox _ComboCollection;

	/// <summary>Mode.</summary>
	private readonly ComboBox _ComboMode;

	/// <summary>Upsert fields.</summary>
	private readonly TextBox _TextUpsertFields = new() { Dock = DockStyle.Fill };

	/// <summary>"Drop" check box.</summary>
	private readonly CheckBox _CheckDrop = new() { AutoSize = true };

	/// <summary>"Stop at the first error" check box.</summary>
	private readonly CheckBox _CheckStop = new() { AutoSize = true };

	/// <summary>Column names.</summary>
	private readonly TextBox _TextFields = new() { Dock = DockStyle.Fill };

	/// <summary>"Typed column names" check box.</summary>
	private readonly CheckBox _CheckTypes = new() { AutoSize = true };

	/// <summary>"Leave out empty cells" check box.</summary>
	private readonly CheckBox _CheckBlanks = new() { AutoSize = true };

	/// <summary>Determines if the collection follows the name of the file.</summary>
	private bool _CollectionFromFile;

	/// <summary>Determines if the collection is being set from the name of the file.</summary>
	private bool _SettingCollection = false;

	/// <summary>Determines if documents have been imported.</summary>
	private bool _Imported = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collections">Collections of the database.</param>
	/// <param name="collection">Collection of the command, NULL for a database.</param>
	internal _ImportEditor(MongoDbDatabaseItem database, IEnumerable<string> collections, string? collection)
	{
		_Database = database;
		_CollectionFromFile = (collection is null);
		Title = "mongodb:import.title".LookUp("Import: $NAME", ("NAME", database.Name + ((collection is null) ? string.Empty : ("." + collection))));
		AcceptText = "mongodb:import.accept".LookUp("&Import");

		_ComboCollection = _MongoDbEditors._CreateCombo(collections, true);
		_ComboCollection.Width = 340;
		_ComboFormat.Width = 340;
		_ComboFormat.SelectedIndex = 0;
		_ComboMode = _MongoDbEditors._CreateCombo(["mongodb:import.mode.insert".LookUp("Insert (existing ids are errors)"),
												   "mongodb:import.mode.upsert".LookUp("Replace matching documents, insert the others"),
												   "mongodb:import.mode.merge".LookUp("Merge the fields into matching documents, insert the others"),
												   "mongodb:import.mode.delete".LookUp("Delete matching documents")]);
		_ComboMode.Width = 340;
		_ComboMode.SelectedIndex = 0;
		_CheckDrop.Text = "mongodb:import.drop".LookUp("&Drop the collection before the import");
		_CheckStop.Text = "mongodb:import.stop".LookUp("S&top at the first document that cannot be written");
		_CheckTypes.Text = "mongodb:import.types".LookUp("Column names have &types, for example age.int32() or born.date(2006-01-02)");
		_CheckBlanks.Text = "mongodb:import.blanks".LookUp("Leave out &empty cells instead of importing empty texts");

		_PageImport = new("mongodb:import.page.import".LookUp("Import"));
		_PageImport.AddField("mongodb:import.file".LookUp("&File:"), _File);
		_PageImport.AddField("mongodb:import.format".LookUp("F&ormat:"), _ComboFormat);
		_PageImport.AddField("mongodb:import.collection".LookUp("&Collection:"), _ComboCollection);
		_MongoDbEditors._AddHint(_PageImport, "mongodb:import.collectionhint".LookUp("A collection that does not exist is created."));
		_PageImport.AddField("mongodb:import.mode".LookUp("&Mode:"), _ComboMode);
		_PageImport.AddField("mongodb:import.upsertfields".LookUp("Matc&h by:"), _TextUpsertFields);
		_MongoDbEditors._AddHint(_PageImport, "mongodb:import.upserthint".LookUp("Fields that identify existing documents, separated by commas; empty for _id."));
		_PageImport.AddField(string.Empty, _CheckDrop);
		_PageImport.AddField(string.Empty, _CheckStop);
		_MongoDbEditors._AddFooter(_PageImport, "mongodb:import.hint".LookUp("The import runs without a transaction: documents written before an error or a cancellation stay."));

		_PageDelimited = new("mongodb:import.page.delimited".LookUp("CSV and TSV"));
		_PageDelimited.AddField("mongodb:import.fields".LookUp("Column &names:"), _TextFields);
		_MongoDbEditors._AddHint(_PageDelimited, "mongodb:import.fieldshint".LookUp("Separated by commas, if the file has no line of column names; empty if the first line holds them. Names with dots become nested documents (address.city)."));
		_PageDelimited.AddField(string.Empty, _CheckTypes);
		_PageDelimited.AddField(string.Empty, _CheckBlanks);

		_ComboCollection.Text = (collection ?? string.Empty);
		Pages = [_PageImport, _PageDelimited];
		_UpdateControls();

		_File.Box.TextChanged += _File_TextChanged;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
		_ComboFormat.SelectedIndexChanged += _ComboFormat_SelectedIndexChanged;
		_ComboMode.SelectedIndexChanged += _ComboFormat_SelectedIndexChanged;
		_ComboCollection.TextChanged += _ComboCollection_TextChanged;
		foreach(TextBox i in (TextBox[]) [_TextUpsertFields, _TextFields]) { i.TextChanged += _Input_Changed; }
		foreach(CheckBox i in (CheckBox[]) [_CheckDrop, _CheckStop, _CheckTypes, _CheckBlanks]) { i.CheckedChanged += _Input_Changed; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the chosen format.</summary>
	private MongoDbFileFormat _Format
	{
		get { return _MongoDbTransfers._GetFormats(true)[Math.Max(_ComboFormat.SelectedIndex, 0)]; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the fields that the format and the mode use.</summary>
	private void _UpdateControls()
	{
		bool delimited = (_Format is MongoDbFileFormat.CSV or MongoDbFileFormat.TSV);
		_TextFields.Enabled = delimited;
		_CheckTypes.Enabled = delimited;
		_CheckBlanks.Enabled = delimited;
		_TextUpsertFields.Enabled = (_ComboMode.SelectedIndex > 0);
	}


	/// <summary>Creates the importer from the input.</summary>
	/// <returns>Returns the importer.</returns>
	private MongoDbImporter _CreateImporter()
	{
		return new(_Database.Name, _ComboCollection.Text)
		{
			Format = _Format, Mode = (MongoDbImportMode) Math.Max(_ComboMode.SelectedIndex, 0), UpsertFields = _MongoDbEditors._NullIfEmpty(_TextUpsertFields.Text),
			Drop = _CheckDrop.Checked, StopOnError = _CheckStop.Checked, Fields = _MongoDbEditors._NullIfEmpty(_TextFields.Text), ColumnsHaveTypes = _CheckTypes.Checked,
			IgnoreBlanks = _CheckBlanks.Checked
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the result of an import.</summary>
	/// <param name="result">Result.</param>
	/// <param name="collection">Collection.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetResultText(MongoDbImportResult result, string collection)
	{
		static string n(long value) { return value.ToString("N0", CultureInfo.CurrentCulture); }

		List<string> parts = ["mongodb:import.done.inserted".LookUp("$COUNT inserted", ("COUNT", n(result.Inserted)))];
		if((result.Matched > 0) || (result.Upserted > 0))
		{
			parts.Add("mongodb:import.done.matched".LookUp("$COUNT matched", ("COUNT", n(result.Matched))));
			parts.Add("mongodb:import.done.modified".LookUp("$COUNT changed", ("COUNT", n(result.Modified))));
			parts.Add("mongodb:import.done.upserted".LookUp("$COUNT added", ("COUNT", n(result.Upserted))));
		}
		if(result.Deleted > 0) { parts.Add("mongodb:import.done.deleted".LookUp("$COUNT deleted", ("COUNT", n(result.Deleted)))); }
		if(result.Failed > 0) { parts.Add("mongodb:import.done.failed".LookUp("$COUNT failed", ("COUNT", n(result.Failed)))); }

		string rval = "mongodb:import.done".LookUp("$COUNT documents have been read into $NAME: $PARTS.", ("COUNT", n(result.Read)), ("NAME", collection),
												   ("PARTS", string.Join(", ", parts)));
		if(result.Errors.Count > 0) { rval += "\n\n" + string.Join("\n", result.Errors.Take(5)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
	}


	/// <summary>Gets the collection box, for tests.</summary>
	internal ComboBox _CollectionBox
	{
		get { return _ComboCollection; }
	}


	/// <summary>Gets or sets the function that answers the questions instead of the user, for tests; NULL asks the user.</summary>
	internal Func<string, bool>? _ConfirmForTest
	{
		get; set;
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
			if(file is null) { return "mongodb:transfer.error.nofilename".LookUp("Enter a valid file name."); }
			if(!File.Exists(file)) { return "mongodb:transfer.error.nofile".LookUp("The file $FILE does not exist.", ("FILE", file)); }
			return _CreateImporter().GetError();
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		MongoDbImporter importer = _CreateImporter();
		string name = (_Database.Name + "." + importer.Collection);
		if(importer.Drop && (!await _MongoDbTransfers._ConfirmAsync(_PageImport, "mongodb:import.confirmdrop".LookUp("Drop the collection $NAME with all its documents and indexes before the import? This cannot be undone.", ("NAME", name)),
																	  Title, true, _ConfirmForTest)))
		{
			return string.Empty;
		}

		string file = _File.FullPath!;
		IProgress<long> count = _MongoDbTransfers._CountProgress(progress, "mongodb:import.progress", "$COUNT documents read…");
		_Imported = true;
		MongoDbImportResult result = await Task.Run(() => importer.ImportAsync(_Database.Catalog, file, count, cancellationToken), cancellationToken);
		return _GetResultText(result, name);
	}


	/// <inheritdoc/>
	/// <remarks>The database is read again after an import, which may have created the collection.</remarks>
	public CatalogCommandResult GetResult()
	{
		return (_Imported ? new(true) : CatalogCommandResult.None);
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


	/// <summary>Handles the change of the file: the format follows its extension, the collection of a database its name.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _File_TextChanged(object? sender, EventArgs e)
	{
		string text = _File.Box.Text.Trim();
		if(MongoDbExporter.GetFormat(text) is MongoDbFileFormat format)
		{
			_ComboFormat.SelectedIndex = Array.IndexOf(_MongoDbTransfers._GetFormats(true), format);
		}
		if(_CollectionFromFile && (text.Length > 0))
		{
			_SettingCollection = true;
			try { _ComboCollection.Text = Path.GetFileNameWithoutExtension(text); }
			catch(ArgumentException) {}
			finally { _SettingCollection = false; }
		}
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the change of the collection: once the user has changed it, it no longer follows the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboCollection_TextChanged(object? sender, EventArgs e)
	{
		if(!_SettingCollection) { _CollectionFromFile = false; }
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the change of the format or the mode: the fields that they use are enabled.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboFormat_SelectedIndexChanged(object? sender, EventArgs e)
	{
		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse(false, _MongoDbTransfers._GetFilter(_Format), MongoDbExporter.GetExtension(_Format));
	}
}
