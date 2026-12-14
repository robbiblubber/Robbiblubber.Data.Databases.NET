namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of the backup of H2 databases (Back Up… of a database).</summary>
/// <remarks><para>One page with the file; <see cref="H2Backup"/> writes it with <c>BACKUP TO</c>. The file is on the computer that
///          runs the database; for database files, that is this computer, and the file can be chosen in a file dialog and is
///          replaced only after a question.</para>
///          <para>The proposed file is next to the database, with the date and time in its name.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _BackupEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly H2ServerItem _Database;

	/// <summary>Path of the database files without extension, NULL for an in-memory database.</summary>
	private readonly string? _DatabasePath;

	/// <summary>Determines if the database runs on this computer, so the file is a local file.</summary>
	private readonly bool _Local;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Note.</summary>
	private readonly Label _LabelHint = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="databasePath">Path of the database files without extension (<see cref="H2Backup.GetDatabasePathAsync"/>), NULL
	///                            for an in-memory database.</param>
	/// <param name="local">Determines if the database runs on this computer, so the file is a local file.</param>
	internal _BackupEditor(H2ServerItem database, string? databasePath, bool local)
	{
		_Database = database;
		_DatabasePath = databasePath;
		_Local = local;

		Title = "h2:backup.title".LookUp("Back Up: $name", ("name", database.DisplayName));
		AcceptText = "h2:backup.accept".LookUp("&Back Up");

		_Page = new("h2:backup.page".LookUp("Backup"));
		_Page.AddField((local ? "h2:backup.file".LookUp("&File:") : "h2:backup.file.server".LookUp("&File on the server:")), _File);
		_File.BrowseButton.Visible = local;
		_LabelHint.Text = (local ? "h2:backup.hint".LookUp("The backup is a ZIP file with the database files, a consistent copy also while the database is in use. To restore it, close the database and unpack the file (or use org.h2.tools.Restore).")
								 : "h2:backup.hint.server".LookUp("The path is on the computer of the H2 server: H2 creates missing folders there and replaces an existing file without asking. The backup is a ZIP file with the database files; to restore it, stop the database and unpack the file (or use org.h2.tools.Restore)."));
		_LabelHint.MaximumSize = new Size(560, 0);
		_Page.AddFooter(_LabelHint);

		if(databasePath is not null) { _File.Box.Text = databasePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".zip"; }
		else { _File.Enabled = false; }

		Pages = [_Page];

		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file of the input.</summary>
	/// <returns>Returns the full path of a local file or the path on the server as it is entered; NULL if it is empty, invalid or
	///          not absolute.</returns>
	/// <remarks>Paths on a server are not changed by the rules of this computer, so <c>/data/x.zip</c> stays as it is.</remarks>
	private string? _GetFile()
	{
		string text = _File.Box.Text.Trim();
		if((text.Length == 0) || (!Path.IsPathRooted(text))) { return null; }

		return (_Local ? _File.FullPath : text);
	}


	/// <summary>Asks the user if an existing local file is replaced.</summary>
	/// <param name="file">File.</param>
	/// <returns>Returns TRUE if the backup may run.</returns>
	/// <remarks>The question waits for the pending messages: when Enter has clicked the button, its character message would
	///          otherwise answer it.</remarks>
	private async Task<bool> _ConfirmAsync(string file)
	{
		if((!_Local) || (!File.Exists(file)) || string.Equals(file, _File.Confirmed, StringComparison.OrdinalIgnoreCase)) { return true; }

		string text = "h2:export.replace".LookUp("The file $file exists. Replace it?", ("file", file));
		if(_ConfirmForTest is not null) { return _ConfirmForTest(text); }

		await Task.Yield();
		return (ThemedMessageBox.Show(_Page.FindForm(), text, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
	}


	/// <summary>Gets if the "…" button is offered, for tests.</summary>
	/// <remarks>Visible is FALSE as long as the dialog is not shown, so the setting is read instead.</remarks>
	internal bool _CanBrowse
	{
		get { return _Local; }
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
			if(_DatabasePath is null) { return "h2:backup.error.memory".LookUp("An in-memory database cannot be backed up."); }
			if(_File.Box.Text.Trim().Length == 0) { return "h2:import.error.nofilename".LookUp("Enter a valid file name."); }
			if(_GetFile() is null) { return "h2:backup.error.relative".LookUp("Enter an absolute path."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string file = _GetFile()!;
		if(!await _ConfirmAsync(file)) { return string.Empty; }

		progress.Report("h2:backup.progress".LookUp("Backing up…"));
		await Task.Run(() => new H2Backup(_Database.Catalog).BackupAsync(file, cancellationToken), cancellationToken);
		return "h2:backup.done".LookUp("The backup has been written to $file.", ("file", file));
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


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse(true, "h2:backup.filter".LookUp("ZIP Files (*.zip)|*.zip|All Files (*.*)|*.*"), "zip");
	}
}
