namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class represents a table or view of a catalog of the MySQL family.</summary>
/// <remarks><para>Tables have folders for columns, constraints, indexes, triggers and the tables and views that refer to them;
///          partitioned tables also for their partitions. Views have folders for their columns and, on MySQL, for the tables and
///          views they use and the views that use them; MariaDB does not record which tables a view uses.</para>
///          <para>The definition is <c>SHOW CREATE TABLE</c> or <c>SHOW CREATE VIEW</c>, followed by the triggers of the table.</para>
///          <para>MySQL reports defaults in <c>information_schema</c> without quotes and expressions without parentheses, MariaDB as
///          they are written in SQL; <see cref="IColumnItem.Default"/> is written as in SQL for both.</para></remarks>
public sealed class MySqlBaseTableItem: CatalogItemBase, ITableItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Query of the key columns of a table: constraint name, type, column, referenced database, table and column.</summary>
	private const string _KEY_COLUMNS = "SELECT k.CONSTRAINT_NAME, c.CONSTRAINT_TYPE, k.COLUMN_NAME, k.REFERENCED_TABLE_SCHEMA, k.REFERENCED_TABLE_NAME, k.REFERENCED_COLUMN_NAME " +
										"FROM information_schema.KEY_COLUMN_USAGE k JOIN information_schema.TABLE_CONSTRAINTS c ON c.CONSTRAINT_SCHEMA = k.CONSTRAINT_SCHEMA " +
										"AND c.TABLE_SCHEMA = k.TABLE_SCHEMA AND c.TABLE_NAME = k.TABLE_NAME AND c.CONSTRAINT_NAME = k.CONSTRAINT_NAME " +
										"WHERE k.TABLE_SCHEMA = @d AND k.TABLE_NAME = @t ORDER BY k.CONSTRAINT_NAME, k.ORDINAL_POSITION";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Numeric data types, whose defaults are written without quotes.</summary>
	private static readonly HashSet<string> _NumericTypes = new(["tinyint", "smallint", "mediumint", "int", "integer", "bigint", "decimal", "numeric", "dec", "fixed",
																 "float", "double", "real", "year"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Pattern of defaults that are written without parentheses: the current time.</summary>
	private static readonly Regex _TimeDefault = new(@"^(CURRENT_TIMESTAMP|NOW|LOCALTIME|LOCALTIMESTAMP)(\(\d*\))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the columns.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Folder of the constraints, NULL for views.</summary>
	private readonly CatalogFolder? _Constraints;

	/// <summary>Folder of the indexes, NULL for views.</summary>
	private readonly CatalogFolder? _Indexes;

	/// <summary>Folder of the triggers, NULL for views.</summary>
	private readonly CatalogFolder? _Triggers;

	/// <summary>Folder of the partitions, NULL for views; it is only shown for partitioned tables.</summary>
	private readonly CatalogFolder? _Partitions;

	/// <summary>Folder of the used tables and views, NULL for tables and if the server does not record them.</summary>
	private readonly CatalogFolder? _Uses;

	/// <summary>Folder of the tables and views that refer to this one, NULL for views if the server does not record them.</summary>
	private readonly CatalogFolder? _ReferencedBy;

	/// <summary>Determines if the table has foreign keys.</summary>
	private readonly bool _ForeignKeys;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="tableType">Column <c>TABLE_TYPE</c> of <c>information_schema.TABLES</c>, for example <c>BASE TABLE</c>.</param>
	/// <param name="foreignKeys">Determines if the table has foreign keys.</param>
	/// <param name="flags">Flags.</param>
	internal MySqlBaseTableItem(MySqlBaseCatalog catalog, ICatalogItem parent, string database, string name, string tableType, bool foreignKeys, CatalogItemFlag flags):
								base(catalog, parent, name, _GetKind(tableType), true, flags)
	{
		Database = database;
		TableType = tableType;
		_ForeignKeys = foreignKeys;

		bool view = (Kind == CatalogKind.View);
		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		if(!view)
		{
			_Constraints = new(catalog, this, "databases:folder.constraints", "Constraints", _LoadConstraintsAsync, contentKind: CatalogKind.Constraint);
			_Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index);
			_Triggers = new(catalog, this, "databases:folder.triggers", "Triggers", _LoadTriggersAsync, contentKind: CatalogKind.Trigger);
			_Partitions = new(catalog, this, "mysqlbase:folder.partitions", "Partitions", _LoadPartitionsAsync, contentKind: MySqlBaseKinds.Partition);
		}
		if(view && catalog.Features.SupportsViewTableUsage)
		{
			_Uses = new(catalog, this, "databases:folder.uses", "Uses", _LoadUsesAsync, contentKind: CatalogKind.Reference);
		}
		if((!view) || catalog.Features.SupportsViewTableUsage)
		{
			_ReferencedBy = new(catalog, this, "databases:folder.referencedby", "Referenced by", _LoadReferencedByAsync, contentKind: CatalogKind.Reference);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of a table type.</summary>
	/// <param name="tableType">Column <c>TABLE_TYPE</c> of <c>information_schema.TABLES</c>.</param>
	/// <returns>Returns <see cref="CatalogKind.View"/> for views and the tables of <c>information_schema</c>,
	///          <see cref="CatalogKind.Sequence"/> for sequences, otherwise <see cref="CatalogKind.Table"/>.</returns>
	internal static CatalogKind _GetKind(string tableType)
	{
		return tableType switch
		{
			"VIEW" or "SYSTEM VIEW" => CatalogKind.View,
			"SEQUENCE" => CatalogKind.Sequence,
			_ => CatalogKind.Table
		};
	}


	/// <summary>Gets the default of a column as it is written in SQL.</summary>
	/// <param name="features">Features of the server.</param>
	/// <param name="columnDefault">Column <c>COLUMN_DEFAULT</c> of <c>information_schema.COLUMNS</c>.</param>
	/// <param name="dataType">Column <c>DATA_TYPE</c>.</param>
	/// <param name="extra">Column <c>EXTRA</c>.</param>
	/// <returns>Returns the default, NULL for none.</returns>
	/// <remarks><para>MariaDB reports the default as it is written in SQL, and <c>NULL</c> for <c>DEFAULT NULL</c>, which is no
	///          default.</para>
	///          <para>MySQL reports literals without quotes and expressions (<c>DEFAULT_GENERATED</c> in <c>EXTRA</c>) without
	///          parentheses and with backslashes before quotes. Texts and dates are quoted; expressions other than the current
	///          time are put in parentheses.</para></remarks>
	internal static string? _GetDefault(MySqlBaseServerFeatures features, string? columnDefault, string dataType, string extra)
	{
		if(columnDefault is null) { return null; }

		if(features.Flavor == MySqlBaseFlavor.MARIADB) { return ((columnDefault == "NULL") ? null : columnDefault); }

		if(extra.Contains("DEFAULT_GENERATED", StringComparison.OrdinalIgnoreCase))
		{
			string expression = MySqlBaseCatalog._Unescape(columnDefault)!;
			return (_TimeDefault.IsMatch(expression) ? expression : ("(" + expression + ")"));
		}
		if(dataType.Equals("bit", StringComparison.OrdinalIgnoreCase)) { return columnDefault; }
		if(_NumericTypes.Contains(dataType) && double.TryParse(columnDefault, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) { return columnDefault; }
		return MySqlBaseCatalog._Literal(columnDefault);
	}


	/// <summary>Removes the parentheses around a whole expression, as MySQL writes CHECK conditions.</summary>
	/// <param name="expression">Expression.</param>
	/// <returns>Returns the expression without the outer parentheses.</returns>
	internal static string _StripParentheses(string expression)
	{
		expression = expression.Trim();
		if((expression.Length < 2) || (expression[0] != '(') || (expression[^1] != ')')) { return expression; }

		int depth = 0;
		char quote = '\0';
		for(int i = 0; i < expression.Length; i++)
		{
			char c = expression[i];
			if(quote != '\0')
			{
				if(c == '\\') { i++; }
				else if(c == quote) { quote = '\0'; }
				continue;
			}

			if(c is '\'' or '"' or '`') { quote = c; }
			else if(c == '(') { depth++; }
			else if((c == ')') && (--depth == 0) && (i < expression.Length - 1)) { return expression; }
		}
		return expression[1..^1].Trim();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the line of an index from <c>SHOW CREATE TABLE</c>.</summary>
	/// <param name="createTable">Result of <c>SHOW CREATE TABLE</c>.</param>
	/// <param name="name">Name of the index.</param>
	/// <returns>Returns the line, NULL if there is none.</returns>
	private static string? _GetIndexLine(string? createTable, string name)
	{
		if(name == "PRIMARY") { return MySqlBaseCatalog._GetCreateLine(createTable, "PRIMARY KEY "); }

		foreach(string i in new[] { "KEY ", "UNIQUE KEY ", "FULLTEXT KEY ", "SPATIAL KEY ", "VECTOR KEY ", "VECTOR INDEX " })
		{
			if(MySqlBaseCatalog._GetCreateLine(createTable, i + MySqlBaseCatalog._Backtick(name) + " ") is string rval) { return rval; }
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		MySqlBaseServerFeatures features = Catalog.Features;
		List<List<object?[]>> sets = await Catalog._QuerySetsAsync("SELECT COLUMN_NAME, COLUMN_DEFAULT, IS_NULLABLE, DATA_TYPE, COLUMN_TYPE, CHARACTER_SET_NAME, COLLATION_NAME, " +
																   "EXTRA, COLUMN_COMMENT, GENERATION_EXPRESSION FROM information_schema.COLUMNS " +
																   "WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t ORDER BY ORDINAL_POSITION; " + _KEY_COLUMNS,
																   cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);
		List<object?[]> keys = sets[1];
		Dictionary<string, int> counts = keys.GroupBy(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty).ToDictionary(m => m.Key, m => m.Count(), StringComparer.Ordinal);

		List<ICatalogItem> rval = new();
		foreach(object?[] i in sets[0])
		{
			string name = MySqlBaseCatalog._String(i[0])!, extra = (MySqlBaseCatalog._String(i[7]) ?? string.Empty);
			CatalogItemFlag flags = CatalogItemFlag.NONE;
			string? refTable = null, refColumn = null;

			foreach(object?[] k in keys)
			{
				if(!string.Equals(MySqlBaseCatalog._String(k[2]), name, StringComparison.OrdinalIgnoreCase)) { continue; }

				switch(MySqlBaseCatalog._String(k[1]))
				{
					case "PRIMARY KEY": flags |= CatalogItemFlag.PRIMARY_KEY; break;
					case "UNIQUE": if(counts[MySqlBaseCatalog._String(k[0]) ?? string.Empty] == 1) { flags |= CatalogItemFlag.UNIQUE; } break;
					case "FOREIGN KEY":
						flags |= CatalogItemFlag.FOREIGN_KEY;
						if(refTable is null)
						{
							refTable = Catalog._Qualify(MySqlBaseCatalog._String(k[3]) ?? Database, MySqlBaseCatalog._String(k[4]) ?? string.Empty);
							refColumn = MySqlBaseCatalog._String(k[5]);
						}
						break;
				}
			}
			if(MySqlBaseCatalog._String(i[2]) == "NO") { flags |= CatalogItemFlag.NOT_NULL; }

			string generated = (extra.Contains("STORED GENERATED", StringComparison.OrdinalIgnoreCase) ? "STORED" :
								(extra.Contains("VIRTUAL GENERATED", StringComparison.OrdinalIgnoreCase) ? "VIRTUAL" : string.Empty));
			if((generated.Length > 0) || extra.Contains("auto_increment", StringComparison.OrdinalIgnoreCase)) { flags |= CatalogItemFlag.GENERATED; }

			string? @default = ((generated.Length > 0) ? MySqlBaseCatalog._Unescape(MySqlBaseCatalog._String(i[9]))
													   : _GetDefault(features, MySqlBaseCatalog._String(i[1]), MySqlBaseCatalog._String(i[3]) ?? string.Empty, extra));
			rval.Add(new MySqlBaseColumnItem(Catalog, folder, this, name, rval.Count + 1, (MySqlBaseCatalog._String(i[4]) ?? string.Empty), @default, flags, extra, generated,
											 MySqlBaseCatalog._String(i[5]), MySqlBaseCatalog._String(i[6]), MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(i[8])),
											 refTable, refColumn));
		}
		return rval;
	}


	/// <summary>Loads the constraints.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the constraints: primary key, UNIQUE constraints, foreign keys and CHECK constraints, each by name.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadConstraintsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		MySqlBaseServerFeatures features = Catalog.Features;
		string checks = (!features.SupportsCheckConstraints) ? "SELECT NULL, NULL, NULL FROM DUAL WHERE FALSE" :
						(features.CheckConstraintsHaveTableName ? "SELECT CONSTRAINT_NAME, CHECK_CLAUSE, LEVEL FROM information_schema.CHECK_CONSTRAINTS " +
																  "WHERE CONSTRAINT_SCHEMA = @d AND TABLE_NAME = @t"
																: "SELECT k.CONSTRAINT_NAME, k.CHECK_CLAUSE, NULL FROM information_schema.CHECK_CONSTRAINTS k " +
																  "JOIN information_schema.TABLE_CONSTRAINTS c ON c.CONSTRAINT_SCHEMA = k.CONSTRAINT_SCHEMA AND c.CONSTRAINT_NAME = k.CONSTRAINT_NAME " +
																  "WHERE c.TABLE_SCHEMA = @d AND c.TABLE_NAME = @t AND c.CONSTRAINT_TYPE = 'CHECK'");
		List<List<object?[]>> sets = await Catalog._QuerySetsAsync("SELECT CONSTRAINT_NAME, CONSTRAINT_TYPE, " + (features.SupportsNotEnforcedConstraints ? "ENFORCED" : "NULL") +
																   " FROM information_schema.TABLE_CONSTRAINTS WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t; " + _KEY_COLUMNS + "; " +
																   "SELECT CONSTRAINT_NAME, UPDATE_RULE, DELETE_RULE FROM information_schema.REFERENTIAL_CONSTRAINTS " +
																   "WHERE CONSTRAINT_SCHEMA = @d AND TABLE_NAME = @t; " + checks,
																   cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);

		List<(CatalogConstraintType Type, ICatalogItem Item)> rval = new();
		foreach(object?[] i in sets[0])
		{
			string name = MySqlBaseCatalog._String(i[0])!;
			CatalogConstraintType type;
			switch(MySqlBaseCatalog._String(i[1]))
			{
				case "PRIMARY KEY": type = CatalogConstraintType.PRIMARY_KEY; break;
				case "UNIQUE": type = CatalogConstraintType.UNIQUE; break;
				case "FOREIGN KEY": type = CatalogConstraintType.FOREIGN_KEY; break;
				case "CHECK": type = CatalogConstraintType.CHECK; break;
				default: continue;
			}

			List<object?[]> keys = sets[1].Where(m => string.Equals(MySqlBaseCatalog._String(m[0]), name, StringComparison.Ordinal)).ToList();
			List<string> columns = keys.Select(m => MySqlBaseCatalog._String(m[2]) ?? string.Empty).ToList();
			string? refTable = null, expression = null;
			List<string> refColumns = new();
			List<CatalogProperty> props = new();

			if(type == CatalogConstraintType.FOREIGN_KEY)
			{
				object?[]? key = keys.FirstOrDefault();
				if(key is not null) { refTable = Catalog._Qualify(MySqlBaseCatalog._String(key[3]) ?? Database, MySqlBaseCatalog._String(key[4]) ?? string.Empty); }
				refColumns = keys.Select(m => MySqlBaseCatalog._String(m[5]) ?? string.Empty).ToList();

				object?[]? rule = sets[2].FirstOrDefault(m => string.Equals(MySqlBaseCatalog._String(m[0]), name, StringComparison.Ordinal));
				props.Add(new CatalogProperty("onupdate", "mysqlbase:property.onupdate".LookUp("On update"), MySqlBaseCatalog._String(rule?[1])));
				props.Add(new CatalogProperty("ondelete", "mysqlbase:property.ondelete".LookUp("On delete"), MySqlBaseCatalog._String(rule?[2])));
			}
			else if(type == CatalogConstraintType.CHECK)
			{
				object?[]? check = sets[3].FirstOrDefault(m => string.Equals(MySqlBaseCatalog._String(m[0]), name, StringComparison.Ordinal));
				expression = ((check is null) ? null : _StripParentheses(MySqlBaseCatalog._Unescape(MySqlBaseCatalog._String(check[1])) ?? string.Empty));
				if(MySqlBaseCatalog._String(check?[2]) is string level) { props.Add(new CatalogProperty("level", "mysqlbase:property.level".LookUp("Declared with"), level)); }
			}
			if(i[2] is not null) { props.Add(new CatalogProperty("enforced", "mysqlbase:property.enforced".LookUp("Enforced"), MySqlBaseCatalog._Bool(i[2]))); }

			rval.Add((type, new MySqlBaseConstraintItem(Catalog, folder, this, name, type, columns, refTable, refColumns, expression, props)));
		}
		return rval.OrderBy(m => m.Type switch { CatalogConstraintType.PRIMARY_KEY => 0, CatalogConstraintType.UNIQUE => 1, CatalogConstraintType.FOREIGN_KEY => 2, _ => 3 })
				   .ThenBy(m => m.Item.Name, StringComparer.Ordinal).Select(m => m.Item).ToList();
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes, the primary key first; invisible (MySQL) and ignored (MariaDB) indexes have the flag
	///          <see cref="CatalogItemFlag.INVALID"/>.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		MySqlBaseServerFeatures features = Catalog.Features;
		string visible = (features.SupportsInvisibleIndexes ? "IS_VISIBLE = 'YES'" : (features.SupportsIgnoredIndexes ? "IGNORED = 'NO'" : "1"));
		List<object?[]> rows = await Catalog._QueryAsync("SELECT INDEX_NAME, NON_UNIQUE, COLUMN_NAME, SUB_PART, COLLATION, INDEX_TYPE, INDEX_COMMENT, " + visible + ", " +
														 (features.SupportsFunctionalIndexes ? "EXPRESSION" : "NULL") + " FROM information_schema.STATISTICS " +
														 "WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t ORDER BY INDEX_NAME = 'PRIMARY' DESC, INDEX_NAME, SEQ_IN_INDEX",
														 cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(IGrouping<string, object?[]> i in rows.GroupBy(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty))
		{
			object?[] head = i.First();
			string name = i.Key, type = (MySqlBaseCatalog._String(head[5]) ?? string.Empty);
			bool primary = (name == "PRIMARY"), unique = (!MySqlBaseCatalog._Bool(head[1])), on = MySqlBaseCatalog._Bool(head[7]);
			List<string> columns = i.Select(m => ((MySqlBaseCatalog._String(m[8]) is string expression) ? MySqlBaseCatalog._Unescape(expression)!
																										 : MySqlBaseCatalog._Backtick(MySqlBaseCatalog._String(m[2]) ?? string.Empty)) +
												 ((m[3] is null) ? string.Empty : ("(" + MySqlBaseCatalog._String(m[3]) + ")")) +
												 ((MySqlBaseCatalog._String(m[4]) == "D") ? " DESC" : string.Empty)).ToList();
			CatalogItemFlag flags = ((unique ? CatalogItemFlag.UNIQUE : CatalogItemFlag.NONE) | (primary ? CatalogItemFlag.PRIMARY_KEY : CatalogItemFlag.NONE) |
									 (on ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID) | (Flags & CatalogItemFlag.SYSTEM));
			string fallback = ((primary ? "PRIMARY KEY" : ((unique ? "UNIQUE " : ((type is "FULLTEXT" or "SPATIAL") ? (type + " ") : string.Empty)) + "KEY " + MySqlBaseCatalog._Backtick(name))) +
							   " (" + string.Join(", ", columns) + ")");

			List<CatalogProperty> props = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
										   new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", columns)),
										   new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), unique),
										   new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), primary),
										   new CatalogProperty("indextype", "mysqlbase:property.indextype".LookUp("Index type"), type)];
			if(features.SupportsInvisibleIndexes) { props.Add(new CatalogProperty("visible", "mysqlbase:property.visible".LookUp("Visible"), on)); }
			else if(features.SupportsIgnoredIndexes) { props.Add(new CatalogProperty("ignored", "mysqlbase:property.ignored".LookUp("Ignored"), !on)); }
			props.Add(new CatalogProperty("comment", "mysqlbase:property.comment".LookUp("Comment"), MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(head[6]))));

			rval.Add(new MySqlBaseObjectItem(Catalog, folder, CatalogKind.Index, Database, name, (QualifiedName + "." + Catalog._Quote(name)), flags,
											 async m => "ALTER TABLE " + QualifiedName + "\n    ADD " + (_GetIndexLine(await _GetCreateTableAsync(m).ConfigureAwait(false), name) ?? fallback) + ";\n",
											 m => Task.FromResult<IReadOnlyList<CatalogProperty>>(props)));
		}
		return rval;
	}


	/// <summary>Loads the triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT TRIGGER_NAME, ACTION_TIMING, EVENT_MANIPULATION, ACTION_ORDER, DEFINER, CREATED FROM information_schema.TRIGGERS " +
														 "WHERE TRIGGER_SCHEMA = @d AND EVENT_OBJECT_TABLE = @t ORDER BY TRIGGER_NAME",
														 cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = MySqlBaseCatalog._String(i[0])!, qualified = Catalog._Qualify(Database, name);
			List<CatalogProperty> props = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
										   new CatalogProperty("timing", "mysqlbase:property.timing".LookUp("Timing"), MySqlBaseCatalog._String(i[1])),
										   new CatalogProperty("event", "mysqlbase:property.event".LookUp("Event"), MySqlBaseCatalog._String(i[2])),
										   new CatalogProperty("order", "mysqlbase:property.order".LookUp("Order"), MySqlBaseCatalog._Long(i[3])),
										   new CatalogProperty("definer", "mysqlbase:property.definer".LookUp("Definer"), MySqlBaseCatalog._String(i[4])),
										   new CatalogProperty("created", "mysqlbase:property.created".LookUp("Created"), i[5])];

			rval.Add(new MySqlBaseObjectItem(Catalog, folder, CatalogKind.Trigger, Database, name, qualified, (Flags & CatalogItemFlag.SYSTEM),
											 async m => ((await Catalog._ShowCreateAsync("TRIGGER", qualified, 2, m).ConfigureAwait(false)) is string sql) ? MySqlBaseCatalog._Statement(sql) : null,
											 m => Task.FromResult<IReadOnlyList<CatalogProperty>>(props)));
		}
		return rval;
	}


	/// <summary>Loads the partitions.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the partitions; subpartitions are a property of their partition.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPartitionsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT PARTITION_NAME, SUBPARTITION_NAME, PARTITION_METHOD, SUBPARTITION_METHOD, PARTITION_EXPRESSION, SUBPARTITION_EXPRESSION, " +
														 "PARTITION_DESCRIPTION, TABLE_ROWS, DATA_LENGTH, INDEX_LENGTH, PARTITION_COMMENT FROM information_schema.PARTITIONS " +
														 "WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t AND PARTITION_NAME IS NOT NULL " +
														 "ORDER BY PARTITION_ORDINAL_POSITION, SUBPARTITION_ORDINAL_POSITION",
														 cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(IGrouping<string, object?[]> i in rows.GroupBy(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty))
		{
			object?[] head = i.First();
			string name = i.Key, method = (MySqlBaseCatalog._String(head[2]) ?? string.Empty);
			string? values = MySqlBaseCatalog._String(head[6]), comment = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(head[10]));
			List<string> subpartitions = i.Select(m => MySqlBaseCatalog._String(m[1])).OfType<string>().ToList();

			StringBuilder sql = new StringBuilder("PARTITION ").Append(MySqlBaseCatalog._Backtick(name));
			if(method.StartsWith("RANGE", StringComparison.OrdinalIgnoreCase) && (values is not null))
			{
				sql.Append(" VALUES LESS THAN ").Append((values == "MAXVALUE") ? values : ("(" + values + ")"));
			}
			else if(method.StartsWith("LIST", StringComparison.OrdinalIgnoreCase) && (values is not null)) { sql.Append(" VALUES IN (").Append(values).Append(')'); }
			if(comment is not null) { sql.Append(" COMMENT ").Append(MySqlBaseCatalog._Literal(comment)); }
			string definition = ("/* PARTITION BY " + method + " (" + MySqlBaseCatalog._String(head[4]) + ") */\n" + sql.ToString() + "\n");

			List<CatalogProperty> props = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
										   new CatalogProperty("method", "mysqlbase:property.method".LookUp("Method"), method),
										   new CatalogProperty("expression", "mysqlbase:property.expression".LookUp("Expression"), MySqlBaseCatalog._String(head[4])),
										   new CatalogProperty("values", "mysqlbase:property.values".LookUp("Values"), values),
										   new CatalogProperty("rows", "mysqlbase:property.rows".LookUp("Rows (estimated)"), i.Sum(m => MySqlBaseCatalog._Long(m[7]) ?? 0)),
										   new CatalogProperty("size", "databases:property.size".LookUp("Size (bytes)"), i.Sum(m => (MySqlBaseCatalog._Long(m[8]) ?? 0) + (MySqlBaseCatalog._Long(m[9]) ?? 0)))];
			if(subpartitions.Count > 0)
			{
				props.Add(new CatalogProperty("subpartitions", "mysqlbase:property.subpartitions".LookUp("Subpartitions"),
											  MySqlBaseCatalog._String(head[3]) + " (" + MySqlBaseCatalog._String(head[5]) + "): " + string.Join(", ", subpartitions)));
			}
			props.Add(new CatalogProperty("comment", "mysqlbase:property.comment".LookUp("Comment"), comment));

			rval.Add(new MySqlBaseObjectItem(Catalog, folder, MySqlBaseKinds.Partition, Database, name, (QualifiedName + "." + Catalog._Quote(name)), (Flags & CatalogItemFlag.SYSTEM),
											 definition, props) { _PartitionMethod = method });
		}
		return rval;
	}


	/// <summary>Loads the tables and views that a view uses (MySQL).</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadUsesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT u.TABLE_SCHEMA, u.TABLE_NAME, t.TABLE_TYPE FROM information_schema.VIEW_TABLE_USAGE u " +
														 "LEFT JOIN information_schema.TABLES t ON t.TABLE_SCHEMA = u.TABLE_SCHEMA AND t.TABLE_NAME = u.TABLE_NAME " +
														 "WHERE u.VIEW_SCHEMA = @d AND u.VIEW_NAME = @t ORDER BY 1, 2", cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);
		return rows.Select(m => (ICatalogItem) new MySqlBaseReferenceItem(Catalog, folder, MySqlBaseCatalog._String(m[0])!, MySqlBaseCatalog._String(m[1])!,
																		  _GetKind(MySqlBaseCatalog._String(m[2]) ?? string.Empty))).ToList();
	}


	/// <summary>Loads the views that use the table or view (MySQL) and the tables that refer to it with foreign keys.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references, the views first.</returns>
	/// <remarks>The foreign keys are searched in all databases; on MariaDB this reads the definitions of all tables of the server.</remarks>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadReferencedByAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		bool views = Catalog.Features.SupportsViewTableUsage, tables = (Kind == CatalogKind.Table);
		List<List<object?[]>> sets = await Catalog._QuerySetsAsync((views ? "SELECT VIEW_SCHEMA, VIEW_NAME FROM information_schema.VIEW_TABLE_USAGE WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t ORDER BY 1, 2"
																		  : "SELECT NULL, NULL FROM DUAL WHERE FALSE") + "; " +
																   (tables ? "SELECT TABLE_SCHEMA, TABLE_NAME, CONSTRAINT_NAME, COLUMN_NAME FROM information_schema.KEY_COLUMN_USAGE " +
																			 "WHERE REFERENCED_TABLE_SCHEMA = @d AND REFERENCED_TABLE_NAME = @t ORDER BY 1, 2, 3, ORDINAL_POSITION"
																		   : "SELECT NULL, NULL, NULL, NULL FROM DUAL WHERE FALSE"),
																   cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);

		List<ICatalogItem> rval = sets[0].Select(m => (ICatalogItem) new MySqlBaseReferenceItem(Catalog, folder, MySqlBaseCatalog._String(m[0])!, MySqlBaseCatalog._String(m[1])!,
																								CatalogKind.View)).ToList();
		foreach(IGrouping<(string?, string?, string?), object?[]> i in sets[1].GroupBy(m => (MySqlBaseCatalog._String(m[0]), MySqlBaseCatalog._String(m[1]), MySqlBaseCatalog._String(m[2]))))
		{
			rval.Add(new MySqlBaseReferenceItem(Catalog, folder, i.Key.Item1!, i.Key.Item2!, CatalogKind.Table, i.Key.Item3,
												i.Select(m => MySqlBaseCatalog._String(m[3]) ?? string.Empty).ToList()));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the result of <c>SHOW CREATE TABLE</c>.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statement, NULL if the table no longer exists.</returns>
	internal Task<string?> _GetCreateTableAsync(CancellationToken cancellationToken)
	{
		return Catalog._ShowCreateAsync("TABLE", QualifiedName, 1, cancellationToken);
	}


	/// <summary>Finds a trigger of the table.</summary>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the trigger, NULL if it has not been found.</returns>
	internal async ValueTask<ICatalogItem?> _FindTriggerAsync(string name, CancellationToken cancellationToken)
	{
		if(_Triggers is null) { return null; }
		return (await _Triggers.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new MySqlBaseCatalog Catalog
	{
		get { return (MySqlBaseCatalog) base.Catalog; }
	}


	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the column <c>TABLE_TYPE</c> of <c>information_schema.TABLES</c>: <c>BASE TABLE</c>, <c>VIEW</c>,
	///          <c>SYSTEM VIEW</c> or, on MariaDB, <c>SYSTEM VERSIONED</c>.</summary>
	public string TableType
	{
		get;
	}


	/// <summary>Gets if the table is system-versioned (MariaDB): it keeps old versions of its rows.</summary>
	public bool IsSystemVersioned
	{
		get { return (TableType == "SYSTEM VERSIONED"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify(Database, Name); }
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
		_Partitions?.Invalidate();
		_Uses?.Invalidate();
		_ReferencedBy?.Invalidate();
	}


	/// <inheritdoc/>
	/// <remarks>Tables and views are dropped ("Drop"). Tables are also truncated (system-versioned tables of MariaDB delete their
	///          history instead), analyzed, optimized and checked. System tables have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MySqlBaseActions._ForTable(this);
	}


	/// <inheritdoc/>
	/// <remarks>The folder of the partitions is only shown for partitioned tables.</remarks>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [_Columns];
		if(_Constraints is not null) { rval.Add(_Constraints); }
		if(_Indexes is not null) { rval.Add(_Indexes); }
		if(_Triggers is not null) { rval.Add(_Triggers); }
		if(_Partitions is not null)
		{
			object? count = (await Catalog._QueryAsync("SELECT COUNT(*) FROM information_schema.PARTITIONS WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t AND PARTITION_NAME IS NOT NULL",
													   cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false))[0][0];
			if((MySqlBaseCatalog._Long(count) ?? 0) > 0) { rval.Add(_Partitions); }
		}
		if(_Uses is not null) { rval.Add(_Uses); }
		if(_ReferencedBy is not null) { rval.Add(_ReferencedBy); }
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>SHOW CREATE TABLE</c>, followed by the triggers of the table, or <c>SHOW CREATE VIEW</c>.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Catalog.UseConnectionAsync<string?>(async (m, n) =>
		{
			bool view = (Kind == CatalogKind.View);
			object?[]? row = (await MySqlBaseCatalog._ReadAsync(m, "SHOW CREATE " + (view ? "VIEW " : "TABLE ") + QualifiedName, n).ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return null; }

			StringBuilder rval = new StringBuilder(MySqlBaseCatalog._String(row[1])?.Trim()).Append(";\n");
			if(view) { return rval.ToString(); }

			List<object?[]> triggers = await MySqlBaseCatalog._ReadAsync(m, "SELECT TRIGGER_NAME FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA = @d AND EVENT_OBJECT_TABLE = @t " +
																			"ORDER BY ACTION_TIMING = 'AFTER', EVENT_MANIPULATION, ACTION_ORDER", n, ("d", Database), ("t", Name)).ConfigureAwait(false);
			foreach(object?[] i in triggers)
			{
				object?[]? trigger = (await MySqlBaseCatalog._ReadAsync(m, "SHOW CREATE TRIGGER " + Catalog._Qualify(Database, MySqlBaseCatalog._String(i[0])!), n).ConfigureAwait(false)).FirstOrDefault();
				if((trigger is not null) && (MySqlBaseCatalog._String(trigger[2]) is string sql)) { rval.Append('\n').Append(MySqlBaseCatalog._Statement(sql)); }
			}
			return rval.ToString();
		}, cancellationToken);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		if(Kind == CatalogKind.View)
		{
			object?[]? view = (await Catalog._QueryAsync("SELECT CHECK_OPTION, IS_UPDATABLE, DEFINER, SECURITY_TYPE FROM information_schema.VIEWS WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t",
														 cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false)).FirstOrDefault();
			List<CatalogProperty> props = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), Kind.Text)];
			if(view is not null)
			{
				props.Add(new CatalogProperty("updatable", "mysqlbase:property.updatable".LookUp("Updatable"), MySqlBaseCatalog._Bool(view[1])));
				props.Add(new CatalogProperty("checkoption", "mysqlbase:property.checkoption".LookUp("Check option"), MySqlBaseCatalog._String(view[0])));
				props.Add(new CatalogProperty("definer", "mysqlbase:property.definer".LookUp("Definer"), MySqlBaseCatalog._String(view[2])));
				props.Add(new CatalogProperty("security", "mysqlbase:property.security".LookUp("Security"), MySqlBaseCatalog._String(view[3])));
			}
			return props;
		}

		object?[]? row = (await Catalog._QueryAsync("SELECT ENGINE, ROW_FORMAT, TABLE_ROWS, DATA_LENGTH, INDEX_LENGTH, AUTO_INCREMENT, CREATE_TIME, UPDATE_TIME, TABLE_COLLATION, " +
													"CREATE_OPTIONS, TABLE_COMMENT FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t",
													cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return []; }

		long? data = MySqlBaseCatalog._Long(row[3]), index = MySqlBaseCatalog._Long(row[4]);
		List<CatalogProperty> rval = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), Kind.Text),
									  new CatalogProperty("engine", "mysqlbase:property.engine".LookUp("Engine"), MySqlBaseCatalog._String(row[0])),
									  new CatalogProperty("rows", "mysqlbase:property.rows".LookUp("Rows (estimated)"), MySqlBaseCatalog._Long(row[2])),
									  new CatalogProperty("size", "databases:property.size".LookUp("Size (bytes)"), (((data is null) && (index is null)) ? null : ((data ?? 0) + (index ?? 0)))),
									  new CatalogProperty("datalength", "mysqlbase:property.datalength".LookUp("Data (bytes)"), data),
									  new CatalogProperty("indexlength", "mysqlbase:property.indexlength".LookUp("Indexes (bytes)"), index),
									  new CatalogProperty("autoincrement", "mysqlbase:property.nextautoincrement".LookUp("Next auto increment value"), MySqlBaseCatalog._Long(row[5])),
									  new CatalogProperty("rowformat", "mysqlbase:property.rowformat".LookUp("Row format"), MySqlBaseCatalog._String(row[1])),
									  new CatalogProperty("collation", "mysqlbase:property.collation".LookUp("Collation"), MySqlBaseCatalog._String(row[8])),
									  new CatalogProperty("created", "mysqlbase:property.created".LookUp("Created"), row[6]),
									  new CatalogProperty("updated", "mysqlbase:property.updated".LookUp("Last data change"), row[7]),
									  new CatalogProperty("options", "mysqlbase:property.options".LookUp("Options"), MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[9])))];
		if(Catalog.Features.SupportsSystemVersioning)
		{
			rval.Add(new CatalogProperty("systemversioning", "mysqlbase:property.systemversioning".LookUp("System versioning"), IsSystemVersioned));
		}
		rval.Add(new CatalogProperty("comment", "mysqlbase:property.comment".LookUp("Comment"), MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[10]))));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables are updatable; views are not.</remarks>
	public bool IsUpdatable
	{
		get { return (Kind == CatalogKind.Table); }
	}


	/// <inheritdoc/>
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
	/// <remarks>Returns the columns of the primary key, otherwise those of the unique index with the fewest columns whose columns are
	///          all NOT NULL and that has neither prefix lengths nor expressions. Tables without such a key and views return an empty
	///          list.</remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		if(Kind != CatalogKind.Table) { return []; }

		List<object?[]> rows = await Catalog._QueryAsync("SELECT s.INDEX_NAME, s.COLUMN_NAME, s.SUB_PART, c.IS_NULLABLE FROM information_schema.STATISTICS s " +
														 "LEFT JOIN information_schema.COLUMNS c ON c.TABLE_SCHEMA = s.TABLE_SCHEMA AND c.TABLE_NAME = s.TABLE_NAME AND c.COLUMN_NAME = s.COLUMN_NAME " +
														 "WHERE s.TABLE_SCHEMA = @d AND s.TABLE_NAME = @t AND s.NON_UNIQUE = 0 ORDER BY s.INDEX_NAME = 'PRIMARY' DESC, s.INDEX_NAME, s.SEQ_IN_INDEX",
														 cancellationToken, ("d", Database), ("t", Name)).ConfigureAwait(false);
		List<string>? rval = null;
		foreach(IGrouping<string, object?[]> i in rows.GroupBy(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty))
		{
			if(i.Key == "PRIMARY") { return i.Select(m => MySqlBaseCatalog._String(m[1]) ?? string.Empty).ToList(); }
			if(i.Any(m => (m[1] is null) || (m[2] is not null) || (MySqlBaseCatalog._String(m[3]) != "NO"))) { continue; }
			if((rval is null) || (i.Count() < rval.Count)) { rval = i.Select(m => MySqlBaseCatalog._String(m[1])!).ToList(); }
		}
		return (rval ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables and views are renamed with <c>RENAME TABLE</c> in their database; system tables cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return !Flags.HasFlag(CatalogItemFlag.SYSTEM); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_MySqlBaseActions._GetRenameStatements(this, name, m => "RENAME TABLE " + QualifiedName + " TO " + Catalog._Quote(Database) + "." + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _MySqlBaseActions._RenameAsync(this, name, cancellationToken);
	}
}
