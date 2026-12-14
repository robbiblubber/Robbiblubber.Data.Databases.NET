namespace Robbiblubber.Data.Databases.SharepointTables.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements the editor of SharePoint lists (New › List…, Properties… of a list, New › Column… and
///          Properties… of a column).</summary>
/// <remarks><para>Pages: "General" (name and description) and "Columns" (name, display name, type, length, choices or lookup
///          list, required, unique, indexed, default value and description).</para>
///          <para>The pages edit a <see cref="SharepointListDefinition"/>, which writes <c>CREATE TABLE</c> for a new list and
///          <c>ALTER TABLE</c> statements for an existing one. The name of an existing list, and the names, types, lengths and
///          lookups of its existing columns cannot be changed; columns that cannot be created with SQL are shown, but can only
///          be removed.</para>
///          <para>SharePoint has no transactions: if a statement fails, the statements before it stay executed. The editor then
///          reads the list again, so the next "Apply" executes only what is left.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ListEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the name column of the grid.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Index of the display name column of the grid.</summary>
	private const int _COL_DISPLAY = 1;

	/// <summary>Index of the type column of the grid.</summary>
	private const int _COL_TYPE = 2;

	/// <summary>Index of the length column of the grid.</summary>
	private const int _COL_LENGTH = 3;

	/// <summary>Index of the choices / list column of the grid.</summary>
	private const int _COL_VALUES = 4;

	/// <summary>Index of the required column of the grid.</summary>
	private const int _COL_REQUIRED = 5;

	/// <summary>Index of the unique column of the grid.</summary>
	private const int _COL_UNIQUE = 6;

	/// <summary>Index of the indexed column of the grid.</summary>
	private const int _COL_INDEXED = 7;

	/// <summary>Index of the default column of the grid.</summary>
	private const int _COL_DEFAULT = 8;

	/// <summary>Index of the description column of the grid.</summary>
	private const int _COL_DESCRIPTION = 9;

	/// <summary>Index of the "Columns" page.</summary>
	internal const int _PAGE_COLUMNS = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Types offered for new columns.</summary>
	private static readonly string[] _Types = ["TEXT", "NOTE", "NUMBER", "CURRENCY", "DATE", "DATE_TIME", "BOOLEAN", "CHOICE", "MULTI_CHOICE", "LOOKUP", "MULTI_LOOKUP",
											   "PERSON", "MULTI_PERSON", "HYPERLINK", "PICTURE"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly SharepointCatalog _Catalog;

	/// <summary>Folder that holds the lists, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Names of the lists of the site.</summary>
	private readonly string[] _ListNames;

	/// <summary>Definition of the list in SharePoint, NULL for a new list.</summary>
	private SharepointListDefinition? _Original;

	/// <summary>Definition that the pages edit.</summary>
	private SharepointListDefinition _Target;

	/// <summary>Definition read after the last apply, NULL if it could not be read.</summary>
	private SharepointListDefinition? _Reloaded = null;

	/// <summary>Row that is selected when the grid is shown first, NULL for none.</summary>
	private DataGridViewRow? _PendingRow;

	/// <summary>Determines if the name of <see cref="_PendingRow"/> is edited when the grid is shown first.</summary>
	private bool _PendingEdit = false;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Columns" page.</summary>
	private readonly CatalogEditorPage _PageColumns;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Site.</summary>
	private readonly TextBox _TextSite = new() { ReadOnly = true };

	/// <summary>Description.</summary>
	private readonly TextBox _TextDescription = new() { Multiline = true, Height = 60, ScrollBars = ScrollBars.Vertical };

	/// <summary>Note on the "General" page.</summary>
	private readonly Label _LabelGeneral = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Columns.</summary>
	private readonly DataGridView _Grid = new()
	{
		AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
		SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
		EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill
	};

	/// <summary>"Add Column" button.</summary>
	private readonly Button _ButtonAdd = new() { AutoSize = true, MinimumSize = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = new() { AutoSize = true, MinimumSize = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;

	/// <summary>Determines if the list could not be read again after an apply.</summary>
	private bool _IsStale = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder that holds the lists, NULL if unknown.</param>
	/// <param name="listNames">Names of the lists of the site; a new list gets another name.</param>
	/// <param name="original">Definition of the existing list, NULL for a new list.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL for none.</param>
	/// <param name="newColumn">Determines if a new column is added and edited.</param>
	internal _ListEditor(SharepointCatalog catalog, CatalogFolder? folder, IEnumerable<string> listNames, SharepointListDefinition? original, string? column = null, bool newColumn = false)
	{
		ListCommands.Attach(_Grid, _ButtonAdd, _ButtonRemove);
		_Catalog = catalog;
		_Folder = folder;
		_ListNames = listNames.ToArray();
		_Original = original;
		_Target = (original?.Clone() ?? SharepointListDefinition.CreateNew(_GetNewName("NewList", _ListNames)));

		Title = ((original is null) ? "sharepoint:list.title.new".LookUp("New List")
									: "sharepoint:list.title.properties".LookUp("List Properties: $NAME", ("NAME", original.Name)));

		_PageGeneral = new("sharepoint:list.page.general".LookUp("General"));
		_PageGeneral.AddField("sharepoint:list.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("sharepoint:list.site".LookUp("Site:"), _TextSite);
		_PageGeneral.AddField("sharepoint:list.description".LookUp("&Description:"), _TextDescription);
		_PageGeneral.AddFooter(_LabelGeneral);

		_PageColumns = new("sharepoint:list.page.columns".LookUp("Columns"));
		_BuildGrid();
		_ButtonAdd.Text = "sharepoint:list.addcolumn".LookUp("Add &Column");
		_ButtonRemove.Text = "sharepoint:list.remove".LookUp("&Remove");
		FlowLayoutPanel buttons = new() { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
		buttons.Controls.AddRange([_ButtonAdd, _ButtonRemove]);
		TableLayoutPanel panel = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
		panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		panel.Controls.Add(_Grid, 0, 0);
		panel.Controls.Add(buttons, 1, 0);
		_PageColumns.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
										Text = "sharepoint:list.columnhint".LookUp("Choices are separated by semicolons; a lookup names a list, or list.column. The name, type, length and lookup of existing columns cannot be changed.") });
		_PageColumns.AddFill(panel);

		Pages = [_PageGeneral, _PageColumns];

		_Fill();
		if(newColumn)
		{
			_PendingRow = _AddColumn(new SharepointColumnDefinition(_GetNewColumnName(), SharepointColumnType.TEXT));
			_PendingEdit = true;
		}
		else if(column is not null)
		{
			_PendingRow = _Grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(m => ((SharepointColumnDefinition) m.Tag!).Name.Equals(column, StringComparison.OrdinalIgnoreCase));
		}

		_TextName.TextChanged += _TextName_TextChanged;
		_TextDescription.TextChanged += _TextDescription_TextChanged;
		_Grid.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
		_Grid.EditingControlShowing += _Grid_EditingControlShowing;
		_Grid.CellValueChanged += _Grid_CellValueChanged;
		_Grid.VisibleChanged += _Grid_VisibleChanged;
		_Grid.DataError += (s, e) => e.ThrowException = false;
		_Grid.SelectionChanged += (s, e) => _UpdateButtons();
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += (s, e) => _RemoveColumn(_Grid.CurrentRow);

		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new list.</summary>
	/// <param name="site">Site.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _NewAsync(SharepointSiteItem site, CatalogCommandContext context)
	{
		SharepointCatalog catalog = (SharepointCatalog) site.Catalog;
		CatalogFolder? folder = (await site.GetChildrenAsync(context.CancellationToken)).OfType<CatalogFolder>().FirstOrDefault();
		IReadOnlyList<string> names = await catalog.GetListNamesAsync(context.CancellationToken);

		using _ListEditor editor = new(catalog, folder, names, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a list.</summary>
	/// <param name="list">List.</param>
	/// <param name="column">Column that is selected on the "Columns" page, NULL to show the "General" page.</param>
	/// <param name="newColumn">Determines if a new column is added and edited on the "Columns" page.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _EditAsync(SharepointListItem list, string? column, bool newColumn, CatalogCommandContext context)
	{
		SharepointCatalog catalog = list.Catalog;
		SharepointListDefinition original = (await catalog.GetListDefinitionAsync(list.List.Name, context.CancellationToken) ??
											 throw new InvalidOperationException("The list has not been found."));
		IReadOnlyList<string> names = await catalog.GetListNamesAsync(context.CancellationToken);

		using _ListEditor editor = new(catalog, (list.Parent as CatalogFolder), names, original, column, newColumn);
		return CatalogObjectDialog.Show(editor, context, (((column is not null) || newColumn) ? _PAGE_COLUMNS : 0));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a name that is not used yet.</summary>
	/// <param name="name">Name.</param>
	/// <param name="used">Names that are used.</param>
	/// <returns>Returns the name, followed by a number if it is used already.</returns>
	private static string _GetNewName(string name, IEnumerable<string> used)
	{
		HashSet<string> names = new(used, StringComparer.OrdinalIgnoreCase);

		string rval = name;
		for(int i = 2; names.Contains(rval); i++) { rval = (name + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Gets the text of a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column index.</param>
	/// <returns>Returns the trimmed text, empty if the cell is empty.</returns>
	private static string _GetText(DataGridViewRow row, int column)
	{
		return (Convert.ToString(row.Cells[column].Value, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
	}


	/// <summary>Gets a text, NULL if it is empty.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, NULL if it is empty.</returns>
	private static string? _NullIfEmpty(string text)
	{
		return ((text.Length == 0) ? null : text);
	}


	/// <summary>Gets the type keyword of a column, as the type list shows it.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the keyword, for example <c>TEXT</c> or <c>DATE</c>; for locked columns the type name of the driver.</returns>
	private static string _GetTypeKey(SharepointColumnDefinition column)
	{
		if(column.IsLocked) { return column.TypeText; }
		if(column.Type == SharepointColumnType.DATE_TIME) { return (column.IsDateOnly ? "DATE" : "DATE_TIME"); }
		return column.Type.ToString();
	}


	/// <summary>Gets the text of the choices / list cell of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the choices separated by semicolons, or the list and column of a lookup.</returns>
	private static string _GetValues(SharepointColumnDefinition column)
	{
		return column.Type switch
		{
			SharepointColumnType.CHOICE or SharepointColumnType.MULTI_CHOICE => string.Join("; ", column.Choices),
			SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP => ((column.LookupList ?? string.Empty) + (string.IsNullOrEmpty(column.LookupColumn) ? string.Empty : ("." + column.LookupColumn))),
			_ => string.Empty
		};
	}


	/// <summary>Gets if values of a type can have a default value.</summary>
	/// <param name="type">Type.</param>
	/// <returns>Returns TRUE for texts, numbers, dates, booleans and choices.</returns>
	private static bool _HasDefault(SharepointColumnType type)
	{
		return (type is SharepointColumnType.TEXT or SharepointColumnType.NOTE or SharepointColumnType.NUMBER or SharepointColumnType.CURRENCY or SharepointColumnType.DATE_TIME
					 or SharepointColumnType.BOOLEAN or SharepointColumnType.CHOICE or SharepointColumnType.MULTI_CHOICE);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the columns of the grid.</summary>
	private void _BuildGrid()
	{
		static DataGridViewTextBoxColumn text(string header, float weight) => new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
		static DataGridViewCheckBoxColumn check(string header, float weight) => new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };

		DataGridViewComboBoxColumn type = new() { HeaderText = "sharepoint:column.type".LookUp("Type"), FillWeight = 13F, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
												  FlatStyle = FlatStyle.Flat, SortMode = DataGridViewColumnSortMode.NotSortable };
		type.Items.AddRange(_Types);

		_Grid.Columns.Add(text("sharepoint:column.name".LookUp("Name"), 14F));
		_Grid.Columns.Add(text("sharepoint:column.displayname".LookUp("Display Name"), 14F));
		_Grid.Columns.Add(type);
		_Grid.Columns.Add(text("sharepoint:column.length".LookUp("Length"), 6F));
		_Grid.Columns.Add(text("sharepoint:column.values".LookUp("Choices / List"), 16F));
		_Grid.Columns.Add(check("sharepoint:column.required".LookUp("Required"), 7F));
		_Grid.Columns.Add(check("sharepoint:column.unique".LookUp("Unique"), 6F));
		_Grid.Columns.Add(check("sharepoint:column.indexed".LookUp("Indexed"), 6F));
		_Grid.Columns.Add(text("sharepoint:column.default".LookUp("Default"), 9F));
		_Grid.Columns.Add(text("sharepoint:column.description".LookUp("Description"), 14F));
	}


	/// <summary>Gets the definition of the existing column that a column describes.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the existing column, NULL for a new column.</returns>
	private SharepointColumnDefinition? _GetOriginal(SharepointColumnDefinition column)
	{
		return ((column.Id is null) ? null : _Original?.Columns.FirstOrDefault(m => m.Id == column.Id));
	}


	/// <summary>Shows the definition that the pages edit.</summary>
	private void _Fill()
	{
		_Filling = true;
		try
		{
			_TextName.Text = _Target.Name;
			_TextName.ReadOnly = (_Original is not null);
			_TextSite.Text = (_Catalog.Items.FirstOrDefault()?.Name ?? string.Empty);
			_TextDescription.Text = (_Target.Description ?? string.Empty);
			_TextDescription.ReadOnly = (_Original is not null);
			_LabelGeneral.Text = ((_Original is null) ? string.Empty
													  : "sharepoint:list.generalhint".LookUp("Lists cannot be renamed, and the description of an existing list cannot be changed with SQL."));

			_Grid.Rows.Clear();
			foreach(SharepointColumnDefinition i in _Target.Columns) { _AddRow(i); }
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a row for a column to the grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddRow(SharepointColumnDefinition column)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			DataGridViewComboBoxColumn types = (DataGridViewComboBoxColumn) _Grid.Columns[_COL_TYPE];
			string type = _GetTypeKey(column);
			if(!types.Items.Contains(type)) { types.Items.Add(type); }

			int n = _Grid.Rows.Add(column.Name, (column.DisplayName ?? string.Empty), type, (column.MaxLength?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
								   _GetValues(column), column.IsRequired, column.IsUnique, (column.IsIndexed || column.IsUnique), (column.Default ?? string.Empty),
								   (column.Description ?? string.Empty));
			DataGridViewRow rval = _Grid.Rows[n];
			rval.Tag = column;
			_UpdateRow(rval);

			return rval;
		}
		finally { _Filling = filling; }
	}


	/// <summary>Sets which cells of a row can be edited.</summary>
	/// <param name="row">Row.</param>
	private void _UpdateRow(DataGridViewRow row)
	{
		SharepointColumnDefinition column = (SharepointColumnDefinition) row.Tag!;
		bool existing = (_GetOriginal(column) is not null);

		if(column.IsLocked)
		{
			row.ReadOnly = true;
			row.DefaultCellStyle.ForeColor = SystemColors.GrayText;
			return;
		}

		row.Cells[_COL_NAME].ReadOnly = (existing || column.IsTitle);
		row.Cells[_COL_TYPE].ReadOnly = (existing || column.IsTitle);
		row.Cells[_COL_LENGTH].ReadOnly = (existing || (column.Type != SharepointColumnType.TEXT));
		row.Cells[_COL_VALUES].ReadOnly = !((column.Type is SharepointColumnType.CHOICE or SharepointColumnType.MULTI_CHOICE) ||
											((!existing) && (column.Type is SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP)));
		row.Cells[_COL_DEFAULT].ReadOnly = (!_HasDefault(column.Type));
		row.Cells[_COL_INDEXED].ReadOnly = column.IsUnique;

		foreach(DataGridViewCell i in row.Cells) { i.Style.ForeColor = (i.ReadOnly ? SystemColors.GrayText : Color.Empty); }
	}


	/// <summary>Adds a column to the definition and the grid.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddColumn(SharepointColumnDefinition column)
	{
		_Target.Columns.Add(column);
		DataGridViewRow rval = _AddRow(column);
		_OnInputChanged();

		return rval;
	}


	/// <summary>Removes a column.</summary>
	/// <param name="row">Row of the column.</param>
	private void _RemoveColumn(DataGridViewRow? row)
	{
		if((row is null) || ((SharepointColumnDefinition) row.Tag!).IsTitle) { return; }

		_Grid.EndEdit();
		_Target.Columns.Remove((SharepointColumnDefinition) row.Tag!);
		_Grid.Rows.Remove(row);
		_OnInputChanged();
	}


	/// <summary>Gets a name for a new column that the list does not have.</summary>
	/// <returns>Returns "Column1", "Column2" and so on.</returns>
	private string _GetNewColumnName()
	{
		string rval = "Column1";
		for(int i = 2; _Target.Columns.Any(m => m.Name.Equals(rval, StringComparison.OrdinalIgnoreCase)); i++) { rval = ("Column" + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Sets the choices or the lookup of a column from the text of its cell.</summary>
	/// <param name="column">Column.</param>
	/// <param name="text">Text.</param>
	private void _SetValues(SharepointColumnDefinition column, string text)
	{
		if(column.Type is SharepointColumnType.CHOICE or SharepointColumnType.MULTI_CHOICE)
		{
			column.Choices.Clear();
			column.Choices.AddRange(text.Split(';').Select(m => m.Trim()).Where(m => m.Length > 0));
		}
		else if(column.Type is SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP)
		{
			int n = text.LastIndexOf('.');
			if(_ListNames.Contains(text, StringComparer.OrdinalIgnoreCase) || (n <= 0))
			{
				column.LookupList = _NullIfEmpty(text);
				column.LookupColumn = null;
			}
			else
			{
				column.LookupList = _NullIfEmpty(text[..n].Trim());
				column.LookupColumn = _NullIfEmpty(text[(n + 1)..].Trim());
			}
		}
	}


	/// <summary>Sets the type of a new column.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column.</param>
	/// <param name="key">Type keyword.</param>
	private void _SetType(DataGridViewRow row, SharepointColumnDefinition column, string key)
	{
		if(key.Equals("DATE", StringComparison.OrdinalIgnoreCase))
		{
			column.Type = SharepointColumnType.DATE_TIME;
			column.IsDateOnly = true;
		}
		else if(Enum.TryParse(key, true, out SharepointColumnType type))
		{
			column.Type = type;
			column.IsDateOnly = false;
		}

		if(column.Type != SharepointColumnType.TEXT) { column.MaxLength = null; }
		if(!_HasDefault(column.Type)) { column.Default = null; }
		_SetValues(column, _GetText(row, _COL_VALUES));

		bool filling = _Filling;
		_Filling = true;
		try
		{
			row.Cells[_COL_LENGTH].Value = (column.MaxLength?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
			row.Cells[_COL_DEFAULT].Value = (column.Default ?? string.Empty);
		}
		finally { _Filling = filling; }
		_UpdateRow(row);
	}


	/// <summary>Reads the list from SharePoint.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the list has not been found or could not be read.</returns>
	private async Task<SharepointListDefinition?> _ReloadAsync(CancellationToken cancellationToken)
	{
		try { return await _Catalog.GetListDefinitionAsync(_Target.Name.Trim(), cancellationToken); }
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "SharePoint list editor: reading " + _Target.Name.Trim());
			return null;
		}
	}


	/// <summary>Enables or disables the buttons.</summary>
	private void _UpdateButtons()
	{
		_ButtonRemove.Enabled = ((_Grid.CurrentRow?.Tag is SharepointColumnDefinition c) && (!c.IsTitle));
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		_UpdateButtons();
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


	/// <summary>Gets the description field, for tests.</summary>
	internal TextBox _DescriptionBox
	{
		get { return _TextDescription; }
	}


	/// <summary>Gets the grid, for tests.</summary>
	internal DataGridView _ColumnsGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the row that is selected when the grid is shown first, for tests.</summary>
	internal DataGridViewRow? _SelectedRow
	{
		get { return _PendingRow; }
	}


	/// <summary>Gets the definition that the pages edit, for tests.</summary>
	internal SharepointListDefinition _Definition
	{
		get { return _Target; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a column as "Add Column" does, for tests.</summary>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddColumnForTest()
	{
		return _AddColumn(new SharepointColumnDefinition(_GetNewColumnName(), SharepointColumnType.TEXT));
	}


	/// <summary>Removes a column as "Remove" does, for tests.</summary>
	/// <param name="index">Row index.</param>
	internal void _RemoveColumnForTest(int index)
	{
		_RemoveColumn(_Grid.Rows[index]);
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
		get
		{
			if(_IsStale) { return "sharepoint:list.error.stale".LookUp("The list could not be read again; close the window and open it again."); }
			if((_Original is null) && _ListNames.Contains(_Target.Name.Trim(), StringComparer.OrdinalIgnoreCase))
			{
				return "sharepoint:list.error.exists".LookUp("A list $NAME exists already.", ("NAME", _Target.Name.Trim()));
			}
			return _Target.GetError(_Original);
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _Target.GetStatements(_Original);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed one by one, SharePoint has no transactions. The list is read again afterwards, also
	///          when a statement fails: the definition then describes the changes that are left.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		_Reloaded = null;
		try
		{
			await _Catalog.ExecuteScriptAsync(statements, cancellationToken);
		}
		catch(Exception)
		{
			_Folder?.Invalidate();
			if(await _ReloadAsync(cancellationToken) is SharepointListDefinition list)
			{
				_Original = list;
				_Target.Rebase(list);
				_Fill();
			}
			throw;
		}
		_Reloaded = await _ReloadAsync(cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>If the list could not be read again, the editor cannot write further changes; it says so in <see cref="Error"/>.</remarks>
	public void Applied()
	{
		if(_Reloaded is null)
		{
			_IsStale = true;
			_Original = _Target.Clone();
		}
		else { _Original = _Reloaded; }

		_Reloaded = null;
		_Target = _Original.Clone();
		_PendingRow = null;
		_PendingEdit = false;

		_Fill();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.Table, _Target.Name);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the TextChanged event of the name field.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextName_TextChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.Name = _TextName.Text.Trim();
		_OnInputChanged();
	}


	/// <summary>Handles the TextChanged event of the description field.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextDescription_TextChanged(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.Description = _NullIfEmpty(_TextDescription.Text.Trim());
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _Grid.Rows[e.RowIndex];
		SharepointColumnDefinition column = (SharepointColumnDefinition) row.Tag!;
		string text = _GetText(row, e.ColumnIndex);

		switch(e.ColumnIndex)
		{
			case _COL_NAME: column.Name = text; break;
			case _COL_DISPLAY: column.DisplayName = _NullIfEmpty(text); break;
			case _COL_TYPE: _SetType(row, column, text); break;
			case _COL_LENGTH:
				column.MaxLength = (int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out int n) ? n : (text.Length == 0) ? null : 0);
				break;
			case _COL_VALUES: _SetValues(column, text); break;
			case _COL_REQUIRED: column.IsRequired = (row.Cells[_COL_REQUIRED].Value is true); break;
			case _COL_UNIQUE:
				column.IsUnique = (row.Cells[_COL_UNIQUE].Value is true);
				if(column.IsUnique)
				{
					column.IsIndexed = true;
					_Filling = true;
					try { row.Cells[_COL_INDEXED].Value = true; }
					finally { _Filling = false; }
				}
				_UpdateRow(row);
				break;
			case _COL_INDEXED: column.IsIndexed = (row.Cells[_COL_INDEXED].Value is true); break;
			case _COL_DEFAULT: column.Default = _NullIfEmpty(text); break;
			case _COL_DESCRIPTION: column.Description = _NullIfEmpty(text); break;
		}
		_OnInputChanged();
	}


	/// <summary>Handles the CurrentCellDirtyStateChanged event of the grid: check box and combo box cells are committed at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if(_Grid.IsCurrentCellDirty && (_Grid.CurrentCell is DataGridViewComboBoxCell or DataGridViewCheckBoxCell))
		{
			_Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
		}
	}


	/// <summary>Handles the EditingControlShowing event of the grid: the lists of lookups are completed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
	{
		if(e.Control is not TextBox box) { return; }

		bool lookup = ((_Grid.CurrentCell?.ColumnIndex == _COL_VALUES) && (_Grid.CurrentRow?.Tag is SharepointColumnDefinition c) &&
					   (c.Type is SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP));
		if(!lookup)
		{
			box.AutoCompleteMode = AutoCompleteMode.None;
			return;
		}

		AutoCompleteStringCollection source = [];
		source.AddRange(_ListNames);
		box.AutoCompleteCustomSource = source;
		box.AutoCompleteSource = AutoCompleteSource.CustomSource;
		box.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
	}


	/// <summary>Handles the VisibleChanged event of the grid: the column of the command is selected when the grid is shown first.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_VisibleChanged(object? sender, EventArgs e)
	{
		if((!_Grid.Visible) || (_PendingRow is null) || (_PendingRow.Index < 0)) { return; }

		DataGridViewRow row = _PendingRow;
		bool edit = _PendingEdit;
		_PendingRow = null;
		_PendingEdit = false;
		_Grid.BeginInvoke(() =>
		{
			_Grid.ClearSelection();
			row.Selected = true;
			_Grid.CurrentCell = row.Cells[_COL_NAME];
			if(edit)
			{
				_Grid.Focus();
				_Grid.BeginEdit(true);
			}
		});
	}


	/// <summary>Handles the Click event of the "Add Column" button: a column is added and its name is edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		DataGridViewRow row = _AddColumn(new SharepointColumnDefinition(_GetNewColumnName(), SharepointColumnType.TEXT));
		_Grid.ClearSelection();
		row.Selected = true;
		_Grid.CurrentCell = row.Cells[_COL_NAME];
		_Grid.Focus();
		_Grid.BeginEdit(true);
	}
}
