namespace Robbiblubber.Data.Databases.Oracle;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class creates the actions of the catalog items of Oracle and renames them.</summary>
/// <remarks><para>Objects of schemas that Oracle maintains have no actions and cannot be renamed.</para>
///          <para>"Compile" (<c>ALTER … COMPILE</c>) fails with an <see cref="OracleCompilationException"/> if the object has
///          compilation errors (<see cref="_OracleCompileAction"/>).</para>
///          <para>DDL statements commit implicitly, so renames are executed on the catalog connection, not in a transaction.</para></remarks>
internal static class _OracleActions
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
			text.Append("\n… ").Append("oracle:notice.more".LookUp("and $n more", ("n", (objects.Count - _MAX_LISTED).ToString(CultureInfo.CurrentCulture))));
		}
	}


	/// <summary>Reads the notice of dropping a table or view.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="cascade">Determines if the foreign keys of other tables are dropped with it.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if no other objects are known to depend on it.</returns>
	private static async Task<string?> _GetTableNoticeAsync(OracleTableItem table, bool cascade, CancellationToken cancellationToken)
	{
		OracleCatalog catalog = table.Catalog;
		List<object?[]> tables = ((table.Kind == CatalogKind.Table) ? await catalog._QueryAsync("SELECT DISTINCT k.owner, k.table_name FROM all_constraints k WHERE k.constraint_type = 'R' " +
																							   "AND k.r_owner = :o AND k.r_constraint_name IN (SELECT c.constraint_name FROM all_constraints c " +
																							   "WHERE c.owner = :o AND c.table_name = :t AND c.constraint_type IN ('P', 'U')) " +
																							   "AND NOT (k.owner = :o AND k.table_name = :t) ORDER BY 1, 2",
																							   cancellationToken, ("o", table.Owner), ("t", table.Name)).ConfigureAwait(false) : []);
		List<object?[]> views = await catalog._QueryAsync("SELECT DISTINCT owner, name, type FROM all_dependencies WHERE referenced_owner = :o AND referenced_name = :t " +
														  "AND referenced_type IN ('TABLE', 'VIEW', 'MATERIALIZED VIEW') AND type IN ('VIEW', 'MATERIALIZED VIEW', 'PROCEDURE', 'FUNCTION', " +
														  "'PACKAGE BODY', 'PACKAGE', 'TRIGGER', 'TYPE BODY', 'SYNONYM') AND NOT (owner = :o AND name = :t) ORDER BY 1, 2",
														  cancellationToken, ("o", table.Owner), ("t", table.Name)).ConfigureAwait(false);
		StringBuilder rval = new();
		_AppendList(rval, (cascade ? "oracle:notice.foreignkeys.cascade".LookUp("The foreign keys of the following tables that refer to it are dropped with it:")
								   : "oracle:notice.foreignkeys".LookUp("The following tables refer to it with foreign keys, so the statement fails while they exist:")),
					tables.Select(m => catalog._Qualify(OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!)).ToList());
		_AppendList(rval, "oracle:notice.dependents".LookUp("The following objects use it and become invalid:"),
					views.Select(m => catalog._Qualify(OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!) + " (" + OracleCatalog._String(m[2]) + ")").Distinct().ToList());
		return ((rval.Length == 0) ? null : rval.ToString());
	}


	/// <summary>Creates the action "Drop".</summary>
	/// <param name="statement">DROP statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="notice">Function that reads the notice, NULL for none.</param>
	/// <returns>Returns the action.</returns>
	/// <param name="related">Function that gets the items that are refreshed in addition to those of the options, NULL for none.</param>
	private static CatalogSqlAction _Drop(string statement, CatalogActionOption options = _DROP_OPTIONS, Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null,
										  Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>>? related = null)
	{
		return new CatalogSqlAction("drop", "databases:action.drop", "Drop", options, m => statement, notice, related);
	}


	/// <summary>Creates the action "Drop (Cascade)".</summary>
	/// <param name="statement">DROP statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="notice">Function that reads the notice, NULL for none.</param>
	/// <returns>Returns the action.</returns>
	/// <param name="related">Function that gets the items that are refreshed in addition to those of the options, NULL for none.</param>
	private static CatalogSqlAction _DropCascade(string statement, CatalogActionOption options = _DROP_OPTIONS, Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null,
												 Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>>? related = null)
	{
		return new CatalogSqlAction("dropcascade", "oracle:action.dropcascade", "Drop (Cascade)", options, m => statement, notice, related);
	}


	/// <summary>Creates the action "Compile".</summary>
	/// <param name="statement">Statement that compiles the object.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="types">Types of the object in <c>ALL_ERRORS</c>, for example <c>PACKAGE</c> and <c>PACKAGE BODY</c>.</param>
	/// <returns>Returns the action.</returns>
	private static ICatalogAction _Compile(string statement, string owner, string name, params string[] types)
	{
		return new _OracleCompileAction(statement, owner, name, types);
	}


	/// <summary>Gets the folders of the schema of a table that a drop of the table changes: its triggers, the views that become
	///          invalid and the recycle bin.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the function that gets the folders.</returns>
	private static Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> _RelatedOfTable(OracleTableItem table)
	{
		return (m, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>(table.Schema._GetFolders(CatalogKind.Trigger, CatalogKind.View, CatalogKind.MaterializedView,
																							   OracleKinds.RecycledObject));
	}


	/// <summary>Gets the other folder that shows a trigger: the triggers of its schema for a trigger shown under its table, the
	///          loaded triggers of the tables and views of its schema for a trigger shown in the schema.</summary>
	/// <param name="trigger">Trigger.</param>
	/// <returns>Returns the function that gets the folders.</returns>
	private static Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> _RelatedOfTrigger(OracleObjectItem trigger)
	{
		return async (m, n) =>
		{
			OracleCatalog catalog = (OracleCatalog) trigger.Catalog;
			if(trigger.Parent?.Parent is OracleTableItem)
			{
				return ((await catalog._GetSchemaAsync(trigger.Owner, n).ConfigureAwait(false))?._GetFolders(CatalogKind.Trigger) ?? []);
			}
			if(trigger.Parent?.Parent is not OracleSchemaItem schema) { return []; }

			List<ICatalogItem> rval = [];
			foreach(CatalogFolder i in schema._GetFolders(CatalogKind.Table, CatalogKind.View).Where(o => o.ChildrenLoaded))
			{
				foreach(OracleTableItem j in (await i.GetChildrenAsync(n).ConfigureAwait(false)).OfType<OracleTableItem>())
				{
					if((j._GetLoadedTriggers() is CatalogFolder f) &&
					   (await f.GetChildrenAsync(n).ConfigureAwait(false)).Any(o => (o is OracleObjectItem t) && (t.Name == trigger.Name) && (t.Owner == trigger.Owner)))
					{
						rval.Add(f);
					}
				}
			}
			return rval;
		};
	}


	/// <summary>Creates an action that switches an object on or off.</summary>
	/// <param name="enabled">Determines if the object is enabled.</param>
	/// <param name="enable">Statement that enables it.</param>
	/// <param name="disable">Statement that disables it.</param>
	/// <param name="related">Function that gets the items that are refreshed in addition to the parent, NULL for none.</param>
	/// <returns>Returns "Enable" for disabled objects, "Disable" for enabled objects.</returns>
	private static CatalogSqlAction _Switch(bool enabled, string enable, string disable, Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>>? related = null)
	{
		return (enabled ? new CatalogSqlAction("disable", "oracle:action.disable", "Disable", CatalogActionOption.REFRESH_PARENT, m => disable, related: related)
						: new CatalogSqlAction("enable", "oracle:action.enable", "Enable", CatalogActionOption.REFRESH_PARENT, m => enable, related: related));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the actions of a table, view or materialized view.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the actions; objects of schemas that Oracle maintains have none.</returns>
	/// <remarks>Tables are dropped, dropped with the foreign keys of other tables that refer to them
	///          (<c>CASCADE CONSTRAINTS</c>) and truncated; views are dropped and compiled; materialized views are dropped, refreshed
	///          and compiled.</remarks>
	internal static IReadOnlyList<ICatalogAction> _ForTable(OracleTableItem table)
	{
		if(table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string name = table.QualifiedName;
		if(table.Kind == CatalogKind.View)
		{
			return [_Drop("DROP VIEW " + name, notice: (m, n) => _GetTableNoticeAsync(table, false, n)), _Compile("ALTER VIEW " + name + " COMPILE", table.Owner, table.Name, "VIEW")];
		}
		if(table.Kind == CatalogKind.MaterializedView)
		{
			return [_Drop("DROP MATERIALIZED VIEW " + name, notice: (m, n) => _GetTableNoticeAsync(table, false, n)),
					new CatalogSqlAction("refresh", "oracle:action.refresh", "Refresh", CatalogActionOption.REFRESH_ITEM,
										 m => "BEGIN DBMS_MVIEW.REFRESH(" + OracleCatalog._Literal(name) + "); END;"),
					_Compile("ALTER MATERIALIZED VIEW " + name + " COMPILE", table.Owner, table.Name, "MATERIALIZED VIEW")];
		}
		return [_Drop("DROP TABLE " + name, notice: (m, n) => _GetTableNoticeAsync(table, false, n), related: _RelatedOfTable(table)),
				_DropCascade("DROP TABLE " + name + " CASCADE CONSTRAINTS", notice: (m, n) => _GetTableNoticeAsync(table, true, n), related: _RelatedOfTable(table)),
				new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", _TRUNCATE_OPTIONS, m => "TRUNCATE TABLE " + name)];
	}


	/// <summary>Gets the actions of a partition: truncate.</summary>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="partition">Quoted name of the partition.</param>
	/// <returns>Returns the actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForPartition(string table, string partition)
	{
		return [new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE),
									 m => "ALTER TABLE " + table + " TRUNCATE PARTITION " + partition)];
	}


	/// <summary>Gets the actions of an object in the recycle bin: restore (<c>FLASHBACK TABLE … TO BEFORE DROP</c>) for tables
	///          and purge for tables and indexes.</summary>
	/// <param name="name">Quoted name in the recycle bin (<c>BIN$…</c>).</param>
	/// <param name="type">Type of the object.</param>
	/// <param name="undrop">Determines if the object can be restored.</param>
	/// <param name="purge">Determines if the object can be purged.</param>
	/// <returns>Returns the actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForRecycled(string name, string type, bool undrop, bool purge)
	{
		List<ICatalogAction> rval = [];
		if(undrop && (type == "TABLE"))
		{
			rval.Add(new CatalogSqlAction("flashback", "oracle:action.flashback", "Restore", CatalogActionOption.REFRESH_OWNER, m => "FLASHBACK TABLE " + name + " TO BEFORE DROP"));
		}
		if(purge && (type is "TABLE" or "INDEX"))
		{
			rval.Add(new CatalogSqlAction("purge", "oracle:action.purge", "Purge", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
										  m => "PURGE " + type + " " + name));
		}
		return rval;
	}


	/// <summary>Creates the actions of a user, role, profile or tablespace in the folders of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.User"/>, <see cref="CatalogKind.Role"/>, <see cref="OracleKinds.Profile"/>
	///                    or <see cref="OracleKinds.Tablespace"/>.</param>
	/// <param name="name">Name.</param>
	/// <param name="locked">Determines if the account of a user is locked.</param>
	/// <returns>Returns "Drop" and "Drop (Cascade)", for users also "Lock Account" or "Unlock Account"; dropping a user refreshes
	///          the schemas.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForServerObject(OracleCatalog catalog, CatalogKind kind, string name, bool locked = false)
	{
		string quoted = catalog._Quote(name);
		if(kind == CatalogKind.User)
		{
			Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> schemas = (m, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>(catalog.Items.OfType<OracleServerItem>().ToList());
			return [_Drop("DROP USER " + quoted, notice: (m, n) => Task.FromResult<string?>("oracle:notice.user.drop".LookUp("The user can only be dropped if the schema is empty.")),
						  related: schemas),
					_DropCascade("DROP USER " + quoted + " CASCADE", notice: (m, n) => Task.FromResult<string?>("oracle:notice.user.cascade".LookUp("All objects of the schema are dropped with the user.")),
								 related: schemas),
					(locked ? new CatalogSqlAction("unlock", "oracle:action.unlock", "Unlock Account", CatalogActionOption.REFRESH_PARENT, m => "ALTER USER " + quoted + " ACCOUNT UNLOCK")
							: new CatalogSqlAction("lock", "oracle:action.lock", "Lock Account", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_PARENT),
												   m => "ALTER USER " + quoted + " ACCOUNT LOCK"))];
		}
		if(kind == CatalogKind.Role) { return [_Drop("DROP ROLE " + quoted)]; }
		if(kind == OracleKinds.Profile)
		{
			if(name == OracleProfileDefinition.DEFAULT) { return []; }
			return [_Drop("DROP PROFILE " + quoted, notice: (m, n) => Task.FromResult<string?>("oracle:notice.profile.drop".LookUp("The profile can only be dropped if no user has it."))),
					_DropCascade("DROP PROFILE " + quoted + " CASCADE", notice: (m, n) => Task.FromResult<string?>("oracle:notice.profile.cascade".LookUp("The users of the profile get the profile DEFAULT.")))];
		}
		if((kind == OracleKinds.Tablespace) && (name is not ("SYSTEM" or "SYSAUX")))
		{
			return [_Drop("DROP TABLESPACE " + quoted, notice: (m, n) => Task.FromResult<string?>("oracle:notice.tablespace.drop".LookUp("The tablespace can only be dropped if it is empty; its files stay on the server."))),
					_DropCascade("DROP TABLESPACE " + quoted + " INCLUDING CONTENTS AND DATAFILES",
								 notice: (m, n) => Task.FromResult<string?>("oracle:notice.tablespace.cascade".LookUp("All segments in the tablespace and its files are deleted.")))];
		}
		return [];
	}


	/// <summary>Creates the actions of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns "Drop" for columns of tables, otherwise no actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForColumn(OracleColumnItem column)
	{
		if((column.Table.Kind != CatalogKind.Table) || column.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop("ALTER TABLE " + column.Table.QualifiedName + " DROP COLUMN " + column.Table.Catalog._Quote(column.Name), (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER))];
	}


	/// <summary>Creates the actions of a constraint.</summary>
	/// <param name="constraint">Constraint.</param>
	/// <returns>Returns "Drop", for primary keys and unique constraints also "Drop (Cascade)", and "Enable" or "Disable".</returns>
	internal static IReadOnlyList<ICatalogAction> _ForConstraint(OracleConstraintItem constraint)
	{
		if(constraint.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string alter = ("ALTER TABLE " + constraint.Table.QualifiedName + " "), name = constraint.Table.Catalog._Quote(constraint.Name);
		List<ICatalogAction> rval = [_Drop(alter + "DROP CONSTRAINT " + name, (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER))];
		if(constraint.ConstraintType is CatalogConstraintType.PRIMARY_KEY or CatalogConstraintType.UNIQUE)
		{
			rval.Add(_DropCascade(alter + "DROP CONSTRAINT " + name + " CASCADE", (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER),
								  (m, n) => Task.FromResult<string?>("oracle:notice.constraint.cascade".LookUp("The foreign keys that refer to it are dropped with it."))));
		}
		rval.Add(_Switch(constraint.IsEnabled, alter + "ENABLE CONSTRAINT " + name, alter + "DISABLE CONSTRAINT " + name));
		return rval;
	}


	/// <summary>Creates the actions of a synonym.</summary>
	/// <param name="synonym">Synonym.</param>
	/// <returns>Returns "Drop" and "Compile"; synonyms of objects of schemas that Oracle maintains have no actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForSynonym(OracleSynonymItem synonym)
	{
		if(synonym.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string keyword = (synonym.IsPublic ? "PUBLIC SYNONYM " : "SYNONYM ");
		return [_Drop("DROP " + keyword + synonym.QualifiedName), _Compile("ALTER " + keyword + synonym.QualifiedName + " COMPILE", synonym.Schema.Name, synonym.Name, "SYNONYM")];
	}


	/// <summary>Creates the actions of an object: a sequence, function, procedure, package, type, trigger, index or database link.</summary>
	/// <param name="item">Object.</param>
	/// <returns>Returns the actions; objects of schemas that Oracle maintains, functions and procedures of packages and objects
	///          of other types have none.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForObject(OracleObjectItem item)
	{
		if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM) || item._IsMember) { return []; }

		string name = item.QualifiedName;
		if(item.Kind == CatalogKind.Sequence) { return [_Drop("DROP SEQUENCE " + name)]; }
		if((item.Kind == CatalogKind.Function) || (item.Kind == CatalogKind.Procedure))
		{
			return [_Drop("DROP " + item.ObjectType + " " + name), _Compile("ALTER " + item.ObjectType + " " + name + " COMPILE", item.Owner, item.Name, item.ObjectType)];
		}
		if(item.Kind == CatalogKind.Package)
		{
			return [_Drop("DROP PACKAGE " + name), _Compile("ALTER PACKAGE " + name + " COMPILE", item.Owner, item.Name, "PACKAGE", "PACKAGE BODY")];
		}
		if(item.Kind == CatalogKind.UserDefinedType)
		{
			return [_Drop("DROP TYPE " + name), _DropCascade("DROP TYPE " + name + " FORCE"), _Compile("ALTER TYPE " + name + " COMPILE", item.Owner, item.Name, "TYPE", "TYPE BODY")];
		}
		if(item.Kind == CatalogKind.Trigger)
		{
			return [_Drop("DROP TRIGGER " + name, related: _RelatedOfTrigger(item)),
					_Switch(item.IsEnabled, "ALTER TRIGGER " + name + " ENABLE", "ALTER TRIGGER " + name + " DISABLE", _RelatedOfTrigger(item)),
					new _OracleCompileAction("ALTER TRIGGER " + name + " COMPILE", item.Owner, item.Name, ["TRIGGER"], _RelatedOfTrigger(item))];
		}
		if(item.Kind == CatalogKind.Index)
		{
			bool visible = (!item._IsInvisible);
			List<ICatalogAction> rval = [];
			if(!item._IsConstraintIndex) { rval.Add(_Drop("DROP INDEX " + name, (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER))); }
			rval.Add(new CatalogSqlAction("rebuild", "oracle:action.rebuild", "Rebuild", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_PARENT), m => "ALTER INDEX " + name + " REBUILD",
										  (m, n) => Task.FromResult<string?>("oracle:action.rebuild.notice".LookUp("The index is built again; this can take a while for large tables."))));
			rval.Add(visible ? new CatalogSqlAction("invisible", "oracle:action.invisible", "Make Invisible", CatalogActionOption.REFRESH_PARENT, m => "ALTER INDEX " + name + " INVISIBLE")
							 : new CatalogSqlAction("visible", "oracle:action.visible", "Make Visible", CatalogActionOption.REFRESH_PARENT, m => "ALTER INDEX " + name + " VISIBLE"));
			return rval;
		}
		if((item.Kind == OracleKinds.DatabaseLink) && (item.Parent?.Parent is OracleSchemaItem { IsSessionUser: true }))
		{
			return [_Drop("DROP DATABASE LINK " + item.Name)];
		}
		return [];
	}


	/// <summary>Gets if an object can be renamed.</summary>
	/// <param name="item">Object.</param>
	/// <returns>Returns TRUE for tables, indexes and triggers, and for views and sequences of the schema of the session user;
	///          FALSE for other objects and for objects of schemas that Oracle maintains.</returns>
	internal static bool _CanRename(ICatalogItem item)
	{
		if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return false; }

		return item switch
		{
			OracleTableItem t => ((t.Kind == CatalogKind.Table) || ((t.Kind == CatalogKind.View) && t.Schema.IsSessionUser)),
			OracleObjectItem o => ((!o._IsMember) && ((o.Kind == CatalogKind.Index) || (o.Kind == CatalogKind.Trigger) ||
								   ((o.Kind == CatalogKind.Sequence) && (o.Parent?.Parent is OracleSchemaItem { IsSessionUser: true })))),
			_ => false
		};
	}


	/// <summary>Gets the statements that rename an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <returns>Returns the statement, empty if the name does not change.</returns>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the item cannot be renamed.</exception>
	internal static IReadOnlyList<string> _GetRenameStatements(IRenameableItem item, string name)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!item.CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }
		if(name == item.Name) { return []; }

		OracleCatalog catalog = (OracleCatalog) item.Catalog;
		string quoted = catalog._Quote(name), old = catalog._Quote(item.Name);
		return [item switch
		{
			OracleTableItem { Kind: var k } t when (k == CatalogKind.Table) => ("ALTER TABLE " + t.QualifiedName + " RENAME TO " + quoted),
			OracleColumnItem c => ("ALTER TABLE " + c.Table.QualifiedName + " RENAME COLUMN " + old + " TO " + quoted),
			OracleConstraintItem c => ("ALTER TABLE " + c.Table.QualifiedName + " RENAME CONSTRAINT " + old + " TO " + quoted),
			OracleObjectItem { Kind: var k } o when (k == CatalogKind.Index) => ("ALTER INDEX " + o.QualifiedName + " RENAME TO " + quoted),
			OracleObjectItem { Kind: var k } o when (k == CatalogKind.Trigger) => ("ALTER TRIGGER " + o.QualifiedName + " RENAME TO " + quoted),
			_ => ("RENAME " + old + " TO " + quoted)
		}];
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
			foreach(string i in statements) { await OracleCatalog._ExecuteAsync(m, i, n).ConfigureAwait(false); }
		}, cancellationToken).ConfigureAwait(false);
	}
}
