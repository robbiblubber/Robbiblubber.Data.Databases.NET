namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class represents a role of a MongoDB database.</summary>
/// <remarks>Built-in roles are system items. The properties come from <c>rolesInfo</c>: the roles it inherits from and the
///          numbers of privileges. Its definition is the <c>createRole</c> statement. Roles of users are dropped with
///          <c>dropRole</c>.</remarks>
public sealed class MongoDbRoleItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="database">Database of the role.</param>
	/// <param name="info">Answer of <c>rolesInfo</c> for the role.</param>
	internal MongoDbRoleItem(MongoDbCatalog catalog, ICatalogItem parent, string database, BsonDocument info):
							 base(catalog, parent, (MongoDbCatalog._String(info, "role") ?? string.Empty), CatalogKind.Role, false,
								  (MongoDbRoleDefinition._IsBuiltin(info) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE))
	{
		Database = database;
		Info = info;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new MongoDbCatalog Catalog
	{
		get { return (MongoDbCatalog) base.Catalog; }
	}


	/// <summary>Gets the database of the role.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the answer of <c>rolesInfo</c> for the role.</summary>
	public BsonDocument Info
	{
		get;
	}


	/// <summary>Gets if the role is a built-in role of MongoDB.</summary>
	public bool IsBuiltin
	{
		get { return MongoDbRoleDefinition._IsBuiltin(Info); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns <c>name@db</c>.</remarks>
	public override string QualifiedName
	{
		get { return (Name + "@" + Database); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MongoDbActions._ForRole(this);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return (await MongoDbRoleDefinition.LoadAsync(Catalog, Database, Name, cancellationToken).ConfigureAwait(false))?.GetScript();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval =
		[
			new("name", "mongodb:property.name".LookUp("Name"), Name),
			new("database", "mongodb:property.database".LookUp("Database"), Database),
			new("builtin", "mongodb:property.builtin".LookUp("Built-in"), IsBuiltin),
			new("roles", "mongodb:property.inherits".LookUp("Inherits from"), string.Join(", ", MongoDbRoleReference._Read(Info).Select(m => m.ToString())))
		];

		BsonDocument? info = (await MongoDbRoleDefinition._ReadRolesAsync(Catalog, Database, Name, true, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(info is not null)
		{
			rval.Add(new("privileges", "mongodb:property.privileges".LookUp("Privileges"), (long) MongoDbPrivilege._ReadAll(info).Count));
			rval.Add(new("inheritedprivileges", "mongodb:property.inheritedprivileges".LookUp("Privileges with inherited"), (long) MongoDbPrivilege._ReadAll(info, "inheritedPrivileges").Count));
		}
		return rval;
	}
}
