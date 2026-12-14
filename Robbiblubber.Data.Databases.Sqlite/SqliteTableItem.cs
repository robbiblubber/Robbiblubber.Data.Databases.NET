namespace Robbiblubber.Data.Databases.Sqlite;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a table or view of an SQLite database.</summary>
/// <remarks><para>Tables have the folders columns, constraints, indexes and triggers; views have columns and triggers
///          (<c>INSTEAD OF</c>); virtual tables have columns. Views also have the folder <i>Uses</i> with the tables and views they
///          select from; tables, views and virtual tables have the folder <i>Referenced by</i> with the views and triggers that use
///          them and the tables that refer to them with a foreign key (<see cref="SqliteReferenceItem"/>).</para>
///          <para>The constraints are read from the CREATE TABLE statement: the primary key, the foreign keys, the UNIQUE and the
///          CHECK constraints, also those that are declared with a column.</para>
///          <para>Rows are identified by the primary key, otherwise by a unique index on NOT NULL columns, otherwise by the
///          <c>rowid</c> of tables that have one.</para></remarks>
public sealed class SqliteTableItem: CatalogItemBase, ITableItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of drop actions.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);

	/// <summary>Indentation of the columns and constraints in a formatted definition.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of the row identifier, in the order they are tried.</summary>
	private static readonly string[] _RowIdNames = ["rowid", "_rowid_", "oid"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Columns folder.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Constraints folder, NULL if the object has no constraints.</summary>
	private readonly CatalogFolder? _Constraints;

	/// <summary>Indexes folder, NULL if the object has no indexes.</summary>
	private readonly CatalogFolder? _Indexes;

	/// <summary>Triggers folder, NULL if the object has no triggers.</summary>
	private readonly CatalogFolder? _Triggers;

	/// <summary>Folder of the objects that the view uses, NULL for tables.</summary>
	private readonly CatalogFolder? _Uses;

	/// <summary>Folder of the objects that use the object, NULL if the object cannot be used.</summary>
	private readonly CatalogFolder? _ReferencedBy;

	/// <summary>Determines if the table has foreign keys.</summary>
	private readonly bool _ForeignKeys;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="type">Type from <c>pragma_table_list</c>: <c>table</c>, <c>view</c>, <c>virtual</c> or <c>shadow</c>.</param>
	/// <param name="columnCount">Number of columns.</param>
	/// <param name="withoutRowId">Determines if the table is a WITHOUT ROWID table.</param>
	/// <param name="strict">Determines if the table is a STRICT table.</param>
	/// <param name="foreignKeys">Determines if the table has foreign keys.</param>
	internal SqliteTableItem(SqliteCatalog catalog, ICatalogItem parent, SqliteDatabaseItem database, string name, string type, int columnCount,
							 bool withoutRowId, bool strict, bool foreignKeys = false): base(catalog, parent, name, ((type == "view") ? CatalogKind.View : CatalogKind.Table), true,
																   ((name.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase) || (type == "shadow")) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE))
	{
		Database = database;
		TableType = type;
		ColumnCount = columnCount;
		WithoutRowId = withoutRowId;
		Strict = strict;
		_ForeignKeys = foreignKeys;

		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		if(type == "table")
		{
			_Constraints = new(catalog, this, "databases:folder.constraints", "Constraints", _LoadConstraintsAsync, contentKind: CatalogKind.Constraint);
			_Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index);
		}
		if((type == "table") || (type == "view"))
		{
			_Triggers = new(catalog, this, "databases:folder.triggers", "Triggers", _LoadTriggersAsync, contentKind: CatalogKind.Trigger);
		}
		if(type == "view")
		{
			_Uses = new(catalog, this, "databases:folder.uses", "Uses", _LoadUsesAsync, contentKind: CatalogKind.Reference);
		}
		if((type == "table") || (type == "view") || (type == "virtual"))
		{
			_ReferencedBy = new(catalog, this, "databases:folder.referencedby", "Referenced by", _LoadReferencedByAsync, contentKind: CatalogKind.Reference);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the query of the definitions that <see cref="_IsReferenced"/> checks.</summary>
	/// <param name="prefix">Quoted schema with a dot, empty for the main database.</param>
	/// <returns>Returns the query of type, tbl_name and sql of the tables, views and triggers apart from the table <c>@t</c>.</returns>
	internal static string _GetReferencesQuery(string prefix)
	{
		return ("SELECT type, tbl_name, sql FROM " + prefix + "sqlite_master WHERE sql IS NOT NULL AND name <> @t AND type IN ('table', 'view', 'trigger')");
	}


	/// <summary>Gets the constraints of a table definition.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Constraints folder.</param>
	/// <param name="table">Table.</param>
	/// <param name="def">Definition.</param>
	/// <param name="dependents">CREATE statements of the indexes and triggers of the table.</param>
	/// <returns>Returns the primary key, the foreign keys, the UNIQUE and the CHECK constraints in this order.</returns>
	private static List<ICatalogItem> _GetConstraints(SqliteCatalog catalog, CatalogFolder folder, SqliteTableItem table, SqliteTableDefinition def,
													  IReadOnlyList<string> dependents)
	{
		List<ICatalogItem> rval = [];

		if(def.PrimaryKey.Count > 0)
		{
			rval.Add(new SqliteConstraintItem(catalog, folder, table, CatalogConstraintType.PRIMARY_KEY, def.PrimaryKeyName,
											  SqliteTableDefinition._ConstraintName(def.PrimaryKeyName) + "PRIMARY KEY (" + SqliteTableDefinition._Names(def.PrimaryKey) + ")" +
											  (string.IsNullOrEmpty(def.PrimaryKeyConflict) ? string.Empty : (" " + def.PrimaryKeyConflict)), def.PrimaryKey.ToList(),
											  properties: _Conflict(def.PrimaryKeyConflict), definition: def, dependents: dependents));
		}

		foreach(SqliteForeignKey i in def.ForeignKeys)
		{
			List<CatalogProperty> props = [];
			if(!string.IsNullOrEmpty(i.OnDelete)) { props.Add(new CatalogProperty("ondelete", "sqlite:property.ondelete".LookUp("On delete"), i.OnDelete)); }
			if(!string.IsNullOrEmpty(i.OnUpdate)) { props.Add(new CatalogProperty("onupdate", "sqlite:property.onupdate".LookUp("On update"), i.OnUpdate)); }
			if(!string.IsNullOrEmpty(i.Options)) { props.Add(new CatalogProperty("options", "sqlite:property.options".LookUp("Options"), i.Options)); }

			rval.Add(new SqliteConstraintItem(catalog, folder, table, CatalogConstraintType.FOREIGN_KEY, i.Name, i.ToSql(), i.Columns.ToList(), i.Table,
											  i.ReferencedColumns.ToList(), properties: props, definition: def, dependents: dependents));
		}

		foreach(SqliteUniqueConstraint i in def.Uniques)
		{
			rval.Add(new SqliteConstraintItem(catalog, folder, table, CatalogConstraintType.UNIQUE, i.Name, i.ToSql(), i.Columns.ToList(), properties: _Conflict(i.Conflict),
											  definition: def, dependents: dependents));
		}

		foreach(SqliteCheckConstraint i in def.Checks)
		{
			rval.Add(new SqliteConstraintItem(catalog, folder, table, CatalogConstraintType.CHECK, i.Name, i.ToSql(), [], expression: i.Expression,
											  definition: def, dependents: dependents));
		}
		return rval;
	}


	/// <summary>Gets the property of a conflict clause.</summary>
	/// <param name="conflict">Conflict clause, for example <c>ON CONFLICT REPLACE</c>; NULL for none.</param>
	/// <returns>Returns the property, or an empty list.</returns>
	private static List<CatalogProperty> _Conflict(string? conflict)
	{
		if(string.IsNullOrEmpty(conflict)) { return []; }
		return [new CatalogProperty("conflict", "sqlite:property.conflict".LookUp("On conflict"), conflict)];
	}


	/// <summary>Gets if a trigger or view refers to a table by its name, or a table if foreign keys are off.</summary>
	/// <param name="table">Name of the table.</param>
	/// <param name="foreignKeys">Determines if foreign keys are on; then SQLite changes the references of tables in any case.</param>
	/// <param name="rows">Rows of <see cref="_GetReferencesQuery"/>.</param>
	/// <returns>Returns TRUE if the name occurs in such a definition, apart from the ON clause of triggers on the table.</returns>
	/// <remarks>The check works on tokens, so a column with the name of the table counts as well.</remarks>
	internal static bool _IsReferenced(string table, bool foreignKeys, IEnumerable<object?[]> rows)
	{
		foreach(object?[] i in rows)
		{
			string type = (SqliteCatalog._String(i[0]) ?? string.Empty);
			if(foreignKeys && (type == "table")) { continue; }

			string sql = (SqliteCatalog._String(i[2]) ?? string.Empty);
			bool on = ((type == "trigger") && string.Equals(SqliteCatalog._String(i[1]), table, StringComparison.OrdinalIgnoreCase));

			if(_GetNames(sql, type, on).Contains(table)) { return true; }
		}
		return false;
	}


	/// <summary>Gets the names that occur in a definition.</summary>
	/// <param name="sql">CREATE statement.</param>
	/// <param name="type">Type of the object: <c>table</c>, <c>view</c> or <c>trigger</c>.</param>
	/// <param name="on">Determines if the table of the ON clause of a trigger is skipped.</param>
	/// <returns>Returns the unquoted names of all tokens apart from strings and the name of the object, compared case-insensitively.</returns>
	internal static HashSet<string> _GetNames(string sql, string type, bool on = false)
	{
		SqlToken[] tokens = _SqliteDdl._Tokens(sql);
		int name = _SqliteDdl._FindName(sql, tokens, type.ToUpperInvariant());
		int table = (on ? _SqliteDdl._FindName(sql, tokens, "ON") : -1);
		HashSet<string> rval = new(StringComparer.OrdinalIgnoreCase);

		for(int k = 0; k < tokens.Length; k++)
		{
			if((k == name) || (k == table) || (tokens[k].Kind == SqlTokenKind.STRING)) { continue; }
			rval.Add(_SqliteDdl._Unquote(tokens[k].GetText(sql)));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns.</returns>
	private Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		return Catalog.UseConnectionAsync<IReadOnlyList<ICatalogItem>>(async (m, n) =>
		{
			List<object?[]> cols = await SqliteCatalog._ReadAsync(m, "SELECT cid, name, type, \"notnull\", dflt_value, pk, hidden FROM pragma_table_xinfo(@t, @s) ORDER BY cid",
																   n, ("@t", Name), ("@s", Database._Schema)).ConfigureAwait(false);
			List<object?[]> fks = await SqliteCatalog._ReadAsync(m, "SELECT \"from\", \"table\", \"to\" FROM pragma_foreign_key_list(@t, @s)",
																  n, ("@t", Name), ("@s", Database._Schema)).ConfigureAwait(false);
			List<object?[]> unique = await SqliteCatalog._ReadAsync(m, "SELECT ii.name FROM pragma_index_list(@t, @s) il, pragma_index_info(il.name, @s) ii WHERE il.\"unique\" = 1",
																	 n, ("@t", Name), ("@s", Database._Schema)).ConfigureAwait(false);
			HashSet<string> uniqueColumns = new(unique.Select(r => SqliteCatalog._String(r[0]) ?? string.Empty), StringComparer.OrdinalIgnoreCase);
			List<ICatalogItem> rval = new();

			foreach(object?[] i in cols)
			{
				long hidden = SqliteCatalog._Long(i[6]);
				if(hidden == 1) { continue; }

				string name = SqliteCatalog._String(i[1])!;
				int pk = (int) SqliteCatalog._Long(i[5]);
				object?[]? fk = fks.FirstOrDefault(r => string.Equals(SqliteCatalog._String(r[0]), name, StringComparison.OrdinalIgnoreCase));
				CatalogItemFlag flags = CatalogItemFlag.NONE;

				if(pk > 0) { flags |= CatalogItemFlag.PRIMARY_KEY; }
				if(fk is not null) { flags |= CatalogItemFlag.FOREIGN_KEY; }
				if(uniqueColumns.Contains(name)) { flags |= CatalogItemFlag.UNIQUE; }
				if(SqliteCatalog._Long(i[3]) != 0) { flags |= CatalogItemFlag.NOT_NULL; }
				if(hidden >= 2) { flags |= CatalogItemFlag.GENERATED; }

				rval.Add(new SqliteColumnItem((SqliteCatalog) Catalog, folder, this, name, rval.Count + 1, (SqliteCatalog._String(i[2]) ?? string.Empty),
											  SqliteCatalog._String(i[4]), flags, pk,
											  ((fk is null) ? null : (Database._Prefix + SqliteLanguage.Instance.QuoteIdentifier(SqliteCatalog._String(fk[1])!))),
											  ((fk is null) ? null : SqliteCatalog._String(fk[2]))));
			}
			return rval;
		}, cancellationToken);
	}


	/// <summary>Loads the constraints.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the primary key, the foreign keys, the UNIQUE and the CHECK constraints in this order; an empty list if the
	///          table has no CREATE TABLE statement that can be read.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadConstraintsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		SqliteTableDefinition def;
		try
		{
			def = await GetTableDefinitionAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex) when (ex is InvalidOperationException or FormatException) { return []; }

		IReadOnlyList<string> dependents = await GetDependentStatementsAsync(cancellationToken).ConfigureAwait(false);
		return _GetConstraints((SqliteCatalog) Catalog, folder, this, def, dependents);
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes.</returns>
	private Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		return Catalog.UseConnectionAsync<IReadOnlyList<ICatalogItem>>(async (m, n) =>
		{
			List<object?[]> indexes = await SqliteCatalog._ReadAsync(m, "SELECT name, \"unique\", origin, partial FROM pragma_index_list(@t, @s) ORDER BY name COLLATE NOCASE",
																	  n, ("@t", Name), ("@s", Database._Schema)).ConfigureAwait(false);
			List<ICatalogItem> rval = new();

			foreach(object?[] i in indexes)
			{
				string name = SqliteCatalog._String(i[0])!;
				List<object?[]> cols = await SqliteCatalog._ReadAsync(m, "SELECT name FROM pragma_index_info(@i, @s) ORDER BY seqno",
																	   n, ("@i", name), ("@s", Database._Schema)).ConfigureAwait(false);

				rval.Add(new SqliteIndexItem((SqliteCatalog) Catalog, folder, this, name, (SqliteCatalog._Long(i[1]) != 0), (SqliteCatalog._String(i[2]) ?? "c"),
											 (SqliteCatalog._Long(i[3]) != 0), cols.Select(r => SqliteCatalog._String(r[0]) ?? string.Empty).ToArray()));
			}
			return rval;
		}, cancellationToken);
	}


	/// <summary>Loads the triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await ((SqliteCatalog) Catalog)._QueryAsync("SELECT name, sql FROM " + Database._QuotedSchema + ".sqlite_master WHERE type = 'trigger' AND tbl_name = @t " +
																		  "ORDER BY name COLLATE NOCASE", cancellationToken, ("@t", Name)).ConfigureAwait(false);

		return rows.Select(m => (ICatalogItem) new SqliteTriggerItem((SqliteCatalog) Catalog, folder, this, SqliteCatalog._String(m[0])!, SqliteCatalog._String(m[1])))
				   .ToList();
	}


	/// <summary>Loads the objects that the view uses.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables and the views whose names occur in the definition of the view.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadUsesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		SqliteCatalog catalog = (SqliteCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT type, name, sql FROM " + Database._QuotedSchema + ".sqlite_master WHERE type IN ('table', 'view') " +
														 "ORDER BY type, name COLLATE NOCASE", cancellationToken).ConfigureAwait(false);

		string? sql = rows.Where(m => string.Equals(SqliteCatalog._String(m[1]), Name, StringComparison.OrdinalIgnoreCase)).Select(m => SqliteCatalog._String(m[2])).FirstOrDefault();
		if(sql is null) { return []; }

		HashSet<string> names = _GetNames(sql, "view");
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = SqliteCatalog._String(i[1])!;
			if(string.Equals(name, Name, StringComparison.OrdinalIgnoreCase) || (!names.Contains(name))) { continue; }

			CatalogKind kind = ((SqliteCatalog._String(i[0]) == "view") ? CatalogKind.View : CatalogKind.Table);
			rval.Add(new SqliteReferenceItem(catalog, folder, Database, name, kind, SqliteCatalog._String(i[2])));
		}
		return rval;
	}


	/// <summary>Loads the objects that use the object.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables that refer to the object with a foreign key, the views and the triggers of other objects whose
	///          definitions contain the name of the object, in this order.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadReferencedByAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		SqliteCatalog catalog = (SqliteCatalog) Catalog;
		List<ICatalogItem> rval = new();

		if(Kind == CatalogKind.Table)
		{
			List<object?[]> fks = await catalog._QueryAsync("SELECT m.name, m.sql, f.\"from\" FROM " + Database._QuotedSchema + ".sqlite_master m, pragma_foreign_key_list(m.name, @s) f " +
															"WHERE m.type = 'table' AND m.name <> @t COLLATE NOCASE AND f.\"table\" = @t COLLATE NOCASE ORDER BY m.name COLLATE NOCASE, f.id DESC, f.seq",
															cancellationToken, ("@t", Name), ("@s", Database._Schema)).ConfigureAwait(false);

			foreach(IGrouping<string, object?[]> i in fks.GroupBy(m => SqliteCatalog._String(m[0])!, StringComparer.OrdinalIgnoreCase))
			{
				List<string> columns = i.Select(m => SqliteCatalog._String(m[2]) ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
				rval.Add(new SqliteReferenceItem(catalog, folder, Database, i.Key, CatalogKind.Table, SqliteCatalog._String(i.First()[1]), columns: columns));
			}
		}

		List<object?[]> rows = await catalog._QueryAsync("SELECT type, name, tbl_name, sql FROM " + Database._QuotedSchema + ".sqlite_master WHERE sql IS NOT NULL AND " +
														 "((type = 'view' AND name <> @t COLLATE NOCASE) OR (type = 'trigger' AND tbl_name <> @t COLLATE NOCASE)) ORDER BY type DESC, name COLLATE NOCASE",
														 cancellationToken, ("@t", Name)).ConfigureAwait(false);
		foreach(object?[] i in rows)
		{
			string type = SqliteCatalog._String(i[0])!, sql = SqliteCatalog._String(i[3])!;
			if(!_GetNames(sql, type).Contains(Name)) { continue; }

			if(type == "view")
			{
				rval.Add(new SqliteReferenceItem(catalog, folder, Database, SqliteCatalog._String(i[1])!, CatalogKind.View, sql));
			}
			else { rval.Add(new SqliteReferenceItem(catalog, folder, Database, SqliteCatalog._String(i[1])!, CatalogKind.Trigger, sql, SqliteCatalog._String(i[2]))); }
		}
		return rval;
	}


	/// <summary>Formats a CREATE TABLE statement that is written in a single line: every column and constraint gets a line of its
	///          own.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the formatted statement. A statement with line breaks, a statement without a column list and every other
	///          statement are returned unchanged.</returns>
	private static string _Format(string sql)
	{
		if(sql.Contains('\n')) { return sql; }

		SqlToken[] tokens = SqliteLanguage.Instance.Tokenize(sql).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToArray();

		int open = Array.FindIndex(tokens, m => m.GetText(sql) == "(");
		if((open < 0) || (!tokens.Take(open).Any(m => m.GetText(sql).Equals("TABLE", StringComparison.OrdinalIgnoreCase)))) { return sql; }

		StringBuilder rval = new(sql[..tokens[open].Start].TrimEnd());
		rval.Append(" (");

		int depth = 0, start = tokens[open].End;
		for(int i = open; i < tokens.Length; i++)
		{
			string text = tokens[i].GetText(sql);

			if(text == "(") { depth++; continue; }
			if((text == ")") && (depth > 1)) { depth--; continue; }
			if(!((depth == 1) && ((text == ",") || (text == ")")))) { continue; }

			rval.Append('\n').Append(_INDENT).Append(sql[start..tokens[i].Start].Trim());
			if(text == ")")
			{
				rval.Append("\n)").Append(sql[tokens[i].End..]);
				return rval.ToString();
			}

			rval.Append(',');
			start = tokens[i].End;
		}
		return sql;
	}



	/// <summary>Gets if a trigger or view refers to the table by its name, or a table if foreign keys are off.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the name occurs in such a definition, apart from the ON clause of triggers on the table.</returns>
	private async Task<bool> _IsReferencedAsync(CancellationToken cancellationToken)
	{
		SqliteCatalog catalog = (SqliteCatalog) Catalog;
		bool fk = (SqliteCatalog._Long((await catalog._QueryAsync("PRAGMA foreign_keys", cancellationToken).ConfigureAwait(false)).FirstOrDefault()?[0]) != 0);
		List<object?[]> rows = await catalog._QueryAsync(_GetReferencesQuery(Database._Prefix), cancellationToken, ("@t", Name)).ConfigureAwait(false);

		return _IsReferenced(Name, fk, rows);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public SqliteDatabaseItem Database
	{
		get;
	}


	/// <summary>Gets the type from <c>pragma_table_list</c>: <c>table</c>, <c>view</c>, <c>virtual</c> or <c>shadow</c>.</summary>
	public string TableType
	{
		get;
	}


	/// <summary>Gets the number of columns.</summary>
	public int ColumnCount
	{
		get;
	}


	/// <summary>Gets if the table is a WITHOUT ROWID table.</summary>
	public bool WithoutRowId
	{
		get;
	}


	/// <summary>Gets if the table is a STRICT table.</summary>
	public bool Strict
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the definition of the table for <see cref="SqliteCatalog.ApplyTableAsync"/>.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition parsed from the CREATE TABLE statement.</returns>
	/// <exception cref="InvalidOperationException">Thrown if the item is no table or has no CREATE TABLE statement.</exception>
	public async Task<SqliteTableDefinition> GetTableDefinitionAsync(CancellationToken cancellationToken = default)
	{
		if(Kind != CatalogKind.Table) { throw new InvalidOperationException("The item is no table."); }

		List<object?[]> rows = await ((SqliteCatalog) Catalog)._QueryAsync("SELECT sql FROM " + Database._QuotedSchema + ".sqlite_master WHERE type = 'table' AND name = @n",
																						  cancellationToken, ("@n", Name)).ConfigureAwait(false);
		string sql = (((rows.Count > 0) ? SqliteCatalog._String(rows[0][0]) : null) ?? throw new InvalidOperationException("The table has no CREATE TABLE statement."));

		return SqliteTableDefinition.Parse(sql, Database.Name);
	}


	/// <summary>Gets the definition of the view for <see cref="SqliteCatalog.ApplyViewAsync"/>.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition parsed from the CREATE VIEW statement.</returns>
	/// <exception cref="InvalidOperationException">Thrown if the item is no view.</exception>
	public async Task<SqliteViewDefinition> GetViewDefinitionAsync(CancellationToken cancellationToken = default)
	{
		if(Kind != CatalogKind.View) { throw new InvalidOperationException("The item is no view."); }

		List<object?[]> rows = await ((SqliteCatalog) Catalog)._QueryAsync("SELECT sql FROM " + Database._QuotedSchema + ".sqlite_master WHERE type = 'view' AND name = @n",
																						  cancellationToken, ("@n", Name)).ConfigureAwait(false);
		string sql = (((rows.Count > 0) ? SqliteCatalog._String(rows[0][0]) : null) ?? throw new InvalidOperationException("The view has no CREATE VIEW statement."));

		return SqliteViewDefinition.Parse(sql, Database.Name);
	}


	/// <summary>Gets the CREATE statements of the indexes and triggers of the table or view, which a rebuild creates again.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements; indexes that SQLite has created for constraints have none and are left out.</returns>
	public async Task<IReadOnlyList<string>> GetDependentStatementsAsync(CancellationToken cancellationToken = default)
	{
		List<object?[]> rows = await ((SqliteCatalog) Catalog)._QueryAsync("SELECT sql FROM " + Database._QuotedSchema + ".sqlite_master WHERE type IN ('index', 'trigger') AND " +
																						  "tbl_name = @n AND sql IS NOT NULL ORDER BY type, name", cancellationToken, ("@n", Name)).ConfigureAwait(false);

		return rows.Select(m => SqliteCatalog._String(m[0])).OfType<string>().ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Database._Prefix + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	public override string? Query
	{
		get { return ("SELECT * FROM " + QualifiedName); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();

		_Columns.Invalidate();
		_Constraints?.Invalidate();
		_Indexes?.Invalidate();
		_Triggers?.Invalidate();
		_Uses?.Invalidate();
		_ReferencedBy?.Invalidate();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [_Columns];

		if(_Constraints is not null) { rval.Add(_Constraints); }
		if(_Indexes is not null) { rval.Add(_Indexes); }
		if(_Triggers is not null) { rval.Add(_Triggers); }
		if(_Uses is not null) { rval.Add(_Uses); }
		if(_ReferencedBy is not null) { rval.Add(_ReferencedBy); }

		return Task.FromResult<IReadOnlyList<ICatalogItem>>(rval);
	}


	/// <inheritdoc/>
	/// <remarks>The schema table has no entry in itself; its definition is fixed by SQLite. A CREATE TABLE statement that SQLite
	///          keeps in a single line is formatted with every column and constraint in a line of its own; statements written with
	///          line breaks are kept as they are.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		List<object?[]> rows = await ((SqliteCatalog) Catalog)._QueryAsync("SELECT sql FROM " + Database._QuotedSchema + ".sqlite_master WHERE type IN ('table', 'view') AND name = @n",
																		  cancellationToken, ("@n", Name)).ConfigureAwait(false);

		if(rows.Count > 0) { return ((SqliteCatalog._String(rows[0][0]) is string sql) ? _Format(sql) : null); }

		if(Name.Equals("sqlite_schema", StringComparison.OrdinalIgnoreCase) || Name.Equals("sqlite_temp_schema", StringComparison.OrdinalIgnoreCase))
		{
			return _Format("CREATE TABLE " + Name + "(type text, name text, tbl_name text, rootpage integer, sql text)");
		}
		return null;
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("type", "databases:property.type".LookUp("Type"), TableType),
																new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), ColumnCount),
																new CatalogProperty("withoutrowid", "sqlite:property.withoutrowid".LookUp("Without rowid"), WithoutRowId),
																new CatalogProperty("strict", "sqlite:property.strict".LookUp("Strict"), Strict)]);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		if(Kind == CatalogKind.View) { return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP VIEW " + m.QualifiedName)]; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP TABLE " + m.QualifiedName),
				new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_ITEM),
									 m => "DELETE FROM " + m.QualifiedName),
				new CatalogSqlAction("analyze", "sqlite:action.analyze", "Analyze", CatalogActionOption.REFRESH_ITEM, m => "ANALYZE " + m.QualifiedName)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool IsUpdatable
	{
		get { return (Kind == CatalogKind.Table); }
	}


	/// <inheritdoc/>
	/// <remarks>It is read with the list of tables, so it is always known; views and virtual tables have none.</remarks>
	public bool? HasForeignKeys
	{
		get { return _ForeignKeys; }
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Cast<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>Returns the primary key, otherwise the columns of a unique index on NOT NULL columns, otherwise the
	///          <c>rowid</c> (or <c>_rowid_</c> or <c>oid</c>, if a column has that name) of tables that have one.</remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<IColumnItem> cols = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		List<SqliteColumnItem> pk = cols.OfType<SqliteColumnItem>().Where(m => m.PrimaryKeyPosition > 0).OrderBy(m => m.PrimaryKeyPosition).ToList();

		if(pk.Count > 0) { return pk.Select(m => m.Name).ToList(); }

		if(_Indexes is not null)
		{
			foreach(SqliteIndexItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqliteIndexItem>())
			{
				if((!i.IsUnique) || i.IsPartial || (i.Columns.Count == 0)) { continue; }
				if(i.Columns.All(m => cols.Any(n => string.Equals(n.Name, m, StringComparison.OrdinalIgnoreCase) && n.Flags.HasFlag(CatalogItemFlag.NOT_NULL)))) { return i.Columns; }
			}
		}

		if((TableType == "table") && (!WithoutRowId))
		{
			string? rowId = _RowIdNames.FirstOrDefault(m => !cols.Any(n => string.Equals(n.Name, m, StringComparison.OrdinalIgnoreCase)));
			if(rowId is not null) { return [rowId]; }
		}
		return [];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables and virtual tables can be renamed (ALTER TABLE … RENAME TO), system tables cannot. Views are not renamed here.</remarks>
	public bool CanRename
	{
		get { return ((!Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (TableType is "table" or "virtual")); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		SqliteCatalog._CheckRename(this, name);
		if(name == Name) { return new([]); }

		return new(["ALTER TABLE " + QualifiedName + " RENAME TO " + SqliteLanguage.Instance.QuoteIdentifier(name)]);
	}


	/// <inheritdoc/>
	/// <remarks>If SQLite refuses the rename because a trigger or view has an error, the table is renamed in the legacy mode of
	///          SQLite, which does not check them, provided that no trigger or view refers to the table: the legacy mode would not
	///          change these references. Indexes, the ON clause of triggers and foreign keys are changed in both modes.</remarks>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> statements = await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false);
		try
		{
			await Catalog.ExecuteScriptAsync(statements, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex) when (SqliteCatalog._GetRenameError(ex) is not null)
		{
			if(await _IsReferencedAsync(cancellationToken).ConfigureAwait(false)) { throw SqliteCatalog._GetRenameError(ex)!; }

			try
			{
				await Catalog.ExecuteScriptAsync(["PRAGMA legacy_alter_table = ON", .. statements, "PRAGMA legacy_alter_table = OFF"], cancellationToken).ConfigureAwait(false);
			}
			finally { await Catalog.ExecuteScriptAsync(["PRAGMA legacy_alter_table = OFF"], CancellationToken.None).ConfigureAwait(false); }
		}
	}
}