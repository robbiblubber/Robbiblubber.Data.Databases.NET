namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Localization;



/// <summary>This class represents a constraint of a table of an H2 database in the catalog: the primary key, a unique
///          constraint, a foreign key or a check constraint.</summary>
public sealed class H2ConstraintItem: CatalogItemBase, IConstraintItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Constraint.</summary>
	private readonly H2TableItem._Constraint _Constraint;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="table">Table.</param>
	/// <param name="constraint">Constraint.</param>
	internal H2ConstraintItem(H2Catalog catalog, ICatalogItem parent, H2TableItem table, H2TableItem._Constraint constraint):
			 base(catalog, parent, constraint.Name, CatalogKind.Constraint, false, (table.Flags & CatalogItemFlag.SYSTEM))
	{
		_Constraint = constraint;
		Table = table;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the definition from the metadata.</summary>
	/// <returns>Returns an <c>ALTER TABLE … ADD CONSTRAINT</c> statement.</returns>
	private string _BuildDefinition()
	{
		H2Language lang = H2Language.Instance;
		string columns = string.Join(", ", Columns.Select(lang.QuoteIdentifier));
		string rval = ("ALTER TABLE " + Table.QualifiedName + " ADD CONSTRAINT " + lang.QuoteIdentifier(Name) + " ");

		rval += ConstraintType switch
		{
			CatalogConstraintType.PRIMARY_KEY => ("PRIMARY KEY(" + columns + ")"),
			CatalogConstraintType.UNIQUE => ("UNIQUE(" + columns + ")"),
			CatalogConstraintType.FOREIGN_KEY => ("FOREIGN KEY(" + columns + ") REFERENCES " + ReferencedTable + "(" + string.Join(", ", ReferencedColumns.Select(lang.QuoteIdentifier)) + ")" +
												  (((OnUpdate is null) || (OnUpdate == "RESTRICT")) ? string.Empty : (" ON UPDATE " + OnUpdate)) +
												  (((OnDelete is null) || (OnDelete == "RESTRICT")) ? string.Empty : (" ON DELETE " + OnDelete))),
			_ => ("CHECK(" + Expression + ")")
		};
		return (rval + ";");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new H2Catalog Catalog
	{
		get { return (H2Catalog) base.Catalog; }
	}


	/// <summary>Gets the table.</summary>
	public H2TableItem Table
	{
		get;
	}


	/// <summary>Gets the rule on update of a foreign key, for example <c>CASCADE</c>; NULL for other constraints.</summary>
	public string? OnUpdate
	{
		get { return _Constraint.UpdateRule; }
	}


	/// <summary>Gets the rule on delete of a foreign key, for example <c>CASCADE</c>; NULL for other constraints.</summary>
	public string? OnDelete
	{
		get { return _Constraint.DeleteRule; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IConstraintItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public CatalogConstraintType ConstraintType
	{
		get
		{
			return _Constraint.Type switch
			{
				"PRIMARY KEY" => CatalogConstraintType.PRIMARY_KEY,
				"FOREIGN KEY" => CatalogConstraintType.FOREIGN_KEY,
				"UNIQUE" => CatalogConstraintType.UNIQUE,
				_ => CatalogConstraintType.CHECK
			};
		}
	}


	/// <inheritdoc/>
	/// <remarks>H2 names every constraint; generated names start with <c>CONSTRAINT_</c>.</remarks>
	public bool IsNamed
	{
		get { return (!Name.StartsWith("CONSTRAINT_", StringComparison.Ordinal)); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> Columns
	{
		get { return _Constraint.Columns; }
	}


	/// <inheritdoc/>
	public string? ReferencedTable
	{
		get { return _Constraint._GetReferencedTable(Catalog); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> ReferencedColumns
	{
		get { return _Constraint.ReferencedColumns; }
	}


	/// <inheritdoc/>
	public string? Expression
	{
		get { return _Constraint.Check; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify(_Constraint.Schema, Name); }
	}


	/// <inheritdoc/>
	/// <remarks>The statement of the table script; built from the metadata if the script does not contain it.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string marker = (" ADD CONSTRAINT " + H2Catalog._ScriptName(_Constraint.Schema, Name) + " ");
		IReadOnlyList<string> statements = await Table._ScriptAsync(cancellationToken).ConfigureAwait(false);

		return (statements.FirstOrDefault(m => m.Contains(marker, StringComparison.Ordinal)) ?? _BuildDefinition());
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new("type", "databases:property.type".LookUp("Type"), _Constraint.Type)];

		if(Columns.Count > 0) { rval.Add(new("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))); }
		if(ReferencedTable is not null)
		{
			rval.Add(new("references", "databases:property.references".LookUp("References"), ReferencedTable + "(" + string.Join(", ", ReferencedColumns) + ")"));
		}
		if(OnUpdate is not null) { rval.Add(new("onupdate", "h2:property.onupdate".LookUp("On update"), OnUpdate)); }
		if(OnDelete is not null) { rval.Add(new("ondelete", "h2:property.ondelete".LookUp("On delete"), OnDelete)); }
		if(Expression is not null) { rval.Add(new("check", "h2:property.check".LookUp("Condition"), Expression)); }
		if(_Constraint.Remarks is not null) { rval.Add(new("remarks", "h2:property.remarks".LookUp("Comment"), _Constraint.Remarks)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_OWNER),
									 m => "ALTER TABLE " + Table.QualifiedName + " DROP CONSTRAINT " + m.QualifiedName)];
	}
}
