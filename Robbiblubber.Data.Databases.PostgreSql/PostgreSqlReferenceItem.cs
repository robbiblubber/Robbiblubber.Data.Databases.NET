namespace Robbiblubber.Data.Databases.PostgreSql;

using Robbiblubber.Localization;



/// <summary>This class represents a reference to a relation in a PostgreSQL catalog: a relation that a view uses, or a view or
///          table that uses a relation.</summary>
public sealed class PostgreSqlReferenceItem: CatalogItemBase, IReferenceItem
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
	/// <param name="schema">Schema of the target.</param>
	/// <param name="name">Name of the target.</param>
	/// <param name="targetKind">Kind of the target.</param>
	/// <param name="constraint">Name of the foreign key the reference stands for, NULL for none.</param>
	/// <param name="columns">Columns of the foreign key, NULL for none.</param>
	internal PostgreSqlReferenceItem(PostgreSqlCatalog catalog, ICatalogItem parent, string schema, string name, CatalogKind targetKind, string? constraint = null,
									 IReadOnlyList<string>? columns = null): base(catalog, parent, name, CatalogKind.Reference, false)
	{
		Schema = schema;
		TargetKind = targetKind;
		Constraint = constraint;
		Columns = (columns ?? []);

		List<CatalogProperty> properties = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), targetKind.Text),
											new CatalogProperty("schema", "postgresql:property.schema".LookUp("Schema"), schema)];
		if(constraint is not null) { properties.Add(new CatalogProperty("constraint", "postgresql:property.constraint".LookUp("Constraint"), constraint)); }
		if(Columns.Count > 0) { properties.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))); }
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the target.</summary>
	public string Schema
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
		get { return PostgreSqlCatalog._Qualify(Schema, Name); }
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
