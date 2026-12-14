namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class represents a primary key, unique, foreign key or check constraint of a table of a SQL Server catalog.</summary>
/// <remarks>Disabled foreign keys and check constraints have the flag <see cref="CatalogItemFlag.INVALID"/>. Default constraints
///          are shown as <see cref="SqlServerObjectItem"/> of the kind <see cref="SqlServerKinds.DefaultConstraint"/>.</remarks>
public sealed class SqlServerConstraintItem: CatalogItemBase, IConstraintItem, IRenameableItem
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
	/// <param name="parent">Folder of the constraints.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="type">Type.</param>
	/// <param name="isNamed">Determines if the user has named the constraint.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="definitionColumns">Columns as the definition lists them: quoted, with <c>DESC</c> for descending key
	///                                 columns.</param>
	/// <param name="referencedTable">Referenced table of a foreign key, NULL for other constraints.</param>
	/// <param name="referencedColumns">Referenced columns of a foreign key.</param>
	/// <param name="expression">Condition of a check constraint, NULL for other constraints.</param>
	/// <param name="isEnabled">Determines if the constraint is enabled.</param>
	/// <param name="clause">Further clause: <c>CLUSTERED</c> or <c>NONCLUSTERED</c> for keys, the referential actions of foreign
	///                      keys; empty for none.</param>
	/// <param name="properties">Further properties.</param>
	internal SqlServerConstraintItem(SqlServerCatalog catalog, ICatalogItem parent, SqlServerTableItem table, string name, CatalogConstraintType type, bool isNamed,
									 IReadOnlyList<string> columns, IReadOnlyList<string> definitionColumns, string? referencedTable, IReadOnlyList<string> referencedColumns, string? expression, bool isEnabled, string clause,
									 IEnumerable<CatalogProperty> properties): base(catalog, parent, name, CatalogKind.Constraint, false, (type switch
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
		_Clause = clause;
		_DefinitionColumns = definitionColumns;

		List<CatalogProperty> rval = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), table.QualifiedName),
									  new CatalogProperty("type", "databases:property.type".LookUp("Type"), _Keyword)];
		if(columns.Count > 0) { rval.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", columns))); }
		if(referencedTable is not null)
		{
			rval.Add(new CatalogProperty("references", "databases:property.references".LookUp("References"), referencedTable + " (" + string.Join(", ", referencedColumns) + ")"));
		}
		if(expression is not null) { rval.Add(new CatalogProperty("condition", "sqlserver:property.condition".LookUp("Condition"), expression)); }
		rval.AddRange(properties);
		_Properties = rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns as the definition lists them.</summary>
	private IReadOnlyList<string> _DefinitionColumns
	{
		get;
	}


	/// <summary>Gets the further clause.</summary>
	private string _Clause
	{
		get;
	}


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

	/// <summary>Gets the clause of the constraint in <c>CREATE TABLE</c>.</summary>
	/// <returns>Returns the clause, for example <c>CONSTRAINT PK_Kunden PRIMARY KEY CLUSTERED (Id)</c>.</returns>
	internal string _GetDefinitionClause()
	{
		string columns = string.Join(", ", _DefinitionColumns);
		string rval = (IsNamed ? ("CONSTRAINT " + SqlServerCatalog._Quote(Name) + " ") : string.Empty) + ConstraintType switch
		{
			CatalogConstraintType.FOREIGN_KEY => ("FOREIGN KEY (" + columns + ") REFERENCES " + ReferencedTable + " (" + string.Join(", ", ReferencedColumns.Select(SqlServerCatalog._Quote)) + ")" + _Clause),
			CatalogConstraintType.CHECK => ("CHECK " + Expression),
			_ => (_Keyword + _Clause + " (" + columns + ")")
		};
		return rval;
	}


	/// <summary>Gets if SQL Server trusts the constraint: it has checked the rows (<c>is_not_trusted</c> is 0).</summary>
	internal bool _IsTrusted
	{
		get { return ((_Properties.FirstOrDefault(m => m.Key == "trusted")?.Value as bool?) ?? true); }
	}


	/// <summary>Gets the statement that disables the constraint after it has been created.</summary>
	/// <returns>Returns the statement, NULL if the constraint is enabled.</returns>
	internal string? _GetDisableStatement()
	{
		if(IsEnabled) { return null; }
		return ("ALTER TABLE " + Table.LocalName + " NOCHECK CONSTRAINT " + SqlServerCatalog._Quote(Name) + ";");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public SqlServerTableItem Table
	{
		get;
	}


	/// <summary>Gets if the constraint is enabled.</summary>
	public bool IsEnabled
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Table.QualifiedName + "." + SqlServerCatalog._Quote(Name)); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _SqlServerActions._ForConstraint(this);
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string rval = ("ALTER TABLE " + Table.LocalName + "\n    ADD " + _GetDefinitionClause() + ";\n");
		if(_GetDisableStatement() is string disable) { rval += disable + "\n"; }
		return Task.FromResult<string?>(rval);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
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
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool CanRename
	{
		get { return (!Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }
		if(name == Name) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }

		return ValueTask.FromResult<IReadOnlyList<string>>([_SqlServerActions._SpRename(Table.Database, SqlServerCatalog._Qualify(Table.Schema.Name, Name), name, "OBJECT")]);
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		await Table.Catalog._ExecuteInAsync(null, await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
	}
}
