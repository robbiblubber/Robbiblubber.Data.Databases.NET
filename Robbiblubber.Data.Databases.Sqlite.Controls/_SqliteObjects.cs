namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;



/// <summary>This class provides helpers for the explorer commands of SQLite.</summary>
[SupportedOSPlatform("windows")]
internal static class _SqliteObjects
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table a command for an item works on.</summary>
	/// <param name="item">Catalog item: a table or view, one of its folders, an index or trigger, or a column (for <see cref="CatalogKind.Column"/>).</param>
	/// <param name="contentKind">Kind of the folder the command works on, for example <see cref="CatalogKind.Index"/>; folders of
	///                           other kinds return NULL.</param>
	/// <returns>Returns the table or view, NULL if the item belongs to none.</returns>
	internal static SqliteTableItem? _GetTable(ICatalogItem item, CatalogKind contentKind)
	{
		return item switch
		{
			SqliteTableItem t => t,
			CatalogFolder f when (f.ContentKind == contentKind) => (f.Parent as SqliteTableItem),
			SqliteIndexItem i => i.Table,
			SqliteTriggerItem i => i.Table,
			SqliteColumnItem i when (contentKind == CatalogKind.Column) => i.Table,
			_ => null
		};
	}


	/// <summary>Splits a list of names separated by commas.</summary>
	/// <param name="text">List.</param>
	/// <returns>Returns the names without quotes.</returns>
	internal static List<string> _SplitNames(string text)
	{
		List<string> rval = [];
		foreach(string i in text.Split(',').Select(m => m.Trim()).Where(m => m.Length > 0))
		{
			string name = i;
			if((name.Length >= 2) && (((name[0] == '"') && (name[^1] == '"')) || ((name[0] == '`') && (name[^1] == '`')) || ((name[0] == '[') && (name[^1] == ']'))))
			{
				name = name[1..^1];
			}
			rval.Add(name);
		}
		return rval;
	}


	/// <summary>Joins a list of names.</summary>
	/// <param name="names">Names.</param>
	/// <returns>Returns the names separated by commas.</returns>
	internal static string _JoinNames(IEnumerable<string> names)
	{
		return string.Join(", ", names);
	}


	/// <summary>Gets a name that is not used yet.</summary>
	/// <param name="name">Name, for example <c>new_view</c>.</param>
	/// <param name="used">Names in use.</param>
	/// <returns>Returns the name, followed by "_2", "_3" and so on if it is in use, ignoring case.</returns>
	internal static string _GetNewName(string name, IEnumerable<string> used)
	{
		HashSet<string> names = new(used, StringComparer.OrdinalIgnoreCase);
		string rval = name;
		for(int i = 2; names.Contains(rval); i++) { rval = (name + "_" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Gets the folder of a database that holds items of a kind.</summary>
	/// <param name="database">Database.</param>
	/// <param name="contentKind">Kind of the items, for example <see cref="CatalogKind.View"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the folder, NULL if the database has none.</returns>
	internal static async Task<CatalogFolder?> _GetFolderAsync(SqliteDatabaseItem database, CatalogKind contentKind, CancellationToken cancellationToken)
	{
		return (await database.GetChildrenAsync(cancellationToken)).OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == contentKind);
	}


	/// <summary>Gets the folder of a table that holds items of a kind.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="contentKind">Kind of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the folder, NULL if the table has none.</returns>
	internal static async Task<CatalogFolder?> _GetFolderAsync(SqliteTableItem table, CatalogKind contentKind, CancellationToken cancellationToken)
	{
		return (await table.GetChildrenAsync(cancellationToken)).OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == contentKind);
	}


	/// <summary>Gets the tables or views of a folder that are no system tables, for the export and the import.</summary>
	/// <param name="folder">Folder, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables or views.</returns>
	internal static async Task<List<ICatalogItem>> _GetUserObjectsAsync(CatalogFolder? folder, CancellationToken cancellationToken)
	{
		if(folder is null) { return []; }
		return (await folder.GetChildrenAsync(cancellationToken)).Where(m => (m is SqliteTableItem) && (!m.Flags.HasFlag(CatalogItemFlag.SYSTEM))).ToList();
	}


	/// <summary>Gets the column names of a table.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names in column order.</returns>
	internal static async Task<string[]> _GetColumnNamesAsync(SqliteTableItem table, CancellationToken cancellationToken)
	{
		return (await table.GetColumnsAsync(cancellationToken)).Select(m => m.Name).ToArray();
	}


	/// <summary>Gets the schema of a table for definitions.</summary>
	/// <param name="table">Table or view.</param>
	/// <returns>Returns the schema, NULL for the main database.</returns>
	internal static string? _GetSchema(SqliteTableItem table)
	{
		return (string.Equals(table.Database.Name, "main", StringComparison.OrdinalIgnoreCase) ? null : table.Database.Name);
	}


	/// <summary>Gets if a table is a user table that can be changed (no view, virtual or system table).</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns TRUE for user tables.</returns>
	internal static bool _IsUserTable(SqliteTableItem? table)
	{
		return (_IsUserObject(table) && (table!.Kind == CatalogKind.Table) && (table.TableType == "table"));
	}


	/// <summary>Gets if a table is a user table or view, so objects can be created for it.</summary>
	/// <param name="table">Table or view.</param>
	/// <returns>Returns TRUE for tables and views that are no system objects.</returns>
	internal static bool _IsUserObject(SqliteTableItem? table)
	{
		return ((table is not null) && (!table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (table.TableType is "table" or "view"));
	}
}
