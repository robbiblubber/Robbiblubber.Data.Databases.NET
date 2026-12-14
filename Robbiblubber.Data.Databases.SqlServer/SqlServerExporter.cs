namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class exports objects of a SQL Server database to an SQL script.</summary>
/// <remarks><para>The script consists of batches that end with <c>GO</c>, so SSMS, sqlcmd and Import… run it. The schemas come
///          first, then XML schema collections, alias types, table types and sequences, then tables, views, functions,
///          procedures and the other objects in the order of their dependencies (otherwise in the order of their creation),
///          then synonyms. The rows follow, then the values of identity columns and sequences, foreign keys, indexes, triggers,
///          permissions and extended properties, so the rows are loaded without foreign keys and triggers.</para>
///          <para>Tables are created with their primary keys, unique and check constraints and defaults; disabled constraints are
///          disabled again. Rows are written as <c>INSERT … VALUES</c> with literals, with <c>IDENTITY_INSERT</c> for identity
///          columns; computed columns, <c>rowversion</c> columns, columns that SQL Server generates (period columns of temporal
///          tables, ledger columns) and the internal columns of graph tables are left out. Values of CLR types are written as text
///          (<c>hierarchyid</c>), as WKT with their SRID (<c>geometry</c>, <c>geography</c>) or as their bytes. External tables and
///          edge tables are exported without rows. A history table whose system-versioned table is exported is created by
///          it and exported without rows.</para>
///          <para>Objects are created without owner and the schemas without <c>AUTHORIZATION</c>; the script runs as the user who
///          runs it. Modules are written as they are stored; the script sets <c>ANSI_NULLS</c> and <c>QUOTED_IDENTIFIER</c>
///          on.</para>
///          <para>If the database allows snapshot isolation, the rows are read in one snapshot transaction, so they are
///          consistent; otherwise each table is read on its own. The rows are ordered by the primary key or a unique key. They
///          are read on the catalog connection, so the catalog cannot be used while they are read.</para></remarks>
public sealed class SqlServerExporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Batch separator.</summary>
	private const string _GO = "GO\n";

	/// <summary>Order of XML schema collections.</summary>
	private const int _XML = 0;

	/// <summary>Order of alias types.</summary>
	private const int _ALIAS_TYPE = 1;

	/// <summary>Order of table types.</summary>
	private const int _TABLE_TYPE = 2;

	/// <summary>Order of sequences.</summary>
	private const int _SEQUENCE = 3;

	/// <summary>Order of tables, views, routines and other objects, which are ordered by their dependencies.</summary>
	private const int _OBJECT = 4;

	/// <summary>Order of synonyms.</summary>
	private const int _SYNONYM = 5;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly SqlServerCatalog _Catalog;

	/// <summary>Options.</summary>
	private readonly SqlServerExportOptions _Options;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the items.</param>
	/// <param name="options">Options.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not a SQL Server catalog.</exception>
	public SqlServerExporter(ICatalog catalog, SqlServerExportOptions options)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(options);

		_Catalog = ((catalog as SqlServerCatalog) ?? throw new ArgumentException("The catalog is not a SQL Server catalog.", nameof(catalog)));
		_Options = options;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the literal of a text.</summary>
	/// <param name="text">Text, NULL for NULL.</param>
	/// <returns>Returns NULL, a national string (<c>N'…'</c>), or for text with control characters an expression that adds
	///          them with <c>NCHAR</c>, such as <c>(CAST(N'a' AS nvarchar(max)) + NCHAR(10) + N'b')</c>.</returns>
	/// <remarks>Line breaks are written as <c>NCHAR</c>, so a change of the line endings of the script does not change the
	///          data.</remarks>
	internal static string _Text(string? text)
	{
		if(text is null) { return "NULL"; }
		if(!text.Any(m => m < ' ')) { return SqlServerCatalog._Literal(text); }

		List<string> parts = [];
		StringBuilder current = new();
		foreach(char i in text)
		{
			if(i >= ' ')
			{
				current.Append(i);
				continue;
			}
			if(current.Length > 0)
			{
				parts.Add(SqlServerCatalog._Literal(current.ToString()));
				current.Clear();
			}
			parts.Add("NCHAR(" + ((int) i).ToString(CultureInfo.InvariantCulture) + ")");
		}
		if(current.Length > 0) { parts.Add(SqlServerCatalog._Literal(current.ToString())); }

		parts[0] = ("CAST(" + parts[0] + " AS nvarchar(max))");
		return ("(" + string.Join(" + ", parts) + ")");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes text; its line breaks become the line breaks of the writer.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns a task.</returns>
	private static Task _WriteAsync(TextWriter writer, string text)
	{
		return writer.WriteAsync(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", writer.NewLine));
	}


	/// <summary>Writes statements, each as a batch of its own, and an empty line after them.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _WriteBatchesAsync(TextWriter writer, IEnumerable<string> statements)
	{
		bool any = false;
		foreach(string i in statements)
		{
			await _WriteAsync(writer, _Statement(i) + _GO).ConfigureAwait(false);
			any = true;
		}
		if(any) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }
	}


	/// <summary>Gets the text of a statement with a line break at the end; statements that need no semicolon (modules and
	///          comments) are left as they are, the others end with a semicolon.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement.</returns>
	private static string _Statement(string sql)
	{
		sql = sql.Replace("\r\n", "\n").TrimEnd();
		if(sql.EndsWith(';') || (SqlServerLanguage.Instance.Split(sql).Count != 1) || _IsComment(sql) || _IsModule(sql)) { return (sql + "\n"); }
		return (sql + ";\n");
	}


	/// <summary>Determines if a text only holds comments.</summary>
	/// <param name="sql">Text.</param>
	/// <returns>Returns TRUE if the text has no tokens but comments and white space.</returns>
	private static bool _IsComment(string sql)
	{
		return SqlServerLanguage.Instance.Tokenize(sql).All(m => m.Kind is SqlTokenKind.COMMENT or SqlTokenKind.WHITESPACE);
	}


	/// <summary>Determines if a statement creates a module (procedure, function, trigger, view), which keeps its text.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns TRUE for modules.</returns>
	private static bool _IsModule(string sql)
	{
		List<string> words = SqlServerLanguage.Instance.Tokenize(sql).Where(m => m.Kind is not (SqlTokenKind.COMMENT or SqlTokenKind.WHITESPACE)).Take(4)
															   .Select(m => m.GetText(sql).ToUpperInvariant()).ToList();
		if((words.Count < 2) || (words[0] != "CREATE")) { return false; }

		string kind = (((words.Count >= 4) && (words[1] == "OR") && (words[2] == "ALTER")) ? words[3] : words[1]);
		return (kind is "PROC" or "PROCEDURE" or "FUNCTION" or "TRIGGER" or "VIEW" or "RULE" or "DEFAULT");
	}


	/// <summary>Gets the DROP statements of a unit.</summary>
	/// <param name="unit">Unit.</param>
	/// <param name="histories">Names of the history tables of the units by the object IDs of their tables.</param>
	/// <returns>Returns the statements; empty if the object cannot be dropped.</returns>
	private static List<string> _GetDrops(_Unit unit, IReadOnlyDictionary<long, string> histories)
	{
		string name = unit.Name;
		switch(unit.Item)
		{
			case SqlServerTableItem table when (table.Kind == CatalogKind.Table):
				if(histories.TryGetValue(table.ObjectId, out string? history))
				{
					return ["IF OBJECTPROPERTY(OBJECT_ID(" + SqlServerCatalog._Literal(name) + "), N'TableTemporalType') = 2 ALTER TABLE " + name + " SET (SYSTEM_VERSIONING = OFF)",
							"DROP TABLE IF EXISTS " + name, "DROP TABLE IF EXISTS " + history];
				}
				return ["DROP TABLE IF EXISTS " + name];
			case SqlServerTableItem:
				return ["DROP VIEW IF EXISTS " + name];
			case SqlServerSynonymItem:
				return ["DROP SYNONYM IF EXISTS " + name];
			case SqlServerObjectItem obj:
				if(obj.Kind == CatalogKind.Sequence) { return ["DROP SEQUENCE IF EXISTS " + name]; }
				if(obj.Kind == CatalogKind.Procedure) { return ["DROP PROCEDURE IF EXISTS " + name]; }
				if(obj.Kind == CatalogKind.Function) { return ["DROP FUNCTION IF EXISTS " + name]; }
				if(obj.Kind == CatalogKind.UserDefinedType) { return ["DROP TYPE IF EXISTS " + name]; }
				return obj.ObjectType switch
				{
					"XML" => ["IF EXISTS (SELECT 1 FROM sys.xml_schema_collections x WHERE x.schema_id = SCHEMA_ID(" + SqlServerCatalog._Literal(obj.Schema ?? "dbo") + ") AND x.name = " +
							  SqlServerCatalog._Literal(obj.Name) + ") DROP XML SCHEMA COLLECTION " + name],
					"R" => ["DROP RULE IF EXISTS " + name],
					"D" => ["DROP DEFAULT IF EXISTS " + name],
					_ => []
				};
		}
		return [];
	}


	/// <summary>Orders the units by their dependencies, otherwise by their object IDs.</summary>
	/// <param name="units">Units.</param>
	/// <param name="dependencies">Dependencies: the object ID of the unit and of the unit it depends on.</param>
	/// <returns>Returns the units in the order of creation. A dependency cycle is broken at the unit with the fewest open
	///          dependencies, then the lowest object ID.</returns>
	private static List<_Unit> _Order(IReadOnlyCollection<_Unit> units, IEnumerable<(long Unit, long DependsOn)> dependencies)
	{
		Dictionary<long, _Unit> byId = units.ToDictionary(m => m.ObjectId!.Value);
		Dictionary<long, List<long>> dependents = new();
		Dictionary<long, int> open = units.ToDictionary(m => m.ObjectId!.Value, m => 0);

		foreach((long Unit, long DependsOn) i in dependencies.Distinct())
		{
			if((i.Unit == i.DependsOn) || (!byId.ContainsKey(i.Unit)) || (!byId.ContainsKey(i.DependsOn))) { continue; }
			if(!dependents.TryGetValue(i.DependsOn, out List<long>? list)) { dependents[i.DependsOn] = list = []; }
			list.Add(i.Unit);
			open[i.Unit]++;
		}

		List<_Unit> rval = new(units.Count);
		SortedSet<long> ready = new(open.Where(m => m.Value == 0).Select(m => m.Key));
		HashSet<long> done = new();
		while(rval.Count < units.Count)
		{
			if(ready.Count == 0) { ready.Add(open.Where(m => !done.Contains(m.Key)).OrderBy(m => m.Value).ThenBy(m => m.Key).First().Key); }

			long id = ready.Min;
			ready.Remove(id);
			if(!done.Add(id)) { continue; }
			rval.Add(byId[id]);

			if(!dependents.TryGetValue(id, out List<long>? list)) { continue; }
			foreach(long i in list)
			{
				if((--open[i] == 0) && (!done.Contains(i))) { ready.Add(i); }
			}
		}
		return rval;
	}


	/// <summary>Gets the plan of a column for reading its values.</summary>
	/// <param name="name">Name.</param>
	/// <param name="type">Name of the system type, or of the CLR type.</param>
	/// <param name="clr">Determines if the type is a CLR type.</param>
	/// <returns>Returns the plan.</returns>
	private static _Column _GetColumn(string name, string type, bool clr)
	{
		string q = SqlServerCatalog._Quote(name);
		static string raw(string?[] m) { return (m[0] ?? "NULL"); }
		static string text(string?[] m) { return _Text(m[0]); }

		switch(type.ToLowerInvariant())
		{
			case "bit" or "tinyint" or "smallint" or "int" or "bigint" or "decimal" or "numeric":
				return new(name, ["CONVERT(varchar(50), " + q + ")"], raw);
			case "money" or "smallmoney":
				return new(name, ["CONVERT(varchar(50), " + q + ", 2)"], raw);
			case "float" or "real":
				return new(name, ["CONVERT(varchar(50), " + q + ", 3)"], raw);
			case "binary" or "varbinary" or "image" or "timestamp":
				return new(name, ["CONVERT(varchar(max), CONVERT(varbinary(max), " + q + "), 1)"], raw);
			case "date" or "datetime" or "datetime2" or "smalldatetime" or "datetimeoffset":
				return new(name, ["CONVERT(varchar(50), " + q + ", 126)"], text);
			case "time":
				return new(name, ["CONVERT(varchar(50), " + q + ")"], text);
			case "uniqueidentifier":
				return new(name, ["CONVERT(char(36), " + q + ")"], text);
			case "hierarchyid":
				return new(name, [q + ".ToString()"], text);
			case "geometry" or "geography":
				string t = type.ToLowerInvariant();
				return new(name, ["CONVERT(varchar(11), " + q + ".STSrid)", q + ".ToString()"],
						   m => ((m[1] is null) ? "NULL" : (t + "::STGeomFromText(" + _Text(m[1]) + ", " + (m[0] ?? "0") + ")")));
			case "sql_variant":
				return new(name, ["CONVERT(varchar(128), SQL_VARIANT_PROPERTY(" + q + ", 'BaseType'))", "CONVERT(varchar(10), SQL_VARIANT_PROPERTY(" + q + ", 'Precision'))",
								  "CONVERT(varchar(10), SQL_VARIANT_PROPERTY(" + q + ", 'Scale'))", "CONVERT(varchar(10), SQL_VARIANT_PROPERTY(" + q + ", 'MaxLength'))",
								  "CASE WHEN CONVERT(varchar(128), SQL_VARIANT_PROPERTY(" + q + ", 'BaseType')) IN ('binary', 'varbinary') THEN CONVERT(nvarchar(max), " + q + ", 1) " +
								  "WHEN CONVERT(varchar(128), SQL_VARIANT_PROPERTY(" + q + ", 'BaseType')) IN ('date', 'datetime', 'datetime2', 'smalldatetime', 'datetimeoffset') " +
								  "THEN CONVERT(nvarchar(100), " + q + ", 126) WHEN CONVERT(varchar(128), SQL_VARIANT_PROPERTY(" + q + ", 'BaseType')) IN ('float', 'real') " +
								  "THEN CONVERT(nvarchar(100), CONVERT(float, " + q + "), 3) WHEN CONVERT(varchar(128), SQL_VARIANT_PROPERTY(" + q + ", 'BaseType')) IN ('money', 'smallmoney') " +
								  "THEN CONVERT(nvarchar(100), CONVERT(money, " + q + "), 2) ELSE CONVERT(nvarchar(4000), " + q + ") END"], _Variant);
		}
		if(clr) { return new(name, ["CONVERT(varchar(max), CONVERT(varbinary(max), " + q + "), 1)"], raw); }
		return new(name, ["CONVERT(nvarchar(max), " + q + ")"], text);
	}


	/// <summary>Gets the literal of a value of the type <c>sql_variant</c>.</summary>
	/// <param name="values">Base type, precision, scale, maximum length in bytes and the text of the value.</param>
	/// <returns>Returns the literal, cast to the base type and to <c>sql_variant</c>, so the rows of <c>VALUES</c> keep their
	///          types.</returns>
	private static string _Variant(string?[] values)
	{
		string? type = values[0], value = values[4];
		if((type is null) || (value is null)) { return "NULL"; }

		type = type.ToLowerInvariant();
		string literal = (type is "bit" or "tinyint" or "smallint" or "int" or "bigint" or "decimal" or "numeric" or "money" or "smallmoney" or "float" or "real" or "binary" or "varbinary")
						 ? value : _Text(value);
		int length = int.TryParse(values[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
		string spec = type switch
		{
			"decimal" or "numeric" => (type + "(" + values[1] + ", " + values[2] + ")"),
			"char" or "varchar" or "binary" or "varbinary" => (type + "(" + Math.Max(1, length).ToString(CultureInfo.InvariantCulture) + ")"),
			"nchar" or "nvarchar" => (type + "(" + Math.Max(1, length / 2).ToString(CultureInfo.InvariantCulture) + ")"),
			"datetime2" or "time" or "datetimeoffset" => (type + "(" + values[2] + ")"),
			_ => type
		};
		return ("CAST(CAST(" + literal + " AS " + spec + ") AS sql_variant)");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collects the units of the items of the options.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the database, the units and the exported schemas.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the items belong to more than one database.</exception>
	private async Task<(SqlServerDatabaseItem? Database, List<_Unit> Units, List<SqlServerSchemaItem> Schemas)> _CollectAsync(CancellationToken cancellationToken)
	{
		Dictionary<string, _Unit> rval = new(StringComparer.Ordinal);
		List<SqlServerSchemaItem> schemas = [];
		SqlServerDatabaseItem? database = null;

		void _Use(SqlServerDatabaseItem db)
		{
			if((database is not null) && (!ReferenceEquals(database, db)) && (database.Name != db.Name))
			{
				throw new InvalidOperationException("sqlserver:export.error.databases".LookUp("The objects of an export must belong to one database."));
			}
			database ??= db;
		}

		async Task _AddAsync(ICatalogItem item)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return; }

			switch(item)
			{
				case SqlServerSchemaItem schema:
					if(schema.IsSystemSchema) { break; }
					_Use(schema.Database);
					if(!schemas.Contains(schema)) { schemas.Add(schema); }
					foreach(ICatalogItem i in await schema.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { await _AddAsync(i); }
					break;
				case CatalogFolder folder:
					if(folder.Parent is not SqlServerSchemaItem && folder.Parent is not CatalogFolder) { break; }
					foreach(ICatalogItem i in await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { await _AddAsync(i); }
					break;
				case SqlServerTableItem table:
					_Use(table.Database);
					rval.TryAdd("o" + table.ObjectId.ToString(CultureInfo.InvariantCulture), new(table, table.LocalName, table.Schema.Name, table.ObjectId, _OBJECT));
					break;
				case SqlServerSynonymItem synonym:
					_Use(synonym.Database);
					rval.TryAdd("o" + synonym.ObjectId.ToString(CultureInfo.InvariantCulture), new(synonym, synonym.LocalName, synonym.Schema.Name, synonym.ObjectId, _SYNONYM));
					break;
				case SqlServerObjectItem obj when ((obj._Table is null) && (obj.Schema is not null) && (obj.Database is not null)):
					int order;
					if(obj.Kind == CatalogKind.Sequence) { order = _SEQUENCE; }
					else if(obj.Kind == CatalogKind.UserDefinedType) { order = _ALIAS_TYPE; }
					else if(obj.ObjectType == "XML") { order = _XML; }
					else if((obj.Kind == CatalogKind.Procedure) || (obj.Kind == CatalogKind.Function) || (obj.Kind == SqlServerKinds.Object)) { order = _OBJECT; }
					else { break; }

					_Use(obj.Database);
					string key = (((order == _OBJECT) || (order == _SEQUENCE)) && (obj.ObjectId is long id)) ? ("o" + id.ToString(CultureInfo.InvariantCulture))
																											 : ("t" + order.ToString(CultureInfo.InvariantCulture) + obj.LocalName);
					rval.TryAdd(key, new(obj, obj.LocalName, obj.Schema, (order == _OBJECT) ? obj.ObjectId : null, order));
					break;
			}
		}

		foreach(ICatalogItem i in _Options.Items) { await _AddAsync(i).ConfigureAwait(false); }
		return (database, rval.Values.Where(m => (m.Order != _OBJECT) || (m.ObjectId is not null)).ToList(), schemas);
	}


	/// <summary>Loads the statements of a unit.</summary>
	/// <param name="unit">Unit.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private async Task _LoadAsync(_Unit unit, CancellationToken cancellationToken)
	{
		if(unit.Item is SqlServerTableItem table)
		{
			if(await table._GetExportAsync(cancellationToken).ConfigureAwait(false) is not _SqlServerTableExport export)
			{
				unit.Create.Add("-- " + "sqlserver:export.nodefinition".LookUp("The definition of $name cannot be read.", ("name", unit.Name)));
				return;
			}
			unit.Create.Add(export.Create);
			unit.ForeignKeys.AddRange(export.ForeignKeys);
			unit.Indexes.AddRange(export.Indexes);
			unit.Triggers.AddRange(export.Triggers);
			return;
		}

		string? definition = await unit.Item.GetDefinitionAsync(cancellationToken).ConfigureAwait(false);
		if(string.IsNullOrWhiteSpace(definition) || _IsComment(definition))
		{
			unit.Create.Add(string.IsNullOrWhiteSpace(definition) ? ("-- " + "sqlserver:export.nodefinition".LookUp("The definition of $name cannot be read.", ("name", unit.Name)))
																  : ("-- " + unit.Name + ": " + definition.Trim().TrimStart('-').Trim()));
			return;
		}
		if((unit.Order == _ALIAS_TYPE) && definition.Contains(" AS TABLE", StringComparison.OrdinalIgnoreCase)) { unit.Order = _TABLE_TYPE; }
		unit.Create.Add(definition);
	}


	/// <summary>Reads the dependencies between the objects of a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the dependencies: the object and the object it depends on. Check and default constraints stand for their
	///          tables; triggers are left out, because they are created after the rows.</returns>
	private static async Task<List<(long Unit, long DependsOn)>> _ReadDependenciesAsync(SqlServerDatabaseItem database, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await database._QueryAsync("SELECT DISTINCT CASE WHEN o.type IN ('C', 'D') THEN o.parent_object_id ELSE d.referencing_id END, d.referenced_id " +
														  "FROM sys.sql_expression_dependencies d JOIN sys.objects o ON o.object_id = d.referencing_id " +
														  "WHERE d.referenced_id IS NOT NULL AND o.type NOT IN ('TR', 'TA')", cancellationToken).ConfigureAwait(false);
		return rows.Select(m => (SqlServerCatalog._Long(m[0]) ?? 0, SqlServerCatalog._Long(m[1]) ?? 0)).ToList();
	}


	/// <summary>Loads the columns of a table whose rows are exported.</summary>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns and if the identity column is one of them.</returns>
	private static async Task<(List<_Column> Columns, bool Identity)> _LoadColumnsAsync(SqlServerTableItem table, CancellationToken cancellationToken)
	{
		List<_SqlServerColumn> columns = await SqlServerColumnItem._ReadAsync(table.Database, table.ObjectId, cancellationToken).ConfigureAwait(false);
		Dictionary<string, (string Type, bool Clr)> types = (await table.Database._QueryAsync("SELECT c.name, CASE WHEN t.is_assembly_type = 1 THEN TYPE_NAME(c.user_type_id) " +
																							  "ELSE TYPE_NAME(c.system_type_id) END, t.is_assembly_type FROM sys.all_columns c " +
																							  "JOIN sys.types t ON t.user_type_id = c.user_type_id WHERE c.object_id = " +
																							  table.ObjectId.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false))
															 .ToDictionary(m => SqlServerCatalog._String(m[0])!, m => (SqlServerCatalog._String(m[1]) ?? "nvarchar", SqlServerCatalog._Bool(m[2])),
																		   StringComparer.Ordinal);
		List<_Column> rval = [];
		bool identity = false;
		foreach(_SqlServerColumn i in columns)
		{
			if(i.IsComputed || i.IsRowVersion || (i.GeneratedAlways != 0) || (i.GraphType is not null)) { continue; }
			(string Type, bool Clr) type = types.GetValueOrDefault(i.Name, ("nvarchar", false));
			if(type.Type.Equals("timestamp", StringComparison.OrdinalIgnoreCase)) { continue; }

			rval.Add(_GetColumn(i.Name, type.Type, type.Clr));
			identity |= i.IsIdentity;
		}
		return (rval, identity);
	}


	/// <summary>Reads the statements that set the values of the identity columns and of the sequences.</summary>
	/// <param name="database">Database.</param>
	/// <param name="units">Units.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements by object ID; values that have never been used are left out.</returns>
	private static async Task<Dictionary<long, string>> _ReadValuesAsync(SqlServerDatabaseItem database, IReadOnlyList<_Unit> units, CancellationToken cancellationToken)
	{
		Dictionary<long, string> rval = new();
		string ids = string.Join(", ", units.Where(m => m.Data || (m.Order == _SEQUENCE)).Select(m => m.Item switch
		{
			SqlServerTableItem t => t.ObjectId,
			SqlServerObjectItem o => (o.ObjectId ?? 0),
			_ => 0
		}).Where(m => m != 0).Select(m => m.ToString(CultureInfo.InvariantCulture)));
		if(ids.Length == 0) { return rval; }

		foreach(object?[] i in await database._QueryAsync("SELECT c.object_id, CONVERT(varchar(50), c.last_value), CONVERT(varchar(50), c.increment_value), " +
														  "CONVERT(varchar(50), CONVERT(decimal(38, 0), c.last_value) + CONVERT(decimal(38, 0), c.increment_value)), " +
														  "CASE WHEN EXISTS (SELECT 1 FROM sys.partitions p WHERE p.object_id = c.object_id AND p.index_id IN (0, 1) AND p.rows > 0) THEN 1 ELSE 0 END " +
														  "FROM sys.identity_columns c WHERE c.last_value IS NOT NULL AND c.object_id IN (" + ids + ")", cancellationToken).ConfigureAwait(false))
		{
			long id = SqlServerCatalog._Long(i[0]) ?? 0;
			if(units.FirstOrDefault(m => (m.Item is SqlServerTableItem t) && (t.ObjectId == id)) is not _Unit unit) { continue; }
			string value = (SqlServerCatalog._Bool(i[4]) ? SqlServerCatalog._String(i[1]) : SqlServerCatalog._String(i[3])) ?? "0";
			rval[id] = ("DBCC CHECKIDENT (" + SqlServerCatalog._Literal(unit.Name) + ", RESEED, " + value + ") WITH NO_INFOMSGS");
		}
		foreach(object?[] i in await database._QueryAsync("SELECT s.object_id, CONVERT(varchar(50), CONVERT(decimal(38, 0), s.current_value) + CONVERT(decimal(38, 0), s.increment)) " +
														  "FROM sys.sequences s WHERE s.last_used_value IS NOT NULL AND s.is_exhausted = 0 AND s.object_id IN (" + ids + ")",
														  cancellationToken).ConfigureAwait(false))
		{
			long id = SqlServerCatalog._Long(i[0]) ?? 0;
			if(units.FirstOrDefault(m => (m.Item is SqlServerObjectItem o) && (o.ObjectId == id)) is not _Unit unit) { continue; }
			rval[id] = ("ALTER SEQUENCE " + unit.Name + " RESTART WITH " + SqlServerCatalog._String(i[1]));
		}
		return rval;
	}


	/// <summary>Reads the permissions on the units, their columns and the exported schemas.</summary>
	/// <param name="database">Database.</param>
	/// <param name="units">Units.</param>
	/// <param name="schemas">Exported schemas.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements: schemas first, then the objects in the order of the units.</returns>
	private static async Task<List<string>> _ReadPermissionsAsync(SqlServerDatabaseItem database, IReadOnlyList<_Unit> units, IReadOnlyList<SqlServerSchemaItem> schemas,
																  CancellationToken cancellationToken)
	{
		List<object?[]> rows = await database._QueryAsync("SELECT p.class, p.major_id, COL_NAME(p.major_id, p.minor_id), USER_NAME(p.grantee_principal_id), p.permission_name, p.state " +
														  "FROM sys.database_permissions p WHERE p.class IN (1, 3) ORDER BY 1, 2, 3, 4, 5", cancellationToken).ConfigureAwait(false);
		List<string> rval = [];
		void _Add(string securable, IEnumerable<object?[]> permissions)
		{
			List<SqlServerPermission> list = permissions.Select(m => new SqlServerPermission(SqlServerCatalog._String(m[3]) ?? string.Empty, SqlServerCatalog._String(m[4]) ?? string.Empty,
																							 (SqlServerCatalog._String(m[5])?.Trim()) switch
																							 {
																								 "W" => SqlServerPermission.GRANT_WITH_GRANT_OPTION,
																								 "D" => SqlServerPermission.DENY,
																								 _ => SqlServerPermission.GRANT
																							 }))
														.Where(m => (m.Principal.Length > 0) && (m.Permission.Length > 0)).ToList();
			rval.AddRange(SqlServerPermission._GetStatementsOn(securable, [], list));
		}

		foreach(SqlServerSchemaItem i in schemas)
		{
			_Add("SCHEMA::" + SqlServerCatalog._Quote(i.Name), rows.Where(m => (SqlServerCatalog._Long(m[0]) == 3) && (SqlServerCatalog._Long(m[1]) == i.SchemaId)));
		}
		foreach(_Unit i in units)
		{
			long? id = i.Item switch { SqlServerTableItem t => t.ObjectId, SqlServerSynonymItem s => s.ObjectId, SqlServerObjectItem o => o.ObjectId, _ => null };
			if(id is null) { continue; }

			foreach(IGrouping<string?, object?[]> j in rows.Where(m => (SqlServerCatalog._Long(m[0]) == 1) && (SqlServerCatalog._Long(m[1]) == id)).GroupBy(m => SqlServerCatalog._String(m[2])))
			{
				_Add("OBJECT::" + i.Name + ((j.Key is null) ? string.Empty : (" (" + SqlServerCatalog._Quote(j.Key) + ")")), j);
			}
		}
		return rval;
	}


	/// <summary>Reads the extended properties of the units and their columns.</summary>
	/// <param name="database">Database.</param>
	/// <param name="units">Units.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements (<c>sp_addextendedproperty</c>) in the order of the units.</returns>
	private static async Task<List<string>> _ReadExtendedPropertiesAsync(SqlServerDatabaseItem database, IReadOnlyList<_Unit> units, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await database._QueryAsync("SELECT p.major_id, COL_NAME(p.major_id, p.minor_id), p.name, CONVERT(nvarchar(4000), p.value) FROM sys.extended_properties p " +
														  "WHERE p.class = 1 ORDER BY 1, p.minor_id, 3", cancellationToken).ConfigureAwait(false);
		List<string> rval = [];
		foreach(_Unit i in units)
		{
			(long? id, string? type) = i.Item switch
			{
				SqlServerTableItem t => ((long?) t.ObjectId, ((t.Kind == CatalogKind.Table) ? "TABLE" : "VIEW")),
				SqlServerSynonymItem s => (s.ObjectId, "SYNONYM"),
				SqlServerObjectItem o when (o.Kind == CatalogKind.Procedure) => (o.ObjectId, "PROCEDURE"),
				SqlServerObjectItem o when (o.Kind == CatalogKind.Function) => (o.ObjectId, "FUNCTION"),
				SqlServerObjectItem o when (o.Kind == CatalogKind.Sequence) => (o.ObjectId, "SEQUENCE"),
				_ => (null, null)
			};
			if((id is null) || (type is null)) { continue; }

			foreach(object?[] j in rows.Where(m => SqlServerCatalog._Long(m[0]) == id))
			{
				string? column = SqlServerCatalog._String(j[1]), value = SqlServerCatalog._String(j[3]);
				string literal = _Text(value);
				bool simple = (!literal.StartsWith('('));
				string text = ("EXEC sys.sp_addextendedproperty @name = " + SqlServerCatalog._Literal(SqlServerCatalog._String(j[2]) ?? string.Empty) + ", @value = " + (simple ? literal : "@v") +
							   ", @level0type = N'SCHEMA', @level0name = " + SqlServerCatalog._Literal(i.Schema) + ", @level1type = N'" + type + "', @level1name = " +
							   SqlServerCatalog._Literal(i.Item.Name) + ((column is null) ? string.Empty : (", @level2type = N'COLUMN', @level2name = " + SqlServerCatalog._Literal(column))));
				rval.Add(simple ? text : ("DECLARE @v sql_variant = " + literal + ";\n" + text));
			}
		}
		return rval;
	}


	/// <summary>Writes the rows of a table.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="unit">Table.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows.</returns>
	private async Task<long> _WriteRowsAsync(DbConnection connection, SqlServerDatabaseItem database, _Unit unit, TextWriter writer, CancellationToken cancellationToken)
	{
		if(unit.Columns.Count == 0) { return 0; }

		string table = unit.Name;
		string insert = ("INSERT INTO " + table + " (" + string.Join(", ", unit.Columns.Select(m => SqlServerCatalog._Quote(m.Name))) + ") VALUES");
		int perInsert = Math.Clamp(_Options.RowsPerInsert, 1, SqlServerExportOptions.MAX_ROWS_PER_INSERT);
		long rval = 0;

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = database._Wrap("SELECT " + string.Join(", ", unit.Columns.SelectMany(m => m.Expressions)) + " FROM " + table +
										 ((unit.Key.Count == 0) ? string.Empty : (" ORDER BY " + string.Join(", ", unit.Key.Select(SqlServerCatalog._Quote)))));
		cmd.CommandTimeout = 0;

		await using DbDataReader rd = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		StringBuilder text = new();
		while(await rd.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			text.Clear();
			if(rval == 0)
			{
				text.Append("-- " + "sqlserver:export.comment.rows".LookUp("Rows of $name", ("name", table)) + "\n");
				if(unit.Identity) { text.Append("SET IDENTITY_INSERT " + table + " ON;\n" + _GO); }
			}
			text.Append(((rval % perInsert) == 0) ? (insert + "\n    (") : ",\n    (");

			int field = 0;
			for(int i = 0; i < unit.Columns.Count; i++)
			{
				_Column column = unit.Columns[i];
				string?[] values = new string?[column.Expressions.Count];
				for(int j = 0; j < values.Length; j++, field++) { values[j] = (rd.IsDBNull(field) ? null : Convert.ToString(rd.GetValue(field), CultureInfo.InvariantCulture)); }

				if(i > 0) { text.Append(", "); }
				text.Append(column.Format(values));
			}
			text.Append(')');
			rval++;
			if((rval % perInsert) == 0) { text.Append(";\n" + _GO); }

			await _WriteAsync(writer, text.ToString()).ConfigureAwait(false);
		}

		if(rval == 0) { return 0; }
		if((rval % perInsert) != 0) { await _WriteAsync(writer, ";\n" + _GO).ConfigureAwait(false); }
		if(unit.Identity) { await _WriteAsync(writer, "SET IDENTITY_INSERT " + table + " OFF;\n" + _GO).ConfigureAwait(false); }
		await _WriteAsync(writer, "\n").ConfigureAwait(false);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get { return _Catalog; }
	}


	/// <summary>Gets the options.</summary>
	public SqlServerExportOptions Options
	{
		get { return _Options; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the export as an SQL script.</summary>
	/// <param name="writer">Writer; lines end with its <see cref="TextWriter.NewLine"/>.</param>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the items belong to more than one database.</exception>
	public async Task WriteScriptAsync(TextWriter writer, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(writer);

		(SqlServerDatabaseItem? database, List<_Unit> units, List<SqlServerSchemaItem> exportedSchemas) = await _CollectAsync(cancellationToken).ConfigureAwait(false);
		bool structure = _Options.Structure;

		await _WriteAsync(writer, "-- " + "sqlserver:export.header".LookUp("SQL Server export of database $name", ("name", database?.Name ?? string.Empty)) + "\n").ConfigureAwait(false);
		await _WriteAsync(writer, "-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\n\n").ConfigureAwait(false);
		await _WriteAsync(writer, "SET ANSI_NULLS ON;\nSET QUOTED_IDENTIFIER ON;\nSET NOCOUNT ON;\n").ConfigureAwait(false);
		if(_Options.Transaction) { await _WriteAsync(writer, "SET XACT_ABORT ON;\nBEGIN TRANSACTION;\n").ConfigureAwait(false); }
		await _WriteAsync(writer, _GO + "\n").ConfigureAwait(false);

		if(database is null)
		{
			if(_Options.Transaction) { await _WriteAsync(writer, "COMMIT TRANSACTION;\n" + _GO).ConfigureAwait(false); }
			await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
			return;
		}

		// history tables of exported system-versioned tables are created by their tables
		Dictionary<long, string> histories = new();
		foreach(SqlServerTableItem i in units.Select(m => m.Item).OfType<SqlServerTableItem>().Where(m => (m.TemporalType == 2) && (m.HistoryTableId is not null)))
		{
			object?[]? h = (await database._QueryAsync("SELECT SCHEMA_NAME(o.schema_id), o.name FROM sys.objects o WHERE o.object_id = " +
													   i.HistoryTableId!.Value.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
			if(h is not null) { histories[i.ObjectId] = SqlServerCatalog._Qualify(SqlServerCatalog._String(h[0])!, SqlServerCatalog._String(h[1])!); }
		}
		HashSet<long> historyIds = units.Select(m => m.Item).OfType<SqlServerTableItem>().Where(m => histories.ContainsKey(m.ObjectId)).Select(m => m.HistoryTableId!.Value).ToHashSet();
		units.RemoveAll(m => (m.Item is SqlServerTableItem t) && historyIds.Contains(t.ObjectId));

		foreach(_Unit i in units.OrderBy(m => m.Name, StringComparer.Ordinal))
		{
			progress?.Report("sqlserver:export.progress.read".LookUp("Reading $name…", ("name", i.Name)));
			await _LoadAsync(i, cancellationToken).ConfigureAwait(false);
			if((i.Item is SqlServerTableItem t) && (t.Kind == CatalogKind.Table) && (!t.IsExternal) && (!t.IsEdge) && _Options.Data)
			{
				(i.Columns, i.Identity) = await _LoadColumnsAsync(t, cancellationToken).ConfigureAwait(false);
				i.Key = [.. await t.GetKeyColumnsAsync(cancellationToken).ConfigureAwait(false)];
				i.Data = true;
			}
		}

		List<_Unit> objects = _Order(units.Where(m => m.Order == _OBJECT).ToList(), await _ReadDependenciesAsync(database, cancellationToken).ConfigureAwait(false));
		List<_Unit> order = [.. units.Where(m => m.Order < _OBJECT).OrderBy(m => m.Order).ThenBy(m => m.Name, StringComparer.Ordinal), .. objects,
							 .. units.Where(m => m.Order == _SYNONYM).OrderBy(m => m.Name, StringComparer.Ordinal)];
		Dictionary<long, string> values = (_Options.Data ? await _ReadValuesAsync(database, order, cancellationToken).ConfigureAwait(false) : new());
		List<string> permissions = ((structure && _Options.Permissions) ? await _ReadPermissionsAsync(database, order, exportedSchemas, cancellationToken).ConfigureAwait(false) : []);
		List<string> properties = ((structure && _Options.ExtendedProperties) ? await _ReadExtendedPropertiesAsync(database, order, cancellationToken).ConfigureAwait(false) : []);

		if(structure)
		{
			if(_Options.Drop)
			{
				List<string> drops = [];
				string tables = string.Join(", ", order.Select(m => m.Item).OfType<SqlServerTableItem>().Where(m => m.Kind == CatalogKind.Table)
													   .Select(m => m.ObjectId.ToString(CultureInfo.InvariantCulture)));
				if(tables.Length > 0)
				{
					foreach(object?[] i in await database._QueryAsync("SELECT SCHEMA_NAME(f.schema_id), f.name, SCHEMA_NAME(t.schema_id), t.name FROM sys.foreign_keys f " +
																	  "JOIN sys.objects t ON t.object_id = f.parent_object_id WHERE f.parent_object_id IN (" + tables + ") " +
																	  "ORDER BY 3, 4, 2", cancellationToken).ConfigureAwait(false))
					{
						string schema = SqlServerCatalog._String(i[0])!, name = SqlServerCatalog._String(i[1])!;
						drops.Add("IF OBJECT_ID(" + SqlServerCatalog._Literal(SqlServerCatalog._Qualify(schema, name)) + ", N'F') IS NOT NULL ALTER TABLE " +
								  SqlServerCatalog._Qualify(SqlServerCatalog._String(i[2])!, SqlServerCatalog._String(i[3])!) + " DROP CONSTRAINT " + SqlServerCatalog._Quote(name));
					}
				}
				drops.AddRange(order.AsEnumerable().Reverse().SelectMany(m => _GetDrops(m, histories)));
				await _WriteBatchesAsync(writer, drops).ConfigureAwait(false);
			}

			await _WriteBatchesAsync(writer, order.Select(m => m.Schema).Concat(exportedSchemas.Select(m => m.Name)).Distinct(StringComparer.Ordinal)
												  .Where(m => !string.Equals(m, "dbo", StringComparison.OrdinalIgnoreCase)).OrderBy(m => m, StringComparer.Ordinal)
												  .Select(m => "IF SCHEMA_ID(" + SqlServerCatalog._Literal(m) + ") IS NULL EXEC(" + SqlServerCatalog._Literal("CREATE SCHEMA " + SqlServerCatalog._Quote(m)) + ")"))
					.ConfigureAwait(false);
			foreach(_Unit i in order)
			{
				cancellationToken.ThrowIfCancellationRequested();
				await _WriteBatchesAsync(writer, i.Create).ConfigureAwait(false);
			}
		}

		if(_Options.Data)
		{
			await _Catalog.UseConnectionAsync(async (connection, n) =>
			{
				bool snapshot = SqlServerCatalog._Bool((await SqlServerCatalog._ReadAsync(connection, "SELECT snapshot_isolation_state FROM sys.databases WHERE name = " +
																										SqlServerCatalog._Literal(database.Name), n).ConfigureAwait(false)).FirstOrDefault()?[0]);
				if(snapshot) { await SqlServerCatalog._ExecuteAsync(connection, "SET TRANSACTION ISOLATION LEVEL SNAPSHOT; BEGIN TRANSACTION", n).ConfigureAwait(false); }
				try
				{
					foreach(_Unit i in order.Where(m => m.Data))
					{
						n.ThrowIfCancellationRequested();
						progress?.Report("sqlserver:export.progress".LookUp("Exporting $name…", ("name", i.Name)));
						await _WriteRowsAsync(connection, database, i, writer, n).ConfigureAwait(false);
					}
				}
				finally
				{
					if(snapshot)
					{
						await SqlServerCatalog._ExecuteAsync(connection, "IF @@TRANCOUNT > 0 COMMIT TRANSACTION; SET TRANSACTION ISOLATION LEVEL READ COMMITTED", CancellationToken.None)
											  .ConfigureAwait(false);
					}
				}
			}, cancellationToken).ConfigureAwait(false);

			await _WriteBatchesAsync(writer, order.Select(m => m.Item switch { SqlServerTableItem t => t.ObjectId, SqlServerObjectItem o => (o.ObjectId ?? 0), _ => 0 })
												  .Where(values.ContainsKey).Select(m => values[m])).ConfigureAwait(false);
		}

		if(structure)
		{
			await _WriteBatchesAsync(writer, order.SelectMany(m => m.ForeignKeys)).ConfigureAwait(false);
			if(_Options.Indexes) { await _WriteBatchesAsync(writer, order.SelectMany(m => m.Indexes)).ConfigureAwait(false); }
			if(_Options.Triggers) { await _WriteBatchesAsync(writer, order.SelectMany(m => m.Triggers)).ConfigureAwait(false); }
			await _WriteBatchesAsync(writer, permissions).ConfigureAwait(false);
			await _WriteBatchesAsync(writer, properties).ConfigureAwait(false);
		}

		if(_Options.Transaction) { await _WriteAsync(writer, "COMMIT TRANSACTION;\n" + _GO).ConfigureAwait(false); }
		await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the export as an SQL script.</summary>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the script; lines end with <c>\n</c>.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the items belong to more than one database.</exception>
	public async Task<string> GetScriptAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		using StringWriter rval = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		await WriteScriptAsync(rval, progress, cancellationToken).ConfigureAwait(false);

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Column                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes how the values of a column are read and written.</summary>
	/// <param name="name">Name.</param>
	/// <param name="expressions">Expressions of the query that read the value as text.</param>
	/// <param name="format">Function that gets the literal from the texts of the expressions.</param>
	private sealed class _Column(string name, IReadOnlyList<string> expressions, Func<string?[], string> format)
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the name.</summary>
		public string Name
		{
			get;
		} = name;


		/// <summary>Gets the expressions of the query.</summary>
		public IReadOnlyList<string> Expressions
		{
			get;
		} = expressions;


		/// <summary>Gets the function that gets the literal.</summary>
		public Func<string?[], string> Format
		{
			get;
		} = format;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Unit                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes an exported object with its statements.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name as statements in the database use it: with the schema.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="objectId">Object ID of the objects that are ordered by their dependencies, otherwise NULL.</param>
	/// <param name="order">Order of the kind of object.</param>
	private sealed class _Unit(ICatalogItem item, string name, string schema, long? objectId, int order)
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the item.</summary>
		public ICatalogItem Item
		{
			get;
		} = item;


		/// <summary>Gets the name with the schema.</summary>
		public string Name
		{
			get;
		} = name;


		/// <summary>Gets the schema.</summary>
		public string Schema
		{
			get;
		} = schema;


		/// <summary>Gets the object ID of objects that are ordered by their dependencies.</summary>
		public long? ObjectId
		{
			get;
		} = objectId;


		/// <summary>Gets or sets the order of the kind of object.</summary>
		public int Order
		{
			get; set;
		} = order;


		/// <summary>Gets or sets if the rows are exported.</summary>
		public bool Data
		{
			get; set;
		}


		/// <summary>Gets or sets the columns whose values are exported.</summary>
		public List<_Column> Columns
		{
			get; set;
		} = [];


		/// <summary>Gets or sets the columns of the primary key or of a unique key, which order the rows; empty for none.</summary>
		public List<string> Key
		{
			get; set;
		} = [];


		/// <summary>Gets or sets if the identity column is one of <see cref="Columns"/>.</summary>
		public bool Identity
		{
			get; set;
		}


		/// <summary>Gets the statements that create the object.</summary>
		public List<string> Create
		{
			get;
		} = [];


		/// <summary>Gets the statements that add foreign keys.</summary>
		public List<string> ForeignKeys
		{
			get;
		} = [];


		/// <summary>Gets the statements that create indexes.</summary>
		public List<string> Indexes
		{
			get;
		} = [];


		/// <summary>Gets the statements that create and disable triggers.</summary>
		public List<string> Triggers
		{
			get;
		} = [];
	}
}
