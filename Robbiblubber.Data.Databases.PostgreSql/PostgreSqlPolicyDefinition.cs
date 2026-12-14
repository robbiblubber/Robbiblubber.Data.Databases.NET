namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of a row level security policy of a table (<c>CREATE POLICY</c>) and creates the
///          statements that create or change it.</summary>
/// <remarks><para>A policy only has an effect if row level security is enabled for its table
///          (<see cref="PostgreSqlTableDefinition.RowSecurity"/>). Permissive policies are combined with OR, restrictive ones with
///          AND.</para>
///          <para>The command and the type of an existing policy cannot be changed, and an expression cannot be removed: in these
///          cases <see cref="GetStatements"/> drops the policy and creates it again.</para></remarks>
public sealed class PostgreSqlPolicyDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Commands a policy can apply to.</summary>
	public static readonly IReadOnlyList<string> Commands = ["ALL", "SELECT", "INSERT", "UPDATE", "DELETE"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Columns of <c>pg_policy p</c> that <see cref="_FromRow"/> reads, for the table <c>p.polrelid</c>.</summary>
	internal const string _COLUMNS = "p.oid::bigint, p.polname::text, p.polcmd::text, p.polpermissive, " +
									 "ARRAY(SELECT CASE WHEN r = 0 THEN 'PUBLIC' ELSE pg_get_userbyid(r)::text END FROM unnest(p.polroles) r ORDER BY 1)::text[], " +
									 "pg_get_expr(p.polqual, p.polrelid, true), pg_get_expr(p.polwithcheck, p.polrelid, true), obj_description(p.oid, 'pg_policy')";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="name">Name.</param>
	public PostgreSqlPolicyDefinition(string table, string name)
	{
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a definition from a row with the columns <see cref="_COLUMNS"/>.</summary>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="row">Row.</param>
	/// <returns>Returns the definition.</returns>
	internal static PostgreSqlPolicyDefinition _FromRow(string table, object?[] row)
	{
		PostgreSqlPolicyDefinition rval = new(table, PostgreSqlCatalog._String(row[1])!)
		{
			Oid = PostgreSqlCatalog._Long(row[0]),
			Command = (PostgreSqlCatalog._String(row[2]) switch { "r" => "SELECT", "a" => "INSERT", "w" => "UPDATE", "d" => "DELETE", _ => "ALL" }),
			Permissive = PostgreSqlCatalog._Bool(row[3]),
			Using = PostgreSqlCatalog._String(row[5]),
			WithCheck = PostgreSqlCatalog._String(row[6]),
			Comment = PostgreSqlCatalog._String(row[7])
		};
		List<string> roles = PostgreSqlCatalog._Strings(row[4]).ToList();
		if(!((roles.Count == 1) && (roles[0] == PostgreSqlPrivileges.PUBLIC))) { rval.Roles.AddRange(roles); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the role list of <c>TO</c>.</summary>
	/// <param name="roles">Roles.</param>
	/// <returns>Returns the roles, <c>PUBLIC</c> for none.</returns>
	private static string _Roles(IEnumerable<string> roles)
	{
		List<string> list = roles.Select(m => m.Trim()).Where(m => m.Length > 0).ToList();
		if((list.Count == 0) || list.Contains(PostgreSqlPrivileges.PUBLIC)) { return PostgreSqlPrivileges.PUBLIC; }
		return string.Join(", ", list.Select(PostgreSqlCatalog._Quote));
	}


	/// <summary>Gets an expression as it is compared.</summary>
	/// <param name="expression">Expression.</param>
	/// <returns>Returns the trimmed expression, NULL if it is empty.</returns>
	private static string? _Expression(string? expression)
	{
		string? rval = expression?.Trim();
		return (string.IsNullOrEmpty(rval) ? null : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a policy.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="name">Name of the policy.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the table or the policy does not exist.</returns>
	public static async Task<PostgreSqlPolicyDefinition?> LoadAsync(ICatalog catalog, string table, string name, CancellationToken cancellationToken = default)
	{
		object?[]? row = (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT " + _COLUMNS + " FROM pg_policy p WHERE p.polrelid = to_regclass(@t) AND p.polname = @n",
																		  cancellationToken, ("t", table), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		return ((row is null) ? null : _FromRow(table, row));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier, 0 for a new policy.</summary>
	public long Oid
	{
		get; private set;
	}


	/// <summary>Gets or sets the qualified name of the table.</summary>
	public string Table
	{
		get; set;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the command: <c>ALL</c>, <c>SELECT</c>, <c>INSERT</c>, <c>UPDATE</c> or <c>DELETE</c>.</summary>
	public string Command
	{
		get; set;
	} = "ALL";


	/// <summary>Gets or sets if the policy is permissive (combined with OR); FALSE for restrictive (combined with AND).</summary>
	public bool Permissive
	{
		get; set;
	} = true;


	/// <summary>Gets the names of the roles the policy applies to, unquoted; none (or <c>PUBLIC</c>) for all roles.</summary>
	public List<string> Roles
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the expression that selects the visible rows (<c>USING</c>), NULL for none.</summary>
	public string? Using
	{
		get; set;
	}


	/// <summary>Gets or sets the expression that new rows must meet (<c>WITH CHECK</c>), NULL for none.</summary>
	public string? WithCheck
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the name and table as they are written in ALTER POLICY and DROP POLICY.</summary>
	public string SqlName
	{
		get { return (PostgreSqlCatalog._Quote(Name) + " ON " + Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE POLICY statement and the comment.</summary>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetCreateStatements()
	{
		StringBuilder sql = new StringBuilder("CREATE POLICY ").Append(SqlName);
		if(!Permissive) { sql.Append(" AS RESTRICTIVE"); }
		if(Command != "ALL") { sql.Append(" FOR ").Append(Command); }
		sql.Append(" TO ").Append(_Roles(Roles));
		if(_Expression(Using) is string expression) { sql.Append("\n    USING (").Append(expression).Append(')'); }
		if(_Expression(WithCheck) is string check) { sql.Append("\n    WITH CHECK (").Append(check).Append(')'); }

		List<string> rval = [sql.ToString()];
		if(Comment is not null) { rval.Add("COMMENT ON POLICY " + SqlName + " IS " + PostgreSqlCatalog._Literal(Comment)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlPolicyDefinition Clone()
	{
		PostgreSqlPolicyDefinition rval = (PostgreSqlPolicyDefinition) MemberwiseClone();
		rval.Roles = Roles.ToList();
		return rval;
	}


	/// <summary>Checks the definition.</summary>
	/// <returns>Returns the first error, NULL if the definition is valid.</returns>
	public string? GetError()
	{
		if(Name.Trim().Length == 0) { return "postgresql:policy.error.name".LookUp("Enter a name."); }
		if(!Commands.Contains(Command)) { return "postgresql:policy.error.command".LookUp("The command $name is not known.", ("name", Command)); }
		if((Command == "INSERT") && (_Expression(Using) is not null))
		{
			return "postgresql:policy.error.insertusing".LookUp("A policy for INSERT has no USING expression; use WITH CHECK.");
		}
		if((Command is "SELECT" or "DELETE") && (_Expression(WithCheck) is not null))
		{
			return "postgresql:policy.error.check".LookUp("A policy for $name has no WITH CHECK expression; use USING.", ("name", Command));
		}
		return null;
	}


	/// <summary>Gets the statements that create or change the policy.</summary>
	/// <param name="original">Policy in the database, NULL for a new policy.</param>
	/// <returns>Returns the statements; none if nothing has changed.</returns>
	/// <remarks>An existing policy is renamed and changed with ALTER POLICY; if its command or type changes or an expression is
	///          removed, it is dropped and created again.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the definition is not valid.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlPolicyDefinition? original)
	{
		if(GetError() is string error) { throw new InvalidOperationException(error); }
		if(original is null) { return _GetCreateStatements(); }

		string? use = _Expression(Using), check = _Expression(WithCheck), oldUse = _Expression(original.Using), oldCheck = _Expression(original.WithCheck);
		if((Command != original.Command) || (Permissive != original.Permissive) || ((use is null) && (oldUse is not null)) || ((check is null) && (oldCheck is not null)))
		{
			return ["DROP POLICY " + original.SqlName, .. _GetCreateStatements()];
		}

		List<string> rval = [];
		if(Name != original.Name) { rval.Add("ALTER POLICY " + original.SqlName + " RENAME TO " + PostgreSqlCatalog._Quote(Name)); }

		StringBuilder alter = new();
		string roles = _Roles(Roles);
		if(roles != _Roles(original.Roles)) { alter.Append(" TO ").Append(roles); }
		if(use != oldUse) { alter.Append("\n    USING (").Append(use).Append(')'); }
		if(check != oldCheck) { alter.Append("\n    WITH CHECK (").Append(check).Append(')'); }
		if(alter.Length > 0) { rval.Add("ALTER POLICY " + SqlName + alter.ToString()); }

		if(Comment != original.Comment) { rval.Add("COMMENT ON POLICY " + SqlName + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}


	/// <summary>Gets the script of the policy.</summary>
	/// <returns>Returns CREATE POLICY and the comment, each ending with a semicolon and a line break.</returns>
	public string GetScript()
	{
		return string.Concat(_GetCreateStatements().Select(m => m + ";\n"));
	}
}
