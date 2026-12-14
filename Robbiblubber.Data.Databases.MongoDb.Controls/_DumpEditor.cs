namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the dump and the restore of MongoDB databases (Dump… and Restore… of a
///          database), in the layout of <c>mongodump</c> and <c>mongorestore</c>.</summary>
/// <remarks><para>One page with the directory, the collections, compression (dump) or dropping first (restore). The dump lists the
///          collections, time series and views of the database; the restore lists those of the dump, read again when the
///          directory has not changed for a moment. When all are checked, all are dumped or restored.</para>
///          <para>A dump writes <c>&lt;directory&gt;/&lt;database&gt;</c>; a restore reads that directory or its parent. A restore
///          asks before it runs. <see cref="MongoDbDumper"/> runs on a connection of its own.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DumpEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly MongoDbDatabaseItem _Database;

	/// <summary>Determines if the editor restores; FALSE dumps.</summary>
	private readonly bool _Restore;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>Directory.</summary>
	private readonly _FileField _Directory = new();

	/// <summary>Collections.</summary>
	private readonly CheckedListBox _ListCollections;

	/// <summary>"Gzip" or "Drop" check box.</summary>
	private readonly CheckBox _CheckOption = new() { AutoSize = true };

	/// <summary>Timer that reads the collections of the dump when the directory has not changed for a moment.</summary>
	private readonly System.Windows.Forms.Timer _Timer = new() { Interval = 400 };

	/// <summary>Determines if the database has been restored.</summary>
	private bool _Restored = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collections">Collections, time series and views of the database, for a dump.</param>
	/// <param name="restore">Determines if the editor restores; FALSE dumps.</param>
	internal _DumpEditor(MongoDbDatabaseItem database, IEnumerable<string> collections, bool restore)
	{
		_Database = database;
		_Restore = restore;

		Title = (restore ? "mongodb:restore.title".LookUp("Restore: $NAME", ("NAME", database.Name)) : "mongodb:dump.title".LookUp("Dump: $NAME", ("NAME", database.Name)));
		AcceptText = (restore ? "mongodb:restore.accept".LookUp("&Restore") : "mongodb:dump.accept".LookUp("&Dump"));

		_ListCollections = _MongoDbEditors._CreateCheckedList(restore ? [] : collections);
		_ListCollections.MinimumSize = new Size(0, 160);
		for(int i = 0; i < _ListCollections.Items.Count; i++) { _ListCollections.SetItemChecked(i, true); }
		_CheckOption.Text = (restore ? "mongodb:restore.drop".LookUp("&Drop each collection before it is restored")
									 : "mongodb:dump.gzip".LookUp("&Compress the files with gzip (.gz)"));

		_Page = new(restore ? "mongodb:restore.page".LookUp("Restore") : "mongodb:dump.page".LookUp("Dump"));
		_Page.AddField((restore ? "mongodb:restore.directory".LookUp("D&ump directory:") : "mongodb:dump.directory".LookUp("Direc&tory:")), _Directory);
		_MongoDbEditors._AddHint(_Page, (restore ? "mongodb:restore.directoryhint".LookUp("The directory of the database in a dump, or the directory of the dump with a subdirectory for the database.")
												 : "mongodb:dump.directoryhint".LookUp("The dump is written into a subdirectory with the name of the database, like mongodump --out.")));
		_Page.AddField(string.Empty, _CheckOption);
		_Page.AddField("mongodb:dump.collections".LookUp("Co&llections:"), new Label { AutoSize = true, Text = string.Empty });
		_Page.AddFill(_ListCollections);
		_MongoDbEditors._AddFooter(_Page, (restore ? "mongodb:restore.hint".LookUp("Collections are created with their options and indexes, views last. Documents whose id exists are not restored and counted as failures, unless the collections are dropped first.")
												   : "mongodb:dump.hint".LookUp("The files can be read with mongorestore. Users and roles are not dumped.")));

		_Directory.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "dump");
		Pages = [_Page];
		if(restore) { _ReadDump(); }

		_Directory.Box.TextChanged += _Directory_TextChanged;
		_Directory.BrowseButton.Click += _ButtonBrowse_Click;
		_CheckOption.CheckedChanged += _Input_Changed;
		_MongoDbEditors._WatchList(_ListCollections, () => InputChanged?.Invoke(this, EventArgs.Empty));
		_Timer.Tick += _Timer_Tick;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the collections of the dump into the list; collections that were unchecked stay unchecked.</summary>
	private void _ReadDump()
	{
		_Timer.Stop();
		HashSet<string> off = new(_ListCollections.Items.Cast<string>().Except(_MongoDbEditors._GetChecked(_ListCollections)), StringComparer.Ordinal);
		IReadOnlyList<string> names = ((_Directory.FullPath is string dir) ? MongoDbDumper.GetDumpCollections(dir, _Database.Name) : []);

		_ListCollections.BeginUpdate();
		_ListCollections.Items.Clear();
		foreach(string i in names) { _ListCollections.Items.Add(i, (!off.Contains(i))); }
		_ListCollections.EndUpdate();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Gets the text of the result.</summary>
	/// <param name="entries">Entries.</param>
	/// <param name="dir">Directory.</param>
	/// <returns>Returns the text.</returns>
	private string _GetResultText(List<MongoDbDumpEntry> entries, string dir)
	{
		static string n(long value) { return value.ToString("N0", CultureInfo.CurrentCulture); }

		long documents = entries.Sum(m => m.Documents), failed = entries.Sum(m => m.Failed);
		string rval = (_Restore ? "mongodb:restore.done".LookUp("$COUNT collections with $DOCUMENTS documents have been restored from $DIR.", ("COUNT", n(entries.Count)),
																 ("DOCUMENTS", n(documents)), ("DIR", dir))
								: "mongodb:dump.done".LookUp("$COUNT collections with $DOCUMENTS documents have been dumped into $DIR.", ("COUNT", n(entries.Count)),
															 ("DOCUMENTS", n(documents)), ("DIR", dir)));
		if(failed > 0)
		{
			rval += " " + "mongodb:restore.failed".LookUp("$COUNT documents could not be restored: $NAMES.", ("COUNT", n(failed)),
														   ("NAMES", string.Join(", ", entries.Where(m => m.Failed > 0).Select(m => m.Collection + " (" + n(m.Failed) + ")"))));
		}
		return rval;
	}


	/// <summary>Gets the collections to dump or restore.</summary>
	/// <returns>Returns the collections, NULL for all.</returns>
	private List<string>? _GetCollections()
	{
		List<string> rval = _MongoDbEditors._GetChecked(_ListCollections);
		return ((rval.Count == _ListCollections.Items.Count) ? null : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the directory box, for tests.</summary>
	internal TextBox _DirectoryBox
	{
		get { return _Directory.Box; }
	}


	/// <summary>Gets the list of the collections, for tests.</summary>
	internal CheckedListBox _Collections
	{
		get { return _ListCollections; }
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
			string? dir = _Directory.FullPath;
			if(dir is null) { return "mongodb:dump.error.nodirectory".LookUp("Enter a valid directory."); }
			if(_Restore && (MongoDbDumper.FindDumpDirectory(dir, _Database.Name) is null)) { return "mongodb:restore.error.nodump".LookUp("There is no dump in $DIR.", ("DIR", dir)); }
			if(_ListCollections.CheckedItems.Count == 0)
			{
				return ((_ListCollections.Items.Count == 0) ? "mongodb:dump.error.empty".LookUp("There are no collections.")
															: "mongodb:dump.error.nocollection".LookUp("Check at least one collection."));
			}
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string dir = _Directory.FullPath!;
		MongoDbDumper dumper = new(_Database.Name) { Collections = _GetCollections(), Gzip = ((!_Restore) && _CheckOption.Checked), Drop = (_Restore && _CheckOption.Checked) };
		List<MongoDbDumpEntry> entries;
		if(_Restore)
		{
			string text = (dumper.Drop ? "mongodb:restore.confirmdrop".LookUp("Restore the dump $DIR into the database $NAME? The collections of the dump are dropped first; this cannot be undone.", ("DIR", dir), ("NAME", _Database.Name))
									   : "mongodb:restore.confirm".LookUp("Restore the dump $DIR into the database $NAME?", ("DIR", dir), ("NAME", _Database.Name)));
			if(!await _MongoDbTransfers._ConfirmAsync(_Page, text, Title, dumper.Drop, _ConfirmForTest)) { return string.Empty; }

			progress.Report("mongodb:restore.progress".LookUp("Restoring…"));
			_Restored = true;
			entries = await Task.Run(() => dumper.RestoreAsync(_Database.Catalog, dir, cancellationToken), cancellationToken);
		}
		else
		{
			if(Directory.Exists(Path.Combine(dir, _Database.Name)) &&
			   (!await _MongoDbTransfers._ConfirmAsync(_Page, "mongodb:dump.replace".LookUp("The directory $DIR exists. Replace the files of the collections there?", ("DIR", Path.Combine(dir, _Database.Name))),
													   Title, false, _ConfirmForTest)))
			{
				return string.Empty;
			}
			progress.Report("mongodb:dump.progress".LookUp("Dumping…"));
			entries = await Task.Run(() => dumper.DumpAsync(_Database.Catalog, dir, cancellationToken), cancellationToken);
		}
		return _GetResultText(entries, (_Restore ? dir : Path.Combine(dir, _Database.Name)));
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return (_Restored ? new(true) : CatalogCommandResult.None);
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


	/// <summary>Handles the change of the directory: a restore reads the collections of the dump a moment later.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Directory_TextChanged(object? sender, EventArgs e)
	{
		if(_Restore)
		{
			_Timer.Stop();
			_Timer.Start();
		}
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Tick event of the timer: the collections of the dump are read.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Timer_Tick(object? sender, EventArgs e)
	{
		_ReadDump();
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the directory.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		if(_Directory.BrowseFolder(_Restore ? "mongodb:restore.browse".LookUp("Choose the directory of the dump.") : "mongodb:dump.browse".LookUp("Choose the directory of the dump.")) && _Restore)
		{
			_ReadDump();
		}
	}
}
