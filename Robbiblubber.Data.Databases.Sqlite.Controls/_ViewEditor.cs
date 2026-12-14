namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQLite views (New › View…, Properties… of a view).</summary>
/// <remarks><para>Pages: "General" (name, database, optional column names), "Query" (the SELECT statement in an SQL editor) and
///          "Preview" (the first rows of the query and the columns of the view).</para>
///          <para>SQLite cannot change views: a changed view is dropped and created again in one transaction, with its triggers;
///          <see cref="SqliteCatalog.ApplyViewAsync"/> checks the new view and the other views before the commit.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ViewEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of rows of the preview.</summary>
	private const int _PREVIEW_ROWS = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>Folder that holds the views of the database, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the view in the database, NULL for a new view.</summary>
	private SqliteViewDefinition? _Original;

	/// <summary>CREATE TRIGGER statements of the triggers of the view.</summary>
	private IReadOnlyList<string> _Triggers;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Query" page.</summary>
	private readonly CatalogEditorPage _PageQuery;

	/// <summary>"Preview" page.</summary>
	private readonly CatalogEditorPage _PagePreview;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Column names.</summary>
	private readonly TextBox _TextColumns = new();

	/// <summary>Query.</summary>
	private readonly SqlEditor _Query = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>"Refresh" button of the preview.</summary>
	private readonly Button _ButtonPreview = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>State of the preview: columns and rows, or the error.</summary>
	private readonly Label _LabelPreview = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Rows of the preview.</summary>
	private readonly DataGridView _GridPreview = new() { AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ReadOnly = true,
														 RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
														 BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;

	/// <summary>Determines if the preview shows the current input.</summary>
	private bool _PreviewCurrent = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="folder">Folder that holds the views of the database, NULL if unknown.</param>
	/// <param name="viewNames">Names of the views of the database; a new view gets another name.</param>
	/// <param name="original">Definition of the existing view, NULL for a new view.</param>
	/// <param name="triggers">CREATE TRIGGER statements of the triggers of the existing view.</param>
	/// <param name="context">Context of the command.</param>
	internal _ViewEditor(SqliteDatabaseItem database, CatalogFolder? folder, IEnumerable<string> viewNames, SqliteViewDefinition? original, IReadOnlyList<string> triggers,
						 CatalogCommandContext context)
	{
		ListCommands.Attach(_GridPreview, _ButtonPreview);
		_Database = database;
		_Folder = folder;
		_Original = original;
		_Triggers = triggers;

		Title = ((original is null) ? "sqlite:view.title.new".LookUp("New View")
									: "sqlite:view.title.properties".LookUp("View Properties: $NAME", ("NAME", original.Name)));

		_PageGeneral = new("sqlite:view.page.general".LookUp("General"));
		_PageGeneral.AddField("sqlite:view.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("sqlite:view.database".LookUp("Database:"), _TextDatabase);
		_PageGeneral.AddField("sqlite:view.columns".LookUp("&Columns:"), _TextColumns);
		_PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
										   Text = "sqlite:view.columnshint".LookUp("Column names are optional and separated by commas; without them the view has the column names of its query.") });

		_PageQuery = new("sqlite:view.page.query".LookUp("Query"));
		_PageQuery.AddFill(_Query);
		context.Configure(_Query);

		_PagePreview = new("sqlite:view.page.preview".LookUp("Preview"));
		_ButtonPreview.Text = "sqlite:view.refresh".LookUp("&Refresh");
		FlowLayoutPanel bar = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
		_ButtonPreview.Margin = new Padding(0);
		bar.Controls.Add(_ButtonPreview);
		bar.Controls.Add(_LabelPreview);
		_PagePreview.AddRow(bar);
		_PagePreview.AddFill(_GridPreview);
		_GridPreview.DefaultCellStyle.NullValue = "NULL";

		Pages = [_PageGeneral, _PageQuery, _PagePreview];

		_Fill(original ?? new SqliteViewDefinition(database.Name, _SqliteObjects._GetNewName("new_view", viewNames)));

		_TextName.TextChanged += _Input_Changed;
		_TextColumns.TextChanged += _Input_Changed;
		_Query.TextChanged += _Input_Changed;
		_ButtonPreview.Click += async (s, e) => await _PreviewAsync();
		_PagePreview.VisibleChanged += _PagePreview_VisibleChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a value in the preview.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the value as text, NULL for NULL.</returns>
	private static object? _GetCellValue(object? value)
	{
		return value switch
		{
			null => null,
			byte[] b => "sqlite:view.blob".LookUp("BLOB ($SIZE bytes)", ("SIZE", b.Length.ToString(CultureInfo.CurrentCulture))),
			_ => Convert.ToString(value, CultureInfo.CurrentCulture)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(SqliteViewDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextDatabase.Text = _Database.Name;
			_TextColumns.Text = _SqliteObjects._JoinNames(definition.Columns);
			_Query.Text = definition.Query.Replace("\n", "\r\n");
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private SqliteViewDefinition _GetDefinition()
	{
		SqliteViewDefinition rval = new(_Database.Name, _TextName.Text.Trim()) { Query = _Query.Text };
		rval.Columns.AddRange(_SqliteObjects._SplitNames(_TextColumns.Text));

		return rval;
	}


	/// <summary>Executes the query and shows the first rows.</summary>
	/// <returns>Returns a task.</returns>
	private async Task _PreviewAsync()
	{
		SqliteViewDefinition definition = _GetDefinition();
		_ButtonPreview.Enabled = false;
		_GridPreview.Rows.Clear();
		_GridPreview.Columns.Clear();
		_PreviewCurrent = true;

		try
		{
			if(string.IsNullOrWhiteSpace(definition.Query)) { throw new InvalidOperationException("sqlite:view.error.query".LookUp("Enter the query of the view.")); }

			(string[] columns, List<object?[]> rows) = await ((SqliteCatalog) _Database.Catalog).PreviewViewAsync(definition, _PREVIEW_ROWS);
			if(_GridPreview.IsDisposed) { return; }

			foreach(string i in columns) { _GridPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = i, SortMode = DataGridViewColumnSortMode.NotSortable }); }
			foreach(object?[] i in rows) { _GridPreview.Rows.Add(i.Select(m => _GetCellValue(m) ?? (object) DBNull.Value).ToArray()); }

			_LabelPreview.Text = ((rows.Count < _PREVIEW_ROWS) ? "sqlite:view.previewrows".LookUp("$COLUMNS columns, $ROWS rows", ("COLUMNS", columns.Length.ToString(CultureInfo.CurrentCulture)),
																														 ("ROWS", rows.Count.ToString(CultureInfo.CurrentCulture)))
															   : "sqlite:view.previewfirst".LookUp("$COLUMNS columns, first $ROWS rows", ("COLUMNS", columns.Length.ToString(CultureInfo.CurrentCulture)),
																																  ("ROWS", rows.Count.ToString(CultureInfo.CurrentCulture))));
		}
		catch(Exception ex) when (!_GridPreview.IsDisposed) { _LabelPreview.Text = ex.Message; }
		finally
		{
			if(!_ButtonPreview.IsDisposed) { _ButtonPreview.Enabled = true; }
		}
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		_PreviewCurrent = false;
		InputChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the column names field, for tests.</summary>
	internal TextBox _ColumnsBox
	{
		get { return _TextColumns; }
	}


	/// <summary>Gets the query editor, for tests.</summary>
	internal SqlEditor _QueryBox
	{
		get { return _Query; }
	}


	/// <summary>Gets the preview grid, for tests.</summary>
	internal DataGridView _PreviewGrid
	{
		get { return _GridPreview; }
	}


	/// <summary>Gets the state of the preview, for tests.</summary>
	internal string _PreviewText
	{
		get { return _LabelPreview.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes the preview as "Refresh" does, for tests.</summary>
	/// <returns>Returns a task.</returns>
	internal Task _PreviewForTest()
	{
		return _PreviewAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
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
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _GetDefinition().Error; }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _GetDefinition().GetStatements(_Original, _Triggers);
	}


	/// <inheritdoc/>
	/// <remarks>The view is changed by <see cref="SqliteCatalog.ApplyViewAsync"/>, which executes the same statements and checks
	///          the views before the commit.</remarks>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return ((SqliteCatalog) _Database.Catalog).ApplyViewAsync(_Original, _GetDefinition(), cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		SqliteViewDefinition d = _GetDefinition();
		if(_Original is not null) { _Triggers = d.RenameTriggers(_Original, _Triggers); }
		_Original = SqliteViewDefinition.Parse(d.GetCreateStatement(), _Database.Name);
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.View, _Original?.Name);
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
		_OnInputChanged();
	}


	/// <summary>Handles the VisibleChanged event of the preview page: the preview is refreshed when the input has changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _PagePreview_VisibleChanged(object? sender, EventArgs e)
	{
		if(_PagePreview.Visible && (!_PreviewCurrent) && _ButtonPreview.Enabled) { await _PreviewAsync(); }
	}
}
