namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Text;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class represents a table, view or materialized view of an Oracle catalog.</summary>
/// <remarks><para>Tables have folders for columns, constraints, indexes, triggers and the objects that refer to them (tables with
///          foreign keys, views and materialized views). Materialized views have the same folders without triggers, and the
///          objects they use; views have folders for their columns, triggers (<c>INSTEAD OF</c>), the objects they use and the
///          objects that refer to them.</para>
///          <para>The definition comes from <c>DBMS_METADATA</c>: the table with its constraints, followed by its comments, indexes
///          and triggers. Without the right to read it, views and materialized views are written from their query, and tables
///          from their columns.</para>
///          <para><c>NOT NULL</c> constraints are shown as flag of their column (<see cref="CatalogItemFlag.NOT_NULL"/>), not as
///          constraints.</para></remarks>
public sealed class OracleTableItem: CatalogItemBase, ITableItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pseudo column that identifies the rows of tables without key.</summary>
	public const string ROWID = "ROWID";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Query of the columns of the keys of a table: constraint name, type, column, referenced owner, table and column,
	///          status.</summary>
	private const string _KEY_COLUMNS = "SELECT k.constraint_name, k.constraint_type, cc.column_name, r.owner, r.table_name, rc.column_name, k.status FROM all_constraints k " +
										"JOIN all_cons_columns cc ON cc.owner = k.owner AND cc.constraint_name = k.constraint_name AND cc.table_name = k.table_name " +
										"LEFT JOIN all_constraints r ON r.owner = k.r_owner AND r.constraint_name = k.r_constraint_name " +
										"LEFT JOIN all_cons_columns rc ON rc.owner = r.owner AND rc.constraint_name = r.constraint_name AND rc.position = cc.position " +
										"WHERE k.owner = :o AND k.table_name = :t AND k.constraint_type IN ('P', 'U', 'R') ORDER BY k.constraint_name, cc.position";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the conditions of <c>NOT NULL</c> constraints.</summary>
	private static readonly Regex _NotNull = new("^\"[^\"]+\" IS NOT NULL$", RegexOptions.CultureInvariant);

	/// <summary>Data types whose length is written in characters or bytes.</summary>
	private static readonly HashSet<string> _CharacterTypes = new(["VARCHAR2", "CHAR", "VARCHAR"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the columns.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Folder of the constraints, NULL for views.</summary>
	private readonly CatalogFolder? _Constraints;

	/// <summary>Folder of the indexes, NULL for views.</summary>
	private readonly CatalogFolder? _Indexes;

	/// <summary>Folder of the partitions, NULL for tables that are not partitioned.</summary>
	private readonly CatalogFolder? _Partitions;

	/// <summary>Folder of the triggers, NULL for materialized views.</summary>
	private readonly CatalogFolder? _Triggers;

	/// <summary>Folder of the used objects, NULL for tables.</summary>
	private readonly CatalogFolder? _Uses;

	/// <summary>Folder of the objects that refer to this one.</summary>
	private readonly CatalogFolder _ReferencedBy;

	/// <summary>Determines if the table has foreign keys.</summary>
	private readonly bool _ForeignKeys;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Table"/>, <see cref="CatalogKind.View"/> or
	///                    <see cref="CatalogKind.MaterializedView"/>.</param>
	/// <param name="foreignKeys">Determines if the table has foreign keys.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="partitioned">Determines if the table is partitioned.</param>
	internal OracleTableItem(OracleCatalog catalog, ICatalogItem parent, OracleSchemaItem schema, string name, CatalogKind kind, bool foreignKeys, CatalogItemFlag flags,
							 bool partitioned = false): base(catalog, parent, name, kind, true, flags)
	{
		Schema = schema;
		_ForeignKeys = foreignKeys;

		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		if(kind != CatalogKind.View)
		{
			_Constraints = new(catalog, this, "databases:folder.constraints", "Constraints", _LoadConstraintsAsync, contentKind: CatalogKind.Constraint);
			_Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index);
		}
		if(partitioned) { _Partitions = new(catalog, this, "oracle:folder.partitions", "Partitions", _LoadPartitionsAsync, contentKind: OracleKinds.Partition); }
		if(kind != CatalogKind.MaterializedView) { _Triggers = new(catalog, this, "databases:folder.triggers", "Triggers", _LoadTriggersAsync, contentKind: CatalogKind.Trigger); }
		if(kind != CatalogKind.Table) { _Uses = new(catalog, this, "databases:folder.uses", "Uses", _LoadUsesAsync, contentKind: CatalogKind.Reference); }
		_ReferencedBy = new(catalog, this, "databases:folder.referencedby", "Referenced by", _LoadReferencedByAsync, contentKind: CatalogKind.Reference);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a data type as it is written in SQL.</summary>
	/// <param name="type">Column <c>DATA_TYPE</c>, for example <c>NUMBER</c> or <c>TIMESTAMP(6)</c>.</param>
	/// <param name="typeOwner">Column <c>DATA_TYPE_OWNER</c>, NULL for built-in types.</param>
	/// <param name="length">Column <c>DATA_LENGTH</c>.</param>
	/// <param name="precision">Column <c>DATA_PRECISION</c>.</param>
	/// <param name="scale">Column <c>DATA_SCALE</c>.</param>
	/// <param name="charLength">Column <c>CHAR_LENGTH</c>.</param>
	/// <param name="charUsed">Column <c>CHAR_USED</c>: <c>C</c> for lengths in characters, <c>B</c> for lengths in bytes.</param>
	/// <returns>Returns the data type, for example <c>NUMBER(10,2)</c>, <c>VARCHAR2(100 CHAR)</c> or <c>HR.ADDRESS_T</c>.</returns>
	internal static string _FormatType(string type, string? typeOwner, long? length, long? precision, long? scale, long? charLength, string? charUsed)
	{
		if((typeOwner is not null) && (typeOwner != "SYS") && (typeOwner != "PUBLIC")) { return (typeOwner + "." + type); }

		switch(type)
		{
			case "NUMBER":
				if(precision is null) { return ((scale == 0) ? "NUMBER(*,0)" : "NUMBER"); }
				return ("NUMBER(" + precision + (((scale ?? 0) != 0) ? ("," + scale) : string.Empty) + ")");
			case "FLOAT":
				return ((precision is null) ? "FLOAT" : ("FLOAT(" + precision + ")"));
			case "NVARCHAR2" or "NCHAR":
				return (type + "(" + charLength + ")");
			case "RAW" or "UROWID":
				return (type + "(" + length + ")");
		}
		if(_CharacterTypes.Contains(type)) { return (type + "(" + charLength + ((charUsed == "C") ? " CHAR" : string.Empty) + ")"); }
		return type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type of the table for the data dictionary.</summary>
	private string _ObjectType
	{
		get { return ((Kind == CatalogKind.View) ? "VIEW" : ((Kind == CatalogKind.MaterializedView) ? "MATERIALIZED VIEW" : "TABLE")); }
	}


	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns; hidden columns, for example those of function-based indexes, are left out.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT c.column_name, c.data_type, c.data_type_owner, c.data_length, c.data_precision, c.data_scale, c.char_length, c.char_used, " +
														 "c.nullable, c.data_default, c.virtual_column, c.identity_column, i.generation_type, m.comments FROM all_tab_cols c " +
														 "LEFT JOIN all_tab_identity_cols i ON i.owner = c.owner AND i.table_name = c.table_name AND i.column_name = c.column_name " +
														 "LEFT JOIN all_col_comments m ON m.owner = c.owner AND m.table_name = c.table_name AND m.column_name = c.column_name " +
														 "WHERE c.owner = :o AND c.table_name = :t AND c.hidden_column = 'NO' ORDER BY c.column_id",
														 cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
		List<object?[]> keys = ((Kind == CatalogKind.View) ? [] : await Catalog._QueryAsync(_KEY_COLUMNS, cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false));
		Dictionary<string, int> counts = keys.GroupBy(m => OracleCatalog._String(m[0]) ?? string.Empty).ToDictionary(m => m.Key, m => m.Count(), StringComparer.Ordinal);

		List<ICatalogItem> rval = [];
		foreach(object?[] i in rows)
		{
			string name = OracleCatalog._String(i[0])!;
			CatalogItemFlag flags = CatalogItemFlag.NONE;
			string? refTable = null, refColumn = null;

			foreach(object?[] k in keys)
			{
				if(OracleCatalog._String(k[2]) != name) { continue; }

				switch(OracleCatalog._String(k[1]))
				{
					case "P": flags |= CatalogItemFlag.PRIMARY_KEY; break;
					case "U": if(counts[OracleCatalog._String(k[0]) ?? string.Empty] == 1) { flags |= CatalogItemFlag.UNIQUE; } break;
					case "R":
						flags |= CatalogItemFlag.FOREIGN_KEY;
						if((refTable is null) && (OracleCatalog._String(k[4]) is string table))
						{
							refTable = Catalog._Qualify(OracleCatalog._String(k[3]) ?? Owner, table);
							refColumn = OracleCatalog._String(k[5]);
						}
						break;
				}
			}
			if(OracleCatalog._String(i[8]) == "N") { flags |= CatalogItemFlag.NOT_NULL; }

			bool virtualColumn = OracleCatalog._Bool(i[10]), identity = OracleCatalog._Bool(i[11]);
			if(virtualColumn || identity) { flags |= CatalogItemFlag.GENERATED; }

			string type = _FormatType(OracleCatalog._String(i[1]) ?? string.Empty, OracleCatalog._String(i[2]), OracleCatalog._Long(i[3]), OracleCatalog._Long(i[4]),
									  OracleCatalog._Long(i[5]), OracleCatalog._Long(i[6]), OracleCatalog._String(i[7]));
			string? @default = (identity ? null : OracleCatalog._NullIfEmpty(OracleCatalog._String(i[9])));

			rval.Add(new OracleColumnItem(Catalog, folder, this, name, (rval.Count + 1), type, @default, flags, virtualColumn,
										  (identity ? (OracleCatalog._String(i[12]) ?? "BY DEFAULT") : null), OracleCatalog._NullIfEmpty(OracleCatalog._String(i[13])), refTable, refColumn));
		}
		return rval;
	}


	/// <summary>Loads the constraints.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the primary key, the unique constraints, the foreign keys and the check constraints; disabled constraints
	///          have the flag <see cref="CatalogItemFlag.INVALID"/>.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadConstraintsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT k.constraint_name, k.constraint_type, k.status, k.deferrable, k.deferred, k.validated, k.generated, k.search_condition_vc, " +
														 "k.delete_rule, r.owner, r.table_name, k.index_owner, k.index_name, k.rely FROM all_constraints k " +
														 "LEFT JOIN all_constraints r ON r.owner = k.r_owner AND r.constraint_name = k.r_constraint_name " +
														 "WHERE k.owner = :o AND k.table_name = :t AND k.constraint_type IN ('P', 'U', 'R', 'C')",
														 cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
		List<object?[]> columns = await Catalog._QueryAsync("SELECT cc.constraint_name, cc.column_name, rc.column_name FROM all_cons_columns cc " +
															"JOIN all_constraints k ON k.owner = cc.owner AND k.constraint_name = cc.constraint_name " +
															"LEFT JOIN all_cons_columns rc ON rc.owner = k.r_owner AND rc.constraint_name = k.r_constraint_name AND rc.position = cc.position " +
															"WHERE cc.owner = :o AND cc.table_name = :t ORDER BY cc.constraint_name, cc.position",
															cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);

		List<(CatalogConstraintType Type, ICatalogItem Item)> rval = [];
		foreach(object?[] i in rows)
		{
			string name = OracleCatalog._String(i[0])!, condition = (OracleCatalog._String(i[7]) ?? string.Empty);
			bool named = (OracleCatalog._String(i[6]) != "GENERATED NAME");
			CatalogConstraintType type;
			switch(OracleCatalog._String(i[1]))
			{
				case "P": type = CatalogConstraintType.PRIMARY_KEY; break;
				case "U": type = CatalogConstraintType.UNIQUE; break;
				case "R": type = CatalogConstraintType.FOREIGN_KEY; break;
				default:
					if((!named) && _NotNull.IsMatch(condition.Trim())) { continue; }
					type = CatalogConstraintType.CHECK;
					break;
			}

			List<object?[]> own = columns.Where(m => OracleCatalog._String(m[0]) == name).ToList();
			string? refTable = (((type == CatalogConstraintType.FOREIGN_KEY) && (OracleCatalog._String(i[10]) is string table)) ? Catalog._Qualify(OracleCatalog._String(i[9]) ?? Owner, table) : null);
			bool enabled = (OracleCatalog._String(i[2]) == "ENABLED");

			List<CatalogProperty> props = [];
			if(type == CatalogConstraintType.FOREIGN_KEY) { props.Add(new CatalogProperty("ondelete", "oracle:property.ondelete".LookUp("On delete"), OracleCatalog._String(i[8]))); }
			if((OracleCatalog._String(i[12]) is string index) && (type is CatalogConstraintType.PRIMARY_KEY or CatalogConstraintType.UNIQUE))
			{
				props.Add(new CatalogProperty("index", "oracle:property.index".LookUp("Index"), Catalog._Qualify(OracleCatalog._String(i[11]) ?? Owner, index)));
			}
			props.Add(new CatalogProperty("enabled", "oracle:property.enabled".LookUp("Enabled"), enabled));
			props.Add(new CatalogProperty("validated", "oracle:property.validated".LookUp("Validated"), (OracleCatalog._String(i[5]) == "VALIDATED")));
			props.Add(new CatalogProperty("deferrable", "oracle:property.deferrable".LookUp("Deferrable"), (OracleCatalog._String(i[3]) == "DEFERRABLE")));
			props.Add(new CatalogProperty("deferred", "oracle:property.deferred".LookUp("Initially deferred"), (OracleCatalog._String(i[4]) == "DEFERRED")));
			if(OracleCatalog._String(i[13]) == "RELY") { props.Add(new CatalogProperty("rely", "oracle:property.rely".LookUp("Rely"), true)); }

			rval.Add((type, new OracleConstraintItem(Catalog, folder, this, name, type, named, own.Select(m => OracleCatalog._String(m[1]) ?? string.Empty).ToList(), refTable,
													 own.Select(m => OracleCatalog._String(m[2])).OfType<string>().ToList(), ((type == CatalogConstraintType.CHECK) ? condition.Trim() : null),
													 enabled, props)));
		}
		return rval.OrderBy(m => m.Type switch { CatalogConstraintType.PRIMARY_KEY => 0, CatalogConstraintType.UNIQUE => 1, CatalogConstraintType.FOREIGN_KEY => 2, _ => 3 })
				   .ThenBy(m => m.Item.Name, StringComparer.Ordinal).Select(m => m.Item).ToList();
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes, the index of the primary key first; LOB indexes are left out. Unusable and invisible indexes
	///          have the flag <see cref="CatalogItemFlag.INVALID"/>.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT i.owner, i.index_name, i.index_type, i.uniqueness, i.status, i.visibility, c.constraint_type, ic.column_name, ic.descend, " +
														 "e.column_expression FROM all_indexes i JOIN all_ind_columns ic ON ic.index_owner = i.owner AND ic.index_name = i.index_name " +
														 "LEFT JOIN all_ind_expressions e ON e.index_owner = ic.index_owner AND e.index_name = ic.index_name AND e.column_position = ic.column_position " +
														 "LEFT JOIN all_constraints c ON c.owner = i.table_owner AND c.table_name = i.table_name AND c.index_owner = i.owner " +
														 "AND c.index_name = i.index_name AND c.constraint_type IN ('P', 'U') " +
														 "WHERE i.table_owner = :o AND i.table_name = :t AND i.index_type <> 'LOB' " +
														 "ORDER BY DECODE(c.constraint_type, 'P', 0, 1), i.index_name, ic.column_position",
														 cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
		List<ICatalogItem> rval = [];
		foreach(IGrouping<(string?, string?), object?[]> i in rows.GroupBy(m => (OracleCatalog._String(m[0]), OracleCatalog._String(m[1]))))
		{
			object?[] head = i.First();
			string owner = i.Key.Item1!, name = i.Key.Item2!, type = (OracleCatalog._String(head[2]) ?? string.Empty), status = (OracleCatalog._String(head[4]) ?? string.Empty);
			string? constraint = OracleCatalog._String(head[6]);
			bool unique = (OracleCatalog._String(head[3]) == "UNIQUE"), primary = (constraint == "P"), visible = (OracleCatalog._String(head[5]) != "INVISIBLE");
			List<string> columns = i.Select(m => (OracleCatalog._NullIfEmpty(OracleCatalog._String(m[9])) ?? Catalog._Quote(OracleCatalog._String(m[7]) ?? string.Empty)) +
												 ((OracleCatalog._String(m[8]) == "DESC") ? " DESC" : string.Empty)).ToList();
			CatalogItemFlag flags = ((unique ? CatalogItemFlag.UNIQUE : CatalogItemFlag.NONE) | (primary ? CatalogItemFlag.PRIMARY_KEY : CatalogItemFlag.NONE) |
									 ((visible && (status != "UNUSABLE")) ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID) | (Flags & CatalogItemFlag.SYSTEM));
			string qualified = Catalog._Qualify(owner, name);
			string fallback = ("CREATE " + (unique ? "UNIQUE " : string.Empty) + ((type == "BITMAP") ? "BITMAP " : string.Empty) + "INDEX " + qualified + " ON " + QualifiedName +
							   " (" + string.Join(", ", columns) + ");\n");

			List<CatalogProperty> props = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
										   new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", columns)),
										   new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), unique),
										   new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), primary),
										   new CatalogProperty("indextype", "oracle:property.indextype".LookUp("Index type"), type),
										   new CatalogProperty("visible", "oracle:property.visible".LookUp("Visible"), visible)];
			if(constraint == "U") { props.Add(new CatalogProperty("constraintindex", "oracle:property.constraintindex".LookUp("Index of a constraint"), true)); }

			rval.Add(new OracleObjectItem(Catalog, folder, CatalogKind.Index, owner, name, "INDEX", flags)
			{
				_Table = this,
				_IsConstraintIndex = (constraint is not null),
				_IsInvisible = (!visible),
				_Properties = m => Task.FromResult<IReadOnlyList<CatalogProperty>>(props),
				_Definition = async m => (await Catalog._UseMetadataAsync((n, o) => OracleCatalog._GetDdlAsync(n, "INDEX", owner, name, o), m).ConfigureAwait(false) ?? fallback)
			});
		}
		return rval;
	}


	/// <summary>Loads the triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers of the table, whatever schema they belong to.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT t.owner, t.trigger_name, t.status, o.status FROM all_triggers t LEFT JOIN all_objects o ON o.owner = t.owner " +
														 "AND o.object_name = t.trigger_name AND o.object_type = 'TRIGGER' WHERE t.table_owner = :o AND t.table_name = :t " +
														 "AND t.base_object_type IN ('TABLE', 'VIEW') ORDER BY t.trigger_name",
														 cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
		return rows.Select(m =>
		{
			OracleObjectItem rval = OracleObjectItem._Trigger(Catalog, folder, OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!, OracleCatalog._Bool(m[2]),
															  (OracleCatalog._String(m[3]) != "INVALID"), (Flags & CatalogItemFlag.SYSTEM));
			return (ICatalogItem) rval;
		}).ToList();
	}


	/// <summary>Loads the tables, views, materialized views and synonyms that a view or materialized view uses.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadUsesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT DISTINCT referenced_owner, referenced_name, referenced_type FROM all_dependencies WHERE owner = :o AND name = :t AND type = :y " +
														 "AND referenced_type IN ('TABLE', 'VIEW', 'MATERIALIZED VIEW', 'SYNONYM') AND NOT (referenced_owner = :o AND referenced_name = :t) " +
														 "ORDER BY 1, 2", cancellationToken, ("o", Owner), ("t", Name), ("y", _ObjectType)).ConfigureAwait(false);
		return _References(folder, rows);
	}


	/// <summary>Creates references from rows of owner, name and object type.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="rows">Rows.</param>
	/// <returns>Returns the references; a table and a materialized view of the same name are one materialized view.</returns>
	private List<ICatalogItem> _References(CatalogFolder folder, List<object?[]> rows)
	{
		HashSet<(string?, string?)> mviews = rows.Where(m => OracleCatalog._String(m[2]) == "MATERIALIZED VIEW").Select(m => (OracleCatalog._String(m[0]), OracleCatalog._String(m[1]))).ToHashSet();
		return rows.Where(m => !((OracleCatalog._String(m[2]) == "TABLE") && mviews.Contains((OracleCatalog._String(m[0]), OracleCatalog._String(m[1])))))
				   .Select(m => (ICatalogItem) new OracleReferenceItem(Catalog, folder, OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!,
																	   OracleSchemaItem._GetKind(OracleCatalog._String(m[2]) ?? string.Empty))).ToList();
	}


	/// <summary>Loads the partitions of the table.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the partitions in their order.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPartitionsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT partition_name, partition_position, high_value, tablespace_name, num_rows, subpartition_count, compression, " +
														 "last_analyzed FROM all_tab_partitions WHERE table_owner = :o AND table_name = :t ORDER BY partition_position",
														 cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);

		return rows.Select(m =>
		{
			string name = OracleCatalog._String(m[0])!;
			List<CatalogProperty> properties = [new("table", "databases:property.table".LookUp("Table"), QualifiedName),
												new("position", "oracle:property.position".LookUp("Position"), m[1]),
												new("highvalue", "oracle:property.highvalue".LookUp("Upper bound"), OracleCatalog._String(m[2])?.Trim()),
												new("tablespace", "oracle:property.tablespace".LookUp("Tablespace"), m[3]),
												new("rows", "oracle:property.rows".LookUp("Rows (statistics)"), m[4]),
												new("subpartitions", "oracle:property.subpartitions".LookUp("Subpartitions"), m[5]),
												new("compression", "oracle:property.compression".LookUp("Compression"), m[6]),
												new("analyzed", "oracle:property.analyzed".LookUp("Last analyzed"), m[7])];
			return (ICatalogItem) new OracleDictionaryItem(Catalog, folder, OracleKinds.Partition, name, CatalogItemFlag.NONE, properties,
														   qualifiedName: QualifiedName + " PARTITION (" + Catalog._Quote(name) + ")",
														   actions: _OracleActions._ForPartition(QualifiedName, Catalog._Quote(name)));
		}).ToList();
	}


	/// <summary>Loads the views and materialized views that use the table or view and the tables that refer to it with foreign
	///          keys.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references, the views first.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadReferencedByAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> views = await Catalog._QueryAsync("SELECT DISTINCT owner, name, type FROM all_dependencies WHERE referenced_owner = :o AND referenced_name = :t " +
														  "AND referenced_type IN ('TABLE', 'VIEW', 'MATERIALIZED VIEW') AND type IN ('VIEW', 'MATERIALIZED VIEW') " +
														  "AND NOT (owner = :o AND name = :t) ORDER BY 1, 2", cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
		List<ICatalogItem> rval = _References(folder, views);
		if(Kind == CatalogKind.View) { return rval; }

		List<object?[]> keys = await Catalog._QueryAsync("SELECT k.owner, k.table_name, k.constraint_name, cc.column_name FROM all_constraints k " +
														 "JOIN all_cons_columns cc ON cc.owner = k.owner AND cc.constraint_name = k.constraint_name " +
														 "WHERE k.constraint_type = 'R' AND k.r_owner = :o AND k.r_constraint_name IN (SELECT c.constraint_name FROM all_constraints c " +
														 "WHERE c.owner = :o AND c.table_name = :t AND c.constraint_type IN ('P', 'U')) ORDER BY 1, 2, 3, cc.position",
														 cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
		foreach(IGrouping<(string?, string?, string?), object?[]> i in keys.GroupBy(m => (OracleCatalog._String(m[0]), OracleCatalog._String(m[1]), OracleCatalog._String(m[2]))))
		{
			rval.Add(new OracleReferenceItem(Catalog, folder, i.Key.Item1!, i.Key.Item2!, CatalogKind.Table, i.Key.Item3, i.Select(m => OracleCatalog._String(m[3]) ?? string.Empty).ToList()));
		}
		return rval;
	}


	/// <summary>Reads the definition with <c>DBMS_METADATA</c>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the user may not read it.</returns>
	private async Task<string?> _ReadDefinitionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		string? ddl = await OracleCatalog._GetDdlAsync(connection, _ObjectType, Owner, Name, cancellationToken).ConfigureAwait(false);
		if(ddl is null)
		{
			if(Kind == CatalogKind.Table) { return null; }

			string sql = ((Kind == CatalogKind.View) ? "SELECT text FROM all_views WHERE owner = :o AND view_name = :t" : "SELECT query FROM all_mviews WHERE owner = :o AND mview_name = :t");
			string? query = OracleCatalog._String((await OracleCatalog._ReadAsync(connection, sql, cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false)).FirstOrDefault()?[0]);
			if(query is null) { return null; }
			return ("CREATE " + ((Kind == CatalogKind.View) ? "OR REPLACE VIEW " : "MATERIALIZED VIEW ") + QualifiedName + " AS\n" + query.Trim().TrimEnd(';') + ";\n");
		}

		StringBuilder rval = new(ddl);
		void append(string? text)
		{
			if(text is not null) { rval.Append('\n').Append(text); }
		}

		string? comments = await OracleCatalog._GetDependentDdlAsync(connection, "COMMENT", Owner, Name, cancellationToken).ConfigureAwait(false);
		if((comments is not null) && (Kind == CatalogKind.MaterializedView))
		{
			comments = OracleCatalog._TrimDdl(string.Join("\n", comments.Split('\n').Where(m => !(m.StartsWith("COMMENT ON MATERIALIZED VIEW ", StringComparison.Ordinal) &&
																							  m.Contains("'snapshot table for snapshot ", StringComparison.Ordinal)))));
		}
		append(comments);
		if(Kind == CatalogKind.Table)
		{
			List<object?[]> indexes = await OracleCatalog._ReadAsync(connection, "SELECT i.owner, i.index_name FROM all_indexes i WHERE i.table_owner = :o AND i.table_name = :t " +
																	 "AND i.index_type <> 'LOB' AND NOT EXISTS (SELECT 1 FROM all_constraints c WHERE c.owner = i.table_owner " +
																	 "AND c.table_name = i.table_name AND c.index_owner = i.owner AND c.index_name = i.index_name " +
																	 "AND c.constraint_type IN ('P', 'U')) ORDER BY i.index_name", cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
			foreach(object?[] i in indexes)
			{
				append(await OracleCatalog._GetDdlAsync(connection, "INDEX", OracleCatalog._String(i[0]), OracleCatalog._String(i[1])!, cancellationToken).ConfigureAwait(false));
			}
		}
		if(Kind != CatalogKind.MaterializedView) { append(await OracleCatalog._GetDependentDdlAsync(connection, "TRIGGER", Owner, Name, cancellationToken).ConfigureAwait(false)); }
		return rval.ToString();
	}


	/// <summary>Writes the definition of a table from its columns, for users who may not read it with <c>DBMS_METADATA</c>.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns <c>CREATE TABLE</c> with the columns and constraints.</returns>
	private async Task<string> _WriteDefinitionAsync(CancellationToken cancellationToken)
	{
		List<string> lines = [];
		foreach(OracleColumnItem i in (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<OracleColumnItem>()) { lines.Add(i._GetDefinitionLine()); }
		if(_Constraints is not null)
		{
			foreach(OracleConstraintItem i in (await _Constraints.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<OracleConstraintItem>()) { lines.Add(i._GetDefinitionClause()); }
		}
		return ("CREATE TABLE " + QualifiedName + "\n(\n    " + string.Join(",\n    ", lines) + "\n);\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the folder of the triggers if its children have been loaded.</summary>
	/// <returns>Returns the folder, NULL if the table has none or it has not been loaded.</returns>
	internal CatalogFolder? _GetLoadedTriggers()
	{
		return ((_Triggers?.ChildrenLoaded == true) ? _Triggers : null);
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
	public new OracleCatalog Catalog
	{
		get { return (OracleCatalog) base.Catalog; }
	}


	/// <summary>Gets the schema.</summary>
	public OracleSchemaItem Schema
	{
		get;
	}


	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get { return Schema.Name; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify(Owner, Name); }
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
		_Partitions?.Invalidate();
		_Triggers?.Invalidate();
		_Uses?.Invalidate();
		_ReferencedBy.Invalidate();
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _OracleActions._ForTable(this);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [_Columns];
		if(_Constraints is not null) { rval.Add(_Constraints); }
		if(_Indexes is not null) { rval.Add(_Indexes); }
		if(_Partitions is not null) { rval.Add(_Partitions); }
		if(_Triggers is not null) { rval.Add(_Triggers); }
		if(_Uses is not null) { rval.Add(_Uses); }
		rval.Add(_ReferencedBy);
		return Task.FromResult<IReadOnlyList<ICatalogItem>>(rval);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string? rval = await Catalog._UseMetadataAsync(_ReadDefinitionAsync, cancellationToken).ConfigureAwait(false);
		if((rval is null) && (Kind == CatalogKind.Table)) { rval = await _WriteDefinitionAsync(cancellationToken).ConfigureAwait(false); }
		return rval;
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), Kind.Text),
									  new CatalogProperty("owner", "oracle:property.owner".LookUp("Owner"), Owner)];
		object?[]? obj = (await Catalog._QueryAsync("SELECT o.status, o.created, o.last_ddl_time, c.comments FROM all_objects o LEFT JOIN all_tab_comments c ON c.owner = o.owner " +
													"AND c.table_name = o.object_name WHERE o.owner = :o AND o.object_name = :t AND o.object_type = :y AND o.subobject_name IS NULL",
													cancellationToken, ("o", Owner), ("t", Name), ("y", _ObjectType)).ConfigureAwait(false)).FirstOrDefault();
		if(obj is not null)
		{
			rval.Add(new CatalogProperty("status", "oracle:property.status".LookUp("Status"), OracleCatalog._String(obj[0])));
			rval.Add(new CatalogProperty("created", "oracle:property.created".LookUp("Created"), obj[1]));
			rval.Add(new CatalogProperty("changed", "oracle:property.changed".LookUp("Last changed"), obj[2]));
		}

		if(Kind == CatalogKind.Table)
		{
			object?[]? row = (await Catalog._QueryAsync("SELECT tablespace_name, num_rows, blocks, avg_row_len, last_analyzed, temporary, duration, iot_type, partitioned, logging, compression " +
														"FROM all_tables WHERE owner = :o AND table_name = :t", cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is not null)
			{
				rval.Add(new CatalogProperty("tablespace", "oracle:property.tablespace".LookUp("Tablespace"), OracleCatalog._String(row[0])));
				rval.Add(new CatalogProperty("rows", "oracle:property.rows".LookUp("Rows (statistics)"), OracleCatalog._Long(row[1])));
				rval.Add(new CatalogProperty("blocks", "oracle:property.blocks".LookUp("Blocks (statistics)"), OracleCatalog._Long(row[2])));
				rval.Add(new CatalogProperty("rowlength", "oracle:property.rowlength".LookUp("Average row length (bytes)"), OracleCatalog._Long(row[3])));
				rval.Add(new CatalogProperty("analyzed", "oracle:property.analyzed".LookUp("Last analyzed"), row[4]));
				rval.Add(new CatalogProperty("temporary", "oracle:property.temporary".LookUp("Temporary"),
											 (OracleCatalog._Bool(row[5]) ? (OracleCatalog._String(row[6]) ?? "YES") : "NO")));
				rval.Add(new CatalogProperty("organization", "oracle:property.organization".LookUp("Organization"), ((OracleCatalog._String(row[7]) == "IOT") ? "INDEX" : "HEAP")));
				rval.Add(new CatalogProperty("partitioned", "oracle:property.partitioned".LookUp("Partitioned"), OracleCatalog._Bool(row[8])));
				rval.Add(new CatalogProperty("logging", "oracle:property.logging".LookUp("Logging"), OracleCatalog._Bool(row[9])));
				rval.Add(new CatalogProperty("compression", "oracle:property.compression".LookUp("Compression"), OracleCatalog._String(row[10])));
			}
		}
		else if(Kind == CatalogKind.View)
		{
			object?[]? row = (await Catalog._QueryAsync("SELECT read_only, editioning_view FROM all_views WHERE owner = :o AND view_name = :t",
														cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is not null)
			{
				rval.Add(new CatalogProperty("readonly", "oracle:property.readonly".LookUp("Read only"), OracleCatalog._Bool(row[0])));
				rval.Add(new CatalogProperty("editioning", "oracle:property.editioning".LookUp("Editioning view"), OracleCatalog._Bool(row[1])));
			}
		}
		else
		{
			object?[]? row = (await Catalog._QueryAsync("SELECT refresh_mode, refresh_method, build_mode, last_refresh_date, staleness, updatable, rewrite_enabled FROM all_mviews " +
														"WHERE owner = :o AND mview_name = :t", cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is not null)
			{
				rval.Add(new CatalogProperty("refreshmode", "oracle:property.refreshmode".LookUp("Refresh mode"), OracleCatalog._String(row[0])));
				rval.Add(new CatalogProperty("refreshmethod", "oracle:property.refreshmethod".LookUp("Refresh method"), OracleCatalog._String(row[1])));
				rval.Add(new CatalogProperty("buildmode", "oracle:property.buildmode".LookUp("Build mode"), OracleCatalog._String(row[2])));
				rval.Add(new CatalogProperty("refreshed", "oracle:property.refreshed".LookUp("Last refresh"), row[3]));
				rval.Add(new CatalogProperty("staleness", "oracle:property.staleness".LookUp("Staleness"), OracleCatalog._String(row[4])));
				rval.Add(new CatalogProperty("updatable", "oracle:property.updatable".LookUp("Updatable"), OracleCatalog._Bool(row[5])));
				rval.Add(new CatalogProperty("rewrite", "oracle:property.rewrite".LookUp("Query rewrite"), OracleCatalog._Bool(row[6])));
			}
		}
		if(obj is not null) { rval.Add(new CatalogProperty("comment", "oracle:property.comment".LookUp("Comment"), OracleCatalog._NullIfEmpty(OracleCatalog._String(obj[3])))); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables are updatable; views and materialized views are not.</remarks>
	public bool IsUpdatable
	{
		get { return (Kind == CatalogKind.Table); }
	}


	/// <inheritdoc/>
	public bool? HasForeignKeys
	{
		get { return ((Kind == CatalogKind.Table) ? _ForeignKeys : false); }
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Cast<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>Returns the columns of the primary key, otherwise those of the enabled unique constraint with the fewest columns
	///          whose columns are all <c>NOT NULL</c>, otherwise the pseudo column <see cref="ROWID"/>. Views and materialized
	///          views return an empty list.</remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		if(Kind != CatalogKind.Table) { return []; }

		List<object?[]> rows = await Catalog._QueryAsync(_KEY_COLUMNS, cancellationToken, ("o", Owner), ("t", Name)).ConfigureAwait(false);
		HashSet<string> notNull = (await GetColumnsAsync(cancellationToken).ConfigureAwait(false)).Where(m => ((ICatalogItem) m).Flags.HasFlag(CatalogItemFlag.NOT_NULL))
								  .Select(m => ((ICatalogItem) m).Name).ToHashSet(StringComparer.Ordinal);
		List<string>? rval = null;
		foreach(IGrouping<string, object?[]> i in rows.Where(m => OracleCatalog._String(m[6]) == "ENABLED").GroupBy(m => OracleCatalog._String(m[0]) ?? string.Empty))
		{
			string type = (OracleCatalog._String(i.First()[1]) ?? string.Empty);
			if(type == "P") { return i.Select(m => OracleCatalog._String(m[2]) ?? string.Empty).ToList(); }
			if((type != "U") || i.Any(m => !notNull.Contains(OracleCatalog._String(m[2]) ?? string.Empty))) { continue; }
			if((rval is null) || (i.Count() < rval.Count)) { rval = i.Select(m => OracleCatalog._String(m[2])!).ToList(); }
		}
		return (rval ?? [ROWID]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables are renamed with <c>ALTER TABLE … RENAME TO</c>; views of the schema of the session user with
	///          <c>RENAME</c>. Materialized views and objects of schemas that Oracle maintains cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return _OracleActions._CanRename(this); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_OracleActions._GetRenameStatements(this, name));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _OracleActions._RenameAsync(this, name, cancellationToken);
	}
}
