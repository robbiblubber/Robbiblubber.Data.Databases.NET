namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class implements the grant wizard of a SQL Server schema: it grants, denies or revokes the same permissions on
///          many objects of the schema for many users and roles.</summary>
/// <remarks><para>The objects are the tables, views, procedures, functions, sequences and synonyms of the schema. Each object
///          type has its own permissions (<see cref="Available"/>); table-valued functions have the permissions of tables, scalar
///          functions those of procedures.</para>
///          <para>There is one statement per object, for example <c>GRANT SELECT, INSERT ON OBJECT::dbo.Kunden TO Verkauf,
///          Lager</c>. <c>DENY</c> and <c>REVOKE</c> use <c>CASCADE</c>, so they also work for permissions that have been granted
///          with grant option.</para></remarks>
public sealed class SqlServerGrantWizard
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object type of tables and views.</summary>
	public const string TABLE = "TABLE";

	/// <summary>Object type of procedures and scalar functions.</summary>
	public const string ROUTINE = "ROUTINE";

	/// <summary>Object type of table-valued functions.</summary>
	public const string TABLE_FUNCTION = "TABLE FUNCTION";

	/// <summary>Object type of sequences.</summary>
	public const string SEQUENCE = "SEQUENCE";

	/// <summary>Object type of synonyms.</summary>
	public const string SYNONYM = "SYNONYM";

	/// <summary>Action that grants permissions.</summary>
	public const string GRANT = "GRANT";

	/// <summary>Action that denies permissions.</summary>
	public const string DENY = "DENY";

	/// <summary>Action that revokes permissions.</summary>
	public const string REVOKE = "REVOKE";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object types, in the order of the editor.</summary>
	public static IReadOnlyList<string> ObjectTypes
	{
		get;
	} = [TABLE, TABLE_FUNCTION, ROUTINE, SEQUENCE, SYNONYM];


	/// <summary>Gets the permissions by object type.</summary>
	public static IReadOnlyDictionary<string, IReadOnlyList<string>> Available
	{
		get;
	} = new Dictionary<string, IReadOnlyList<string>>()
	{
		[TABLE] = ["SELECT", "INSERT", "UPDATE", "DELETE", "REFERENCES", "VIEW DEFINITION", "VIEW CHANGE TRACKING", "ALTER", "CONTROL", "TAKE OWNERSHIP"],
		[TABLE_FUNCTION] = ["SELECT", "INSERT", "UPDATE", "DELETE", "REFERENCES", "VIEW DEFINITION", "ALTER", "CONTROL", "TAKE OWNERSHIP"],
		[ROUTINE] = ["EXECUTE", "VIEW DEFINITION", "ALTER", "CONTROL", "TAKE OWNERSHIP"],
		[SEQUENCE] = ["UPDATE", "REFERENCES", "VIEW DEFINITION", "ALTER", "CONTROL", "TAKE OWNERSHIP"],
		[SYNONYM] = ["SELECT", "INSERT", "UPDATE", "DELETE", "EXECUTE", "VIEW DEFINITION", "CONTROL", "TAKE OWNERSHIP"]
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="objects">Objects.</param>
	/// <param name="principals">Users and roles.</param>
	private SqlServerGrantWizard(string? database, string schema, IReadOnlyList<SqlServerGrantObject> objects, IReadOnlyList<string> principals)
	{
		Database = database;
		Schema = schema;
		Objects = objects;
		Principals = principals;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the objects of the schema, sorted by object type and name.</summary>
	public IReadOnlyList<SqlServerGrantObject> Objects
	{
		get;
	}


	/// <summary>Gets the users and roles that permissions can be granted to, sorted by name.</summary>
	public IReadOnlyList<string> Principals
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the objects of a schema and the users and roles of the database.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the wizard.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerGrantWizard> LoadAsync(ICatalog catalog, string? database, string schema, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(schema);
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);

		List<SqlServerGrantObject> objects = [];
		foreach(object?[] i in await c._QueryAsync(database, "SELECT o.name, o.type FROM sys.objects o WHERE o.schema_id = SCHEMA_ID(" + SqlServerCatalog._Literal(schema) + ") " +
															 "AND o.is_ms_shipped = 0 AND o.type IN ('U', 'V', 'P', 'PC', 'FN', 'FS', 'IF', 'TF', 'FT', 'SO', 'SN') ORDER BY o.name",
												   cancellationToken).ConfigureAwait(false))
		{
			(string type, CatalogKind kind) = (SqlServerCatalog._String(i[1])?.Trim()) switch
			{
				"U" => (TABLE, CatalogKind.Table),
				"V" => (TABLE, CatalogKind.View),
				"P" or "PC" => (ROUTINE, CatalogKind.Procedure),
				"FN" or "FS" => (ROUTINE, CatalogKind.Function),
				"IF" or "TF" or "FT" => (TABLE_FUNCTION, CatalogKind.Function),
				"SO" => (SEQUENCE, CatalogKind.Sequence),
				_ => (SYNONYM, CatalogKind.Synonym)
			};
			objects.Add(new SqlServerGrantObject(type, kind, schema, SqlServerCatalog._String(i[0])!));
		}
		List<string> order = [.. ObjectTypes];
		objects = objects.OrderBy(m => order.IndexOf(m.ObjectType)).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();

		List<string> principals = (await c._QueryAsync(database, "SELECT p.name FROM sys.database_principals p WHERE p.type IN ('S', 'U', 'G', 'R', 'A', 'E', 'X', 'C', 'K') " +
																 "AND p.is_fixed_role = 0 AND p.name NOT IN ('sys', 'INFORMATION_SCHEMA', 'dbo') ORDER BY p.name",
														cancellationToken).ConfigureAwait(false))
								  .Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).ToList();
		return new SqlServerGrantWizard(database, schema, objects, principals);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets why the permissions cannot be applied.</summary>
	/// <param name="objects">Selected objects.</param>
	/// <param name="principals">Selected users and roles.</param>
	/// <param name="permissions">Selected permissions by object type.</param>
	/// <param name="action">Action: <see cref="GRANT"/>, <see cref="DENY"/> or <see cref="REVOKE"/>.</param>
	/// <param name="grantOption">For <see cref="GRANT"/>, determines if the permissions are granted with grant option; for
	///                           <see cref="REVOKE"/>, if only the grant option is revoked.</param>
	/// <returns>Returns the error text, NULL if the permissions can be applied.</returns>
	public string? GetError(IEnumerable<SqlServerGrantObject> objects, IEnumerable<string> principals, IReadOnlyDictionary<string, IReadOnlyCollection<string>> permissions,
							string action, bool grantOption)
	{
		ArgumentNullException.ThrowIfNull(objects);
		ArgumentNullException.ThrowIfNull(principals);
		ArgumentNullException.ThrowIfNull(permissions);

		if(action is not (GRANT or DENY or REVOKE)) { return SqlServerDefinitions._Error("grantwizard", "action", "The action is unknown."); }
		List<SqlServerGrantObject> list = objects.ToList();
		if(list.Count == 0) { return SqlServerDefinitions._Error("grantwizard", "objects", "Select at least one object."); }
		if(!principals.Any()) { return SqlServerDefinitions._Error("grantwizard", "principals", "Select at least one user or role."); }
		foreach(KeyValuePair<string, IReadOnlyCollection<string>> i in permissions)
		{
			if(!Available.TryGetValue(i.Key, out IReadOnlyList<string>? available)) { return SqlServerDefinitions._Error("grantwizard", "type", "The object type $name is unknown.", ("name", i.Key)); }
			if(i.Value.FirstOrDefault(m => !available.Contains(m)) is string permission)
			{
				return SqlServerDefinitions._Error("grantwizard", "permission", "The permission $name cannot be granted here.", ("name", permission));
			}
		}
		if(!list.Any(m => permissions.TryGetValue(m.ObjectType, out IReadOnlyCollection<string>? p) && (p.Count > 0)))
		{
			return SqlServerDefinitions._Error("grantwizard", "none", "Select at least one permission for the selected objects.");
		}
		return null;
	}


	/// <summary>Gets the statements that apply the permissions.</summary>
	/// <param name="objects">Selected objects.</param>
	/// <param name="principals">Selected users and roles.</param>
	/// <param name="permissions">Selected permissions by object type; objects whose type has none are left out.</param>
	/// <param name="action">Action: <see cref="GRANT"/>, <see cref="DENY"/> or <see cref="REVOKE"/>.</param>
	/// <param name="grantOption">For <see cref="GRANT"/>, determines if the permissions are granted with grant option; for
	///                           <see cref="REVOKE"/>, if only the grant option is revoked; not used for <see cref="DENY"/>.</param>
	/// <returns>Returns the statements, without terminating semicolons. In another database than the database of the connection,
	///          the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(IEnumerable<SqlServerGrantObject> objects, IEnumerable<string> principals, IReadOnlyDictionary<string, IReadOnlyCollection<string>> permissions,
											   string action, bool grantOption)
	{
		ArgumentNullException.ThrowIfNull(objects);
		ArgumentNullException.ThrowIfNull(principals);
		ArgumentNullException.ThrowIfNull(permissions);

		List<string> rval = [];
		string to = string.Join(", ", principals.Select(SqlServerCatalog._Quote));
		foreach(SqlServerGrantObject i in objects)
		{
			if(!permissions.TryGetValue(i.ObjectType, out IReadOnlyCollection<string>? granted) || (granted.Count == 0)) { continue; }

			string what = (string.Join(", ", Available[i.ObjectType].Where(granted.Contains)) + " ON OBJECT::" + i.QualifiedName);
			rval.Add(action switch
			{
				GRANT => ("GRANT " + what + " TO " + to + (grantOption ? " WITH GRANT OPTION" : string.Empty)),
				DENY => ("DENY " + what + " TO " + to + " CASCADE"),
				_ => ("REVOKE " + (grantOption ? "GRANT OPTION FOR " : string.Empty) + what + " FROM " + to + " CASCADE")
			});
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
