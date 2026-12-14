namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides methods for the PostgreSQL object editors.</summary>
[SupportedOSPlatform("windows")]
internal static class _PostgreSqlEditors
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a table can be shown in the table editor.</summary>
	/// <param name="table">Table, NULL for none.</param>
	/// <returns>Returns TRUE for tables, partitioned tables and foreign tables outside the system schemas.</returns>
	internal static bool _IsTable(PostgreSqlTableItem? table)
	{
		return ((table is not null) && (table.RelationKind is "r" or "p" or "f") && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if a table can be changed with the table editor, as far as the catalog item shows.</summary>
	/// <param name="table">Table, NULL for none.</param>
	/// <returns>Returns TRUE for tables and partitioned tables outside the system schemas; tables with inherited columns are found to
	///          be read-only only when the editor reads the table.</returns>
	internal static bool _IsEditableTable(PostgreSqlTableItem? table)
	{
		return (_IsTable(table) && (table!.RelationKind is "r" or "p"));
	}


	/// <summary>Gets if a schema is a user schema.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE if the item is a schema that is no system schema.</returns>
	internal static bool _IsUserSchema(ICatalogItem? item)
	{
		return ((item is PostgreSqlSchemaItem schema) && (!schema.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets the table of an item: the table itself, the table of one of its folders, or the table of a column or constraint.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <returns>Returns the table, NULL if there is none.</returns>
	internal static PostgreSqlTableItem? _GetTable(ICatalogItem item, CatalogKind contentKind)
	{
		return item switch
		{
			PostgreSqlTableItem t => t,
			CatalogFolder f when (f.ContentKind == contentKind) => (f.Parent as PostgreSqlTableItem),
			PostgreSqlColumnItem c when (contentKind == CatalogKind.Column) => c.Table,
			PostgreSqlConstraintItem c when (contentKind == CatalogKind.Constraint) => c.Table,
			_ => null
		};
	}


	/// <summary>Gets the table, view or materialized view that owns an index or trigger.</summary>
	/// <param name="item">Index or trigger.</param>
	/// <returns>Returns the owner, NULL if the item is not in a folder of a table.</returns>
	internal static PostgreSqlTableItem? _GetOwner(ICatalogItem item)
	{
		return ((item.Parent as CatalogFolder)?.Parent as PostgreSqlTableItem);
	}


	/// <summary>Gets the folder of an item that holds items of a kind.</summary>
	/// <param name="item">Item, such as a table or a schema.</param>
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


	/// <summary>Gets a folder of the server: "Databases", "Users", "Roles" or "Tablespaces", at the root of the catalog.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="contentKind">Content kind of the folder.</param>
	/// <returns>Returns the folder, NULL if there is none.</returns>
	internal static CatalogFolder? _GetServerFolder(ICatalog catalog, CatalogKind contentKind)
	{
		return catalog.Items.OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == contentKind);
	}


	/// <summary>Gets the database of the connection for an item of the server: a folder of the server at the root of the catalog or
	///          an item in it.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folder of the server.</param>
	/// <returns>Returns the database of the connection, NULL if the item is none of these.</returns>
	/// <remarks>The database of the connection itself does not count: databases, roles and tablespaces belong to the server, not
	///          to it.</remarks>
	internal static PostgreSqlDatabaseItem? _GetServerDatabase(ICatalogItem item, CatalogKind contentKind)
	{
		bool match = item switch
		{
			PostgreSqlDatabaseItem => false,
			CatalogFolder f => ((f.ContentKind == contentKind) && (f.Parent is null)),
			_ => ((item.Parent is CatalogFolder g) && (g.ContentKind == contentKind) && (g.Parent is null))
		};
		return (match ? item.Catalog.Items.OfType<PostgreSqlDatabaseItem>().FirstOrDefault() : null);
	}


	/// <summary>Gets the schema of an item: the schema itself, or the schema of one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <returns>Returns the schema if it is a user schema, otherwise NULL.</returns>
	internal static PostgreSqlSchemaItem? _GetSchema(ICatalogItem item, CatalogKind contentKind)
	{
		ICatalogItem? rval = item switch
		{
			PostgreSqlSchemaItem s => s,
			CatalogFolder f when (f.ContentKind == contentKind) => f.Parent,
			_ => null
		};
		return (_IsUserSchema(rval) ? (PostgreSqlSchemaItem) rval! : null);
	}


	/// <summary>Gets the names of the items of a folder.</summary>
	/// <param name="folder">Folder, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names.</returns>
	internal static async Task<IReadOnlyList<string>> _GetNamesAsync(CatalogFolder? folder, CancellationToken cancellationToken)
	{
		return ((folder is null) ? [] : (await folder.GetChildrenAsync(cancellationToken)).Select(m => m.Name).ToList());
	}


	/// <summary>Splits a list of names separated by commas; double quotes around a name are removed.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the names, unquoted.</returns>
	internal static List<string> _SplitNames(string text)
	{
		List<string> rval = [];
		foreach(string i in text.Split(',').Select(m => m.Trim()).Where(m => m.Length > 0))
		{
			rval.Add(((i.Length >= 2) && (i[0] == '"') && (i[^1] == '"')) ? i[1..^1].Replace("\"\"", "\"") : i);
		}
		return rval;
	}


	/// <summary>Joins names with commas.</summary>
	/// <param name="names">Names, unquoted.</param>
	/// <returns>Returns the list; names with commas or spaces at the ends are quoted.</returns>
	internal static string _JoinNames(IEnumerable<string> names)
	{
		return string.Join(", ", names.Select(m => ((m.Contains(',') || (m.Trim() != m) || m.StartsWith('"')) ? ("\"" + m.Replace("\"", "\"\"") + "\"") : m)));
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
