namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data.Common;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class creates the actions of the PostgreSQL catalog items and renames them.</summary>
/// <remarks><para>Objects are dropped with "Drop" (<c>RESTRICT</c>, which fails if other objects depend on the object) or with
///          "Drop Cascade" (<c>CASCADE</c>). The confirmation of both lists the dependent objects, which are read from
///          <c>pg_depend</c> the way PostgreSQL finds them: objects with a normal dependency on the object, on one of its columns
///          or on its row type, and recursively the objects that depend on those. Objects that are dropped with them automatically,
///          for example the indexes and constraints of a table, are not listed; parts of other objects are listed as the object they
///          belong to, for example the rule of a view as the view.</para>
///          <para>Renames are executed in one transaction on the catalog connection.</para></remarks>
internal static class _PostgreSqlActions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of dependent objects that a notice lists.</summary>
	private const int _MAX_DEPENDENTS = 25;

	/// <summary>Options of "Drop".</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);

	/// <summary>Options of "Drop Cascade".</summary>
	private const CatalogActionOption _CASCADE_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT |
														  CatalogActionOption.REFRESH_OWNER);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the step of the dependency query from a set of objects to the objects that depend on them.</summary>
	/// <param name="source">Name of the set with the columns <c>classid</c>, <c>objid</c> and <c>objsubid</c>.</param>
	/// <returns>Returns the SELECT statement: the object, or the object that it belongs to if it is part of another object (for
	///          example the rule of a view), if the dependency is normal, and the object itself.</returns>
	private static string _Step(string source)
	{
		return ("SELECT COALESCE(o.refclassid, p.classid), COALESCE(o.refobjid, p.objid), COALESCE(o.refobjsubid, p.objsubid), p.deptype = 'n', p.classid, p.objid, p.objsubid " +
				"FROM pg_depend p JOIN " + source + " q ON p.refclassid = q.classid AND p.refobjid = q.objid AND (q.objsubid = 0 OR p.refobjsubid = q.objsubid) " +
				"LEFT JOIN LATERAL (SELECT i.refclassid, i.refobjid, i.refobjsubid FROM pg_depend i WHERE i.classid = p.classid AND i.objid = p.objid AND i.objsubid = p.objsubid " +
				"AND i.deptype = 'i' LIMIT 1) o ON TRUE WHERE p.deptype IN ('n', 'a')");
	}


	/// <summary>Reads the notice of a drop action.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="objects">Query of the dropped objects (<see cref="_Objects"/>).</param>
	/// <param name="cascade">Determines if the action drops with <c>CASCADE</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if nothing depends on the object and it is dropped without <c>CASCADE</c>.</returns>
	private static async Task<string?> _GetDropNoticeAsync(ICatalogItem item, string objects, bool cascade, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> dependents = await _GetDependentsAsync((PostgreSqlCatalog) item.Catalog, objects, cancellationToken).ConfigureAwait(false);
		if(dependents.Count == 0)
		{
			return (cascade ? "postgresql:notice.nodependents".LookUp("No other objects depend on it.") : null);
		}

		StringBuilder rval = new(cascade ? "postgresql:notice.cascade".LookUp("The following objects depend on it and are dropped too:")
										 : "postgresql:notice.restrict".LookUp("The following objects depend on it, so the statement fails unless you use \"Drop Cascade\":"));
		rval.Append('\n');
		foreach(string i in dependents.Take(_MAX_DEPENDENTS)) { rval.Append("\n• ").Append(i); }
		if(dependents.Count > _MAX_DEPENDENTS)
		{
			rval.Append("\n… ").Append("postgresql:notice.more".LookUp("and $n more", ("n", (dependents.Count - _MAX_DEPENDENTS).ToString())));
		}
		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a query of objects for the dependency check.</summary>
	/// <param name="catalogTable">System catalog of the object, for example <c>pg_class</c>.</param>
	/// <param name="oid">Object identifier.</param>
	/// <param name="subid">Number of the column, 0 for the whole object.</param>
	/// <returns>Returns the SELECT statement.</returns>
	internal static string _Objects(string catalogTable, long oid, int subid = 0)
	{
		return ("SELECT '" + catalogTable + "'::regclass::oid, " + oid.ToString() + "::oid, " + subid.ToString());
	}


	/// <summary>Gets a query of a relation and its row type for the dependency check.</summary>
	/// <param name="oid">Object identifier of the relation.</param>
	/// <returns>Returns the SELECT statement.</returns>
	internal static string _RelationObjects(long oid)
	{
		return (_Objects("pg_class", oid) + " UNION ALL SELECT 'pg_type'::regclass::oid, reltype, 0 FROM pg_class WHERE oid = " + oid.ToString() + " AND reltype <> 0");
	}


	/// <summary>Gets a query of a type and its array type for the dependency check.</summary>
	/// <param name="oid">Object identifier of the type.</param>
	/// <returns>Returns the SELECT statement.</returns>
	internal static string _TypeObjects(long oid)
	{
		return (_Objects("pg_type", oid) + " UNION ALL SELECT 'pg_type'::regclass::oid, typarray, 0 FROM pg_type WHERE oid = " + oid.ToString() + " AND typarray <> 0");
	}


	/// <summary>Reads the objects that depend on objects and would be dropped with them by <c>CASCADE</c>.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="objects">Query of the objects with the columns class, object identifier and column number
	///                       (<see cref="_Objects"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the descriptions of the dependent objects (<c>pg_describe_object</c>), sorted.</returns>
	internal static async Task<IReadOnlyList<string>> _GetDependentsAsync(PostgreSqlCatalog catalog, string objects, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("WITH RECURSIVE s(classid, objid, objsubid) AS (" + objects + "), " +
														 "d(classid, objid, objsubid, normal, oclassid, oobjid, oobjsubid) AS (" + _Step("s") + " UNION " + _Step("d") + "), " +
														 "z(classid, objid, objsubid) AS (SELECT classid, objid, objsubid FROM s UNION SELECT classid, objid, objsubid FROM d " +
														 "UNION SELECT oclassid, oobjid, oobjsubid FROM d) " +
														 "SELECT DISTINCT pg_describe_object(d.classid, d.objid, d.objsubid) FROM d WHERE d.normal " +
														 "AND NOT EXISTS (SELECT 1 FROM s WHERE s.classid = d.classid AND s.objid = d.objid AND (s.objsubid = 0 OR s.objsubid = d.objsubid)) " +
														 "AND NOT EXISTS (SELECT 1 FROM pg_depend a JOIN z ON a.refclassid = z.classid AND a.refobjid = z.objid AND (z.objsubid = 0 OR a.refobjsubid = z.objsubid) " +
														 "WHERE a.classid = d.oclassid AND a.objid = d.oobjid AND a.objsubid = d.oobjsubid AND a.deptype = 'a') ORDER BY 1",
														 cancellationToken).ConfigureAwait(false);
		return rows.Select(m => PostgreSqlCatalog._String(m[0])).OfType<string>().Distinct().ToList();
	}


	/// <summary>Creates the actions "Drop" and "Drop Cascade".</summary>
	/// <param name="statement">DROP statement without <c>CASCADE</c>.</param>
	/// <param name="objects">Query of the dropped objects for the dependency check (<see cref="_Objects"/>).</param>
	/// <param name="options">Options of "Drop"; "Drop Cascade" also loads the owner of the item again.</param>
	/// <returns>Returns the actions.</returns>
	internal static ICatalogAction[] _Drop(string statement, string objects, CatalogActionOption options = _DROP_OPTIONS)
	{
		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", options, m => statement, (m, n) => _GetDropNoticeAsync(m, objects, false, n)),
				new CatalogSqlAction("drop.cascade", "postgresql:action.dropcascade", "Drop Cascade", (options | _CASCADE_OPTIONS), m => (statement + " CASCADE"),
									 (m, n) => _GetDropNoticeAsync(m, objects, true, n))];
	}


	/// <summary>Gets the statements that rename an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <param name="statement">Function that creates the statement from the quoted new name.</param>
	/// <returns>Returns the statement, empty if the name does not change.</returns>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the item cannot be renamed.</exception>
	internal static IReadOnlyList<string> _GetRenameStatements(IRenameableItem item, string name, Func<string, string> statement)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!item.CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }

		if(name == item.Name) { return []; }
		return [statement(PostgreSqlCatalog._Quote(name))];
	}


	/// <summary>Renames an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the item has been renamed.</returns>
	internal static async ValueTask _RenameAsync(IRenameableItem item, string name, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> statements = await item.GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false);
		if(statements.Count == 0) { return; }

		await ((CatalogBase) item.Catalog).UseConnectionAsync(async (m, n) =>
		{
			await using DbTransaction transaction = await m.BeginTransactionAsync(n).ConfigureAwait(false);
			foreach(string i in statements)
			{
				await using DbCommand cmd = m.CreateCommand();
				cmd.Transaction = transaction;
				cmd.CommandText = i;
				await cmd.ExecuteNonQueryAsync(n).ConfigureAwait(false);
			}
			await transaction.CommitAsync(n).ConfigureAwait(false);
		}, cancellationToken).ConfigureAwait(false);
	}
}
