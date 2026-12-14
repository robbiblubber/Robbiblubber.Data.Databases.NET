namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class represents a reference to another object of an Oracle catalog: the object a synonym names, an object a
///          view uses, or an object that refers to a table or view (a table with a foreign key, a view or a materialized view).</summary>
/// <remarks>The reference is shown with the qualified name of the object; its definition is the definition of the object.</remarks>
public sealed class OracleReferenceItem: CatalogItemBase, IReferenceItem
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
	/// <param name="owner">Owner of the object.</param>
	/// <param name="name">Name of the object.</param>
	/// <param name="targetKind">Kind of the object.</param>
	/// <param name="constraint">Foreign key of a table that refers to a table, NULL for other references.</param>
	/// <param name="columns">Columns of the foreign key, NULL for other references.</param>
	/// <param name="link">Database link of a remote object, NULL for a local object.</param>
	internal OracleReferenceItem(OracleCatalog catalog, ICatalogItem parent, string owner, string name, CatalogKind targetKind, string? constraint = null,
								 IReadOnlyList<string>? columns = null, string? link = null): base(catalog, parent, name, CatalogKind.Reference, false)
	{
		Owner = owner;
		TargetKind = targetKind;
		Constraint = constraint;
		Columns = (columns ?? []);
		Link = link;

		List<CatalogProperty> properties = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), targetKind.Text),
											new CatalogProperty("owner", "oracle:property.owner".LookUp("Owner"), owner)];
		if(constraint is not null) { properties.Add(new CatalogProperty("constraint", "oracle:property.constraint".LookUp("Constraint"), constraint)); }
		if(Columns.Count > 0) { properties.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))); }
		if(link is not null) { properties.Add(new CatalogProperty("link", "oracle:property.dblink".LookUp("Database link"), link)); }
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner of the object.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets the foreign key of a table that refers to a table, NULL for other references.</summary>
	public string? Constraint
	{
		get;
	}


	/// <summary>Gets the columns of the foreign key; empty for other references.</summary>
	public IReadOnlyList<string> Columns
	{
		get;
	}


	/// <summary>Gets the database link of a remote object, NULL for a local object.</summary>
	public string? Link
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IReferenceItem                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public CatalogKind TargetKind
	{
		get;
	}


	/// <inheritdoc/>
	public string TargetQualifiedName
	{
		get { return (((OracleCatalog) Catalog)._Qualify(Owner, Name) + ((Link is null) ? string.Empty : ("@" + Link))); }
	}


	/// <inheritdoc/>
	/// <remarks>Remote objects are not found.</remarks>
	public async ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default)
	{
		if(Link is not null) { return null; }
		return await ((OracleCatalog) Catalog)._FindInSchemaAsync(Owner, Name, cancellationToken, TargetKind).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string DisplayName
	{
		get { return TargetQualifiedName; }
	}


	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return TargetQualifiedName; }
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		ICatalogItem? target = await GetTargetAsync(cancellationToken).ConfigureAwait(false);
		return ((target is null) ? null : await target.GetDefinitionAsync(cancellationToken).ConfigureAwait(false));
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}
}
