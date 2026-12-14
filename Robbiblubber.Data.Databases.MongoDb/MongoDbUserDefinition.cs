namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class describes a MongoDB user, for the user editor.</summary>
/// <remarks><para>A user belongs to the database it is created in (its authentication database). A new user is created with
///          <c>createUser</c>; an existing one is changed with <c>updateUser</c>, which gets the changed fields only. Users cannot
///          be renamed.</para>
///          <para>The password cannot be read. A new password is sent as text in the statement, and the server creates the
///          SCRAM credentials from it; NULL keeps the password. Users of <c>$external</c> (x.509, LDAP, Kerberos) have no
///          password and no mechanisms. Custom data and authentication restrictions are texts in the shell syntax.</para></remarks>
public sealed class MongoDbUserDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database of users that sign in with an external authentication.</summary>
	public const string EXTERNAL = "$external";

	/// <summary>SCRAM mechanisms of MongoDB, the stronger one first.</summary>
	public static readonly IReadOnlyList<string> AllMechanisms = ["SCRAM-SHA-256", "SCRAM-SHA-1"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database of the user.</param>
	/// <param name="name">Name.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbUserDefinition(string database, string name)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		Database = database;
		Name = name;
		if(IsExternal) { Mechanisms = []; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the user.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets if the user signs in with an external authentication (database <c>$external</c>).</summary>
	public bool IsExternal
	{
		get { return (Database == EXTERNAL); }
	}


	/// <summary>Gets or sets a new password: NULL keeps the password of an existing user.</summary>
	public string? Password
	{
		get; set;
	}


	/// <summary>Gets or sets the SCRAM mechanisms.</summary>
	public List<string> Mechanisms
	{
		get; set;
	} = [.. AllMechanisms];


	/// <summary>Gets or sets the roles of the user.</summary>
	public List<MongoDbRoleReference> Roles
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the custom data, a document in the shell syntax; NULL for none.</summary>
	public string? CustomData
	{
		get; set;
	}


	/// <summary>Gets or sets the authentication restrictions, an array in the shell syntax, for example
	///          <c>[{ clientSource: ["10.0.0.0/8"] }]</c>; NULL for none.</summary>
	public string? AuthenticationRestrictions
	{
		get; set;
	}


	/// <summary>Gets the ID of an existing user, NULL for a new one.</summary>
	public Guid? UserId
	{
		get; private set;
	}


	/// <summary>Gets the names of the roles that can be chosen: the roles of the database and of <c>admin</c>, as
	///          <c>role@db</c>.</summary>
	public IReadOnlyList<string> AvailableRoles
	{
		get; set;
	} = [];


	/// <summary>Gets the names of the users of the database.</summary>
	public IReadOnlyList<string> Users
	{
		get; set;
	} = [];


	/// <summary>Gets the qualified name: <c>name@db</c>.</summary>
	public string QualifiedName
	{
		get { return (Name + "@" + Database); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the users of a database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name of a user, NULL for all users.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the answers of <c>usersInfo</c>, sorted by name.</returns>
	internal static async Task<List<BsonDocument>> _ReadUsersAsync(MongoDbCatalog catalog, string database, string? name, CancellationToken cancellationToken)
	{
		BsonDocument command = new()
		{
			{ "usersInfo", ((name is null) ? new BsonInt32(1) : new BsonDocument { { "user", name }, { "db", database } }) },
			{ "showCustomData", (name is not null) },
			{ "showAuthenticationRestrictions", (name is not null) }
		};
		BsonDocument answer = await catalog.UseConnectionAsync((m, n) => MongoDbCatalog._RunAsync(m, database, command, n), cancellationToken).ConfigureAwait(false);
		if((!answer.TryGetValue("users", out BsonValue users)) || (!users.IsBsonArray)) { return []; }

		return users.AsBsonArray.OfType<BsonDocument>().OrderBy(m => (MongoDbCatalog._String(m, "user") ?? string.Empty), StringComparer.Ordinal).ToList();
	}


	/// <summary>Gets the roles that can be granted in a database: its own roles and those of <c>admin</c>.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the roles as <c>role@db</c>, those of the database first.</returns>
	internal static async Task<IReadOnlyList<string>> _GetAvailableRolesAsync(MongoDbCatalog catalog, string database, CancellationToken cancellationToken)
	{
		List<string> rval = [];
		foreach(string i in ((database == "admin") || (database == EXTERNAL)) ? ["admin"] : new[] { database, "admin" })
		{
			foreach(BsonDocument r in await MongoDbRoleDefinition._ReadRolesAsync(catalog, i, null, false, cancellationToken).ConfigureAwait(false))
			{
				if(MongoDbCatalog._String(r, "role") is string role) { rval.Add(new MongoDbRoleReference(role, i).ToString()); }
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a user, or a template for a new user.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="database">Database of the user.</param>
	/// <param name="name">Name of the user, NULL for a template that knows the roles and users of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the user does not exist.</returns>
	public static async Task<MongoDbUserDefinition?> LoadAsync(ICatalog catalog, string database, string? name, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);

		IReadOnlyList<string> roles = await _GetAvailableRolesAsync(c, database, cancellationToken).ConfigureAwait(false);
		IReadOnlyList<string> users = (await _ReadUsersAsync(c, database, null, cancellationToken).ConfigureAwait(false)).Select(m => MongoDbCatalog._String(m, "user") ?? string.Empty).ToList();
		if(name is null) { return new(database, string.Empty) { AvailableRoles = roles, Users = users }; }

		BsonDocument? info = (await _ReadUsersAsync(c, database, name, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(info is null) { return null; }

		MongoDbUserDefinition rval = new(database, name)
		{
			Roles = MongoDbRoleReference._Read(info),
			CustomData = ((MongoDbCatalog._Document(info, "customData") is BsonDocument { ElementCount: > 0 } custom) ? _MongoDbDefinitions._WriteIndented(custom) : null),
			AvailableRoles = roles,
			Users = users
		};
		if(info.TryGetValue("mechanisms", out BsonValue mechanisms) && mechanisms.IsBsonArray)
		{
			rval.Mechanisms = AllMechanisms.Where(m => mechanisms.AsBsonArray.Contains(m)).ToList();
		}
		if(info.TryGetValue("authenticationRestrictions", out BsonValue r) && r.IsBsonArray && (r.AsBsonArray.Count > 0))
		{
			rval.AuthenticationRestrictions = _MongoDbDefinitions._WriteIndented(r);
		}
		if(info.TryGetValue("userId", out BsonValue id) && id.IsBsonBinaryData) { rval.UserId = id.AsGuid; }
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


	/// <summary>Gets the custom data as a document.</summary>
	/// <returns>Returns the document, NULL for none.</returns>
	private BsonDocument? _GetCustomData()
	{
		string? error = null;
		return _MongoDbDefinitions._ParseDocument(CustomData, string.Empty, ref error);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MongoDbUserDefinition Clone()
	{
		MongoDbUserDefinition rval = (MongoDbUserDefinition) MemberwiseClone();
		rval.Mechanisms = [.. Mechanisms];
		rval.Roles = [.. Roles];
		return rval;
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Original definition of an existing user, NULL for a new user.</param>
	/// <returns>Returns an error message, NULL if the definition is valid.</returns>
	public string? GetError(MongoDbUserDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return "mongodb:editor.error.name".LookUp("Enter a name."); }
		if(original is null)
		{
			if(Users.Contains(Name, StringComparer.Ordinal)) { return "mongodb:user.error.exists".LookUp("The user $name already exists.", ("name", QualifiedName)); }
			if((!IsExternal) && string.IsNullOrEmpty(Password)) { return "mongodb:user.error.password".LookUp("Enter a password."); }
		}
		else if(Name != original.Name) { return "mongodb:user.error.rename".LookUp("Users cannot be renamed."); }

		if(IsExternal)
		{
			if(Password is not null) { return "mongodb:user.error.external".LookUp("Users of $external have no password."); }
		}
		else
		{
			if(Password?.Length == 0) { return "mongodb:user.error.password".LookUp("Enter a password."); }
			if(Mechanisms.Count == 0) { return "mongodb:user.error.mechanisms".LookUp("Choose at least one mechanism."); }
			if((original is not null) && (Password is null) && Mechanisms.Except(original.Mechanisms).Any())
			{
				return "mongodb:user.error.newmechanism".LookUp("To add a mechanism, enter a new password.");
			}
		}

		string? rval = null;
		_MongoDbDefinitions._ParseDocument(CustomData, "mongodb:user.customdata.name".LookUp("The custom data"), ref rval);
		_MongoDbDefinitions._ParseArray(AuthenticationRestrictions, "mongodb:user.restrictions.name".LookUp("The authentication restrictions"), ref rval);
		return rval;
	}


	/// <summary>Gets the statements that create the user or change it.</summary>
	/// <param name="original">Original definition of an existing user, NULL for a new user.</param>
	/// <returns>Returns the statements, empty if nothing has changed.</returns>
	/// <remarks>A new password is part of the statement as text.</remarks>
	public IReadOnlyList<string> GetStatements(MongoDbUserDefinition? original)
	{
		BsonArray restrictions = _GetRestrictions();
		BsonDocument? custom = _GetCustomData();
		BsonDocument doc = [];

		if(original is null)
		{
			doc.Add("user", Name);
			if(!IsExternal) { doc.Add("pwd", (Password ?? string.Empty)); }
			if(custom is not null) { doc.Add("customData", custom); }
			doc.Add("roles", MongoDbRoleReference._Write(Roles, Database));
			if(restrictions.Count > 0) { doc.Add("authenticationRestrictions", restrictions); }
			if((!IsExternal) && (!Mechanisms.Order().SequenceEqual(AllMechanisms.Order()))) { doc.Add("mechanisms", new BsonArray(Mechanisms)); }

			return [_MongoDbDefinitions._Database(Database) + ".createUser(" + _MongoDbDefinitions._Write(doc) + ")"];
		}

		if(Password is not null) { doc.Add("pwd", Password); }
		if(!_MongoDbDefinitions._SameValue(CustomData, original.CustomData)) { doc.Add("customData", (custom ?? [])); }
		if(!MongoDbRoleReference._Same(Roles, original.Roles)) { doc.Add("roles", MongoDbRoleReference._Write(Roles, Database)); }
		if(!_MongoDbDefinitions._SameValue(AuthenticationRestrictions, original.AuthenticationRestrictions)) { doc.Add("authenticationRestrictions", restrictions); }
		if((!IsExternal) && (!Mechanisms.Order().SequenceEqual(original.Mechanisms.Order()))) { doc.Add("mechanisms", new BsonArray(Mechanisms)); }
		if(doc.ElementCount == 0) { return []; }

		return [_MongoDbDefinitions._Database(Database) + ".updateUser(" + MongoDbLanguage._Quote(Name) + ", " + _MongoDbDefinitions._Write(doc) + ")"];
	}


	/// <summary>Gets the script that creates the user, without its password.</summary>
	/// <returns>Returns the statement; the password is <c>passwordPrompt()</c>.</returns>
	public string GetScript()
	{
		const string PLACEHOLDER = "__rqoon_password__";

		MongoDbUserDefinition d = Clone();
		d.Password = PLACEHOLDER;
		return d.GetStatements(null)[0].Replace(MongoDbLanguage._Quote(PLACEHOLDER), "passwordPrompt()", StringComparison.Ordinal);
	}
}
