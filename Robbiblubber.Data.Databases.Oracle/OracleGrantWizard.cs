namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class grants or revokes the same privileges on many objects of a schema to or from many users and roles, for
///          the grant wizard.</summary>
/// <remarks><para>The wizard reads the tables, views, materialized views, sequences, procedures, functions, packages and types
///          of the schema with their grants (<see cref="LoadAsync"/>). <see cref="GetStatements"/> writes one statement per
///          object: a privilege is only granted on objects whose type has it, for example <c>EXECUTE</c> only on PL/SQL units
///          and types. Revoking only revokes privileges the grantee has, so the statements do not fail with ORA-01927.</para></remarks>
public sealed class OracleGrantWizard
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object types of the wizard, in the order they are listed.</summary>
	private static readonly string[] _Types = [OracleObjectPrivileges.TABLE, OracleObjectPrivileges.VIEW, OracleObjectPrivileges.MATERIALIZED_VIEW, OracleObjectPrivileges.SEQUENCE,
											   OracleObjectPrivileges.PROCEDURE, OracleObjectPrivileges.FUNCTION, OracleObjectPrivileges.PACKAGE, OracleObjectPrivileges.TYPE];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Schema as the data dictionary stores it.</param>
	/// <param name="objects">Objects of the schema.</param>
	private OracleGrantWizard(string owner, List<OracleGrantWizardObject> objects)
	{
		Owner = owner;
		Objects = objects;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema as the data dictionary stores it.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets the objects of the schema.</summary>
	public IReadOnlyList<OracleGrantWizardObject> Objects
	{
		get;
	}


	/// <summary>Gets the object types of the wizard.</summary>
	public static IReadOnlyList<string> ObjectTypes
	{
		get { return _Types; }
	}


	/// <summary>Gets the users and roles that are granted to or revoked from, as the data dictionary stores them; <c>PUBLIC</c>
	///          for all users.</summary>
	public List<string> Grantees
	{
		get;
	} = [];


	/// <summary>Gets the privileges, for example <c>SELECT</c>.</summary>
	public HashSet<string> Privileges
	{
		get;
	} = new(StringComparer.Ordinal);


	/// <summary>Gets or sets if the privileges are revoked; otherwise they are granted.</summary>
	public bool Revoke
	{
		get; set;
	}


	/// <summary>Gets or sets if the grantees may grant the privileges to others (<c>WITH GRANT OPTION</c>).</summary>
	public bool GrantOption
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the objects of a schema with their grants.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the wizard.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleGrantWizard> LoadAsync(ICatalog catalog, string owner, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = OracleSecurity._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(owner);

		List<object?[]> objects = await c._QueryAsync("SELECT o.object_name, CASE WHEN m.mview_name IS NOT NULL THEN 'MATERIALIZED VIEW' ELSE o.object_type END FROM all_objects o " +
													  "LEFT JOIN all_mviews m ON m.owner = o.owner AND m.mview_name = o.object_name AND o.object_type = 'TABLE' " +
													  "WHERE o.owner = :o AND o.object_type IN ('TABLE', 'VIEW', 'SEQUENCE', 'PROCEDURE', 'FUNCTION', 'PACKAGE', 'TYPE') " +
													  "AND o.generated = 'N' AND o.object_name NOT LIKE 'BIN$%' AND NOT EXISTS (SELECT 1 FROM all_tables t WHERE t.owner = o.owner " +
													  "AND t.table_name = o.object_name AND (t.iot_type = 'IOT_OVERFLOW' OR t.nested = 'YES')) " +
													  "ORDER BY o.object_name", cancellationToken, ("o", owner)).ConfigureAwait(false);
		List<object?[]> grants = (await _OracleServerFolders._TryQueryAsync(c, "SELECT table_name, grantee, privilege, grantable FROM dba_tab_privs WHERE owner = :o", cancellationToken,
																		   ("o", owner)).ConfigureAwait(false)) ??
								 await c._QueryAsync("SELECT table_name, grantee, privilege, grantable FROM all_tab_privs WHERE table_schema = :o", cancellationToken, ("o", owner))
										.ConfigureAwait(false);
		ILookup<string, object?[]> byObject = grants.ToLookup(m => OracleCatalog._String(m[0])!);

		List<OracleGrantWizardObject> list = objects.Select(m => (Name: OracleCatalog._String(m[0])!, Type: OracleCatalog._String(m[1])!))
													.DistinctBy(m => m.Name).Where(m => _Types.Contains(m.Type))
													.OrderBy(m => Array.IndexOf(_Types, m.Type)).ThenBy(m => m.Name, StringComparer.Ordinal)
													.Select(m => new OracleGrantWizardObject(m.Name, m.Type, byObject[m.Name].Select(n => new OracleObjectGrant(OracleCatalog._String(n[1])!,
																																							OracleCatalog._String(n[2])!,
																																							OracleCatalog._Bool(n[3])))
																													   .ToList()))
													.ToList();
		return new OracleGrantWizard(owner, list);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets why the wizard cannot be applied.</summary>
	/// <returns>Returns the error text, NULL if it can be applied.</returns>
	public string? GetError()
	{
		List<OracleGrantWizardObject> selected = Objects.Where(m => m.IsSelected).ToList();
		if(selected.Count == 0) { return _OracleDefinitions._Error("grantwizard", "objects", "Select at least one object."); }
		if(Grantees.Count == 0) { return _OracleDefinitions._Error("grantwizard", "grantees", "Select at least one user or role."); }
		if(Grantees.Contains(Owner)) { return _OracleDefinitions._Error("grantwizard", "owner", "The owner has all privileges on the objects."); }
		if(!selected.Any(m => OracleObjectPrivileges.GetPrivileges(m.ObjectType).Any(Privileges.Contains)))
		{
			return _OracleDefinitions._Error("grantwizard", "privileges", "Select at least one privilege that applies to the selected objects.");
		}
		return null;
	}


	/// <summary>Gets the statements that grant or revoke the privileges.</summary>
	/// <returns>Returns the statements, without terminating semicolons.</returns>
	public IReadOnlyList<string> GetStatements()
	{
		List<string> rval = [];
		string grantees = string.Join(", ", Grantees.Select(OracleObjectPrivileges._Grantee));

		foreach(OracleGrantWizardObject i in Objects.Where(m => m.IsSelected))
		{
			List<string> privileges = OracleObjectPrivileges.GetPrivileges(i.ObjectType).Where(Privileges.Contains).ToList();
			if(privileges.Count == 0) { continue; }

			string target = _OracleDefinitions._Qualify(Owner, i.Name);
			if(!Revoke)
			{
				rval.Add("GRANT " + string.Join(", ", privileges) + " ON " + target + " TO " + grantees + (GrantOption ? " WITH GRANT OPTION" : string.Empty));
				continue;
			}
			foreach(string j in Grantees)
			{
				List<string> granted = privileges.Where(m => i.Grants.Any(n => (n.Grantee == j) && (n.Privilege == m))).ToList();
				if(granted.Count > 0) { rval.Add("REVOKE " + string.Join(", ", granted) + " ON " + target + " FROM " + OracleObjectPrivileges._Grantee(j)); }
			}
		}
		return rval;
	}
}
