namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;



/// <summary>This class names a MongoDB role: its name and the database it is defined in.</summary>
/// <remarks>A role is written as its name if it is defined in the database of the user or role that holds it, otherwise as
///          <c>{ role: "read", db: "shop" }</c>.</remarks>
public sealed class MongoDbRoleReference: IEquatable<MongoDbRoleReference>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="role">Name of the role.</param>
	/// <param name="database">Database the role is defined in.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbRoleReference(string role, string database)
	{
		ArgumentNullException.ThrowIfNull(role);
		ArgumentNullException.ThrowIfNull(database);

		Role = role;
		Database = database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the roles of an answer of <c>usersInfo</c> or <c>rolesInfo</c>.</summary>
	/// <param name="document">User or role.</param>
	/// <param name="field">Field: <c>roles</c> or <c>inheritedRoles</c>.</param>
	/// <returns>Returns the roles, sorted by database and name.</returns>
	internal static List<MongoDbRoleReference> _Read(BsonDocument document, string field = "roles")
	{
		List<MongoDbRoleReference> rval = [];
		if(document.TryGetValue(field, out BsonValue roles) && roles.IsBsonArray)
		{
			foreach(BsonDocument i in roles.AsBsonArray.OfType<BsonDocument>())
			{
				if((MongoDbCatalog._String(i, "role") is string role) && (MongoDbCatalog._String(i, "db") is string db)) { rval.Add(new(role, db)); }
			}
		}
		return _Sort(rval);
	}


	/// <summary>Sorts roles by database and name and removes duplicates.</summary>
	/// <param name="roles">Roles.</param>
	/// <returns>Returns the sorted roles.</returns>
	internal static List<MongoDbRoleReference> _Sort(IEnumerable<MongoDbRoleReference> roles)
	{
		return roles.Distinct().OrderBy(m => m.Database, StringComparer.Ordinal).ThenBy(m => m.Role, StringComparer.Ordinal).ToList();
	}


	/// <summary>Determines if two lists of roles hold the same roles.</summary>
	/// <param name="a">Roles.</param>
	/// <param name="b">Other roles.</param>
	/// <returns>Returns TRUE if they hold the same roles in any order, otherwise FALSE.</returns>
	internal static bool _Same(IEnumerable<MongoDbRoleReference> a, IEnumerable<MongoDbRoleReference> b)
	{
		return _Sort(a).SequenceEqual(_Sort(b));
	}


	/// <summary>Writes roles for a statement.</summary>
	/// <param name="roles">Roles.</param>
	/// <param name="database">Database of the user or role that holds them.</param>
	/// <returns>Returns the array.</returns>
	internal static BsonArray _Write(IEnumerable<MongoDbRoleReference> roles, string database)
	{
		return new BsonArray(roles.Select(m => m.ToBson(database)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parses a role as <see cref="ToString"/> writes it: <c>role@db</c>, or the name only.</summary>
	/// <param name="text">Text.</param>
	/// <param name="database">Database of a role that is given by its name only.</param>
	/// <returns>Returns the role, NULL if the text is empty.</returns>
	public static MongoDbRoleReference? Parse(string text, string database)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(database);

		string t = text.Trim();
		if(t.Length == 0) { return null; }

		int n = t.LastIndexOf('@');
		if((n > 0) && (n < (t.Length - 1))) { return new(t[..n].Trim(), t[(n + 1)..].Trim()); }
		return new(t.TrimEnd('@'), database);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the role.</summary>
	public string Role
	{
		get;
	}


	/// <summary>Gets the database the role is defined in.</summary>
	public string Database
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the role for a statement.</summary>
	/// <param name="database">Database of the user or role that holds it; NULL always writes a document.</param>
	/// <returns>Returns the name of the role if it is defined in the database, otherwise a document with the role and the
	///          database.</returns>
	public BsonValue ToBson(string? database = null)
	{
		if(string.Equals(database, Database, StringComparison.Ordinal)) { return new BsonString(Role); }
		return new BsonDocument { { "role", Role }, { "db", Database } };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IEquatable<MongoDbRoleReference>                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool Equals(MongoDbRoleReference? other)
	{
		return ((other is not null) && string.Equals(Role, other.Role, StringComparison.Ordinal) && string.Equals(Database, other.Database, StringComparison.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return Equals(obj as MongoDbRoleReference);
	}


	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return HashCode.Combine(Role, Database);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>role@db</c>.</remarks>
	public override string ToString()
	{
		return (Role + "@" + Database);
	}
}
