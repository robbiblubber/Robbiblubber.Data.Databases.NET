namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class represents a reference to a table or view in a catalog of the MySQL family: a table or view that a view
///          uses, or a view or table that uses a table.</summary>
public sealed class MySqlBaseReferenceItem: CatalogItemBase, IReferenceItem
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
	/// <param name="database">Database of the target.</param>
	/// <param name="name">Name of the target.</param>
	/// <param name="targetKind">Kind of the target.</param>
	/// <param name="constraint">Name of the foreign key the reference stands for, NULL for none.</param>
	/// <param name="columns">Columns of the foreign key, NULL for none.</param>
	internal MySqlBaseReferenceItem(MySqlBaseCatalog catalog, ICatalogItem parent, string database, string name, CatalogKind targetKind, string? constraint = null,
									IReadOnlyList<string>? columns = null): base(catalog, parent, name, CatalogKind.Reference, false)
	{
		Database = database;
		TargetKind = targetKind;
		Constraint = constraint;
		Columns = (columns ?? []);

		List<CatalogProperty> properties = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), targetKind.Text),
											new CatalogProperty("database", "mysqlbase:property.database".LookUp("Database"), database)];
		if(constraint is not null) { properties.Add(new CatalogProperty("constraint", "mysqlbase:property.constraint".LookUp("Constraint"), constraint)); }
		if(Columns.Count > 0) { properties.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))); }
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the target.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the name of the foreign key the reference stands for, NULL for none.</summary>
	public string? Constraint
	{
		get;
	}


	/// <summary>Gets the columns of the foreign key, empty for none.</summary>
	public IReadOnlyList<string> Columns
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
		get { return ((MySqlBaseCatalog) Catalog)._Qualify(Database, Name); }
	}


	/// <inheritdoc/>
	public ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default)
	{
		return Catalog.FindAsync(TargetQualifiedName, TargetKind, cancellationToken);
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
