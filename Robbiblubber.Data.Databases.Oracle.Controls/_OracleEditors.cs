namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides methods for the Oracle object editors.</summary>
[SupportedOSPlatform("windows")]
internal static class _OracleEditors
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of an item: the schema itself, or the schema of one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <param name="allowPublic">Determines if the schema of the public synonyms counts.</param>
	/// <returns>Returns the schema if it is a schema of a user, otherwise NULL.</returns>
	internal static OracleSchemaItem? _GetSchema(ICatalogItem item, CatalogKind contentKind, bool allowPublic = false)
	{
		ICatalogItem? rval = item switch
		{
			OracleSchemaItem s => s,
			CatalogFolder f when (f.ContentKind == contentKind) => f.Parent,
			_ => null
		};
		if(allowPublic && (rval is OracleSchemaItem { IsPublic: true } pub)) { return pub; }

		return (_EditorCommand._IsUserSchema(rval) ? (OracleSchemaItem) rval! : null);
	}


	/// <summary>Gets the schema that holds an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the schema, NULL if the item is not in a schema.</returns>
	internal static OracleSchemaItem? _GetOwnerSchema(ICatalogItem? item)
	{
		for(ICatalogItem? i = item?.Parent; i is not null; i = i.Parent)
		{
			if(i is OracleSchemaItem rval) { return rval; }
		}
		return null;
	}


	/// <summary>Gets if an object is in a schema of a user.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind the item must have.</param>
	/// <param name="allowPublic">Determines if the schema of the public synonyms counts.</param>
	/// <returns>Returns TRUE if the item has the kind and is in a schema of a user, otherwise returns FALSE.</returns>
	internal static bool _IsUserObject(ICatalogItem item, CatalogKind kind, bool allowPublic = false)
	{
		if((item.Kind != kind) || item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return false; }

		OracleSchemaItem? schema = _GetOwnerSchema(item);
		return ((allowPublic && (schema?.IsPublic == true)) || _EditorCommand._IsUserSchema(schema));
	}


	/// <summary>Gets the table of an item: the table itself, or the table of one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <param name="kinds">Kinds of tables that count.</param>
	/// <returns>Returns the table if it is in a schema of a user, otherwise NULL.</returns>
	internal static OracleTableItem? _GetTable(ICatalogItem item, CatalogKind contentKind, params CatalogKind[] kinds)
	{
		OracleTableItem? rval = item switch
		{
			OracleTableItem t => t,
			CatalogFolder f when (f.ContentKind == contentKind) => (f.Parent as OracleTableItem),
			_ => null
		};
		return (((rval is not null) && kinds.Contains(rval.Kind) && (!rval.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && _EditorCommand._IsUserSchema(rval.Schema)) ? rval : null);
	}


	/// <summary>Gets the folder of an item that holds items of a kind.</summary>
	/// <param name="item">Item, such as a table or a schema.</param>
	/// <param name="contentKind">Content kind of the folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the folder, NULL if there is none.</returns>
	internal static async Task<CatalogFolder?> _GetFolderAsync(ICatalogItem item, CatalogKind contentKind, CancellationToken cancellationToken)
	{
		if((item is CatalogFolder folder) && (folder.ContentKind == contentKind)) { return folder; }

		return (await item.GetChildrenAsync(cancellationToken)).OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == contentKind);
	}


	/// <summary>Gets the names of the items of a folder.</summary>
	/// <param name="folder">Folder, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names.</returns>
	internal static async Task<IReadOnlyList<string>> _GetNamesAsync(CatalogFolder? folder, CancellationToken cancellationToken)
	{
		return ((folder is null) ? [] : (await folder.GetChildrenAsync(cancellationToken)).Select(m => m.Name).ToList());
	}


	/// <summary>Gets a name that is not used yet.</summary>
	/// <param name="name">Name.</param>
	/// <param name="used">Names that are used.</param>
	/// <returns>Returns the name, or the name with "_2", "_3" and so on.</returns>
	internal static string _GetNewName(string name, IEnumerable<string> used)
	{
		HashSet<string> names = new(used, StringComparer.Ordinal);
		string rval = name;
		for(int i = 2; names.Contains(rval); i++) { rval = (name + "_" + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Gets a name as the data dictionary stores it: names without double quotes are upper case, double quotes are
	///          removed.</summary>
	/// <param name="text">Name as it is typed.</param>
	/// <returns>Returns the name.</returns>
	internal static string _GetStoredName(string text)
	{
		string rval = text.Trim();
		if((rval.Length >= 2) && (rval[0] == '"') && (rval[^1] == '"')) { return rval[1..^1]; }

		return rval.ToUpperInvariant();
	}


	/// <summary>Gets a name as it is typed: names that are not upper case or need quotes are written with double quotes.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <returns>Returns the name.</returns>
	internal static string _GetTypedName(string name)
	{
		return OracleLanguage.Instance.QuoteIdentifier(name);
	}


	/// <summary>Gets a text, NULL if it is empty.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, NULL if it is empty.</returns>
	internal static string? _NullIfEmpty(string text)
	{
		return ((text.Length == 0) ? null : text);
	}


	/// <summary>Creates a field for a comment.</summary>
	/// <returns>Returns the field.</returns>
	internal static TextBox _CreateComment()
	{
		return new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };
	}


	/// <summary>Creates a SQL editor for a query or a PL/SQL block.</summary>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <returns>Returns the editor.</returns>
	internal static SqlEditor _CreateSqlEditor(CatalogCommandContext? context)
	{
		SqlEditor rval = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };
		context?.Configure(rval);

		return rval;
	}


	/// <summary>Creates a single-line field for names or expressions with auto completion.</summary>
	/// <param name="context">Context of the command, NULL for none; without it the field has no auto completion.</param>
	/// <param name="prefix">Function that gives the part of the statement before the field, NULL for none.</param>
	/// <returns>Returns the field.</returns>
	internal static SqlTextField _CreateSqlField(CatalogCommandContext? context, Func<string?>? prefix = null)
	{
		SqlTextField rval = new();
		rval.Configure(context);
		rval.CompletionPrefixProvider = prefix;

		return rval;
	}


	/// <summary>Creates a grid column for names or expressions with auto completion.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="context">Context of the command, NULL for none; without it the cells have no auto completion.</param>
	/// <param name="prefix">Function that gives the part of the statement before the cell of a row, NULL for none.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewSqlColumn _SqlColumn(string header, float weight, CatalogCommandContext? context, Func<DataGridViewRow, string?>? prefix)
	{
		return new() { HeaderText = header, FillWeight = weight, ConfigureEditor = ((context is null) ? null : m => context.Configure(m)), CompletionPrefix = prefix };
	}


	/// <summary>Adds a hint below a field.</summary>
	/// <param name="page">Page.</param>
	/// <param name="text">Text.</param>
	internal static void _AddHint(CatalogEditorPage page, string text)
	{
		page.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(440, 0), Text = text });
	}


	/// <summary>Adds a footer with a text, for example why the object can only be viewed.</summary>
	/// <param name="page">Page.</param>
	/// <param name="text">Text, NULL for none; then nothing is added.</param>
	internal static void _AddFooter(CatalogEditorPage page, string? text)
	{
		if(text is not null) { page.AddFooter(new Label { AutoSize = true, MaximumSize = new Size(520, 0), Margin = new Padding(0, 12, 0, 4), Text = text }); }
	}


	/// <summary>Creates a grid.</summary>
	/// <returns>Returns the grid.</returns>
	internal static DataGridView _CreateGrid()
	{
		DataGridView rval = new() { AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
									SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
									EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill };
		ListCommands.Attach(rval);
		return rval;
	}


	/// <summary>Creates a button of a grid.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the button.</returns>
	internal static Button _CreateButton(string text)
	{
		return new() { Text = text, AutoSize = true, MinimumSize = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };
	}


	/// <summary>Creates a panel with a grid and its buttons on the right.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="buttons">Buttons.</param>
	/// <returns>Returns the panel.</returns>
	internal static TableLayoutPanel _CreateGridPanel(DataGridView grid, params Button[] buttons)
	{
		FlowLayoutPanel panel = new() { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
		panel.Controls.AddRange(buttons);

		TableLayoutPanel rval = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
		rval.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		rval.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		rval.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		rval.Controls.Add(grid, 0, 0);
		rval.Controls.Add(panel, 1, 0);
		ListCommands.Attach(grid, buttons);

		return rval;
	}


	/// <summary>Creates a text column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewTextBoxColumn _TextColumn(string header, float weight)
	{
		return new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Creates a combo box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="items">Items.</param>
	/// <returns>Returns the column; values that are not in the items are added when a row is filled
	///          (<see cref="_AddItem"/>).</returns>
	internal static DataGridViewComboBoxColumn _ComboColumn(string header, float weight, IEnumerable<string> items)
	{
		DataGridViewComboBoxColumn rval = new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable,
												  DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox, FlatStyle = FlatStyle.Flat };
		rval.Items.AddRange(items.Distinct().ToArray<object>());
		return rval;
	}


	/// <summary>Adds a value to the items of a combo box column if it is not there yet.</summary>
	/// <param name="column">Column.</param>
	/// <param name="value">Value.</param>
	internal static void _AddItem(DataGridViewComboBoxColumn column, string value)
	{
		if(!column.Items.Contains(value)) { column.Items.Add(value); }
	}


	/// <summary>Commits check box and combo box cells at once, so their changes are reported.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="changed">Action that is called when a value of the grid has changed or a row has been added or removed.</param>
	internal static void _WatchGrid(DataGridView grid, Action changed)
	{
		grid.CurrentCellDirtyStateChanged += (s, e) =>
		{
			if(grid.IsCurrentCellDirty && (grid.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell)) { grid.CommitEdit(DataGridViewDataErrorContexts.Commit); }
		};
		grid.CellValueChanged += (s, e) => changed();
		grid.RowsAdded += (s, e) => changed();
		grid.RowsRemoved += (s, e) => changed();
		grid.DataError += (s, e) => e.ThrowException = false;
	}


	/// <summary>Creates a check box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewCheckBoxColumn _CheckColumn(string header, float weight)
	{
		return new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Gets the text of a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column index.</param>
	/// <returns>Returns the trimmed text, empty if the cell is empty.</returns>
	internal static string _GetText(DataGridViewRow row, int column)
	{
		return (Convert.ToString(row.Cells[column].Value, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
	}


	/// <summary>Selects a row of a grid and starts editing a cell, if the grid is shown.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="row">Row.</param>
	/// <param name="column">Column index of the cell that is edited, -1 to select only.</param>
	internal static void _Edit(DataGridView grid, DataGridViewRow row, int column)
	{
		grid.ClearSelection();
		row.Selected = true;
		if(!(grid.IsHandleCreated && grid.Visible)) { return; }

		grid.CurrentCell = row.Cells[Math.Max(column, 0)];
		if((column < 0) || grid.ReadOnly) { return; }

		grid.Focus();
		grid.BeginEdit(true);
	}


	/// <summary>Moves the selected row of a grid up or down.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="offset">-1 to move it up, 1 to move it down.</param>
	/// <returns>Returns TRUE if the row has been moved, otherwise returns FALSE.</returns>
	internal static bool _Move(DataGridView grid, int offset)
	{
		if(grid.SelectedRows.Count == 0) { return false; }

		DataGridViewRow row = grid.SelectedRows[0];
		int n = (row.Index + offset);
		if((n < 0) || (n >= grid.Rows.Count)) { return false; }

		grid.EndEdit();
		grid.Rows.Remove(row);
		grid.Rows.Insert(n, row);
		_Edit(grid, row, -1);
		return true;
	}


	/// <summary>Splits a list of names separated by commas; names are stored as the data dictionary stores them.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the names.</returns>
	internal static List<string> _SplitNames(string text)
	{
		return text.Split(',').Select(m => m.Trim()).Where(m => m.Length > 0).Select(_GetStoredName).ToList();
	}


	/// <summary>Joins names with commas.</summary>
	/// <param name="names">Names as the data dictionary stores them.</param>
	/// <returns>Returns the list as it is typed.</returns>
	internal static string _JoinNames(IEnumerable<string> names)
	{
		return string.Join(", ", names.Select(_GetTypedName));
	}


	/// <summary>Gets the text of a number.</summary>
	/// <param name="value">Number, NULL for none.</param>
	/// <returns>Returns the text, empty for NULL.</returns>
	internal static string _Format(decimal? value)
	{
		return (value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
	}


	/// <summary>Reads a whole number.</summary>
	/// <param name="box">Field.</param>
	/// <param name="label">Label of the field for the error text.</param>
	/// <param name="value">Number, NULL if the field is empty.</param>
	/// <returns>Returns NULL if the number is valid, otherwise the error text.</returns>
	internal static string? _Parse(TextBox box, string label, out decimal? value)
	{
		string text = box.Text.Trim();
		value = null;
		if(text.Length == 0) { return null; }

		if(decimal.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out decimal n)) { value = n; return null; }

		return "oracle:editor.error.number".LookUp("$field is no whole number.", ("field", label.Replace("&", string.Empty).TrimEnd(':')));
	}
}
