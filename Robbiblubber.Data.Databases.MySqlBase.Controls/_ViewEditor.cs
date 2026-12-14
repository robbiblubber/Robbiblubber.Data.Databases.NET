namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of views of the MySQL family (New › View… of a database, Properties… of a
///          view).</summary>
/// <remarks><para>Pages: "General" (name, database, column names, algorithm, security, definer, check option), "Query" and
///          "Preview" (the first rows of the query).</para>
///          <para>A view is renamed with <c>RENAME TABLE</c> and changed with <c>CREATE OR REPLACE VIEW</c>
///          (<see cref="MySqlBaseViewDefinition.GetStatements"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ViewEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of rows shown on the "Preview" page.</summary>
	private const int _PREVIEW_ROWS = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Database, unquoted.</summary>
	private readonly string _Database;

	/// <summary>Folder that holds the view, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the view in the database, NULL for a new view.</summary>
	private MySqlBaseViewDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseViewDefinition? _Loaded = null;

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

	/// <summary>Algorithm.</summary>
	private readonly ComboBox _ComboAlgorithm = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Security.</summary>
	private readonly ComboBox _ComboSecurity = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Definer.</summary>
	private readonly TextBox _TextDefiner = new();

	/// <summary>Check option.</summary>
	private readonly ComboBox _ComboCheck = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Query.</summary>
	private readonly SqlEditor _Query = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>"Refresh" button of the preview.</summary>
	private readonly Button _ButtonPreview = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>Text of the preview.</summary>
	private readonly Label _LabelPreview = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Rows of the preview.</summary>
	private readonly DataGridView _GridPreview = new() { AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ReadOnly = true,
														 RowHeadersVisible = false, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle,
														 AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;

	/// <summary>Determines if the preview shows the current query.</summary>
	private bool _PreviewCurrent = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the connection.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="folder">Folder that holds the view, NULL if unknown.</param>
	/// <param name="usedNames">Names of the tables and views of the database; a new view gets another name.</param>
	/// <param name="original">Definition of the existing view, NULL for a new view.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _ViewEditor(MySqlBaseCatalog catalog, string database, CatalogFolder? folder, IEnumerable<string> usedNames, MySqlBaseViewDefinition? original,
						 CatalogCommandContext? context)
	{
		ListCommands.Attach(_GridPreview, _ButtonPreview);
		_Catalog = catalog;
		_Database = database;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "mysqlbase:view.title.new".LookUp("New View")
									: "mysqlbase:view.title.properties".LookUp("View Properties: $name", ("name", original.Name)));

		_PageGeneral = new("mysqlbase:view.page.general".LookUp("General"));
		_PageGeneral.AddField("mysqlbase:view.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("mysqlbase:view.database".LookUp("Database:"), _TextDatabase);
		_PageGeneral.AddField("mysqlbase:view.columns".LookUp("&Columns:"), _TextColumns);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
														 Text = "mysqlbase:view.columnshint".LookUp("Column names are optional and separated by commas; without them the view has the column names of its query.") });
		_ComboAlgorithm.Items.AddRange([MySqlBaseViewDefinition.UNDEFINED, MySqlBaseViewDefinition.MERGE, MySqlBaseViewDefinition.TEMPTABLE]);
		_PageGeneral.AddField("mysqlbase:view.algorithm".LookUp("&Algorithm:"), _ComboAlgorithm);
		_ComboSecurity.Items.AddRange([MySqlBaseViewDefinition.DEFINER, MySqlBaseViewDefinition.INVOKER]);
		_PageGeneral.AddField("mysqlbase:view.security".LookUp("&Security:"), _ComboSecurity);
		_PageGeneral.AddField("mysqlbase:view.definer".LookUp("&Definer:"), _TextDefiner);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0),
														 Text = "mysqlbase:definer.hint".LookUp("user@host, for example app@localhost; empty for the current user.") });
		_ComboCheck.Items.AddRange([string.Empty, "LOCAL", "CASCADED"]);
		_PageGeneral.AddField("mysqlbase:view.checkoption".LookUp("C&heck option:"), _ComboCheck);
		string? note = (original?.ReadOnlyReason ?? ((original is null) ? null : "mysqlbase:view.replacehint".LookUp("Changes replace the view with CREATE OR REPLACE VIEW; its privileges are kept.")));
		if(note is not null) { _PageGeneral.AddFooter(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 4), Text = note }); }

		_PageQuery = new("mysqlbase:view.page.query".LookUp("Query"));
		_PageQuery.AddFill(_Query);
		context?.Configure(_Query);

		_PagePreview = new("mysqlbase:view.page.preview".LookUp("Preview"));
		_ButtonPreview.Text = "mysqlbase:view.refresh".LookUp("&Refresh");
		FlowLayoutPanel bar = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
		_ButtonPreview.Margin = new Padding(0);
		bar.Controls.Add(_ButtonPreview);
		bar.Controls.Add(_LabelPreview);
		_PagePreview.AddRow(bar);
		_PagePreview.AddFill(_GridPreview);
		_GridPreview.DefaultCellStyle.NullValue = "NULL";

		Pages = [_PageGeneral, _PageQuery, _PagePreview];

		_Fill(original ?? new MySqlBaseViewDefinition(catalog, database, _MySqlBaseEditors._GetNewName("new_view", usedNames)));
		_SetReadOnly();

		foreach(Control i in new Control[] { _TextName, _TextColumns, _TextDefiner, _Query }) { i.TextChanged += _Input_Changed; }
		foreach(ComboBox i in new[] { _ComboAlgorithm, _ComboSecurity, _ComboCheck }) { i.SelectedIndexChanged += _Input_Changed; }
		_ButtonPreview.Click += async (s, e) => await _PreviewAsync();
		_PagePreview.VisibleChanged += _PagePreview_VisibleChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new view.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseDatabaseItem database, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _MySqlBaseEditors._GetFolderAsync(database, CatalogKind.View, context.CancellationToken));
		IReadOnlyList<string> names = await _MySqlBaseEditors._GetNamesAsync(folder, context.CancellationToken);
		IReadOnlyList<string> tables = await _MySqlBaseEditors._GetNamesAsync(await _MySqlBaseEditors._GetFolderAsync(database, CatalogKind.Table, context.CancellationToken),
																			  context.CancellationToken);

		using _ViewEditor editor = new(database.Catalog, database.Name, folder, names.Concat(tables), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a view.</summary>
	/// <param name="view">View.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the view no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseTableItem view, CatalogCommandContext context)
	{
		MySqlBaseViewDefinition original = (await MySqlBaseViewDefinition.LoadAsync(view.Catalog, view.Database, view.Name, context.CancellationToken)
											?? throw new InvalidOperationException("mysqlbase:view.missing".LookUp("The view $name no longer exists.", ("name", view.QualifiedName))));

		using _ViewEditor editor = new((MySqlBaseCatalog) view.Catalog, view.Database, (view.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the value shown in a cell of the preview.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text, NULL for NULL values.</returns>
	private static object? _GetCellValue(object? value)
	{
		return value switch
		{
			null => null,
			byte[] b => "mysqlbase:view.bytes".LookUp("binary ($size bytes)", ("size", b.Length.ToString(CultureInfo.CurrentCulture))),
			_ => Convert.ToString(value, CultureInfo.CurrentCulture)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(MySqlBaseViewDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextDatabase.Text = definition.Database;
			_TextColumns.Text = _MySqlBaseEditors._JoinNames(definition.Columns);
			_ComboAlgorithm.SelectedItem = (_ComboAlgorithm.Items.Cast<string>().FirstOrDefault(m => m == definition.Algorithm) ?? MySqlBaseViewDefinition.UNDEFINED);
			_ComboSecurity.SelectedItem = (_ComboSecurity.Items.Cast<string>().FirstOrDefault(m => m == definition.Security) ?? MySqlBaseViewDefinition.DEFINER);
			_TextDefiner.Text = (definition.Definer ?? string.Empty);
			_ComboCheck.SelectedItem = (_ComboCheck.Items.Cast<string>().FirstOrDefault(m => string.Equals(m, definition.CheckOption, StringComparison.OrdinalIgnoreCase)) ?? string.Empty);
			_Query.Text = definition.Query.ReplaceLineEndings("\r\n");
		}
		finally { _Filling = false; }
	}


	/// <summary>Makes the controls read-only if the view cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		foreach(TextBox i in new[] { _TextName, _TextColumns, _TextDefiner }) { i.ReadOnly = true; }
		_Query.ReadOnly = true;
		foreach(ComboBox i in new[] { _ComboAlgorithm, _ComboSecurity, _ComboCheck }) { _MySqlBaseEditors._Lock(i, i.Text); }
	}


	/// <summary>Gets the definition that the controls show.</summary>
	/// <returns>Returns the definition.</returns>
	private MySqlBaseViewDefinition _GetDefinition()
	{
		MySqlBaseViewDefinition rval = new(_Catalog, _Database, _TextName.Text.Trim())
		{
			Query = _Query.Text.ReplaceLineEndings("\n").Trim(),
			Algorithm = ((_ComboAlgorithm.SelectedItem as string) ?? MySqlBaseViewDefinition.UNDEFINED),
			Security = ((_ComboSecurity.SelectedItem as string) ?? MySqlBaseViewDefinition.DEFINER),
			Definer = _MySqlBaseEditors._NullIfEmpty(_TextDefiner.Text),
			CheckOption = _MySqlBaseEditors._NullIfEmpty((_ComboCheck.SelectedItem as string) ?? string.Empty)
		};
		rval.Columns.AddRange(_MySqlBaseEditors._SplitNames(_TextColumns.Text));
		return rval;
	}


	/// <summary>Shows the first rows of the query.</summary>
	/// <returns>Returns a task that completes when the preview is shown.</returns>
	private async Task _PreviewAsync()
	{
		MySqlBaseViewDefinition definition = _GetDefinition();
		_ButtonPreview.Enabled = false;
		_GridPreview.Rows.Clear();
		_GridPreview.Columns.Clear();
		_PreviewCurrent = true;

		try
		{
			if(string.IsNullOrWhiteSpace(definition.Query.TrimEnd(';'))) { throw new InvalidOperationException("mysqlbase:view.error.query".LookUp("Enter the query of the view.")); }

			(string[] columns, List<object?[]> rows) = await MySqlBaseViewDefinition.PreviewAsync(_Catalog, definition, _PREVIEW_ROWS);
			if(_GridPreview.IsDisposed) { return; }

			foreach(string i in columns) { _GridPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = i, SortMode = DataGridViewColumnSortMode.NotSortable }); }
			foreach(object?[] i in rows) { _GridPreview.Rows.Add(i.Select(m => _GetCellValue(m) ?? (object) DBNull.Value).ToArray()); }

			string c = columns.Length.ToString(CultureInfo.CurrentCulture), r = rows.Count.ToString(CultureInfo.CurrentCulture);
			_LabelPreview.Text = ((rows.Count < _PREVIEW_ROWS) ? "mysqlbase:view.previewrows".LookUp("$columns columns, $rows rows", ("columns", c), ("rows", r))
															   : "mysqlbase:view.previewfirst".LookUp("$columns columns, first $rows rows", ("columns", c), ("rows", r)));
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


	/// <summary>Gets the box of the algorithm, for tests.</summary>
	internal ComboBox _AlgorithmBox
	{
		get { return _ComboAlgorithm; }
	}


	/// <summary>Gets the box of the check option, for tests.</summary>
	internal ComboBox _CheckOptionBox
	{
		get { return _ComboCheck; }
	}


	/// <summary>Gets the query, for tests.</summary>
	internal SqlEditor _QueryBox
	{
		get { return _Query; }
	}


	/// <summary>Gets the grid of the preview, for tests.</summary>
	internal DataGridView _PreviewGrid
	{
		get { return _GridPreview; }
	}


	/// <summary>Gets the text of the preview, for tests.</summary>
	internal string _PreviewText
	{
		get { return _LabelPreview.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the preview, for tests.</summary>
	/// <returns>Returns a task that completes when the preview is shown.</returns>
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
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _GetDefinition().GetError(_Original); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return (IsReadOnly ? [] : _GetDefinition().GetStatements(_Original));
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		MySqlBaseViewDefinition definition = _GetDefinition();
		await _Catalog.ExecuteInDatabaseAsync(_Database, statements, cancellationToken);
		_Loaded = await MySqlBaseViewDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_OnInputChanged();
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

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		_OnInputChanged();
	}


	/// <summary>Handles the VisibleChanged event of the "Preview" page: the preview is shown when the page is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _PagePreview_VisibleChanged(object? sender, EventArgs e)
	{
		if(_PagePreview.Visible && (!_PreviewCurrent) && _ButtonPreview.Enabled) { await _PreviewAsync(); }
	}
}
