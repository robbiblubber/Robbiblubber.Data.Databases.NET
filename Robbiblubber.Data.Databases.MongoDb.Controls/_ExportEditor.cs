namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the export of a MongoDB collection or view into a file (Export… of a
///          collection).</summary>
/// <remarks><para>Pages: "Export" (file, format, notation of JSON, indentation, line of the column names) and "Documents" (fields,
///          filter, sort order, documents to skip, maximum number). Changing the format changes the extension of the file if
///          it is that of another format.</para>
///          <para><see cref="MongoDbExporter"/> runs on a connection of its own.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ExportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collection or view.</summary>
	private readonly MongoDbCollectionItem _Collection;

	/// <summary>Page "Export".</summary>
	private readonly CatalogEditorPage _PageExport;

	/// <summary>Page "Documents".</summary>
	private readonly CatalogEditorPage _PageDocuments;

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Format.</summary>
	private readonly ComboBox _ComboFormat = _MongoDbTransfers._CreateFormatCombo(false);

	/// <summary>Notation of JSON.</summary>
	private readonly ComboBox _ComboJsonMode;

	/// <summary>"Indent" check box.</summary>
	private readonly CheckBox _CheckPretty = new() { AutoSize = true };

	/// <summary>"Column names" check box.</summary>
	private readonly CheckBox _CheckHeader = new() { AutoSize = true, Checked = true };

	/// <summary>Fields.</summary>
	private readonly TextBox _TextFields = new() { Dock = DockStyle.Fill };

	/// <summary>Filter.</summary>
	private readonly TextBox _TextFilter = new() { Dock = DockStyle.Fill };

	/// <summary>Sort order.</summary>
	private readonly TextBox _TextSort = new() { Dock = DockStyle.Fill };

	/// <summary>Documents to skip.</summary>
	private readonly TextBox _TextSkip = new() { Width = 100 };

	/// <summary>Maximum number of documents.</summary>
	private readonly TextBox _TextLimit = new() { Width = 100 };

	/// <summary>Label of the documents to skip.</summary>
	private readonly string _LabelSkip = "mongodb:export.skip".LookUp("&Skip:");

	/// <summary>Label of the maximum number.</summary>
	private readonly string _LabelLimit = "mongodb:export.limit".LookUp("&Maximum:");



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="collection">Collection or view.</param>
	internal _ExportEditor(MongoDbCollectionItem collection)
	{
		_Collection = collection;
		Title = "mongodb:export.title".LookUp("Export: $NAME", ("NAME", collection.Database + "." + collection.Name));
		AcceptText = "mongodb:export.accept".LookUp("&Export");

		_ComboJsonMode = _MongoDbEditors._CreateCombo(["mongodb:export.json.relaxed".LookUp("Relaxed Extended JSON (like mongoexport)"),
													   "mongodb:export.json.canonical".LookUp("Canonical Extended JSON (all types kept)"),
													   "mongodb:export.json.shell".LookUp("Shell syntax (ObjectId(…), ISODate(…); no valid JSON)")]);
		_ComboJsonMode.Width = 340;
		_ComboFormat.Width = 340;
		_ComboFormat.SelectedIndex = 0;
		_ComboJsonMode.SelectedIndex = 0;
		_CheckPretty.Text = "mongodb:export.pretty".LookUp("&Indent the documents (JSON array)");
		_CheckHeader.Text = "mongodb:export.header".LookUp("Write the &column names in the first line (CSV, TSV)");

		_PageExport = new("mongodb:export.page.export".LookUp("Export"));
		_PageExport.AddField("mongodb:export.file".LookUp("&File:"), _File);
		_PageExport.AddField("mongodb:export.format".LookUp("F&ormat:"), _ComboFormat);
		_PageExport.AddField("mongodb:export.notation".LookUp("&Notation:"), _ComboJsonMode);
		_PageExport.AddField(string.Empty, _CheckPretty);
		_PageExport.AddField(string.Empty, _CheckHeader);
		_MongoDbEditors._AddFooter(_PageExport, "mongodb:export.hint".LookUp("The files can be read with mongoimport and mongorestore and imported again. Texts are written in UTF-8."));

		_PageDocuments = new("mongodb:export.page.documents".LookUp("Documents"));
		_PageDocuments.AddField("mongodb:export.fields".LookUp("F&ields:"), _TextFields);
		_MongoDbEditors._AddHint(_PageDocuments, "mongodb:export.fieldshint".LookUp("Separated by commas, with dots for nested fields (name, address.city); empty for all. For CSV and TSV they are the columns; without fields, the columns are the fields of the first document."));
		_PageDocuments.AddField("mongodb:export.filter".LookUp("Fi&lter:"), _TextFilter);
		_PageDocuments.AddField("mongodb:export.sort".LookUp("So&rt:"), _TextSort);
		_MongoDbEditors._AddHint(_PageDocuments, "mongodb:export.filterhint".LookUp("Documents in the shell syntax, for example { age: { $gte: 18 } } and { name: 1 }; empty for all documents in the natural order."));
		_PageDocuments.AddField(_LabelSkip, _TextSkip);
		_PageDocuments.AddField(_LabelLimit, _TextLimit);
		_MongoDbEditors._AddHint(_PageDocuments, "mongodb:export.limithint".LookUp("Empty for all documents."));

		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), _GetFileName(collection.Name) + ".json");
		Pages = [_PageExport, _PageDocuments];
		_UpdateControls();

		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
		_ComboFormat.SelectedIndexChanged += _ComboFormat_SelectedIndexChanged;
		foreach(Control i in (Control[]) [_ComboJsonMode, _TextFields, _TextFilter, _TextSort, _TextSkip, _TextLimit])
		{
			if(i is ComboBox c) { c.SelectedIndexChanged += _Input_Changed; } else { i.TextChanged += _Input_Changed; }
		}
		_CheckPretty.CheckedChanged += _Input_Changed;
		_CheckHeader.CheckedChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a file name for a collection: characters that cannot be used in file names are replaced.</summary>
	/// <param name="name">Name of the collection.</param>
	/// <returns>Returns the file name without extension.</returns>
	private static string _GetFileName(string name)
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		return new string(name.Select(m => (invalid.Contains(m) ? '_' : m)).ToArray());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the chosen format.</summary>
	private MongoDbFileFormat _Format
	{
		get { return _MongoDbTransfers._GetFormats(false)[Math.Max(_ComboFormat.SelectedIndex, 0)]; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the fields that the format uses.</summary>
	private void _UpdateControls()
	{
		MongoDbFileFormat f = _Format;
		_ComboJsonMode.Enabled = (f is MongoDbFileFormat.JSON or MongoDbFileFormat.JSON_ARRAY);
		_CheckPretty.Enabled = (f == MongoDbFileFormat.JSON_ARRAY);
		_CheckHeader.Enabled = (f is MongoDbFileFormat.CSV or MongoDbFileFormat.TSV);
	}


	/// <summary>Creates the exporter from the input.</summary>
	/// <param name="error">Error text, NULL if the input is valid.</param>
	/// <returns>Returns the exporter.</returns>
	private MongoDbExporter _CreateExporter(out string? error)
	{
		string? skipError = _MongoDbEditors._Parse(_TextSkip, _LabelSkip, out long? skip);
		string? limitError = _MongoDbEditors._Parse(_TextLimit, _LabelLimit, out long? limit);
		error = (skipError ?? limitError);
		if((error is null) && (((skip ?? 0) > int.MaxValue) || ((limit ?? 0) > int.MaxValue)))
		{
			error = "mongodb:export.error.toolarge".LookUp("The numbers of documents are too large.");
		}

		MongoDbExporter rval = new(_Collection.Database, _Collection.Name)
		{
			Format = _Format, JsonMode = (MongoDbJsonMode) Math.Max(_ComboJsonMode.SelectedIndex, 0), Pretty = _CheckPretty.Checked,
			NoHeaderLine = (!_CheckHeader.Checked), Fields = _MongoDbEditors._NullIfEmpty(_TextFields.Text), Filter = _MongoDbEditors._NullIfEmpty(_TextFilter.Text),
			Sort = _MongoDbEditors._NullIfEmpty(_TextSort.Text), Skip = (int) Math.Clamp(skip ?? 0, int.MinValue, int.MaxValue),
			Limit = (int) Math.Clamp(limit ?? 0, int.MinValue, int.MaxValue)
		};
		error ??= rval.GetError();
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


	/// <summary>Gets the format box, for tests.</summary>
	internal ComboBox _FormatBox
	{
		get { return _ComboFormat; }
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
			if(_File.FullPath is null) { return "mongodb:transfer.error.nofilename".LookUp("Enter a valid file name."); }
			_CreateExporter(out string? error);
			return error;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string file = _File.FullPath!;
		if(File.Exists(file) && (!string.Equals(file, _File.Confirmed, StringComparison.OrdinalIgnoreCase)) &&
		   (!await _MongoDbTransfers._ConfirmAsync(_PageExport, "mongodb:transfer.replace".LookUp("The file $FILE exists. Replace it?", ("FILE", file)), Title, false, _ConfirmForTest)))
		{
			return string.Empty;
		}

		MongoDbExporter exporter = _CreateExporter(out _);
		IProgress<long> count = _MongoDbTransfers._CountProgress(progress, "mongodb:export.progress", "$COUNT documents exported…");
		long n = await Task.Run(() => exporter.ExportAsync(_Collection.Catalog, file, count, cancellationToken), cancellationToken);
		return "mongodb:export.done".LookUp("$COUNT documents have been written to $FILE.", ("COUNT", n.ToString("N0", CultureInfo.CurrentCulture)), ("FILE", file));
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


	/// <summary>Handles the change of the format: the extension of the file and the fields that the format uses change.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboFormat_SelectedIndexChanged(object? sender, EventArgs e)
	{
		_MongoDbTransfers._SetExtension(_File.Box, _Format);
		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse(true, _MongoDbTransfers._GetFilter(_Format), MongoDbExporter.GetExtension(_Format));
	}
}
