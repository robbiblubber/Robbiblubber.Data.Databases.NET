namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class represents a reference to an object in a SQL Server catalog: an object that a view uses, an object that
///          uses a table or view, a table that refers to a table with a foreign key, or the history table of a system-versioned
///          table.</summary>
public sealed class SqlServerReferenceItem: CatalogItemBase, IReferenceItem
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
	/// <param name="source">Database of the item that refers to the object.</param>
	/// <param name="database">Database of the object, NULL for the database of the source.</param>
	/// <param name="schema">Schema of the object.</param>
	/// <param name="name">Name of the object.</param>
	/// <param name="targetKind">Kind of the object.</param>
	/// <param name="constraint">Foreign key, NULL for none.</param>
	/// <param name="columns">Columns of the foreign key.</param>
	/// <param name="displayName">Display name, NULL for the qualified name of the object.</param>
	internal SqlServerReferenceItem(SqlServerCatalog catalog, ICatalogItem parent, SqlServerDatabaseItem source, string? database, string schema, string name, CatalogKind targetKind,
									string? constraint = null, IReadOnlyList<string>? columns = null, string? displayName = null): base(catalog, parent, name, CatalogKind.Reference, false)
	{
		Source = source;
		Database = (((database is null) || string.Equals(database, source.Name, StringComparison.OrdinalIgnoreCase)) ? null : database);
		Schema = schema;
		TargetKind = targetKind;
		Constraint = constraint;
		Columns = (columns ?? []);
		_DisplayName = displayName;

		List<CatalogProperty> properties = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), targetKind.Text),
											new CatalogProperty("database", "sqlserver:property.database".LookUp("Database"), (Database ?? source.Name)),
											new CatalogProperty("objectschema", "sqlserver:property.objectschema".LookUp("Schema"), schema)];
		if(constraint is not null) { properties.Add(new CatalogProperty("constraint", "sqlserver:property.constraint".LookUp("Constraint"), constraint)); }
		if(Columns.Count > 0) { properties.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))); }
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the display name, NULL for the qualified name of the object.</summary>
	private string? _DisplayName
	{
		get;
	}


	/// <summary>Gets the database of the object as the catalog names it: NULL for the home database.</summary>
	private string? _TargetDatabase
	{
		get
		{
			if(Database is null) { return Source._Database; }
			return (string.Equals(Database, ((SqlServerCatalog) Catalog)._HomeDatabase, StringComparison.OrdinalIgnoreCase) ? null : Database);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the item that refers to the object.</summary>
	public SqlServerDatabaseItem Source
	{
		get;
	}


	/// <summary>Gets the database of the object, NULL if it is the database of the source.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema of the object.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the foreign key, NULL for none.</summary>
	public string? Constraint
	{
		get;
	}


	/// <summary>Gets the columns of the foreign key.</summary>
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
		get { return (((_TargetDatabase is string db) ? (SqlServerCatalog._Quote(db) + ".") : string.Empty) + SqlServerCatalog._Qualify(Schema, Name)); }
	}


	/// <inheritdoc/>
	public async ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default)
	{
		return await ((SqlServerCatalog) Catalog)._FindInSchemaAsync(_TargetDatabase, Schema, Name, cancellationToken, TargetKind).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string DisplayName
	{
		get { return (_DisplayName ?? TargetQualifiedName); }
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
