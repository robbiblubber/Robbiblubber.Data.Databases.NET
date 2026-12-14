namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides methods for the object editors of the MySQL family.</summary>
[SupportedOSPlatform("windows")]
internal static class _MySqlBaseEditors
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an item is a table that the editors can change: a table outside the system databases.</summary>
	/// <param name="item">Item, NULL for none.</param>
	/// <returns>Returns TRUE for user tables; views and sequences are no tables.</returns>
	internal static bool _IsUserTable(ICatalogItem? item)
	{
		return ((item is MySqlBaseTableItem table) && (table.Kind == CatalogKind.Table) && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if an item is a database of users.</summary>
	/// <param name="item">Item, NULL for none.</param>
	/// <returns>Returns TRUE for databases that are no system databases.</returns>
	internal static bool _IsUserDatabase(ICatalogItem? item)
	{
		return ((item is MySqlBaseDatabaseItem database) && (!database.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets the table of an item: the table itself, the table of one of its folders, or the table of a column or constraint.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <returns>Returns the table if it is a user table, otherwise NULL.</returns>
	internal static MySqlBaseTableItem? _GetTable(ICatalogItem item, CatalogKind contentKind)
	{
		ICatalogItem? rval = item switch
		{
			MySqlBaseTableItem t => t,
			CatalogFolder f when (f.ContentKind == contentKind) => f.Parent,
			MySqlBaseColumnItem c when (contentKind == CatalogKind.Column) => c.Table,
			MySqlBaseConstraintItem c when (contentKind == CatalogKind.Constraint) => c.Table,
			_ => null
		};
		return (_IsUserTable(rval) ? (MySqlBaseTableItem) rval! : null);
	}


	/// <summary>Gets the table that owns an index.</summary>
	/// <param name="item">Index.</param>
	/// <returns>Returns the table, NULL if the item is not in a folder of a table.</returns>
	internal static MySqlBaseTableItem? _GetOwner(ICatalogItem item)
	{
		return ((item.Parent as CatalogFolder)?.Parent as MySqlBaseTableItem);
	}


	/// <summary>Gets the folder of an item that holds items of a kind.</summary>
	/// <param name="item">Item, such as a table or a database.</param>
	/// <param name="contentKind">Content kind of the folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the folder, NULL if there is none.</returns>
	internal static async Task<CatalogFolder?> _GetFolderAsync(ICatalogItem item, CatalogKind contentKind, CancellationToken cancellationToken)
	{
		return (await item.GetChildrenAsync(cancellationToken)).OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == contentKind);
	}


	/// <summary>Disables an editable combo box and shows a value in it.</summary>
	/// <param name="box">Combo box.</param>
	/// <param name="value">Value, NULL for none.</param>
	/// <remarks>The box becomes a drop-down list with the value as its only item: disabled editable combo boxes keep a light
	///          background in the dark theme and show their text selected.</remarks>
	internal static void _Lock(ComboBox box, string? value)
	{
		box.DropDownStyle = ComboBoxStyle.DropDownList;
		box.Items.Clear();
		box.Items.Add(value ?? string.Empty);
		box.SelectedIndex = 0;
		box.Enabled = false;
	}


	/// <summary>Gets the names of the items of a folder.</summary>
	/// <param name="folder">Folder, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names.</returns>
	internal static async Task<IReadOnlyList<string>> _GetNamesAsync(CatalogFolder? folder, CancellationToken cancellationToken)
	{
		return ((folder is null) ? [] : (await folder.GetChildrenAsync(cancellationToken)).Select(m => m.Name).ToList());
	}


	/// <summary>Splits a list of names separated by commas; backticks around a name are removed.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the names, unquoted.</returns>
	internal static List<string> _SplitNames(string text)
	{
		List<string> rval = [];
		foreach(string i in text.Split(',').Select(m => m.Trim()).Where(m => m.Length > 0))
		{
			rval.Add(((i.Length >= 2) && (i[0] == '`') && (i[^1] == '`')) ? i[1..^1].Replace("``", "`") : i);
		}
		return rval;
	}


	/// <summary>Joins names with commas.</summary>
	/// <param name="names">Names, unquoted.</param>
	/// <returns>Returns the list; names with commas or spaces at the ends are quoted with backticks.</returns>
	internal static string _JoinNames(IEnumerable<string> names)
	{
		return string.Join(", ", names.Select(m => ((m.Contains(',') || (m.Trim() != m) || m.StartsWith('`')) ? ("`" + m.Replace("`", "``") + "`") : m)));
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
	/// <returns>Returns the button.</returns>
	internal static Button _CreateButton()
	{
		return new() { AutoSize = true, MinimumSize = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };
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


	/// <summary>Creates a column for names or expressions with auto completion.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="context">Context of the command, NULL for none; without it the cells have no auto completion.</param>
	/// <param name="prefix">Function that gives the part of the statement before the cell of a row
	///                      (<see cref="SqlCompletionPrefix"/>), NULL for none.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewSqlColumn _SqlColumn(string header, float weight, CatalogCommandContext? context, Func<DataGridViewRow, string?>? prefix)
	{
		return new() { HeaderText = header, FillWeight = weight, ConfigureEditor = ((context is null) ? null : m => context.Configure(m)), CompletionPrefix = prefix };
	}


	/// <summary>Sets up a field for names or expressions with auto completion.</summary>
	/// <param name="field">Field.</param>
	/// <param name="context">Context of the command, NULL for none; without it the field has no auto completion.</param>
	/// <param name="prefix">Function that gives the part of the statement before the field (<see cref="SqlCompletionPrefix"/>),
	///                      NULL for none.</param>
	internal static void _Configure(SqlEditor field, CatalogCommandContext? context, Func<string?>? prefix)
	{
		if(field is SqlTextField f) { f.Configure(context); }
		else { context?.Configure(field); }
		field.CompletionPrefixProvider = prefix;
	}


	/// <summary>Creates a check box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewCheckBoxColumn _CheckColumn(string header, float weight)
	{
		return new() { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
	}


	/// <summary>Creates a combo box column.</summary>
	/// <param name="header">Header.</param>
	/// <param name="weight">Fill weight.</param>
	/// <param name="items">Items.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewComboBoxColumn _ComboColumn(string header, float weight, string[] items)
	{
		DataGridViewComboBoxColumn rval = new() { HeaderText = header, FillWeight = weight, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox, FlatStyle = FlatStyle.Flat,
												  SortMode = DataGridViewColumnSortMode.NotSortable };
		rval.Items.AddRange(items);

		return rval;
	}


	/// <summary>Gets the item of a combo box column for a value; a value that is not there is added.</summary>
	/// <param name="column">Column.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the item.</returns>
	internal static string _GetItem(DataGridViewColumn column, string value)
	{
		DataGridViewComboBoxColumn combo = (DataGridViewComboBoxColumn) column;

		string? rval = combo.Items.Cast<string>().FirstOrDefault(m => string.Equals(m, value, StringComparison.OrdinalIgnoreCase));
		if(rval is null) { combo.Items.Add(rval = value); }

		return rval;
	}


	/// <summary>Gets the text of a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column index.</param>
	/// <returns>Returns the trimmed text, empty if the cell is empty.</returns>
	internal static string _GetText(DataGridViewRow row, int column)
	{
		return (Convert.ToString(row.Cells[column].Value, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
	}


	/// <summary>Gets a text, NULL if it is empty.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, NULL if it is empty.</returns>
	internal static string? _NullIfEmpty(string text)
	{
		return ((text.Length == 0) ? null : text);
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
}
