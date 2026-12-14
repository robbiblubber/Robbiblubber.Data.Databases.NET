namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using MongoDB.Bson;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window "GridFS Files…" of a MongoDB database (<see cref="MongoDbGridFSBucket"/>).</summary>
/// <remarks><para>The upper line chooses the bucket (the buckets of the database, or a new name, which the first upload creates)
///          and filters the files by a part of their names. The list shows the files with their sizes, upload times, ids and
///          metadata; several files can be selected.</para>
///          <para>Upload… uploads one or more local files, Download… (or a double click) saves the selected files, Rename (F2)
///          edits the name in the list, and Delete (Del) deletes the selected files with their chunks after a question. The
///          window is not modal; Refresh (F5) reads the list again.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _GridFSWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Database.</summary>
	private readonly string _Database;

	/// <summary>Bucket.</summary>
	private readonly ComboBox _ComboBucket = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 160, Margin = new Padding(0, 2, 12, 0) };

	/// <summary>Filter.</summary>
	private readonly TextBox _TextFilter = new() { Width = 200, Margin = new Padding(0, 2, 0, 0) };

	/// <summary>Files.</summary>
	private readonly DataGridView _GridFiles = _MongoDbWindows._CreateGrid();

	/// <summary>Status line.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Upload" button.</summary>
	private readonly Button _ButtonUpload;

	/// <summary>"Download" button.</summary>
	private readonly Button _ButtonDownload;

	/// <summary>"Rename" button.</summary>
	private readonly Button _ButtonRename;

	/// <summary>"Delete" button.</summary>
	private readonly Button _ButtonDelete;

	/// <summary>"Refresh" button.</summary>
	private readonly Button _ButtonRefresh;

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose;

	/// <summary>Timer that filters the list when the filter has not changed for a moment.</summary>
	private readonly System.Windows.Forms.Timer _Timer = new() { Interval = 400 };

	/// <summary>Cancels the work when the window is closed.</summary>
	private readonly CancellationTokenSource _Closing = new();

	/// <summary>Determines if the window is working.</summary>
	private bool _Busy;

	/// <summary>Bucket of the list, NULL before the first list has been read.</summary>
	private string? _ListedBucket = null;

	/// <summary>Error color.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="bucket">Bucket.</param>
	/// <param name="context">Context of the command.</param>
	internal _GridFSWindow(ICatalog catalog, string database, string bucket, CatalogCommandContext context): base()
	{
		_Catalog = catalog;
		_Database = database;

		Name = "MongoDbGridFS";
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(940, 520);
		MinimumSize = new Size(640, 360);
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		KeyPreview = true;
		Text = "mongodb:gridfs.title".LookUp("GridFS Files: $name", ("name", database));

		_ComboBucket.Text = bucket;
		_ButtonUpload = _MongoDbWindows._CreateButton("mongodb:gridfs.upload".LookUp("&Upload…"));
		_ButtonDownload = _MongoDbWindows._CreateButton("mongodb:gridfs.download".LookUp("&Download…"));
		_ButtonRename = _MongoDbWindows._CreateButton("mongodb:gridfs.rename".LookUp("Re&name"));
		_ButtonDelete = _MongoDbWindows._CreateButton("mongodb:gridfs.delete".LookUp("De&lete"));
		_ButtonRefresh = _MongoDbWindows._CreateButton("mongodb:activity.refresh".LookUp("&Refresh"));
		_ButtonClose = _MongoDbWindows._CreateButton("mongodb:activity.close".LookUp("Close"));
		_ButtonUpload.Margin = new Padding(0);
		_ButtonClose.DialogResult = DialogResult.Cancel;

		DataGridViewColumn name = _MongoDbWindows._AddColumn(_GridFiles, "name", "mongodb:gridfs.col.name", "Name", typeof(string), 220);
		_MongoDbWindows._FillColumn(name);
		_MongoDbWindows._AddColumn(_GridFiles, "size", "mongodb:gridfs.col.size", "Size", typeof(_MongoDbWindows._Size), 80);
		_MongoDbWindows._AddColumn(_GridFiles, "uploaded", "mongodb:gridfs.col.uploaded", "Uploaded", typeof(DateTime), 130);
		_MongoDbWindows._AddColumn(_GridFiles, "id", "mongodb:gridfs.col.id", "Id", typeof(string), 230);
		_MongoDbWindows._AddColumn(_GridFiles, "metadata", "mongodb:gridfs.col.metadata", "Metadata", typeof(string), 200);
		_GridFiles.Columns["uploaded"]!.DefaultCellStyle.Format = "g";
		_GridFiles.MultiSelect = true;
		_GridFiles.ReadOnly = false;
		_GridFiles.EditMode = DataGridViewEditMode.EditProgrammatically;
		foreach(DataGridViewColumn i in _GridFiles.Columns) { i.ReadOnly = (i != name); }

		_GridFiles.CellFormatting += _MongoDbWindows._Grid_CellFormatting;
		_GridFiles.CellDoubleClick += async (s, e) => { if(e.RowIndex >= 0) { await _DownloadAsync(); } };
		_GridFiles.CellEndEdit += _GridFiles_CellEndEdit;
		_GridFiles.SelectionChanged += (s, e) => _UpdateButtons();
		_ComboBucket.SelectedIndexChanged += async (s, e) => await _RefreshAsync();
		_ComboBucket.KeyDown += async (s, e) => { if(e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await _RefreshAsync(); } };
		_ComboBucket.Leave += async (s, e) => { if(_ComboBucket.Text.Trim() != _ListedBucket) { await _RefreshAsync(); } };
		_TextFilter.TextChanged += (s, e) => { _Timer.Stop(); _Timer.Start(); };
		_Timer.Tick += async (s, e) => { _Timer.Stop(); await _RefreshAsync(); };
		_ButtonUpload.Click += async (s, e) => await _UploadAsync();
		_ButtonDownload.Click += async (s, e) => await _DownloadAsync();
		_ButtonRename.Click += (s, e) => _BeginRename();
		_ButtonDelete.Click += async (s, e) => await _DeleteAsync();
		_ButtonRefresh.Click += async (s, e) => await _RefreshAsync();
		_ButtonClose.Click += (s, e) => Close();

		FlowLayoutPanel top = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
		top.Controls.Add(new Label { AutoSize = true, Text = "mongodb:gridfs.bucket".LookUp("&Bucket:"), Margin = new Padding(0, 6, 6, 0) });
		top.Controls.Add(_ComboBucket);
		top.Controls.Add(new Label { AutoSize = true, Text = "mongodb:gridfs.filter".LookUp("&Filter by name:"), Margin = new Padding(0, 6, 6, 0) });
		top.Controls.Add(_TextFilter);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 7, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		for(int i = 0; i < 4; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		for(int i = 0; i < 2; i++) { buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
		buttons.Controls.Add(_ButtonUpload, 0, 0);
		buttons.Controls.Add(_ButtonDownload, 1, 0);
		buttons.Controls.Add(_ButtonRename, 2, 0);
		buttons.Controls.Add(_ButtonDelete, 3, 0);
		_LabelStatus.Margin = new Padding(12, 0, 8, 0);
		buttons.Controls.Add(_LabelStatus, 4, 0);
		buttons.Controls.Add(_ButtonRefresh, 5, 0);
		buttons.Controls.Add(_ButtonClose, 6, 0);
		ListCommands.Attach(_GridFiles, _ButtonUpload, _ButtonDownload, _ButtonRename, _ButtonDelete, _ButtonRefresh);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(top, 0, 0);
		layout.Controls.Add(_GridFiles, 0, 1);
		layout.Controls.Add(buttons, 0, 2);
		Controls.Add(layout);

		CancelButton = _ButtonClose;
		_UpdateButtons();
		context.ConfigureDialog?.Invoke(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the window.</summary>
	/// <param name="database">Database.</param>
	/// <param name="bucket">Bucket.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the window.</returns>
	internal static _GridFSWindow _Show(MongoDbDatabaseItem database, string bucket, CatalogCommandContext context)
	{
		_GridFSWindow rval = new(database.Catalog, database.Name, bucket, context);
		if(context.Owner is Form owner) { rval.Show(owner); } else { rval.Show(); }
		return rval;
	}


	/// <summary>Gets a file name that is not used in a directory: <c>name (2).ext</c> and so on.</summary>
	/// <param name="directory">Directory.</param>
	/// <param name="name">Name.</param>
	/// <param name="used">Names chosen before, which are not used either.</param>
	/// <returns>Returns the path.</returns>
	internal static string _GetFreeFile(string directory, string name, ISet<string> used)
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		string clean = new(name.Select(m => (invalid.Contains(m) ? '_' : m)).ToArray());
		if(string.IsNullOrWhiteSpace(clean)) { clean = "file"; }

		string rval = Path.Combine(directory, clean);
		for(int i = 2; File.Exists(rval) || used.Contains(rval); i++)
		{
			rval = Path.Combine(directory, Path.GetFileNameWithoutExtension(clean) + " (" + i.ToString(CultureInfo.InvariantCulture) + ")" + Path.GetExtension(clean));
		}
		used.Add(rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid of the files, for tests.</summary>
	internal DataGridView _Files
	{
		get { return _GridFiles; }
	}


	/// <summary>Gets the status line, for tests.</summary>
	internal string _Status
	{
		get { return _LabelStatus.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the bucket of the input, NULL if the name is invalid.</summary>
	private MongoDbGridFSBucket? _Bucket
	{
		get
		{
			string name = _ComboBucket.Text.Trim();
			return ((MongoDbGridFSBucket.GetBucketError(name) is null) ? new MongoDbGridFSBucket(_Database, name) : null);
		}
	}


	/// <summary>Gets the selected files.</summary>
	private List<MongoDbGridFSFile> _Selected
	{
		get { return _GridFiles.SelectedRows.Cast<DataGridViewRow>().OrderBy(m => m.Index).Select(m => m.Tag).OfType<MongoDbGridFSFile>().ToList(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the buckets and the files again.</summary>
	/// <returns>Returns TRUE if they have been read, otherwise FALSE.</returns>
	internal async Task<bool> _RefreshAsync()
	{
		if(_Busy || IsDisposed) { return false; }

		string? error = MongoDbGridFSBucket.GetBucketError(_ComboBucket.Text.Trim());
		if(error is not null)
		{
			_SetStatus(error, true);
			return false;
		}
		return await _RunAsync(async n =>
		{
			IReadOnlyList<string> buckets = await MongoDbGridFSBucket.GetBucketsAsync(_Catalog, _Database, n);
			IReadOnlyList<MongoDbGridFSFile> files = await _Bucket!.ListAsync(_Catalog, _MongoDbEditors._NullIfEmpty(_TextFilter.Text), MongoDbGridFSBucket.DEFAULT_LIMIT, n);
			if(IsDisposed) { return; }

			string text = _ComboBucket.Text;
			if(!_ComboBucket.Items.Cast<string>().SequenceEqual(buckets))
			{
				_ComboBucket.BeginUpdate();
				_ComboBucket.Items.Clear();
				_ComboBucket.Items.AddRange(buckets.ToArray<object>());
				_ComboBucket.EndUpdate();
				_ComboBucket.Text = text;
			}
			_ListedBucket = _Bucket!.Bucket;
			_Fill(files);

			long total = files.Sum(m => m.Length);
			_SetStatus(((files.Count >= MongoDbGridFSBucket.DEFAULT_LIMIT)
							? "mongodb:gridfs.status.limit".LookUp("The first $count files, $size", ("count", files.Count.ToString("N0", CultureInfo.CurrentCulture)), ("size", MongoDbStatistics.FormatSize(total)))
							: "mongodb:gridfs.status".LookUp("$count files, $size", ("count", files.Count.ToString("N0", CultureInfo.CurrentCulture)), ("size", MongoDbStatistics.FormatSize(total)))),
					   false);
		}, "mongodb:gridfs.failed.read".LookUp("The files could not be read: $message"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a status.</summary>
	/// <param name="text">Text.</param>
	/// <param name="error">Determines if the text is an error.</param>
	private void _SetStatus(string text, bool error)
	{
		_LabelStatus.ForeColor = (error ? _ErrorColor : ForeColor);
		_LabelStatus.Text = text;
	}


	/// <summary>Enables the buttons that the selection allows.</summary>
	private void _UpdateButtons()
	{
		int n = _GridFiles.SelectedRows.Count;
		_ButtonUpload.Enabled = (!_Busy);
		_ButtonDownload.Enabled = ((!_Busy) && (n > 0));
		_ButtonRename.Enabled = ((!_Busy) && (n == 1));
		_ButtonDelete.Enabled = ((!_Busy) && (n > 0));
		_ButtonRefresh.Enabled = (!_Busy);
	}


	/// <summary>Runs work; the buttons are disabled meanwhile, and errors are shown in the status line.</summary>
	/// <param name="work">Work.</param>
	/// <param name="failed">Text of an error, with <c>$message</c>.</param>
	/// <returns>Returns TRUE if the work has been done, otherwise FALSE.</returns>
	private async Task<bool> _RunAsync(Func<CancellationToken, Task> work, string failed)
	{
		if(_Busy || IsDisposed) { return false; }

		_Busy = true;
		_UpdateButtons();
		try
		{
			await work(_Closing.Token);
			return true;
		}
		catch(OperationCanceledException) { return false; }
		catch(Exception ex)
		{
			if(!IsDisposed) { _SetStatus(failed.Replace("$message", ex.Message, StringComparison.Ordinal), true); }
			return false;
		}
		finally
		{
			_Busy = false;
			if(!IsDisposed) { _UpdateButtons(); }
		}
	}


	/// <summary>Fills the list with files; the selection is kept.</summary>
	/// <param name="files">Files.</param>
	private void _Fill(IReadOnlyList<MongoDbGridFSFile> files)
	{
		HashSet<BsonValue> selected = new(_Selected.Select(m => m.Id));
		_GridFiles.Rows.Clear();
		foreach(MongoDbGridFSFile i in files)
		{
			object?[] values = [i.Filename, new _MongoDbWindows._Size(i.Length), i.UploadDate?.ToLocalTime(), i.IdText, _MongoDbWindows._OneLine(i.MetadataText)];
			int n = _GridFiles.Rows.Add(values!);
			_GridFiles.Rows[n].Tag = i;
			_GridFiles.Rows[n].Selected = selected.Contains(i.Id);
		}
		_MongoDbWindows._Sort(_GridFiles);
		_UpdateButtons();
	}


	/// <summary>Uploads files that the user chooses.</summary>
	/// <returns>Returns a task.</returns>
	private async Task _UploadAsync()
	{
		if(_Busy) return;
		if(_Bucket is not MongoDbGridFSBucket bucket)
		{
			_SetStatus(MongoDbGridFSBucket.GetBucketError(_ComboBucket.Text.Trim())!, true);
			return;
		}

		using OpenFileDialog d = new() { Multiselect = true, CheckFileExists = true, Filter = "mongodb:transfer.filter.all".LookUp("All Files (*.*)|*.*"),
										 Title = "mongodb:gridfs.upload.title".LookUp("Upload into $bucket", ("bucket", bucket.Bucket)) };
		if(d.ShowDialog(this) != DialogResult.OK) return;

		string[] files = d.FileNames;
		int done = 0;
		bool ok = await _RunAsync(async n =>
		{
			foreach(string i in files)
			{
				_SetStatus("mongodb:gridfs.uploading".LookUp("Uploading $name…", ("name", Path.GetFileName(i))), false);
				await bucket.UploadAsync(_Catalog, i, null, null, n);
				done++;
			}
		}, "mongodb:gridfs.failed.upload".LookUp("The file could not be uploaded: $message"));

		string status = _LabelStatus.Text;
		bool failed = (!ok);
		await _RefreshAsync();
		if(failed) { _SetStatus(status, true); }
		else { _SetStatus("mongodb:gridfs.uploaded".LookUp("$count files have been uploaded.", ("count", done.ToString(CultureInfo.CurrentCulture))), false); }
	}


	/// <summary>Downloads the selected files: one into a file that the user chooses, several into a directory.</summary>
	/// <returns>Returns a task.</returns>
	private async Task _DownloadAsync()
	{
		List<MongoDbGridFSFile> files = _Selected;
		if(_Busy || (files.Count == 0) || (_Bucket is not MongoDbGridFSBucket bucket)) return;

		List<(MongoDbGridFSFile File, string Path)> targets = [];
		if(files.Count == 1)
		{
			using SaveFileDialog d = new() { OverwritePrompt = true, Filter = "mongodb:transfer.filter.all".LookUp("All Files (*.*)|*.*"),
											 FileName = Path.GetFileName(_GetFreeFile(Path.GetTempPath(), files[0].Filename, new HashSet<string>())) };
			if(d.ShowDialog(this) != DialogResult.OK) return;
			targets.Add((files[0], d.FileName));
		}
		else
		{
			using FolderBrowserDialog d = new() { Description = "mongodb:gridfs.download.folder".LookUp("Choose the directory for the $count files.", ("count", files.Count.ToString(CultureInfo.CurrentCulture))),
												  UseDescriptionForTitle = true, ShowNewFolderButton = true };
			if(d.ShowDialog(this) != DialogResult.OK) return;
			HashSet<string> used = new(StringComparer.OrdinalIgnoreCase);
			targets.AddRange(files.Select(m => (m, _GetFreeFile(d.SelectedPath, m.Filename, used))));
		}

		await _RunAsync(async n =>
		{
			foreach((MongoDbGridFSFile file, string path) in targets)
			{
				_SetStatus("mongodb:gridfs.downloading".LookUp("Downloading $name…", ("name", file.Filename)), false);
				await bucket.DownloadAsync(_Catalog, file.Id, path, n);
			}
			_SetStatus(((targets.Count == 1) ? "mongodb:gridfs.downloaded.one".LookUp("The file has been saved as $file.", ("file", targets[0].Path))
											 : "mongodb:gridfs.downloaded".LookUp("$count files have been saved in $dir.", ("count", targets.Count.ToString(CultureInfo.CurrentCulture)),
																					("dir", Path.GetDirectoryName(targets[0].Path) ?? string.Empty))), false);
		}, "mongodb:gridfs.failed.download".LookUp("The file could not be downloaded: $message"));
	}


	/// <summary>Begins to edit the name of the selected file.</summary>
	private void _BeginRename()
	{
		if(_Busy || (_GridFiles.SelectedRows.Count != 1)) return;

		_GridFiles.CurrentCell = _GridFiles.SelectedRows[0].Cells["name"];
		_GridFiles.BeginEdit(true);
	}


	/// <summary>Deletes the selected files after a question.</summary>
	/// <returns>Returns a task.</returns>
	private async Task _DeleteAsync()
	{
		List<MongoDbGridFSFile> files = _Selected;
		if(_Busy || (files.Count == 0) || (_Bucket is not MongoDbGridFSBucket bucket)) return;

		string text = ((files.Count == 1) ? "mongodb:gridfs.confirmdelete.one".LookUp("Delete the file $name? This cannot be undone.", ("name", files[0].Filename))
										  : "mongodb:gridfs.confirmdelete".LookUp("Delete the $count selected files? This cannot be undone.", ("count", files.Count.ToString(CultureInfo.CurrentCulture))));
		await Task.Yield();
		if(ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

		int deleted = 0;
		bool ok = await _RunAsync(async n => { deleted = await bucket.DeleteAsync(_Catalog, files.Select(m => m.Id), n); },
								  "mongodb:gridfs.failed.delete".LookUp("The files could not be deleted: $message"));
		string status = _LabelStatus.Text;
		await _RefreshAsync();
		if(ok) { _SetStatus("mongodb:gridfs.deleted".LookUp("$count files have been deleted.", ("count", deleted.ToString(CultureInfo.CurrentCulture))), false); }
		else { _SetStatus(status, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
		_ErrorColor = (ThemeManager.GetTheme(this).IsDark ? Color.LightCoral : Color.Firebrick);
	}


	/// <inheritdoc/>
	protected override async void OnShown(EventArgs e)
	{
		base.OnShown(e);
		await _RefreshAsync();
	}


	/// <inheritdoc/>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if(!_GridFiles.IsCurrentCellInEditMode)
		{
			switch(keyData)
			{
				case Keys.F5:
					_RefreshAsync().Forget();
					return true;
				case Keys.F2 when _GridFiles.Focused:
					_BeginRename();
					return true;
				case Keys.Delete when _GridFiles.Focused:
					_DeleteAsync().Forget();
					return true;
			}
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <inheritdoc/>
	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		_Closing.Cancel();
		base.OnFormClosed(e);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_Timer.Dispose();
			_Closing.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Renames a file when its name has been edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _GridFiles_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
	{
		DataGridViewRow row = _GridFiles.Rows[e.RowIndex];
		if((row.Tag is not MongoDbGridFSFile file) || (_Bucket is not MongoDbGridFSBucket bucket)) return;

		string name = (Convert.ToString(row.Cells[e.ColumnIndex].Value, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
		if((name.Length == 0) || (name == file.Filename))
		{
			row.Cells[e.ColumnIndex].Value = file.Filename;
			return;
		}

		bool ok = await _RunAsync(n => bucket.RenameAsync(_Catalog, file.Id, name, n), "mongodb:gridfs.failed.rename".LookUp("The file could not be renamed: $message"));
		string status = _LabelStatus.Text;
		await _RefreshAsync();
		if(!ok) { _SetStatus(status, true); }
	}
}
