namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using Robbiblubber.Localization;



/// <summary>This class describes a table of SQL Server with its columns, keys, UNIQUE and CHECK constraints and foreign keys,
///          for the table editor.</summary>
/// <remarks><para>A new table is created with <c>CREATE TABLE</c>. An existing table is changed with <c>ALTER TABLE</c> and
///          <c>sp_rename</c>; SQL Server cannot change the order of columns, so new columns are added at the end.</para>
///          <para>Memory-optimized, external, graph, ledger and FileTables, history tables of system-versioned tables and the tables
///          of SQL Server are read-only.</para></remarks>
public sealed class SqlServerTableDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	public SqlServerTableDefinition(string? database, string schema, string name)
	{
		Database = database;
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the primary key in the database, NULL if the table has none.</summary>
	internal string? _OriginalPrimaryKeyName
	{
		get; set;
	}


	/// <summary>Gets or sets if SQL Server has chosen the name of the primary key.</summary>
	internal bool _IsPrimaryKeySystemNamed
	{
		get; set;
	}


	/// <summary>Gets or sets the storage of the table when it is not the default filegroup, for example <c>ps_year (year)</c>;
	///          NULL for the default filegroup. A clustered key that is created again is created there.</summary>
	internal string? _Storage
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the comment (the extended property <c>MS_Description</c>), NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets the columns in their order.</summary>
	public List<SqlServerColumnDefinition> Columns
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the columns of the primary key in their order, empty for no primary key.</summary>
	public List<string> PrimaryKey
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the name of the primary key, NULL to let SQL Server choose one.</summary>
	public string? PrimaryKeyName
	{
		get; set;
	}


	/// <summary>Gets or sets if the index of the primary key is clustered: it holds the rows of the table in the order of the
	///          key.</summary>
	public bool PrimaryKeyClustered
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the UNIQUE constraints.</summary>
	public List<SqlServerUniqueConstraint> Uniques
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the CHECK constraints.</summary>
	public List<SqlServerCheckConstraint> Checks
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the foreign keys.</summary>
	public List<SqlServerForeignKey> ForeignKeys
	{
		get; set;
	} = [];


	/// <summary>Gets if the table is system-versioned (temporal); its period columns are maintained by SQL Server.</summary>
	public bool IsSystemVersioned
	{
		get; private set;
	}


	/// <summary>Gets why the table cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new table with an identity column <c>id</c> as primary key.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the definition.</returns>
	public static SqlServerTableDefinition CreateNew(string? database, string schema, string name)
	{
		SqlServerTableDefinition rval = new(database, schema, name);
		rval.Columns.Add(new SqlServerColumnDefinition("id", "int") { IsNotNull = true, Identity = "1, 1" });
		rval.PrimaryKey.Add("id");
		return rval;
	}


	/// <summary>Reads the definition of a table from the database.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such table.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerTableDefinition?> LoadAsync(ICatalog catalog, string? database, string schema, string name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		_SqlServerSession session = await c._GetSessionAsync(cancellationToken).ConfigureAwait(false);
		string id = ("OBJECT_ID(" + SqlServerCatalog._Literal(SqlServerCatalog._Qualify(schema, name)) + ")");
		object?[]? row = (await c._QueryAsync(database, "SELECT t.object_id, t.name, t.temporal_type, t.is_memory_optimized, t.is_external, t.is_node, t.is_edge, " +
														(session.Has2022 ? "t.ledger_type" : "0") + ", t.is_filetable, t.is_ms_shipped, CAST(p.value AS nvarchar(4000)), ds.name, ds.type, pc.name, " +
														"CAST(DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS nvarchar(128)), (SELECT f.name FROM sys.filegroups f WHERE f.is_default = 1) FROM sys.tables t " +
														"LEFT JOIN sys.extended_properties p ON p.class = 1 AND p.major_id = t.object_id AND p.minor_id = 0 AND p.name = 'MS_Description' " +
														"LEFT JOIN sys.indexes i ON i.object_id = t.object_id AND i.index_id IN (0, 1) LEFT JOIN sys.data_spaces ds ON ds.data_space_id = i.data_space_id " +
														"LEFT JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.partition_ordinal = 1 " +
														"LEFT JOIN sys.columns pc ON pc.object_id = ic.object_id AND pc.column_id = ic.column_id WHERE t.object_id = " + id,
											  cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }
		if(await c._GetDatabaseAsync(database, cancellationToken).ConfigureAwait(false) is not SqlServerDatabaseItem db) { return null; }

		long objectId = (SqlServerCatalog._Long(row[0]) ?? 0);
		string oid = objectId.ToString(CultureInfo.InvariantCulture);
		long temporal = (SqlServerCatalog._Long(row[2]) ?? 0), ledger = (SqlServerCatalog._Long(row[7]) ?? 0);
		string? collation = SqlServerCatalog._String(row[14]);
		SqlServerTableDefinition rval = new(database, schema, SqlServerCatalog._String(row[1]) ?? name)
		{
			Comment = SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(row[10])),
			IsSystemVersioned = (temporal == 2),
			ReadOnlyReason = (SqlServerCatalog._Bool(row[9]) ? "sqlserver:table.readonly.system".LookUp("The table belongs to SQL Server.")
							  : (temporal == 1) ? "sqlserver:table.readonly.history".LookUp("The table is the history table of a system-versioned table; it changes with that table.")
							  : SqlServerCatalog._Bool(row[3]) ? "sqlserver:table.readonly.memory".LookUp("Memory-optimized tables cannot be changed with the editor; change them with a script.")
							  : SqlServerCatalog._Bool(row[4]) ? "sqlserver:table.readonly.external".LookUp("External tables cannot be changed with the editor; change them with a script.")
							  : (SqlServerCatalog._Bool(row[5]) || SqlServerCatalog._Bool(row[6])) ? "sqlserver:table.readonly.graph".LookUp("Graph tables cannot be changed with the editor; change them with a script.")
							  : (ledger != 0) ? "sqlserver:table.readonly.ledger".LookUp("Ledger tables cannot be changed with the editor; change them with a script.")
							  : SqlServerCatalog._Bool(row[8]) ? "sqlserver:table.readonly.filetable".LookUp("FileTables cannot be changed with the editor; change them with a script.")
							  : null)
		};
		if(SqlServerCatalog._String(row[11]) is string space)
		{
			if(SqlServerCatalog._String(row[12])?.Trim() == "PS") { rval._Storage = (SqlServerCatalog._Quote(space) + " (" + SqlServerCatalog._Quote(SqlServerCatalog._String(row[13]) ?? string.Empty) + ")"); }
			else if(!string.Equals(space, SqlServerCatalog._String(row[15]), StringComparison.OrdinalIgnoreCase)) { rval._Storage = SqlServerCatalog._Quote(space); }
		}

		foreach(_SqlServerColumn i in await SqlServerColumnItem._ReadAsync(db, objectId, cancellationToken).ConfigureAwait(false))
		{
			bool fixedColumn = ((i.GeneratedAlways != 0) || (i.GraphType is not null));
			string? identity = (i.IsIdentity ? ((i.Seed ?? "1") + ", " + (i.Increment ?? "1")) : null);
			rval.Columns.Add(new SqlServerColumnDefinition(i.Name, (i.IsComputed ? string.Empty : i.DataType))
			{
				ColumnId = i.Ordinal,
				IsFixed = fixedColumn,
				_Line = (fixedColumn ? SqlServerColumnItem._GetDefinitionLine(i, collation) : null),
				IsNotNull = (!i.IsNullable),
				Default = SqlServerDefinitions._Unwrap(i.Default),
				_DefaultName = i.DefaultName,
				_IsDefaultNamed = i.IsDefaultNamed,
				Identity = identity,
				Computed = (i.IsComputed ? SqlServerDefinitions._Unwrap(i.Expression) : null),
				IsPersisted = i.IsPersisted,
				Collation = (((i.Collation is not null) && (!string.Equals(i.Collation, collation, StringComparison.OrdinalIgnoreCase))) ? i.Collation : null),
				IsSparse = i.IsSparse,
				Comment = i.Comment
			});
		}

		List<object?[]> keys = await c._QueryAsync(database, "SELECT k.name, k.type, k.is_system_named, i.type, c.name FROM sys.key_constraints k " +
															  "JOIN sys.indexes i ON i.object_id = k.parent_object_id AND i.index_id = k.unique_index_id " +
															  "JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0 " +
															  "JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id WHERE k.parent_object_id = " + oid +
															  " ORDER BY CASE k.type WHEN 'PK' THEN 0 ELSE 1 END, k.name, ic.key_ordinal", cancellationToken).ConfigureAwait(false);
		foreach(IGrouping<string, object?[]> i in keys.GroupBy(m => SqlServerCatalog._String(m[0])!))
		{
			object?[] head = i.First();
			bool clustered = ((SqlServerCatalog._Long(head[3]) ?? 0) == 1), systemNamed = SqlServerCatalog._Bool(head[2]);
			List<string> columns = i.Select(m => SqlServerCatalog._String(m[4])!).ToList();
			if((SqlServerCatalog._String(head[1]) ?? string.Empty).Trim() == "PK")
			{
				rval.PrimaryKey = columns;
				rval.PrimaryKeyName = rval._OriginalPrimaryKeyName = i.Key;
				rval._IsPrimaryKeySystemNamed = systemNamed;
				rval.PrimaryKeyClustered = clustered;
			}
			else { rval.Uniques.Add(new SqlServerUniqueConstraint(columns, i.Key) { OriginalName = i.Key, _IsSystemNamed = systemNamed, Clustered = clustered }); }
		}
		if(rval._OriginalPrimaryKeyName is null) { rval.PrimaryKeyClustered = (!rval.Uniques.Any(m => m.Clustered)); }

		List<object?[]> foreign = await c._QueryAsync(database, "SELECT f.name, f.is_system_named, f.is_disabled, f.is_not_trusted, f.delete_referential_action_desc, " +
																"f.update_referential_action_desc, SCHEMA_NAME(ro.schema_id), ro.name, pc.name, rc.name FROM sys.foreign_keys f " +
																"JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id JOIN sys.objects ro ON ro.object_id = f.referenced_object_id " +
																"JOIN sys.columns pc ON pc.object_id = fc.parent_object_id AND pc.column_id = fc.parent_column_id " +
																"JOIN sys.columns rc ON rc.object_id = fc.referenced_object_id AND rc.column_id = fc.referenced_column_id " +
																"WHERE f.parent_object_id = " + oid + " ORDER BY f.name, fc.constraint_column_id", cancellationToken).ConfigureAwait(false);
		foreach(IGrouping<string, object?[]> i in foreign.GroupBy(m => SqlServerCatalog._String(m[0])!))
		{
			object?[] head = i.First();
			rval.ForeignKeys.Add(new SqlServerForeignKey(i.Select(m => SqlServerCatalog._String(m[8])!), SqlServerCatalog._Qualify(SqlServerCatalog._String(head[6])!, SqlServerCatalog._String(head[7])!),
														 i.Select(m => SqlServerCatalog._String(m[9])!), i.Key)
			{
				OriginalName = i.Key,
				_IsSystemNamed = SqlServerCatalog._Bool(head[1]),
				IsDisabled = (SqlServerCatalog._Bool(head[2]) || SqlServerCatalog._Bool(head[3])),
				OnDelete = SqlServerForeignKey._Normalize(SqlServerCatalog._String(head[4])),
				OnUpdate = SqlServerForeignKey._Normalize(SqlServerCatalog._String(head[5]))
			});
		}

		foreach(object?[] i in await c._QueryAsync(database, "SELECT k.name, k.is_system_named, k.is_disabled, k.is_not_trusted, k.definition FROM sys.check_constraints k " +
															 "WHERE k.parent_object_id = " + oid + " ORDER BY k.name", cancellationToken).ConfigureAwait(false))
		{
			string check = SqlServerCatalog._String(i[0])!;
			rval.Checks.Add(new SqlServerCheckConstraint(SqlServerDefinitions._Unwrap(SqlServerCatalog._String(i[4])) ?? string.Empty, check)
			{
				OriginalName = check,
				_IsSystemNamed = SqlServerCatalog._Bool(i[1]),
				IsDisabled = (SqlServerCatalog._Bool(i[2]) || SqlServerCatalog._Bool(i[3]))
			});
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="name">Value of the variable <c>$name</c>, NULL for none.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, string? name = null)
	{
		return SqlServerDefinitions._Error("table", key, text, ("name", name));
	}


	/// <summary>Compares two expressions, ignoring white space at the ends.</summary>
	/// <param name="a">Expression.</param>
	/// <param name="b">Expression.</param>
	/// <returns>Returns TRUE if they are the same, otherwise returns FALSE.</returns>
	private static bool _SameExpression(string? a, string? b)
	{
		return string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.Ordinal);
	}


	/// <summary>Gets if an expression that SQL Server stores, such as the condition of a CHECK constraint, uses a column.</summary>
	/// <param name="expression">Expression; SQL Server writes column names in brackets.</param>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the expression uses the column, otherwise returns FALSE.</returns>
	private static bool _Uses(string? expression, string column)
	{
		return ((expression is not null) && expression.Contains("[" + column.Replace("]", "]]", StringComparison.Ordinal) + "]", StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Replaces the names of renamed columns in an expression that SQL Server stores, with column names in brackets.</summary>
	/// <param name="expression">Expression.</param>
	/// <param name="renamed">Old names and new names of the columns.</param>
	/// <returns>Returns the expression with the new names, NULL for NULL.</returns>
	private static string? _Rename(string? expression, Dictionary<string, string> renamed)
	{
		if(expression is null) { return null; }
		foreach(KeyValuePair<string, string> i in renamed.Where(m => m.Key != m.Value))
		{
			expression = expression.Replace("[" + i.Key.Replace("]", "]]", StringComparison.Ordinal) + "]", "[" + i.Value.Replace("]", "]]", StringComparison.Ordinal) + "]", StringComparison.OrdinalIgnoreCase);
		}
		return expression;
	}


	/// <summary>Gets the arguments of the extended property <c>MS_Description</c> of a table or column.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="table">Table.</param>
	/// <param name="column">Column, NULL for the table.</param>
	/// <returns>Returns the arguments after name and value, for example <c>N'SCHEMA', N'dbo', N'TABLE', N't'</c>.</returns>
	private static string _PropertyTarget(string schema, string table, string? column)
	{
		return ("N'SCHEMA', " + SqlServerCatalog._Literal(schema) + ", N'TABLE', " + SqlServerCatalog._Literal(table) +
				((column is null) ? string.Empty : (", N'COLUMN', " + SqlServerCatalog._Literal(column))));
	}


	/// <summary>Adds the statement that sets, changes or removes a comment.</summary>
	/// <param name="statements">Statements.</param>
	/// <param name="target">Target of the property (<see cref="_PropertyTarget"/>).</param>
	/// <param name="before">Comment in the database, NULL for none.</param>
	/// <param name="after">New comment, NULL for none.</param>
	private static void _SetComment(List<string> statements, string target, string? before, string? after)
	{
		before = (string.IsNullOrWhiteSpace(before) ? null : before);
		after = (string.IsNullOrWhiteSpace(after) ? null : after);
		if(before == after) { return; }

		if(after is null) { statements.Add("EXEC sys.sp_dropextendedproperty N'MS_Description', " + target); }
		else { statements.Add("EXEC sys." + ((before is null) ? "sp_addextendedproperty" : "sp_updateextendedproperty") + " N'MS_Description', " + SqlServerCatalog._Literal(after) + ", " + target); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the UNIQUE and CHECK constraints and the foreign keys.</summary>
	/// <returns>Returns the constraints.</returns>
	private IEnumerable<SqlServerTableConstraint> _GetConstraints()
	{
		return Uniques.Cast<SqlServerTableConstraint>().Concat(Checks).Concat(ForeignKeys);
	}


	/// <summary>Gets the name of the primary key that is written when it is created.</summary>
	/// <returns>Returns the name, NULL to let SQL Server choose one.</returns>
	private string? _GetPrimaryKeyName()
	{
		string? rval = (string.IsNullOrWhiteSpace(PrimaryKeyName) ? null : PrimaryKeyName.Trim());
		return ((_IsPrimaryKeySystemNamed && (rval == _OriginalPrimaryKeyName)) ? null : rval);
	}


	/// <summary>Gets the primary key as it is written in <c>CREATE TABLE</c> and <c>ALTER TABLE … ADD</c>.</summary>
	/// <returns>Returns the SQL, NULL if the table has no primary key.</returns>
	private string? _GetPrimaryKeySql()
	{
		if(PrimaryKey.Count == 0) { return null; }
		return (((_GetPrimaryKeyName() is string name) ? ("CONSTRAINT " + SqlServerCatalog._Quote(name) + " ") : string.Empty) +
				"PRIMARY KEY " + (PrimaryKeyClustered ? "CLUSTERED" : "NONCLUSTERED") + " (" + SqlServerTableConstraint._Join(PrimaryKey) + ")" + _GetStorageSql(PrimaryKeyClustered));
	}


	/// <summary>Gets the storage clause of a key that is created again.</summary>
	/// <param name="clustered">Determines if the index of the key is clustered.</param>
	/// <returns>Returns <c> ON …</c> for a clustered key of a table that is not on the default filegroup, otherwise an empty text.</returns>
	private string _GetStorageSql(bool clustered)
	{
		return ((clustered && (_Storage is not null)) ? (" ON " + _Storage) : string.Empty);
	}


	/// <summary>Gets the statements that create the table.</summary>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetCreateStatements()
	{
		List<string> lines = Columns.Select(m => m.ToSql()).ToList();
		if(_GetPrimaryKeySql() is string key) { lines.Add(key); }
		lines.AddRange(_GetConstraints().Select(m => m.ToSql()));
		List<string> rval = ["CREATE TABLE " + QualifiedName + "\n(\n    " + string.Join(",\n    ", lines) + "\n)"];

		_SetComment(rval, _PropertyTarget(Schema, Name, null), null, Comment);
		foreach(SqlServerColumnDefinition i in Columns) { _SetComment(rval, _PropertyTarget(Schema, Name, i.Name.Trim()), null, i.Comment); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy; its columns and constraints refer to the same objects in the database.</returns>
	public SqlServerTableDefinition Clone()
	{
		SqlServerTableDefinition rval = (SqlServerTableDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval.PrimaryKey = PrimaryKey.ToList();
		rval.Uniques = Uniques.Select(m => (SqlServerUniqueConstraint) m.Clone()).ToList();
		rval.Checks = Checks.Select(m => (SqlServerCheckConstraint) m.Clone()).ToList();
		rval.ForeignKeys = ForeignKeys.Select(m => (SqlServerForeignKey) m.Clone()).ToList();
		return rval;
	}


	/// <summary>Renames a column, also in the primary key and the column lists of the UNIQUE constraints and foreign keys.</summary>
	/// <param name="column">Column.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <remarks>Conditions of CHECK constraints and computed columns are not changed; SQL Server changes them itself when the
	///          column is renamed.</remarks>
	public void RenameColumn(SqlServerColumnDefinition column, string name)
	{
		ArgumentNullException.ThrowIfNull(column);
		ArgumentNullException.ThrowIfNull(name);

		string old = column.Name;
		column.Name = name;
		void rename(List<string> names)
		{
			for(int i = 0; i < names.Count; i++)
			{
				if(string.Equals(names[i], old, StringComparison.OrdinalIgnoreCase)) { names[i] = name; }
			}
		}
		rename(PrimaryKey);
		foreach(SqlServerUniqueConstraint i in Uniques) { rename(i.Columns); }
		foreach(SqlServerForeignKey i in ForeignKeys) { rename(i.Columns); }
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerTableDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return _Error("name", "The table needs a name of at most 128 characters."); }
		if(Columns.Count == 0) { return _Error("columns", "The table needs at least one column."); }

		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		int identities = 0;
		foreach(SqlServerColumnDefinition i in Columns)
		{
			if(!SqlServerDefinitions._IsValidName(i.Name)) { return _Error("columnname", "Every column needs a name of at most 128 characters."); }
			if(!names.Add(i.Name)) { return _Error("duplicate", "There are two columns $name.", i.Name); }
			if(i.IsFixed) { continue; }
			if(string.IsNullOrWhiteSpace(i.Computed))
			{
				if(string.IsNullOrWhiteSpace(i.DataType)) { return _Error("type", "The column $name needs a data type.", i.Name); }
				if(i.IsPersisted) { return _Error("persisted", "Only computed columns can be PERSISTED; $name is no computed column.", i.Name); }
			}
			else if((!string.IsNullOrWhiteSpace(i.DataType)) || (i.Default is not null) || (i.Identity is not null) || (i.Collation is not null))
			{
				return _Error("computed", "The computed column $name has no data type, default, identity or collation.", i.Name);
			}
			else if(i.IsNotNull && (!i.IsPersisted)) { return _Error("computednull", "A computed column can only be NOT NULL if it is PERSISTED; $name is not.", i.Name); }
			if(i.Identity is not null)
			{
				if(SqlServerColumnDefinition._ParseIdentity(i.Identity) is null) { return _Error("identity", "The identity of $name is seed and increment, for example 1, 1.", i.Name); }
				if(++identities > 1) { return _Error("identitytwice", "A table has at most one identity column."); }
				if(i.Default is not null) { return _Error("identitydefault", "The identity column $name cannot have a default.", i.Name); }
			}
		}

		if(original is not null)
		{
			Dictionary<int, SqlServerColumnDefinition> old = original.Columns.ToDictionary(m => m.ColumnId);
			HashSet<int> kept = Columns.Where(m => m.IsExisting).Select(m => m.ColumnId).ToHashSet();
			if(original.Columns.FirstOrDefault(m => m.IsFixed && (!kept.Contains(m.ColumnId))) is SqlServerColumnDefinition removed)
			{
				return _Error("fixed", "SQL Server maintains the column $name; it cannot be changed or dropped here.", removed.Name);
			}

			int last = 0;
			bool added = false;
			foreach(SqlServerColumnDefinition i in Columns)
			{
				if(!i.IsExisting)
				{
					added = true;
					continue;
				}
				if(added || (i.ColumnId < last)) { return _Error("order", "SQL Server cannot change the order of columns; new columns are added at the end."); }
				last = i.ColumnId;

				if(!old.TryGetValue(i.ColumnId, out SqlServerColumnDefinition? o)) { continue; }
				if(o.IsFixed)
				{
					if((i.Name != o.Name) || (i.ToSql() != o.ToSql())) { return _Error("fixed", "SQL Server maintains the column $name; it cannot be changed or dropped here.", o.Name); }
					continue;
				}
				if(string.IsNullOrWhiteSpace(i.Computed) != string.IsNullOrWhiteSpace(o.Computed))
				{
					return _Error("tocomputed", "SQL Server cannot turn the column $name into a computed column or back; drop the column and add a new one.", o.Name);
				}
				if(SqlServerColumnDefinition._ParseIdentity(i.Identity) != SqlServerColumnDefinition._ParseIdentity(o.Identity))
				{
					return _Error("identitychange", "SQL Server cannot change the identity of the existing column $name; add a new column.", o.Name);
				}
			}

			foreach(SqlServerCheckConstraint i in Checks.Where(m => m.IsExisting))
			{
				if((original.Checks.FirstOrDefault(m => m.OriginalName == i.OriginalName) is SqlServerCheckConstraint oc) && _SameExpression(oc.Expression, i.Expression) &&
				   (original.Columns.FirstOrDefault(m => (!kept.Contains(m.ColumnId)) && _Uses(oc.Expression, m.Name)) is SqlServerColumnDefinition usedColumn))
				{
					return SqlServerDefinitions._Error("table", "checkcolumn", "The CHECK constraint $constraint uses the column $name, which is dropped; change or remove the constraint.",
													   ("constraint", i.Name ?? i.OriginalName), ("name", usedColumn.Name));
				}
			}
		}

		foreach(string i in PrimaryKey)
		{
			if(Columns.FirstOrDefault(m => string.Equals(m.Name, i, StringComparison.OrdinalIgnoreCase)) is not SqlServerColumnDefinition column)
			{
				return _Error("keycolumn", "The primary key refers to the column $name, which the table does not have.", i);
			}
			if(!column.IsNotNull) { return _Error("keynull", "The column $name of the primary key must be NOT NULL.", i); }
		}
		foreach(SqlServerUniqueConstraint i in Uniques)
		{
			if(i.Columns.Count == 0) { return _Error("uniquecolumns", "A UNIQUE constraint needs columns."); }
			if(i.Columns.FirstOrDefault(m => !names.Contains(m)) is string missing) { return _Error("uniquecolumn", "A UNIQUE constraint refers to the column $name, which the table does not have.", missing); }
		}
		if((PrimaryKey.Count > 0 ? (PrimaryKeyClustered ? 1 : 0) : 0) + Uniques.Count(m => m.Clustered) > 1) { return _Error("clustered", "A table has at most one clustered key."); }
		foreach(SqlServerCheckConstraint i in Checks)
		{
			if(string.IsNullOrWhiteSpace(i.Expression)) { return _Error("check", "A CHECK constraint needs a condition."); }
		}
		foreach(SqlServerForeignKey i in ForeignKeys)
		{
			if(i.Columns.Count == 0) { return _Error("foreigncolumns", "A foreign key needs columns."); }
			if(i.Columns.FirstOrDefault(m => !names.Contains(m)) is string missing) { return _Error("foreigncolumn", "A foreign key refers to the column $name, which the table does not have.", missing); }
			if(string.IsNullOrWhiteSpace(i.Table)) { return _Error("foreigntable", "A foreign key needs the table it refers to."); }
			if((i.ReferencedColumns.Count > 0) && (i.ReferencedColumns.Count != i.Columns.Count))
			{
				return _Error("foreigncount", "A foreign key needs as many referenced columns as columns.");
			}
			if((i.OnDelete is string d) && (!SqlServerForeignKey.Actions.Contains(SqlServerForeignKey._Normalize(d)))) { return _Error("action", "The action $name is not known; use CASCADE, SET NULL or SET DEFAULT.", d); }
			if((i.OnUpdate is string u) && (!SqlServerForeignKey.Actions.Contains(SqlServerForeignKey._Normalize(u)))) { return _Error("action", "The action $name is not known; use CASCADE, SET NULL or SET DEFAULT.", u); }
			if(((SqlServerForeignKey._Normalize(i.OnDelete) is not null) || (SqlServerForeignKey._Normalize(i.OnUpdate) is not null)) &&
			   (i.Columns.FirstOrDefault(m => Columns.Any(n => (n.Identity is not null) && string.Equals(n.Name.Trim(), m, StringComparison.OrdinalIgnoreCase))) is string identity))
			{
				return _Error("foreignidentity", "A foreign key on the identity column $name cannot have actions on delete or update.", identity);
			}
		}

		HashSet<string> constraints = new(StringComparer.OrdinalIgnoreCase);
		foreach(string? i in _GetConstraints().Select(m => m.Name).Append(PrimaryKeyName))
		{
			if(string.IsNullOrWhiteSpace(i)) { continue; }
			if(i.Trim().Length > SqlServerDefinitions.MAX_NAME_LENGTH) { return _Error("constraintlength", "The name of the constraint $name is longer than 128 characters.", i.Trim()); }
			if(!constraints.Add(i.Trim())) { return _Error("constraintname", "There are two constraints $name.", i.Trim()); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the table or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	/// <remarks><para>For an existing table, in this order: the table is renamed; changed and removed foreign keys, CHECK and
	///          UNIQUE constraints and the primary key are dropped, also those on columns whose type changes; changed and removed
	///          defaults are dropped; removed columns and computed columns whose expression changes are dropped; columns and
	///          constraints are renamed; changed columns are altered; new columns are added, those with a default <c>WITH VALUES</c>
	///          so the existing rows get it; then the defaults, the primary key
	///          and the new and changed constraints are added and the comments set.</para>
	///          <para>The editor executes the statements in one transaction; an error of the server undoes all of them.</para></remarks>
	public IReadOnlyList<string> GetStatements(SqlServerTableDefinition? original)
	{
		if(original is null) { return SqlServerDefinitions._InDatabase(Database, _GetCreateStatements()); }

		List<string> rval = [];
		if(Name != original.Name) { rval.Add("EXEC sp_rename " + SqlServerCatalog._Literal(original.QualifiedName) + ", " + SqlServerCatalog._Literal(Name) + ", N'OBJECT'"); }
		string table = QualifiedName, head = ("ALTER TABLE " + table + " ");

		Dictionary<int, SqlServerColumnDefinition> current = Columns.Where(m => m.IsExisting).ToDictionary(m => m.ColumnId);
		List<(SqlServerColumnDefinition Old, SqlServerColumnDefinition New)> pairs = original.Columns.Where(m => current.ContainsKey(m.ColumnId)).Select(m => (m, current[m.ColumnId])).ToList();
		Dictionary<string, string> renamed = pairs.ToDictionary(m => m.Old.Name, m => m.New.Name.Trim());
		string map(string name) => (renamed.TryGetValue(name, out string? n) ? n : name);

		List<(SqlServerColumnDefinition Old, SqlServerColumnDefinition New)> altered = pairs.Where(m => (!m.Old.IsFixed) && (m.Old.Computed is null) &&
																										((SqlServerColumnDefinition._NormalizeType(m.Old.DataType) != SqlServerColumnDefinition._NormalizeType(m.New.DataType)) ||
																										 (!string.Equals(m.Old.Collation ?? string.Empty, m.New.Collation?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase)) ||
																										 (m.Old.IsSparse != m.New.IsSparse) || (m.Old.IsNotNull != m.New.IsNotNull))).ToList();
		HashSet<string> alteredNames = new(altered.Select(m => m.Old.Name), StringComparer.OrdinalIgnoreCase);
		List<SqlServerColumnDefinition> dropped = original.Columns.Where(m => !current.ContainsKey(m.ColumnId)).ToList();
		bool touches(IEnumerable<string> columns) => columns.Any(alteredNames.Contains);

		// computed columns are dropped and added again when they change or use a renamed or changed column
		HashSet<string> movedNames = new(pairs.Where(m => m.Old.Name != m.New.Name.Trim()).Select(m => m.Old.Name).Concat(alteredNames), StringComparer.OrdinalIgnoreCase);
		Dictionary<int, SqlServerColumnDefinition> readd = [];
		foreach((SqlServerColumnDefinition o, SqlServerColumnDefinition n) in pairs.Where(m => (!m.Old.IsFixed) && (m.Old.Computed is not null)))
		{
			bool same = _SameExpression(o.Computed, n.Computed);
			if(same && (o.IsPersisted == n.IsPersisted) && (o.IsNotNull == n.IsNotNull) && (!movedNames.Any(m => _Uses(o.Computed, m)))) { continue; }
			SqlServerColumnDefinition column = n.Clone();
			if(same) { column.Computed = _Rename(n.Computed, renamed); }
			readd[o.ColumnId] = column;
		}
		List<(SqlServerColumnDefinition Old, SqlServerColumnDefinition New)> recomputed = pairs.Where(m => readd.ContainsKey(m.Old.ColumnId)).ToList();

		// constraints that are dropped
		Dictionary<string, SqlServerTableConstraint> kept = _GetConstraints().Where(m => m.IsExisting).ToDictionary(m => m.OriginalName!);
		List<SqlServerTableConstraint> add = _GetConstraints().Where(m => !m.IsExisting).ToList(), renames = [];
		foreach(SqlServerTableConstraint i in original.ForeignKeys.Cast<SqlServerTableConstraint>().Concat(original.Checks).Concat(original.Uniques))
		{
			bool recreate = i switch
			{
				SqlServerForeignKey f => touches(f.Columns),
				SqlServerUniqueConstraint u => touches(u.Columns),
				SqlServerCheckConstraint c => alteredNames.Any(m => _Uses(c.Expression, m)),
				_ => false
			};
			if(kept.TryGetValue(i.OriginalName!, out SqlServerTableConstraint? k) && (k._GetBody(m => m) == i._GetBody(map)) && (!recreate))
			{
				if((!string.IsNullOrWhiteSpace(k.Name)) && (k.Name.Trim() != i.OriginalName)) { renames.Add(k); }
				continue;
			}
			rval.Add(head + "DROP CONSTRAINT " + SqlServerCatalog._Quote(i.OriginalName!));
			if(k is not null) { add.Add(k); }
		}

		bool keyChanged = ((original.PrimaryKey.Count > 0) != (PrimaryKey.Count > 0)) || (!original.PrimaryKey.Select(map).SequenceEqual(PrimaryKey, StringComparer.Ordinal)) ||
						  ((PrimaryKey.Count > 0) && (PrimaryKeyClustered != original.PrimaryKeyClustered)) || touches(original.PrimaryKey);
		if((original._OriginalPrimaryKeyName is string oldKey) && keyChanged) { rval.Add(head + "DROP CONSTRAINT " + SqlServerCatalog._Quote(oldKey)); }

		// defaults and columns that are dropped
		foreach(SqlServerColumnDefinition i in dropped.Where(m => m._DefaultName is not null)) { rval.Add(head + "DROP CONSTRAINT " + SqlServerCatalog._Quote(i._DefaultName!)); }
		List<(SqlServerColumnDefinition Old, SqlServerColumnDefinition New)> defaults = pairs.Where(m => (!m.Old.IsFixed) && (m.Old.Computed is null) &&
																										 ((!_SameExpression(m.Old.Default, m.New.Default)) || ((m.Old.Default is not null) && alteredNames.Contains(m.Old.Name)))).ToList();
		foreach((SqlServerColumnDefinition o, _) in defaults.Where(m => m.Old._DefaultName is not null)) { rval.Add(head + "DROP CONSTRAINT " + SqlServerCatalog._Quote(o._DefaultName!)); }
		List<string> drop = dropped.Concat(recomputed.Select(m => m.Old)).Select(m => SqlServerCatalog._Quote(m.Name)).ToList();
		if(drop.Count > 0) { rval.Add(head + "DROP COLUMN " + string.Join(", ", drop)); }

		// renames
		HashSet<int> recomputedIds = recomputed.Select(m => m.Old.ColumnId).ToHashSet();
		foreach((SqlServerColumnDefinition o, SqlServerColumnDefinition n) in pairs.Where(m => (m.Old.Name != m.New.Name.Trim()) && (!recomputedIds.Contains(m.Old.ColumnId))))
		{
			rval.Add("EXEC sp_rename " + SqlServerCatalog._Literal(table + "." + SqlServerCatalog._Quote(o.Name)) + ", " + SqlServerCatalog._Literal(n.Name.Trim()) + ", N'COLUMN'");
		}
		foreach(SqlServerTableConstraint i in renames)
		{
			rval.Add("EXEC sp_rename " + SqlServerCatalog._Literal(SqlServerCatalog._Qualify(Schema, i.OriginalName!)) + ", " + SqlServerCatalog._Literal(i.Name!.Trim()) + ", N'OBJECT'");
		}
		if((original._OriginalPrimaryKeyName is string keyName) && (!keyChanged) && (!string.IsNullOrWhiteSpace(PrimaryKeyName)) && (PrimaryKeyName.Trim() != keyName))
		{
			rval.Add("EXEC sp_rename " + SqlServerCatalog._Literal(SqlServerCatalog._Qualify(Schema, keyName)) + ", " + SqlServerCatalog._Literal(PrimaryKeyName.Trim()) + ", N'OBJECT'");
		}

		// changed and new columns
		foreach((_, SqlServerColumnDefinition n) in altered) { rval.Add(head + "ALTER COLUMN " + SqlServerCatalog._Quote(n.Name.Trim()) + " " + n._GetTypeSql()); }
		foreach(SqlServerColumnDefinition i in Columns.Where(m => (!m.IsExisting) || recomputedIds.Contains(m.ColumnId)))
		{
			if(readd.TryGetValue(i.ColumnId, out SqlServerColumnDefinition? r)) { rval.Add(head + "ADD " + r.ToSql()); }
			else { rval.Add(head + "ADD " + i.ToSql() + (((i._GetDefaultSql() is not null) && (!i.IsNotNull) && string.IsNullOrWhiteSpace(i.Computed)) ? " WITH VALUES" : string.Empty)); }
		}
		foreach((_, SqlServerColumnDefinition n) in defaults)
		{
			if(n._GetDefaultSql() is string def) { rval.Add(head + "ADD " + def + " FOR " + SqlServerCatalog._Quote(n.Name.Trim())); }
		}

		// keys and constraints
		if((PrimaryKey.Count > 0) && (keyChanged || (original._OriginalPrimaryKeyName is null))) { rval.Add(head + "ADD " + _GetPrimaryKeySql()); }
		foreach(SqlServerTableConstraint i in add.OrderBy(m => (m is SqlServerForeignKey) ? 1 : 0))
		{
			rval.Add(head + "ADD " + i.ToSql() + ((i is SqlServerUniqueConstraint u) ? _GetStorageSql(u.Clustered) : string.Empty));
		}

		// comments
		_SetComment(rval, _PropertyTarget(Schema, Name, null), original.Comment, Comment);
		Dictionary<int, SqlServerColumnDefinition> old = original.Columns.ToDictionary(m => m.ColumnId);
		foreach(SqlServerColumnDefinition i in Columns.Where(m => !m.IsFixed))
		{
			string? before = ((i.IsExisting && (!recomputedIds.Contains(i.ColumnId)) && old.TryGetValue(i.ColumnId, out SqlServerColumnDefinition? o)) ? o.Comment : null);
			_SetComment(rval, _PropertyTarget(Schema, Name, i.Name.Trim()), before, i.Comment);
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
