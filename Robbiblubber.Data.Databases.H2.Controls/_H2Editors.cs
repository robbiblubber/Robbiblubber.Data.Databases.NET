namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides methods for the H2 object editors.</summary>
[SupportedOSPlatform("windows")]
internal static class _H2Editors
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a table can be shown in the table editor.</summary>
	/// <param name="table">Table, NULL for none.</param>
	/// <returns>Returns TRUE for tables outside the system schemas; views have editors of their own.</returns>
	internal static bool _IsTable(H2TableItem? table)
	{
		return ((table is not null) && (!table.IsView) && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if a view can be shown in the view editor.</summary>
	/// <param name="table">Table or view, NULL for none.</param>
	/// <returns>Returns TRUE for views outside the system schemas.</returns>
	internal static bool _IsView(H2TableItem? table)
	{
		return ((table is not null) && table.IsView && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if an item is a user schema.</summary>
	/// <param name="item">Item, NULL for none.</param>
	/// <returns>Returns TRUE if the item is a schema that is no system schema.</returns>
	internal static bool _IsUserSchema(ICatalogItem? item)
	{
		return ((item is H2SchemaItem schema) && (!schema.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if an object is outside the system schemas.</summary>
	/// <param name="item">Object.</param>
	/// <param name="kind">Kind the object must have.</param>
	/// <returns>Returns TRUE if the item is an object of the kind outside the system schemas.</returns>
	internal static bool _IsUserObject(ICatalogItem item, CatalogKind kind)
	{
		return ((item is H2ObjectItem o) && (o.Kind == kind) && (!o.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets the table of an item: the table itself, the table of one of its folders, or the table of a column or
	///          constraint.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <returns>Returns the table, NULL if there is none.</returns>
	internal static H2TableItem? _GetTable(ICatalogItem item, CatalogKind contentKind)
	{
		return item switch
		{
			H2TableItem t => t,
			CatalogFolder f when (f.ContentKind == contentKind) => (f.Parent as H2TableItem),
			H2ColumnItem c when (contentKind == CatalogKind.Column) => c.Table,
			H2ConstraintItem c when (contentKind == CatalogKind.Constraint) => c.Table,
			_ => null
		};
	}


	/// <summary>Gets the table or view that owns an index or trigger.</summary>
	/// <param name="item">Index or trigger.</param>
	/// <returns>Returns the owner, NULL if the item is not in a folder of a table.</returns>
	internal static H2TableItem? _GetOwner(ICatalogItem item)
	{
		return ((item.Parent as CatalogFolder)?.Parent as H2TableItem);
	}


	/// <summary>Gets the schema of an item: the schema itself, or the schema of one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folders that count.</param>
	/// <returns>Returns the schema if it is a user schema, otherwise NULL.</returns>
	internal static H2SchemaItem? _GetSchema(ICatalogItem item, CatalogKind contentKind)
	{
		ICatalogItem? rval = item switch
		{
			H2SchemaItem s => s,
			CatalogFolder f when (f.ContentKind == contentKind) => f.Parent,
			_ => null
		};
		return (_IsUserSchema(rval) ? (H2SchemaItem) rval! : null);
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


	/// <summary>Gets the names of the items of a folder.</summary>
	/// <param name="folder">Folder, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names.</returns>
	internal static async Task<IReadOnlyList<string>> _GetNamesAsync(CatalogFolder? folder, CancellationToken cancellationToken)
	{
		return ((folder is null) ? [] : (await folder.GetChildrenAsync(cancellationToken)).Select(m => m.Name).ToList());
	}


	/// <summary>Shows a read-only text field in place of a combo box of a page, for values that cannot be changed.</summary>
	/// <param name="box">Combo box; it is disabled and taken off the page, the caller disposes it.</param>
	/// <param name="field">Read-only field that replaces the box.</param>
	/// <param name="value">Value, NULL for none.</param>
	/// <remarks>Disabled combo boxes look poor in the dark theme: editable ones keep a light background, drop-down lists get a
	///          thick border. The field looks like the other read-only fields, such as the schema.</remarks>
	internal static void _Lock(ComboBox box, TextBox field, string? value)
	{
		box.Enabled = false;
		field.ReadOnly = true;
		field.Text = (value ?? string.Empty);
		if((box.Parent is not TableLayoutPanel panel) || (field.Parent is not null)) { return; }

		TableLayoutPanelCellPosition position = panel.GetCellPosition(box);
		field.Anchor = box.Anchor;
		field.Margin = box.Margin;
		panel.Controls.Remove(box);
		panel.Controls.Add(field, position.Column, position.Row);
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
		return new() { HeaderText = header, FillWeight = weight, ConfigureEditor = ((context is null) ? null : m => context.Configure(m)), CompletionPrefix = prefix,
					   SortMode = DataGridViewColumnSortMode.NotSortable };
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


	/// <summary>Gets the text of a comment field for a definition.</summary>
	/// <param name="box">Comment field.</param>
	/// <returns>Returns the comment with line feeds, NULL if it is empty.</returns>
	internal static string? _GetComment(TextBox box)
	{
		return _NullIfEmpty(box.Text.ReplaceLineEndings("\n"));
	}


	/// <summary>Gets the text of a comment for a comment field.</summary>
	/// <param name="comment">Comment, NULL for none.</param>
	/// <returns>Returns the comment with the line endings of the system, empty for none.</returns>
	internal static string _ShowComment(string? comment)
	{
		return (comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
	}


	/// <summary>Creates a comment field.</summary>
	/// <param name="height">Height.</param>
	/// <returns>Returns the field.</returns>
	internal static TextBox _CreateCommentBox(int height = 60)
	{
		return new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = height, AcceptsReturn = true };
	}


	/// <summary>Creates a label for a note under a field.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the label.</returns>
	internal static Label _CreateNote(string text)
	{
		return new() { AutoSize = true, Text = text };
	}


	/// <summary>Creates a label for a note at the bottom of a page, such as why an object is read-only.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the label.</returns>
	internal static Label _CreateFooter(string text)
	{
		return new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = text };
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


	/// <summary>Executes statements in one script; H2 commits each DDL statement on its own.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="statements">Statements.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statements are executed.</returns>
	internal static Task _ExecuteAsync(ICatalog catalog, IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return ((CatalogBase) catalog).ExecuteScriptAsync(statements, cancellationToken);
	}
}
