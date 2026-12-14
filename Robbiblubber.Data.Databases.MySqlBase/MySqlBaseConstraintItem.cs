namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class represents a constraint of a table of a catalog of the MySQL family: primary key, foreign key, UNIQUE or
///          CHECK constraint.</summary>
/// <remarks><para>The primary key is always called <c>PRIMARY</c> and cannot be named (<see cref="IsNamed"/> is FALSE). UNIQUE
///          constraints are unique indexes; they are also shown in the indexes of the table.</para>
///          <para>MariaDB names a CHECK constraint that is declared with a column after the column.</para></remarks>
public sealed class MySqlBaseConstraintItem: CatalogItemBase, IConstraintItem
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
	/// <param name="columns">Columns.</param>
	/// <param name="referencedTable">Qualified name of the referenced table, NULL for none.</param>
	/// <param name="referencedColumns">Referenced columns.</param>
	/// <param name="expression">Condition of a CHECK constraint, NULL for none.</param>
	/// <param name="properties">Further properties.</param>
	internal MySqlBaseConstraintItem(MySqlBaseCatalog catalog, ICatalogItem parent, MySqlBaseTableItem table, string name, CatalogConstraintType type, IReadOnlyList<string> columns,
									 string? referencedTable, IReadOnlyList<string> referencedColumns, string? expression, IEnumerable<CatalogProperty> properties):
									 base(catalog, parent, name, CatalogKind.Constraint, false, type switch
									 {
										 CatalogConstraintType.PRIMARY_KEY => CatalogItemFlag.PRIMARY_KEY,
										 CatalogConstraintType.FOREIGN_KEY => CatalogItemFlag.FOREIGN_KEY,
										 CatalogConstraintType.UNIQUE => CatalogItemFlag.UNIQUE,
										 _ => CatalogItemFlag.NONE
									 })
	{
		Table = table;
		ConstraintType = type;
		Columns = columns;
		ReferencedTable = referencedTable;
		ReferencedColumns = referencedColumns;
		Expression = expression;

		List<CatalogProperty> rval = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), table.QualifiedName),
									  new CatalogProperty("type", "databases:property.type".LookUp("Type"), _Keyword)];
		if(columns.Count > 0) { rval.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", columns))); }
		if(referencedTable is not null)
		{
			rval.Add(new CatalogProperty("references", "databases:property.references".LookUp("References"), referencedTable + " (" + string.Join(", ", referencedColumns) + ")"));
		}
		if(expression is not null) { rval.Add(new CatalogProperty("condition", "mysqlbase:property.condition".LookUp("Condition"), expression)); }
		rval.AddRange(properties);
		_Properties = rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL keyword of the type, for example <c>FOREIGN KEY</c>.</summary>
	private string _Keyword
	{
		get
		{
			return ConstraintType switch
			{
				CatalogConstraintType.PRIMARY_KEY => "PRIMARY KEY",
				CatalogConstraintType.FOREIGN_KEY => "FOREIGN KEY",
				CatalogConstraintType.UNIQUE => "UNIQUE",
				_ => "CHECK"
			};
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public MySqlBaseTableItem Table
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
	/// <remarks>The primary key has no name of its own; it is always called <c>PRIMARY</c>.</remarks>
	public bool IsNamed
	{
		get { return (ConstraintType != CatalogConstraintType.PRIMARY_KEY); }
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
		get { return (Table.QualifiedName + "." + ((MySqlBaseCatalog) Catalog)._Quote(Name)); }
	}


	/// <inheritdoc/>
	/// <remarks>Constraints of user tables are dropped ("Drop").</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MySqlBaseActions._ForConstraint(this);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>ALTER TABLE … ADD</c> with the constraint as in <c>SHOW CREATE TABLE</c>.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string name = MySqlBaseCatalog._Backtick(Name);
		string? create = await Table._GetCreateTableAsync(cancellationToken).ConfigureAwait(false);
		string? line = ConstraintType switch
		{
			CatalogConstraintType.PRIMARY_KEY => MySqlBaseCatalog._GetCreateLine(create, "PRIMARY KEY "),
			CatalogConstraintType.UNIQUE => MySqlBaseCatalog._GetCreateLine(create, "UNIQUE KEY " + name + " "),
			_ => MySqlBaseCatalog._GetCreateLine(create, "CONSTRAINT " + name + " ")
		};

		if(line is null)
		{
			string columns = string.Join(", ", Columns.Select(MySqlBaseCatalog._Backtick));
			line = ConstraintType switch
			{
				CatalogConstraintType.PRIMARY_KEY => ("PRIMARY KEY (" + columns + ")"),
				CatalogConstraintType.UNIQUE => ("UNIQUE KEY " + name + " (" + columns + ")"),
				CatalogConstraintType.FOREIGN_KEY => ("CONSTRAINT " + name + " FOREIGN KEY (" + columns + ") REFERENCES " + ReferencedTable + " (" +
													  string.Join(", ", ReferencedColumns.Select(MySqlBaseCatalog._Backtick)) + ")"),
				_ => ("CONSTRAINT " + name + " CHECK (" + Expression + ")")
			};
		}
		return ("ALTER TABLE " + Table.QualifiedName + "\n    ADD " + line + ";\n");
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}
}
