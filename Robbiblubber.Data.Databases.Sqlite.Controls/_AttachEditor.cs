namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Attach Database… and Detach Database… of SQLite connections.</summary>
/// <remarks><para>Attach has the alias, the file and the options to create a missing file and to save the database in the connection;
///          the alias follows the file name until it is changed. Detach shows the database and the option to remove it from the
///          saved connection.</para>
///          <para>The change is applied to all connections of the application that belong to the explorer
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>); saving is offered if the application can save the
///          connection (<see cref="CatalogCommandContext.CanSaveConnection"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _AttachEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database the command has been executed for: the database to detach.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>Context.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Determines if the database is detached.</summary>
	private readonly bool _Detach;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>Alias box.</summary>
	private readonly TextBox _Alias = new() { Dock = DockStyle.Fill };

	/// <summary>File field.</summary>
	private readonly _FileField _File = new();

	/// <summary>"Create the file" check box.</summary>
	private readonly CheckBox _Create = new() { AutoSize = true };

	/// <summary>"Save in the connection" check box.</summary>
	private readonly CheckBox _Save = new() { AutoSize = true };

	/// <summary>Alias last set from the file name.</summary>
	private string _AutoAlias = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database the command has been executed for.</param>
	/// <param name="context">Context.</param>
	/// <param name="detach">Determines if the database is detached; otherwise a database is attached.</param>
	internal _AttachEditor(SqliteDatabaseItem database, CatalogCommandContext context, bool detach)
	{
		_Database = database;
		_Context = context;
		_Detach = detach;

		_Save.Enabled = context.CanSaveConnection;
		if(detach)
		{
			Title = "sqlite:detach.title".LookUp("Detach Database: $NAME", ("NAME", database.Name));
			AcceptText = "sqlite:detach.accept".LookUp("&Detach");
			_Save.Text = "sqlite:detach.save".LookUp("&Remove it from the saved connection");

			_Page = new("sqlite:detach.page".LookUp("Detach"));
			_Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 3, 0, 9),
									 Text = "sqlite:detach.question".LookUp("Detach the database $NAME ($FILE)?", ("NAME", database.Name), ("FILE", (database.File ?? string.Empty))) });
			_Page.AddField(string.Empty, _Save);
			_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 4),
										Text = "sqlite:detach.hint".LookUp("The database is detached from the explorer and the tabs of the window; tabs with an open transaction detach it when the transaction has ended.") });
		}
		else
		{
			Title = "sqlite:attach.title".LookUp("Attach Database");
			AcceptText = "sqlite:attach.accept".LookUp("&Attach");
			_Create.Text = "sqlite:attach.create".LookUp("&Create the file if it does not exist");
			_Save.Text = "sqlite:attach.save".LookUp("&Save in the connection");

			_Page = new("sqlite:attach.page".LookUp("Attach"));
			_Page.AddField("sqlite:attach.file".LookUp("&File:"), _File);
			_Page.AddField("sqlite:attach.alias".LookUp("A&lias:"), _Alias);
			_Page.AddField(string.Empty, _Create);
			_Page.AddField(string.Empty, _Save);
			_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 4),
										Text = "sqlite:attach.hint".LookUp("The database is attached to the explorer and the tabs of the window; tabs with an open transaction attach it when the transaction has ended. Without saving, it stays attached until the window is closed or uses another connection.") });

			_File.Box.TextChanged += _File_TextChanged;
			_File.BrowseButton.Click += _BrowseButton_Click;
			_Alias.TextChanged += _Input_Changed;
			_Create.CheckedChanged += _Input_Changed;
		}
		Pages = [_Page];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the alias for a file: its name without extension.</summary>
	/// <param name="file">File.</param>
	/// <returns>Returns the alias, empty if the file has no name.</returns>
	private static string _GetAlias(string file)
	{
		try
		{
			return Path.GetFileNameWithoutExtension(file.Trim().Replace('\\', '/').Split('/')[^1]).Trim();
		}
		catch(ArgumentException) { return string.Empty; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the alias box, for tests.</summary>
	internal TextBox _AliasBox
	{
		get { return _Alias; }
	}


	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
	}


	/// <summary>Gets the "Create the file" check box, for tests.</summary>
	internal CheckBox _CreateCheckBox
	{
		get { return _Create; }
	}


	/// <summary>Gets the "Save in the connection" check box, for tests.</summary>
	internal CheckBox _SaveCheckBox
	{
		get { return _Save; }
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
			if(_Detach) { return null; }

			if(_File.FullPath is not string file) { return "sqlite:attach.error.file".LookUp("Enter a database file."); }
			if(_Alias.Text.Trim().Length == 0) { return "sqlite:attach.error.noalias".LookUp("Enter an alias."); }
			if((!_Create.Checked) && (!File.Exists(file))) { return "sqlite:attach.error.missing".LookUp("The file does not exist."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		if(_Detach)
		{
			string name = _Database.Name;
			progress.Report("sqlite:detach.running".LookUp("Detaching $NAME…", ("NAME", name)));
			await _Context.ApplyToConnectionsAsync((m, n) => ((m is SqliteProvider p) ? p.DetachAsync(name, n) : Task.CompletedTask), _Save.Checked);
			return null;
		}

		string file = _File.FullPath!, alias = _Alias.Text.Trim();
		progress.Report("sqlite:attach.running".LookUp("Attaching $NAME…", ("NAME", alias)));

		bool created = false;
		if(!File.Exists(file))
		{
			await using(new FileStream(file, FileMode.CreateNew, FileAccess.Write)) {}
			created = true;
		}

		try
		{
			await _Context.ApplyToConnectionsAsync((m, n) => ((m is SqliteProvider p) ? p.AttachAsync(alias, file, n) : Task.CompletedTask), _Save.Checked);
		}
		catch(Exception)
		{
			if(created) { try { File.Delete(file); } catch(Exception) {} }
			throw;
		}
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>The catalog is loaded again, so the explorer shows the attached databases.</remarks>
	public CatalogCommandResult GetResult()
	{
		return new CatalogCommandResult(true);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the TextChanged event of the file box: the alias follows the file name until it is changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _File_TextChanged(object? sender, EventArgs e)
	{
		string alias = _GetAlias(_File.Box.Text);
		if((_Alias.Text.Trim().Length == 0) || (_Alias.Text == _AutoAlias)) { _Alias.Text = alias; }
		_AutoAlias = alias;
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _BrowseButton_Click(object? sender, EventArgs e)
	{
		_File.Browse(false, "sqlite:export.filter.database".LookUp("SQLite Databases (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|All Files (*.*)|*.*"), "db");
	}


	/// <summary>Handles the changes of the input fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
