namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class describes a MongoDB role, for the role editor.</summary>
/// <remarks><para>A role belongs to the database it is created in. It holds privileges (a resource and actions) and the roles it
///          inherits from. A new role is created with <c>createRole</c>; an existing one is changed with <c>updateRole</c>, which
///          gets the changed fields only. Roles cannot be renamed.</para>
///          <para>Built-in roles (<c>read</c>, <c>readWrite</c>, <c>dbOwner</c>, …) can be read but not changed. Roles that are not
///          defined in <c>admin</c> may only hold privileges on their own database and inherit only roles of it.</para></remarks>
public sealed class MongoDbRoleDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database of the role.</param>
	/// <param name="name">Name.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbRoleDefinition(string database, string name)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the role.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets if the role is a built-in role of MongoDB.</summary>
	public bool IsBuiltin
	{
		get; private set;
	}


	/// <summary>Gets or sets the privileges.</summary>
	public List<MongoDbPrivilege> Privileges
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the roles the role inherits from.</summary>
	public List<MongoDbRoleReference> Roles
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the authentication restrictions, an array in the shell syntax; NULL for none.</summary>
	public string? AuthenticationRestrictions
	{
		get; set;
	}


	/// <summary>Gets the privileges the role has through the roles it inherits from, as the server has read them; empty for a new
	///          role.</summary>
	public IReadOnlyList<MongoDbPrivilege> InheritedPrivileges
	{
		get; private set;
	} = [];


	/// <summary>Gets the names of the roles that can be inherited, as <c>role@db</c>.</summary>
	public IReadOnlyList<string> AvailableRoles
	{
		get; set;
	} = [];


	/// <summary>Gets the names of the roles of the database, built-in roles included.</summary>
	public IReadOnlyList<string> RoleNames
	{
		get; set;
	} = [];


	/// <summary>Gets the names of the collections of the database, for the resources of privileges.</summary>
	public IReadOnlyList<string> Collections
	{
		get; set;
	} = [];


	/// <summary>Gets why the role cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name: <c>name@db</c>.</summary>
	public string QualifiedName
	{
		get { return (Name + "@" + Database); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the roles of a database, built-in roles included.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name of a role, NULL for all roles.</param>
	/// <param name="privileges">Determines if the privileges are read.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the answers of <c>rolesInfo</c>: the roles of users first, then the built-in roles, each sorted by name.</returns>
	internal static async Task<List<BsonDocument>> _ReadRolesAsync(MongoDbCatalog catalog, string database, string? name, bool privileges, CancellationToken cancellationToken)
	{
		BsonDocument command = new()
		{
			{ "rolesInfo", ((name is null) ? new BsonInt32(1) : new BsonDocument { { "role", name }, { "db", database } }) },
			{ "showBuiltinRoles", true },
			{ "showPrivileges", privileges },
			{ "showAuthenticationRestrictions", (name is not null) }
		};
		BsonDocument answer = await catalog.UseConnectionAsync((m, n) => MongoDbCatalog._RunAsync(m, database, command, n), cancellationToken).ConfigureAwait(false);
		if((!answer.TryGetValue("roles", out BsonValue roles)) || (!roles.IsBsonArray)) { return []; }

		return roles.AsBsonArray.OfType<BsonDocument>().Where(m => (MongoDbCatalog._String(m, "db") == database))
					.OrderBy(_IsBuiltin).ThenBy(m => (MongoDbCatalog._String(m, "role") ?? string.Empty), StringComparer.Ordinal).ToList();
	}


	/// <summary>Determines if an answer of <c>rolesInfo</c> is a built-in role.</summary>
	/// <param name="role">Role.</param>
	/// <returns>Returns TRUE for a built-in role, otherwise FALSE.</returns>
	internal static bool _IsBuiltin(BsonDocument role)
	{
		return _MongoDbDefinitions._Bool(role, "isBuiltin");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a role, or a template for a new role.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="database">Database of the role.</param>
	/// <param name="name">Name of the role, NULL for a template that knows the roles and collections of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the role does not exist.</returns>
	public static async Task<MongoDbRoleDefinition?> LoadAsync(ICatalog catalog, string database, string? name, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);

		IReadOnlyList<string> available = ((database == "admin") ? await MongoDbUserDefinition._GetAvailableRolesAsync(c, database, cancellationToken).ConfigureAwait(false)
																 : (await _ReadRolesAsync(c, database, null, false, cancellationToken).ConfigureAwait(false))
																	.Select(m => new MongoDbRoleReference(MongoDbCatalog._String(m, "role") ?? string.Empty, database).ToString()).ToList());
		List<BsonDocument> infos = await c.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, database, null, n), cancellationToken).ConfigureAwait(false);
		List<string> collections = infos.Select(m => MongoDbCatalog._String(m, "name") ?? string.Empty).Where(m => m.Length > 0).ToList();
		List<string> names = available.Select(m => MongoDbRoleReference.Parse(m, database)!).Where(m => m.Database == database).Select(m => m.Role).ToList();

		if(name is null) { return new(database, string.Empty) { AvailableRoles = available, Collections = collections, RoleNames = names }; }

		BsonDocument? info = (await _ReadRolesAsync(c, database, name, true, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(info is null) { return null; }

		MongoDbRoleDefinition rval = new(database, name)
		{
			IsBuiltin = _IsBuiltin(info),
			Privileges = MongoDbPrivilege._ReadAll(info),
			Roles = MongoDbRoleReference._Read(info),
			InheritedPrivileges = MongoDbPrivilege._ReadAll(info, "inheritedPrivileges"),
			AvailableRoles = available.Where(m => m != new MongoDbRoleReference(name, database).ToString()).ToList(),
			Collections = collections,
			RoleNames = names
		};
		if(info.TryGetValue("authenticationRestrictions", out BsonValue r) && r.IsBsonArray)
		{
			BsonArray own = new(r.AsBsonArray.OfType<BsonArray>().SelectMany(m => m));
			if(own.Count > 0) { rval.AuthenticationRestrictions = _MongoDbDefinitions._WriteIndented(own); }
		}
		if(rval.IsBuiltin) { rval.ReadOnlyReason = "mongodb:role.readonly.builtin".LookUp("Built-in roles are defined by MongoDB and cannot be changed."); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the authentication restrictions as an array.</summary>
	/// <returns>Returns the array, empty for none.</returns>
	private BsonArray _GetRestrictions()
	{
		string? error = null;
		return (_MongoDbDefinitions._ParseArray(AuthenticationRestrictions, string.Empty, ref error) ?? []);
	}


	/// <summary>Gets the privileges for a statement.</summary>
	/// <returns>Returns the array.</returns>
	private BsonArray _WritePrivileges()
	{
		return new BsonArray(Privileges.Select(m => m.ToBson()));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MongoDbRoleDefinition Clone()
	{
		MongoDbRoleDefinition rval = (MongoDbRoleDefinition) MemberwiseClone();
		rval.Privileges = [.. Privileges];
		rval.Roles = [.. Roles];
		return rval;
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Original definition of an existing role, NULL for a new role.</param>
	/// <returns>Returns an error message, NULL if the definition is valid.</returns>
	public string? GetError(MongoDbRoleDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return "mongodb:editor.error.name".LookUp("Enter a name."); }
		if(original is null)
		{
			if(RoleNames.Contains(Name, StringComparer.Ordinal)) { return "mongodb:role.error.exists".LookUp("The role $name already exists.", ("name", QualifiedName)); }
		}
		else if(Name != original.Name) { return "mongodb:role.error.rename".LookUp("Roles cannot be renamed."); }

		foreach(MongoDbPrivilege i in Privileges)
		{
			if(i.GetError(Database) is string error) { return error; }
		}
		foreach(MongoDbRoleReference i in Roles)
		{
			if(i.Equals(new MongoDbRoleReference(Name, Database))) { return "mongodb:role.error.self".LookUp("A role cannot inherit from itself."); }
			if((Database != "admin") && (i.Database != Database))
			{
				return "mongodb:role.error.inherit".LookUp("A role of the database $db may only inherit roles of $db ($role).", ("db", Database), ("role", i.ToString()));
			}
		}

		string? rval = null;
		_MongoDbDefinitions._ParseArray(AuthenticationRestrictions, "mongodb:user.restrictions.name".LookUp("The authentication restrictions"), ref rval);
		return rval;
	}


	/// <summary>Gets the statements that create the role or change it.</summary>
	/// <param name="original">Original definition of an existing role, NULL for a new role.</param>
	/// <returns>Returns the statements, empty if nothing has changed.</returns>
	public IReadOnlyList<string> GetStatements(MongoDbRoleDefinition? original)
	{
		BsonArray restrictions = _GetRestrictions();
		BsonDocument doc = [];

		if(original is null)
		{
			doc.Add("role", Name);
			doc.Add("privileges", _WritePrivileges());
			doc.Add("roles", MongoDbRoleReference._Write(Roles, Database));
			if(restrictions.Count > 0) { doc.Add("authenticationRestrictions", restrictions); }

			return [_MongoDbDefinitions._Database(Database) + ".createRole(" + _MongoDbDefinitions._Write(doc) + ")"];
		}

		if(!MongoDbPrivilege._Same(Privileges, original.Privileges)) { doc.Add("privileges", _WritePrivileges()); }
		if(!MongoDbRoleReference._Same(Roles, original.Roles)) { doc.Add("roles", MongoDbRoleReference._Write(Roles, Database)); }
		if(!_MongoDbDefinitions._SameValue(AuthenticationRestrictions, original.AuthenticationRestrictions)) { doc.Add("authenticationRestrictions", restrictions); }
		if(doc.ElementCount == 0) { return []; }

		return [_MongoDbDefinitions._Database(Database) + ".updateRole(" + MongoDbLanguage._Quote(Name) + ", " + _MongoDbDefinitions._Write(doc) + ")"];
	}


	/// <summary>Gets the script that creates the role; also for built-in roles.</summary>
	/// <returns>Returns the statement.</returns>
	public string GetScript()
	{
		return GetStatements(null)[0];
	}
}
