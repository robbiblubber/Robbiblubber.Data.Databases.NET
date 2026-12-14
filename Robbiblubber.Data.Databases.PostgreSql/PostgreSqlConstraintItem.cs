namespace Robbiblubber.Data.Databases.PostgreSql;

using Robbiblubber.Localization;



/// <summary>This class represents a constraint of a table or foreign table of a PostgreSQL catalog: primary key, foreign key,
///          UNIQUE or CHECK constraint.</summary>
/// <remarks>Exclusion constraints and constraint triggers are not shown as constraints; the definition of the table contains them.</remarks>
public sealed class PostgreSqlConstraintItem: CatalogItemBase, IConstraintItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Properties.</summary>
	private readonly IReadOnlyList<CatalogProperty> _Properties;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item (the constraints folder).</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="type">Type.</param>
	/// <param name="sql">Definition as returned by <c>pg_get_constraintdef</c>.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="referencedTable">Qualified name of the referenced table, NULL for none.</param>
	/// <param name="referencedColumns">Referenced columns.</param>
	/// <param name="expression">Condition of a CHECK constraint, NULL for none.</param>
	/// <param name="properties">Further properties.</param>
	internal PostgreSqlConstraintItem(PostgreSqlCatalog catalog, ICatalogItem parent, PostgreSqlTableItem table, string name, CatalogConstraintType type, string sql,
									  IReadOnlyList<string> columns, string? referencedTable, IReadOnlyList<string> referencedColumns, string? expression,
									  IEnumerable<CatalogProperty> properties): base(catalog, parent, name, CatalogKind.Constraint, false,
																					type switch
																					{
																						CatalogConstraintType.PRIMARY_KEY => CatalogItemFlag.PRIMARY_KEY,
																						CatalogConstraintType.FOREIGN_KEY => CatalogItemFlag.FOREIGN_KEY,
																						CatalogConstraintType.UNIQUE => CatalogItemFlag.UNIQUE,
																						_ => CatalogItemFlag.NONE
																					})
	{
		Table = table;
		ConstraintType = type;
		Sql = sql;
		Columns = columns;
		ReferencedTable = referencedTable;
		ReferencedColumns = referencedColumns;
		Expression = expression;

		List<CatalogProperty> rval = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), table.QualifiedName),
									  new CatalogProperty("type", "databases:property.type".LookUp("Type"), type switch
									  {
										  CatalogConstraintType.PRIMARY_KEY => "PRIMARY KEY",
										  CatalogConstraintType.FOREIGN_KEY => "FOREIGN KEY",
										  CatalogConstraintType.UNIQUE => "UNIQUE",
										  _ => "CHECK"
									  })];
		if(columns.Count > 0) { rval.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", columns))); }
		if(referencedTable is not null) { rval.Add(new CatalogProperty("references", "databases:property.references".LookUp("References"), referencedTable)); }
		if(expression is not null) { rval.Add(new CatalogProperty("condition", "postgresql:property.condition".LookUp("Condition"), expression)); }
		rval.AddRange(properties);
		_Properties = rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public PostgreSqlTableItem Table
	{
		get;
	}


	/// <summary>Gets the definition as returned by <c>pg_get_constraintdef</c>, for example <c>PRIMARY KEY (id)</c>.</summary>
	public string Sql
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IConstraintItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public CatalogConstraintType ConstraintType
	{
		get;
	}


	/// <inheritdoc/>
	/// <remarks>PostgreSQL names all constraints.</remarks>
	public bool IsNamed
	{
		get { return true; }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> Columns
	{
		get;
	}


	/// <inheritdoc/>
	public string? ReferencedTable
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> ReferencedColumns
	{
		get;
	}


	/// <inheritdoc/>
	public string? Expression
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Table.QualifiedName + "." + PostgreSqlCatalog._Quote(Name)); }
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<string?>("ALTER TABLE " + Table.QualifiedName + "\n    ADD CONSTRAINT " + PostgreSqlCatalog._Quote(Name) + " " + Sql + ";\n");
	}


	/// <inheritdoc/>
	/// <remarks>Constraints are dropped ("Drop", "Drop Cascade"), for example a primary key with the foreign keys that refer to it;
	///          constraints of system relations have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string where = ("FROM pg_constraint WHERE conrelid = " + Table.Oid.ToString() + " AND conname = " + PostgreSqlCatalog._Literal(Name));
		return _PostgreSqlActions._Drop("ALTER " + PostgreSqlTableItem._GetKeyword(Table.RelationKind) + " " + Table.QualifiedName + " DROP CONSTRAINT " + PostgreSqlCatalog._Quote(Name),
										"SELECT 'pg_constraint'::regclass::oid, oid, 0 " + where + " UNION ALL SELECT 'pg_class'::regclass::oid, conindid, 0 " + where +
										" AND contype IN ('p', 'u', 'x') AND conindid <> 0",
										(CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_OWNER));
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Constraints of system relations cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return !Table.Flags.HasFlag(CatalogItemFlag.SYSTEM); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_PostgreSqlActions._GetRenameStatements(this, name, m => "ALTER " + PostgreSqlTableItem._GetKeyword(Table.RelationKind) + " " +
																							 Table.QualifiedName + " RENAME CONSTRAINT " + PostgreSqlCatalog._Quote(Name) + " TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _PostgreSqlActions._RenameAsync(this, name, cancellationToken);
	}
}
