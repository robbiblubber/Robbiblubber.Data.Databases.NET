namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class describes the structure of a table of a server of the MySQL family, for the table editor: columns, primary
///          key, UNIQUE keys, CHECK constraints, foreign keys and the table options.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new table.
///          <see cref="GetStatements"/> compares it with the definition in the database and returns the statements that make the
///          changes: <c>CREATE TABLE</c> for a new table, otherwise <c>RENAME TABLE</c> and <c>ALTER TABLE</c>, so the rows stay.
///          Columns are recognized by their position in the database, constraints by their name in the database.</para>
///          <para>Unlike PostgreSQL, the servers can move columns (<c>FIRST</c> and <c>AFTER</c>); columns keep the order of
///          <see cref="Columns"/>. Changed columns are written in full with <c>CHANGE COLUMN</c>.</para>
///          <para>Unique indexes that are no plain UNIQUE keys (<see cref="MySqlBaseUniqueConstraint"/>) and all other indexes
///          are kept as they are; the index editor changes them (<see cref="OtherUniqueIndexes"/>).</para>
///          <para>MariaDB tables can be system-versioned (<see cref="IsSystemVersioned"/>): the server keeps the old versions of
///          the rows. Tables with explicit columns for the row start and end are read-only (<see cref="ReadOnlyReason"/>).</para>
///          <para>Statements that change the structure commit at once on these servers: an error of a later statement does not
///          undo the earlier ones.</para></remarks>
public sealed class MySqlBaseTableDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Indentation of the CREATE statement.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of <c>ON UPDATE</c> in the column <c>EXTRA</c> of <c>information_schema.COLUMNS</c>.</summary>
	private static readonly Regex _OnUpdate = new(@"on update (\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Engines that do not hold tables of users.</summary>
	private static readonly HashSet<string> _SystemEngines = new(["PERFORMANCE_SCHEMA", "SEQUENCE"], StringComparer.OrdinalIgnoreCase);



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
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public MySqlBaseTableDefinition(MySqlBaseCatalog catalog, string database, string name)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_Catalog = catalog;
		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a table from the database.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such table; views and sequences are no tables.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<MySqlBaseTableDefinition?> LoadAsync(ICatalog catalog, string database, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		MySqlBaseServerFeatures features = c.Features;
		bool maria = (features.Flavor == MySqlBaseFlavor.MARIADB);
		string visible = (features.SupportsInvisibleIndexes ? "IS_VISIBLE = 'YES'" : (features.SupportsIgnoredIndexes ? "IGNORED = 'NO'" : "1"));
		string checks = (!features.SupportsCheckConstraints) ? "SELECT NULL, NULL, NULL, NULL FROM DUAL WHERE FALSE" :
						(features.CheckConstraintsHaveTableName ? "SELECT CONSTRAINT_NAME, CHECK_CLAUSE, LEVEL, 'YES' FROM information_schema.CHECK_CONSTRAINTS " +
																  "WHERE CONSTRAINT_SCHEMA = @d AND TABLE_NAME = @t ORDER BY CONSTRAINT_NAME"
																: "SELECT k.CONSTRAINT_NAME, k.CHECK_CLAUSE, NULL, " + (features.SupportsNotEnforcedConstraints ? "c.ENFORCED" : "'YES'") + " " +
																  "FROM information_schema.CHECK_CONSTRAINTS k JOIN information_schema.TABLE_CONSTRAINTS c " +
																  "ON c.CONSTRAINT_SCHEMA = k.CONSTRAINT_SCHEMA AND c.CONSTRAINT_NAME = k.CONSTRAINT_NAME " +
																  "WHERE c.TABLE_SCHEMA = @d AND c.TABLE_NAME = @t AND c.CONSTRAINT_TYPE = 'CHECK' ORDER BY k.CONSTRAINT_NAME");

		List<List<object?[]>> sets = await c._QuerySetsAsync("SELECT TABLE_TYPE, ENGINE, TABLE_COLLATION, TABLE_COMMENT FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t; " +
															 "SELECT COLUMN_NAME, COLUMN_DEFAULT, IS_NULLABLE, DATA_TYPE, COLUMN_TYPE, COLLATION_NAME, EXTRA, COLUMN_COMMENT, GENERATION_EXPRESSION " +
															 "FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t ORDER BY ORDINAL_POSITION; " +
															 "SELECT INDEX_NAME, NON_UNIQUE, COLUMN_NAME, SUB_PART, COLLATION, INDEX_TYPE, INDEX_COMMENT, " + visible + ", " +
															 (features.SupportsFunctionalIndexes ? "EXPRESSION" : "NULL") + " FROM information_schema.STATISTICS " +
															 "WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t ORDER BY INDEX_NAME, SEQ_IN_INDEX; " +
															 "SELECT k.CONSTRAINT_NAME, k.COLUMN_NAME, k.REFERENCED_TABLE_SCHEMA, k.REFERENCED_TABLE_NAME, k.REFERENCED_COLUMN_NAME, r.UPDATE_RULE, r.DELETE_RULE " +
															 "FROM information_schema.KEY_COLUMN_USAGE k JOIN information_schema.REFERENTIAL_CONSTRAINTS r " +
															 "ON r.CONSTRAINT_SCHEMA = k.CONSTRAINT_SCHEMA AND r.CONSTRAINT_NAME = k.CONSTRAINT_NAME AND r.TABLE_NAME = k.TABLE_NAME " +
															 "WHERE k.TABLE_SCHEMA = @d AND k.TABLE_NAME = @t ORDER BY k.CONSTRAINT_NAME, k.ORDINAL_POSITION; " + checks,
															 cancellationToken, ("d", database), ("t", name)).ConfigureAwait(false);

		object?[]? head = sets[0].FirstOrDefault();
		string? type = MySqlBaseCatalog._String(head?[0]);
		if((head is null) || (type is not ("BASE TABLE" or "SYSTEM VERSIONED"))) { return null; }

		string? collation = MySqlBaseCatalog._String(head[2]);
		MySqlBaseTableDefinition rval = new(c, database, name)
		{
			Engine = MySqlBaseCatalog._String(head[1]),
			Collation = collation,
			Comment = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(head[3])),
			IsSystemVersioned = (type == "SYSTEM VERSIONED")
		};

		foreach(object?[] i in sets[1])
		{
			string extra = (MySqlBaseCatalog._String(i[6]) ?? string.Empty);
			bool generated = (extra.Contains("VIRTUAL GENERATED", StringComparison.OrdinalIgnoreCase) || extra.Contains("STORED GENERATED", StringComparison.OrdinalIgnoreCase));
			if(generated && (MySqlBaseCatalog._String(i[8])?.Trim().ToUpperInvariant() is "ROW START" or "ROW END"))
			{
				rval.ReadOnlyReason = "mysqlbase:table.readonly.period".LookUp("The table has columns for the start and end of its row versions; change its structure with SQL.");
			}

			string? columnCollation = MySqlBaseCatalog._String(i[5]);
			rval.Columns.Add(new MySqlBaseColumnDefinition(MySqlBaseCatalog._String(i[0])!, (MySqlBaseCatalog._String(i[4]) ?? string.Empty))
			{
				_Number = (rval.Columns.Count + 1),
				IsNotNull = (MySqlBaseCatalog._String(i[2]) == "NO"),
				Default = (generated ? null : MySqlBaseTableItem._GetDefault(features, MySqlBaseCatalog._String(i[1]), (MySqlBaseCatalog._String(i[3]) ?? string.Empty), extra)),
				IsAutoIncrement = extra.Contains("auto_increment", StringComparison.OrdinalIgnoreCase),
				Generated = (generated ? MySqlBaseTableItem._StripParentheses(MySqlBaseCatalog._Unescape(MySqlBaseCatalog._String(i[8])) ?? string.Empty) : null),
				IsStored = extra.Contains("STORED GENERATED", StringComparison.OrdinalIgnoreCase),
				OnUpdate = ((_OnUpdate.Match(extra) is Match m) && m.Success ? m.Groups[1].Value : null),
				Collation = (((columnCollation is not null) && (!string.Equals(columnCollation, collation, StringComparison.OrdinalIgnoreCase))) ? columnCollation : null),
				Comment = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(i[7])),
				IsInvisible = extra.Contains("INVISIBLE", StringComparison.OrdinalIgnoreCase)
			});
		}

		List<string> others = [];
		foreach(IGrouping<string, object?[]> i in sets[2].GroupBy(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty))
		{
			List<string> columns = i.Select(m => MySqlBaseCatalog._String(m[2]) ?? string.Empty).ToList();
			if(i.Key == "PRIMARY")
			{
				rval.PrimaryKey.AddRange(columns);
				continue;
			}
			if(MySqlBaseCatalog._Bool(i.First()[1])) { continue; }

			bool plain = i.All(m => (m[3] is null) && (m[8] is null) && (MySqlBaseCatalog._String(m[2]) is not null) && (MySqlBaseCatalog._String(m[4]) != "D") &&
									string.Equals(MySqlBaseCatalog._String(m[5]), "BTREE", StringComparison.OrdinalIgnoreCase) &&
									string.IsNullOrEmpty(MySqlBaseCatalog._String(m[6])) && MySqlBaseCatalog._Bool(m[7]));
			if(plain) { rval.Uniques.Add(new MySqlBaseUniqueConstraint(columns, i.Key) { _OriginalName = i.Key }); }
			else { others.Add(i.Key); }
		}
		rval.OtherUniqueIndexes = others;

		foreach(IGrouping<string, object?[]> i in sets[3].GroupBy(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty))
		{
			object?[] first = i.First();
			string refDatabase = (MySqlBaseCatalog._String(first[2]) ?? database), refTable = (MySqlBaseCatalog._String(first[3]) ?? string.Empty);
			rval.ForeignKeys.Add(new MySqlBaseForeignKey(i.Select(m => MySqlBaseCatalog._String(m[1]) ?? string.Empty), rval._GetTableReference(refDatabase, refTable),
														 i.Select(m => MySqlBaseCatalog._String(m[4]) ?? string.Empty), i.Key)
			{
				_OriginalName = i.Key,
				OnUpdate = MySqlBaseForeignKey._Normalize(MySqlBaseCatalog._String(first[5])),
				OnDelete = MySqlBaseForeignKey._Normalize(MySqlBaseCatalog._String(first[6]))
			});
		}

		foreach(object?[] i in sets[4])
		{
			string checkName = MySqlBaseCatalog._String(i[0])!;
			string expression = (maria ? (MySqlBaseCatalog._String(i[1]) ?? string.Empty) : MySqlBaseTableItem._StripParentheses(MySqlBaseCatalog._Unescape(MySqlBaseCatalog._String(i[1])) ?? string.Empty));
			if(string.Equals(MySqlBaseCatalog._String(i[2]), "Column", StringComparison.OrdinalIgnoreCase) &&
			   (rval.Columns.FirstOrDefault(m => string.Equals(m.Name, checkName, StringComparison.OrdinalIgnoreCase)) is MySqlBaseColumnDefinition column))
			{
				column.Check = expression;
				continue;
			}
			rval.Checks.Add(new MySqlBaseCheckConstraint(expression, checkName) { _OriginalName = checkName, IsEnforced = MySqlBaseCatalog._Bool(i[3]) });
		}

		return rval;
	}


	/// <summary>Gets the storage engines of the server that can hold tables.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the engines, the default engine first.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<IReadOnlyList<string>> GetEnginesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }

		List<object?[]> rows = await c._QueryAsync("SELECT ENGINE FROM information_schema.ENGINES WHERE SUPPORT IN ('YES', 'DEFAULT') ORDER BY SUPPORT = 'DEFAULT' DESC, ENGINE",
												   cancellationToken).ConfigureAwait(false);
		return rows.Select(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty).Where(m => (m.Length > 0) && (!_SystemEngines.Contains(m))).ToList();
	}


	/// <summary>Gets the collations of the server.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the collations by name.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<IReadOnlyList<string>> GetCollationsAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }

		List<object?[]> rows = await c._QueryAsync("SELECT COLLATION_NAME FROM information_schema.COLLATIONS ORDER BY COLLATION_NAME", cancellationToken).ConfigureAwait(false);
		return rows.Select(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>mysqlbase:table.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="name">Value of <c>$name</c>.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, string? name = null)
	{
		return ("mysqlbase:table.error." + key).LookUp(text, ("name", name ?? string.Empty));
	}


	/// <summary>Replaces a column name in backticks in an expression.</summary>
	/// <param name="expression">Expression, NULL for none.</param>
	/// <param name="old">Old name.</param>
	/// <param name="name">New name.</param>
	/// <returns>Returns the expression.</returns>
	/// <remarks>The servers write the names of columns in expressions in backticks; names that have been typed without them are
	///          not replaced.</remarks>
	private static string? _ReplaceColumn(string? expression, string old, string name)
	{
		return expression?.Replace(MySqlBaseCatalog._Backtick(old), MySqlBaseCatalog._Backtick(name), StringComparison.OrdinalIgnoreCase);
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


	/// <summary>Gets a referenced table as it is written in foreign keys.</summary>
	/// <param name="database">Database of the table.</param>
	/// <param name="table">Table.</param>
	/// <returns>Returns the table, qualified with the database if it is in another database.</returns>
	private string _GetTableReference(string database, string table)
	{
		return ((database == Database) ? _Quote(table) : _Catalog._Qualify(database, table));
	}


	/// <summary>Gets the UNIQUE keys, CHECK constraints and foreign keys of the definition.</summary>
	/// <returns>Returns the constraints.</returns>
	private IEnumerable<MySqlBaseTableConstraint> _GetConstraints()
	{
		return Uniques.Cast<MySqlBaseTableConstraint>().Concat(Checks).Concat(ForeignKeys);
	}


	/// <summary>Gets the head of an ALTER TABLE statement.</summary>
	/// <param name="keep">Determines if the history of a system-versioned table is kept (MariaDB): without it, MariaDB does not
	///                    change system-versioned tables.</param>
	/// <returns>Returns the head with a space at the end.</returns>
	private string _Alter(bool keep)
	{
		return ((keep ? "SET STATEMENT system_versioning_alter_history = KEEP FOR " : string.Empty) + "ALTER TABLE " + QualifiedName + " ");
	}


	/// <summary>Gets the table options of CREATE TABLE.</summary>
	/// <returns>Returns the options with a space before each, empty for none.</returns>
	private string _GetOptions()
	{
		string rval = string.Empty;
		if(!string.IsNullOrWhiteSpace(Engine)) { rval += (" ENGINE = " + Engine.Trim()); }
		if(!string.IsNullOrWhiteSpace(Collation)) { rval += (" COLLATE = " + Collation.Trim()); }
		if(Comment is not null) { rval += (" COMMENT = " + MySqlBaseCatalog._Literal(Comment)); }
		if(IsSystemVersioned) { rval += " WITH SYSTEM VERSIONING"; }
		return rval;
	}


	/// <summary>Gets the statement that creates the table.</summary>
	/// <returns>Returns CREATE TABLE.</returns>
	private List<string> _GetCreateStatements()
	{
		List<string> parts = Columns.Select(m => m._ToSql(_Quote)).ToList();
		if(PrimaryKey.Count > 0) { parts.Add("PRIMARY KEY (" + MySqlBaseTableConstraint._Join(PrimaryKey, _Quote) + ")"); }
		parts.AddRange(_GetConstraints().Select(m => m._ToSql(_Quote)));

		return ["CREATE TABLE " + QualifiedName + " (\n" + _INDENT + string.Join(",\n" + _INDENT, parts) + "\n)" + _GetOptions()];
	}


	/// <summary>Gets the statement that drops a CHECK constraint.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the clause of ALTER TABLE: <c>DROP CHECK</c> on MySQL, <c>DROP CONSTRAINT</c> on MariaDB.</returns>
	private string _DropCheck(string name)
	{
		return (((_Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) ? "DROP CONSTRAINT " : "DROP CHECK ") + _Quote(name));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, unquoted.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets the storage engine, for example <c>InnoDB</c>; NULL for the default engine of the server.</summary>
	public string? Engine
	{
		get; set;
	}


	/// <summary>Gets or sets the collation of the table, for example <c>utf8mb4_bin</c>; NULL for the collation of the
	///          database.</summary>
	/// <remarks>Changing the collation of an existing table changes the default for new columns; existing columns keep their
	///          collation.</remarks>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets if the table is system-versioned (MariaDB): the server keeps the old versions of the rows.</summary>
	/// <remarks>Removing the versioning deletes the history.</remarks>
	public bool IsSystemVersioned
	{
		get; set;
	}


	/// <summary>Gets if the server can version tables (MariaDB).</summary>
	public bool SupportsSystemVersioning
	{
		get { return _Catalog.Features.SupportsSystemVersioning; }
	}


	/// <summary>Gets if the server can keep CHECK constraints that it does not check (MySQL).</summary>
	public bool SupportsNotEnforcedChecks
	{
		get { return _Catalog.Features.SupportsNotEnforcedConstraints; }
	}


	/// <summary>Gets the columns.</summary>
	public List<MySqlBaseColumnDefinition> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets the columns of the primary key, unquoted; empty for none.</summary>
	public List<string> PrimaryKey
	{
		get; private set;
	} = [];


	/// <summary>Gets the UNIQUE keys.</summary>
	public List<MySqlBaseUniqueConstraint> Uniques
	{
		get; private set;
	} = [];


	/// <summary>Gets the CHECK constraints.</summary>
	public List<MySqlBaseCheckConstraint> Checks
	{
		get; private set;
	} = [];


	/// <summary>Gets the foreign keys.</summary>
	public List<MySqlBaseForeignKey> ForeignKeys
	{
		get; private set;
	} = [];


	/// <summary>Gets the names of the unique indexes that are kept as they are; the index editor changes them.</summary>
	public IReadOnlyList<string> OtherUniqueIndexes
	{
		get; private set;
	} = [];


	/// <summary>Gets why the table cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _Catalog._Qualify(Database, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy; its columns and constraints refer to the same objects in the database.</returns>
	public MySqlBaseTableDefinition Clone()
	{
		MySqlBaseTableDefinition rval = (MySqlBaseTableDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval.PrimaryKey = PrimaryKey.ToList();
		rval.Uniques = Uniques.Select(m => (MySqlBaseUniqueConstraint) m.Clone()).ToList();
		rval.Checks = Checks.Select(m => (MySqlBaseCheckConstraint) m.Clone()).ToList();
		rval.ForeignKeys = ForeignKeys.Select(m => (MySqlBaseForeignKey) m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets a referenced table as it is written in foreign keys.</summary>
	/// <param name="table">Table, unquoted; it is in the database of this table.</param>
	/// <returns>Returns the table as it is written in SQL.</returns>
	public string GetTableReference(string table)
	{
		ArgumentNullException.ThrowIfNull(table);
		return _GetTableReference(Database, table);
	}


	/// <summary>Renames a column, also in the primary key, the column lists of the constraints and the expressions of the
	///          table.</summary>
	/// <param name="column">Column.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <remarks>The servers do not rename columns that CHECK constraints and generated columns use; the expressions that name the
	///          column in backticks are changed, so the constraints are created again.</remarks>
	public void RenameColumn(MySqlBaseColumnDefinition column, string name)
	{
		ArgumentNullException.ThrowIfNull(column);
		ArgumentNullException.ThrowIfNull(name);

		string old = column.Name;
		column.Name = name;
		if((old.Length == 0) || (old == name)) { return; }

		void rename(List<string> names)
		{
			for(int i = 0; i < names.Count; i++)
			{
				if(string.Equals(names[i], old, StringComparison.OrdinalIgnoreCase)) { names[i] = name; }
			}
		}

		rename(PrimaryKey);
		foreach(MySqlBaseUniqueConstraint i in Uniques) { rename(i.Columns); }
		foreach(MySqlBaseForeignKey i in ForeignKeys) { rename(i.Columns); }
		foreach(MySqlBaseCheckConstraint i in Checks) { i.Expression = _ReplaceColumn(i.Expression, old, name)!; }
		foreach(MySqlBaseColumnDefinition i in Columns)
		{
			i.Generated = _ReplaceColumn(i.Generated, old, name);
			i.Check = _ReplaceColumn(i.Check, old, name);
		}
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseTableDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The table needs a name."); }
		if(Columns.Count == 0) { return _Error("columns", "The table needs at least one column."); }

		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		int increments = 0;
		foreach(MySqlBaseColumnDefinition i in Columns)
		{
			if(string.IsNullOrWhiteSpace(i.Name)) { return _Error("columnname", "Every column needs a name."); }
			if(!names.Add(i.Name)) { return _Error("duplicate", "There are two columns $name.", i.Name); }
			if(string.IsNullOrWhiteSpace(i.Type)) { return _Error("type", "The column $name needs a type.", i.Name); }
			if((i.Generated is not null) && ((i.Default is not null) || i.IsAutoIncrement || (i.OnUpdate is not null)))
			{
				return _Error("generated", "The generated column $name cannot have a default, ON UPDATE or AUTO_INCREMENT.", i.Name);
			}
			if(i.IsAutoIncrement && (i.Default is not null)) { return _Error("autoincrement", "The AUTO_INCREMENT column $name cannot have a default.", i.Name); }
			if(i.IsAutoIncrement) { increments++; }
		}
		if(increments > 1) { return _Error("autoincrements", "A table can have only one AUTO_INCREMENT column."); }
		if(Columns.All(m => m.IsInvisible)) { return _Error("invisible", "At least one column has to be visible."); }

		foreach(string i in PrimaryKey)
		{
			if(!names.Contains(i)) { return _Error("keycolumn", "The primary key refers to the column $name, which the table does not have.", i); }
		}
		foreach(MySqlBaseUniqueConstraint i in Uniques)
		{
			if(i.Columns.Count == 0) { return _Error("uniquecolumns", "A UNIQUE key needs columns."); }
			if(i.Columns.FirstOrDefault(m => !names.Contains(m)) is string missing) { return _Error("uniquecolumn", "A UNIQUE key refers to the column $name, which the table does not have.", missing); }
			if(string.Equals(i.Name?.Trim(), "PRIMARY", StringComparison.OrdinalIgnoreCase)) { return _Error("primaryname", "The name PRIMARY is reserved for the primary key."); }
		}
		foreach(MySqlBaseCheckConstraint i in Checks)
		{
			if(string.IsNullOrWhiteSpace(i.Expression)) { return _Error("check", "A CHECK constraint needs a condition."); }
		}
		foreach(MySqlBaseForeignKey i in ForeignKeys)
		{
			if(i.Columns.Count == 0) { return _Error("keycolumns", "A foreign key needs columns."); }
			if(i.Columns.FirstOrDefault(m => !names.Contains(m)) is string missing) { return _Error("foreigncolumn", "A foreign key refers to the column $name, which the table does not have.", missing); }
			if(string.IsNullOrWhiteSpace(i.Table)) { return _Error("foreigntable", "A foreign key needs the table it refers to."); }
			if(i.ReferencedColumns.Count != i.Columns.Count) { return _Error("foreigncount", "A foreign key needs as many referenced columns as columns."); }
		}

		HashSet<string> constraints = new(StringComparer.OrdinalIgnoreCase);
		foreach(string? i in _GetConstraints().Select(m => m.Name))
		{
			if((!string.IsNullOrWhiteSpace(i)) && (!constraints.Add(i.Trim()))) { return _Error("constraintname", "There are two constraints $name.", i.Trim()); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the table or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks><para>For an existing table, in this order: the table is renamed; the system versioning is removed; changed and
	///          removed foreign keys are dropped; then one ALTER TABLE drops changed and removed CHECK constraints, UNIQUE keys,
	///          the primary key and removed columns, changes and moves columns, adds new ones where they are in the list, adds the
	///          primary key, UNIQUE keys and CHECK constraints; then the table options are changed, the new and changed foreign
	///          keys added and the system versioning added.</para>
	///          <para>Changes of system-versioned tables keep the history (<c>system_versioning_alter_history = KEEP</c>).</para></remarks>
	public IReadOnlyList<string> GetStatements(MySqlBaseTableDefinition? original)
	{
		if(original is null) { return _GetCreateStatements(); }

		List<string> rval = [];
		if(Name != original.Name) { rval.Add("RENAME TABLE " + original.QualifiedName + " TO " + QualifiedName); }

		bool versioned = (original.IsSystemVersioned && IsSystemVersioned);
		if(original.IsSystemVersioned && (!IsSystemVersioned)) { rval.Add(_Alter(false) + "DROP SYSTEM VERSIONING"); }

		Dictionary<int, MySqlBaseColumnDefinition> columns = Columns.Where(m => m.IsExisting).ToDictionary(m => m._Number);
		Dictionary<string, string> renamed = original.Columns.Where(m => columns.ContainsKey(m._Number)).ToDictionary(m => m.Name, m => columns[m._Number].Name, StringComparer.OrdinalIgnoreCase);
		IEnumerable<string> map(IEnumerable<string> names) => names.Select(m => renamed.TryGetValue(m, out string? n) ? n : m);

		Dictionary<string, MySqlBaseTableConstraint> current = _GetConstraints().Where(m => m.IsExisting).ToDictionary(m => m._OriginalName!);
		List<MySqlBaseTableConstraint> add = _GetConstraints().Where(m => !m.IsExisting).ToList();
		List<string> dropKeys = [], clauses = [];

		foreach(MySqlBaseTableConstraint i in original.ForeignKeys.Cast<MySqlBaseTableConstraint>().Concat(original.Checks).Concat(original.Uniques))
		{
			string name = i._OriginalName!;
			if(current.TryGetValue(name, out MySqlBaseTableConstraint? c) && (c._GetBody(m => m, _Quote) == i._GetBody(map, _Quote)))
			{
				if(string.IsNullOrWhiteSpace(c.Name) || (c.Name.Trim() == name)) { continue; }
				if(c is MySqlBaseUniqueConstraint)
				{
					clauses.Add("RENAME INDEX " + _Quote(name) + " TO " + _Quote(c.Name.Trim()));
					continue;
				}
			}

			switch(i)
			{
				case MySqlBaseForeignKey: dropKeys.Add("DROP FOREIGN KEY " + _Quote(name)); break;
				case MySqlBaseCheckConstraint: clauses.Add(_DropCheck(name)); break;
				default: clauses.Add("DROP INDEX " + _Quote(name)); break;
			}
			if(c is not null) { add.Add(c); }
		}
		if(dropKeys.Count > 0) { rval.Add(_Alter(versioned) + string.Join(", ", dropKeys)); }

		bool keyChanged = (!map(original.PrimaryKey).SequenceEqual(PrimaryKey, StringComparer.OrdinalIgnoreCase));
		if(keyChanged && (original.PrimaryKey.Count > 0)) { clauses.Add("DROP PRIMARY KEY"); }

		foreach(MySqlBaseColumnDefinition i in original.Columns.Where(m => !columns.ContainsKey(m._Number))) { clauses.Add("DROP COLUMN " + _Quote(i.Name)); }

		Dictionary<int, MySqlBaseColumnDefinition> old = original.Columns.ToDictionary(m => m._Number);
		List<int> order = original.Columns.Where(m => columns.ContainsKey(m._Number)).Select(m => m._Number).ToList();
		for(int i = 0; i < Columns.Count; i++)
		{
			MySqlBaseColumnDefinition column = Columns[i];
			string position = ((i == 0) ? " FIRST" : (" AFTER " + _Quote(Columns[i - 1].Name)));
			if(column.IsExisting && old.TryGetValue(column._Number, out MySqlBaseColumnDefinition? o))
			{
				int n = order.IndexOf(column._Number);
				bool moved = (n != i), changed = (o._ToSql(_Quote) != column._ToSql(_Quote));
				if(moved)
				{
					order.RemoveAt(n);
					order.Insert(i, column._Number);
				}
				if(moved || changed) { clauses.Add("CHANGE COLUMN " + _Quote(o.Name) + " " + column._ToSql(_Quote) + (moved ? position : string.Empty)); }
			}
			else
			{
				clauses.Add("ADD COLUMN " + column._ToSql(_Quote) + ((i < order.Count) ? position : string.Empty));
				order.Insert(i, 0);
			}
		}

		if(keyChanged && (PrimaryKey.Count > 0)) { clauses.Add("ADD PRIMARY KEY (" + MySqlBaseTableConstraint._Join(PrimaryKey, _Quote) + ")"); }
		foreach(MySqlBaseTableConstraint i in add.Where(m => m is not MySqlBaseForeignKey).OrderBy(m => (m is MySqlBaseUniqueConstraint) ? 0 : 1)) { clauses.Add("ADD " + i._ToSql(_Quote)); }
		if(clauses.Count > 0) { rval.Add(_Alter(versioned) + string.Join(",\n" + _INDENT, clauses)); }

		List<string> options = [];
		if((!string.IsNullOrWhiteSpace(Engine)) && (!string.Equals(Engine.Trim(), original.Engine, StringComparison.OrdinalIgnoreCase))) { options.Add("ENGINE = " + Engine.Trim()); }
		if((!string.IsNullOrWhiteSpace(Collation)) && (!string.Equals(Collation.Trim(), original.Collation, StringComparison.OrdinalIgnoreCase))) { options.Add("COLLATE = " + Collation.Trim()); }
		if(Comment != original.Comment) { options.Add("COMMENT = " + MySqlBaseCatalog._Literal(Comment ?? string.Empty)); }
		if(options.Count > 0) { rval.Add(_Alter(versioned) + string.Join(", ", options)); }

		List<string> addKeys = add.OfType<MySqlBaseForeignKey>().Select(m => "ADD " + m._ToSql(_Quote)).ToList();
		if(addKeys.Count > 0) { rval.Add(_Alter(versioned) + string.Join(",\n" + _INDENT, addKeys)); }

		if(IsSystemVersioned && (!original.IsSystemVersioned)) { rval.Add(_Alter(false) + "ADD SYSTEM VERSIONING"); }
		return rval;
	}
}
