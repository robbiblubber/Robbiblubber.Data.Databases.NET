namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides methods for the MongoDB object editors.</summary>
[SupportedOSPlatform("windows")]
internal static class _MongoDbEditors
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of an item: the database itself, or the database of a folder, collection or index.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the item belongs to none.</returns>
	internal static MongoDbDatabaseItem? _GetDatabase(ICatalogItem? item)
	{
		for(ICatalogItem? i = item; i is not null; i = i.Parent)
		{
			if(i is MongoDbDatabaseItem rval) { return rval; }
		}
		return null;
	}


	/// <summary>Gets the database of an item if objects can be created in it: a database other than <c>admin</c>,
	///          <c>config</c> and <c>local</c>, or one of its folders of a kind.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKinds">Content kinds of the folders.</param>
	/// <returns>Returns the database, NULL if objects cannot be created there.</returns>
	internal static MongoDbDatabaseItem? _GetUserDatabase(ICatalogItem item, params CatalogKind[] contentKinds)
	{
		MongoDbDatabaseItem? rval = item switch
		{
			MongoDbDatabaseItem d => d,
			CatalogFolder f when (contentKinds.Contains(f.ContentKind) && (f.Parent is MongoDbDatabaseItem d)) => d,
			_ => null
		};
		return (((rval is null) || rval.Flags.HasFlag(CatalogItemFlag.SYSTEM)) ? null : rval);
	}


	/// <summary>Gets the collection of an item: the collection itself or the collection of its folder "Indexes".</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the collection, NULL if it is none or a view.</returns>
	internal static MongoDbCollectionItem? _GetCollection(ICatalogItem item)
	{
		MongoDbCollectionItem? rval = item switch
		{
			MongoDbCollectionItem c => c,
			CatalogFolder { ContentKind: var k, Parent: MongoDbCollectionItem c } when (k == CatalogKind.Index) => c,
			_ => null
		};
		return (((rval is null) || rval.IsView) ? null : rval);
	}


	/// <summary>Determines if an item is a user object: not in a system database and not a system collection.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for user objects, otherwise returns FALSE.</returns>
	internal static bool _IsUserObject(ICatalogItem item)
	{
		for(ICatalogItem? i = item; i is not null; i = i.Parent)
		{
			if(i.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return false; }
		}
		return true;
	}


	/// <summary>Gets the folder of an item that holds items of a kind.</summary>
	/// <param name="item">Item, such as a database or a collection.</param>
	/// <param name="contentKind">Content kind of the folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the folder, NULL if there is none.</returns>
	internal static async Task<CatalogFolder?> _GetFolderAsync(ICatalogItem item, CatalogKind contentKind, CancellationToken cancellationToken)
	{
		if((item is CatalogFolder folder) && (folder.ContentKind == contentKind)) { return folder; }
		if(item is CatalogFolder other) { item = (other.Parent ?? item); }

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


	/// <summary>Gets a text, NULL if it is empty.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the trimmed text, NULL if it is empty.</returns>
	internal static string? _NullIfEmpty(string text)
	{
		string t = text.Trim();
		return ((t.Length == 0) ? null : t);
	}


	/// <summary>Creates an editor for documents and pipelines in the shell syntax.</summary>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <returns>Returns the editor.</returns>
	internal static SqlEditor _CreateShellEditor(CatalogCommandContext? context)
	{
		SqlEditor rval = new() { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle };
		context?.Configure(rval);

		return rval;
	}


	/// <summary>Creates a combo box for a choice.</summary>
	/// <param name="items">Items.</param>
	/// <param name="editable">Determines if other texts can be entered.</param>
	/// <returns>Returns the combo box.</returns>
	internal static ComboBox _CreateCombo(IEnumerable<string> items, bool editable = false)
	{
		ComboBox rval = new() { DropDownStyle = (editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList), Width = 240 };
		rval.Items.AddRange(items.ToArray<object>());
		return rval;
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


	/// <summary>Creates a combo box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="items">Items.</param>
	/// <returns>Returns the column.</returns>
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
		if((value.Length > 0) && (!column.Items.Contains(value))) { column.Items.Add(value); }
	}


	/// <summary>Lets the cells of a combo box column take texts that are not among its items.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="column">Index of the column.</param>
	internal static void _AllowOtherValues(DataGridView grid, int column)
	{
		grid.EditingControlShowing += (s, e) =>
		{
			if((grid.CurrentCell?.ColumnIndex == column) && (e.Control is ComboBox c)) { c.DropDownStyle = ComboBoxStyle.DropDown; }
		};
		grid.CellValidating += (s, e) =>
		{
			if((e.ColumnIndex != column) || (grid.EditingControl is not ComboBox c)) { return; }

			string text = c.Text.Trim();
			DataGridViewComboBoxColumn col = (DataGridViewComboBoxColumn) grid.Columns[column];
			_AddItem(col, text);
			grid.Rows[e.RowIndex].Cells[column].Value = text;
		};
	}


	/// <summary>Commits check box and combo box cells at once, so their changes are reported.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="changed">Action that is called when a value of the grid has changed or a row has been added or removed.</param>
	internal static void _WatchGrid(DataGridView grid, Action changed)
	{
		grid.CurrentCellDirtyStateChanged += (s, e) =>
		{
			if(grid.IsCurrentCellDirty && (grid.CurrentCell is DataGridViewCheckBoxCell)) { grid.CommitEdit(DataGridViewDataErrorContexts.Commit); }
		};
		grid.CellValueChanged += (s, e) => changed();
		grid.RowsAdded += (s, e) => changed();
		grid.RowsRemoved += (s, e) => changed();
		grid.DataError += (s, e) => e.ThrowException = false;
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
	internal static string _Format(long? value)
	{
		return (value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
	}


	/// <summary>Reads a whole number.</summary>
	/// <param name="box">Field.</param>
	/// <param name="label">Label of the field for the error text.</param>
	/// <param name="value">Number, NULL if the field is empty.</param>
	/// <returns>Returns NULL if the number is valid, otherwise the error text.</returns>
	internal static string? _Parse(TextBox box, string label, out long? value)
	{
		string text = box.Text.Trim();
		value = null;
		if(text.Length == 0) { return null; }

		if(long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n))
		{
			value = n;
			return null;
		}
		return "mongodb:editor.error.number".LookUp("$field is no whole number.", ("field", label.Replace("&", string.Empty).TrimEnd(':')));
	}


	/// <summary>Creates a list with check boxes, such as the roles of a user.</summary>
	/// <param name="items">Items.</param>
	/// <returns>Returns the list.</returns>
	internal static CheckedListBox _CreateCheckedList(IEnumerable<string> items)
	{
		CheckedListBox rval = new() { CheckOnClick = true, IntegralHeight = false, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
		rval.Items.AddRange(items.Distinct(StringComparer.Ordinal).ToArray<object>());
		ListCommands.Attach(rval);
		return rval;
	}


	/// <summary>Checks the items of a list, and unchecks the others; checked items that are not in the list are added.</summary>
	/// <param name="list">List.</param>
	/// <param name="items">Items to check.</param>
	internal static void _SetChecked(CheckedListBox list, IEnumerable<string> items)
	{
		HashSet<string> set = new(items, StringComparer.Ordinal);
		foreach(string i in set)
		{
			if(!list.Items.Cast<string>().Contains(i, StringComparer.Ordinal)) { list.Items.Add(i); }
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


	/// <summary>Creates a column of text.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewTextBoxColumn _TextColumn(string header, float weight)
	{
		return new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Creates a column of check boxes.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewCheckBoxColumn _CheckColumn(string header, float weight)
	{
		return new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Creates a text box for a password.</summary>
	/// <returns>Returns the text box.</returns>
	internal static TextBox _CreatePasswordBox()
	{
		return new() { UseSystemPasswordChar = true, Width = 240 };
	}


	/// <summary>Gets the database of an item for users and roles: the database, or its folder of users or roles.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKinds">Content kinds of the folders.</param>
	/// <returns>Returns the database, NULL for other items and for <c>local</c>; <c>$external</c> only for its folder of users or
	///          if <see cref="CatalogKind.User"/> is one of the content kinds.</returns>
	internal static MongoDbDatabaseItem? _GetSecurityDatabase(ICatalogItem item, params CatalogKind[] contentKinds)
	{
		MongoDbDatabaseItem? rval = item switch
		{
			MongoDbDatabaseItem d => d,
			CatalogFolder f when (contentKinds.Contains(f.ContentKind) && (f.Parent is MongoDbDatabaseItem d)) => d,
			_ => null
		};
		if((rval?.Name == "local") || ((rval?.IsExternal == true) && (!contentKinds.Contains(CatalogKind.User)))) { return null; }
		return rval;
	}
}
