namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class implements the grant wizard of MongoDB: it grants or revokes the same rights on many objects at once.</summary>
/// <remarks><para>In MongoDB, privileges belong to roles only. The wizard therefore works in two ways:</para>
///          <list type="bullet">
///            <item>Privileges: the same actions on many collections of a database are granted to or revoked from many roles of
///                  the database (<c>grantPrivilegesToRole</c>, <c>revokePrivilegesFromRole</c>, one statement for each role).
///                  The empty name stands for all collections of the database.</item>
///            <item>Roles: the same roles are granted to or revoked from many users of the database (<c>grantRolesToUser</c>,
///                  <c>revokeRolesFromUser</c>, one statement for each user).</item>
///          </list>
///          <para>Revoking actions that a role does not hold, or roles a user does not have, is no error. <c>$external</c> has
///          no collections and roles, only users.</para></remarks>
public sealed class MongoDbGrantWizard
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collections">Collections and views.</param>
	/// <param name="roles">Roles of users of the database.</param>
	/// <param name="availableRoles">Roles that can be granted to users.</param>
	/// <param name="users">Users of the database.</param>
	private MongoDbGrantWizard(string database, IReadOnlyList<string> collections, IReadOnlyList<string> roles, IReadOnlyList<MongoDbRoleReference> availableRoles,
							   IReadOnlyList<string> users)
	{
		Database = database;
		Collections = collections;
		Roles = roles;
		AvailableRoles = availableRoles;
		Users = users;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the collections, roles and users of a database.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the wizard.</returns>
	public static async Task<MongoDbGrantWizard> LoadAsync(ICatalog catalog, string database, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);

		List<string> collections = [], own = [];
		if(database != MongoDbUserDefinition.EXTERNAL)
		{
			List<BsonDocument> infos = await c.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, database, null, n), cancellationToken).ConfigureAwait(false);
			collections = infos.Select(m => MongoDbCatalog._String(m, "name") ?? string.Empty).Where(m => (m.Length > 0) && (!m.StartsWith("system.", StringComparison.Ordinal))).ToList();

			List<BsonDocument> roles = await MongoDbRoleDefinition._ReadRolesAsync(c, database, null, false, cancellationToken).ConfigureAwait(false);
			own = roles.Where(m => !MongoDbRoleDefinition._IsBuiltin(m)).Select(m => MongoDbCatalog._String(m, "role") ?? string.Empty).ToList();
		}

		IReadOnlyList<string> available = await MongoDbUserDefinition._GetAvailableRolesAsync(c, database, cancellationToken).ConfigureAwait(false);
		List<string> users = (await MongoDbUserDefinition._ReadUsersAsync(c, database, null, cancellationToken).ConfigureAwait(false))
								.Select(m => MongoDbCatalog._String(m, "user") ?? string.Empty).ToList();

		return new(database, collections, own, available.Select(m => MongoDbRoleReference.Parse(m, database)!).ToList(), users);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the collections and views of the database, sorted by name, without system collections.</summary>
	public IReadOnlyList<string> Collections
	{
		get;
	}


	/// <summary>Gets the roles of users of the database, sorted by name; only they can get privileges.</summary>
	public IReadOnlyList<string> Roles
	{
		get;
	}


	/// <summary>Gets the roles that can be granted to users: those of the database, then those of <c>admin</c>, each the roles of
	///          users first.</summary>
	public IReadOnlyList<MongoDbRoleReference> AvailableRoles
	{
		get;
	}


	/// <summary>Gets if the database is <c>$external</c>, where only roles can be granted to users.</summary>
	public bool IsExternal
	{
		get { return (Database == MongoDbUserDefinition.EXTERNAL); }
	}


	/// <summary>Gets the users of the database, sorted by name.</summary>
	public IReadOnlyList<string> Users
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks a choice of privileges.</summary>
	/// <param name="collections">Collections; the empty name stands for all collections of the database.</param>
	/// <param name="roles">Roles of the database.</param>
	/// <param name="actions">Actions.</param>
	/// <returns>Returns an error message, NULL if the choice is valid.</returns>
	public string? GetPrivilegesError(IEnumerable<string> collections, IEnumerable<string> roles, IEnumerable<string> actions)
	{
		ArgumentNullException.ThrowIfNull(collections);
		ArgumentNullException.ThrowIfNull(roles);
		ArgumentNullException.ThrowIfNull(actions);

		if(!collections.Any()) { return "mongodb:grant.error.collections".LookUp("Choose at least one collection."); }
		if(!roles.Any()) { return "mongodb:grant.error.roles".LookUp("Choose at least one role."); }
		if(!actions.Any(m => m.Trim().Length > 0)) { return "mongodb:grant.error.actions".LookUp("Choose at least one action."); }
		return null;
	}


	/// <summary>Gets the statements that grant or revoke privileges.</summary>
	/// <param name="collections">Collections; the empty name stands for all collections of the database.</param>
	/// <param name="roles">Roles of the database.</param>
	/// <param name="actions">Actions.</param>
	/// <param name="revoke">Determines if the privileges are revoked instead of granted.</param>
	/// <returns>Returns one statement for each role, in the order of the roles.</returns>
	public IReadOnlyList<string> GetPrivilegesStatements(IEnumerable<string> collections, IEnumerable<string> roles, IEnumerable<string> actions, bool revoke)
	{
		ArgumentNullException.ThrowIfNull(collections);
		ArgumentNullException.ThrowIfNull(roles);
		ArgumentNullException.ThrowIfNull(actions);

		List<string> a = actions.ToList();
		BsonArray privileges = new(collections.Distinct(StringComparer.Ordinal).Select(m => new MongoDbPrivilege(MongoDbResourceType.COLLECTION, Database, m, a).ToBson()));
		string method = (revoke ? ".revokePrivilegesFromRole(" : ".grantPrivilegesToRole(");

		return roles.Distinct(StringComparer.Ordinal)
					.Select(m => _MongoDbDefinitions._Database(Database) + method + MongoDbLanguage._Quote(m) + ", " + _MongoDbDefinitions._Write(privileges) + ")").ToList();
	}


	/// <summary>Checks a choice of roles for users.</summary>
	/// <param name="users">Users of the database.</param>
	/// <param name="roles">Roles.</param>
	/// <returns>Returns an error message, NULL if the choice is valid.</returns>
	public string? GetRolesError(IEnumerable<string> users, IEnumerable<MongoDbRoleReference> roles)
	{
		ArgumentNullException.ThrowIfNull(users);
		ArgumentNullException.ThrowIfNull(roles);

		if(!users.Any()) { return "mongodb:grant.error.users".LookUp("Choose at least one user."); }
		if(!roles.Any()) { return "mongodb:grant.error.roles".LookUp("Choose at least one role."); }
		return null;
	}


	/// <summary>Gets the statements that grant roles to users or revoke them.</summary>
	/// <param name="users">Users of the database.</param>
	/// <param name="roles">Roles.</param>
	/// <param name="revoke">Determines if the roles are revoked instead of granted.</param>
	/// <returns>Returns one statement for each user, in the order of the users.</returns>
	public IReadOnlyList<string> GetRolesStatements(IEnumerable<string> users, IEnumerable<MongoDbRoleReference> roles, bool revoke)
	{
		ArgumentNullException.ThrowIfNull(users);
		ArgumentNullException.ThrowIfNull(roles);

		string array = _MongoDbDefinitions._Write(MongoDbRoleReference._Write(roles.Distinct(), Database));
		string method = (revoke ? ".revokeRolesFromUser(" : ".grantRolesToUser(");

		return users.Distinct(StringComparer.Ordinal).Select(m => _MongoDbDefinitions._Database(Database) + method + MongoDbLanguage._Quote(m) + ", " + array + ")").ToList();
	}
}
