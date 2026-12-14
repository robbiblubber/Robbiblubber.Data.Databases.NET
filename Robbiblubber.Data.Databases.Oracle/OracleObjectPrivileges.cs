namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes the privileges on an Oracle object (<c>GRANT … ON …</c>), for the privileges editor.</summary>
/// <remarks><para>The grants are read from <c>DBA_TAB_PRIVS</c> if the user may read it, otherwise from <c>ALL_TAB_PRIVS</c>
///          (the grants on objects of the user and the grants the user made or received). Grants of the same privilege by
///          several grantors are shown once. Revoking a grant needs to be its grantor, the owner of the object or
///          <c>GRANT ANY OBJECT PRIVILEGE</c>; revoking a privilege also revokes what the grantee has granted with it.</para>
///          <para>Privileges on columns (<c>UPDATE (…)</c>, <c>INSERT (…)</c>, <c>REFERENCES (…)</c>) are listed in
///          <see cref="ColumnGrants"/> and are not changed; revoking the privilege on the whole table revokes them too.</para></remarks>
public sealed class OracleObjectPrivileges
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object type of tables.</summary>
	public const string TABLE = "TABLE";

	/// <summary>Object type of views.</summary>
	public const string VIEW = "VIEW";

	/// <summary>Object type of materialized views.</summary>
	public const string MATERIALIZED_VIEW = "MATERIALIZED VIEW";

	/// <summary>Object type of sequences.</summary>
	public const string SEQUENCE = "SEQUENCE";

	/// <summary>Object type of procedures.</summary>
	public const string PROCEDURE = "PROCEDURE";

	/// <summary>Object type of functions.</summary>
	public const string FUNCTION = "FUNCTION";

	/// <summary>Object type of packages.</summary>
	public const string PACKAGE = "PACKAGE";

	/// <summary>Object type of types.</summary>
	public const string TYPE = "TYPE";

	/// <summary>Object type of directories.</summary>
	public const string DIRECTORY = "DIRECTORY";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Privileges by object type.</summary>
	private static readonly Dictionary<string, string[]> _Privileges = new(StringComparer.Ordinal)
	{
		[TABLE] = ["SELECT", "INSERT", "UPDATE", "DELETE", "READ", "ALTER", "INDEX", "REFERENCES", "DEBUG", "FLASHBACK", "ON COMMIT REFRESH", "QUERY REWRITE"],
		[VIEW] = ["SELECT", "INSERT", "UPDATE", "DELETE", "READ", "REFERENCES", "MERGE VIEW", "DEBUG", "FLASHBACK", "UNDER"],
		[MATERIALIZED_VIEW] = ["SELECT", "READ", "DEBUG", "FLASHBACK", "ON COMMIT REFRESH", "QUERY REWRITE"],
		[SEQUENCE] = ["SELECT", "ALTER"],
		[PROCEDURE] = ["EXECUTE", "DEBUG"],
		[FUNCTION] = ["EXECUTE", "DEBUG"],
		[PACKAGE] = ["EXECUTE", "DEBUG"],
		[TYPE] = ["EXECUTE", "DEBUG", "UNDER"],
		[DIRECTORY] = ["READ", "WRITE", "EXECUTE"]
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it; for directories <c>SYS</c>.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="objectType">Object type, for example <see cref="TABLE"/>.</param>
	/// <exception cref="ArgumentException">Thrown when the object type has no privileges.</exception>
	public OracleObjectPrivileges(string owner, string name, string objectType)
	{
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);
		if(!_Privileges.ContainsKey(objectType)) { throw new ArgumentException("The object type has no privileges.", nameof(objectType)); }

		Owner = owner;
		Name = name;
		ObjectType = objectType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the object type, for example <see cref="TABLE"/>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the privileges that can be granted on the object.</summary>
	public IReadOnlyList<string> AvailablePrivileges
	{
		get { return _Privileges[ObjectType]; }
	}


	/// <summary>Gets the grants.</summary>
	public List<OracleObjectGrant> Grants
	{
		get; private set;
	} = [];


	/// <summary>Gets the privileges on columns, for example <c>UPDATE (SALARY) TO HR_APP</c>; they are not changed.</summary>
	public IReadOnlyList<string> ColumnGrants
	{
		get; private set;
	} = [];


	/// <summary>Gets the object as it is written after <c>ON</c>, for example <c>HR.EMP</c> or <c>DIRECTORY DATA_DIR</c>.</summary>
	public string Target
	{
		get { return ((ObjectType == DIRECTORY) ? ("DIRECTORY " + _OracleDefinitions._Quote(Name)) : _OracleDefinitions._Qualify(Owner, Name)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the privileges that can be granted on objects of a type.</summary>
	/// <param name="objectType">Object type, for example <see cref="TABLE"/>.</param>
	/// <returns>Returns the privileges, empty for types without privileges.</returns>
	public static IReadOnlyList<string> GetPrivileges(string objectType)
	{
		return (_Privileges.TryGetValue(objectType, out string[]? rval) ? rval : []);
	}


	/// <summary>Reads the privileges on an object.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner; for directories <c>SYS</c>.</param>
	/// <param name="name">Name.</param>
	/// <param name="objectType">Object type, for example <see cref="TABLE"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the privileges.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog or the object type has no privileges.</exception>
	public static async Task<OracleObjectPrivileges> LoadAsync(ICatalog catalog, string owner, string name, string objectType, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = OracleSecurity._Catalog(catalog);
		OracleObjectPrivileges rval = new(owner, name, objectType);

		List<object?[]> rows = (await _OracleServerFolders._TryQueryAsync(c, "SELECT grantee, privilege, grantable FROM dba_tab_privs WHERE owner = :o AND table_name = :n " +
																			 "ORDER BY grantee, privilege", cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false)) ??
							   await c._QueryAsync("SELECT grantee, privilege, grantable FROM all_tab_privs WHERE table_schema = :o AND table_name = :n ORDER BY grantee, privilege",
												   cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		rval.Grants = rows.GroupBy(m => (OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!))
						  .Select(m => new OracleObjectGrant(m.Key.Item1, m.Key.Item2, m.Any(n => OracleCatalog._Bool(n[2])))).ToList();

		if(objectType is TABLE or VIEW)
		{
			List<object?[]> columns = (await _OracleServerFolders._TryQueryAsync(c, "SELECT privilege, column_name, grantee FROM dba_col_privs WHERE owner = :o AND table_name = :n " +
																					"ORDER BY privilege, column_name, grantee", cancellationToken, ("o", owner), ("n", name))
															 .ConfigureAwait(false)) ??
									  await c._QueryAsync("SELECT privilege, column_name, grantee FROM all_col_privs WHERE table_schema = :o AND table_name = :n " +
														  "ORDER BY privilege, column_name, grantee", cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
			rval.ColumnGrants = columns.Select(m => OracleCatalog._String(m[0]) + " (" + _OracleDefinitions._Quote(OracleCatalog._String(m[1])!) + ") TO " +
													_OracleDefinitions._Quote(OracleCatalog._String(m[2])!)).Distinct().ToList();
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a grantee as it is written in SQL.</summary>
	/// <param name="grantee">Grantee as the data dictionary stores it.</param>
	/// <returns>Returns the grantee; <c>PUBLIC</c> is not quoted.</returns>
	internal static string _Grantee(string grantee)
	{
		return ((grantee == OracleSecurity.PUBLIC) ? grantee : _OracleDefinitions._Quote(grantee));
	}


	/// <summary>Gets the statements that change the grants on an object.</summary>
	/// <param name="target">Object as it is written after <c>ON</c>.</param>
	/// <param name="grants">Grants the object shall have.</param>
	/// <param name="original">Grants the object has.</param>
	/// <returns>Returns the statements: per grantee the revokes first, then the grants and the grants with grant option.</returns>
	internal static List<string> _GetStatements(string target, IEnumerable<OracleObjectGrant> grants, IEnumerable<OracleObjectGrant> original)
	{
		List<string> rval = [];
		List<OracleObjectGrant> now = grants.ToList(), before = original.ToList();

		foreach(string i in now.Select(m => m.Grantee).Concat(before.Select(m => m.Grantee)).Distinct())
		{
			Dictionary<string, bool> wanted = now.Where(m => m.Grantee == i).GroupBy(m => m.Privilege).ToDictionary(m => m.Key, m => m.Any(n => n.Grantable));
			Dictionary<string, bool> current = before.Where(m => m.Grantee == i).GroupBy(m => m.Privilege).ToDictionary(m => m.Key, m => m.Any(n => n.Grantable));

			List<string> revoke = current.Where(m => (!wanted.TryGetValue(m.Key, out bool g)) || (m.Value && (!g))).Select(m => m.Key).ToList();
			List<string> grant = wanted.Where(m => (!m.Value) && ((!current.TryGetValue(m.Key, out bool g)) || g)).Select(m => m.Key).ToList();
			List<string> option = wanted.Where(m => m.Value && ((!current.TryGetValue(m.Key, out bool g)) || (!g))).Select(m => m.Key).ToList();

			string grantee = _Grantee(i);
			if(revoke.Count > 0) { rval.Add("REVOKE " + string.Join(", ", revoke) + " ON " + target + " FROM " + grantee); }
			if(grant.Count > 0) { rval.Add("GRANT " + string.Join(", ", grant) + " ON " + target + " TO " + grantee); }
			if(option.Count > 0) { rval.Add("GRANT " + string.Join(", ", option) + " ON " + target + " TO " + grantee + " WITH GRANT OPTION"); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the privileges.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleObjectPrivileges Clone()
	{
		OracleObjectPrivileges rval = (OracleObjectPrivileges) MemberwiseClone();
		rval.Grants = Grants.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets why the grants cannot be applied.</summary>
	/// <returns>Returns the error text, NULL if the grants are valid.</returns>
	public string? GetError()
	{
		if(Grants.FirstOrDefault(m => !AvailablePrivileges.Contains(m.Privilege)) is OracleObjectGrant g)
		{
			return _OracleDefinitions._Error("privileges", "unknown", "$privilege cannot be granted on this object.", ("privilege", g.Privilege));
		}
		if(Grants.Any(m => string.IsNullOrWhiteSpace(m.Grantee))) { return _OracleDefinitions._Error("privileges", "grantee", "Select a user or role for each row."); }
		if(Grants.Any(m => m.Grantee == Owner)) { return _OracleDefinitions._Error("privileges", "owner", "The owner has all privileges on the object."); }
		return null;
	}


	/// <summary>Gets the statements that make the changes.</summary>
	/// <param name="original">Privileges in the database.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(OracleObjectPrivileges original)
	{
		ArgumentNullException.ThrowIfNull(original);
		return _GetStatements(Target, Grants, original.Grants);
	}
}
