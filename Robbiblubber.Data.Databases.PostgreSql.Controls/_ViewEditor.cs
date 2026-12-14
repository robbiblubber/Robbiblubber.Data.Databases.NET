namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL views and materialized views (New › View…, New › Materialized View…
///          and Properties… of a view).</summary>
/// <remarks><para>Pages: "General" (name, schema, column names, check option or "fill with data", comment), "Query" and
///          "Preview" (the first rows of the query).</para>
///          <para>A view is changed with CREATE OR REPLACE VIEW; a materialized view whose query or columns change is dropped and
///          created again with its indexes.</para></remarks>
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
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Determines if the view is a materialized view.</summary>
	private readonly bool _Materialized;

	/// <summary>Folder that holds the view, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the view in the database, NULL for a new view.</summary>
	private PostgreSqlViewDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlViewDefinition? _Loaded = null;

	/// <summary>Page "Privileges", NULL for none.</summary>
	private _PrivilegesPage? _Privileges = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Query" page.</summary>
	private readonly CatalogEditorPage _PageQuery;

	/// <summary>"Preview" page.</summary>
	private readonly CatalogEditorPage _PagePreview;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Column names.</summary>
	private readonly TextBox _TextColumns = new();

	/// <summary>Check option of a view.</summary>
	private readonly ComboBox _ComboCheck = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"Fill with data" check box of a materialized view.</summary>
	private readonly CheckBox _CheckData = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Query.</summary>
	private readonly SqlEditor _Query = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>"Refresh" button of the preview.</summary>
	private readonly Button _ButtonPreview = new() { AutoSize = true, MinimumSize = new Size(100, 27), UseVisualStyleBackColor = true };

	/// <summary>Text of the preview.</summary>
	private readonly Label _LabelPreview = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Rows of the preview.</summary>
	private readonly DataGridView _GridPreview = new() { AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ReadOnly = true,
														 RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
														 BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;

	/// <summary>Determines if the preview shows the current query.</summary>
	private bool _PreviewCurrent = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="materialized">Determines if the view is a materialized view.</param>
	/// <param name="folder">Folder that holds the view, NULL if unknown.</param>
	/// <param name="usedNames">Names of the views of the folder; a new view gets another name.</param>
	/// <param name="original">Definition of the existing view, NULL for a new view.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _ViewEditor(ICatalog catalog, string schema, bool materialized, CatalogFolder? folder, IEnumerable<string> usedNames, PostgreSqlViewDefinition? original,
						 CatalogCommandContext? context)
	{
		ListCommands.Attach(_GridPreview, _ButtonPreview);
		_Catalog = catalog;
		_Schema = schema;
		_Materialized = materialized;
		_Folder = folder;
		_Original = original;

		if(materialized)
		{
			Title = ((original is null) ? "postgresql:view.title.newmaterialized".LookUp("New Materialized View")
										: "postgresql:view.title.materialized".LookUp("Materialized View Properties: $name", ("name", original.Name)));
		}
		else
		{
			Title = ((original is null) ? "postgresql:view.title.new".LookUp("New View")
										: "postgresql:view.title.properties".LookUp("View Properties: $name", ("name", original.Name)));
		}

		_PageGeneral = new("postgresql:view.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:view.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:view.schema".LookUp("Schema:"), _TextSchema);
		_PageGeneral.AddField("postgresql:view.columns".LookUp("&Columns:"), _TextColumns);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true,
														 Text = "postgresql:view.columnshint".LookUp("Column names are optional and separated by commas; without them the view has the column names of its query.") });
		if(materialized)
		{
			_CheckData.Text = "postgresql:view.withdata".LookUp("&Fill with data");
			_PageGeneral.AddField(string.Empty, _CheckData);
		}
		else
		{
			_ComboCheck.Items.AddRange([string.Empty, "LOCAL", "CASCADED"]);
			_PageGeneral.AddField("postgresql:view.checkoption".LookUp("C&heck option:"), _ComboCheck);
		}
		_PageGeneral.AddField("postgresql:view.comment".LookUp("C&omment:"), _TextComment);
		if(original is not null)
		{
			_PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
											   Text = (materialized ? "postgresql:view.rebuildhint".LookUp("Changes of the query or the columns drop the materialized view and create it again with its indexes.")
																	: "postgresql:view.replacehint".LookUp("The query can add columns at the end; columns cannot be removed, renamed or changed in type.")) });
		}

		_PageQuery = new("postgresql:view.page.query".LookUp("Query"));
		_PageQuery.AddFill(_Query);
		context?.Configure(_Query);

		_PagePreview = new("postgresql:view.page.preview".LookUp("Preview"));
		_ButtonPreview.Text = "postgresql:view.refresh".LookUp("&Refresh");
		FlowLayoutPanel bar = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
		_ButtonPreview.Margin = new Padding(0);
		bar.Controls.Add(_ButtonPreview);
		bar.Controls.Add(_LabelPreview);
		_PagePreview.AddRow(bar);
		_PagePreview.AddFill(_GridPreview);
		_GridPreview.DefaultCellStyle.NullValue = "NULL";

		Pages = [_PageGeneral, _PageQuery, _PagePreview];

		_Fill(original ?? new PostgreSqlViewDefinition(schema, _PostgreSqlEditors._GetNewName((materialized ? "new_mview" : "new_view"), usedNames), materialized));

		_TextName.TextChanged += _Input_Changed;
		_TextColumns.TextChanged += _Input_Changed;
		_ComboCheck.SelectedIndexChanged += _Input_Changed;
		_CheckData.CheckedChanged += _Input_Changed;
		_TextComment.TextChanged += _Input_Changed;
		_Query.TextChanged += _Input_Changed;
		_ButtonPreview.Click += async (s, e) => await _PreviewAsync();
		_PagePreview.VisibleChanged += _PagePreview_VisibleChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new view or materialized view.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="materialized">Determines if a materialized view is created.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlSchemaItem schema, bool materialized, CatalogCommandContext context)
	{
		CatalogKind kind = (materialized ? CatalogKind.MaterializedView : CatalogKind.View);
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _PostgreSqlEditors._GetFolderAsync(schema, kind, context.CancellationToken));
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, context.CancellationToken);

		using _ViewEditor editor = new(schema.Catalog, schema.Name, materialized, folder, names, null, context);
		editor._SetPrivileges(await _PrivilegesPage._CreateAsync(schema.Catalog, "TABLE", null, context.CancellationToken));
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a view or materialized view.</summary>
	/// <param name="view">View or materialized view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the view no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlTableItem view, CatalogCommandContext context)
	{
		PostgreSqlViewDefinition original = (await PostgreSqlViewDefinition.LoadAsync(view.Catalog, view.Schema, view.Name, context.CancellationToken)
											 ?? throw new InvalidOperationException("postgresql:view.missing".LookUp("The view $name no longer exists.", ("name", view.QualifiedName))));

		using _ViewEditor editor = new(view.Catalog, view.Schema, original.IsMaterialized, (view.Parent as CatalogFolder), [], original, context);
		editor._SetPrivileges(await _PrivilegesPage._CreateAsync(view.Catalog, "TABLE", view, context.CancellationToken));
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
			byte[] b => "postgresql:view.bytes".LookUp("bytea ($size bytes)", ("size", b.Length.ToString(CultureInfo.CurrentCulture))),
			_ => Convert.ToString(value, CultureInfo.CurrentCulture)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlViewDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			_TextColumns.Text = _PostgreSqlEditors._JoinNames(definition.Columns);
			_ComboCheck.SelectedItem = (_ComboCheck.Items.Cast<string>().FirstOrDefault(m => string.Equals(m, definition.CheckOption, StringComparison.OrdinalIgnoreCase)) ?? string.Empty);
			_CheckData.Checked = definition.WithData;
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_Query.Text = definition.Query.ReplaceLineEndings("\r\n");
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	/// <remarks>The definition of an existing view is a copy of the original, so the indexes of a materialized view are kept.</remarks>
	private PostgreSqlViewDefinition _GetDefinition()
	{
		PostgreSqlViewDefinition rval = (_Original?.Clone() ?? new PostgreSqlViewDefinition(_Schema, string.Empty, _Materialized));
		rval.Name = _TextName.Text.Trim();
		rval.Query = _Query.Text.ReplaceLineEndings("\n").Trim();
		rval.CheckOption = (_Materialized ? null : _PostgreSqlEditors._NullIfEmpty(Convert.ToString(_ComboCheck.SelectedItem, CultureInfo.InvariantCulture) ?? string.Empty));
		rval.WithData = (_Materialized ? _CheckData.Checked : true);
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		rval.Columns.Clear();
		rval.Columns.AddRange(_PostgreSqlEditors._SplitNames(_TextColumns.Text));

		return rval;
	}


	/// <summary>Shows the first rows of the query.</summary>
	/// <returns>Returns a task that completes when the preview is shown.</returns>
	private async Task _PreviewAsync()
	{
		PostgreSqlViewDefinition definition = _GetDefinition();
		_ButtonPreview.Enabled = false;
		_GridPreview.Rows.Clear();
		_GridPreview.Columns.Clear();
		_PreviewCurrent = true;

		try
		{
			if(string.IsNullOrWhiteSpace(definition.Query.TrimEnd(';'))) { throw new InvalidOperationException("postgresql:view.error.query".LookUp("Enter the query of the view.")); }

			(string[] columns, List<object?[]> rows) = await PostgreSqlViewDefinition.PreviewAsync(_Catalog, definition, _PREVIEW_ROWS);
			if(_GridPreview.IsDisposed) { return; }

			foreach(string i in columns) { _GridPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = i, SortMode = DataGridViewColumnSortMode.NotSortable }); }
			foreach(object?[] i in rows) { _GridPreview.Rows.Add(i.Select(m => _GetCellValue(m) ?? (object) DBNull.Value).ToArray()); }

			string c = columns.Length.ToString(CultureInfo.CurrentCulture), r = rows.Count.ToString(CultureInfo.CurrentCulture);
			_LabelPreview.Text = ((rows.Count < _PREVIEW_ROWS) ? "postgresql:view.previewrows".LookUp("$columns columns, $rows rows", ("columns", c), ("rows", r))
															   : "postgresql:view.previewfirst".LookUp("$columns columns, first $rows rows", ("columns", c), ("rows", r)));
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

	/// <summary>Gets the name of the object in GRANT and REVOKE, as it is after the changes.</summary>
	internal string _SqlName
	{
		get { return (PostgreSqlLanguage.Instance.QuoteIdentifier(_GetDefinition().Schema) + "." + PostgreSqlLanguage.Instance.QuoteIdentifier(_GetDefinition().Name)); }
	}


	/// <summary>Gets the page "Privileges", NULL if there is none; for tests.</summary>
	internal _PrivilegesPage? _PrivilegesPage
	{
		get { return _Privileges; }
	}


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


	/// <summary>Gets the check option field, for tests.</summary>
	internal ComboBox _CheckOptionBox
	{
		get { return _ComboCheck; }
	}


	/// <summary>Gets the "Fill with data" check box, for tests.</summary>
	internal CheckBox _WithDataBox
	{
		get { return _CheckData; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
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
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the page "Privileges".</summary>
	/// <param name="page">Page, NULL if the privileges cannot be read; then nothing is added.</param>
	internal void _SetPrivileges(_PrivilegesPage? page)
	{
		if(page is null) { return; }

		_Privileges = page;
		Pages = [.. Pages, page.Page];
		page.ReadOnly = IsReadOnly;
		page.Changed += (s, e) => _OnInputChanged();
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
		get; private set;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return (_GetDefinition().GetError() ?? _Privileges?.Error); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return [.. _GetDefinition().GetStatements(_Original), .. (_Privileges?.GetStatements(_SqlName) ?? [])];
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the view is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlViewDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlViewDefinition.LoadAsync(_Catalog, definition.Schema, definition.Name, cancellationToken);
		if(_Privileges is not null) { await _Privileges.ReloadAsync(_Catalog, _SqlName, cancellationToken); }
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_Privileges?.Applied();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, (_Materialized ? CatalogKind.MaterializedView : CatalogKind.View), _Original?.Name);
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
