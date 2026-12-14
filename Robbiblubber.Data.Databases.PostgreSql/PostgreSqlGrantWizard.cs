namespace Robbiblubber.Data.Databases.PostgreSql;

using Robbiblubber.Localization;



/// <summary>This class implements the grant wizard of PostgreSQL: it grants or revokes the same privileges on many objects of a
///          schema to or from many roles at once.</summary>
/// <remarks><para>The objects are the tables, views, materialized views, foreign tables, sequences, functions (also trigger
///          functions) and procedures of the schema; objects of extensions are left out, as are aggregates. The privileges are
///          chosen per object type, so that tables can get SELECT and sequences USAGE in one go.</para>
///          <para>The statements name several objects and roles each, for example
///          <c>GRANT SELECT, INSERT ON TABLE sales.customer, sales.orders TO staff, audit</c>; at most
///          <see cref="MAX_OBJECTS"/> objects are named in one statement. Revoking takes the privileges away only as far as the
///          current user has granted them (see <see cref="PostgreSqlPrivileges"/>).</para></remarks>
public sealed class PostgreSqlGrantWizard
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of objects that one statement names.</summary>
	public const int MAX_OBJECTS = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object types in the order of the statements.</summary>
	private static readonly string[] _ObjectTypes = ["TABLE", "SEQUENCE", "FUNCTION", "PROCEDURE"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="objects">Objects.</param>
	/// <param name="roles">Roles.</param>
	/// <param name="available">Privileges by object type.</param>
	private PostgreSqlGrantWizard(string schema, IReadOnlyList<PostgreSqlGrantObject> objects, IReadOnlyList<string> roles, IReadOnlyDictionary<string, IReadOnlyList<string>> available)
	{
		Schema = schema;
		Objects = objects;
		Roles = roles;
		Available = available;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the objects of a schema and the roles of the server.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Name of the schema, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the wizard: the objects sorted by object type and name, the roles with <c>PUBLIC</c> first and without the
	///          predefined roles (<c>pg_…</c>).</returns>
	public static async Task<PostgreSqlGrantWizard> LoadAsync(ICatalog catalog, string schema, CancellationToken cancellationToken = default)
	{
		PostgreSqlCatalog cat = (PostgreSqlCatalog) catalog;

		List<PostgreSqlGrantObject> objects = [];
		foreach(object?[] i in await cat._QueryAsync("SELECT c.relkind::text, c.relname::text, quote_ident(n.nspname) || '.' || quote_ident(c.relname), pg_get_userbyid(c.relowner)::text " +
													 "FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = @s AND c.relkind IN ('r', 'p', 'v', 'm', 'f', 'S') " +
													 "AND " + _PostgreSqlObjects._NotInExtension("pg_class", "c") + " ORDER BY c.relkind = 'S', c.relname",
													 cancellationToken, ("s", schema)).ConfigureAwait(false))
		{
			(string type, CatalogKind kind) = (PostgreSqlCatalog._String(i[0])) switch
			{
				"v" => ("TABLE", CatalogKind.View),
				"m" => ("TABLE", CatalogKind.MaterializedView),
				"f" => ("TABLE", PostgreSqlKinds.ForeignTable),
				"S" => ("SEQUENCE", CatalogKind.Sequence),
				_ => ("TABLE", CatalogKind.Table)
			};
			objects.Add(new(type, kind, PostgreSqlCatalog._String(i[1])!, PostgreSqlCatalog._String(i[2])!, PostgreSqlCatalog._String(i[3]) ?? string.Empty));
		}
		foreach(object?[] i in await cat._QueryAsync("SELECT p.prokind::text, p.prorettype IN ('trigger'::regtype, 'event_trigger'::regtype), " +
													 "p.proname::text || '(' || pg_get_function_identity_arguments(p.oid) || ')', " +
													 "quote_ident(n.nspname) || '.' || quote_ident(p.proname) || '(' || pg_get_function_identity_arguments(p.oid) || ')', " +
													 "pg_get_userbyid(p.proowner)::text FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace " +
													 "WHERE n.nspname = @s AND p.prokind IN ('f', 'p') AND " + _PostgreSqlObjects._NotInExtension("pg_proc", "p") + " " +
													 "ORDER BY p.prokind, p.proname, 3", cancellationToken, ("s", schema)).ConfigureAwait(false))
		{
			bool procedure = (PostgreSqlCatalog._String(i[0]) == "p");
			CatalogKind kind = (procedure ? CatalogKind.Procedure : (PostgreSqlCatalog._Bool(i[1]) ? PostgreSqlKinds.TriggerFunction : CatalogKind.Function));
			objects.Add(new((procedure ? "PROCEDURE" : "FUNCTION"), kind, PostgreSqlCatalog._String(i[2])!, PostgreSqlCatalog._String(i[3])!, PostgreSqlCatalog._String(i[4]) ?? string.Empty));
		}

		List<string> roles = [PostgreSqlPrivileges.PUBLIC];
		foreach(object?[] i in await cat._QueryAsync("SELECT rolname::text FROM pg_roles WHERE rolname !~ '^pg_' ORDER BY 1", cancellationToken).ConfigureAwait(false))
		{
			roles.Add(PostgreSqlCatalog._String(i[0])!);
		}

		Dictionary<string, IReadOnlyList<string>> available = [];
		foreach(string i in _ObjectTypes) { available[i] = (await PostgreSqlPrivileges.CreateAsync(catalog, i, cancellationToken).ConfigureAwait(false)).Available; }

		return new PostgreSqlGrantWizard(schema, objects, roles, available);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the objects of the schema, sorted by object type and name.</summary>
	public IReadOnlyList<PostgreSqlGrantObject> Objects
	{
		get;
	}


	/// <summary>Gets the roles: <c>PUBLIC</c> first, then the roles of the server by name, without the predefined roles.</summary>
	public IReadOnlyList<string> Roles
	{
		get;
	}


	/// <summary>Gets the privileges by object type (<c>TABLE</c>, <c>SEQUENCE</c>, <c>FUNCTION</c>, <c>PROCEDURE</c>), as the
	///          server knows them; <c>MAINTAIN</c> only from PostgreSQL 17.</summary>
	public IReadOnlyDictionary<string, IReadOnlyList<string>> Available
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks a choice of the wizard.</summary>
	/// <param name="objects">Chosen objects.</param>
	/// <param name="roles">Chosen roles.</param>
	/// <param name="privileges">Chosen privileges by object type.</param>
	/// <param name="revoke">Determines if the privileges are revoked instead of granted.</param>
	/// <param name="grantOption">Determines if the privileges are granted <c>WITH GRANT OPTION</c>, or if only the grant option is
	///                           revoked.</param>
	/// <returns>Returns the first error, NULL if the choice is complete: at least one object, one role and, for one of the object
	///          types of the objects, one privilege; grant options cannot be granted to <c>PUBLIC</c>.</returns>
	public string? GetError(IEnumerable<PostgreSqlGrantObject> objects, IEnumerable<string> roles, IReadOnlyDictionary<string, IReadOnlyCollection<string>> privileges,
							bool revoke = false, bool grantOption = false)
	{
		ArgumentNullException.ThrowIfNull(objects);
		ArgumentNullException.ThrowIfNull(roles);
		ArgumentNullException.ThrowIfNull(privileges);

		List<PostgreSqlGrantObject> list = objects.ToList();
		if(list.Count == 0) { return "postgresql:grantwizard.error.objects".LookUp("Select at least one object."); }
		if(!roles.Any()) { return "postgresql:grantwizard.error.roles".LookUp("Select at least one role."); }
		if(!list.Any(m => privileges.TryGetValue(m.ObjectType, out IReadOnlyCollection<string>? p) && (p.Count > 0)))
		{
			return "postgresql:grantwizard.error.privileges".LookUp("Select at least one privilege for the selected objects.");
		}
		if(grantOption && !revoke && roles.Contains(PostgreSqlPrivileges.PUBLIC))
		{
			return "postgresql:grantwizard.error.public".LookUp("Grant options can only be granted to roles, not to PUBLIC.");
		}
		return null;
	}


	/// <summary>Gets the statements that grant or revoke the privileges.</summary>
	/// <param name="objects">Chosen objects.</param>
	/// <param name="roles">Chosen roles, unquoted; <c>PUBLIC</c> for all roles.</param>
	/// <param name="privileges">Chosen privileges by object type; object types without privileges are left out.</param>
	/// <param name="revoke">Determines if the privileges are revoked instead of granted.</param>
	/// <param name="grantOption">Determines if the privileges are granted <c>WITH GRANT OPTION</c>, or if only the grant option is
	///                           revoked (<c>REVOKE GRANT OPTION FOR</c>).</param>
	/// <returns>Returns the statements, one per object type and up to <see cref="MAX_OBJECTS"/> objects, in the order tables,
	///          sequences, functions, procedures.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the choice is not complete (<see cref="GetError"/>).</exception>
	public IReadOnlyList<string> GetStatements(IEnumerable<PostgreSqlGrantObject> objects, IEnumerable<string> roles, IReadOnlyDictionary<string, IReadOnlyCollection<string>> privileges,
											   bool revoke = false, bool grantOption = false)
	{
		List<PostgreSqlGrantObject> list = objects.ToList();
		List<string> to = roles.Distinct().ToList();
		if(GetError(list, to, privileges, revoke, grantOption) is string error) { throw new InvalidOperationException(error); }

		string grantees = string.Join(", ", to.Select(m => (m == PostgreSqlPrivileges.PUBLIC) ? m : PostgreSqlCatalog._Quote(m)));
		List<string> rval = [];
		foreach(string type in _ObjectTypes)
		{
			if(!privileges.TryGetValue(type, out IReadOnlyCollection<string>? chosen) || (chosen.Count == 0)) { continue; }

			string names = string.Join(", ", Available[type].Where(chosen.Contains));
			if(names.Length == 0) { continue; }

			List<string> targets = list.Where(m => m.ObjectType == type).Select(m => m.SqlName).Distinct().ToList();
			for(int i = 0; i < targets.Count; i += MAX_OBJECTS)
			{
				string on = (" ON " + type + " " + string.Join(", ", targets.Skip(i).Take(MAX_OBJECTS)));
				rval.Add(revoke ? ("REVOKE " + (grantOption ? "GRANT OPTION FOR " : string.Empty) + names + on + " FROM " + grantees)
								: ("GRANT " + names + on + " TO " + grantees + (grantOption ? " WITH GRANT OPTION" : string.Empty)));
			}
		}
		return rval;
	}
}
