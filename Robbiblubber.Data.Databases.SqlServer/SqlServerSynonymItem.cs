namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class represents a synonym of a SQL Server catalog.</summary>
/// <remarks>The kind of the target is known for targets in the database of the synonym. Targets in other databases are taken
///          for tables until they have been resolved (<see cref="GetTargetAsync"/>); targets on linked servers are never
///          resolved.</remarks>
public sealed class SqlServerSynonymItem: CatalogItemBase, ISynonymItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kind of the target as it has been resolved, NULL if it has not been resolved.</summary>
	private CatalogKind? _Resolved = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Folder of the synonyms.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="objectId">Object ID.</param>
	/// <param name="target">Name of the target (<c>base_object_name</c>).</param>
	/// <param name="targetType">Object type of the target, NULL if it is not in the database or does not exist.</param>
	/// <param name="flags">Flags.</param>
	internal SqlServerSynonymItem(SqlServerCatalog catalog, ICatalogItem parent, SqlServerSchemaItem schema, string name, long objectId, string target, string? targetType,
								  CatalogItemFlag flags): base(catalog, parent, name, CatalogKind.Synonym, false, flags)
	{
		Schema = schema;
		ObjectId = objectId;
		Target = target;
		TargetType = targetType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new SqlServerCatalog Catalog
	{
		get { return (SqlServerCatalog) base.Catalog; }
	}


	/// <summary>Gets the schema.</summary>
	public SqlServerSchemaItem Schema
	{
		get;
	}


	/// <summary>Gets the database.</summary>
	public SqlServerDatabaseItem Database
	{
		get { return Schema.Database; }
	}


	/// <summary>Gets the object ID.</summary>
	public long ObjectId
	{
		get;
	}


	/// <summary>Gets the name of the target as the synonym stores it, for example <c>[Lager].[dbo].[Artikel]</c>.</summary>
	public string Target
	{
		get;
	}


	/// <summary>Gets the object type of the target, NULL if it is not in the database of the synonym or does not exist.</summary>
	public string? TargetType
	{
		get;
	}


	/// <summary>Gets the name of the synonym as statements in its database use it.</summary>
	public string LocalName
	{
		get { return SqlServerCatalog._Qualify(Schema.Name, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Database._Prefix + LocalName); }
	}


	/// <inheritdoc/>
	public override string? Query
	{
		get { return (((TargetKind == CatalogKind.Table) || (TargetKind == CatalogKind.View)) ? ("SELECT * FROM " + QualifiedName) : null); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _SqlServerActions._ForSynonym(this);
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<string?>("CREATE SYNONYM " + LocalName + " FOR " + Target + ";\n");
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("target", "sqlserver:property.target".LookUp("Target"), Target),
																 new CatalogProperty("targettype", "sqlserver:property.targettype".LookUp("Type of the target"),
																					 ((TargetType is null) ? null : SqlServerObjectItem._GetTypeText(TargetType)))]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISynonymItem                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public CatalogKind? TargetKind
	{
		get
		{
			if(TargetType is not null) { return SqlServerObjectItem._GetKind(TargetType); }
			if(_Resolved is not null) { return _Resolved; }
			return ((SqlServerCatalog._Split(Target).Count >= 3) ? CatalogKind.Table : null);
		}
	}


	/// <inheritdoc/>
	public async ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default)
	{
		List<string> parts = SqlServerCatalog._Split(Target);
		if((parts.Count > 3) || (parts[^1].Length == 0)) { return null; }

		string? database = Database._Database, schema = ((parts.Count >= 2) ? SqlServerCatalog._NullIfEmpty(parts[^2]) : null);
		if(parts.Count == 3)
		{
			string home = await Catalog.GetHomeDatabaseAsync(cancellationToken).ConfigureAwait(false);
			database = (string.Equals(parts[0], home, StringComparison.OrdinalIgnoreCase) ? null : parts[0]);
		}

		CatalogKind[] kinds = ((TargetType is not null) ? [SqlServerObjectItem._GetKind(TargetType)]
														: [CatalogKind.Table, CatalogKind.View, CatalogKind.Synonym, CatalogKind.Procedure, CatalogKind.Function, CatalogKind.Sequence]);
		ICatalogItem? rval = await Catalog._FindInSchemaAsync(database, schema, parts[^1], cancellationToken, kinds).ConfigureAwait(false);
		if(rval is not null) { _Resolved = rval.Kind; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool CanRename
	{
		get { return (!Flags.HasFlag(CatalogItemFlag.SYSTEM)); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }
		if(name == Name) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }

		return ValueTask.FromResult<IReadOnlyList<string>>([_SqlServerActions._SpRename(Database, LocalName, name)]);
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		await Catalog._ExecuteInAsync(null, await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
	}
}
