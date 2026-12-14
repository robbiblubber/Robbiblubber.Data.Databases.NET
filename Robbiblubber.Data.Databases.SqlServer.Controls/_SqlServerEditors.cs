namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides methods for the SQL Server object editors.</summary>
/// <remarks>SQL Server keeps names as they are written; the editors show and take them without brackets.</remarks>
[SupportedOSPlatform("windows")]
internal static class _SqlServerEditors
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database name that the definitions take for a database.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <returns>Returns the name, NULL for the database of the connection.</returns>
	internal static string? _Database(SqlServerDatabaseItem? database)
	{
		return (((database is null) || database.IsHome) ? null : database.Name);
	}


	/// <summary>Gets the schema of an item: the schema itself, or the schema of one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <returns>Returns the schema if it is a schema of a user in a database that can be accessed, otherwise NULL.</returns>
	internal static SqlServerSchemaItem? _GetSchema(ICatalogItem item, CatalogKind contentKind)
	{
		ICatalogItem? rval = item switch
		{
			SqlServerSchemaItem s => s,
			CatalogFolder f when (f.ContentKind == contentKind) => f.Parent,
			_ => null
		};
		return (_EditorCommand._IsUserSchema(rval) ? (SqlServerSchemaItem) rval! : null);
	}


	/// <summary>Gets the schema that holds an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the schema, NULL if the item is not in a schema.</returns>
	internal static SqlServerSchemaItem? _GetOwnerSchema(ICatalogItem? item)
	{
		for(ICatalogItem? i = item?.Parent; i is not null; i = i.Parent)
		{
			if(i is SqlServerSchemaItem rval) { return rval; }
		}
		return null;
	}


	/// <summary>Gets if an item is a system object: it has the flag <see cref="CatalogItemFlag.SYSTEM"/>, and not only because
	///          it is in a system database such as <c>master</c> or <c>tempdb</c>.</summary>
	/// <param name="item">Item.</param>
	/// <param name="schema">Schema of the item.</param>
	/// <returns>Returns TRUE if the item is a system object, otherwise returns FALSE.</returns>
	/// <remarks>In a system database every item has the flag; there the definitions tell the objects of SQL Server apart and
	///          show them read-only.</remarks>
	internal static bool _IsSystem(ICatalogItem item, SqlServerSchemaItem schema)
	{
		return (item.Flags.HasFlag(CatalogItemFlag.SYSTEM) && (!schema.Database.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if an object is in a schema of a user.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind the item must have.</param>
	/// <param name="allowSystem">Determines if system objects count; the editor shows them read-only.</param>
	/// <returns>Returns TRUE if the item has the kind and is in a schema of a user, otherwise returns FALSE.</returns>
	internal static bool _IsUserObject(ICatalogItem item, CatalogKind kind, bool allowSystem = false)
	{
		if(item.Kind != kind) { return false; }

		SqlServerSchemaItem? schema = _GetOwnerSchema(item);
		return (_EditorCommand._IsUserSchema(schema) && (allowSystem || (!_IsSystem(item, schema!))));
	}


	/// <summary>Gets the table of an item: the table itself, or the table of one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <param name="kinds">Kinds of tables that count.</param>
	/// <returns>Returns the table if it is in a schema of a user and no system object, otherwise NULL.</returns>
	internal static SqlServerTableItem? _GetTable(ICatalogItem item, CatalogKind contentKind, params CatalogKind[] kinds)
	{
		SqlServerTableItem? rval = item switch
		{
			SqlServerTableItem t => t,
			CatalogFolder f when (f.ContentKind == contentKind) => (f.Parent as SqlServerTableItem),
			_ => null
		};
		return (((rval is not null) && kinds.Contains(rval.Kind) && _EditorCommand._IsUserSchema(rval.Schema) && (!_IsSystem(rval, rval.Schema))) ? rval : null);
	}


	/// <summary>Gets if the table editor can change a table: a table of a user that is no memory-optimized, external, graph,
	///          ledger or history table.</summary>
	/// <param name="table">Table, NULL for none.</param>
	/// <returns>Returns TRUE if the editor can change the table, otherwise returns FALSE.</returns>
	internal static bool _IsEditableTable(SqlServerTableItem? table)
	{
		return ((table is not null) && (table.Kind == CatalogKind.Table) && (!table.IsMemoryOptimized) && (!table.IsExternal) && (!table.IsNode) && (!table.IsEdge) &&
				(table.LedgerType == 0) && (table.TemporalType != 1));
	}


	/// <summary>Gets the table that holds an item, such as an index or a trigger.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the table, NULL if the item is not in a table.</returns>
	internal static SqlServerTableItem? _GetOwnerTable(ICatalogItem item)
	{
		for(ICatalogItem? i = item.Parent; i is not null; i = i.Parent)
		{
			if(i is SqlServerTableItem rval) { return rval; }
		}
		return null;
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
	/// <returns>Returns the name, or the name with "_2", "_3" and so on; names are compared without case, as in the default
	///          collations.</returns>
	internal static string _GetNewName(string name, IEnumerable<string> used)
	{
		HashSet<string> names = new(used, StringComparer.OrdinalIgnoreCase);
		string rval = name;
		for(int i = 2; names.Contains(rval); i++) { rval = (name + "_" + i.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Gets a text, NULL if it is empty.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, NULL if it is empty.</returns>
	internal static string? _NullIfEmpty(string text)
	{
		return ((text.Length == 0) ? null : text);
	}


	/// <summary>Creates a SQL editor for a query or a Transact-SQL body.</summary>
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

		return "sqlserver:editor.error.number".LookUp("$field is no whole number.", ("field", label.Replace("&", string.Empty).TrimEnd(':')));
	}


	/// <summary>Gets the folder that holds items of a kind: the item itself, one of its folders, or a folder in one of its folders,
	///          such as the users in the folder "Security" of a database.</summary>
	/// <param name="item">Item, such as a database or a server.</param>
	/// <param name="contentKind">Content kind of the folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the folder, NULL if there is none.</returns>
	internal static async Task<CatalogFolder?> _FindFolderAsync(ICatalogItem item, CatalogKind contentKind, CancellationToken cancellationToken)
	{
		if((item is CatalogFolder folder) && (folder.ContentKind == contentKind)) { return folder; }

		List<CatalogFolder> folders = (await item.GetChildrenAsync(cancellationToken)).OfType<CatalogFolder>().ToList();
		if(folders.FirstOrDefault(m => m.ContentKind == contentKind) is CatalogFolder rval) { return rval; }
		foreach(CatalogFolder i in folders.Where(m => m.ContentKind == CatalogKind.Folder))
		{
			if((await i.GetChildrenAsync(cancellationToken)).OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == contentKind) is CatalogFolder inner) { return inner; }
		}
		return null;
	}


	/// <summary>Gets the database of an item: the item itself or the database that holds it.</summary>
	/// <param name="item">Item, NULL for none.</param>
	/// <returns>Returns the database, NULL if the item is in no database.</returns>
	internal static SqlServerDatabaseItem? _GetOwnerDatabase(ICatalogItem? item)
	{
		for(ICatalogItem? i = item; i is not null; i = i.Parent)
		{
			if(i is SqlServerDatabaseItem rval) { return rval; }
		}
		return null;
	}


	/// <summary>Gets the server of an item: the item itself or the server that holds it.</summary>
	/// <param name="item">Item, NULL for none.</param>
	/// <returns>Returns the server, NULL if the item is in no server.</returns>
	internal static SqlServerServerItem? _GetOwnerServer(ICatalogItem? item)
	{
		for(ICatalogItem? i = item; i is not null; i = i.Parent)
		{
			if(i is SqlServerServerItem rval) { return rval; }
		}
		return null;
	}


	/// <summary>Creates a list with check boxes, such as the roles of a user.</summary>
	/// <param name="items">Items.</param>
	/// <returns>Returns the list.</returns>
	internal static CheckedListBox _CreateCheckedList(IEnumerable<string> items)
	{
		CheckedListBox rval = new() { CheckOnClick = true, IntegralHeight = false, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
		rval.Items.AddRange(items.Distinct().ToArray<object>());
		ListCommands.Attach(rval);
		return rval;
	}


	/// <summary>Checks the items of a list, and unchecks the others; checked items that are not in the list are added.</summary>
	/// <param name="list">List.</param>
	/// <param name="items">Items to check.</param>
	internal static void _SetChecked(CheckedListBox list, IEnumerable<string> items)
	{
		HashSet<string> set = new(items, StringComparer.OrdinalIgnoreCase);
		foreach(string i in set)
		{
			if(!list.Items.Cast<string>().Contains(i, StringComparer.OrdinalIgnoreCase)) { list.Items.Add(i); }
		}
		for(int i = 0; i < list.Items.Count; i++) { list.SetItemChecked(i, set.Contains((string) list.Items[i])); }
	}


	/// <summary>Gets the checked items of a list.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns the items, in the order of the list.</returns>
	internal static List<string> _GetChecked(CheckedListBox list)
	{
		return list.CheckedItems.Cast<string>().ToList();
	}


	/// <summary>Reports the changes of a list with check boxes, when the list has taken them.</summary>
	/// <param name="list">List.</param>
	/// <param name="changed">Action that is called after an item has been checked or unchecked.</param>
	internal static void _WatchList(CheckedListBox list, Action changed)
	{
		list.ItemCheck += (s, e) =>
		{
			if(list.IsHandleCreated) { list.BeginInvoke(changed); }
		};
	}
}
