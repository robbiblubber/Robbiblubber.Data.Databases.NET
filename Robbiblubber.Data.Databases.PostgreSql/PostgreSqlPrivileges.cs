namespace Robbiblubber.Data.Databases.PostgreSql;

using Robbiblubber.Localization;



/// <summary>This class holds the privileges of a PostgreSQL object (its access control list) and creates the GRANT and REVOKE
///          statements that change them.</summary>
/// <remarks><para>Privileges belong to tables, views, materialized views and foreign tables (<c>TABLE</c>), sequences, functions,
///          procedures and aggregates, schemas, the database, types and domains. Objects without explicit privileges have the default
///          privileges of PostgreSQL: all privileges for the owner, and some for <c>PUBLIC</c>, for example EXECUTE on functions.</para>
///          <para>The grants of all grantors are shown together. REVOKE only removes what the current user has granted (or what
///          the owner has granted, for the owner and superusers); privileges granted by others stay, and PostgreSQL warns about
///          them.</para>
///          <para>Columns (<c>COLUMN</c>) have privileges of their own, which are granted on the table with the column after each
///          privilege, for example <c>GRANT SELECT (name) ON TABLE sales.customer TO staff</c>. Columns have no default privileges;
///          the privileges on the table apply to all of its columns.</para></remarks>
public sealed class PostgreSqlPrivileges
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the pseudo role of all roles.</summary>
	public const string PUBLIC = "PUBLIC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default privileges of <c>PUBLIC</c> by object type; the owner has all privileges by default.</summary>
	private static readonly Dictionary<string, string[]> _PublicDefaults = new() { ["FUNCTION"] = ["EXECUTE"], ["PROCEDURE"] = ["EXECUTE"], ["TYPE"] = ["USAGE"],
																				   ["DOMAIN"] = ["USAGE"], ["DATABASE"] = ["CONNECT", "TEMPORARY"] };

	/// <summary>Object types: keyword of GRANT, system catalog, columns of the ACL and the owner, type of <c>acldefault</c> (a
	///          space for none), and privileges.</summary>
	private static readonly (string Keyword, string CatalogTable, string Acl, string Owner, char Default, string[] Privileges)[] _Types =
		[("TABLE", "pg_class", "relacl", "relowner", 'r', ["SELECT", "INSERT", "UPDATE", "DELETE", "TRUNCATE", "REFERENCES", "TRIGGER", "MAINTAIN"]),
		 ("SEQUENCE", "pg_class", "relacl", "relowner", 's', ["USAGE", "SELECT", "UPDATE"]),
		 ("FUNCTION", "pg_proc", "proacl", "proowner", 'f', ["EXECUTE"]),
		 ("PROCEDURE", "pg_proc", "proacl", "proowner", 'f', ["EXECUTE"]),
		 ("SCHEMA", "pg_namespace", "nspacl", "nspowner", 'n', ["USAGE", "CREATE"]),
		 ("DATABASE", "pg_database", "datacl", "datdba", 'd', ["CONNECT", "CREATE", "TEMPORARY"]),
		 ("TYPE", "pg_type", "typacl", "typowner", 'T', ["USAGE"]),
		 ("DOMAIN", "pg_type", "typacl", "typowner", 'T', ["USAGE"]),
		 ("COLUMN", "pg_attribute", "attacl", "relowner", ' ', ["SELECT", "INSERT", "UPDATE", "REFERENCES"])];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="objectType">Object type as it is written in GRANT, for example <c>TABLE</c> or <c>SCHEMA</c>.</param>
	/// <param name="privileges">Privileges of the object type, NULL for all that PostgreSQL knows.</param>
	/// <exception cref="ArgumentException">Thrown when the object type has no privileges.</exception>
	public PostgreSqlPrivileges(string objectType, IReadOnlyList<string>? privileges = null)
	{
		int n = Array.FindIndex(_Types, m => m.Keyword == objectType);
		if(n < 0) { throw new ArgumentException("Objects of the type " + objectType + " have no privileges.", nameof(objectType)); }

		ObjectType = objectType;
		Available = (privileges ?? _Types[n].Privileges);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type, system catalog and object identifier of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the object type, the system catalog and the object identifier (0 for the current database, the table for a
	///          column), NULL if the item has no privileges.</returns>
	private static (string ObjectType, string CatalogTable, long Oid)? _GetTarget(ICatalogItem item)
	{
		if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return null; }

		return item switch
		{
			PostgreSqlDatabaseItem => ("DATABASE", "pg_database", 0),
			PostgreSqlColumnItem c => (c.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM) ? null : ("COLUMN", "pg_attribute", c.Table.Oid)),
			PostgreSqlSchemaItem s => ("SCHEMA", "pg_namespace", s.Oid),
			PostgreSqlTableItem t => ("TABLE", "pg_class", t.Oid),
			PostgreSqlObjectItem o when (o.Kind == CatalogKind.Sequence) => ("SEQUENCE", "pg_class", o.Oid),
			PostgreSqlObjectItem o when ((o.Kind == CatalogKind.Function) || (o.Kind == PostgreSqlKinds.TriggerFunction) || (o.Kind == PostgreSqlKinds.Aggregate)) => ("FUNCTION", "pg_proc", o.Oid),
			PostgreSqlObjectItem o when (o.Kind == CatalogKind.Procedure) => ("PROCEDURE", "pg_proc", o.Oid),
			PostgreSqlObjectItem o when (o.Kind == CatalogKind.UserDefinedType) => ("TYPE", "pg_type", o.Oid),
			PostgreSqlObjectItem o when (o.Kind == PostgreSqlKinds.Domain) => ("DOMAIN", "pg_type", o.Oid),
			_ => null
		};
	}


	/// <summary>Finds a function or procedure by the name that <see cref="GetSqlName"/> returns for it.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="sqlName">Name, for example <c>sales.twice(n integer)</c>, or the signature without argument names
	///                       (<c>sales.twice(integer)</c>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the object identifier, NULL if there is no such routine.</returns>
	/// <remarks><c>to_regprocedure</c> cannot be used: the name contains the argument names, which it rejects with a syntax
	///          error.</remarks>
	private static async Task<long?> _FindRoutineAsync(PostgreSqlCatalog catalog, string sqlName, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT p.oid::bigint, s.nspname::text, p.proname::text, pg_get_function_identity_arguments(p.oid), " +
														 "p.oid::regprocedure::text FROM pg_proc p JOIN pg_namespace s ON s.oid = p.pronamespace " +
														 "WHERE strpos(@n, p.proname) > 0", cancellationToken, ("n", sqlName)).ConfigureAwait(false);
		foreach(object?[] i in rows)
		{
			string name = (PostgreSqlCatalog._Qualify(PostgreSqlCatalog._String(i[1])!, PostgreSqlCatalog._String(i[2])!) + "(" + (PostgreSqlCatalog._String(i[3]) ?? string.Empty) + ")");
			if((name == sqlName) || (PostgreSqlCatalog._String(i[4]) == sqlName)) { return PostgreSqlCatalog._Long(i[0]); }
		}
		return null;
	}


	/// <summary>Splits the name of a column as it is written after the object type (<see cref="GetSqlName"/>).</summary>
	/// <param name="sqlName">Name, for example <c>sales.customer ("name")</c>.</param>
	/// <returns>Returns the name of the table and the quoted name of the column.</returns>
	/// <exception cref="ArgumentException">Thrown when the name has no column.</exception>
	private static (string Table, string Column) _SplitColumn(string sqlName)
	{
		bool quoted = false;
		int n = -1;
		for(int i = 0; i < sqlName.Length; i++)
		{
			if(sqlName[i] == '"') { quoted = !quoted; }
			else if((!quoted) && (sqlName[i] == '(')) { n = i; }
		}
		if((n < 1) || (!sqlName.EndsWith(')'))) { throw new ArgumentException("The name " + sqlName + " has no column.", nameof(sqlName)); }

		return (sqlName[..n].TrimEnd(), sqlName[(n + 1)..^1].Trim());
	}


	/// <summary>Removes the quotes of an identifier.</summary>
	/// <param name="name">Identifier, quoted or not.</param>
	/// <returns>Returns the name.</returns>
	private static string _Unquote(string name)
	{
		return ((name.Length >= 2) && name.StartsWith('"') && name.EndsWith('"')) ? name[1..^1].Replace("\"\"", "\"") : name.ToLowerInvariant();
	}


	/// <summary>Reads privileges.</summary>
	/// <param name="cat">Catalog.</param>
	/// <param name="n">Index of the object type in <see cref="_Types"/>.</param>
	/// <param name="source">Query of one row with the columns <c>acl</c> and <c>owner</c>.</param>
	/// <param name="column">Name of the column for column privileges, NULL otherwise.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters of the query.</param>
	/// <returns>Returns the privileges, NULL if the query returns no row.</returns>
	private static async Task<PostgreSqlPrivileges?> _LoadAsync(PostgreSqlCatalog cat, int n, string source, string? column, CancellationToken cancellationToken,
																params (string Name, object? Value)[] parameters)
	{
		(string Keyword, string CatalogTable, string Acl, string Owner, char Default, string[] Privileges) type = _Types[n];
		object?[]? head = (await cat._QueryAsync("SELECT pg_get_userbyid(x.owner)::text, current_setting('server_version_num')::int FROM (" + source + ") x", cancellationToken, parameters)
									.ConfigureAwait(false)).FirstOrDefault();
		if(head is null) { return null; }

		IReadOnlyList<string> privileges = type.Privileges;
		if((type.Keyword == "TABLE") && (PostgreSqlCatalog._Long(head[1]) < 170000)) { privileges = privileges.Where(m => m != "MAINTAIN").ToList(); }

		string acl = ((type.Default == ' ') ? "x.acl" : ("COALESCE(x.acl, acldefault('" + type.Default + "', x.owner))"));
		PostgreSqlPrivileges rval = new(type.Keyword, privileges) { Owner = PostgreSqlCatalog._String(head[0]), Column = column };
		foreach(object?[] i in await cat._QueryAsync("SELECT CASE WHEN a.grantee = 0 THEN 'PUBLIC' ELSE pg_get_userbyid(a.grantee)::text END, a.privilege_type::text, bool_or(a.is_grantable) " +
													 "FROM (" + source + ") x CROSS JOIN LATERAL aclexplode(" + acl + ") a GROUP BY 1, 2", cancellationToken, parameters).ConfigureAwait(false))
		{
			string role = PostgreSqlCatalog._String(i[0])!, privilege = PostgreSqlCatalog._String(i[1])!;
			if(!rval.Available.Contains(privilege)) { continue; }

			PostgreSqlGrant? grant = rval.Grants.FirstOrDefault(m => m.Role == role);
			if(grant is null) { rval.Grants.Add(grant = new PostgreSqlGrant(role)); }
			grant.Privileges.Add(privilege);
			if(PostgreSqlCatalog._Bool(i[2])) { grant.GrantOptions.Add(privilege); }
		}
		rval._Sort();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an item has privileges.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for the database, user schemas, relations and their columns, sequences, routines, types and domains outside
	///          the system schemas.</returns>
	public static bool HasPrivileges(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return (_GetTarget(item) is not null);
	}


	/// <summary>Gets the name of an item as it is written in GRANT and REVOKE, after the object type.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the name: the quoted name of the database or schema, the signature of routines, the qualified name of the
	///          table with the quoted column in parentheses for columns (<c>sales.customer ("name")</c>), otherwise the qualified
	///          name.</returns>
	public static string GetSqlName(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is PostgreSqlColumnItem c) { return (c.Table.QualifiedName + " (" + PostgreSqlCatalog._Quote(c.Name) + ")"); }
		return ((item is PostgreSqlDatabaseItem or PostgreSqlSchemaItem) ? PostgreSqlCatalog._Quote(item.Name) : item.QualifiedName);
	}


	/// <summary>Reads the privileges of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges, NULL if the item has none or no longer exists.</returns>
	public static async Task<PostgreSqlPrivileges?> LoadAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(_GetTarget(item) is not { } target) { return null; }

		if(item is PostgreSqlColumnItem c) { return await LoadColumnAsync(item.Catalog, target.Oid, c.Name, cancellationToken).ConfigureAwait(false); }
		return await LoadAsync(item.Catalog, target.ObjectType, target.Oid, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Reads the privileges of an object.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="objectType">Object type as it is written in GRANT, for example <c>TABLE</c>.</param>
	/// <param name="oid">Object identifier, 0 for the current database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges, NULL if the object does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the object type has no privileges, or is <c>COLUMN</c>
	///                                      (<see cref="LoadColumnAsync"/>).</exception>
	public static async Task<PostgreSqlPrivileges?> LoadAsync(ICatalog catalog, string objectType, long oid, CancellationToken cancellationToken = default)
	{
		int n = Array.FindIndex(_Types, m => m.Keyword == objectType);
		if((n < 0) || (objectType == "COLUMN")) { throw new ArgumentException("Objects of the type " + objectType + " have no privileges of their own.", nameof(objectType)); }

		string where = ((oid == 0) ? "datname = current_database()" : ("oid = " + oid.ToString() + "::oid"));
		return await _LoadAsync((PostgreSqlCatalog) catalog, n, "SELECT " + _Types[n].Acl + " AS acl, " + _Types[n].Owner + " AS owner FROM " + _Types[n].CatalogTable + " WHERE " + where,
								null, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Reads the privileges of a column.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="tableOid">Object identifier of the table.</param>
	/// <param name="column">Name of the column.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges of the column, without the privileges on the table; NULL if the column does not exist.</returns>
	public static async Task<PostgreSqlPrivileges?> LoadColumnAsync(ICatalog catalog, long tableOid, string column, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(column);
		return await _LoadAsync((PostgreSqlCatalog) catalog, Array.FindIndex(_Types, m => m.Keyword == "COLUMN"),
								"SELECT a.attacl AS acl, c.relowner AS owner FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid " +
								"WHERE a.attrelid = " + tableOid.ToString() + "::oid AND a.attname = @col AND a.attnum > 0 AND NOT a.attisdropped",
								column, cancellationToken, ("col", column)).ConfigureAwait(false);
	}


	/// <summary>Reads the privileges of an object by its name.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="objectType">Object type as it is written in GRANT, for example <c>TABLE</c>.</param>
	/// <param name="sqlName">Name as it is written after the object type (<see cref="GetSqlName"/>), for example
	///                       <c>sales.customer</c>, <c>sales.twice(integer)</c> or, for a column, <c>sales.customer (name)</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges, NULL if the object does not exist.</returns>
	public static async Task<PostgreSqlPrivileges?> LoadByNameAsync(ICatalog catalog, string objectType, string sqlName, CancellationToken cancellationToken = default)
	{
		string? lookup = objectType switch
		{
			"TABLE" or "SEQUENCE" or "COLUMN" => "to_regclass(@n)",
			"FUNCTION" or "PROCEDURE" => "to_regprocedure(@n)",
			"SCHEMA" => "to_regnamespace(@n)",
			"TYPE" or "DOMAIN" => "to_regtype(@n)",
			_ => null
		};
		if(objectType == "DATABASE") { return await LoadAsync(catalog, objectType, 0, cancellationToken).ConfigureAwait(false); }
		if(lookup is null) { throw new ArgumentException("Objects of the type " + objectType + " have no privileges.", nameof(objectType)); }
		if((objectType == "FUNCTION") || (objectType == "PROCEDURE"))
		{
			long? routine = await _FindRoutineAsync((PostgreSqlCatalog) catalog, sqlName, cancellationToken).ConfigureAwait(false);
			return ((routine is long n) ? await LoadAsync(catalog, objectType, n, cancellationToken).ConfigureAwait(false) : null);
		}

		(string Table, string Column)? column = ((objectType == "COLUMN") ? _SplitColumn(sqlName) : null);
		object? oid = await ((PostgreSqlCatalog) catalog)._ScalarAsync("SELECT " + lookup + "::oid::bigint", cancellationToken, ("n", column?.Table ?? sqlName)).ConfigureAwait(false);
		if((oid is null) || (oid is DBNull)) { return null; }

		if(column is not null) { return await LoadColumnAsync(catalog, PostgreSqlCatalog._Long(oid), _Unquote(column.Value.Column), cancellationToken).ConfigureAwait(false); }
		return await LoadAsync(catalog, objectType, PostgreSqlCatalog._Long(oid), cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Creates the privileges of a new object: none but those of its owner, the current user.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="objectType">Object type as it is written in GRANT, for example <c>TABLE</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges, with the privileges the server knows for the object type.</returns>
	public static async Task<PostgreSqlPrivileges> CreateAsync(ICatalog catalog, string objectType, CancellationToken cancellationToken = default)
	{
		object?[] row = (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT current_user::text, current_setting('server_version_num')::int", cancellationToken).ConfigureAwait(false))[0];
		PostgreSqlPrivileges rval = new(objectType);
		if((objectType == "TABLE") && (PostgreSqlCatalog._Long(row[1]) < 170000)) { rval = new(objectType, rval.Available.Where(m => m != "MAINTAIN").ToList()); }

		rval.Owner = PostgreSqlCatalog._String(row[0]);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets privileges in the order of <see cref="Available"/>.</summary>
	/// <param name="privileges">Privileges.</param>
	/// <param name="suffix">Text after each privilege, for example the column in parentheses.</param>
	/// <returns>Returns the privileges separated by commas.</returns>
	private string _List(IEnumerable<string> privileges, string suffix)
	{
		HashSet<string> set = new(privileges);
		return string.Join(", ", Available.Where(set.Contains).Select(m => m + suffix));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sorts the grants: the owner first, then <c>PUBLIC</c>, then the other roles by name.</summary>
	internal void _Sort()
	{
		Grants.Sort((a, b) => ((a.Role == Owner) ? -1 : ((b.Role == Owner) ? 1 :
							   ((a.Role == PUBLIC) ? -1 : ((b.Role == PUBLIC) ? 1 : string.CompareOrdinal(a.Role, b.Role))))));
	}


	/// <summary>Gets the GRANT and REVOKE statements that change the privileges.</summary>
	/// <param name="original">Privileges in the database, NULL for a new object, which has only the privileges of its owner.</param>
	/// <param name="on">Text after the privileges, for example <c> ON TABLE sales.customer</c>.</param>
	/// <param name="prefix">Text before GRANT and REVOKE, for example <c>ALTER DEFAULT PRIVILEGES </c>.</param>
	/// <param name="column">Quoted name of the column for column privileges, NULL otherwise.</param>
	/// <returns>Returns the statements: first the REVOKE statements, then the GRANT statements; none if nothing has changed.</returns>
	internal IReadOnlyList<string> _GetStatements(PostgreSqlPrivileges? original, string on, string prefix, string? column = null)
	{
		string suffix = ((column is null) ? string.Empty : (" (" + column + ")"));
		List<string> revoke = [], grant = [];
		List<PostgreSqlGrant> old = (original?.Grants ?? []);

		foreach(string role in old.Select(m => m.Role).Union(Grants.Select(m => m.Role)))
		{
			PostgreSqlGrant? o = old.FirstOrDefault(m => m.Role == role), n = Grants.FirstOrDefault(m => m.Role == role);
			if((o is null) && (n is not null) && (original is null) && (role == Owner)) { continue; }

			HashSet<string> op = new(o?.Privileges ?? []), og = new(o?.GrantOptions ?? []);
			HashSet<string> np = new(n?.Privileges ?? []), ng = new((n?.GrantOptions ?? []).Where(np.Contains));
			string to = ((role == PUBLIC) ? PUBLIC : PostgreSqlCatalog._Quote(role));

			string removed = _List(op.Except(np), suffix);
			if(removed.Length > 0) { revoke.Add(prefix + "REVOKE " + removed + on + " FROM " + to); }
			string options = _List(og.Intersect(np).Except(ng), suffix);
			if(options.Length > 0) { revoke.Add(prefix + "REVOKE GRANT OPTION FOR " + options + on + " FROM " + to); }

			string plain = _List(np.Except(op).Except(ng), suffix);
			if(plain.Length > 0) { grant.Add(prefix + "GRANT " + plain + on + " TO " + to); }
			string granting = _List(ng.Except(og), suffix);
			if(granting.Length > 0) { grant.Add(prefix + "GRANT " + granting + on + " TO " + to + " WITH GRANT OPTION"); }
		}
		return [.. revoke, .. grant];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type as it is written in GRANT, for example <c>TABLE</c>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the privileges of the object type, in the order of the documentation of PostgreSQL.</summary>
	public IReadOnlyList<string> Available
	{
		get;
	}


	/// <summary>Gets the name of the column of column privileges, NULL otherwise or if unknown.</summary>
	public string? Column
	{
		get; init;
	}


	/// <summary>Gets or sets the owner of the object, NULL if unknown.</summary>
	public string? Owner
	{
		get; set;
	}


	/// <summary>Gets the grants, one per role.</summary>
	public List<PostgreSqlGrant> Grants
	{
		get; private set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlPrivileges Clone()
	{
		PostgreSqlPrivileges rval = (PostgreSqlPrivileges) MemberwiseClone();
		rval.Grants = Grants.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Checks the grants.</summary>
	/// <returns>Returns the first error, NULL if the grants are valid.</returns>
	public string? GetError()
	{
		if(Grants.Any(m => m.Role.Trim().Length == 0)) { return "postgresql:privileges.error.role".LookUp("Every row of the privileges needs a role."); }
		if(Grants.GroupBy(m => m.Role).FirstOrDefault(m => m.Count() > 1) is IGrouping<string, PostgreSqlGrant> twice)
		{
			return "postgresql:privileges.error.duplicate".LookUp("The privileges of $name are listed more than once.", ("name", twice.Key));
		}
		return null;
	}


	/// <summary>Gets the default privileges of the object: all privileges for the owner, and those of <c>PUBLIC</c>, for example
	///          EXECUTE on functions; columns have none.</summary>
	/// <returns>Returns the privileges.</returns>
	public PostgreSqlPrivileges GetDefault()
	{
		PostgreSqlPrivileges rval = Clone();
		rval.Grants = [];
		if((Owner is not null) && (ObjectType != "COLUMN"))
		{
			PostgreSqlGrant owner = new(Owner);
			owner.Privileges.UnionWith(Available);
			rval.Grants.Add(owner);
		}
		if(_PublicDefaults.TryGetValue(ObjectType, out string[]? pub))
		{
			PostgreSqlGrant g = new(PUBLIC);
			g.Privileges.UnionWith(pub.Where(Available.Contains));
			rval.Grants.Add(g);
		}
		return rval;
	}


	/// <summary>Gets the GRANT and REVOKE statements that change the privileges.</summary>
	/// <param name="original">Privileges in the database, NULL for a new object, which has only the privileges of its owner.</param>
	/// <param name="sqlName">Name of the object as it is written after the object type (<see cref="GetSqlName"/>).</param>
	/// <returns>Returns the statements: first the REVOKE statements, then the GRANT statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the grants are not valid.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlPrivileges? original, string sqlName)
	{
		if(GetError() is string error) { throw new InvalidOperationException(error); }

		if(ObjectType == "COLUMN")
		{
			(string table, string column) = _SplitColumn(sqlName);
			return _GetStatements(original, " ON TABLE " + table, string.Empty, column);
		}
		return _GetStatements(original, " ON " + ObjectType + " " + sqlName, string.Empty);
	}
}
