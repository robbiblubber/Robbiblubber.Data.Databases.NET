namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Localization;



/// <summary>This class represents a primary or foreign key of a table of a remote connection in the catalog.</summary>
/// <remarks>The metadata of the host has no unique and check constraints; unique constraints appear as unique indexes.</remarks>
public sealed class RemoteConstraintItem: CatalogItemBase, IConstraintItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="table">Table.</param>
	/// <param name="type">Constraint type.</param>
	/// <param name="name">Name, NULL if the database does not report one.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="referencedTable">Qualified name of the referenced table, NULL for primary keys.</param>
	/// <param name="referencedColumns">Referenced columns.</param>
	/// <param name="updateRule">Rule on update (<c>java.sql.DatabaseMetaData.importedKey…</c>), NULL if not known.</param>
	/// <param name="deleteRule">Rule on delete, NULL if not known.</param>
	internal RemoteConstraintItem(RemoteCatalog catalog, ICatalogItem parent, RemoteTableItem table, CatalogConstraintType type, string? name, IReadOnlyList<string> columns,
								  string? referencedTable, IReadOnlyList<string> referencedColumns, long? updateRule, long? deleteRule):
			 base(catalog, parent, (name ?? _GetUnnamed(type, columns)), CatalogKind.Constraint, false)
	{
		Table = table;
		ConstraintType = type;
		IsNamed = (name is not null);
		Columns = columns;
		ReferencedTable = referencedTable;
		ReferencedColumns = referencedColumns;
		OnUpdate = _GetRule(updateRule);
		OnDelete = _GetRule(deleteRule);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of a constraint without name.</summary>
	/// <param name="type">Constraint type.</param>
	/// <param name="columns">Columns.</param>
	/// <returns>Returns the name, for example <c>PRIMARY KEY (id)</c>.</returns>
	private static string _GetUnnamed(CatalogConstraintType type, IReadOnlyList<string> columns)
	{
		return (((type == CatalogConstraintType.PRIMARY_KEY) ? "PRIMARY KEY" : "FOREIGN KEY") + " (" + string.Join(", ", columns) + ")");
	}


	/// <summary>Gets the SQL text of a referential rule.</summary>
	/// <param name="rule">Rule as JDBC reports it.</param>
	/// <returns>Returns the text, NULL if the rule is not known.</returns>
	private static string? _GetRule(long? rule)
	{
		return rule switch
		{
			0 => "CASCADE",
			1 => "RESTRICT",
			2 => "SET NULL",
			3 => "NO ACTION",
			4 => "SET DEFAULT",
			_ => null
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the definition of the constraint as it appears in <c>CREATE TABLE</c>.</summary>
	/// <returns>Returns the definition.</returns>
	internal string _GetDefinition()
	{
		ISqlLanguage lang = ((RemoteCatalog) Catalog)._Language;
		string rval = (IsNamed ? ("CONSTRAINT " + lang.QuoteIdentifier(Name) + " ") : string.Empty);

		if(ConstraintType == CatalogConstraintType.PRIMARY_KEY) { return (rval + "PRIMARY KEY (" + string.Join(", ", Columns.Select(lang.QuoteIdentifier)) + ")"); }

		rval += ("FOREIGN KEY (" + string.Join(", ", Columns.Select(lang.QuoteIdentifier)) + ") REFERENCES " + ReferencedTable + " (" +
				 string.Join(", ", ReferencedColumns.Select(lang.QuoteIdentifier)) + ")");
		if((OnDelete is not null) && (OnDelete != "NO ACTION") && (OnDelete != "RESTRICT")) { rval += (" ON DELETE " + OnDelete); }
		if((OnUpdate is not null) && (OnUpdate != "NO ACTION") && (OnUpdate != "RESTRICT")) { rval += (" ON UPDATE " + OnUpdate); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public RemoteTableItem Table
	{
		get;
	}


	/// <summary>Gets the rule on update, for example <c>CASCADE</c>; NULL for primary keys or if not known.</summary>
	public string? OnUpdate
	{
		get;
	}


	/// <summary>Gets the rule on delete, for example <c>CASCADE</c>; NULL for primary keys or if not known.</summary>
	public string? OnDelete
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
	/// <remarks>Returns NULL; the host reports no check constraints.</remarks>
	public string? Expression
	{
		get { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<string?>(_GetDefinition());
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new("type", "databases:property.type".LookUp("Type"), ((ConstraintType == CatalogConstraintType.PRIMARY_KEY) ? "PRIMARY KEY" : "FOREIGN KEY")),
									  new("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))];

		if(ReferencedTable is not null)
		{
			rval.Add(new("references", "databases:property.references".LookUp("References"), ReferencedTable + " (" + string.Join(", ", ReferencedColumns) + ")"));
		}
		if(OnUpdate is not null) { rval.Add(new("onupdate", "remote:property.onupdate".LookUp("On update"), OnUpdate)); }
		if(OnDelete is not null) { rval.Add(new("ondelete", "remote:property.ondelete".LookUp("On delete"), OnDelete)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if((!IsNamed) || Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => "ALTER TABLE " + Table.QualifiedName + " DROP CONSTRAINT " + ((RemoteCatalog) Catalog)._Language.QuoteIdentifier(m.Name))];
	}
}
