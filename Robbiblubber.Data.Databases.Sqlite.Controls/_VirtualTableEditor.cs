namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of new SQLite virtual tables (New › Virtual Table…): full-text search tables (FTS5)
///          and R*Tree indexes.</summary>
/// <remarks><para>Pages: "General" (name, database, module and columns) and "Full-Text Search" (content, tokenizer, prefix indexes
///          and detail of FTS5 tables). The controls that do not apply to the module are disabled.</para>
///          <para>Choosing a content table fills empty columns with its columns, apart from an INTEGER PRIMARY KEY, which becomes
///          the content row id. Virtual tables cannot be changed; the editor only creates them.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _VirtualTableEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default columns of an R*Tree.</summary>
	private const string _RTREE_COLUMNS = "id, min_x, max_x, min_y, max_y";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Suggested tokenizers.</summary>
	private static readonly string[] _Tokenizers = ["unicode61", "unicode61 remove_diacritics 2", "porter unicode61", "ascii", "trigram"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>Folder that holds the tables of the database, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>User tables of the database, which can be content tables.</summary>
	private readonly IReadOnlyList<SqliteTableItem> _Tables;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Full-Text Search" page.</summary>
	private readonly CatalogEditorPage _PageFts;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Module.</summary>
	private readonly ComboBox _ComboModule = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Columns.</summary>
	private readonly TextBox _TextColumns = new();

	/// <summary>Unindexed columns of an FTS5 table.</summary>
	private readonly TextBox _TextUnindexed = new();

	/// <summary>Auxiliary columns of an R*Tree.</summary>
	private readonly TextBox _TextAuxiliary = new();

	/// <summary>Hint of the module.</summary>
	private readonly Label _LabelHint = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Content: stored in the table, contentless or a content table.</summary>
	private readonly ComboBox _ComboContent = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Row id column of the content table.</summary>
	private readonly TextBox _TextRowId = new();

	/// <summary>"Keep up to date with triggers" check box.</summary>
	private readonly CheckBox _CheckSync = new() { AutoSize = true };

	/// <summary>Tokenizer.</summary>
	private readonly ComboBox _ComboTokenizer = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Prefix lengths.</summary>
	private readonly TextBox _TextPrefix = new();

	/// <summary>Detail.</summary>
	private readonly ComboBox _ComboDetail = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Text of the content stored in the table.</summary>
	private readonly string _ContentStored;

	/// <summary>Text of a contentless table.</summary>
	private readonly string _ContentNone;

	/// <summary>Name of the table that has been created, NULL if it has not been created yet.</summary>
	private string? _Created = null;

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="folder">Folder that holds the tables of the database, NULL if unknown.</param>
	/// <param name="tables">Tables of the database; a new table gets another name, user tables can be content tables.</param>
	internal _VirtualTableEditor(SqliteDatabaseItem database, CatalogFolder? folder, IReadOnlyList<ICatalogItem> tables)
	{
		_Database = database;
		_Folder = folder;
		_Tables = tables.OfType<SqliteTableItem>().Where(m => (m.TableType == "table") && (!m.Flags.HasFlag(CatalogItemFlag.SYSTEM))).ToList();

		Title = "sqlite:virtual.title".LookUp("New Virtual Table");
		_ContentStored = "sqlite:virtual.content.stored".LookUp("(stored in the table)");
		_ContentNone = "sqlite:virtual.content.none".LookUp("(none: contentless)");

		_ComboModule.Items.AddRange(["sqlite:virtual.module.fts5".LookUp("Full-text search (FTS5)"), "sqlite:virtual.module.rtree".LookUp("R*Tree index"),
									 "sqlite:virtual.module.rtreei32".LookUp("R*Tree index with integer coordinates (rtree_i32)")]);
		_ComboContent.Items.Add(_ContentStored);
		_ComboContent.Items.Add(_ContentNone);
		foreach(SqliteTableItem i in _Tables) { _ComboContent.Items.Add(i.Name); }
		_ComboTokenizer.Items.AddRange(_Tokenizers);
		_ComboDetail.Items.AddRange(["sqlite:virtual.detail.default".LookUp("full (default)"), "column", "none"]);
		_CheckSync.Text = "sqlite:virtual.sync".LookUp("&Keep up to date with triggers on the content table");

		_PageGeneral = new("sqlite:virtual.page.general".LookUp("General"));
		_PageGeneral.AddField("sqlite:virtual.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("sqlite:virtual.database".LookUp("Database:"), _TextDatabase);
		_PageGeneral.AddField("sqlite:virtual.module".LookUp("&Module:"), _ComboModule);
		_PageGeneral.AddField("sqlite:virtual.columns".LookUp("&Columns:"), _TextColumns);
		_PageGeneral.AddField("sqlite:virtual.unindexed".LookUp("&Unindexed:"), _TextUnindexed);
		_PageGeneral.AddField("sqlite:virtual.auxiliary".LookUp("&Auxiliary:"), _TextAuxiliary);
		_PageGeneral.AddFooter(_LabelHint);

		_PageFts = new("sqlite:virtual.page.fts".LookUp("Full-Text Search"));
		_PageFts.AddField("sqlite:virtual.content".LookUp("C&ontent:"), _ComboContent);
		_PageFts.AddField("sqlite:virtual.rowid".LookUp("Content &row id:"), _TextRowId);
		_PageFts.AddField(string.Empty, _CheckSync);
		_PageFts.AddField("sqlite:virtual.tokenizer".LookUp("&Tokenizer:"), _ComboTokenizer);
		_PageFts.AddField("sqlite:virtual.prefix".LookUp("&Prefix indexes:"), _TextPrefix);
		_PageFts.AddField("sqlite:virtual.detail".LookUp("&Detail:"), _ComboDetail);
		_PageFts.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
									   Text = "sqlite:virtual.ftshint".LookUp("An external content table holds the rows; the index refers to them by the row id. Prefix indexes speed up prefix queries (e.g. \"2 3\"); the trigram tokenizer allows LIKE and substring searches.") });

		Pages = [_PageGeneral, _PageFts];

		_Filling = true;
		try
		{
			_TextName.Text = _SqliteObjects._GetNewName("new_search", tables.Select(m => m.Name));
			_TextDatabase.Text = database.Name;
			_ComboModule.SelectedIndex = 0;
			_ComboContent.SelectedIndex = 0;
			_ComboDetail.SelectedIndex = 0;
		}
		finally { _Filling = false; }
		_UpdateControls();

		_TextName.TextChanged += _Input_Changed;
		_ComboModule.SelectedIndexChanged += _ComboModule_SelectedIndexChanged;
		_TextColumns.TextChanged += _Input_Changed;
		_TextUnindexed.TextChanged += _Input_Changed;
		_TextAuxiliary.TextChanged += _Input_Changed;
		_ComboContent.TextChanged += _ComboContent_TextChanged;
		_TextRowId.TextChanged += _Input_Changed;
		_CheckSync.CheckedChanged += _Input_Changed;
		_ComboTokenizer.TextChanged += _Input_Changed;
		_TextPrefix.TextChanged += _Input_Changed;
		_ComboDetail.SelectedIndexChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the module of the input.</summary>
	private SqliteVirtualTableModule _Module
	{
		get { return (SqliteVirtualTableModule) Math.Max(0, _ComboModule.SelectedIndex); }
	}


	/// <summary>Gets the content of the input: NULL if it is stored in the table, empty for a contentless table, otherwise the
	///          content table.</summary>
	private string? _Content
	{
		get
		{
			string text = _ComboContent.Text.Trim();
			if((text.Length == 0) || (text == _ContentStored)) { return null; }
			return ((text == _ContentNone) ? string.Empty : text);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the controls that apply to the module and shows its hint.</summary>
	private void _UpdateControls()
	{
		bool fts = (_Module == SqliteVirtualTableModule.FTS5);
		bool external = (!string.IsNullOrEmpty(_Content));

		_TextUnindexed.Enabled = fts;
		_TextAuxiliary.Enabled = (!fts);
		foreach(Control i in _PageFts.Controls) { i.Enabled = fts; }
		_TextRowId.Enabled = (fts && external);
		_CheckSync.Enabled = (fts && external);

		_LabelHint.Text = (fts ? "sqlite:virtual.hint.fts5".LookUp("Columns and unindexed columns are separated by commas. Unindexed columns are stored but cannot be searched.")
							   : "sqlite:virtual.hint.rtree".LookUp("Columns: the integer id, then a minimum and a maximum column for each of 1 to 5 dimensions. Auxiliary columns store further values."));
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private SqliteVirtualTableDefinition _GetDefinition()
	{
		SqliteVirtualTableDefinition rval = new(_Database.Name, _TextName.Text.Trim(), _Module);
		rval.Columns.AddRange(_SqliteObjects._SplitNames(_TextColumns.Text));

		if(rval.Module == SqliteVirtualTableModule.FTS5)
		{
			rval.UnindexedColumns.AddRange(_SqliteObjects._SplitNames(_TextUnindexed.Text));
			rval.Content = _Content;
			rval.ContentRowId = (string.IsNullOrEmpty(rval.Content) ? null : _TextRowId.Text.Trim());
			rval.SyncTriggers = (_CheckSync.Checked && (!string.IsNullOrEmpty(rval.Content)));
			rval.Tokenizer = _ComboTokenizer.Text.Trim();
			rval.Prefix = _TextPrefix.Text.Trim();
			rval.Detail = ((_ComboDetail.SelectedIndex > 0) ? _ComboDetail.Text : null);
		}
		else { rval.AuxiliaryColumns.AddRange(_SqliteObjects._SplitNames(_TextAuxiliary.Text)); }
		return rval;
	}


	/// <summary>Fills empty columns with the columns of the content table; an INTEGER PRIMARY KEY becomes the row id.</summary>
	/// <returns>Returns a task that completes when the columns have been filled.</returns>
	private async Task _FillFromContentAsync()
	{
		SqliteTableItem? table = _Tables.FirstOrDefault(m => m.Name.Equals(_Content, StringComparison.OrdinalIgnoreCase));
		if((table is null) || (_TextColumns.Text.Trim().Length > 0)) { return; }

		IReadOnlyList<IColumnItem> columns;
		try
		{
			columns = await table.GetColumnsAsync();
		}
		catch(Exception) { return; }
		if(_TextColumns.IsDisposed || (_TextColumns.Text.Trim().Length > 0)) { return; }

		List<SqliteColumnItem> pk = columns.OfType<SqliteColumnItem>().Where(m => m.PrimaryKeyPosition > 0).ToList();
		string? rowid = (((pk.Count == 1) && pk[0].DataType.Equals("INTEGER", StringComparison.OrdinalIgnoreCase)) ? pk[0].Name : null);

		_TextColumns.Text = _SqliteObjects._JoinNames(columns.Select(m => m.Name).Where(m => !m.Equals(rowid, StringComparison.OrdinalIgnoreCase)));
		if(rowid is not null) { _TextRowId.Text = rowid; }
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }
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


	/// <summary>Gets the module box, for tests.</summary>
	internal ComboBox _ModuleBox
	{
		get { return _ComboModule; }
	}


	/// <summary>Gets the columns field, for tests.</summary>
	internal TextBox _ColumnsBox
	{
		get { return _TextColumns; }
	}


	/// <summary>Gets the unindexed columns field, for tests.</summary>
	internal TextBox _UnindexedBox
	{
		get { return _TextUnindexed; }
	}


	/// <summary>Gets the content box, for tests.</summary>
	internal ComboBox _ContentBox
	{
		get { return _ComboContent; }
	}


	/// <summary>Gets the content row id field, for tests.</summary>
	internal TextBox _RowIdBox
	{
		get { return _TextRowId; }
	}


	/// <summary>Gets the "Keep up to date" check box, for tests.</summary>
	internal CheckBox _SyncCheckBox
	{
		get { return _CheckSync; }
	}


	/// <summary>Gets the tokenizer box, for tests.</summary>
	internal ComboBox _TokenizerBox
	{
		get { return _ComboTokenizer; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the columns from the content table as choosing it does, for tests.</summary>
	/// <returns>Returns a task.</returns>
	internal Task _FillFromContentForTest()
	{
		return _FillFromContentAsync();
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
	/// <remarks>A virtual table cannot be changed once it has been created.</remarks>
	public bool IsReadOnly
	{
		get { return (_Created is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return ((_Created is null) ? _GetDefinition().Error : null); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return ((_Created is null) ? _GetDefinition().GetStatements() : []);
	}


	/// <inheritdoc/>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return _Database.Catalog.ExecuteScriptAsync(statements, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Created = _TextName.Text.Trim();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.Table, _Created);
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


	/// <summary>Handles the SelectedIndexChanged event of the module box: an R*Tree gets default columns.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboModule_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if((_Module != SqliteVirtualTableModule.FTS5) && (_TextColumns.Text.Trim().Length == 0)) { _TextColumns.Text = _RTREE_COLUMNS; }
		if((_Module == SqliteVirtualTableModule.FTS5) && (_TextColumns.Text.Trim() == _RTREE_COLUMNS)) { _TextColumns.Text = string.Empty; }
		_UpdateControls();
		_OnInputChanged();
	}


	/// <summary>Handles the TextChanged event of the content box: a content table fills empty columns.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ComboContent_TextChanged(object? sender, EventArgs e)
	{
		_UpdateControls();
		_OnInputChanged();
		if(!_Filling) { await _FillFromContentAsync(); }
	}
}
