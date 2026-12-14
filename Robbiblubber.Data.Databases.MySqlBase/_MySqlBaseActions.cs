namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;
using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class creates the actions of the catalog items of the MySQL family and renames them.</summary>
/// <remarks><para>MySQL and MariaDB have no dependency tracking like PostgreSQL, and <c>CASCADE</c> is accepted but ignored, so
///          there is only "Drop". The confirmation of a table lists the tables whose foreign keys refer to it (the statement fails
///          while they exist) and, where the server records it (MySQL), the views that use it; the confirmation of a database
///          lists how many objects are dropped with it.</para>
///          <para>Analyze, Optimize and Check fail if the server reports an error for the table, for example a corrupt table; notes
///          such as "Table does not support optimize, doing recreate + analyze instead" of InnoDB are ignored.</para>
///          <para>DDL statements commit implicitly, so renames are executed one after the other on the catalog connection, not in a
///          transaction.</para></remarks>
internal static class _MySqlBaseActions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of objects that a notice lists.</summary>
	private const int _MAX_LISTED = 25;

	/// <summary>Options of "Drop".</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);

	/// <summary>Options of "Truncate".</summary>
	private const CatalogActionOption _TRUNCATE_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_ITEM);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Appends a list of objects to a notice.</summary>
	/// <param name="text">Notice.</param>
	/// <param name="header">Header of the list.</param>
	/// <param name="objects">Objects.</param>
	private static void _AppendList(StringBuilder text, string header, IReadOnlyList<string> objects)
	{
		if(objects.Count == 0) { return; }

		if(text.Length > 0) { text.Append("\n\n"); }
		text.Append(header).Append('\n');
		foreach(string i in objects.Take(_MAX_LISTED)) { text.Append("\n• ").Append(i); }
		if(objects.Count > _MAX_LISTED)
		{
			text.Append("\n… ").Append("mysqlbase:notice.more".LookUp("and $n more", ("n", (objects.Count - _MAX_LISTED).ToString(CultureInfo.CurrentCulture))));
		}
	}


	/// <summary>Reads the notice of dropping a table or view.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if no other tables or views are known to depend on it.</returns>
	private static async Task<string?> _GetTableNoticeAsync(MySqlBaseTableItem table, CancellationToken cancellationToken)
	{
		MySqlBaseCatalog catalog = table.Catalog;
		string tables = ((table.Kind == CatalogKind.Table) ? "SELECT DISTINCT CONSTRAINT_SCHEMA, TABLE_NAME FROM information_schema.REFERENTIAL_CONSTRAINTS " +
															 "WHERE UNIQUE_CONSTRAINT_SCHEMA = @d AND REFERENCED_TABLE_NAME = @t AND NOT (CONSTRAINT_SCHEMA = @d AND TABLE_NAME = @t) ORDER BY 1, 2"
														   : "SELECT NULL, NULL FROM DUAL WHERE FALSE");
		string views = (catalog.Features.SupportsViewTableUsage ? "SELECT DISTINCT VIEW_SCHEMA, VIEW_NAME FROM information_schema.VIEW_TABLE_USAGE " +
																  "WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t AND NOT (VIEW_SCHEMA = @d AND VIEW_NAME = @t) ORDER BY 1, 2"
																: "SELECT NULL, NULL FROM DUAL WHERE FALSE");
		List<List<object?[]>> sets = await catalog._QuerySetsAsync(tables + "; " + views, cancellationToken, ("d", table.Database), ("t", table.Name)).ConfigureAwait(false);

		StringBuilder rval = new();
		_AppendList(rval, "mysqlbase:notice.foreignkeys".LookUp("The following tables refer to it with foreign keys, so the statement fails while they exist:"),
					sets[0].Select(m => catalog._Qualify(MySqlBaseCatalog._String(m[0])!, MySqlBaseCatalog._String(m[1])!)).ToList());
		_AppendList(rval, "mysqlbase:notice.views".LookUp("The following views use it and become invalid:"),
					sets[1].Select(m => catalog._Qualify(MySqlBaseCatalog._String(m[0])!, MySqlBaseCatalog._String(m[1])!)).ToList());
		return ((rval.Length == 0) ? null : rval.ToString());
	}


	/// <summary>Reads the notice of dropping a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice with the numbers of the objects that are dropped with the database.</returns>
	private static async Task<string?> _GetDatabaseNoticeAsync(MySqlBaseDatabaseItem database, CancellationToken cancellationToken)
	{
		object?[] row = (await database.Catalog._QueryAsync("SELECT (SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d AND TABLE_TYPE <> 'VIEW'), " +
															"(SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d AND TABLE_TYPE = 'VIEW'), " +
															"(SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = @d), " +
															"(SELECT COUNT(*) FROM information_schema.EVENTS WHERE EVENT_SCHEMA = @d)",
															cancellationToken, ("d", database.Name)).ConfigureAwait(false))[0];
		string[] counts = row.Select(m => (MySqlBaseCatalog._Long(m) ?? 0).ToString("N0", CultureInfo.CurrentCulture)).ToArray();

		StringBuilder rval = new("mysqlbase:notice.database".LookUp("Everything in it is dropped with it: $tables tables, $views views, $routines functions and procedures, $events events.",
																	 ("tables", counts[0]), ("views", counts[1]), ("routines", counts[2]), ("events", counts[3])));
		if(database.IsDefault) { rval.Append("\n\n").Append("mysqlbase:notice.defaultdatabase".LookUp("It is the default database of the connection.")); }
		return rval.ToString();
	}


	/// <summary>Gets the table of an index, trigger or partition.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the table, NULL if the item does not belong to a table.</returns>
	private static MySqlBaseTableItem? _GetTable(ICatalogItem item)
	{
		return (CatalogSqlAction.GetOwner(item) as MySqlBaseTableItem);
	}


	/// <summary>Creates the action "Drop".</summary>
	/// <param name="statement">DROP statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="notice">Function that reads the notice, NULL for none.</param>
	/// <returns>Returns the action.</returns>
	private static CatalogSqlAction _Drop(string statement, CatalogActionOption options = _DROP_OPTIONS, Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null)
	{
		return new CatalogSqlAction("drop", "databases:action.drop", "Drop", options, m => statement, notice);
	}


	/// <summary>Creates the maintenance actions of a table or a partition: Analyze, Optimize, Check and, for partitions, Rebuild.</summary>
	/// <param name="prefix">Start of the statement before the keyword, for example <c>ALTER TABLE t </c>, or NULL for tables.</param>
	/// <param name="target">Target after the keyword: the table, or <c>PARTITION p</c>.</param>
	/// <param name="options">Options of the actions.</param>
	/// <returns>Returns the actions.</returns>
	private static IEnumerable<ICatalogAction> _Maintenance(string? prefix, string target, CatalogActionOption options)
	{
		string keyword = ((prefix is null) ? " TABLE " : " ");
		yield return new _MySqlBaseMaintenanceAction("analyze", "mysqlbase:action.analyze", "Analyze", options, m => prefix + "ANALYZE" + keyword + target);
		yield return new _MySqlBaseMaintenanceAction("optimize", "mysqlbase:action.optimize", "Optimize", (options | CatalogActionOption.CONFIRM), m => prefix + "OPTIMIZE" + keyword + target,
													 (m, n) => Task.FromResult<string?>("mysqlbase:action.optimize.notice".LookUp("InnoDB rebuilds the table; this can take a while for large tables.")));
		yield return new _MySqlBaseMaintenanceAction("check", "mysqlbase:action.check", "Check", options, m => prefix + "CHECK" + keyword + target);
		if(prefix is not null)
		{
			yield return new _MySqlBaseMaintenanceAction("rebuild", "mysqlbase:action.rebuild", "Rebuild", (options | CatalogActionOption.CONFIRM), m => prefix + "REBUILD" + keyword + target);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the actions of a database.</summary>
	/// <param name="database">Database.</param>
	/// <returns>Returns "Drop" for user databases, otherwise no actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForDatabase(MySqlBaseDatabaseItem database)
	{
		if(database.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop("DROP DATABASE " + database.QualifiedName, notice: (m, n) => _GetDatabaseNoticeAsync(database, n))];
	}


	/// <summary>Creates the actions of a table or view.</summary>
	/// <param name="table">Table or view.</param>
	/// <returns>Returns the actions; system tables have none.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForTable(MySqlBaseTableItem table)
	{
		if(table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		bool view = (table.Kind == CatalogKind.View);
		List<ICatalogAction> rval = [_Drop((view ? "DROP VIEW " : "DROP TABLE ") + table.QualifiedName, notice: (m, n) => _GetTableNoticeAsync(table, n))];
		if(view) { return rval; }

		if(table.IsSystemVersioned)
		{
			rval.Add(new CatalogSqlAction("deletehistory", "mysqlbase:action.deletehistory", "Delete History", _TRUNCATE_OPTIONS, m => "DELETE HISTORY FROM " + table.QualifiedName,
										  (m, n) => Task.FromResult<string?>("mysqlbase:action.deletehistory.notice".LookUp("The historical rows are deleted; the current rows are kept."))));
		}
		else { rval.Add(new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", _TRUNCATE_OPTIONS, m => "TRUNCATE TABLE " + table.QualifiedName)); }
		rval.AddRange(_Maintenance(null, table.QualifiedName, CatalogActionOption.REFRESH_ITEM));
		return rval;
	}


	/// <summary>Creates the actions of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns "Drop" for columns of user tables, otherwise no actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForColumn(MySqlBaseColumnItem column)
	{
		if((column.Table.Kind != CatalogKind.Table) || column.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop("ALTER TABLE " + column.Table.QualifiedName + " DROP COLUMN " + MySqlBaseCatalog._Backtick(column.Name), (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER))];
	}


	/// <summary>Creates the actions of a constraint.</summary>
	/// <param name="constraint">Constraint.</param>
	/// <returns>Returns "Drop" for constraints of user tables, otherwise no actions.</returns>
	/// <remarks>Primary keys are dropped with <c>DROP PRIMARY KEY</c>, foreign keys with <c>DROP FOREIGN KEY</c>, unique constraints
	///          with <c>DROP INDEX</c>, check constraints with <c>DROP CHECK</c> (MySQL) or <c>DROP CONSTRAINT</c> (MariaDB).</remarks>
	internal static IReadOnlyList<ICatalogAction> _ForConstraint(MySqlBaseConstraintItem constraint)
	{
		if(constraint.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string name = MySqlBaseCatalog._Backtick(constraint.Name);
		string clause = constraint.ConstraintType switch
		{
			CatalogConstraintType.PRIMARY_KEY => "DROP PRIMARY KEY",
			CatalogConstraintType.FOREIGN_KEY => ("DROP FOREIGN KEY " + name),
			CatalogConstraintType.UNIQUE => ("DROP INDEX " + name),
			_ => (((constraint.Table.Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) ? "DROP CONSTRAINT " : "DROP CHECK ") + name)
		};
		return [_Drop("ALTER TABLE " + constraint.Table.QualifiedName + " " + clause, (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER))];
	}


	/// <summary>Creates the actions of an object: a sequence, function, procedure, event, trigger, index or partition.</summary>
	/// <param name="item">Object.</param>
	/// <returns>Returns the actions; objects of system databases have none.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForObject(MySqlBaseObjectItem item)
	{
		if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		MySqlBaseCatalog catalog = (MySqlBaseCatalog) item.Catalog;
		if(item.Kind == CatalogKind.Sequence) { return [_Drop("DROP SEQUENCE " + item.QualifiedName)]; }
		if(item.Kind == CatalogKind.Function) { return [_Drop("DROP FUNCTION " + item.QualifiedName)]; }
		if(item.Kind == CatalogKind.Procedure) { return [_Drop("DROP PROCEDURE " + item.QualifiedName)]; }
		if(item.Kind == CatalogKind.Trigger) { return [_Drop("DROP TRIGGER " + item.QualifiedName)]; }
		if(item.Kind == MySqlBaseKinds.Event)
		{
			bool enabled = (!item.Flags.HasFlag(CatalogItemFlag.INVALID));
			return [_Drop("DROP EVENT " + item.QualifiedName),
					(enabled ? new CatalogSqlAction("disable", "mysqlbase:action.disable", "Disable", CatalogActionOption.REFRESH_PARENT, m => "ALTER EVENT " + item.QualifiedName + " DISABLE")
							 : new CatalogSqlAction("enable", "mysqlbase:action.enable", "Enable", CatalogActionOption.REFRESH_PARENT, m => "ALTER EVENT " + item.QualifiedName + " ENABLE"))];
		}

		if(_GetTable(item) is not MySqlBaseTableItem table) { return []; }
		string alter = ("ALTER TABLE " + table.QualifiedName + " ");
		string name = MySqlBaseCatalog._Backtick(item.Name);

		if(item.Kind == CatalogKind.Index)
		{
			bool primary = item.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY), on = (!item.Flags.HasFlag(CatalogItemFlag.INVALID));
			List<ICatalogAction> rval = [_Drop(alter + (primary ? "DROP PRIMARY KEY" : ("DROP INDEX " + name)), (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER))];
			if(primary) { return rval; }

			if(catalog.Features.SupportsInvisibleIndexes)
			{
				rval.Add(on ? new CatalogSqlAction("invisible", "mysqlbase:action.invisible", "Make Invisible", CatalogActionOption.REFRESH_PARENT, m => alter + "ALTER INDEX " + name + " INVISIBLE")
							: new CatalogSqlAction("visible", "mysqlbase:action.visible", "Make Visible", CatalogActionOption.REFRESH_PARENT, m => alter + "ALTER INDEX " + name + " VISIBLE"));
			}
			else if(catalog.Features.SupportsIgnoredIndexes)
			{
				rval.Add(on ? new CatalogSqlAction("ignore", "mysqlbase:action.ignore", "Ignore", CatalogActionOption.REFRESH_PARENT, m => alter + "ALTER INDEX " + name + " IGNORED")
							: new CatalogSqlAction("unignore", "mysqlbase:action.unignore", "Do Not Ignore", CatalogActionOption.REFRESH_PARENT, m => alter + "ALTER INDEX " + name + " NOT IGNORED"));
			}
			return rval;
		}

		if(item.Kind == MySqlBaseKinds.Partition)
		{
			List<ICatalogAction> rval = [];
			if((item._PartitionMethod ?? string.Empty).StartsWith("RANGE", StringComparison.OrdinalIgnoreCase) ||
			   (item._PartitionMethod ?? string.Empty).StartsWith("LIST", StringComparison.OrdinalIgnoreCase))
			{
				rval.Add(_Drop(alter + "DROP PARTITION " + name, notice: (m, n) => Task.FromResult<string?>("mysqlbase:action.droppartition.notice".LookUp("The rows of the partition are deleted."))));
			}
			rval.Add(new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (_TRUNCATE_OPTIONS | CatalogActionOption.REFRESH_PARENT), m => alter + "TRUNCATE PARTITION " + name));
			rval.AddRange(_Maintenance(alter, "PARTITION " + name, CatalogActionOption.REFRESH_PARENT));
			return rval;
		}
		return [];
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
		return [statement(((MySqlBaseCatalog) item.Catalog)._Quote(name))];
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
			foreach(string i in statements)
			{
				await using DbCommand cmd = m.CreateCommand();
				cmd.CommandText = i;
				await cmd.ExecuteNonQueryAsync(n).ConfigureAwait(false);
			}
		}, cancellationToken).ConfigureAwait(false);
	}
}
