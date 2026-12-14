namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a table or view of a SQL Server catalog.</summary>
/// <remarks><para>A table has folders for columns, constraints, indexes, triggers, statistics, partitions (if it is partitioned)
///          and the objects that refer to it; a system-versioned table also shows its history table. A view has folders for
///          columns, indexes, triggers, the objects it uses and the objects that use it.</para>
///          <para>The display name of a table shows what kind of table it is: system-versioned, history, memory-optimized, node,
///          edge, ledger or external.</para>
///          <para>Rows are identified by the primary key, otherwise by the smallest enabled unique index or constraint without
///          filter on columns that are not null. Tables without such a key have no key columns; the interpreter edits them by the
///          values of their columns.</para></remarks>
public sealed class SqlServerTableItem: CatalogItemBase, ITableItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the columns.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Folder of the constraints, NULL for views.</summary>
	private readonly CatalogFolder? _Constraints;

	/// <summary>Folder of the indexes.</summary>
	private readonly CatalogFolder _Indexes;

	/// <summary>Folder of the triggers.</summary>
	private readonly CatalogFolder _Triggers;

	/// <summary>Folder of the statistics, NULL for views.</summary>
	private readonly CatalogFolder? _Statistics;

	/// <summary>Folder of the partitions, NULL if the table is not partitioned.</summary>
	private readonly CatalogFolder? _Partitions;

	/// <summary>Folder of the objects that a view uses, NULL for tables.</summary>
	private readonly CatalogFolder? _Uses;

	/// <summary>Folder of the objects that refer to the table or view.</summary>
	private readonly CatalogFolder _ReferencedBy;

	/// <summary>Lock for the key information.</summary>
	private readonly object _Lock = new();

	/// <summary>Load of the key information, NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _Keys = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Folder of the tables or views.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind: table or view.</param>
	/// <param name="objectId">Object ID.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="info">Row of the table list of the database (<see cref="SqlServerDatabaseItem._GetTablesAsync"/>), NULL for
	///                    views.</param>
	internal SqlServerTableItem(SqlServerCatalog catalog, ICatalogItem parent, SqlServerSchemaItem schema, string name, CatalogKind kind, long objectId, CatalogItemFlag flags,
								object?[]? info): base(catalog, parent, name, kind, true, flags)
	{
		Schema = schema;
		ObjectId = objectId;
		if(info is not null)
		{
			TemporalType = (int) (SqlServerCatalog._Long(info[1]) ?? 0);
			HistoryTableId = SqlServerCatalog._Long(info[2]);
			IsMemoryOptimized = SqlServerCatalog._Bool(info[3]);
			IsExternal = SqlServerCatalog._Bool(info[4]);
			IsNode = SqlServerCatalog._Bool(info[5]);
			IsEdge = SqlServerCatalog._Bool(info[6]);
			LedgerType = (int) (SqlServerCatalog._Long(info[7]) ?? 0);
			_ForeignKeys = SqlServerCatalog._Bool(info[8]);
			IsPartitioned = SqlServerCatalog._Bool(info[9]);
		}

		bool table = (kind == CatalogKind.Table);
		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		if(table) { _Constraints = new(catalog, this, "databases:folder.constraints", "Constraints", _LoadConstraintsAsync, contentKind: CatalogKind.Constraint); }
		_Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index);
		_Triggers = new(catalog, this, "databases:folder.triggers", "Triggers", _LoadTriggersAsync, contentKind: CatalogKind.Trigger);
		if(table) { _Statistics = new(catalog, this, "sqlserver:folder.statistics", "Statistics", _LoadStatisticsAsync, contentKind: SqlServerKinds.Statistic); }
		if(IsPartitioned) { _Partitions = new(catalog, this, "sqlserver:folder.partitions", "Partitions", _LoadPartitionsAsync, contentKind: SqlServerKinds.Partition); }
		if(!table) { _Uses = new(catalog, this, "databases:folder.uses", "Uses", _LoadUsesAsync, contentKind: CatalogKind.Reference); }
		_ReferencedBy = new(catalog, this, "databases:folder.referencedby", "Referenced by", _LoadReferencedByAsync, contentKind: CatalogKind.Reference);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the table has foreign keys.</summary>
	private bool _ForeignKeys
	{
		get;
	}


	/// <summary>Gets the object ID as text.</summary>
	private string _Id
	{
		get { return ObjectId.ToString(CultureInfo.InvariantCulture); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key information: name, type (<c>P</c>, <c>U</c> for unique constraints and indexes, <c>R</c>), column,
	///          referenced schema, table and column, usable as key (enabled, without filter), position.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows, primary keys first.</returns>
	private Task<List<object?[]>> _GetKeysAsync(CancellationToken cancellationToken)
	{
		Task<List<object?[]>> rval;
		lock(_Lock)
		{
			if((_Keys is null) || _Keys.IsFaulted || _Keys.IsCanceled)
			{
				_Keys = Database._QueryAsync("SELECT i.name, CASE WHEN i.is_primary_key = 1 THEN 'P' ELSE 'U' END, c.name, NULL, NULL, NULL, " +
											 "CASE WHEN i.is_disabled = 0 AND i.has_filter = 0 THEN 1 ELSE 0 END, ic.key_ordinal FROM sys.indexes i " +
											 "JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0 " +
											 "JOIN sys.all_columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id WHERE i.object_id = " + _Id + " AND i.is_unique = 1 " +
											 "UNION ALL SELECT f.name, 'R', pc.name, SCHEMA_NAME(ro.schema_id), ro.name, rc.name, CASE WHEN f.is_disabled = 0 THEN 1 ELSE 0 END, " +
											 "fc.constraint_column_id FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id " +
											 "JOIN sys.columns pc ON pc.object_id = fc.parent_object_id AND pc.column_id = fc.parent_column_id " +
											 "JOIN sys.objects ro ON ro.object_id = fc.referenced_object_id " +
											 "JOIN sys.columns rc ON rc.object_id = fc.referenced_object_id AND rc.column_id = fc.referenced_column_id WHERE f.parent_object_id = " + _Id + " " +
											 "ORDER BY 2, 1, 8", CancellationToken.None);
			}
			rval = _Keys;
		}
		return rval.WaitAsync(cancellationToken);
	}


	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		lock(_Lock)
		{
			_Keys = null;
		}
		List<_SqlServerColumn> columns = await SqlServerColumnItem._ReadAsync(Database, ObjectId, cancellationToken).ConfigureAwait(false);
		List<object?[]> keys = await _GetKeysAsync(cancellationToken).ConfigureAwait(false);
		Dictionary<string, int> counts = keys.GroupBy(m => SqlServerCatalog._String(m[0]) ?? string.Empty).ToDictionary(m => m.Key, m => m.Count(), StringComparer.Ordinal);

		List<ICatalogItem> rval = [];
		foreach(_SqlServerColumn i in columns)
		{
			CatalogItemFlag flags = SqlServerColumnItem._GetFlags(i);
			string? refTable = null, refColumn = null;
			foreach(object?[] k in keys)
			{
				if(!string.Equals(SqlServerCatalog._String(k[2]), i.Name, StringComparison.Ordinal)) { continue; }
				switch(SqlServerCatalog._String(k[1]))
				{
					case "P": flags |= CatalogItemFlag.PRIMARY_KEY; break;
					case "U": if(counts[SqlServerCatalog._String(k[0]) ?? string.Empty] == 1) { flags |= CatalogItemFlag.UNIQUE; } break;
					case "R":
						flags |= CatalogItemFlag.FOREIGN_KEY;
						if((refTable is null) && (SqlServerCatalog._String(k[4]) is string table))
						{
							refTable = (Database._Prefix + SqlServerCatalog._Qualify(SqlServerCatalog._String(k[3]) ?? Schema.Name, table));
							refColumn = SqlServerCatalog._String(k[5]);
						}
						break;
				}
			}
			rval.Add(new SqlServerColumnItem(Catalog, folder, this, i, flags, refTable, refColumn));
		}
		return rval;
	}


	/// <summary>Loads the constraints.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns primary key, unique constraints, foreign keys, check and default constraints.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadConstraintsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> keys = await Database._QueryAsync("SELECT k.name, k.type, k.is_system_named, i.type_desc, c.name, ic.is_descending_key FROM sys.key_constraints k " +
														  "JOIN sys.indexes i ON i.object_id = k.parent_object_id AND i.index_id = k.unique_index_id " +
														  "JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0 " +
														  "JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id WHERE k.parent_object_id = " + _Id +
														  " ORDER BY CASE k.type WHEN 'PK' THEN 0 ELSE 1 END, k.name, ic.key_ordinal", cancellationToken).ConfigureAwait(false);
		List<object?[]> foreign = await Database._QueryAsync("SELECT f.name, f.is_system_named, f.is_disabled, f.is_not_trusted, f.delete_referential_action_desc, " +
															 "f.update_referential_action_desc, SCHEMA_NAME(ro.schema_id), ro.name, pc.name, rc.name FROM sys.foreign_keys f " +
															 "JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id JOIN sys.objects ro ON ro.object_id = f.referenced_object_id " +
															 "JOIN sys.columns pc ON pc.object_id = fc.parent_object_id AND pc.column_id = fc.parent_column_id " +
															 "JOIN sys.columns rc ON rc.object_id = fc.referenced_object_id AND rc.column_id = fc.referenced_column_id " +
															 "WHERE f.parent_object_id = " + _Id + " ORDER BY f.name, fc.constraint_column_id", cancellationToken).ConfigureAwait(false);
		List<object?[]> checks = await Database._QueryAsync("SELECT k.name, k.is_system_named, k.is_disabled, k.is_not_trusted, k.definition, c.name FROM sys.check_constraints k " +
															"LEFT JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id " +
															"WHERE k.parent_object_id = " + _Id + " ORDER BY k.name", cancellationToken).ConfigureAwait(false);
		List<object?[]> defaults = await Database._QueryAsync("SELECT d.name, d.is_system_named, d.definition, c.name, d.object_id FROM sys.default_constraints d " +
															  "JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id " +
															  "WHERE d.parent_object_id = " + _Id + " ORDER BY d.name", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = [];

		foreach(IGrouping<string, object?[]> i in keys.GroupBy(m => SqlServerCatalog._String(m[0])!))
		{
			object?[] head = i.First();
			bool primary = ((SqlServerCatalog._String(head[1]) ?? string.Empty).Trim() == "PK");
			string index = (SqlServerCatalog._String(head[3]) ?? string.Empty);
			rval.Add(new SqlServerConstraintItem(Catalog, folder, this, i.Key, (primary ? CatalogConstraintType.PRIMARY_KEY : CatalogConstraintType.UNIQUE), (!SqlServerCatalog._Bool(head[2])),
												 i.Select(m => SqlServerCatalog._String(m[4])!).ToList(),
												 i.Select(m => SqlServerCatalog._Quote(SqlServerCatalog._String(m[4])!) + (SqlServerCatalog._Bool(m[5]) ? " DESC" : string.Empty)).ToList(),
												 null, [], null, true, (index.Contains("NONCLUSTERED", StringComparison.Ordinal) ? " NONCLUSTERED" : (index.Contains("CLUSTERED", StringComparison.Ordinal) ? " CLUSTERED" : string.Empty)),
												 [new CatalogProperty("index", "sqlserver:property.indextype".LookUp("Index type"), index)]));
		}
		foreach(IGrouping<string, object?[]> i in foreign.GroupBy(m => SqlServerCatalog._String(m[0])!))
		{
			object?[] head = i.First();
			string delete = (SqlServerCatalog._String(head[4]) ?? "NO_ACTION").Replace('_', ' '), update = (SqlServerCatalog._String(head[5]) ?? "NO_ACTION").Replace('_', ' ');
			bool enabled = (!SqlServerCatalog._Bool(head[2]));
			string clause = (((delete == "NO ACTION") ? string.Empty : (" ON DELETE " + delete)) + ((update == "NO ACTION") ? string.Empty : (" ON UPDATE " + update)));
			rval.Add(new SqlServerConstraintItem(Catalog, folder, this, i.Key, CatalogConstraintType.FOREIGN_KEY, (!SqlServerCatalog._Bool(head[1])),
												 i.Select(m => SqlServerCatalog._String(m[8])!).ToList(), i.Select(m => SqlServerCatalog._Quote(SqlServerCatalog._String(m[8])!)).ToList(),
												 (Database._Prefix + SqlServerCatalog._Qualify(SqlServerCatalog._String(head[6])!, SqlServerCatalog._String(head[7])!)),
												 i.Select(m => SqlServerCatalog._String(m[9])!).ToList(), null, enabled, clause,
												 [new CatalogProperty("ondelete", "sqlserver:property.ondelete".LookUp("On delete"), delete),
												  new CatalogProperty("onupdate", "sqlserver:property.onupdate".LookUp("On update"), update),
												  new CatalogProperty("enabled", "sqlserver:property.enabled".LookUp("Enabled"), enabled),
												  new CatalogProperty("trusted", "sqlserver:property.trusted".LookUp("Trusted"), (!SqlServerCatalog._Bool(head[3])))]));
		}
		foreach(object?[] i in checks)
		{
			bool enabled = (!SqlServerCatalog._Bool(i[2]));
			string? column = SqlServerCatalog._String(i[5]);
			rval.Add(new SqlServerConstraintItem(Catalog, folder, this, SqlServerCatalog._String(i[0])!, CatalogConstraintType.CHECK, (!SqlServerCatalog._Bool(i[1])),
												 ((column is null) ? [] : [column]), [], null, [], SqlServerCatalog._String(i[4]), enabled, string.Empty,
												 [new CatalogProperty("enabled", "sqlserver:property.enabled".LookUp("Enabled"), enabled),
												  new CatalogProperty("trusted", "sqlserver:property.trusted".LookUp("Trusted"), (!SqlServerCatalog._Bool(i[3])))]));
		}
		foreach(object?[] i in defaults)
		{
			string name = SqlServerCatalog._String(i[0])!, column = SqlServerCatalog._String(i[3])!, definition = (SqlServerCatalog._String(i[2]) ?? string.Empty);
			bool named = (!SqlServerCatalog._Bool(i[1]));
			rval.Add(new SqlServerObjectItem(Catalog, folder, SqlServerKinds.DefaultConstraint, Database, Schema.Name, name, "D", (Flags & CatalogItemFlag.SYSTEM), SqlServerCatalog._Long(i[4]),
											 (QualifiedName + "." + SqlServerCatalog._Quote(name)))
			{
				_Table = this,
				_Actions = n => _SqlServerActions._ForDefault(this, name),
				_Rename = n => _SqlServerActions._SpRename(Database, SqlServerCatalog._Qualify(Schema.Name, name), n, "OBJECT"),
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
																					 new CatalogProperty("column", "sqlserver:property.column".LookUp("Column"), column),
																					 new CatalogProperty("default", "databases:property.default".LookUp("Default"), definition)]),
				_Definition = n => Task.FromResult<string?>("ALTER TABLE " + LocalName + "\n    ADD " + (named ? ("CONSTRAINT " + SqlServerCatalog._Quote(name) + " ") : string.Empty) +
															"DEFAULT " + definition + " FOR " + SqlServerCatalog._Quote(column) + ";\n")
			});
		}
		return rval;
	}


	/// <summary>Gets the definition of an index.</summary>
	/// <param name="name">Name.</param>
	/// <param name="type">Type of <c>sys.indexes</c>.</param>
	/// <param name="unique">Determines if the index is unique.</param>
	/// <param name="keys">Key columns.</param>
	/// <param name="included">Included columns.</param>
	/// <param name="filter">Filter, NULL for none.</param>
	/// <param name="storage">Clause for the storage (<c>ON …</c>), empty for the default.</param>
	/// <returns>Returns the statement, NULL for types whose definition is not created.</returns>
	private string? _GetIndexDefinition(string name, long type, bool unique, IReadOnlyList<string> keys, IReadOnlyList<string> included, string? filter, string storage)
	{
		string head = ("CREATE " + (unique ? "UNIQUE " : string.Empty));
		string on = (SqlServerCatalog._Quote(name) + " ON " + LocalName);
		string? rval = type switch
		{
			1 or 2 => (head + ((type == 1) ? "CLUSTERED" : "NONCLUSTERED") + " INDEX " + on + " (" + string.Join(", ", keys) + ")" +
					   ((included.Count == 0) ? string.Empty : (" INCLUDE (" + string.Join(", ", included) + ")")) + ((filter is null) ? string.Empty : (" WHERE " + filter))),
			5 => ("CREATE CLUSTERED COLUMNSTORE INDEX " + on),
			6 => ("CREATE NONCLUSTERED COLUMNSTORE INDEX " + on + " (" + string.Join(", ", included.Concat(keys)) + ")" + ((filter is null) ? string.Empty : (" WHERE " + filter))),
			3 => ("CREATE XML INDEX " + on + " (" + string.Join(", ", keys) + ")"),
			4 => ("CREATE SPATIAL INDEX " + on + " (" + string.Join(", ", keys) + ")"),
			_ => null
		};
		return ((rval is null) ? null : (rval + storage + ";\n"));
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes; the index of the primary key first.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Database._QueryAsync("SELECT i.index_id, i.name, i.type, i.type_desc, i.is_unique, i.is_primary_key, i.is_unique_constraint, i.is_disabled, " +
														  "i.filter_definition, i.fill_factor, ds.name, ds.type, x.secondary_type_desc, x.using_xml_index_id FROM sys.indexes i " +
														  "LEFT JOIN sys.data_spaces ds ON ds.data_space_id = i.data_space_id LEFT JOIN sys.xml_indexes x ON x.object_id = i.object_id " +
														  "AND x.index_id = i.index_id WHERE i.object_id = " + _Id + " AND i.type > 0 ORDER BY i.is_primary_key DESC, i.name", cancellationToken).ConfigureAwait(false);
		List<object?[]> columns = await Database._QueryAsync("SELECT ic.index_id, c.name, ic.key_ordinal, ic.is_descending_key, ic.is_included_column, ic.partition_ordinal FROM sys.index_columns ic " +
															 "JOIN sys.all_columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id WHERE ic.object_id = " + _Id +
															 " ORDER BY ic.index_id, ic.key_ordinal, ic.index_column_id", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = [];
		foreach(object?[] i in rows)
		{
			long id = (SqlServerCatalog._Long(i[0]) ?? 0), type = (SqlServerCatalog._Long(i[2]) ?? 0);
			string name = SqlServerCatalog._String(i[1])!, typeText = (SqlServerCatalog._String(i[3]) ?? string.Empty);
			bool unique = SqlServerCatalog._Bool(i[4]), primary = SqlServerCatalog._Bool(i[5]), constraint = (primary || SqlServerCatalog._Bool(i[6])), disabled = SqlServerCatalog._Bool(i[7]);
			string? filter = SqlServerCatalog._String(i[8]), space = SqlServerCatalog._String(i[10]), spaceType = SqlServerCatalog._String(i[11])?.Trim();

			List<object?[]> own = columns.Where(m => SqlServerCatalog._Long(m[0]) == id).ToList();
			List<string> keys = own.Where(m => (!SqlServerCatalog._Bool(m[4])) && ((SqlServerCatalog._Long(m[2]) ?? 0) > 0))
								   .Select(m => SqlServerCatalog._Quote(SqlServerCatalog._String(m[1])!) + (SqlServerCatalog._Bool(m[3]) ? " DESC" : string.Empty)).ToList();
			List<string> included = own.Where(m => SqlServerCatalog._Bool(m[4]) || ((type is 5 or 6) && ((SqlServerCatalog._Long(m[2]) ?? 0) == 0)))
									   .Select(m => SqlServerCatalog._Quote(SqlServerCatalog._String(m[1])!)).Distinct().ToList();
			string? partition = own.Where(m => (SqlServerCatalog._Long(m[5]) ?? 0) == 1).Select(m => SqlServerCatalog._String(m[1])).FirstOrDefault();
			string storage = ((spaceType == "PS") ? (" ON " + SqlServerCatalog._Quote(space!) + " (" + SqlServerCatalog._Quote(partition ?? string.Empty) + ")")
												  : (((space is null) || (space == "PRIMARY")) ? string.Empty : (" ON " + SqlServerCatalog._Quote(space))));

			CatalogItemFlag flags = ((unique ? CatalogItemFlag.UNIQUE : CatalogItemFlag.NONE) | (primary ? CatalogItemFlag.PRIMARY_KEY : CatalogItemFlag.NONE) |
									 (disabled ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE) | (Flags & CatalogItemFlag.SYSTEM));
			string? definition = (constraint ? null : _GetIndexDefinition(name, type, unique, keys, included, filter, storage));
			if((type == 3) && (SqlServerCatalog._String(i[12]) is not null)) { definition = null; }
			else if((type == 3) && (definition is not null)) { definition = definition.Replace("CREATE XML INDEX", "CREATE PRIMARY XML INDEX", StringComparison.Ordinal); }

			List<CatalogProperty> props = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
										   new CatalogProperty("indextype", "sqlserver:property.indextype".LookUp("Index type"), typeText),
										   new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", keys)),
										   new CatalogProperty("included", "sqlserver:property.included".LookUp("Included columns"), ((included.Count == 0) ? null : string.Join(", ", included))),
										   new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), unique),
										   new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), primary),
										   new CatalogProperty("enabled", "sqlserver:property.enabled".LookUp("Enabled"), !disabled),
										   new CatalogProperty("filter", "sqlserver:property.filter".LookUp("Filter"), filter),
										   new CatalogProperty("fillfactor", "sqlserver:property.fillfactor".LookUp("Fill factor"), SqlServerCatalog._Long(i[9])),
										   new CatalogProperty("storage", "sqlserver:property.storage".LookUp("Storage"), space)];
			if(constraint) { props.Add(new CatalogProperty("constraintindex", "sqlserver:property.constraintindex".LookUp("Index of a constraint"), true)); }

			rval.Add(new SqlServerObjectItem(Catalog, folder, CatalogKind.Index, Database, Schema.Name, name, "INDEX", flags, null, (QualifiedName + "." + SqlServerCatalog._Quote(name)))
			{
				_Table = this,
				IsEnabled = !disabled,
				_IsConstraintIndex = constraint,
				_Properties = m => Task.FromResult<IReadOnlyList<CatalogProperty>>(props),
				_Definition = async m =>
				{
					if(constraint && (_Constraints is not null))
					{
						ICatalogItem? c = (await _Constraints.GetChildrenAsync(m).ConfigureAwait(false)).FirstOrDefault(n => (n is SqlServerConstraintItem) && (n.Name == name));
						if(c is not null) { return await c.GetDefinitionAsync(m).ConfigureAwait(false); }
					}
					return definition;
				},
				_Actions = m => _SqlServerActions._ForIndex(this, name, constraint, (type is 1 or 5), !disabled),
				_Rename = m => _SqlServerActions._SpRename(Database, LocalName + "." + SqlServerCatalog._Quote(name), m, "INDEX")
			});
		}
		return rval;
	}


	/// <summary>Loads the triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers; disabled triggers have the flag <see cref="CatalogItemFlag.INVALID"/>.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Database._QueryAsync("SELECT t.name, t.object_id, t.is_disabled, t.is_instead_of_trigger, t.is_ms_shipped, t.create_date, t.modify_date, " +
														  "(SELECT STRING_AGG(e.type_desc, ', ') FROM sys.trigger_events e WHERE e.object_id = t.object_id) FROM sys.triggers t " +
														  "WHERE t.parent_id = " + _Id + " ORDER BY t.name", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			bool disabled = SqlServerCatalog._Bool(m[2]), system = (SqlServerCatalog._Bool(m[4]) || Flags.HasFlag(CatalogItemFlag.SYSTEM));
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, CatalogKind.Trigger, Database, Schema.Name, name, "TR",
														  ((system ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE) | (disabled ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE)),
														  SqlServerCatalog._Long(m[1]))
			{
				_Table = this,
				IsEnabled = !disabled,
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
																					 new CatalogProperty("timing", "sqlserver:property.timing".LookUp("Timing"),
																										 (SqlServerCatalog._Bool(m[3]) ? "INSTEAD OF" : "AFTER")),
																					 new CatalogProperty("events", "sqlserver:property.events".LookUp("Events"), m[7]),
																					 new CatalogProperty("enabled", "sqlserver:property.enabled".LookUp("Enabled"), !disabled),
																					 new CatalogProperty("created", "sqlserver:property.created".LookUp("Created"), m[5]),
																					 new CatalogProperty("changed", "sqlserver:property.changed".LookUp("Last changed"), m[6])]),
				_Actions = n => _SqlServerActions._ForTrigger(Database, SqlServerCatalog._Qualify(Schema.Name, name), LocalName, !disabled, system)
			};
		}).ToList();
	}


	/// <summary>Loads the statistics.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statistics.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadStatisticsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Database._QueryAsync("SELECT s.name, s.stats_id, s.auto_created, s.user_created, s.filter_definition, s.no_recompute, STATS_DATE(s.object_id, s.stats_id), " +
														  "(SELECT STRING_AGG(QUOTENAME(c.name), ', ') WITHIN GROUP (ORDER BY sc.stats_column_id) FROM sys.stats_columns sc " +
														  "JOIN sys.all_columns c ON c.object_id = sc.object_id AND c.column_id = sc.column_id WHERE sc.object_id = s.object_id " +
														  "AND sc.stats_id = s.stats_id), CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i WHERE i.object_id = s.object_id " +
														  "AND i.index_id = s.stats_id AND i.name = s.name) THEN 1 ELSE 0 END FROM sys.stats s WHERE s.object_id = " + _Id +
														  " ORDER BY s.name", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!, columns = (SqlServerCatalog._String(m[7]) ?? string.Empty);
			bool index = SqlServerCatalog._Bool(m[8]), auto = SqlServerCatalog._Bool(m[2]);
			string? filter = SqlServerCatalog._String(m[4]);
			string origin = (index ? "sqlserver:statistics.index".LookUp("Index") : (auto ? "sqlserver:statistics.auto".LookUp("Created automatically")
																						  : "sqlserver:statistics.user".LookUp("Created by a user")));
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, SqlServerKinds.Statistic, Database, Schema.Name, name, "STATISTICS", (Flags & CatalogItemFlag.SYSTEM), null,
														  (QualifiedName + "." + SqlServerCatalog._Quote(name)))
			{
				_Table = this,
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
																					 new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), columns),
																					 new CatalogProperty("origin", "sqlserver:property.origin".LookUp("Origin"), origin),
																					 new CatalogProperty("filter", "sqlserver:property.filter".LookUp("Filter"), filter),
																					 new CatalogProperty("norecompute", "sqlserver:property.norecompute".LookUp("No recompute"), SqlServerCatalog._Bool(m[5])),
																					 new CatalogProperty("updated", "sqlserver:property.updated".LookUp("Last updated"), m[6])]),
				_Definition = n => Task.FromResult<string?>(index ? null : ("CREATE STATISTICS " + SqlServerCatalog._Quote(name) + " ON " + LocalName + " (" + columns + ")" +
																			((filter is null) ? string.Empty : (" WHERE " + filter)) +
																			(SqlServerCatalog._Bool(m[5]) ? " WITH NORECOMPUTE" : string.Empty) + ";\n")),
				_Actions = n => _SqlServerActions._ForStatistic(this, name, index)
			};
		}).ToList();
	}


	/// <summary>Loads the partitions.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the partitions of the heap or clustered index.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPartitionsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Database._QueryAsync("SELECT p.partition_number, p.rows, g.name, CONVERT(nvarchar(4000), v.value, 121), f.boundary_value_on_right, p.data_compression_desc " +
														  "FROM sys.partitions p JOIN sys.indexes i ON i.object_id = p.object_id AND i.index_id = p.index_id " +
														  "LEFT JOIN sys.partition_schemes s ON s.data_space_id = i.data_space_id LEFT JOIN sys.partition_functions f ON f.function_id = s.function_id " +
														  "LEFT JOIN sys.destination_data_spaces d ON d.partition_scheme_id = s.data_space_id AND d.destination_id = p.partition_number " +
														  "LEFT JOIN sys.filegroups g ON g.data_space_id = d.data_space_id LEFT JOIN sys.partition_range_values v ON v.function_id = f.function_id " +
														  "AND v.boundary_id = p.partition_number - CAST(f.boundary_value_on_right AS int) WHERE p.object_id = " + _Id +
														  " AND p.index_id IN (0, 1) ORDER BY p.partition_number", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			long number = (SqlServerCatalog._Long(m[0]) ?? 0);
			string? value = SqlServerCatalog._String(m[3]);
			string? bound = ((value is null) ? null : ((SqlServerCatalog._Bool(m[4]) ? ">= " : "<= ") + value));
			string name = number.ToString(CultureInfo.InvariantCulture);
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, SqlServerKinds.Partition, Database, Schema.Name, name, "PARTITION", CatalogItemFlag.NONE, null,
														  (QualifiedName + " PARTITION " + name))
			{
				_Table = this,
				_DisplayName = ("sqlserver:partition.name".LookUp("Partition $n", ("n", name))),
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
																					 new CatalogProperty("number", "sqlserver:property.number".LookUp("Number"), number),
																					 new CatalogProperty("boundary", "sqlserver:property.boundary".LookUp("Boundary"), bound),
																					 new CatalogProperty("rows", "sqlserver:property.rows".LookUp("Rows"), SqlServerCatalog._Long(m[1])),
																					 new CatalogProperty("filegroup", "sqlserver:property.filegroup".LookUp("Filegroup"), m[2]),
																					 new CatalogProperty("compression", "sqlserver:property.compression".LookUp("Compression"), m[5])]),
				_Actions = n => _SqlServerActions._ForPartition(this, number)
			};
		}).ToList();
	}


	/// <summary>Gets the references to objects.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="rows">Rows: database, schema, name, object type.</param>
	/// <returns>Returns the references.</returns>
	private List<ICatalogItem> _References(CatalogFolder folder, List<object?[]> rows)
	{
		return rows.Where(m => (SqlServerCatalog._String(m[1]) is not null) && (SqlServerCatalog._String(m[2]) is not null))
				   .Select(m => (ICatalogItem) new SqlServerReferenceItem(Catalog, folder, Database, SqlServerCatalog._String(m[0]), SqlServerCatalog._String(m[1])!,
																		  SqlServerCatalog._String(m[2])!, SqlServerObjectItem._GetKind(SqlServerCatalog._String(m[3])?.Trim() ?? "U")))
				   .ToList();
	}


	/// <summary>Loads the objects that a view uses.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadUsesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Database._QueryAsync("SELECT DISTINCT d.referenced_database_name, COALESCE(d.referenced_schema_name, SCHEMA_NAME(o.schema_id)), d.referenced_entity_name, " +
														  "o.type FROM sys.sql_expression_dependencies d LEFT JOIN sys.all_objects o ON o.object_id = d.referenced_id " +
														  "WHERE d.referencing_id = " + _Id + " AND d.referenced_class = 1 AND d.referenced_server_name IS NULL " +
														  "AND (d.referenced_minor_id = 0 OR d.referenced_minor_id IS NULL) ORDER BY 1, 2, 3", cancellationToken).ConfigureAwait(false);
		return _References(folder, rows);
	}


	/// <summary>Loads the objects that refer to the table or view.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the views, functions and procedures that use it and the tables that refer to it with foreign keys.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadReferencedByAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> users = await Database._QueryAsync("SELECT DISTINCT NULL, SCHEMA_NAME(o.schema_id), o.name, o.type FROM sys.sql_expression_dependencies d " +
														   "JOIN sys.objects o ON o.object_id = d.referencing_id WHERE d.referenced_id = " + _Id + " AND d.referencing_id <> " + _Id +
														   " AND o.type IN ('V', 'P', 'FN', 'IF', 'TF') ORDER BY 2, 3", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = _References(folder, users);
		if(Kind == CatalogKind.View) { return rval; }

		List<object?[]> keys = await Database._QueryAsync("SELECT SCHEMA_NAME(t.schema_id), t.name, f.name, c.name FROM sys.foreign_keys f JOIN sys.objects t ON t.object_id = f.parent_object_id " +
														  "JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id " +
														  "JOIN sys.columns c ON c.object_id = fc.parent_object_id AND c.column_id = fc.parent_column_id " +
														  "WHERE f.referenced_object_id = " + _Id + " ORDER BY 1, 2, 3, fc.constraint_column_id", cancellationToken).ConfigureAwait(false);
		foreach(IGrouping<(string?, string?, string?), object?[]> i in keys.GroupBy(m => (SqlServerCatalog._String(m[0]), SqlServerCatalog._String(m[1]), SqlServerCatalog._String(m[2]))))
		{
			rval.Add(new SqlServerReferenceItem(Catalog, folder, Database, null, i.Key.Item1!, i.Key.Item2!, CatalogKind.Table, i.Key.Item3,
												i.Select(m => SqlServerCatalog._String(m[3]) ?? string.Empty).ToList()));
		}
		return rval;
	}


	/// <summary>Creates the definition of a table.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns <c>CREATE TABLE</c>, the statements that disable constraints, the indexes and the triggers.</returns>
	private async Task<string> _WriteTableAsync(CancellationToken cancellationToken)
	{
		StringBuilder rval = await _WriteCreateTableAsync(true, cancellationToken).ConfigureAwait(false);
		await _AppendIndexesAndTriggersAsync(rval, cancellationToken).ConfigureAwait(false);
		return rval.ToString();
	}


	/// <summary>Creates the statement that creates a table.</summary>
	/// <param name="foreignKeys">Determines if the foreign keys are created with the table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns <c>CREATE TABLE</c> and the statements that disable its constraints.</returns>
	private async Task<StringBuilder> _WriteCreateTableAsync(bool foreignKeys, CancellationToken cancellationToken)
	{
		string? collation = await Database._GetCollationAsync(cancellationToken).ConfigureAwait(false);
		List<SqlServerColumnItem> columns = (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerColumnItem>().ToList();
		List<SqlServerConstraintItem> constraints = (await _Constraints!.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerConstraintItem>()
													.Where(m => foreignKeys || (m.ConstraintType != CatalogConstraintType.FOREIGN_KEY)).ToList();

		List<string> lines = columns.Where(m => m._Info.GraphType is null).Select(m => SqlServerColumnItem._GetDefinitionLine(m._Info, collation)).ToList();
		lines.AddRange(constraints.Select(m => m._GetDefinitionClause()));
		SqlServerColumnItem? start = columns.FirstOrDefault(m => m._Info.GeneratedAlways == 1), end = columns.FirstOrDefault(m => m._Info.GeneratedAlways == 2);
		if((start is not null) && (end is not null)) { lines.Add("PERIOD FOR SYSTEM_TIME (" + SqlServerCatalog._Quote(start.Name) + ", " + SqlServerCatalog._Quote(end.Name) + ")"); }

		StringBuilder rval = new("CREATE " + (IsExternal ? "EXTERNAL " : string.Empty) + "TABLE " + LocalName + "\n(\n    " + string.Join(",\n    ", lines) + "\n)");
		if(IsNode) { rval.Append(" AS NODE"); }
		else if(IsEdge) { rval.Append(" AS EDGE"); }

		List<object?[]> storage = await Database._QueryAsync("SELECT ds.name, ds.type, c.name FROM sys.indexes i JOIN sys.data_spaces ds ON ds.data_space_id = i.data_space_id " +
															 "LEFT JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.partition_ordinal = 1 " +
															 "LEFT JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id " +
															 "WHERE i.object_id = " + _Id + " AND i.index_id IN (0, 1)", cancellationToken).ConfigureAwait(false);
		if((storage.FirstOrDefault() is object?[] s) && (SqlServerCatalog._String(s[0]) is string space))
		{
			if(SqlServerCatalog._String(s[1])?.Trim() == "PS") { rval.Append(" ON ").Append(SqlServerCatalog._Quote(space)).Append(" (").Append(SqlServerCatalog._Quote(SqlServerCatalog._String(s[2]) ?? string.Empty)).Append(')'); }
			else if(space != "PRIMARY") { rval.Append(" ON ").Append(SqlServerCatalog._Quote(space)); }
		}

		List<string> options = [];
		if(IsMemoryOptimized) { options.Add("MEMORY_OPTIMIZED = ON"); }
		if((TemporalType == 2) && (HistoryTableId is long history))
		{
			object?[]? h = (await Database._QueryAsync("SELECT SCHEMA_NAME(o.schema_id), o.name FROM sys.objects o WHERE o.object_id = " + history.ToString(CultureInfo.InvariantCulture),
													   cancellationToken).ConfigureAwait(false)).FirstOrDefault();
			options.Add("SYSTEM_VERSIONING = ON" + ((h is null) ? string.Empty : (" (HISTORY_TABLE = " + SqlServerCatalog._Qualify(SqlServerCatalog._String(h[0])!, SqlServerCatalog._String(h[1])!) + ")")));
		}
		if(LedgerType == 2) { options.Add("LEDGER = ON"); }
		else if(LedgerType == 3) { options.Add("LEDGER = ON (APPEND_ONLY = ON)"); }
		if(options.Count > 0) { rval.Append("\nWITH (").Append(string.Join(", ", options)).Append(')'); }
		rval.Append(";\n");

		foreach(string i in constraints.Select(m => m._GetDisableStatement()).OfType<string>()) { rval.Append(i).Append('\n'); }
		return rval;
	}


	/// <summary>Appends the definitions of the indexes that belong to no constraint and of the triggers.</summary>
	/// <param name="text">Definition.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the definitions have been appended.</returns>
	private async Task _AppendIndexesAndTriggersAsync(StringBuilder text, CancellationToken cancellationToken)
	{
		bool first = true;
		foreach(SqlServerObjectItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerObjectItem>())
		{
			if(i.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY) || i._IsConstraintIndex) { continue; }
			if(await i.GetDefinitionAsync(cancellationToken).ConfigureAwait(false) is not string definition) { continue; }

			if(first) { text.Append('\n'); first = false; }
			text.Append(definition);
		}
		foreach(SqlServerObjectItem i in (await _Triggers.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerObjectItem>())
		{
			if(await i.GetDefinitionAsync(cancellationToken).ConfigureAwait(false) is not string definition) { continue; }
			text.Append("GO\n\n").Append(definition);
			if(!i.IsEnabled) { text.Append("GO\n\nDISABLE TRIGGER ").Append(i.LocalName).Append(" ON ").Append(LocalName).Append(";\n"); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the lines of the columns of a table type in <c>CREATE TYPE … AS TABLE</c>.</summary>
	/// <param name="database">Database.</param>
	/// <param name="objectId">Object ID of the table type.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lines of the columns and of the keys and check constraints.</returns>
	internal static async Task<List<string>> _GetColumnLinesAsync(SqlServerDatabaseItem database, long objectId, CancellationToken cancellationToken)
	{
		string? collation = await database._GetCollationAsync(cancellationToken).ConfigureAwait(false);
		List<string> rval = (await SqlServerColumnItem._ReadAsync(database, objectId, cancellationToken).ConfigureAwait(false)).Select(m => SqlServerColumnItem._GetDefinitionLine(m, collation)).ToList();

		string id = objectId.ToString(CultureInfo.InvariantCulture);
		List<object?[]> keys = await database._QueryAsync("SELECT k.name, k.type, c.name, ic.is_descending_key FROM sys.key_constraints k JOIN sys.index_columns ic ON ic.object_id = k.parent_object_id " +
														  "AND ic.index_id = k.unique_index_id AND ic.key_ordinal > 0 JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id " +
														  "WHERE k.parent_object_id = " + id + " ORDER BY k.type, k.name, ic.key_ordinal", cancellationToken).ConfigureAwait(false);
		foreach(IGrouping<string, object?[]> i in keys.GroupBy(m => SqlServerCatalog._String(m[0])!))
		{
			rval.Add((((SqlServerCatalog._String(i.First()[1]) ?? string.Empty).Trim() == "PK") ? "PRIMARY KEY" : "UNIQUE") + " (" +
					 string.Join(", ", i.Select(m => SqlServerCatalog._Quote(SqlServerCatalog._String(m[2])!) + (SqlServerCatalog._Bool(m[3]) ? " DESC" : string.Empty))) + ")");
		}
		List<object?[]> checks = await database._QueryAsync("SELECT k.definition FROM sys.check_constraints k WHERE k.parent_object_id = " + id + " ORDER BY k.name", cancellationToken).ConfigureAwait(false);
		rval.AddRange(checks.Select(m => "CHECK " + SqlServerCatalog._String(m[0])));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements of the table or view for an export, in the parts that the export writes at different
	///          places.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the parts; NULL if the view has no definition that can be read.</returns>
	internal async Task<_SqlServerTableExport?> _GetExportAsync(CancellationToken cancellationToken)
	{
		string create;
		List<string> foreignKeys = [];
		if(Kind == CatalogKind.Table)
		{
			create = (await _WriteCreateTableAsync(false, cancellationToken).ConfigureAwait(false)).ToString();
			foreach(SqlServerConstraintItem i in (await _Constraints!.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerConstraintItem>()
																																	.Where(m => m.ConstraintType == CatalogConstraintType.FOREIGN_KEY))
			{
				foreignKeys.Add("ALTER TABLE " + LocalName + " WITH " + ((i.IsEnabled && i._IsTrusted) ? "CHECK" : "NOCHECK") + " ADD " + i._GetDefinitionClause() + ";\n" +
								(i._GetDisableStatement() is string disable ? (disable + "\n") : string.Empty));
			}
		}
		else
		{
			if(await SqlServerObjectItem._GetModuleAsync(Database, ObjectId, cancellationToken).ConfigureAwait(false) is not string module) { return null; }
			create = module;
		}

		List<string> indexes = [], triggers = [];
		foreach(SqlServerObjectItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerObjectItem>())
		{
			if(i.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY) || i._IsConstraintIndex) { continue; }
			if(await i.GetDefinitionAsync(cancellationToken).ConfigureAwait(false) is not string definition) { continue; }
			indexes.Add(definition + (i.IsEnabled ? string.Empty : ("ALTER INDEX " + SqlServerCatalog._Quote(i.Name) + " ON " + LocalName + " DISABLE;\n")));
		}
		foreach(SqlServerObjectItem i in (await _Triggers.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerObjectItem>())
		{
			if(await i.GetDefinitionAsync(cancellationToken).ConfigureAwait(false) is not string definition) { continue; }
			triggers.Add(definition);
			if(!i.IsEnabled) { triggers.Add("DISABLE TRIGGER " + i.LocalName + " ON " + LocalName + ";\n"); }
		}
		return new(create, foreignKeys, indexes, triggers);
	}


	/// <summary>Gets the name of the <c>rowversion</c> column.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name, NULL if the table has no such column.</returns>
	internal async ValueTask<string?> _GetRowVersionColumnAsync(CancellationToken cancellationToken)
	{
		return (await GetColumnsAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerColumnItem>().FirstOrDefault(m => m.IsRowVersion)?.Name;
	}


	/// <summary>Gets the identity column.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name, NULL if the table has no identity column.</returns>
	internal async ValueTask<string?> _GetIdentityColumnAsync(CancellationToken cancellationToken)
	{
		return (await GetColumnsAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerColumnItem>().FirstOrDefault(m => m.IsIdentity)?.Name;
	}


	/// <summary>Determines if the table has enabled triggers.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the table has an enabled trigger.</returns>
	internal async ValueTask<bool> _HasEnabledTriggersAsync(CancellationToken cancellationToken)
	{
		return (await _Triggers.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<SqlServerObjectItem>().Any(m => m.IsEnabled);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new SqlServerCatalog Catalog
	{
		get { return (SqlServerCatalog) base.Catalog; }
	}


	/// <summary>Gets the schema.</summary>
	public SqlServerSchemaItem Schema
	{
		get;
	}


	/// <summary>Gets the database.</summary>
	public SqlServerDatabaseItem Database
	{
		get { return Schema.Database; }
	}


	/// <summary>Gets the object ID.</summary>
	public long ObjectId
	{
		get;
	}


	/// <summary>Gets the temporal type: 0 for none, 1 for a history table, 2 for a system-versioned table.</summary>
	public int TemporalType
	{
		get;
	}


	/// <summary>Gets the object ID of the history table of a system-versioned table, NULL for other tables.</summary>
	public long? HistoryTableId
	{
		get;
	}


	/// <summary>Gets if the table is memory-optimized.</summary>
	public bool IsMemoryOptimized
	{
		get;
	}


	/// <summary>Gets if the table is an external table.</summary>
	public bool IsExternal
	{
		get;
	}


	/// <summary>Gets if the table is a node table of a graph.</summary>
	public bool IsNode
	{
		get;
	}


	/// <summary>Gets if the table is an edge table of a graph.</summary>
	public bool IsEdge
	{
		get;
	}


	/// <summary>Gets the ledger type: 0 for none, 1 for a history table, 2 for an updatable and 3 for an append-only ledger
	///          table.</summary>
	public int LedgerType
	{
		get;
	}


	/// <summary>Gets if the table is partitioned.</summary>
	public bool IsPartitioned
	{
		get;
	}


	/// <summary>Gets the name of the table as statements in its database use it: schema and name.</summary>
	public string LocalName
	{
		get { return SqlServerCatalog._Qualify(Schema.Name, Name); }
	}


	/// <summary>Gets the name of the table with its database.</summary>
	public string FullName
	{
		get { return (SqlServerCatalog._Quote(Database.Name) + "." + LocalName); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Database._Prefix + LocalName); }
	}


	/// <inheritdoc/>
	public override string DisplayName
	{
		get
		{
			List<string> badges = [];
			if(TemporalType == 2) { badges.Add("sqlserver:badge.temporal".LookUp("system-versioned")); }
			else if(TemporalType == 1) { badges.Add("sqlserver:badge.history".LookUp("history")); }
			if(IsMemoryOptimized) { badges.Add("sqlserver:badge.memory".LookUp("memory-optimized")); }
			if(IsNode) { badges.Add("sqlserver:badge.node".LookUp("node")); }
			if(IsEdge) { badges.Add("sqlserver:badge.edge".LookUp("edge")); }
			if(LedgerType is 2 or 3) { badges.Add("sqlserver:badge.ledger".LookUp("ledger")); }
			else if(LedgerType == 1) { badges.Add("sqlserver:badge.ledgerhistory".LookUp("ledger history")); }
			if(IsExternal) { badges.Add("sqlserver:badge.external".LookUp("external")); }
			return ((badges.Count == 0) ? Name : (Name + " (" + string.Join(", ", badges) + ")"));
		}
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
		lock(_Lock)
		{
			_Keys = null;
		}
		_Columns.Invalidate();
		_Constraints?.Invalidate();
		_Indexes.Invalidate();
		_Triggers.Invalidate();
		_Statistics?.Invalidate();
		_Partitions?.Invalidate();
		_Uses?.Invalidate();
		_ReferencedBy.Invalidate();
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _SqlServerActions._ForTable(this);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [_Columns];
		if(_Constraints is not null) { rval.Add(_Constraints); }
		rval.Add(_Indexes);
		rval.Add(_Triggers);
		if(_Statistics is not null) { rval.Add(_Statistics); }
		if(_Partitions is not null) { rval.Add(_Partitions); }
		if(_Uses is not null) { rval.Add(_Uses); }
		rval.Add(_ReferencedBy);

		if((TemporalType == 2) && (HistoryTableId is long history))
		{
			object?[]? h = (await Database._QueryAsync("SELECT SCHEMA_NAME(o.schema_id), o.name FROM sys.objects o WHERE o.object_id = " + history.ToString(CultureInfo.InvariantCulture),
													   cancellationToken).ConfigureAwait(false)).FirstOrDefault();
			if(h is not null)
			{
				string schema = SqlServerCatalog._String(h[0])!, name = SqlServerCatalog._String(h[1])!;
				rval.Add(new SqlServerReferenceItem(Catalog, this, Database, null, schema, name, CatalogKind.Table,
													displayName: ("sqlserver:reference.history".LookUp("History table") + ": " + SqlServerCatalog._Qualify(schema, name))));
			}
		}
		return rval;
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(Kind == CatalogKind.Table) { return await _WriteTableAsync(cancellationToken).ConfigureAwait(false); }

		string? module = await SqlServerObjectItem._GetModuleAsync(Database, ObjectId, cancellationToken).ConfigureAwait(false);
		if(module is null) { return null; }

		StringBuilder rval = new(module);
		StringBuilder more = new();
		await _AppendIndexesAndTriggersAsync(more, cancellationToken).ConfigureAwait(false);
		if(more.Length > 0) { rval.Append("GO\n").Append(more.ToString().StartsWith("GO\n", StringComparison.Ordinal) ? more.ToString()[3..] : more.ToString()); }
		return rval.ToString();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), Kind.Text),
									  new CatalogProperty("objectschema", "sqlserver:property.objectschema".LookUp("Schema"), Schema.Name)];
		object?[]? row = (await Database._QueryAsync("SELECT o.create_date, o.modify_date, CAST(p.value AS nvarchar(4000)), (SELECT SUM(s.row_count) FROM sys.dm_db_partition_stats s " +
													 "WHERE s.object_id = o.object_id AND s.index_id IN (0, 1)) FROM sys.all_objects o LEFT JOIN sys.extended_properties p ON p.class = 1 " +
													 "AND p.major_id = o.object_id AND p.minor_id = 0 AND p.name = 'MS_Description' WHERE o.object_id = " + _Id,
													 cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is not null)
		{
			rval.Add(new CatalogProperty("created", "sqlserver:property.created".LookUp("Created"), row[0]));
			rval.Add(new CatalogProperty("changed", "sqlserver:property.changed".LookUp("Last changed"), row[1]));
			if(Kind == CatalogKind.Table) { rval.Add(new CatalogProperty("rows", "sqlserver:property.rows".LookUp("Rows"), SqlServerCatalog._Long(row[3]))); }
			rval.Add(new CatalogProperty("comment", "sqlserver:property.comment".LookUp("Description"), SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(row[2]))));
		}
		if(Kind == CatalogKind.Table)
		{
			rval.Add(new CatalogProperty("temporal", "sqlserver:property.temporal".LookUp("Temporal type"), TemporalType switch { 1 => "HISTORY_TABLE", 2 => "SYSTEM_VERSIONED", _ => null }));
			rval.Add(new CatalogProperty("memory", "sqlserver:property.memoryoptimized".LookUp("Memory-optimized"), IsMemoryOptimized));
			if(IsNode || IsEdge) { rval.Add(new CatalogProperty("graph", "sqlserver:property.graph".LookUp("Graph table"), (IsNode ? "NODE" : "EDGE"))); }
			if(LedgerType != 0) { rval.Add(new CatalogProperty("ledger", "sqlserver:property.ledger".LookUp("Ledger"), LedgerType switch { 1 => "HISTORY", 2 => "UPDATABLE", _ => "APPEND_ONLY" })); }
			rval.Add(new CatalogProperty("partitioned", "sqlserver:property.partitioned".LookUp("Partitioned"), IsPartitioned));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>History tables, ledger history tables and external tables cannot be updated.</remarks>
	public bool IsUpdatable
	{
		get { return ((Kind == CatalogKind.Table) && (TemporalType != 1) && (LedgerType != 1) && (!IsExternal) && (!Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	public bool? HasForeignKeys
	{
		get { return ((Kind == CatalogKind.Table) && _ForeignKeys); }
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Cast<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>Returns the primary key, otherwise the smallest enabled unique index or constraint without filter whose columns
	///          are not null; an empty list for views and tables without such a key.</remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		if(Kind != CatalogKind.Table) { return []; }

		IReadOnlyList<IColumnItem> columns = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		HashSet<string> notNull = columns.Where(m => m.Flags.HasFlag(CatalogItemFlag.NOT_NULL)).Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
		List<object?[]> keys = await _GetKeysAsync(cancellationToken).ConfigureAwait(false);

		List<string>? rval = null;
		foreach(IGrouping<string, object?[]> i in keys.Where(m => SqlServerCatalog._Bool(m[6]) && (SqlServerCatalog._String(m[1]) is "P" or "U")).GroupBy(m => SqlServerCatalog._String(m[0])!))
		{
			List<string> names = i.Select(m => SqlServerCatalog._String(m[2])!).ToList();
			if(SqlServerCatalog._String(i.First()[1]) == "P") { return names; }
			if(names.Any(m => !notNull.Contains(m))) { continue; }
			if((rval is null) || (names.Count < rval.Count)) { rval = names; }
		}
		return (rval ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables can be renamed; views are not, because their definition keeps the old name.</remarks>
	public bool CanRename
	{
		get { return ((Kind == CatalogKind.Table) && (!Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }
		if(name == Name) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }

		return ValueTask.FromResult<IReadOnlyList<string>>([_SqlServerActions._SpRename(Database, LocalName, name)]);
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		await Catalog._ExecuteInAsync(null, await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
	}
}



/// <summary>This class holds the statements of a table or view for an export (<see cref="SqlServerTableItem._GetExportAsync"/>).</summary>
/// <param name="Create">Statement that creates the table, without foreign keys, and the statements that disable its constraints;
///                      the definition of a view.</param>
/// <param name="ForeignKeys">Statements that add the foreign keys.</param>
/// <param name="Indexes">Statements that create the indexes that belong to no constraint, and disable them where needed.</param>
/// <param name="Triggers">Definitions of the triggers and the statements that disable them.</param>
internal sealed record class _SqlServerTableExport(string Create, List<string> ForeignKeys, List<string> Indexes, List<string> Triggers);
