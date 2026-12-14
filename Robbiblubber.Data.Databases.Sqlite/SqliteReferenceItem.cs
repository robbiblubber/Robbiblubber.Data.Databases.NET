namespace Robbiblubber.Data.Databases.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class represents a reference of an SQLite table or view: an object that uses it, in the folder <i>Referenced by</i>,
///          or an object that a view uses, in the folder <i>Uses</i>.</summary>
/// <remarks><para>Views and triggers refer to an object if its name occurs in their definition; tables refer to it with a foreign key.
///          The check of names works on tokens, so a column with the name of the object counts as well.</para>
///          <para>The name of the reference is the name of the target, its definition is the definition of the target.</para></remarks>
public sealed class SqliteReferenceItem: CatalogItemBase, IReferenceItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition of the target.</summary>
	private readonly string? _Sql;

	/// <summary>Further properties.</summary>
	private readonly IReadOnlyList<CatalogProperty> _Properties;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="database">Database of the target.</param>
	/// <param name="name">Name of the target.</param>
	/// <param name="targetKind">Kind of the target: table, view or trigger.</param>
	/// <param name="sql">Definition of the target.</param>
	/// <param name="table">Table or view of a trigger, NULL for other targets.</param>
	/// <param name="columns">Columns of the foreign keys of a table that refers to the object, NULL for other targets.</param>
	internal SqliteReferenceItem(SqliteCatalog catalog, ICatalogItem parent, SqliteDatabaseItem database, string name, CatalogKind targetKind, string? sql,
								 string? table = null, IReadOnlyList<string>? columns = null): base(catalog, parent, name, CatalogKind.Reference, false)
	{
		Database = database;
		TargetKind = targetKind;
		Table = table;
		Columns = (columns ?? []);
		_Sql = sql;

		List<CatalogProperty> properties = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), targetKind.Text)];
		if(table is not null) { properties.Add(new CatalogProperty("table", "databases:property.table".LookUp("Table"), table)); }
		if(Columns.Count > 0) { properties.Add(new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns))); }
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the target.</summary>
	public SqliteDatabaseItem Database
	{
		get;
	}


	/// <summary>Gets the table or view of a trigger, NULL for other targets.</summary>
	public string? Table
	{
		get;
	}


	/// <summary>Gets the columns of the foreign keys of a table that refers to the object, empty for other targets.</summary>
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
		get { return (Database._Prefix + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	/// <remarks>Triggers are found in the triggers folder of their table or view.</remarks>
	public async ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default)
	{
		if((TargetKind != CatalogKind.Trigger) || (Table is null))
		{
			return await Catalog.FindAsync(TargetQualifiedName, TargetKind, cancellationToken).ConfigureAwait(false);
		}

		string table = (Database._Prefix + SqliteLanguage.Instance.QuoteIdentifier(Table));
		ICatalogItem? owner = (await Catalog.FindAsync(table, CatalogKind.Table, cancellationToken).ConfigureAwait(false) ??
							   await Catalog.FindAsync(table, CatalogKind.View, cancellationToken).ConfigureAwait(false));
		if(owner is null) { return null; }

		foreach(ICatalogItem i in await owner.GetChildrenAsync(cancellationToken).ConfigureAwait(false))
		{
			if((i is not CatalogFolder folder) || (folder.ContentKind != CatalogKind.Trigger)) { continue; }

			return (await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false))
				   .FirstOrDefault(m => (m.Kind == CatalogKind.Trigger) && string.Equals(m.Name, Name, StringComparison.OrdinalIgnoreCase));
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>References are not part of qualified names; the name is the qualified name of the target.</remarks>
	public override string QualifiedName
	{
		get { return TargetQualifiedName; }
	}


	/// <inheritdoc/>
	/// <remarks>The definition is read together with the reference; it is up to date as long as the parent folder is.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Sql);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}
}
