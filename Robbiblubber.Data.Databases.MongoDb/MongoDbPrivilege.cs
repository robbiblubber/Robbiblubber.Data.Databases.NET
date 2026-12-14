namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class describes a privilege of a MongoDB role: a resource and the actions that are allowed on it.</summary>
/// <remarks>Privileges belong to roles only; users get them through their roles. A role that is not defined in <c>admin</c> may
///          only hold privileges on collections of its own database.</remarks>
public sealed class MongoDbPrivilege: IEquatable<MongoDbPrivilege>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Actions on collections and databases that MongoDB knows, for the editors; the server checks them.</summary>
	public static readonly IReadOnlyList<string> CollectionActions =
	[
		"find", "insert", "update", "remove", "bypassDocumentValidation", "changeStream",
		"createCollection", "createIndex", "dropCollection", "dropIndex", "collMod", "convertToCapped", "renameCollectionSameDB", "reIndex", "compact", "validate",
		"collStats", "dbStats", "dbHash", "listCollections", "listIndexes", "listSearchIndexes", "killCursors", "killAnyCursor",
		"planCacheRead", "planCacheWrite", "planCacheIndexFilter", "enableProfiler", "dropDatabase",
		"viewUser", "createUser", "dropUser", "changePassword", "changeCustomData", "changeOwnPassword", "changeOwnCustomData",
		"viewRole", "createRole", "dropRole", "grantRole", "revokeRole", "setAuthenticationRestriction",
		"enableSharding", "splitVector", "analyzeShardKey"
	];

	/// <summary>Actions on the cluster that MongoDB knows, for the editors; the server checks them.</summary>
	public static readonly IReadOnlyList<string> ClusterActions =
	[
		"listDatabases", "listSessions", "inprog", "killop", "killAnySession", "serverStatus", "top", "hostInfo", "connPoolStats", "netstat",
		"getCmdLineOpts", "getLog", "getParameter", "setParameter", "logRotate", "fsync", "unlock", "shutdown",
		"replSetGetConfig", "replSetGetStatus", "replSetConfigure", "replSetStateChange", "resync",
		"addShard", "removeShard", "listShards", "flushRouterConfig", "cleanupOrphaned", "useUUID", "dropConnections", "killAnyCursor"
	];

	/// <summary>Actions that read documents.</summary>
	public static readonly IReadOnlyList<string> ReadActions = ["find", "listCollections", "listIndexes", "collStats", "dbStats", "killCursors", "changeStream"];

	/// <summary>Actions that write documents, in addition to <see cref="ReadActions"/>.</summary>
	public static readonly IReadOnlyList<string> WriteActions = ["insert", "update", "remove", "createCollection", "createIndex", "dropCollection", "dropIndex", "convertToCapped",
																 "renameCollectionSameDB", "collMod"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="type">Type of the resource.</param>
	/// <param name="database">Database of a collection resource, empty for all databases.</param>
	/// <param name="collection">Collection of a collection resource, empty for all collections.</param>
	/// <param name="actions">Actions.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbPrivilege(MongoDbResourceType type, string database, string collection, IEnumerable<string> actions)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(collection);
		ArgumentNullException.ThrowIfNull(actions);

		ResourceType = type;
		Database = ((type == MongoDbResourceType.COLLECTION) ? database : string.Empty);
		Collection = ((type == MongoDbResourceType.COLLECTION) ? collection : string.Empty);
		Actions = actions.Select(m => m.Trim()).Where(m => m.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
	}


	/// <summary>Creates a new instance of this class for a collection resource.</summary>
	/// <param name="database">Database, empty for all databases.</param>
	/// <param name="collection">Collection, empty for all collections.</param>
	/// <param name="actions">Actions.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbPrivilege(string database, string collection, params string[] actions): this(MongoDbResourceType.COLLECTION, database, collection, actions)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a privilege of an answer of <c>rolesInfo</c>.</summary>
	/// <param name="document">Privilege.</param>
	/// <returns>Returns the privilege, NULL if its resource is not known.</returns>
	internal static MongoDbPrivilege? _Read(BsonDocument document)
	{
		BsonDocument? resource = MongoDbCatalog._Document(document, "resource");
		if(resource is null) { return null; }

		List<string> actions = [];
		if(document.TryGetValue("actions", out BsonValue a) && a.IsBsonArray) { actions.AddRange(a.AsBsonArray.Where(m => m.IsString).Select(m => m.AsString)); }

		if(_MongoDbDefinitions._Bool(resource, "cluster")) { return new(MongoDbResourceType.CLUSTER, string.Empty, string.Empty, actions); }
		if(_MongoDbDefinitions._Bool(resource, "anyResource")) { return new(MongoDbResourceType.ANY, string.Empty, string.Empty, actions); }
		if((MongoDbCatalog._String(resource, "db") is string db) && (MongoDbCatalog._String(resource, "collection") is string collection))
		{
			return new(MongoDbResourceType.COLLECTION, db, collection, actions);
		}
		return null;
	}


	/// <summary>Reads the privileges of an answer of <c>rolesInfo</c>.</summary>
	/// <param name="role">Role.</param>
	/// <param name="field">Field: <c>privileges</c> or <c>inheritedPrivileges</c>.</param>
	/// <returns>Returns the privileges.</returns>
	internal static List<MongoDbPrivilege> _ReadAll(BsonDocument role, string field = "privileges")
	{
		if((!role.TryGetValue(field, out BsonValue p)) || (!p.IsBsonArray)) { return []; }
		return p.AsBsonArray.OfType<BsonDocument>().Select(_Read).OfType<MongoDbPrivilege>().ToList();
	}


	/// <summary>Determines if two lists of privileges are the same.</summary>
	/// <param name="a">Privileges.</param>
	/// <param name="b">Other privileges.</param>
	/// <returns>Returns TRUE if they hold the same privileges in any order, otherwise FALSE.</returns>
	internal static bool _Same(IEnumerable<MongoDbPrivilege> a, IEnumerable<MongoDbPrivilege> b)
	{
		return a.OrderBy(m => m.ToString(), StringComparer.Ordinal).SequenceEqual(b.OrderBy(m => m.ToString(), StringComparer.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the resource.</summary>
	public MongoDbResourceType ResourceType
	{
		get;
	}


	/// <summary>Gets the database of a collection resource, empty for all databases.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the collection of a collection resource, empty for all collections.</summary>
	public string Collection
	{
		get;
	}


	/// <summary>Gets the actions, sorted.</summary>
	public IReadOnlyList<string> Actions
	{
		get;
	}


	/// <summary>Gets the resource as a text for lists: <c>shop.orders</c>, <c>shop.*</c>, <c>*.orders</c>, <c>cluster</c> or
	///          <c>any resource</c>.</summary>
	public string ResourceText
	{
		get
		{
			return ResourceType switch
			{
				MongoDbResourceType.CLUSTER => "mongodb:privilege.cluster".LookUp("cluster"),
				MongoDbResourceType.ANY => "mongodb:privilege.any".LookUp("any resource"),
				_ => (((Database.Length == 0) ? "*" : Database) + "." + ((Collection.Length == 0) ? "*" : Collection))
			};
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the resource for a statement.</summary>
	/// <returns>Returns the resource document.</returns>
	public BsonDocument GetResource()
	{
		return ResourceType switch
		{
			MongoDbResourceType.CLUSTER => new BsonDocument("cluster", true),
			MongoDbResourceType.ANY => new BsonDocument("anyResource", true),
			_ => new BsonDocument { { "db", Database }, { "collection", Collection } }
		};
	}


	/// <summary>Gets the privilege for a statement.</summary>
	/// <returns>Returns the document with the resource and the actions.</returns>
	public BsonDocument ToBson()
	{
		return new BsonDocument { { "resource", GetResource() }, { "actions", new BsonArray(Actions) } };
	}


	/// <summary>Checks the privilege.</summary>
	/// <param name="roleDatabase">Database of the role that holds it.</param>
	/// <returns>Returns an error message, NULL if the privilege is valid.</returns>
	public string? GetError(string roleDatabase)
	{
		ArgumentNullException.ThrowIfNull(roleDatabase);

		if(Actions.Count == 0) { return "mongodb:privilege.error.actions".LookUp("The privilege on $resource has no actions.", ("resource", ResourceText)); }
		if((roleDatabase != "admin") && ((ResourceType != MongoDbResourceType.COLLECTION) || (Database != roleDatabase)))
		{
			return "mongodb:privilege.error.database".LookUp("A role of the database $db may only hold privileges on collections of $db ($resource).",
															 ("db", roleDatabase), ("resource", ResourceText));
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IEquatable<MongoDbPrivilege>                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool Equals(MongoDbPrivilege? other)
	{
		return ((other is not null) && (ResourceType == other.ResourceType) && string.Equals(Database, other.Database, StringComparison.Ordinal) &&
				string.Equals(Collection, other.Collection, StringComparison.Ordinal) && Actions.SequenceEqual(other.Actions, StringComparer.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return Equals(obj as MongoDbPrivilege);
	}


	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return HashCode.Combine(ResourceType, Database, Collection, string.Join(",", Actions));
	}


	/// <inheritdoc/>
	/// <remarks>Returns the resource and the actions, for example <c>shop.orders: find, insert</c>.</remarks>
	public override string ToString()
	{
		return (ResourceText + ": " + string.Join(", ", Actions));
	}
}
