namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the check of SQLite databases and tables (Check… of a database or table).</summary>
/// <remarks>One page with the checks to run and a grid with the problems found; the checks run on a worker thread
///          (<see cref="SqliteDatabaseItem.CheckAsync"/>). The dialog stays open after the check, so it can be repeated.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _CheckEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the check column of the grid.</summary>
	private const int _COL_CHECK = 0;

	/// <summary>Index of the table column of the grid.</summary>
	private const int _COL_TABLE = 1;

	/// <summary>Index of the row column of the grid.</summary>
	private const int _COL_ROW = 2;

	/// <summary>Index of the message column of the grid.</summary>
	private const int _COL_MESSAGE = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>Table that is checked, NULL for the whole database.</summary>
	private readonly string? _Table;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>"Check the file" check box.</summary>
	private readonly CheckBox _CheckFile = new() { AutoSize = true, Checked = true };

	/// <summary>"Quick" check box.</summary>
	private readonly CheckBox _CheckQuick = new() { AutoSize = true, Margin = new Padding(20, 3, 3, 3) };

	/// <summary>"Check foreign keys" check box.</summary>
	private readonly CheckBox _CheckKeys = new() { AutoSize = true, Checked = true };

	/// <summary>Grid of the problems.</summary>
	private readonly DataGridView _Grid = new() { AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ReadOnly = true,
												  RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
												  AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.FixedSingle,
												  Dock = DockStyle.Fill, MinimumSize = new Size(0, 160) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="table">Table that is checked, NULL for the whole database.</param>
	internal _CheckEditor(SqliteDatabaseItem database, string? table)
	{
		ListCommands.Attach(_Grid);
		_Database = database;
		_Table = table;

		Title = "sqlite:check.title".LookUp("Check: $NAME", ("NAME", (table ?? database.DisplayName)));
		AcceptText = "sqlite:check.accept".LookUp("&Check");

		_CheckFile.Text = "sqlite:check.file".LookUp("Check the &file, indexes and constraints (integrity_check)");
		_CheckQuick.Text = "sqlite:check.quick".LookUp("&Quick: without indexes (quick_check)");
		_CheckKeys.Text = "sqlite:check.keys".LookUp("Check the foreign &keys (foreign_key_check)");

		_Grid.Columns.Add(_Column("sqlite:check.column.check".LookUp("Check"), 14F));
		_Grid.Columns.Add(_Column("sqlite:check.column.table".LookUp("Table"), 18F));
		_Grid.Columns.Add(_Column("sqlite:check.column.row".LookUp("Row"), 10F));
		_Grid.Columns.Add(_Column("sqlite:check.column.message".LookUp("Problem"), 58F));
		_Grid.Columns[_COL_ROW].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

		_Page = new("sqlite:check.page".LookUp("Check"));
		_Page.AddField(string.Empty, _CheckFile);
		_Page.AddField(string.Empty, _CheckQuick);
		_Page.AddField(string.Empty, _CheckKeys);
		_Page.AddFill(_Grid);
		_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 4),
									Text = "sqlite:check.hint".LookUp("The check reads the whole database and may take a while for large files. The file check reports at most 100 problems.") });

		Pages = [_Page];

		_CheckFile.CheckedChanged += _Input_Changed;
		_CheckQuick.CheckedChanged += _Input_Changed;
		_CheckKeys.CheckedChanged += _Input_Changed;
		_UpdateControls();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a column of the grid.</summary>
	/// <param name="text">Header text.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	private static DataGridViewTextBoxColumn _Column(string text, float weight)
	{
		return new() { HeaderText = text, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Gets the text of a check.</summary>
	/// <param name="type">Check.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetText(SqliteCheckType type)
	{
		return type switch
		{
			SqliteCheckType.QUICK => "sqlite:check.type.quick".LookUp("Quick check"),
			SqliteCheckType.FOREIGN_KEYS => "sqlite:check.type.keys".LookUp("Foreign key"),
			_ => "sqlite:check.type.integrity".LookUp("Integrity")
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the controls that depend on others.</summary>
	private void _UpdateControls()
	{
		_CheckQuick.Enabled = _CheckFile.Checked;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid of the problems, for tests.</summary>
	internal DataGridView _IssuesGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the "Check the file" check box, for tests.</summary>
	internal CheckBox _FileCheckBox
	{
		get { return _CheckFile; }
	}


	/// <summary>Gets the "Quick" check box, for tests.</summary>
	internal CheckBox _QuickCheckBox
	{
		get { return _CheckQuick; }
	}


	/// <summary>Gets the "Check foreign keys" check box, for tests.</summary>
	internal CheckBox _KeysCheckBox
	{
		get { return _CheckKeys; }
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
		get { return ((_CheckFile.Checked || _CheckKeys.Checked) ? null : "sqlite:check.error.none".LookUp("Choose at least one check.")); }
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		List<SqliteCheckType> types = [];
		if(_CheckFile.Checked) { types.Add(_CheckQuick.Checked ? SqliteCheckType.QUICK : SqliteCheckType.INTEGRITY); }
		if(_CheckKeys.Checked) { types.Add(SqliteCheckType.FOREIGN_KEYS); }

		_Grid.Rows.Clear();
		List<SqliteCheckIssue> issues = [];
		foreach(SqliteCheckType i in types)
		{
			progress.Report("sqlite:check.running".LookUp("$CHECK…", ("CHECK", _GetText(i))));
			issues.AddRange(await Task.Run(() => _Database.CheckAsync(i, _Table, cancellationToken), cancellationToken));
		}

		foreach(SqliteCheckIssue i in issues)
		{
			int n = _Grid.Rows.Add();
			_Grid.Rows[n].Cells[_COL_CHECK].Value = _GetText(i.Type);
			_Grid.Rows[n].Cells[_COL_TABLE].Value = (i.Table ?? string.Empty);
			_Grid.Rows[n].Cells[_COL_ROW].Value = (i.RowId?.ToString(CultureInfo.CurrentCulture) ?? string.Empty);
			_Grid.Rows[n].Cells[_COL_MESSAGE].Value = i.Message;
			_Grid.Rows[n].Tag = i;
		}

		if(issues.Count == 0) { return "sqlite:check.done.ok".LookUp("No problems found."); }
		return ((issues.Count == 1) ? "sqlite:check.done.issue".LookUp("1 problem found.")
									: "sqlite:check.done.issues".LookUp("$COUNT problems found.", ("COUNT", issues.Count.ToString("N0", CultureInfo.CurrentCulture))));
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
		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
