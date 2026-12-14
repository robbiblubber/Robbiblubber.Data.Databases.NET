namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class represents a user of a MongoDB database.</summary>
/// <remarks>Its properties come from <c>usersInfo</c>: the roles, the mechanisms and the user ID. Its definition is the
///          <c>createUser</c> statement, with <c>passwordPrompt()</c> for the password. It is dropped with <c>dropUser</c>.</remarks>
public sealed class MongoDbUserItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="database">Database of the user.</param>
	/// <param name="info">Answer of <c>usersInfo</c> for the user.</param>
	internal MongoDbUserItem(MongoDbCatalog catalog, ICatalogItem parent, string database, BsonDocument info):
							 base(catalog, parent, (MongoDbCatalog._String(info, "user") ?? string.Empty), CatalogKind.User, false)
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


	/// <summary>Gets the database of the user.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the answer of <c>usersInfo</c> for the user.</summary>
	public BsonDocument Info
	{
		get;
	}


	/// <summary>Gets the roles of the user.</summary>
	public IReadOnlyList<MongoDbRoleReference> Roles
	{
		get { return MongoDbRoleReference._Read(Info); }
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
		return _MongoDbActions._ForUser(this);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return (await MongoDbUserDefinition.LoadAsync(Catalog, Database, Name, cancellationToken).ConfigureAwait(false))?.GetScript();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval =
		[
			new("name", "mongodb:property.name".LookUp("Name"), Name),
			new("database", "mongodb:property.database".LookUp("Database"), Database)
		];
		rval.Add(new("roles", "mongodb:property.roles".LookUp("Roles"), string.Join(", ", Roles.Select(m => m.ToString()))));
		if(Info.TryGetValue("mechanisms", out BsonValue mechanisms) && mechanisms.IsBsonArray)
		{
			rval.Add(new("mechanisms", "mongodb:property.mechanisms".LookUp("Mechanisms"), string.Join(", ", mechanisms.AsBsonArray.Select(m => m.ToString()))));
		}
		if(Info.TryGetValue("userId", out BsonValue id) && id.IsBsonBinaryData)
		{
			rval.Add(new("userid", "mongodb:property.userid".LookUp("User ID"), id.AsGuid.ToString()));
		}
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
