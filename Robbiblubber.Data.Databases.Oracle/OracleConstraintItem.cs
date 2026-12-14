namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class represents a constraint of a table of an Oracle catalog: a primary key, a unique constraint, a foreign
///          key or a check constraint.</summary>
/// <remarks><para>Constraints whose name Oracle has generated (<c>SYS_C…</c>) are not named
///          (<see cref="IConstraintItem.IsNamed"/>); their definitions leave the name out.</para>
///          <para>Disabled constraints have the flag <see cref="CatalogItemFlag.INVALID"/>.</para></remarks>
public sealed class OracleConstraintItem: CatalogItemBase, IConstraintItem, IRenameableItem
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
	/// <param name="parent">Parent item.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="type">Type.</param>
	/// <param name="isNamed">Determines if the name has been given by the user.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="referencedTable">Referenced table of a foreign key, NULL for other constraints.</param>
	/// <param name="referencedColumns">Referenced columns of a foreign key.</param>
	/// <param name="expression">Condition of a check constraint, NULL for other constraints.</param>
	/// <param name="isEnabled">Determines if the constraint is enabled.</param>
	/// <param name="properties">Further properties.</param>
	internal OracleConstraintItem(OracleCatalog catalog, ICatalogItem parent, OracleTableItem table, string name, CatalogConstraintType type, bool isNamed, IReadOnlyList<string> columns,
								  string? referencedTable, IReadOnlyList<string> referencedColumns, string? expression, bool isEnabled, IEnumerable<CatalogProperty> properties):
								  base(catalog, parent, name, CatalogKind.Constraint, false, (type switch
								  {
									  CatalogConstraintType.PRIMARY_KEY => CatalogItemFlag.PRIMARY_KEY,
									  CatalogConstraintType.FOREIGN_KEY => CatalogItemFlag.FOREIGN_KEY,
									  CatalogConstraintType.UNIQUE => CatalogItemFlag.UNIQUE,
									  _ => CatalogItemFlag.NONE
								  } | (isEnabled ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID) | (table.Flags & CatalogItemFlag.SYSTEM)))
	{
		Table = table;
		ConstraintType = type;
		IsNamed = isNamed;
		Columns = columns;
		ReferencedTable = referencedTable;
		ReferencedColumns = referencedColumns;
		Expression = expression;
		IsEnabled = isEnabled;

		List<CatalogProperty> rval = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), table.QualifiedName),
									  new CatalogProperty("type", "databases:property.type".LookUp("Type"), _Keyword)];
		if(columns.Count > 0) { rval.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", columns))); }
		if(referencedTable is not null)
		{
			rval.Add(new CatalogProperty("references", "databases:property.references".LookUp("References"), referencedTable + " (" + string.Join(", ", referencedColumns) + ")"));
		}
		if(expression is not null) { rval.Add(new CatalogProperty("condition", "oracle:property.condition".LookUp("Condition"), expression)); }
		rval.AddRange(properties);
		_Properties = rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keyword of the type.</summary>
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
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the clause of the constraint in <c>CREATE TABLE</c> or <c>ALTER TABLE … ADD</c>.</summary>
	/// <returns>Returns the clause, with the name if it has been given by the user.</returns>
	internal string _GetDefinitionClause()
	{
		OracleCatalog catalog = (OracleCatalog) Catalog;
		string columns = string.Join(", ", Columns.Select(catalog._Quote));
		string rval = (IsNamed ? ("CONSTRAINT " + catalog._Quote(Name) + " ") : string.Empty) + ConstraintType switch
		{
			CatalogConstraintType.FOREIGN_KEY => ("FOREIGN KEY (" + columns + ") REFERENCES " + ReferencedTable + " (" + string.Join(", ", ReferencedColumns.Select(catalog._Quote)) + ")" +
												  ((_Properties.FirstOrDefault(m => m.Key == "ondelete")?.Value as string) is string rule && (rule != "NO ACTION") ? (" ON DELETE " + rule) : string.Empty)),
			CatalogConstraintType.CHECK => ("CHECK (" + Expression + ")"),
			_ => (_Keyword + " (" + columns + ")")
		};
		return (IsEnabled ? rval : (rval + " DISABLE"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public OracleTableItem Table
	{
		get;
	}


	/// <summary>Gets if the constraint is enabled.</summary>
	public bool IsEnabled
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
	/// <remarks>Returns FALSE for constraints whose name Oracle has generated.</remarks>
	public bool IsNamed
	{
		get;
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
		get { return (Table.QualifiedName + "." + ((OracleCatalog) Catalog)._Quote(Name)); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _OracleActions._ForConstraint(this);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>ALTER TABLE … ADD</c> from <c>DBMS_METADATA</c>, otherwise written from the properties.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		OracleCatalog catalog = (OracleCatalog) Catalog;
		string type = ((ConstraintType == CatalogConstraintType.FOREIGN_KEY) ? "REF_CONSTRAINT" : "CONSTRAINT");
		string? rval = await catalog._UseMetadataAsync((m, n) => OracleCatalog._GetDdlAsync(m, type, Table.Owner, Name, n), cancellationToken).ConfigureAwait(false);
		return (rval ?? ("ALTER TABLE " + Table.QualifiedName + "\n    ADD " + _GetDefinitionClause() + ";\n"));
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
	/// <remarks>Constraints are renamed with <c>ALTER TABLE … RENAME CONSTRAINT</c>; constraints of tables of schemas that Oracle
	///          maintains cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return (!Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)); }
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
