namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Localization;



/// <summary>This class represents a foreign key of another table that references a table of a remote connection.</summary>
/// <remarks>The item is named after the referencing table; its target is that table.</remarks>
public sealed class RemoteReferenceItem: CatalogItemBase, IReferenceItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="name">Name of the referencing table.</param>
	/// <param name="target">Qualified name of the referencing table.</param>
	/// <param name="constraintName">Name of the foreign key, NULL if the database does not report one.</param>
	/// <param name="columns">Referencing columns.</param>
	/// <param name="referencedColumns">Referenced columns.</param>
	internal RemoteReferenceItem(RemoteCatalog catalog, ICatalogItem parent, string name, string target, string? constraintName, IReadOnlyList<string> columns,
								 IReadOnlyList<string> referencedColumns): base(catalog, parent, name, CatalogKind.Reference, false)
	{
		TargetQualifiedName = target;
		ConstraintName = constraintName;
		Columns = columns;
		ReferencedColumns = referencedColumns;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the foreign key, NULL if the database does not report one.</summary>
	public string? ConstraintName
	{
		get;
	}


	/// <summary>Gets the referencing columns.</summary>
	public IReadOnlyList<string> Columns
	{
		get;
	}


	/// <summary>Gets the referenced columns.</summary>
	public IReadOnlyList<string> ReferencedColumns
	{
		get;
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
									  new("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns) + " → " + string.Join(", ", ReferencedColumns))];
		if(ConstraintName is not null) { rval.Add(new("constraint", "remote:property.constraint".LookUp("Foreign key"), ConstraintName)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
