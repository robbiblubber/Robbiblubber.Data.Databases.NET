namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class describes an index of a table of a server of the MySQL family, for the index editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new index.
///          <see cref="GetStatements"/> renames the index with <c>RENAME INDEX</c> and makes it visible or invisible with
///          <c>ALTER INDEX</c>; any other change drops the index and adds it again in the same <c>ALTER TABLE</c>.</para>
///          <para>Invisible indexes (MySQL, <c>INVISIBLE</c>) and ignored indexes (MariaDB, <c>IGNORED</c>) are kept up to date
///          but not used by the optimizer (<see cref="IsInvisible"/>). Only MySQL indexes expressions.</para>
///          <para>The primary key is read-only; it is changed with the table editor (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class MySqlBaseIndexDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Plain index.</summary>
	public const string INDEX = "INDEX";

	/// <summary>Unique index.</summary>
	public const string UNIQUE = "UNIQUE";

	/// <summary>Full-text index.</summary>
	public const string FULLTEXT = "FULLTEXT";

	/// <summary>Spatial index.</summary>
	public const string SPATIAL = "SPATIAL";

	/// <summary>Name of the primary key.</summary>
	public const string PRIMARY = "PRIMARY";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database of the table, unquoted.</param>
	/// <param name="table">Table, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public MySqlBaseIndexDefinition(MySqlBaseCatalog catalog, string database, string table, string name)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_Catalog = catalog;
		Database = database;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an index from the database.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database of the table, unquoted.</param>
	/// <param name="table">Table, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such index.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<MySqlBaseIndexDefinition?> LoadAsync(ICatalog catalog, string database, string table, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(name);

		MySqlBaseServerFeatures features = c.Features;
		string visible = (features.SupportsInvisibleIndexes ? "IS_VISIBLE = 'YES'" : (features.SupportsIgnoredIndexes ? "IGNORED = 'NO'" : "1"));
		List<object?[]> rows = await c._QueryAsync("SELECT NON_UNIQUE, COLUMN_NAME, SUB_PART, COLLATION, INDEX_TYPE, INDEX_COMMENT, " + visible + ", " +
												   (features.SupportsFunctionalIndexes ? "EXPRESSION" : "NULL") + " FROM information_schema.STATISTICS " +
												   "WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t AND INDEX_NAME = @n ORDER BY SEQ_IN_INDEX",
												   cancellationToken, ("d", database), ("t", table), ("n", name)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		object?[] head = rows[0];
		string type = (MySqlBaseCatalog._String(head[4]) ?? string.Empty).ToUpperInvariant();
		MySqlBaseIndexDefinition rval = new(c, database, table, name)
		{
			Kind = (type is FULLTEXT or SPATIAL) ? type : (MySqlBaseCatalog._Bool(head[0]) ? INDEX : UNIQUE),
			Method = ((type is FULLTEXT or SPATIAL) || (type.Length == 0)) ? null : type,
			Comment = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(head[5])),
			IsInvisible = (!MySqlBaseCatalog._Bool(head[6]))
		};
		if(name == PRIMARY) { rval.ReadOnlyReason = "mysqlbase:index.readonly.primary".LookUp("The primary key is changed in the table editor."); }

		foreach(object?[] i in rows)
		{
			string? expression = MySqlBaseCatalog._String(i[7]);
			MySqlBaseIndexColumn column = ((expression is null) ? new MySqlBaseIndexColumn(MySqlBaseCatalog._String(i[1]) ?? string.Empty)
																: new MySqlBaseIndexColumn(MySqlBaseTableItem._StripParentheses(MySqlBaseCatalog._Unescape(expression)!), true));
			column.Length = ((MySqlBaseCatalog._Long(i[2]) is long n) ? (int) n : null);
			column.IsDescending = (MySqlBaseCatalog._String(i[3]) == "D");
			rval.Columns.Add(column);
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>mysqlbase:index.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="name">Value of <c>$name</c>.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, string? name = null)
	{
		return ("mysqlbase:index.error." + key).LookUp(text, ("name", name ?? string.Empty));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes a name where necessary.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name as it is written in SQL.</returns>
	private string _Quote(string name)
	{
		return _Catalog._Quote(name);
	}


	/// <summary>Gets the keyword of the kind before <c>INDEX</c>.</summary>
	/// <returns>Returns <c>UNIQUE </c>, <c>FULLTEXT </c> or <c>SPATIAL </c> with a space, empty for plain indexes.</returns>
	private string _GetKindKeyword()
	{
		return ((Kind is UNIQUE or FULLTEXT or SPATIAL) ? (Kind + " ") : string.Empty);
	}


	/// <summary>Gets the keyword of the visibility.</summary>
	/// <param name="invisible">Determines if the index is invisible.</param>
	/// <returns>Returns <c>INVISIBLE</c> or <c>VISIBLE</c> on MySQL, <c>IGNORED</c> or <c>NOT IGNORED</c> on MariaDB.</returns>
	private string _GetVisibility(bool invisible)
	{
		if(_Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) { return (invisible ? "IGNORED" : "NOT IGNORED"); }
		return (invisible ? "INVISIBLE" : "VISIBLE");
	}


	/// <summary>Gets the parts and options of the index as they are written after its name.</summary>
	/// <returns>Returns the key parts in parentheses, the method, the comment and the visibility.</returns>
	private string _GetBody()
	{
		string rval = ("(" + string.Join(", ", Columns.Select(m => m._ToSql(_Quote))) + ")");
		if((!string.IsNullOrWhiteSpace(Method)) && (Kind is not (FULLTEXT or SPATIAL))) { rval += (" USING " + Method.Trim().ToUpperInvariant()); }
		if(Comment is not null) { rval += (" COMMENT " + MySqlBaseCatalog._Literal(Comment)); }
		if(IsInvisible) { rval += (" " + _GetVisibility(true)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the table, unquoted.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the table, unquoted.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the kind: <see cref="INDEX"/>, <see cref="UNIQUE"/>, <see cref="FULLTEXT"/> or
	///          <see cref="SPATIAL"/>.</summary>
	public string Kind
	{
		get; set;
	} = INDEX;


	/// <summary>Gets or sets the method, <c>BTREE</c> or <c>HASH</c>; NULL for the default of the storage engine.</summary>
	/// <remarks>InnoDB only has B-tree indexes and makes HASH indexes B-tree indexes.</remarks>
	public string? Method
	{
		get; set;
	}


	/// <summary>Gets the parts of the key.</summary>
	public List<MySqlBaseIndexColumn> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets if the optimizer does not use the index: invisible on MySQL, ignored on MariaDB.</summary>
	public bool IsInvisible
	{
		get; set;
	}


	/// <summary>Gets if the server indexes expressions (MySQL).</summary>
	public bool SupportsExpressions
	{
		get { return _Catalog.Features.SupportsFunctionalIndexes; }
	}


	/// <summary>Gets why the index cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name of the table as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return _Catalog._Qualify(Database, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseIndexDefinition Clone()
	{
		MySqlBaseIndexDefinition rval = (MySqlBaseIndexDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets the statement that creates the index.</summary>
	/// <returns>Returns CREATE INDEX.</returns>
	public string GetCreateStatement()
	{
		return ("CREATE " + _GetKindKeyword() + "INDEX " + _Quote(Name.Trim()) + " ON " + QualifiedTable + " " + _GetBody());
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseIndexDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The index needs a name."); }
		if(string.Equals(Name.Trim(), PRIMARY, StringComparison.OrdinalIgnoreCase)) { return _Error("primary", "The name PRIMARY is reserved for the primary key."); }
		if(Kind is not (INDEX or UNIQUE or FULLTEXT or SPATIAL)) { return _Error("kind", "The kind must be INDEX, UNIQUE, FULLTEXT or SPATIAL."); }
		if((!string.IsNullOrWhiteSpace(Method)) && (Method.Trim().ToUpperInvariant() is not ("BTREE" or "HASH"))) { return _Error("method", "The method must be BTREE or HASH."); }
		if(Columns.Count == 0) { return _Error("columns", "The index needs at least one column."); }

		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		foreach(MySqlBaseIndexColumn i in Columns)
		{
			if(string.IsNullOrWhiteSpace(i.Name)) { return _Error("column", "Every part of the index needs a column or an expression."); }
			if(i.IsExpression && (!SupportsExpressions)) { return _Error("expression", "The server indexes columns only, no expressions: $name", i.Name); }
			if(i.IsExpression && (Kind is FULLTEXT or SPATIAL)) { return _Error("fulltextexpression", "Full-text and spatial indexes cannot index expressions."); }
			if((!i.IsExpression) && (!names.Add(i.Name.Trim()))) { return _Error("duplicate", "The index has the column $name twice.", i.Name.Trim()); }
			if(i.Length is <= 0) { return _Error("length", "The prefix length of $name has to be greater than 0.", i.Name); }
			if(i.IsDescending && (Kind is FULLTEXT or SPATIAL)) { return _Error("descending", "Full-text and spatial indexes have no order."); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the index or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(MySqlBaseIndexDefinition? original)
	{
		if(original is null) { return [GetCreateStatement()]; }

		string head = ("ALTER TABLE " + QualifiedTable + " ");
		MySqlBaseIndexDefinition visibility = Clone();
		visibility.IsInvisible = original.IsInvisible;

		if((visibility._GetBody() != original._GetBody()) || (Kind != original.Kind))
		{
			return [head + "DROP INDEX " + _Quote(original.Name) + ",\n    ADD " + _GetKindKeyword() + "INDEX " + _Quote(Name.Trim()) + " " + _GetBody()];
		}

		List<string> rval = [];
		if(Name.Trim() != original.Name) { rval.Add(head + "RENAME INDEX " + _Quote(original.Name) + " TO " + _Quote(Name.Trim())); }
		if(IsInvisible != original.IsInvisible) { rval.Add(head + "ALTER INDEX " + _Quote(Name.Trim()) + " " + _GetVisibility(IsInvisible)); }
		return rval;
	}
}
