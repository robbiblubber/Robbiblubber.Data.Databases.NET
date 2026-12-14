namespace Robbiblubber.Data.Databases.Sqlite;

using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class represents a constraint of an SQLite table: the primary key, a foreign key, a UNIQUE or a CHECK
///          constraint.</summary>
/// <remarks><para>The constraints are read from the CREATE TABLE statement (<see cref="SqliteTableDefinition"/>), also those that
///          are declared with a column.</para>
///          <para>A constraint without a name has a short text as its name, for example <c>CHECK (total &gt; 0)</c>; its definition
///          is the constraint as it is written in CREATE TABLE.</para>
///          <para>Foreign keys, UNIQUE and CHECK constraints of user tables can be dropped; this rebuilds the table
///          (<see cref="SqliteCatalog.ApplyTableAsync"/>). The primary key is changed with the columns.</para></remarks>
public sealed partial class SqliteConstraintItem: CatalogItemBase, IConstraintItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of the condition of a CHECK constraint in the short text.</summary>
	private const int _MAX_EXPRESSION = 48;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Constraint as it is written in CREATE TABLE.</summary>
	private readonly string _Definition;

	/// <summary>Further properties: for example ON DELETE of a foreign key.</summary>
	private readonly IReadOnlyList<CatalogProperty> _Properties;

	/// <summary>Definition of the table the constraint has been read from, NULL if unknown.</summary>
	private readonly SqliteTableDefinition? _TableDefinition;

	/// <summary>CREATE statements of the indexes and triggers of the table, which a rebuild creates again.</summary>
	private readonly IReadOnlyList<string> _Dependents;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="table">Table.</param>
	/// <param name="type">Type of the constraint.</param>
	/// <param name="name">Name of the constraint, NULL if it has none.</param>
	/// <param name="sql">Constraint as it is written in CREATE TABLE.</param>
	/// <param name="columns">Columns, empty for a CHECK constraint.</param>
	/// <param name="referencedTable">Name of the referenced table of a foreign key, unquoted; NULL for other constraints.</param>
	/// <param name="referencedColumns">Referenced columns of a foreign key.</param>
	/// <param name="expression">Condition of a CHECK constraint.</param>
	/// <param name="properties">Further properties.</param>
	/// <param name="definition">Definition of the table the constraint has been read from, NULL if unknown.</param>
	/// <param name="dependents">CREATE statements of the indexes and triggers of the table.</param>
	internal SqliteConstraintItem(SqliteCatalog catalog, ICatalogItem parent, SqliteTableItem table, CatalogConstraintType type, string? name, string sql,
								  IReadOnlyList<string> columns, string? referencedTable = null, IReadOnlyList<string>? referencedColumns = null,
								  string? expression = null, IReadOnlyList<CatalogProperty>? properties = null,
								  SqliteTableDefinition? definition = null, IReadOnlyList<string>? dependents = null):
								  base(catalog, parent, (string.IsNullOrWhiteSpace(name) ? _GetShortText(type, columns, referencedTable, referencedColumns, expression) : name),
									   CatalogKind.Constraint, false)
	{
		Table = table;
		ConstraintType = type;
		IsNamed = (!string.IsNullOrWhiteSpace(name));
		Columns = columns;
		ReferencedTableName = referencedTable;
		ReferencedTable = ((referencedTable is null) ? null : (table.Database._Prefix + SqliteLanguage.Instance.QuoteIdentifier(referencedTable)));
		ReferencedColumns = (referencedColumns ?? []);
		Expression = expression;
		_Definition = sql;
		_Properties = (properties ?? []);
		_TableDefinition = definition;
		_Dependents = (dependents ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the short text of a constraint.</summary>
	/// <param name="type">Type.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="referencedTable">Referenced table, unquoted.</param>
	/// <param name="referencedColumns">Referenced columns.</param>
	/// <param name="expression">Condition of a CHECK constraint.</param>
	/// <returns>Returns the text, for example <c>FOREIGN KEY (customer_id) → customers (id)</c>.</returns>
	internal static string _GetShortText(CatalogConstraintType type, IReadOnlyList<string> columns, string? referencedTable, IReadOnlyList<string>? referencedColumns,
										 string? expression)
	{
		string list = string.Join(", ", columns);

		switch(type)
		{
			case CatalogConstraintType.PRIMARY_KEY: return ("PRIMARY KEY (" + list + ")");
			case CatalogConstraintType.UNIQUE: return ("UNIQUE (" + list + ")");
			case CatalogConstraintType.FOREIGN_KEY:
				string target = (referencedTable ?? string.Empty);
				if((referencedColumns is not null) && (referencedColumns.Count > 0)) { target += " (" + string.Join(", ", referencedColumns) + ")"; }
				return ("FOREIGN KEY (" + list + ") → " + target);
		}

		string text = _Whitespace().Replace((expression ?? string.Empty).Trim(), " ");
		if(text.Length > _MAX_EXPRESSION) { text = (text[..(_MAX_EXPRESSION - 1)].TrimEnd() + "…"); }
		return ("CHECK (" + text + ")");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the constraint can be dropped: a foreign key, UNIQUE or CHECK constraint of a user table.</summary>
	internal bool _CanDrop
	{
		get { return ((ConstraintType != CatalogConstraintType.PRIMARY_KEY) && (_TableDefinition is not null) && (!Table.Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the definition of a table without this constraint.</summary>
	/// <param name="definition">Definition of the table; NULL for the definition the constraint has been read from.</param>
	/// <returns>Returns a copy of the definition without the constraint, NULL if the definition does not have it.</returns>
	internal SqliteTableDefinition? _GetTargetDefinition(SqliteTableDefinition? definition = null)
	{
		definition ??= _TableDefinition;
		if(definition is null) { return null; }

		SqliteTableDefinition rval = definition.Clone();
		int removed = ConstraintType switch
		{
			CatalogConstraintType.FOREIGN_KEY => rval.ForeignKeys.RemoveAll(m => m.ToSql() == _Definition),
			CatalogConstraintType.UNIQUE => rval.Uniques.RemoveAll(m => m.ToSql() == _Definition),
			CatalogConstraintType.CHECK => rval.Checks.RemoveAll(m => m.ToSql() == _Definition),
			_ => 0
		};
		return ((removed > 0) ? rval : null);
	}


	/// <summary>Gets the statements that drop the constraint.</summary>
	/// <returns>Returns the statements of the rebuild, empty if the constraint cannot be dropped.</returns>
	internal IReadOnlyList<string> _GetDropStatements()
	{
		if((!_CanDrop) || (_GetTargetDefinition() is not SqliteTableDefinition target)) { return []; }
		return target.GetStatements(_TableDefinition, _Dependents);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the expression of whitespace.</summary>
	/// <returns>Returns the expression.</returns>
	[GeneratedRegex(@"\s+")]
	private static partial Regex _Whitespace();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public SqliteTableItem Table
	{
		get;
	}


	/// <summary>Gets the name of the referenced table of a foreign key, unquoted; NULL for other constraints.</summary>
	public string? ReferencedTableName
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
	/// <remarks>Constraints are not addressed by qualified names in SQLite: a named constraint returns its quoted name, a constraint
	///          without a name its short text.</remarks>
	public override string QualifiedName
	{
		get { return (IsNamed ? SqliteLanguage.Instance.QuoteIdentifier(Name) : Name); }
	}


	/// <inheritdoc/>
	/// <remarks>The definition is the constraint as it is written in CREATE TABLE; it is read together with the constraint.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<string?>(_Definition);
	}


	/// <inheritdoc/>
	/// <remarks>Foreign keys, UNIQUE and CHECK constraints of user tables can be dropped; the table is rebuilt.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return (_CanDrop ? [new _SqliteConstraintDropAction()] : []);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		string type = ConstraintType switch
		{
			CatalogConstraintType.PRIMARY_KEY => "sqlite:constraint.pk".LookUp("Primary key"),
			CatalogConstraintType.FOREIGN_KEY => "sqlite:constraint.fk".LookUp("Foreign key"),
			CatalogConstraintType.UNIQUE => "sqlite:constraint.unique".LookUp("Unique"),
			_ => "sqlite:constraint.check".LookUp("Check")
		};

		List<CatalogProperty> rval = [new CatalogProperty("table", "databases:property.table".LookUp("Table"), Table.Name),
									  new CatalogProperty("type", "sqlite:property.constrainttype".LookUp("Type"), type)];
		if(Columns.Count > 0) { rval.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))); }
		if(ReferencedTableName is not null)
		{
			rval.Add(new CatalogProperty("references", "sqlite:property.references".LookUp("References"), ReferencedTableName));
			if(ReferencedColumns.Count > 0)
			{
				rval.Add(new CatalogProperty("referencedcolumns", "sqlite:property.referencedcolumns".LookUp("Referenced columns"), string.Join(", ", ReferencedColumns)));
			}
		}
		if(Expression is not null) { rval.Add(new CatalogProperty("condition", "sqlite:property.condition".LookUp("Condition"), Expression.Trim())); }
		rval.AddRange(_Properties);

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
