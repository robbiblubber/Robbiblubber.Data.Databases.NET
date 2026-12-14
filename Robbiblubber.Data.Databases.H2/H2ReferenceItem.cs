namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Localization;



/// <summary>This class represents a foreign key of another table that references a table of an H2 database.</summary>
/// <remarks>The item is named after the referencing table; its target is that table.</remarks>
public sealed class H2ReferenceItem: CatalogItemBase, IReferenceItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Foreign key.</summary>
	private readonly H2TableItem._Constraint _Constraint;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="constraint">Foreign key of the referencing table.</param>
	internal H2ReferenceItem(H2Catalog catalog, ICatalogItem parent, H2TableItem._Constraint constraint): base(catalog, parent, constraint.Table, CatalogKind.Reference, false)
	{
		_Constraint = constraint;
		TargetQualifiedName = catalog._Qualify(constraint.Schema, constraint.Table);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the foreign key.</summary>
	public string ConstraintName
	{
		get { return _Constraint.Name; }
	}


	/// <summary>Gets the referencing columns.</summary>
	public IReadOnlyList<string> Columns
	{
		get { return _Constraint.Columns; }
	}


	/// <summary>Gets the referenced columns.</summary>
	public IReadOnlyList<string> ReferencedColumns
	{
		get { return _Constraint.ReferencedColumns; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IReferenceItem                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public CatalogKind TargetKind
	{
		get { return CatalogKind.Table; }
	}


	/// <inheritdoc/>
	public string TargetQualifiedName
	{
		get;
	}


	/// <inheritdoc/>
	public async ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default)
	{
		return await Catalog.FindAsync(TargetQualifiedName, CatalogKind.Table, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new("table", "databases:property.table".LookUp("Table"), TargetQualifiedName),
									  new("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns) + " → " + string.Join(", ", ReferencedColumns)),
									  new("constraint", "h2:property.constraint".LookUp("Foreign key"), ConstraintName)];

		if(_Constraint.DeleteRule is string onDelete) { rval.Add(new("ondelete", "h2:property.ondelete".LookUp("On delete"), onDelete)); }
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
