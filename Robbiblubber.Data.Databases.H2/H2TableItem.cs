namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Localization;



/// <summary>This class represents a table or view of an H2 database in the catalog.</summary>
/// <remarks>Tables have folders for columns, constraints, indexes, triggers and the foreign keys of other tables that reference
///          them; views have folders for columns and triggers. The definition is the one H2 scripts
///          (<c>SCRIPT NODATA … TABLE</c>): <c>CREATE TABLE</c> or <c>CREATE VIEW</c> with constraints, indexes, triggers and
///          comments.</remarks>
public sealed class H2TableItem: CatalogItemBase, ITableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of the drop actions.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Order of the constraint types.</summary>
	private static readonly string[] _CONSTRAINT_ORDER = ["PRIMARY KEY", "UNIQUE", "FOREIGN KEY", "CHECK"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Row of <c>INFORMATION_SCHEMA.TABLES</c>.</summary>
	private readonly _H2Row _Row;

	/// <summary>Folder of the columns.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Folder of the constraints, NULL for views.</summary>
	private readonly CatalogFolder? _Constraints;

	/// <summary>Folder of the indexes, NULL for views.</summary>
	private readonly CatalogFolder? _Indexes;

	/// <summary>Folder of the triggers.</summary>
	private readonly CatalogFolder _Triggers;

	/// <summary>Folder of the referencing foreign keys, NULL for views.</summary>
	private readonly CatalogFolder? _ReferencedBy;

	/// <summary>Constraints, NULL until they have been read.</summary>
	private IReadOnlyList<_Constraint>? _ConstraintInfo = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="row">Row of <c>INFORMATION_SCHEMA.TABLES</c>.</param>
	/// <param name="flags">Flags of the schema.</param>
	internal H2TableItem(H2Catalog catalog, ICatalogItem parent, string schema, _H2Row row, CatalogItemFlag flags):
			 base(catalog, parent, (row._Text("TABLE_NAME") ?? string.Empty), ((row._Text("TABLE_TYPE") == "VIEW") ? CatalogKind.View : CatalogKind.Table), true,
				  (flags & CatalogItemFlag.SYSTEM))
	{
		_Row = row;
		SchemaName = schema;
		IsView = (row._Text("TABLE_TYPE") == "VIEW");

		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		_Triggers = new(catalog, this, "databases:folder.triggers", "Triggers", _LoadTriggersAsync, contentKind: CatalogKind.Trigger);
		if(!IsView)
		{
			_Constraints = new(catalog, this, "databases:folder.constraints", "Constraints", _LoadConstraintsAsync, contentKind: CatalogKind.Constraint);
			_Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index);
			_ReferencedBy = new(catalog, this, "databases:folder.referencedby", "Referenced by", _LoadReferencedByAsync, contentKind: CatalogKind.Reference);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the query that reads constraints with their columns, referenced tables and conditions.</summary>
	/// <param name="condition">Condition on the tables <c>TC</c> (constraint) and <c>UC</c> (referenced unique constraint).</param>
	/// <returns>Returns the query.</returns>
	internal static string _ConstraintQuery(string condition)
	{
		return "SELECT TC.TABLE_SCHEMA, TC.TABLE_NAME, TC.CONSTRAINT_NAME, TC.CONSTRAINT_TYPE, TC.REMARKS, K.COLUMN_NAME, K.ORDINAL_POSITION, " +
			   "RC.UPDATE_RULE, RC.DELETE_RULE, UC.TABLE_SCHEMA AS REF_SCHEMA, UC.TABLE_NAME AS REF_TABLE, UK.COLUMN_NAME AS REF_COLUMN, CC.CHECK_CLAUSE " +
			   "FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS TC " +
			   "LEFT JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE K ON K.CONSTRAINT_SCHEMA = TC.CONSTRAINT_SCHEMA AND K.CONSTRAINT_NAME = TC.CONSTRAINT_NAME " +
			   "LEFT JOIN INFORMATION_SCHEMA.REFERENTIAL_CONSTRAINTS RC ON RC.CONSTRAINT_SCHEMA = TC.CONSTRAINT_SCHEMA AND RC.CONSTRAINT_NAME = TC.CONSTRAINT_NAME " +
			   "LEFT JOIN INFORMATION_SCHEMA.TABLE_CONSTRAINTS UC ON UC.CONSTRAINT_SCHEMA = RC.UNIQUE_CONSTRAINT_SCHEMA AND UC.CONSTRAINT_NAME = RC.UNIQUE_CONSTRAINT_NAME " +
			   "LEFT JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE UK ON UK.CONSTRAINT_SCHEMA = UC.CONSTRAINT_SCHEMA AND UK.CONSTRAINT_NAME = UC.CONSTRAINT_NAME " +
			   "AND UK.ORDINAL_POSITION = K.POSITION_IN_UNIQUE_CONSTRAINT " +
			   "LEFT JOIN INFORMATION_SCHEMA.CHECK_CONSTRAINTS CC ON CC.CONSTRAINT_SCHEMA = TC.CONSTRAINT_SCHEMA AND CC.CONSTRAINT_NAME = TC.CONSTRAINT_NAME " +
			   "WHERE " + condition + " ORDER BY TC.TABLE_SCHEMA, TC.TABLE_NAME, TC.CONSTRAINT_NAME, K.ORDINAL_POSITION";
	}


	/// <summary>Groups the rows of <see cref="_ConstraintQuery"/> by constraint.</summary>
	/// <param name="rows">Rows.</param>
	/// <returns>Returns the constraints.</returns>
	internal static List<_Constraint> _ReadConstraints(IEnumerable<_H2Row> rows)
	{
		return rows.GroupBy(m => (m._Text("TABLE_SCHEMA") ?? string.Empty, m._Text("TABLE_NAME") ?? string.Empty, m._Text("CONSTRAINT_NAME") ?? string.Empty))
				   .Select(m =>
				   {
					   _H2Row f = m.First();
					   return new _Constraint(m.Key.Item1, m.Key.Item2, m.Key.Item3, (f._Text("CONSTRAINT_TYPE") ?? string.Empty),
											  m.Select(n => n._Text("COLUMN_NAME")).OfType<string>().ToList(), f._Text("REF_SCHEMA"), f._Text("REF_TABLE"),
											  m.Select(n => n._Text("REF_COLUMN")).OfType<string>().ToList(), f._Text("UPDATE_RULE"), f._Text("DELETE_RULE"),
											  f._Text("CHECK_CLAUSE"), f._Text("REMARKS"));
				   })
				   .OrderBy(m => Array.IndexOf(_CONSTRAINT_ORDER, m.Type)).ThenBy(m => m.Name, StringComparer.Ordinal)
				   .ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the condition that selects the rows of the table in <c>INFORMATION_SCHEMA</c>.</summary>
	/// <param name="prefix">Prefix of the columns, for example <c>TABLE_</c> or <c>EVENT_OBJECT_</c>.</param>
	/// <returns>Returns the condition.</returns>
	private string _Where(string prefix = "TABLE_")
	{
		return $"{prefix}SCHEMA = {H2Catalog._Literal(SchemaName)} AND {prefix}{((prefix == "EVENT_OBJECT_") ? "TABLE" : "NAME")} = {H2Catalog._Literal(Name)}";
	}


	/// <summary>Gets the constraints; reads them on first access.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the constraints.</returns>
	private async Task<IReadOnlyList<_Constraint>> _GetConstraintsAsync(CancellationToken cancellationToken)
	{
		if(_ConstraintInfo is not null) { return _ConstraintInfo; }
		if(IsView) { return (_ConstraintInfo = []); }

		List<_H2Row> rows = await Catalog._QueryAsync(_ConstraintQuery(_Where("TC.TABLE_")), cancellationToken).ConfigureAwait(false);
		return (_ConstraintInfo = _ReadConstraints(rows));
	}


	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._QueryAsync("SELECT COLUMN_NAME, ORDINAL_POSITION, DATA_TYPE_SQL(TABLE_SCHEMA, TABLE_NAME, 'TABLE', DTD_IDENTIFIER) AS TYPE_SQL, " +
													  "DOMAIN_SCHEMA, DOMAIN_NAME, IS_NULLABLE, COLUMN_DEFAULT, IS_IDENTITY, IDENTITY_GENERATION, GENERATION_EXPRESSION, " +
													  "COLUMN_ON_UPDATE, IS_VISIBLE, REMARKS FROM INFORMATION_SCHEMA.COLUMNS WHERE " + _Where() + " ORDER BY ORDINAL_POSITION",
													  cancellationToken).ConfigureAwait(false);
		IReadOnlyList<_Constraint> constraints = await _GetConstraintsAsync(cancellationToken).ConfigureAwait(false);

		List<ICatalogItem> rval = [];
		foreach(_H2Row i in rows)
		{
			string? name = i._Text("COLUMN_NAME");
			if(name is null) { continue; }

			CatalogItemFlag flags = CatalogItemFlag.NONE;
			if(constraints.Any(m => (m.Type == "PRIMARY KEY") && m.Columns.Contains(name))) { flags |= CatalogItemFlag.PRIMARY_KEY; }
			if(constraints.Any(m => (m.Type == "UNIQUE") && (m.Columns.Count == 1) && (m.Columns[0] == name))) { flags |= CatalogItemFlag.UNIQUE; }
			if(i._Text("IS_NULLABLE") == "NO") { flags |= CatalogItemFlag.NOT_NULL; }
			if(i._Bool("IS_IDENTITY") || (i._Text("GENERATION_EXPRESSION") is not null)) { flags |= CatalogItemFlag.GENERATED; }

			string? refTable = null, refColumn = null;
			_Constraint? fk = constraints.FirstOrDefault(m => (m.Type == "FOREIGN KEY") && m.Columns.Contains(name));
			if(fk is not null)
			{
				flags |= CatalogItemFlag.FOREIGN_KEY;
				refTable = fk._GetReferencedTable(Catalog);
				int n = fk.Columns.IndexOf(name);
				refColumn = ((n < fk.ReferencedColumns.Count) ? fk.ReferencedColumns[n] : null);
			}

			rval.Add(new H2ColumnItem(Catalog, folder, this, name, (rval.Count + 1), i, flags, refTable, refColumn));
		}
		return rval;
	}


	/// <summary>Loads the constraints.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the constraints.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadConstraintsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		_ConstraintInfo = null;
		IReadOnlyList<_Constraint> constraints = await _GetConstraintsAsync(cancellationToken).ConfigureAwait(false);
		return constraints.Select(m => (ICatalogItem) new H2ConstraintItem(Catalog, folder, this, m)).ToList();
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._QueryAsync("SELECT I.INDEX_NAME, I.INDEX_TYPE_NAME, I.IS_GENERATED, I.REMARKS, C.COLUMN_NAME, C.ORDERING_SPECIFICATION " +
													  "FROM INFORMATION_SCHEMA.INDEXES I LEFT JOIN INFORMATION_SCHEMA.INDEX_COLUMNS C ON C.INDEX_SCHEMA = I.INDEX_SCHEMA " +
													  "AND C.INDEX_NAME = I.INDEX_NAME WHERE " + _Where("I.TABLE_") + " ORDER BY I.INDEX_NAME, C.ORDINAL_POSITION",
													  cancellationToken).ConfigureAwait(false);

		return rows.GroupBy(m => (m._Text("INDEX_NAME") ?? string.Empty), StringComparer.Ordinal)
				   .Select(m => (ICatalogItem) new H2IndexItem(Catalog, folder, this, m.Key, m.First(), m.Select(n => n._Text("COLUMN_NAME")).OfType<string>().ToList(),
															   m.Where(n => n._Text("COLUMN_NAME") is not null).Select(n => (n._Text("ORDERING_SPECIFICATION") == "DESC")).ToList()))
				   .ToList();
	}


	/// <summary>Loads the triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._QueryAsync("SELECT TRIGGER_SCHEMA, TRIGGER_NAME, EVENT_MANIPULATION, ACTION_TIMING, ACTION_ORIENTATION, JAVA_CLASS, REMARKS " +
													  "FROM INFORMATION_SCHEMA.TRIGGERS WHERE " + _Where("EVENT_OBJECT_") + " ORDER BY TRIGGER_NAME",
													  cancellationToken).ConfigureAwait(false);
		return rows.Select(m => H2ObjectItem._Trigger(Catalog, folder, (m._Text("TRIGGER_SCHEMA") ?? SchemaName), m, Flags)).ToList();
	}


	/// <summary>Loads the foreign keys of other tables that reference the table.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadReferencedByAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await Catalog._QueryAsync(_ConstraintQuery("TC.CONSTRAINT_TYPE = 'FOREIGN KEY' AND " + _Where("UC.TABLE_")), cancellationToken).ConfigureAwait(false);
		return _ReadConstraints(rows).OrderBy(m => m.Table, StringComparer.Ordinal).ThenBy(m => m.Name, StringComparer.Ordinal)
									 .Select(m => (ICatalogItem) new H2ReferenceItem(Catalog, folder, m)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements of the definition from <c>SCRIPT</c>.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements.</returns>
	internal Task<IReadOnlyList<string>> _ScriptAsync(CancellationToken cancellationToken)
	{
		return Catalog._ScriptAsync(SchemaName, Name, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new H2Catalog Catalog
	{
		get { return (H2Catalog) base.Catalog; }
	}


	/// <summary>Gets the schema name.</summary>
	public string SchemaName
	{
		get;
	}


	/// <summary>Gets if the item is a view.</summary>
	public bool IsView
	{
		get;
	}


	/// <summary>Gets the comment, NULL if there is none.</summary>
	public string? Remarks
	{
		get { return _Row._Text("REMARKS"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of the table for the table editor.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the table no longer exists or is a view.</returns>
	public Task<H2TableDefinition?> GetTableDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return (IsView ? Task.FromResult<H2TableDefinition?>(null) : H2TableDefinition.LoadAsync(Catalog, SchemaName, Name, cancellationToken));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify(SchemaName, Name); }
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
		_ConstraintInfo = null;
		_Columns.Invalidate();
		_Constraints?.Invalidate();
		_Indexes?.Invalidate();
		_Triggers.Invalidate();
		_ReferencedBy?.Invalidate();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		if(IsView) { return Task.FromResult<IReadOnlyList<ICatalogItem>>([_Columns, _Triggers]); }
		return Task.FromResult<IReadOnlyList<ICatalogItem>>([_Columns, _Constraints!, _Indexes!, _Triggers, _ReferencedBy!]);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<string> statements = await _ScriptAsync(cancellationToken).ConfigureAwait(false);
		return ((statements.Count == 0) ? null : string.Join("\n\n", statements));
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<IColumnItem> cols = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		List<CatalogProperty> rval = [new("type", "databases:property.type".LookUp("Type"), (_Row._Text("TABLE_TYPE") ?? string.Empty)),
									  new("columns", "databases:property.columns".LookUp("Columns"), cols.Count)];

		if((!IsView) && (_Row._Text("STORAGE_TYPE") is string storage)) { rval.Add(new("storage", "h2:property.storage".LookUp("Storage"), storage)); }
		if((!IsView) && (_Row._Number("ROW_COUNT_ESTIMATE") is long rows)) { rval.Add(new("rows", "h2:property.rows".LookUp("Rows (estimate)"), rows)); }
		if(Remarks is not null) { rval.Add(new("remarks", "h2:property.remarks".LookUp("Comment"), Remarks)); }

		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Tables can be dropped and emptied (<c>DELETE</c>, because H2 cannot truncate tables that are referenced by foreign
	///          keys), views can be dropped.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		if(IsView) { return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP VIEW " + m.QualifiedName)]; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP TABLE " + m.QualifiedName),
				new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_ITEM),
									 m => "DELETE FROM " + m.QualifiedName)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables are updatable, views are not.</remarks>
	public bool IsUpdatable
	{
		get { return ((!IsView) && (!Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	/// <remarks>NULL until the constraints have been read, for example with the columns.</remarks>
	public bool? HasForeignKeys
	{
		get
		{
			if(IsView) { return false; }
			return _ConstraintInfo?.Any(m => m.Type == "FOREIGN KEY");
		}
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Cast<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>The primary key; without one, the first unique constraint whose columns are all not null.</remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<_Constraint> constraints = await _GetConstraintsAsync(cancellationToken).ConfigureAwait(false);
		if(constraints.FirstOrDefault(m => m.Type == "PRIMARY KEY") is _Constraint pk) { return pk.Columns; }

		IReadOnlyList<IColumnItem> cols = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		foreach(_Constraint i in constraints.Where(m => (m.Type == "UNIQUE") && (m.Columns.Count > 0)))
		{
			if(i.Columns.All(m => cols.Any(n => (n.Name == m) && n.Flags.HasFlag(CatalogItemFlag.NOT_NULL)))) { return i.Columns; }
		}
		return [];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Constraint                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This record describes a constraint.</summary>
	/// <param name="Schema">Schema of the table.</param>
	/// <param name="Table">Table.</param>
	/// <param name="Name">Name.</param>
	/// <param name="Type">Type: <c>PRIMARY KEY</c>, <c>UNIQUE</c>, <c>FOREIGN KEY</c> or <c>CHECK</c>.</param>
	/// <param name="Columns">Columns.</param>
	/// <param name="ReferencedSchema">Schema of the referenced table, NULL for other constraints than foreign keys.</param>
	/// <param name="ReferencedTable">Referenced table, NULL for other constraints than foreign keys.</param>
	/// <param name="ReferencedColumns">Referenced columns.</param>
	/// <param name="UpdateRule">Rule on update, NULL for other constraints than foreign keys.</param>
	/// <param name="DeleteRule">Rule on delete, NULL for other constraints than foreign keys.</param>
	/// <param name="Check">Condition of a check constraint.</param>
	/// <param name="Remarks">Comment.</param>
	internal sealed record _Constraint(string Schema, string Table, string Name, string Type, List<string> Columns, string? ReferencedSchema, string? ReferencedTable,
									   List<string> ReferencedColumns, string? UpdateRule, string? DeleteRule, string? Check, string? Remarks)
	{
		/// <summary>Gets the qualified name of the referenced table.</summary>
		/// <param name="catalog">Catalog.</param>
		/// <returns>Returns the name, NULL for other constraints than foreign keys.</returns>
		internal string? _GetReferencedTable(H2Catalog catalog)
		{
			return ((ReferencedTable is null) ? null : catalog._Qualify((ReferencedSchema ?? Schema), ReferencedTable));
		}
	}
}
