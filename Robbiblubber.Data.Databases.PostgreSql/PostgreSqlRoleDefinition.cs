namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of a PostgreSQL role for the role editor and creates the statements that create or
///          change it.</summary>
/// <remarks><para>A role is a user if it can log in (<see cref="CanLogin"/>), otherwise a group. Roles belong to the server, not to
///          a database; the database only shows them.</para>
///          <para>A new password is not sent as text: <see cref="GetStatements"/> writes it as a SCRAM-SHA-256 verifier, like
///          <c>\password</c> in psql does, so it is neither in the statements nor in the log of the server.</para>
///          <para>The predefined roles (<c>pg_…</c>) cannot be changed.</para></remarks>
public sealed class PostgreSqlRoleDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of iterations of SCRAM-SHA-256 verifiers.</summary>
	public const int SCRAM_ITERATIONS = 4096;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	public PostgreSqlRoleDefinition(string name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the quoted name of a role.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the quoted name.</returns>
	private static string _Role(string name)
	{
		return PostgreSqlCatalog._Quote(name);
	}


	/// <summary>Gets an attribute.</summary>
	/// <param name="value">Value.</param>
	/// <param name="keyword">Keyword, for example <c>LOGIN</c>.</param>
	/// <returns>Returns the keyword, with <c>NO</c> if the value is FALSE.</returns>
	private static string _Attribute(bool value, string keyword)
	{
		return ((value ? string.Empty : "NO") + keyword);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a role.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="name">Name of the role.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the role does not exist.</returns>
	public static async Task<PostgreSqlRoleDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		PostgreSqlCatalog cat = (PostgreSqlCatalog) catalog;
		object?[]? row = (await cat._QueryAsync("SELECT r.oid::bigint, r.rolcanlogin, r.rolsuper, r.rolcreatedb, r.rolcreaterole, r.rolinherit, r.rolreplication, r.rolbypassrls, " +
												"r.rolconnlimit, to_char(r.rolvaliduntil AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS') || '+00', shobj_description(r.oid, 'pg_authid') " +
												"FROM pg_roles r WHERE r.rolname = @n", cancellationToken, ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		PostgreSqlRoleDefinition rval = new(name)
		{
			Oid = PostgreSqlCatalog._Long(row[0]),
			CanLogin = PostgreSqlCatalog._Bool(row[1]),
			Superuser = PostgreSqlCatalog._Bool(row[2]),
			CreateDatabase = PostgreSqlCatalog._Bool(row[3]),
			CreateRole = PostgreSqlCatalog._Bool(row[4]),
			Inherit = PostgreSqlCatalog._Bool(row[5]),
			Replication = PostgreSqlCatalog._Bool(row[6]),
			BypassRowSecurity = PostgreSqlCatalog._Bool(row[7]),
			ConnectionLimit = (int) PostgreSqlCatalog._Long(row[8]),
			ValidUntil = PostgreSqlCatalog._String(row[9]),
			Comment = PostgreSqlCatalog._String(row[10])
		};
		if(name.StartsWith("pg_", StringComparison.Ordinal))
		{
			rval.ReadOnlyReason = "postgresql:role.readonly.predefined".LookUp("$name is a predefined role of PostgreSQL and cannot be changed.", ("name", name));
		}

		foreach(object?[] i in await cat._QueryAsync("SELECT g.rolname::text, m.admin_option FROM pg_auth_members m JOIN pg_roles g ON g.oid = m.roleid " +
													 "WHERE m.member = @o::oid ORDER BY 1", cancellationToken, ("o", rval.Oid)).ConfigureAwait(false))
		{
			string group = PostgreSqlCatalog._String(i[0])!;
			int n = rval.MemberOf.FindIndex(m => m.Role == group);
			if(n < 0) { rval.MemberOf.Add(new PostgreSqlMembership(group, PostgreSqlCatalog._Bool(i[1]))); }
			else if(PostgreSqlCatalog._Bool(i[1])) { rval.MemberOf[n] = new PostgreSqlMembership(group, true); }
		}
		return rval;
	}


	/// <summary>Gets the names of the roles of the server.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names, the predefined roles (<c>pg_…</c>) last.</returns>
	public static async Task<IReadOnlyList<string>> GetRoleNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT rolname::text FROM pg_roles ORDER BY rolname ~ '^pg_', rolname", cancellationToken).ConfigureAwait(false))
			   .Select(m => PostgreSqlCatalog._String(m[0])!).ToList();
	}


	/// <summary>Creates a SCRAM-SHA-256 verifier of a password, as PostgreSQL stores it.</summary>
	/// <param name="password">Password.</param>
	/// <param name="salt">Salt, NULL for 16 random bytes.</param>
	/// <param name="iterations">Number of iterations.</param>
	/// <returns>Returns the verifier: <c>SCRAM-SHA-256$iterations:salt$StoredKey:ServerKey</c>.</returns>
	/// <remarks>The password is used as it is; PostgreSQL would also normalize it with SASLprep, which only changes passwords
	///          with unusual Unicode characters.</remarks>
	public static string CreateScramVerifier(string password, byte[]? salt = null, int iterations = SCRAM_ITERATIONS)
	{
		ArgumentNullException.ThrowIfNull(password);

		salt ??= RandomNumberGenerator.GetBytes(16);
		byte[] salted = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, 32);
		byte[] stored = SHA256.HashData(HMACSHA256.HashData(salted, Encoding.ASCII.GetBytes("Client Key")));
		byte[] server = HMACSHA256.HashData(salted, Encoding.ASCII.GetBytes("Server Key"));

		return ("SCRAM-SHA-256$" + iterations.ToString(CultureInfo.InvariantCulture) + ":" + Convert.ToBase64String(salt) + "$" +
				Convert.ToBase64String(stored) + ":" + Convert.ToBase64String(server));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the attributes that differ from another definition.</summary>
	/// <param name="original">Other definition, NULL for all attributes.</param>
	/// <returns>Returns the attributes as they are written after <c>WITH</c>.</returns>
	private List<string> _GetAttributes(PostgreSqlRoleDefinition? original)
	{
		List<string> rval = [];
		void Add(bool value, bool? old, string keyword) { if(value != old) { rval.Add(_Attribute(value, keyword)); } }

		Add(CanLogin, original?.CanLogin, "LOGIN");
		Add(Superuser, original?.Superuser, "SUPERUSER");
		Add(CreateDatabase, original?.CreateDatabase, "CREATEDB");
		Add(CreateRole, original?.CreateRole, "CREATEROLE");
		Add(Inherit, original?.Inherit, "INHERIT");
		Add(Replication, original?.Replication, "REPLICATION");
		Add(BypassRowSecurity, original?.BypassRowSecurity, "BYPASSRLS");
		if(ConnectionLimit != (original?.ConnectionLimit ?? -1)) { rval.Add("CONNECTION LIMIT " + ConnectionLimit.ToString(CultureInfo.InvariantCulture)); }
		if((original is not null) ? (ValidUntil != original.ValidUntil) : (ValidUntil is not null))
		{
			rval.Add("VALID UNTIL " + PostgreSqlCatalog._Literal(ValidUntil ?? "infinity"));
		}
		if(Password is not null) { rval.Add((Password.Length == 0) ? "PASSWORD NULL" : ("PASSWORD " + PostgreSqlCatalog._Literal(CreateScramVerifier(Password)))); }
		return rval;
	}



	/// <summary>Gets the statements that create the role or change it, without checks.</summary>
	/// <param name="original">Definition of the existing role, NULL for a new role.</param>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetStatements(PostgreSqlRoleDefinition? original)
	{
		List<string> rval = [];
		string name = _Role(Name.Trim());

		if(original is null)
		{
			rval.Add("CREATE ROLE " + name + " WITH " + string.Join(" ", _GetAttributes(null)));
		}
		else
		{
			if(Name.Trim() != original.Name) { rval.Add("ALTER ROLE " + _Role(original.Name) + " RENAME TO " + name); }
			List<string> attributes = _GetAttributes(original);
			if(attributes.Count > 0) { rval.Add("ALTER ROLE " + name + " WITH " + string.Join(" ", attributes)); }
		}

		IReadOnlyList<PostgreSqlMembership> old = (original?.MemberOf ?? []);
		foreach(PostgreSqlMembership i in old)
		{
			PostgreSqlMembership? now = MemberOf.FirstOrDefault(m => m.Role == i.Role);
			if(now is null) { rval.Add("REVOKE " + _Role(i.Role) + " FROM " + name); }
			else if(i.Admin && !now.Admin) { rval.Add("REVOKE ADMIN OPTION FOR " + _Role(i.Role) + " FROM " + name); }
		}
		foreach(PostgreSqlMembership i in MemberOf)
		{
			PostgreSqlMembership? was = old.FirstOrDefault(m => m.Role == i.Role);
			if((was is null) || (i.Admin && !was.Admin)) { rval.Add("GRANT " + _Role(i.Role) + " TO " + name + (i.Admin ? " WITH ADMIN OPTION" : string.Empty)); }
		}

		if(Comment != original?.Comment) { rval.Add("COMMENT ON ROLE " + name + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier, 0 for a new role.</summary>
	public long Oid
	{
		get; private set;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the role can log in (a user).</summary>
	public bool CanLogin
	{
		get; set;
	}


	/// <summary>Gets or sets if the role is a superuser.</summary>
	public bool Superuser
	{
		get; set;
	}


	/// <summary>Gets or sets if the role can create databases.</summary>
	public bool CreateDatabase
	{
		get; set;
	}


	/// <summary>Gets or sets if the role can create roles.</summary>
	public bool CreateRole
	{
		get; set;
	}


	/// <summary>Gets or sets if the role uses the privileges of the roles it is a member of.</summary>
	public bool Inherit
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the role can start streaming replication.</summary>
	public bool Replication
	{
		get; set;
	}


	/// <summary>Gets or sets if the role bypasses row level security.</summary>
	public bool BypassRowSecurity
	{
		get; set;
	}


	/// <summary>Gets or sets the number of connections the role may open at the same time, -1 for no limit.</summary>
	public int ConnectionLimit
	{
		get; set;
	} = -1;


	/// <summary>Gets or sets the time when the password expires, as PostgreSQL reads it (for example <c>2027-12-31</c>), NULL for
	///          never.</summary>
	public string? ValidUntil
	{
		get; set;
	}


	/// <summary>Gets or sets a new password: NULL keeps the password, empty removes it.</summary>
	public string? Password
	{
		get; set;
	}


	/// <summary>Gets the roles this role is a member of.</summary>
	public List<PostgreSqlMembership> MemberOf
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the role cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlRoleDefinition Clone()
	{
		PostgreSqlRoleDefinition rval = (PostgreSqlRoleDefinition) MemberwiseClone();
		rval.MemberOf = [.. MemberOf];
		return rval;
	}


	/// <summary>Checks the definition.</summary>
	/// <returns>Returns the first error, NULL if the definition is valid.</returns>
	public string? GetError()
	{
		if(Name.Trim().Length == 0) { return "postgresql:role.error.name".LookUp("Enter a name."); }
		if(Name.StartsWith("pg_", StringComparison.Ordinal) && (ReadOnlyReason is null)) { return "postgresql:role.error.reserved".LookUp("Names starting with pg_ are reserved for PostgreSQL."); }
		if(ConnectionLimit < -1) { return "postgresql:role.error.connectionlimit".LookUp("The connection limit must be -1 (no limit) or more."); }
		if(MemberOf.Any(m => m.Role.Trim().Length == 0)) { return "postgresql:role.error.membername".LookUp("Every membership needs a role."); }
		if(MemberOf.Any(m => m.Role == Name)) { return "postgresql:role.error.self".LookUp("A role cannot be a member of itself."); }
		if(MemberOf.GroupBy(m => m.Role).FirstOrDefault(m => m.Count() > 1) is IGrouping<string, PostgreSqlMembership> twice)
		{
			return "postgresql:role.error.duplicate".LookUp("$name is listed more than once.", ("name", twice.Key));
		}
		return null;
	}


	/// <summary>Gets the statements that create the role or change it.</summary>
	/// <param name="original">Definition of the existing role, NULL for a new role.</param>
	/// <returns>Returns the statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition is not valid or cannot be changed.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlRoleDefinition? original)
	{
		if(ReadOnlyReason is not null) { throw new InvalidOperationException(ReadOnlyReason); }
		if(GetError() is string error) { throw new InvalidOperationException(error); }

		return _GetStatements(original);
	}


	/// <summary>Gets the script that creates the role, without its password; also for predefined roles.</summary>
	/// <returns>Returns the script.</returns>
	public string GetScript()
	{
		PostgreSqlRoleDefinition definition = Clone();
		definition.Password = null;
		return (string.Join(";\n", definition._GetStatements(null)) + ";\n");
	}
}
