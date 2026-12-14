namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of the backup and the restore of SQLite databases (Back Up… and Restore… of a
///          database).</summary>
/// <remarks>One page with the file and the check; <see cref="SqliteBackup"/> runs on a worker thread. A restore asks before it
///          replaces the database.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _BackupEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>File of the database, NULL or empty for a database in memory.</summary>
	private readonly string? _DatabaseFile;

	/// <summary>Determines if the editor restores; FALSE backs up.</summary>
	private readonly bool _Restore;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>"Check" check box.</summary>
	private readonly CheckBox _CheckVerify = new() { AutoSize = true, Checked = true };

	/// <summary>Determines if the database has been restored.</summary>
	private bool _Restored = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="databaseFile">File of the database, NULL or empty for a database in memory.</param>
	/// <param name="restore">Determines if the editor restores; FALSE backs up.</param>
	internal _BackupEditor(SqliteDatabaseItem database, string? databaseFile, bool restore)
	{
		_Database = database;
		_DatabaseFile = databaseFile;
		_Restore = restore;

		Title = (restore ? "sqlite:restore.title".LookUp("Restore: $NAME", ("NAME", database.DisplayName))
						 : "sqlite:backup.title".LookUp("Back Up: $NAME", ("NAME", database.DisplayName)));
		AcceptText = (restore ? "sqlite:restore.accept".LookUp("&Restore") : "sqlite:backup.accept".LookUp("&Back Up"));

		_Page = new(restore ? "sqlite:restore.page".LookUp("Restore") : "sqlite:backup.page".LookUp("Backup"));
		_Page.AddField((restore ? "sqlite:restore.file".LookUp("Backup &file:") : "sqlite:backup.file".LookUp("&File:")), _File);
		_CheckVerify.Text = (restore ? "sqlite:restore.verify".LookUp("&Check the file before restoring (quick_check)")
									 : "sqlite:backup.verify".LookUp("&Check the backup (quick_check)"));
		_Page.AddField(string.Empty, _CheckVerify);
		_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
									Text = (restore ? "sqlite:restore.hint".LookUp("All objects and rows of the database are replaced by the backup. Other connections must not hold a transaction meanwhile.")
													: "sqlite:backup.hint".LookUp("The backup is a consistent copy, also while the database is in use; an existing file is replaced when the backup is complete.")) });

		string name = (string.IsNullOrEmpty(databaseFile) ? database.Name : Path.GetFileNameWithoutExtension(databaseFile));
		string? dir = (string.IsNullOrEmpty(databaseFile) ? null : Path.GetDirectoryName(databaseFile));
		_File.Box.Text = Path.Combine((dir ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
									  name + (restore ? ".backup.db" : ("." + DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".db")));

		Pages = [_Page];

		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
		_CheckVerify.CheckedChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks the user before a file is replaced or the database is restored.</summary>
	/// <param name="file">File.</param>
	/// <returns>Returns TRUE if the task may run.</returns>
	/// <remarks>The question waits for the pending messages: when Enter has clicked the button, its character message would
	///          otherwise answer it.</remarks>
	private async Task<bool> _ConfirmAsync(string file)
	{
		string text;
		if(_Restore) { text = "sqlite:restore.confirm".LookUp("Replace the database $NAME with the backup $FILE? This cannot be undone.", ("NAME", _Database.DisplayName), ("FILE", file)); }
		else if(File.Exists(file) && (!string.Equals(file, _File.Confirmed, StringComparison.OrdinalIgnoreCase))) { text = "sqlite:export.replace".LookUp("The file $FILE exists. Replace it?", ("FILE", file)); }
		else { return true; }

		if(_ConfirmForTest is not null) { return _ConfirmForTest(text); }

		await Task.Yield();
		return (ThemedMessageBox.Show(_Page.FindForm(), text, Title, MessageBoxButtons.YesNo, (_Restore ? MessageBoxIcon.Warning : MessageBoxIcon.Question),
									  MessageBoxDefaultButton.Button2) == DialogResult.Yes);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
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
			if(file is null) { return "sqlite:import.error.nofilename".LookUp("Enter a valid file name."); }
			if(_Restore && (!File.Exists(file))) { return "sqlite:import.error.nofile".LookUp("The file $FILE does not exist.", ("FILE", file)); }
			if((!string.IsNullOrEmpty(_DatabaseFile)) && string.Equals(file, Path.GetFullPath(_DatabaseFile), StringComparison.OrdinalIgnoreCase))
			{
				return (_Restore ? "sqlite:backup.error.restoreself".LookUp("The database cannot be restored from itself.")
								 : "sqlite:backup.error.self".LookUp("The backup cannot replace the database itself."));
			}
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string file = _File.FullPath!;
		if(!await _ConfirmAsync(file)) { return string.Empty; }

		SqliteBackup backup = new(_Database);
		bool verify = _CheckVerify.Checked;
		if(_Restore)
		{
			_Restored = true;
			await Task.Run(() => backup.RestoreAsync(file, verify, progress, cancellationToken), cancellationToken);
			return "sqlite:restore.done".LookUp("The database has been restored from $FILE.", ("FILE", file));
		}

		int pages = await Task.Run(() => backup.BackupAsync(file, verify, progress, cancellationToken), cancellationToken);
		return "sqlite:backup.done".LookUp("The backup $FILE has been written ($PAGES pages).", ("FILE", file), ("PAGES", pages.ToString("N0", CultureInfo.CurrentCulture)));
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return (_Restored ? new(true) : CatalogCommandResult.None);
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


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse((!_Restore), "sqlite:export.filter.database".LookUp("SQLite Databases (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|All Files (*.*)|*.*"), "db");
	}
}
